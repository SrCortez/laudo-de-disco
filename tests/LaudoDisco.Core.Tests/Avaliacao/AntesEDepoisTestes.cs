using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests.Avaliacao;

public class AntesEDepoisTestes
{
    /// <summary>HD limpo de 2,5" (o Hitachi 160 com estado geral Bom e C1 baixado), com os contadores pedidos.</summary>
    static DiscoCapturado Hd(ulong realocados = 0, ulong pendentes = 0, ulong incorrigiveis = 0, ulong bb = 0, ulong crc = 0)
    {
        var d = DiscoDeTeste.Com(DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom }, 0xC1, bruto: 1_000);
        d = DiscoDeTeste.Com(d, 0x05, bruto: realocados);
        d = DiscoDeTeste.Com(d, 0xC5, bruto: pendentes);
        d = DiscoDeTeste.Com(d, 0xC6, bruto: incorrigiveis);
        d = DiscoDeTeste.Com(d, 0xBB, bruto: bb);
        return DiscoDeTeste.Com(d, 0xC7, bruto: crc);
    }

    static LeituraDeDisco Ler(DiscoCapturado d) => LeituraDeDisco.De(d, OrigemDaLeitura.Direta);

    [Fact]
    public void Contador_que_subiu_aparece_e_o_que_ficou_igual_ou_caiu_nao()
    {
        var antes = Ler(Hd(realocados: 3, pendentes: 0, incorrigiveis: 2, bb: 5, crc: 31));
        var depois = Ler(Hd(realocados: 3, pendentes: 8, incorrigiveis: 1, bb: 5, crc: 47));

        var variacoes = AntesEDepois.Comparar(antes, depois);

        Assert.Equal(
            new[] { new Variacao("pendentes", 0, 8), new Variacao("erros-de-cabo", 31, 47) },
            variacoes);
    }

    [Fact]
    public void Contador_que_uma_das_leituras_nao_soube_ler_nao_e_comparado()
    {
        var antes = Ler(Hd(pendentes: 0, crc: 1));
        var depois = Ler(Hd(pendentes: 8, crc: 9));
        var semPendentes = antes with { Itens = antes.Itens.Where(i => i.Codigo != 0xC5).ToList() };
        var semCrc = depois with { Itens = depois.Itens.Where(i => i.Codigo != 0xC7).ToList() };

        Assert.Equal(new[] { new Variacao("erros-de-cabo", 1, 9) }, AntesEDepois.Comparar(semPendentes, depois));
        Assert.Equal(new[] { new Variacao("pendentes", 0, 8) }, AntesEDepois.Comparar(antes, semCrc));

        // NVMe: erro de midia so e comparado quando as duas leituras trazem o registro de saude.
        var nvme = Ler(DiscoDeTeste.X15());
        var comErros = nvme with { Saude = nvme.Saude! with { ErrosDeMidia = nvme.Saude.ErrosDeMidia + 2 } };
        Assert.Equal(
            new[] { new Variacao("nvme-erros-de-midia", (long)nvme.Saude.ErrosDeMidia, (long)nvme.Saude.ErrosDeMidia + 2) },
            AntesEDepois.Comparar(nvme, comErros));
        Assert.Empty(AntesEDepois.Comparar(nvme with { Saude = null }, comErros));
        Assert.Empty(AntesEDepois.Comparar(comErros, nvme));
    }

    [Fact]
    public void Disco_com_outra_serie_ou_outra_capacidade_nao_e_o_mesmo()
    {
        var disco = DiscoDeTeste.Hitachi500Sintetico();
        Assert.True(AntesEDepois.MesmoDisco(disco, disco));
        // O que conta e o que o proprio disco diz: o nome que o Windows guarda pode mudar sem mudar o disco.
        Assert.True(AntesEDepois.MesmoDisco(disco, disco with { Windows = disco.Windows with { Serie = "SERIE-TROCADA-0009" } }));

        var outraSerie = DiscoDeTeste.ComPalavraDaIdentidade(disco, 10, 0x5858);   // "XX" no inicio da serie
        var outraCapacidade = DiscoDeTeste.ComPalavraDaIdentidade(disco, 100, 0x1234);
        var outroModelo = DiscoDeTeste.ComPalavraDaIdentidade(disco, 27, 0x5858);
        Assert.False(AntesEDepois.MesmoDisco(disco, outraSerie));
        Assert.False(AntesEDepois.MesmoDisco(disco, outraCapacidade));
        Assert.False(AntesEDepois.MesmoDisco(disco, outroModelo));

        // Sem identidade legivel nao da para provar que e o mesmo disco.
        Assert.False(AntesEDepois.MesmoDisco(disco, disco with { Identify = null }));
        Assert.False(AntesEDepois.MesmoDisco(disco, disco with { Identify = "00FF" }));
        Assert.False(AntesEDepois.MesmoDisco(disco, DiscoDeTeste.X15()));

        var nvme = DiscoDeTeste.X15();
        Assert.True(AntesEDepois.MesmoDisco(nvme, nvme));
        var identidade = Convert.FromHexString(nvme.NvmeIdentify!);
        identidade[4] = (byte)'X';
        Assert.False(AntesEDepois.MesmoDisco(nvme, nvme with { NvmeIdentify = Convert.ToHexString(identidade) }));
        Assert.False(AntesEDepois.MesmoDisco(nvme, nvme with { Windows = nvme.Windows with { Bytes = 1_000UL } }));
    }

    [Fact]
    public void Tem_identidade_so_com_o_bloco_de_identidade_legivel()
    {
        var ata = DiscoDeTeste.Hitachi500Sintetico();
        Assert.True(AntesEDepois.TemIdentidade(ata));
        Assert.True(AntesEDepois.TemIdentidade(DiscoDeTeste.X15()));
        Assert.False(AntesEDepois.TemIdentidade(ata with { Identify = null }));
        Assert.False(AntesEDepois.TemIdentidade(ata with { Identify = "00FF" }));
        Assert.False(AntesEDepois.TemIdentidade(DiscoDeTeste.X15() with { NvmeIdentify = "00" }));
    }
}
