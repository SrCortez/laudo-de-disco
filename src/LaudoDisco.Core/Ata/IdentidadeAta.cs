using System.Text;

namespace LaudoDisco.Core.Ata;

/// <summary>Formato fisico informado pelo disco (palavra 168 do IDENTIFY_DEVICE).</summary>
public enum FormatoFisico { NaoInformado, Polegadas525, Polegadas35, Polegadas25, Polegadas18, Outro }

/// <summary>Identidade de um disco ATA, lida do bloco IDENTIFY_DEVICE de 512 bytes (somente leitura).</summary>
public sealed record IdentidadeAta(
    string Modelo, string Serie, string Firmware, ulong Setores,
    int? RotacaoRpm, bool EhSsd, FormatoFisico Formato, bool SmartSuportado, bool SmartLigado)
{
    public const int Tamanho = 512;

    public static IdentidadeAta Ler(ReadOnlySpan<byte> bloco512)
    {
        if (bloco512.Length != Tamanho)
            throw new ArgumentException($"O bloco IDENTIFY_DEVICE deve ter {Tamanho} bytes.", nameof(bloco512));

        var setores = Palavra(bloco512, 100) | (ulong)Palavra(bloco512, 101) << 16
                    | (ulong)Palavra(bloco512, 102) << 32 | (ulong)Palavra(bloco512, 103) << 48;
        if (setores == 0)
            setores = Palavra(bloco512, 60) | (ulong)Palavra(bloco512, 61) << 16;

        var rotacao = Palavra(bloco512, 217);
        var ehSsd = rotacao == 0x0001;
        int? rpm = rotacao is >= 0x0401 and <= 0xFFFE ? rotacao : null;

        var formato = (Palavra(bloco512, 168) & 0xF) switch
        {
            0 => FormatoFisico.NaoInformado,
            1 => FormatoFisico.Polegadas525,
            2 => FormatoFisico.Polegadas35,
            3 => FormatoFisico.Polegadas25,
            4 => FormatoFisico.Polegadas18,
            _ => FormatoFisico.Outro,
        };

        return new IdentidadeAta(
            Texto(bloco512, 27, 20), Texto(bloco512, 10, 10), Texto(bloco512, 23, 4),
            setores, rpm, ehSsd, formato,
            (Palavra(bloco512, 82) & 1) != 0, (Palavra(bloco512, 85) & 1) != 0);
    }

    internal static ushort Palavra(ReadOnlySpan<byte> bloco, int indice) =>
        (ushort)(bloco[indice * 2] | bloco[indice * 2 + 1] << 8);

    /// <summary>Texto ATA: cada palavra guarda o primeiro caractere no byte alto.</summary>
    private static string Texto(ReadOnlySpan<byte> bloco, int primeiraPalavra, int palavras)
    {
        var sb = new StringBuilder(palavras * 2);
        for (var i = 0; i < palavras; i++)
        {
            var p = Palavra(bloco, primeiraPalavra + i);
            sb.Append((char)(p >> 8)).Append((char)(p & 0xFF));
        }
        return sb.ToString().Trim(' ', '\0');
    }
}
