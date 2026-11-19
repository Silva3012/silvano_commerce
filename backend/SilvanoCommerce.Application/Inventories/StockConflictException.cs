namespace SilvanoCommerce.Application.Inventories;

/// <summary>
/// The stock isn't there (any more) for what was asked: an order for more than is left, an item that sold out while
/// the shopper was checking out, reopening a cancelled order whose stock has since sold, or a stock change that
/// clashed with an order. The API answers 409 Conflict with this message, which is written for whoever sees it.
/// </summary>
public class StockConflictException(string message) : Exception(message)
{
    /// <summary>
    /// How many times an operation that changes stock is tried when its stock changed under it. Each clash has one
    /// winner, so a burst of shoppers for one item (a ticket release) needs several rounds, spread by
    /// <see cref="RetryDelay"/>, before everyone has either got stock or found it gone.
    /// </summary>
    public const int MaxAttempts = 8;

    /// <summary>A short random wait before the next attempt, longer each time, so clashing requests don't clash again.</summary>
    public static TimeSpan RetryDelay(int attempt) => TimeSpan.FromMilliseconds(Random.Shared.Next(5, 20 * attempt));

    public const string Busy = "Lots of people are ordering this right now. Please try again.";
}
