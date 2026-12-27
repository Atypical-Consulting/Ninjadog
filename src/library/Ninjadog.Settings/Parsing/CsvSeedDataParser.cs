namespace Ninjadog.Settings.Parsing;

/// <summary>
/// Parses CSV files into seed data dictionaries for entity seeding.
/// </summary>
internal static class CsvSeedDataParser
{
    internal static List<Dictionary<string, object>> ParseCsvFile(string csvPath, string? basePath)
    {
        var resolvedPath = basePath is not null
            ? Path.Combine(basePath, csvPath)
            : csvPath;

        string[] lines;
        try
        {
            lines = File.ReadAllLines(resolvedPath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new InvalidOperationException($"Seed data CSV file not found: '{resolvedPath}'.", ex);
        }

        if (lines.Length == 0)
        {
            throw new InvalidOperationException($"Seed data CSV file '{csvPath}' is empty.");
        }

        var headers = ParseCsvLine(lines[0]);
        var seedData = new List<Dictionary<string, object>>();

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            var values = ParseCsvLine(line);
            if (values.Length != headers.Length)
            {
                throw new InvalidOperationException($"Seed data CSV file '{csvPath}' row {i + 1} has {values.Length} fields but header has {headers.Length}.");
            }

            var row = new Dictionary<string, object>();
            for (var j = 0; j < headers.Length; j++)
            {
                // Kept as text: the property type says what "007" or "true" means. An empty cell is left out, like null in JSON.
                if (values[j].Length > 0)
                {
                    row[headers[j]] = values[j];
                }
            }

            seedData.Add(row);
        }

        return seedData;
    }

    private static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    fields.Add(current.ToString().Trim());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
        }

        fields.Add(current.ToString().Trim());

        return [.. fields];
    }
}
