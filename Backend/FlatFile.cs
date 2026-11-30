// Backend/FlatFile.cs
namespace Backend;

/// <summary>Shared helpers to read the comma separated flat files of the workshop.</summary>
public static class FlatFile
{
    /// <summary>
    /// Returns the data lines of the file with their 1-based line number.
    /// Blank lines and lines starting with '#' are skipped. Fields are trimmed.
    /// </summary>
    public static IEnumerable<(int LineNumber, string[] Fields, string Raw)> ReadRecords(string path)
    {
        if (!File.Exists(path))
        {
            throw new InputFileException($"No se encontró el archivo '{path}'.");
        }

        int lineNumber = 0;
        foreach (string rawLine in File.ReadLines(path))
        {
            lineNumber++;
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            string[] fields = line.Split(',').Select(f => f.Trim()).ToArray();
            yield return (lineNumber, fields, line);
        }
    }
}
