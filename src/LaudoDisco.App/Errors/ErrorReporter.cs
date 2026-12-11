using LaudoDisco.App.Services;

namespace LaudoDisco.App.Errors;

/// <summary>
/// The two things a screen does with an exception it did not expect: write it to the record and tell the user in four parts.
/// A screen never builds text from the exception itself: only <see cref="ErrorText"/> does.
/// </summary>
public static class ErrorReporter
{
    /// <summary>Writes the record and returns the four parts.</summary>
    public static ErrorInfo Record(Exception e, string what, Ocasiao ocasiao = Ocasiao.Leitura)
    {
        var info = ErrorText.For(e, what, ocasiao);
        ErrorLog.Default.Write(info, e);
        return info;
    }

    /// <summary>Writes the record and opens the error window.</summary>
    public static ErrorInfo Show(IDialogos dialogs, Exception e, string what, Ocasiao ocasiao = Ocasiao.Leitura)
    {
        var info = Record(e, what, ocasiao);
        dialogs.MostrarErro(info);
        return info;
    }

    /// <summary>
    /// The text of a banner for an exception the screen knew could happen: <paramref name="text"/> (already in Portuguese, with its
    /// own advice) plus what the translator knows to do about it. An exception with a message of ours says it all by itself.
    /// The failure is written to the record, with the exception, so nothing is lost.
    /// </summary>
    public static string Banner(Exception e, string text, Ocasiao ocasiao = Ocasiao.Leitura)
    {
        var info = Record(e, text, ocasiao);
        if (ErrorText.HasOwnText(e)) return info.Do;
        // The advice is not said twice when the screen's own text already ends with it.
        return info.Do == Strings.Error_DoUnknown || text.Contains(info.Do, StringComparison.Ordinal) ? text : $"{text} {info.Do}";
    }
}
