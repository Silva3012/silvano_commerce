using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Team;

/// <param name="Status">"Active", or "Invited" until they accept and set a password.</param>
public record TeamMemberDto(Guid Id, string Email, string Role, string Status, DateTime CreatedAt);

public record InviteStaffRequest([Required, EmailAddress, MaxLength(320)] string Email);
