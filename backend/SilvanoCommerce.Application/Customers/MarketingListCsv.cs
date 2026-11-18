using System.Globalization;
using System.Text;

namespace SilvanoCommerce.Application.Customers;

/// <summary>One row of a marketing list: someone who agreed to hear from the store, and when.</summary>
public record MarketingListRow(string Name, string Email, DateTime ConsentGivenAt);

/// <summary>
/// Builds the marketing list CSV (name, email, when they agreed) that owners download for a mailing tool. Cells a
/// spreadsheet would treat as a formula are prefixed with an apostrophe, so a customer's name can't run anything when
/// the file is opened.
/// </summary>
public static class MarketingListCsv
{
    public const string Header = "Name,Email,Consent given (UTC)";

    public static string Build(IEnumerable<MarketingListRow> rows)
    {
        var csv = new StringBuilder();
        csv.Append(Header).Append("\r\n");
        foreach (var row in rows)
        {
            csv.Append(Cell(row.Name)).Append(',')
               .Append(Cell(row.Email)).Append(',')
               .Append(Cell(row.ConsentGivenAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)))
               .Append("\r\n");
        }
        return csv.ToString();
    }

    /// <summary>A CSV cell: quoted, quotes doubled, and a leading = + - @ (or tab/return) neutralised.</summary>
    public static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
        {
            value = "'" + value;
        }
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
