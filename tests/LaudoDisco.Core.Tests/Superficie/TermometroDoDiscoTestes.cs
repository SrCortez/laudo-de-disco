using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Tests.Superficie;

public class TermometroDoDiscoTestes
{
    static readonly LeituraDeDisco Seagate = LeituraDeDisco.De(DiscoDeTeste.Seagate500(), OrigemDaLeitura.Direta);

    /// <summary>Canal ATA falso que devolve o bloco de valores do Seagate 500 de teste.</summary>
    static CanalFalso CanalDoSeagate() =>
        CanalFalso.Hitachi160("sat12").ComBloco(nameof(ComandoAta.SmartLerValores), LeitorHex.Ler("seagate500-valores.hex"));

    static DescritorWindows Descritor(DiscoCapturado disco) => disco.Windows;

    [Fact]
    public void Termometro_le_a_temperatura_do_Seagate_500()
    {
        var windows = Descritor(DiscoDeTeste.Seagate500());
        var fabrica = new FabricaFalsa().ComDescritor(windows, CanalDoSeagate());
        Assert.Equal(35, new TermometroDoDisco(fabrica, windows, Seagate).LerTemperatura());
    }

    [Fact]
    public void Termometro_de_familia_desconhecida_devolve_nulo()
    {
        var windows = Descritor(DiscoDeTeste.Seagate500());
        var fabrica = new FabricaFalsa().ComDescritor(windows, CanalDoSeagate());
        var aberturas = 0;
        fabrica.AoAbrir = _ => aberturas++;
        var desconhecido = Seagate with { Familia = FamiliaDeFabricante.Desconhecida };
        Assert.Null(new TermometroDoDisco(fabrica, windows, desconhecido).LerTemperatura());
        Assert.Equal(0, aberturas);   // sem saber ler a temperatura, o disco nem e aberto
    }

    [Fact]
    public void Termometro_com_canal_que_falha_devolve_nulo()
    {
        var windows = Descritor(DiscoDeTeste.Seagate500());
        var fabrica = new FabricaFalsa().ComDescritor(windows, CanalFalso.QueFalhaEmTudo("sat12"));
        Assert.Null(new TermometroDoDisco(fabrica, windows, Seagate).LerTemperatura());
    }

    [Fact]
    public void Termometro_com_disco_que_nao_abre_devolve_nulo()
    {
        var fabrica = new FabricaFalsa().ComDiscoQueNaoAbre(2, Barramento.Usb, 5);
        var windows = fabrica.Listar().Single();
        Assert.Null(new TermometroDoDisco(fabrica, windows, Seagate).LerTemperatura());
    }

    [Fact]
    public void Termometro_com_canal_que_lanca_excecao_qualquer_devolve_nulo()
    {
        var windows = Descritor(DiscoDeTeste.Seagate500());
        var canal = CanalDoSeagate().LancandoEm(nameof(ComandoAta.SmartLerValores), new InvalidOperationException("x"));
        var fabrica = new FabricaFalsa().ComDescritor(windows, canal);
        Assert.Null(new TermometroDoDisco(fabrica, windows, Seagate).LerTemperatura());
    }

    [Fact]
    public void Termometro_tenta_o_proximo_canal_quando_o_primeiro_falha()
    {
        var windows = Descritor(DiscoDeTeste.Seagate500());
        var fabrica = new FabricaFalsa().ComDescritor(windows, CanalFalso.QueFalhaEmTudo("sat12"), CanalDoSeagate());
        Assert.Equal(35, new TermometroDoDisco(fabrica, windows, Seagate).LerTemperatura());
    }

    [Fact]
    public void Termometro_le_a_temperatura_do_NVMe_pela_saude()
    {
        var disco = DiscoDeTeste.X15();
        var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);
        var canal = CanalFalso.Nvme("nvme", Convert.FromHexString(disco.NvmeIdentify!), Convert.FromHexString(disco.NvmeSaude!));
        var fabrica = new FabricaFalsa().ComDescritor(disco.Windows, canal);
        Assert.NotNull(leitura.Saude);
        Assert.Equal(leitura.Saude.TemperaturaCelsius, new TermometroDoDisco(fabrica, disco.Windows, leitura).LerTemperatura());
    }

    [Fact]
    public void Termometro_fecha_os_canais_depois_de_ler()
    {
        var windows = Descritor(DiscoDeTeste.Seagate500());
        var canal = new CanalQueContaFechamentos(CanalDoSeagate());
        var fabrica = new FabricaFalsa().ComDescritor(windows, canal);
        var termometro = new TermometroDoDisco(fabrica, windows, Seagate);
        termometro.LerTemperatura();
        termometro.LerTemperatura();
        Assert.Equal(2, canal.Fechamentos);
    }

    sealed class CanalQueContaFechamentos(ICanalDeDisco canal) : ICanalDeDisco
    {
        public int Fechamentos { get; private set; }
        public string Nome => canal.Nome;
        public bool EhNvme => canal.EhNvme;
        public byte[] LerBlocoAta(ComandoAta comando) => canal.LerBlocoAta(comando);
        public LeituraDeEstado LerEstadoGeral() => canal.LerEstadoGeral();
        public void DispararAutotesteCurto() => canal.DispararAutotesteCurto();
        public byte[] LerIdentidadeNvme() => canal.LerIdentidadeNvme();
        public byte[] LerSaudeNvme() => canal.LerSaudeNvme();
        public void Dispose() => Fechamentos++;
    }
}
