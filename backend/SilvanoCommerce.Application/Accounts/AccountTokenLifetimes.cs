namespace SilvanoCommerce.Application.Accounts;

public static class AccountTokenLifetimes
{
    public static readonly TimeSpan StoreVerification = TimeSpan.FromHours(24);
    public static readonly TimeSpan StaffInvite = TimeSpan.FromDays(7);
    public static readonly TimeSpan PasswordReset = TimeSpan.FromHours(1);
    public static readonly TimeSpan CustomerSetPassword = TimeSpan.FromHours(24);
}
