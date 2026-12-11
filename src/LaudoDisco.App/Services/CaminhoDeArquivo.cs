namespace LaudoDisco.App.Services;

/// <summary>
/// Reconhece, so pelo texto, o caminho que nao e de um arquivo comum e sim de um disco, volume ou aparelho
/// (<c>\\.\PhysicalDrive0</c>, <c>\\.\C:</c>, <c>\\?\GLOBALROOT\...</c>, <c>CON</c>, <c>NUL</c>, <c>COM1</c>...). Abrir ou
/// salvar nesses caminhos poria o programa em contato direto com o aparelho: eles sao recusados antes de qualquer acesso.
/// </summary>
public static class CaminhoDeArquivo
{
    private static readonly HashSet<string> NomesReservados = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "CLOCK$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    public static bool EhDeDispositivo(string caminho)
    {
        if (string.IsNullOrWhiteSpace(caminho)) return false;
        var c = caminho.Trim().Replace('/', '\\');

        // \\.\algo: sempre um aparelho (disco, volume, porta).
        if (c.StartsWith(@"\\.\", StringComparison.Ordinal)) return true;

        // \\?\: so e arquivo quando continua com uma letra de unidade ou com UNC\ (caminho longo comum).
        if (c.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            var resto = c[4..];
            var unidade = resto.Length >= 3 && char.IsAsciiLetter(resto[0]) && resto[1] == ':' && resto[2] == '\\';
            if (!unidade && !resto.StartsWith(@"UNC\", StringComparison.OrdinalIgnoreCase)) return true;
            c = resto;
        }

        // CON, NUL, COM1... valem como aparelho em qualquer pasta, com ou sem extensao.
        var nome = c[(c.LastIndexOf('\\') + 1)..].TrimEnd(' ', '.');
        var ponto = nome.IndexOf('.');
        var semExtensao = (ponto >= 0 ? nome[..ponto] : nome).TrimEnd(' ');
        return NomesReservados.Contains(semExtensao);
    }
}
