namespace SilvanoCommerce.Infrastructure.Email;

public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>"Smtp", "AzureCommunicationServices", or empty (sending fails with a clear error).</summary>
    public string Provider { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "Silvano Commerce";

    public SmtpOptions Smtp { get; set; } = new();
    public AzureCommunicationServicesOptions AzureCommunicationServices { get; set; } = new();

    public class SmtpOptions
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 25;
        public string? Username { get; set; }
        public string? Password { get; set; }
    }

    public class AzureCommunicationServicesOptions
    {
        public string ConnectionString { get; set; } = string.Empty;
    }
}
