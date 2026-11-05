using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Team;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Accounts
{
    public class TeamServiceTests
    {
        private readonly AccountTestKit _kit = new();

        [Fact]
        public async Task Invite_CreatesAnInvitedStaffMember_AndEmailsTheLink()
        {
            await _kit.AddStoreWithOwnerAsync();

            var member = await _kit.Team().InviteAsync(new InviteStaffRequest(" New.Staff@Crumb.test "));

            Assert.Equal("new.staff@crumb.test", member.Email);
            Assert.Equal("Staff", member.Role);
            Assert.Equal("Invited", member.Status);
            var user = await _kit.Db.Users.SingleAsync(u => u.Id == member.Id);
            Assert.Null(user.PasswordHash);
            var email = Assert.Single(_kit.Email.Sent);
            Assert.Contains("https://shop.test/s/crumb-and-co/admin/accept-invite?token=", email.TextBody);
        }

        [Fact]
        public async Task Invite_SameAddressAgain_SendsAFreshLinkAndCancelsTheOldOne()
        {
            await _kit.AddStoreWithOwnerAsync();
            await _kit.Team().InviteAsync(new InviteStaffRequest("new.staff@crumb.test"));
            var first = _kit.LastLinkToken();
            await _kit.Team().InviteAsync(new InviteStaffRequest("new.staff@crumb.test"));
            var second = _kit.LastLinkToken();

            Assert.Equal(2, await _kit.Db.Users.CountAsync());
            Assert.Null(await _kit.Accounts().AcceptInviteAsync(first, "staff-password-1"));
            Assert.NotNull(await _kit.Accounts().AcceptInviteAsync(second, "staff-password-1"));
        }

        [Fact]
        public async Task Invite_ExistingMember_IsRejected()
        {
            var (_, owner) = await _kit.AddStoreWithOwnerAsync();

            await Assert.ThrowsAsync<ValidationException>(() => _kit.Team().InviteAsync(new InviteStaffRequest(owner.Email)));
            Assert.Empty(_kit.Email.Sent);
        }

        [Fact]
        public async Task Invite_WhenEmailFails_KeepsThePendingInviteSoItCanBeResent()
        {
            await _kit.AddStoreWithOwnerAsync();
            _kit.Email.Fail = true;

            await Assert.ThrowsAsync<EmailUnavailableException>(() => _kit.Team().InviteAsync(new InviteStaffRequest("new.staff@crumb.test")));

            var members = await _kit.Team().GetMembersAsync();
            Assert.Contains(members, m => m.Email == "new.staff@crumb.test" && m.Status == "Invited");
        }

        [Fact]
        public async Task GetMembers_ListsOwnerFirstWithStatuses()
        {
            await _kit.AddStoreWithOwnerAsync();
            await _kit.Team().InviteAsync(new InviteStaffRequest("new.staff@crumb.test"));

            var members = await _kit.Team().GetMembersAsync();

            Assert.Collection(members,
                m => { Assert.Equal("Owner", m.Role); Assert.Equal("Active", m.Status); },
                m => { Assert.Equal("Staff", m.Role); Assert.Equal("Invited", m.Status); });
        }

        [Fact]
        public async Task Remove_Staff_DeletesThemAndTheirPendingLinks()
        {
            await _kit.AddStoreWithOwnerAsync();
            var member = await _kit.Team().InviteAsync(new InviteStaffRequest("new.staff@crumb.test"));

            await _kit.Team().RemoveAsync(member.Id);

            Assert.False(await _kit.Db.Users.AnyAsync(u => u.Id == member.Id));
            Assert.False(await _kit.Db.OneTimeTokens.AnyAsync(t => t.SubjectId == member.Id));
        }

        [Fact]
        public async Task Remove_Owner_IsRejected()
        {
            var (_, owner) = await _kit.AddStoreWithOwnerAsync();

            await Assert.ThrowsAsync<ValidationException>(() => _kit.Team().RemoveAsync(owner.Id));
            Assert.Equal(UserRole.Owner, (await _kit.Db.Users.SingleAsync()).Role);
        }

        [Fact]
        public async Task Remove_Unknown_Throws()
        {
            await _kit.AddStoreWithOwnerAsync();

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _kit.Team().RemoveAsync(Guid.NewGuid()));
        }
    }
}
