using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Team;

/// <summary>The owner's view of who works in their store: list, invite staff, remove staff.</summary>
public class TeamService(
    IAppDbContext db,
    ITenantContext tenant,
    OneTimeTokenService tokens,
    IEmailSender email,
    IAccountLinks links)
{
    public async Task<List<TeamMemberDto>> GetMembersAsync(CancellationToken cancellationToken = default) =>
        await db.Users
            .OrderBy(u => u.Role).ThenBy(u => u.Email)
            .Select(u => new TeamMemberDto(u.Id, u.Email, u.Role.ToString(), u.PasswordHash == null ? "Invited" : "Active", u.CreatedAt))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Invites someone as staff and emails them a link to set a password. Inviting an address that's
    /// already invited (but hasn't accepted) sends a fresh link and cancels the old one.
    /// </summary>
    public async Task<TeamMemberDto> InviteAsync(InviteStaffRequest request, CancellationToken cancellationToken = default)
    {
        var address = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == address, cancellationToken);
        if (user is { PasswordHash: not null })
        {
            throw new ValidationException("That person is already on the team.");
        }
        if (user is null)
        {
            user = new User { Id = Guid.NewGuid(), Email = address, Role = UserRole.Staff };
            db.Users.Add(user);
        }

        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        var store = await db.Stores.SingleAsync(s => s.Id == storeId, cancellationToken);
        var token = await tokens.AddAsync(storeId, OneTimeTokenPurpose.StaffInvite, user.Id, AccountTokenLifetimes.StaffInvite, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // If this throws, the invite stays listed as pending and the owner can send it again.
        await email.SendAsync(AccountEmails.StaffInvite(address, store.Name, links.StaffInvite(store.Slug, token)), cancellationToken);

        return new TeamMemberDto(user.Id, user.Email, user.Role.ToString(), "Invited", user.CreatedAt);
    }

    /// <summary>
    /// Removes a staff member (or cancels their pending invite). Their access ends immediately: every
    /// signed-in request checks the user still exists. The owner can't be removed.
    /// </summary>
    public async Task RemoveAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException($"Team member {userId} was not found.");
        if (user.Role == UserRole.Owner)
        {
            throw new ValidationException("The store owner can't be removed.");
        }

        var pendingLinks = await db.OneTimeTokens.Where(t => t.SubjectId == user.Id && t.UsedAt == null).ToListAsync(cancellationToken);
        db.OneTimeTokens.RemoveRange(pendingLinks);
        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken);
    }
}
