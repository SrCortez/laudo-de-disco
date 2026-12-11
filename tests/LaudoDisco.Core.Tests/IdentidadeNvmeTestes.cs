using System.Text;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests;

public class IdentidadeNvmeTestes
{
    internal static byte[] BlocoSintetico()
    {
        var bloco = new byte[4096];
        Escrever(bloco, 4, 20, "SERIEFALSA123");
        Escrever(bloco, 24, 40, "Modelo Falso NVMe 1TB");
        Escrever(bloco, 64, 8, "FW1.0");
        return bloco;
    }

    private static void Escrever(byte[] bloco, int inicio, int tamanho, string texto) =>
        Encoding.ASCII.GetBytes(texto.PadRight(tamanho)).CopyTo(bloco, inicio);

    [Fact]
    public void Le_serie_modelo_e_firmware_sem_espacos_de_preenchimento()
    {
        var id = IdentidadeNvme.Ler(BlocoSintetico());
        Assert.Equal("SERIEFALSA123", id.Serie);
        Assert.Equal("Modelo Falso NVMe 1TB", id.Modelo);
        Assert.Equal("FW1.0", id.Firmware);
    }

    [Fact]
    public void Bloco_NVMe_de_tamanho_errado_lanca_ArgumentException() =>
        Assert.Throws<ArgumentException>(() => IdentidadeNvme.Ler(new byte[512]));

    [Fact]
    public void Anonimizador_NVMe_com_tamanho_errado_lanca_ArgumentException() =>
        Assert.Throws<ArgumentException>(() => Anonimizador.IdentifyNvme(new byte[512], 1));

    [Fact]
    public void Identidade_ATA_com_tamanho_errado_lanca_ArgumentException() =>
        Assert.Throws<ArgumentException>(() => IdentidadeAta.Ler(new byte[4096]));

    [Fact]
    public void Saude_NVMe_com_tamanho_errado_lanca_ArgumentException() =>
        Assert.Throws<ArgumentException>(() => SaudeNvme.Ler(new byte[4096]));

    [Fact]
    public void Anonimizador_ATA_com_tamanho_errado_lanca_ArgumentException() =>
        Assert.Throws<ArgumentException>(() => Anonimizador.IdentifyAta(new byte[4096], 1));
}
