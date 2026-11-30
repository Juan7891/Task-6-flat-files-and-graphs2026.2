// Backend/InputFileException.cs
namespace Backend;

/// <summary>
/// Raised when an input file (or the starting position) is not valid.
/// The message is in Spanish because it is shown to the end user.
/// </summary>
public class InputFileException : Exception
{
    public string? FilePath { get; }
    public int? LineNumber { get; }

    public InputFileException(string message, string? filePath = null, int? lineNumber = null)
        : base(BuildMessage(message, filePath, lineNumber))
    {
        FilePath = filePath;
        LineNumber = lineNumber;
    }

    private static string BuildMessage(string message, string? filePath, int? lineNumber)
    {
        if (filePath is null) return message;
        string where = lineNumber is null ? filePath : $"{filePath}, línea {lineNumber}";
        return $"[{where}] {message}";
    }
}

