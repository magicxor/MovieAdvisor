using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace MovieAdvisor.McpServer.Formatting;

/// <summary>
/// Renders rows as tab-separated values with a header line. Roughly half the size of the
/// equivalent JSON, because the field names are written once instead of once per row.
/// <para>
/// The delimiter is a tab rather than a comma on purpose: movie titles and genre names contain
/// commas and quotes but never tabs, so in practice no value ever needs quoting. When one does,
/// CsvHelper quotes it by the usual RFC 4180 rules — which is the reason to use the library
/// here instead of joining strings by hand.
/// </para>
/// </summary>
internal static class TsvFormatter
{
    private static readonly CsvConfiguration Configuration = new(CultureInfo.InvariantCulture)
    {
        Delimiter = "\t",
        NewLine = "\n",
    };

    /// <summary>
    /// Writes a header line followed by one line per row. Returns an empty string for an empty
    /// sequence: a lone header would read as a table whose rows went missing.
    /// </summary>
    public static string Write<T>(IReadOnlyCollection<T> rows)
    {
        if (rows.Count == 0)
        {
            return string.Empty;
        }

        using var writer = new StringWriter();
        using (var csv = new CsvWriter(writer, Configuration))
        {
            csv.WriteRecords(rows);
        }

        return writer.ToString().TrimEnd('\n');
    }
}
