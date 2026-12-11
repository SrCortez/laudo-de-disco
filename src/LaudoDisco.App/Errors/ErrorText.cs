using LaudoDisco.Core.Leitura;

namespace LaudoDisco.App.Errors;

/// <summary>O que o programa fazia quando o erro aconteceu: decide o "O que esta a salvo".</summary>
public enum Ocasiao
{
    /// <summary>Lendo ou julgando os discos (e erro inesperado em geral): o programa so le os discos.</summary>
    Leitura,

    /// <summary>Gravando o arquivo da leitura escolhido pelo usuario.</summary>
    SalvarArquivo,

    /// <summary>Abrindo um arquivo de leitura ou relatorio.</summary>
    AbrirArquivo,
}

/// <summary>Turns an exception into the four parts for the user: what was happening (the caller's phrase), what is safe, and what to do.</summary>
public static class ErrorText
{
    public static ErrorInfo For(Exception e, string what, Ocasiao ocasiao = Ocasiao.Leitura) =>
        new(what, SafeFor(ocasiao), DoFor(e), DetailsOf(e));

    /// <summary>Always something true to say: the program never writes to the disks, and a file error only touches that file.</summary>
    private static string SafeFor(Ocasiao ocasiao) => ocasiao switch
    {
        Ocasiao.SalvarArquivo => Strings.Error_SafeSalvar,
        Ocasiao.AbrirArquivo => Strings.Error_SafeAbrir,
        _ => Strings.Error_SafeLeitura,
    };

    /// <summary>Type, message, stack and the inner exceptions (often the real cause): the only part that keeps the technical text.</summary>
    internal static string DetailsOf(Exception e) => e.ToString().TrimEnd();

    /// <summary>
    /// True when the exception was thrown by this program's own code, whose messages are in the program language: the BCL and WPF throw the
    /// same types with English messages, and those must stay in the details.
    /// </summary>
    private static bool ThrownByOurCode(Exception e) =>
        e.TargetSite?.DeclaringType?.Assembly.GetName().Name is "LaudoDisco.Core" or "LaudoDisco.Leitura" or "LaudoDisco.App";

    /// <summary>
    /// True when the exception's message is already ours, in the program language, and says what to do: a reading failure
    /// (<see cref="ErroDeLeitura"/>, always written by us) and the usual types when our own code threw them
    /// (a file of readings or rules that is not in the expected format, for instance).
    /// </summary>
    internal static bool HasOwnText(Exception e) =>
        e is ErroDeLeitura
        || (e is FormatException or InvalidOperationException or InvalidDataException or IOException
            && !string.IsNullOrWhiteSpace(e.Message) && ThrownByOurCode(e));

    private static string DoFor(Exception e)
    {
        // A reading failure with a code is put together in the language in use now (it may have been made in the other one).
        if (e is ErroDeLeitura { Texto: { } codificado } && codificado.TentarMontar() is { } noIdioma) return noIdioma;
        if (HasOwnText(e)) return e.Message;

        switch ((uint)e.HResult)
        {
            case 0x80070070 or 0x80070027: return Strings.Error_DoDiskFull;
            case 0x80070020 or 0x80070021: return Strings.Error_DoInUse;
            case 0x80070015 or 0x8007001F or 0x80070079 or 0x800701B1: return Strings.Error_DoDeviceGone;
        }

        return e switch
        {
            DriveNotFoundException => Strings.Error_DoDeviceGone,
            FileNotFoundException or DirectoryNotFoundException => Strings.Error_DoFileGone,
            UnauthorizedAccessException => Strings.Error_DoNoPermission,
            PathTooLongException => Strings.Error_DoPathTooLong,
            _ => Strings.Error_DoUnknown,
        };
    }
}
