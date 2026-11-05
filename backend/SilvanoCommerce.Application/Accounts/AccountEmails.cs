using SilvanoCommerce.Application.Email;

namespace SilvanoCommerce.Application.Accounts;

/// <summary>The account emails, all built on the shared <see cref="EmailLayout"/>.</summary>
public static class AccountEmails
{
    public static EmailMessage VerifyNewStore(string to, string storeName, string link) => EmailLayout.Build(
        to,
        $"Confirm your email to open {storeName}",
        $"Welcome to Silvano Commerce",
        [
            $"Thanks for creating {storeName}. Confirm this is your email address to open your store and sign in.",
            "This link works once and expires in 24 hours.",
        ],
        new EmailAction("Confirm email and open store", link),
        "Didn't sign up? You can ignore this email; the store won't be created.");

    public static EmailMessage StaffInvite(string to, string storeName, string link) => EmailLayout.Build(
        to,
        $"You've been invited to help run {storeName}",
        $"Join {storeName}",
        [
            $"You've been invited to {storeName} as staff. You'll be able to manage products, stock and orders.",
            "Set a password to accept. This link works once and expires in 7 days.",
        ],
        new EmailAction("Accept invite", link),
        "Not expecting this? You can ignore this email.");

    public static EmailMessage PasswordReset(string to, string storeName, string link) => EmailLayout.Build(
        to,
        $"Reset your {storeName} password",
        "Reset your password",
        [
            $"Someone asked to reset the password for your {storeName} admin account.",
            "This link works once and expires in 1 hour.",
        ],
        new EmailAction("Choose a new password", link),
        "Didn't ask for this? You can ignore this email; your password won't change.");

    public static EmailMessage CustomerSetPassword(string to, string storeName, string link) => EmailLayout.Build(
        to,
        $"Finish creating your {storeName} account",
        "Create your account",
        [
            $"Choose a password to finish creating your {storeName} account. You'll be able to see your orders, including any you've already placed with this email.",
            "This link works once and expires in 24 hours.",
        ],
        new EmailAction("Choose a password", link),
        "Didn't ask for an account? You can ignore this email; nothing will be created.");

    public static EmailMessage CustomerAccountExists(string to, string storeName, string link) => EmailLayout.Build(
        to,
        $"You already have a {storeName} account",
        "You already have an account",
        [
            $"Someone tried to create a {storeName} account with this email, but you already have one. You can sign in with your existing password.",
            "Forgotten it? Use this link to choose a new one. It works once and expires in 1 hour.",
        ],
        new EmailAction("Choose a new password", link),
        "Didn't try to sign up? You can ignore this email; nothing has changed.");

    public static EmailMessage CustomerPasswordReset(string to, string storeName, string link) => EmailLayout.Build(
        to,
        $"Reset your {storeName} password",
        "Reset your password",
        [
            $"Someone asked to reset the password for your {storeName} account.",
            "This link works once and expires in 1 hour.",
        ],
        new EmailAction("Choose a new password", link),
        "Didn't ask for this? You can ignore this email; your password won't change.");
}
