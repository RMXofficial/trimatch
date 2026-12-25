using System.Globalization;

namespace TriMatch.Api.Services;

public record ExtractedLine(string Sku, string Description, decimal Quantity, decimal UnitPrice);

public record Extraction(
    string Source, string? Number, decimal? Total, List<ExtractedLine> Lines, List<string> Warnings);

/// <summary>
/// Reads the plain-text invoice format: "Invoice: X", "Total: Y" and one
/// "SKU | description | qty | price" row per line. Numbers use a dot as the decimal separator.
/// </summary>
public static class RuleInvoiceParser
{
    public static Extraction Parse(string text)
    {
        string? number = null;
        decimal? total = null;
        var lines = new List<ExtractedLine>();
        var warnings = new List<string>();

        foreach (var row in text.Split('\n', StringSplitOptions.TrimEntries))
        {
            if (row.StartsWith("Invoice:", StringComparison.OrdinalIgnoreCase))
                number = row["Invoice:".Length..].Trim();
            else if (row.StartsWith("Total:", StringComparison.OrdinalIgnoreCase))
                total = TryNumber(row["Total:".Length..], out var value) ? value : null;
            else if (row.Contains('|'))
            {
                var cells = row.Split('|', StringSplitOptions.TrimEntries);
                if (cells[0].Equals("SKU", StringComparison.OrdinalIgnoreCase))
                    continue; // Column headings.

                if (cells.Length == 4 && cells[0] != "" &&
                    TryNumber(cells[2], out var quantity) && TryNumber(cells[3], out var price))
                    lines.Add(new ExtractedLine(cells[0], cells[1], quantity, price));
                else
                    warnings.Add($"Skipped a row that could not be read: {row}");
            }
        }

        if (string.IsNullOrEmpty(number)) warnings.Add("No invoice number found.");
        if (total is null) warnings.Add("No total found.");
        if (lines.Count == 0) warnings.Add("No invoice lines found.");

        return new Extraction("rules", number, total, lines, warnings);
    }

    private static bool TryNumber(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
}
