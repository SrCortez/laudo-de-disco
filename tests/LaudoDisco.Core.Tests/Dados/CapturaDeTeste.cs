using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests;

/// <summary>Carrega as capturas reais sem serie guardadas em Dados/capturas.</summary>
public static class CapturaDeTeste
{
    public static Captura Carregar(string arquivo) =>
        Captura.DeJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "capturas", arquivo)));

    /// <summary>
    /// O disco da captura cujo modelo de identidade (ATA ou NVMe) e igual a <paramref name="modelo"/>.
    /// Lanca <see cref="InvalidOperationException"/> dizendo o que procurou e o que a captura tem.
    /// </summary>
    public static DiscoCapturado Disco(string arquivo, string modelo)
    {
        var captura = Carregar(arquivo);
        var achado = captura.Discos.FirstOrDefault(d => ModeloDe(d) == modelo);
        return achado ?? throw new InvalidOperationException(
            $"Nenhum disco com o modelo \"{modelo}\" em {arquivo}. Modelos da captura: " +
            string.Join(", ", captura.Discos.Select(d => $"\"{ModeloDe(d)}\"")) + ".");
    }

    static string? ModeloDe(DiscoCapturado d)
    {
        if (d.Identify is not null) return IdentidadeAta.Ler(Convert.FromHexString(d.Identify)).Modelo;
        if (d.NvmeIdentify is not null) return IdentidadeNvme.Ler(Convert.FromHexString(d.NvmeIdentify)).Modelo;
        return null;
    }
}
