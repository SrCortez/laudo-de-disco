using System.Globalization;

namespace LaudoDisco.Core.Idiomas;

/// <summary>
/// A escolha de idioma guardada em um arquivo de texto pequeno (<c>idioma.txt</c>, com "pt" ou "en"): ao lado do programa,
/// ou na pasta reserva quando a do programa nao aceita gravacao. Ausente, vazio ou com lixo vale como "sem escolha".
/// </summary>
public static class PreferenciaDeIdioma
{
    public const string NomeDoArquivo = "idioma.txt";

    /// <summary>%LOCALAPPDATA%\LaudoDisco, a mesma pasta do registro de erros.</summary>
    public static string PastaReservaPadrao =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaudoDisco");

    /// <summary>
    /// A escolha guardada: a do arquivo ao lado do programa vale antes da reserva, salvo quando a da reserva e mais nova
    /// (a pasta do programa deixou de aceitar gravacao e a escolha nova foi para a reserva). Pasta em branco e ignorada,
    /// nunca vira a pasta atual. Nunca lanca.
    /// </summary>
    public static Idioma? Ler(string pastaDoPrograma, string pastaReserva)
    {
        var doPrograma = LerDe(pastaDoPrograma);
        var daReserva = LerDe(pastaReserva);
        if (doPrograma is not { } p) return daReserva?.Idioma;
        if (daReserva is not { } r) return p.Idioma;
        return r.Quando > p.Quando ? r.Idioma : p.Idioma;
    }

    static (Idioma Idioma, DateTime Quando)? LerDe(string pasta)
    {
        if (string.IsNullOrWhiteSpace(pasta)) return null;
        try
        {
            var caminho = Path.Combine(pasta, NomeDoArquivo);
            if (!File.Exists(caminho)) return null;
            if (IdiomaDoPrograma.TentarLer(File.ReadAllText(caminho), out var idioma)) return (idioma, File.GetLastWriteTimeUtc(caminho));
        }
        catch (Exception)
        {
            // Pasta ilegivel, caminho invalido, arquivo travado: vale como "sem escolha" naquele lugar.
        }
        return null;
    }

    /// <summary>Guarda a escolha: tenta a pasta do programa, depois a reserva (criando-a). False se nenhuma aceitou.</summary>
    public static bool Gravar(Idioma idioma, string pastaDoPrograma, string pastaReserva)
    {
        var codigo = IdiomaDoPrograma.Codigo(idioma);
        foreach (var (pasta, criar) in new[] { (pastaDoPrograma, false), (pastaReserva, true) })
        {
            if (string.IsNullOrWhiteSpace(pasta)) continue;
            try
            {
                if (criar) Directory.CreateDirectory(pasta);
                File.WriteAllText(Path.Combine(pasta, NomeDoArquivo), codigo);
                return true;
            }
            catch (Exception)
            {
                // Tenta o proximo lugar.
            }
        }
        return false;
    }

    /// <summary>A ordem do desenho: a opcao da linha de comando, a escolha guardada, o idioma do Windows.</summary>
    public static Idioma Resolver(string? opcao, Idioma? guardada, CultureInfo interfaceDoWindows)
    {
        if (IdiomaDoPrograma.TentarLer(opcao, out var daOpcao)) return daOpcao;
        return guardada ?? IdiomaDoPrograma.DoWindows(interfaceDoWindows);
    }
}
