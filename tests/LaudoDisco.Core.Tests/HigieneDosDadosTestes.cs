using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Importacao;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// Nenhum arquivo de teste traz serie real. Os arquivos sao descobertos nas pastas (nao ha lista fixa): um relatorio
/// ou uma captura nova com serie real faz este teste falhar.
/// </summary>
public class HigieneDosDadosTestes
{
    const string Trocada = "SERIE-TROCADA-";

    static string Pasta(string nome) => Path.Combine(AppContext.BaseDirectory, "Dados", nome);

    public static TheoryData<string> Relatorios() => Arquivos("relatorios", "*.txt");

    public static TheoryData<string> Capturas() => Arquivos("capturas", "*.json");

    static TheoryData<string> Arquivos(string pasta, string padrao)
    {
        var dados = new TheoryData<string>();
        foreach (var arquivo in Directory.GetFiles(Pasta(pasta), padrao).Order(StringComparer.Ordinal))
            dados.Add(Path.GetFileName(arquivo));
        return dados;
    }

    [Fact]
    public void As_pastas_de_dados_tem_arquivos()
    {
        Assert.NotEmpty(Relatorios());
        Assert.NotEmpty(Capturas());
    }

    static void SerieTrocadaOuVazia(string serie, string onde) =>
        Assert.True(serie.Length == 0 || serie.StartsWith(Trocada, StringComparison.Ordinal),
            $"{onde}: a série não começa com {Trocada}");

    /// <summary>Confere a identidade ATA (serie nas palavras 10 a 19, WWN zerado nas 108 a 111) e a NVMe (bytes 4 a 23).</summary>
    static void ConferirDisco(DiscoCapturado disco, string onde)
    {
        SerieTrocadaOuVazia(disco.Windows.Serie, $"{onde}, série do Windows");
        if (disco.Identify is not null)
        {
            var bloco = Convert.FromHexString(disco.Identify);
            Assert.Equal(IdentidadeAta.Tamanho, bloco.Length);
            SerieTrocadaOuVazia(IdentidadeAta.Ler(bloco).Serie, $"{onde}, identidade ATA");
            Assert.True(bloco.AsSpan(216, 8).ToArray().All(b => b == 0), $"{onde}: WWN (palavras 108 a 111) não está zerado");
        }
        if (disco.NvmeIdentify is not null)
        {
            var bloco = Convert.FromHexString(disco.NvmeIdentify);
            Assert.Equal(IdentidadeNvme.Tamanho, bloco.Length);
            SerieTrocadaOuVazia(IdentidadeNvme.Ler(bloco).Serie, $"{onde}, identidade NVMe");
        }
    }

    [Theory]
    [MemberData(nameof(Relatorios))]
    public void Relatorio_de_teste_nao_tem_serie_real(string nome)
    {
        var texto = File.ReadAllText(Path.Combine(Pasta("relatorios"), nome));
        foreach (var linha in texto.Replace("\r", "").Split('\n'))
        {
            var t = linha.TrimStart();
            if (!t.StartsWith("Serial Number :", StringComparison.Ordinal)) continue;
            SerieTrocadaOuVazia(t["Serial Number :".Length..].Trim(), $"{nome}, linha Serial Number");
        }

        var captura = RelatorioCrystalDiskInfo.Ler(texto);
        for (var i = 0; i < captura.Discos.Count; i++) ConferirDisco(captura.Discos[i], $"{nome}, disco {i + 1}");
    }

    [Theory]
    [MemberData(nameof(Capturas))]
    public void Captura_de_teste_nao_tem_serie_real(string nome)
    {
        var captura = Captura.DeJson(File.ReadAllText(Path.Combine(Pasta("capturas"), nome)));
        for (var i = 0; i < captura.Discos.Count; i++) ConferirDisco(captura.Discos[i], $"{nome}, disco {i + 1}");
    }
}
