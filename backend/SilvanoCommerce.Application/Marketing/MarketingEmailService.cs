using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Drops;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Marketing;

/// <summary>An email the owner wants to send: who to (all subscribers, or a drop's buyers), a subject and a plain-text body.</summary>
public record SendMarketingEmailRequest(string? Audience, Guid? DropId, string? Subject, string? Body);

/// <summary>How many people an audience reaches now, and how many more the store can email in the next 24 hours.</summary>
public record MarketingAudienceDto(int Count, int RemainingToday);

/// <summary>A sent email and how far sending has got. "Waiting" includes any being sent right now.</summary>
public record MarketingEmailDto(
    Guid Id,
    string Subject,
    string Body,
    string Audience,
    Guid? DropId,
    string? DropName,
    DateTime CreatedAt,
    int Total,
    int Sent,
    int Waiting,
    int Skipped,
    int Failed);

/// <summary>
/// The owner's marketing emails: who an email would reach, a test copy to the owner, and sending one, which records the
/// people it goes to (customers who agreed, at that moment) for the background worker to send to gradually.
/// </summary>
public class MarketingEmailService(
    IAppDbContext db,
    DropService drops,
    MarketingMessageFactory messages,
    IEmailSender sender,
    MarketingLimits limits,
    TimeProvider clock)
{
    public const int MaxSubjectLength = 150;
    public const int MaxBodyLength = 5000;

    private record Person(Guid Id, string Name, string Email);
    private record Checked(MarketingAudience Audience, Guid? DropId, string? DropName, string Subject, string Body);

    public async Task<MarketingAudienceDto> CountAudienceAsync(string? audience, Guid? dropId, CancellationToken cancellationToken = default)
    {
        var (parsed, drop) = await AudienceAsync(audience, dropId, cancellationToken);
        var people = await PeopleAsync(parsed, drop?.Id, cancellationToken);
        return new MarketingAudienceDto(people.Count, await RemainingTodayAsync(cancellationToken));
    }

    /// <summary>Sends one copy to the owner, straight away, so they can see it before anyone else does. Nothing is recorded.</summary>
    public async Task SendTestAsync(SendMarketingEmailRequest request, string ownerEmail, CancellationToken cancellationToken = default)
    {
        var email = await CheckAsync(request, cancellationToken);
        var from = await messages.LoadSenderAsync(cancellationToken);
        await sender.SendAsync(messages.ForTest(from, Content(email), ownerEmail), cancellationToken);
    }

    /// <summary>
    /// Records the email and everyone it goes to: the audience's customers who agree to marketing right now. The worker
    /// sends to them over the following minutes, checking again that each still agrees just before sending.
    /// </summary>
    public async Task<MarketingEmailDto> QueueAsync(SendMarketingEmailRequest request, Guid? sentByUserId, CancellationToken cancellationToken = default)
    {
        var email = await CheckAsync(request, cancellationToken);
        var people = await PeopleAsync(email.Audience, email.DropId, cancellationToken);
        if (people.Count == 0)
            throw new ValidationException("Nobody to send to yet: no one in this audience has agreed to news and offers.");

        var remaining = await RemainingTodayAsync(cancellationToken);
        if (people.Count > remaining)
            throw new ValidationException(remaining == 0
                ? $"You've reached today's limit of {limits.MaxRecipientsPerStorePerDay} people. Try again tomorrow."
                : $"This would email {people.Count} people, but you can email {remaining} more in the next 24 hours (the limit is {limits.MaxRecipientsPerStorePerDay} a day).");

        var now = clock.GetUtcNow().UtcDateTime;
        var entity = new MarketingEmail
        {
            Id = Guid.NewGuid(),
            Subject = email.Subject,
            Body = email.Body,
            Audience = email.Audience,
            DropId = email.DropId,
            DropName = email.DropName,
            SentByUserId = sentByUserId,
            CreatedAt = now,
            Recipients = people.Select(p => new MarketingEmailRecipient
            {
                Id = Guid.NewGuid(),
                CustomerId = p.Id,
                Email = p.Email,
                Name = p.Name,
                NextAttemptAt = now,
            }).ToList(),
        };
        db.MarketingEmails.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return (await GetAsync(entity.Id, cancellationToken))!;
    }

    /// <summary>The store's emails, newest first.</summary>
    public async Task<List<MarketingEmailDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await Rows(db.MarketingEmails.AsNoTracking().OrderByDescending(e => e.CreatedAt)).ToListAsync(cancellationToken);
        return rows.Select(ToDto).ToList();
    }

    public async Task<MarketingEmailDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await Rows(db.MarketingEmails.AsNoTracking().Where(e => e.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : ToDto(row);
    }

    // The audience comes back as the enum and is named in memory, rather than relying on ToString() translating to SQL.
    private record Row(
        Guid Id, string Subject, string Body, MarketingAudience Audience, Guid? DropId, string? DropName, DateTime CreatedAt,
        int Total, int Sent, int Waiting, int Skipped, int Failed);

    private static MarketingEmailDto ToDto(Row r) => new(
        r.Id, r.Subject, r.Body, r.Audience.ToString(), r.DropId, r.DropName, r.CreatedAt, r.Total, r.Sent, r.Waiting, r.Skipped, r.Failed);

    private static IQueryable<Row> Rows(IQueryable<MarketingEmail> emails) =>
        emails.Select(e => new Row(
            e.Id,
            e.Subject,
            e.Body,
            e.Audience,
            e.DropId,
            e.DropName,
            e.CreatedAt,
            e.Recipients.Count,
            e.Recipients.Count(r => r.Status == MarketingRecipientStatus.Sent),
            e.Recipients.Count(r => r.Status == MarketingRecipientStatus.Pending || r.Status == MarketingRecipientStatus.Sending),
            e.Recipients.Count(r => r.Status == MarketingRecipientStatus.Skipped),
            e.Recipients.Count(r => r.Status == MarketingRecipientStatus.Failed)));

    private async Task<int> RemainingTodayAsync(CancellationToken cancellationToken)
    {
        var since = clock.GetUtcNow().UtcDateTime.AddHours(-24);
        var used = await db.MarketingEmailRecipients.CountAsync(r => r.MarketingEmail.CreatedAt > since, cancellationToken);
        return Math.Max(0, limits.MaxRecipientsPerStorePerDay - used);
    }

    private async Task<Checked> CheckAsync(SendMarketingEmailRequest request, CancellationToken cancellationToken)
    {
        var (audience, drop) = await AudienceAsync(request.Audience, request.DropId, cancellationToken);

        // One line: a subject never carries line breaks into the email's headers.
        var subject = string.Join(' ', (request.Subject ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (subject.Length == 0) throw new ValidationException("Give the email a subject.");
        if (subject.Length > MaxSubjectLength) throw new ValidationException($"The subject can be at most {MaxSubjectLength} characters.");

        var body = (request.Body ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (body.Length == 0) throw new ValidationException("Write the message.");
        if (body.Length > MaxBodyLength) throw new ValidationException($"The message can be at most {MaxBodyLength} characters.");

        return new Checked(audience, drop?.Id, drop?.Name, subject, body);
    }

    private async Task<(MarketingAudience Audience, Drop? Drop)> AudienceAsync(string? audience, Guid? dropId, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<MarketingAudience>(audience, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            throw new ValidationException("Choose who to send to.");
        if (parsed == MarketingAudience.AllSubscribers) return (parsed, null);

        if (dropId is null) throw new ValidationException("Choose a drop.");
        var drop = await db.Drops.AsNoTracking().SingleOrDefaultAsync(d => d.Id == dropId, cancellationToken)
            ?? throw new ValidationException("That drop wasn't found.");
        return (parsed, drop);
    }

    /// <summary>The audience's customers who agree to marketing now. Drop buyers are those with a completed order.</summary>
    private async Task<List<Person>> PeopleAsync(MarketingAudience audience, Guid? dropId, CancellationToken cancellationToken)
    {
        if (audience == MarketingAudience.AllSubscribers)
        {
            return await db.Customers.AsNoTracking()
                .Where(c => c.MarketingConsentAt != null)
                .OrderBy(c => c.Email)
                .Select(c => new Person(c.Id, c.Name, c.Email))
                .ToListAsync(cancellationToken);
        }

        var buyers = await drops.GetBuyersAsync(dropId!.Value, cancellationToken);
        return buyers
            .Where(b => b.MarketingConsentAt is not null)
            .OrderBy(b => b.Email)
            .Select(b => new Person(b.CustomerId, b.Name, b.Email))
            .ToList();
    }

    private static MarketingContent Content(Checked email) => new(email.Subject, email.Body, email.DropId, email.DropName);
}
