using System.Text;

namespace LaudoDisco.App.Errors;

/// <summary>
/// The error record: <c>erros.log</c> in the log folder, swapped for <c>erros.1.log</c> above 1 MB. Writing it never throws:
/// a record that cannot be written must not take the program (or the operation that failed) down.
/// </summary>
public sealed class ErrorLog(string folder)
{
    private const long MaxBytes = 1_048_576;
    private const string FileName = "erros.log";
    private const string OldFileName = "erros.1.log";
    private static readonly object Gate = new();
    private static readonly Lazy<ErrorLog> DefaultLog = new(() => new ErrorLog(DefaultFolder()));

    private static ErrorLog? _override;

    public static ErrorLog Default => _override ?? DefaultLog.Value;

    private static string DefaultFolder() => FolderFor(AppContext.BaseDirectory);

    /// <summary>
    /// <c>log</c> next to the program, as in PS2 Kit (the folder can be moved or handed over with its record); when that
    /// place cannot be written (a protected folder), <c>%LOCALAPPDATA%\LaudoDisco\log</c>. Never throws.
    /// </summary>
    internal static string FolderFor(string programDir)
    {
        var portable = Path.Combine(programDir, "log");
        if (CanWrite(portable)) return portable;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaudoDisco", "log");
    }

    private static bool CanWrite(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, $".teste-{Guid.NewGuid():N}");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Tests point the shared record at a folder of their own, so they never write to the real one.</summary>
    internal static void UseFolderForTests(string folder) => _override = new ErrorLog(folder);

    public string Folder { get; } = folder;

    /// <summary>O arquivo do registro por extenso, para mostrar ao usuario onde procurar.</summary>
    public string FilePath => Path.Combine(Folder, FileName);

    public void Write(ErrorInfo info, Exception? e)
    {
        try
        {
            var entry = new StringBuilder()
                .AppendLine(DateTimeOffset.Now.ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture))
                .AppendLine($"Version: {AppInfo.Version}")
                .AppendLine($"What: {info.What}")
                .AppendLine($"Safe: {info.Safe}")
                .AppendLine($"Do: {info.Do}")
                .AppendLine($"Details: {info.Details}");
            // Details usually hold the whole exception already, inner ones included (see ErrorText): it is written once.
            if (e?.ToString().TrimEnd() is { } full && !info.Details.Contains(full, StringComparison.Ordinal)) entry.AppendLine($"Exception: {full}");
            entry.AppendLine(new string('-', 60));
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, FileName);
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes) File.Move(path, Path.Combine(Folder, OldFileName), overwrite: true);
                File.AppendAllText(path, entry.ToString(), new UTF8Encoding(false));
            }
        }
        catch (Exception)
        {
            // Deliberately swallowed: see the class summary.
        }
    }
}
