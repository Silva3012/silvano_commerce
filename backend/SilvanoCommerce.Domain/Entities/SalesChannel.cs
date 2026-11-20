namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// Where an order came from, taken from a tagged link (?ch=whatsapp) the shopper followed before ordering. Web means
    /// no tag. It's what the shopper's browser reported, so it's an attribution hint, never something rules depend on.
    /// </summary>
    public enum SalesChannel
    {
        Web,
        WhatsApp,
        Instagram,
        TikTok,
        Other,
    }
}
