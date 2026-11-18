namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>Who a marketing email goes to. Either way, only customers who agreed to marketing.</summary>
    public enum MarketingAudience
    {
        /// <summary>Every customer of the store who agreed to news and offers.</summary>
        AllSubscribers,

        /// <summary>The customers who agreed and have a completed order for one of a drop's products.</summary>
        DropBuyers,
    }

    /// <summary>
    /// An email the store's owner sent to customers who agreed to marketing. The people it goes to are fixed when it's
    /// sent (one <see cref="MarketingEmailRecipient"/> each) and a background worker sends to them gradually.
    /// </summary>
    public class MarketingEmail : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Subject { get; set; } = string.Empty;

        /// <summary>Plain text, never HTML: paragraphs separated by blank lines.</summary>
        public string Body { get; set; } = string.Empty;

        public MarketingAudience Audience { get; set; }

        /// <summary>The drop whose buyers it went to. Null for all subscribers, or once the drop is deleted.</summary>
        public Guid? DropId { get; set; }

        /// <summary>The drop's name when sent, so the history still reads after the drop is renamed or deleted.</summary>
        public string? DropName { get; set; }

        public Guid? SentByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<MarketingEmailRecipient> Recipients { get; set; } = [];
    }

    public enum MarketingRecipientStatus
    {
        /// <summary>Waiting to be sent (also after a failed attempt, until <c>NextAttemptAt</c>).</summary>
        Pending,

        /// <summary>Claimed by a worker that's sending it now.</summary>
        Sending,

        Sent,

        /// <summary>Not sent: they withdrew consent (or their record went) between sending and their turn.</summary>
        Skipped,

        /// <summary>Gave up after repeated failures.</summary>
        Failed,
    }

    /// <summary>One person a marketing email goes to, and how far their copy has got.</summary>
    public class MarketingEmailRecipient : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public Guid MarketingEmailId { get; set; }
        public MarketingEmail MarketingEmail { get; set; } = null!;
        public Guid CustomerId { get; set; }

        // Copied when sent, so the history shows who it went to even if the customer's details change.
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// A concurrency token: claiming a recipient changes Pending to Sending, so when two workers (API replicas) try
        /// to claim the same one, the second save fails and only one sends.
        /// </summary>
        public MarketingRecipientStatus Status { get; set; } = MarketingRecipientStatus.Pending;

        public int Attempts { get; set; }
        public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
        public DateTime? ClaimedAt { get; set; }
        public DateTime? SentAt { get; set; }
        public string? LastError { get; set; }
    }
}
