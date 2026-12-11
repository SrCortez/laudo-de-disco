using System.Text;

namespace LaudoDisco.Core.Nvme;

/// <summary>Identidade de um disco NVMe, lida do bloco Identify Controller de 4096 bytes (somente leitura).</summary>
public sealed record IdentidadeNvme(string Modelo, string Serie, string Firmware)
{
    public const int Tamanho = 4096;

    public static IdentidadeNvme Ler(ReadOnlySpan<byte> bloco4096)
    {
        if (bloco4096.Length != Tamanho)
            throw new ArgumentException($"O bloco Identify Controller deve ter {Tamanho} bytes.", nameof(bloco4096));

        return new IdentidadeNvme(
            Texto(bloco4096[24..64]), Texto(bloco4096[4..24]), Texto(bloco4096[64..72]));
    }

    private static string Texto(ReadOnlySpan<byte> bytes) =>
        Encoding.ASCII.GetString(bytes).Trim(' ', '\0');
}
