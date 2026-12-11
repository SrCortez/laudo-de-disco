using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests;

public class ClassificadorDeAparelhoTestes
{
    static DescritorWindows Aparelho(string fabricante, string produto, ulong bytes, bool removivel) =>
        new(3, Barramento.Usb, fabricante, produto, "", bytes, removivel);

    // As quatro medidas reais de 07/12/2026; nas tres removiveis o aparelho recusou os comandos.
    public static TheoryData<DescritorWindows, bool, bool, TipoDeAparelho> Casos => new()
    {
        { Aparelho("BR25", "UDISK", 0, true), false, true, TipoDeAparelho.SemMidia },                      // leitor de cartao vazio
        { Aparelho("SanDisk", "Cruzer Blade", 8_002_732_032UL, true), false, true, TipoDeAparelho.NaoEhDisco },   // pendrive
        { Aparelho("ST500VT0", "", 0, true), false, true, TipoDeAparelho.SemMidia },                       // adaptador logo apos trocar o disco
        { Aparelho("WDC", "WD2500BEVT-75ZCT", 250_059_350_016UL, false), false, true, TipoDeAparelho.Disco },   // disco reconhecido, leitura falhou
        { Aparelho("SanDisk", "Cruzer Blade", 8_002_732_032UL, true), true, true, TipoDeAparelho.Disco },        // com identidade e sempre disco
        { Aparelho("ST500VT0", "", 500_107_862_016UL, true), false, false, TipoDeAparelho.Disco },         // removivel, mas falha comum de leitura
        { Aparelho("ST500VT0", "", 0, true), false, false, TipoDeAparelho.Disco },                         // sem midia so com recusa do aparelho
        { Aparelho("X", "", 1, true), false, true, TipoDeAparelho.NaoEhDisco },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void Classifica_as_medidas_reais(
        DescritorWindows windows, bool temIdentidade, bool recusou, TipoDeAparelho esperado) =>
        Assert.Equal(esperado, ClassificadorDeAparelho.Classificar(windows, temIdentidade, recusou));

    static ErroRegistrado Erro(string etapa, int codigo, string? canal) =>
        new(etapa, codigo, "falha", canal, canal is null ? null : "devolvidos=0");

    [Fact]
    public void Recusa_real_das_capturas_sat12_e_sat16_com_codigo_0_e_recusa() =>
        Assert.True(ClassificadorDeAparelho.OAparelhoRecusou(
            [Erro("Identificar", 0, "sat12"), Erro("Identificar", 0, "sat16")]));

    [Fact]
    public void Lista_vazia_nao_e_recusa() =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou([]));

    [Fact]
    public void Um_erro_com_codigo_do_windows_desfaz_a_recusa() =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou(
            [Erro("Identificar", 0, "sat12"), Erro("Identificar", 5, "sat16")]));

    [Fact]
    public void Falha_ao_abrir_nao_e_recusa() =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou([Erro("Abrir", 0, null)]));

    [Fact]
    public void Erro_de_etapa_Disco_nao_e_recusa() =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou(
            [Erro("Identificar", 0, "sat12"), Erro("Disco", 0, null)]));

    [Fact]
    public void Excecao_inesperada_registrada_sem_detalhe_nao_e_recusa() =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou([new("Identificar", 0, "quebrou", "sat12")]));

    [Fact]
    public void Erro_inesperado_da_etapa_Inesperado_nao_e_recusa() =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou(
            [Erro("Identificar", 0, "sat12"), new("Inesperado", 0, "Erro inesperado ao ler este disco (X).", "sat12", "devolvidos=0")]));

    [Fact]
    public void Excecao_inesperada_do_leitor_e_registrada_como_Inesperado_sem_texto_da_excecao()
    {
        var d = Ler(Aparelho("ST500VT0", "", 500_107_862_016UL, true),
            CanalFalso.Hitachi160("sat12").LancandoEm("Identificar", new InvalidOperationException("quebrou")));
        var erro = Assert.Single(d.Erros);
        Assert.Equal(
            new ErroRegistrado("Inesperado", 0, "Erro inesperado ao ler este disco (InvalidOperationException).", "sat12"),
            erro with { Codigo = null });
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou(d.Erros));
        Assert.False(d.NaoEhDisco);
    }

    [Theory]
    [InlineData("rodada-1.json")]
    [InlineData("rodada-2.json")]
    [InlineData("rodada-3.json")]
    public void As_capturas_reais_continuam_classificadas_como_antes(string arquivo)
    {
        var captura = Captura.DeJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "capturas", arquivo)));
        foreach (var d in captura.Discos)
        {
            var tipo = ClassificadorDeAparelho.Classificar(
                d.Windows, d.Identify is not null || d.NvmeIdentify is not null,
                ClassificadorDeAparelho.OAparelhoRecusou(d.Erros));
            var esperado = (d.Windows.Fabricante, d.Windows.Produto) switch
            {
                ("BR25", "UDISK") => TipoDeAparelho.SemMidia,                       // leitor de cartao vazio
                ("WDC", "WD2500BEVT-75ZCT") when d.Windows.Bytes == 0 => TipoDeAparelho.SemMidia,   // adaptador trocado
                ("SanDisk", "Cruzer Blade") => TipoDeAparelho.NaoEhDisco,           // pendrive
                _ => TipoDeAparelho.Disco,
            };
            Assert.True(esperado == tipo, $"{arquivo}: {d.Windows.Fabricante} {d.Windows.Produto} -> {tipo}");
        }
    }

    [Theory]
    [InlineData("ata")]
    [InlineData("nvme")]
    public void Falha_em_canal_que_nao_e_sat_nao_e_recusa(string canal) =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou([Erro("Identificar", 0, canal)]));

    [Fact]
    public void Outra_etapa_do_canal_sat_nao_e_recusa() =>
        Assert.False(ClassificadorDeAparelho.OAparelhoRecusou([Erro("SmartLerValores", 0, "sat12")]));

    const string TextoNaoEhDisco =
        "Este aparelho recusou os comandos de disco: parece pendrive ou cartão de memória. Se for um HD ou SSD num " +
        "adaptador USB, esse adaptador não deixa ler a saúde do disco. Nesse caso, use a opção \"Remover com " +
        "segurança\" do Windows e tente outro adaptador, ou ligue o disco direto na placa-mãe com o computador " +
        "desligado e fora da tomada; se nunca fez isso, peça ajuda a quem entende.";
    const string TextoSemMidia =
        "Este aparelho está sem disco reconhecido: é um leitor de cartão vazio, ou um adaptador cujo disco foi trocado " +
        "sem tirar o cabo USB. Se for o adaptador, use a opção \"Remover com segurança\" do Windows, desconecte o " +
        "cabo USB, conecte de novo e leia outra vez. Se continuar assim, o disco não está sendo reconhecido.";

    static DiscoCapturado Ler(DescritorWindows d) => Ler(d, CanalFalso.QueRecusa("sat12"), CanalFalso.QueRecusa("sat16"));

    static DiscoCapturado Ler(DescritorWindows d, params ICanalDeDisco[] canais) =>
        new LeitorDeDiscos(new FabricaFalsa().ComDescritor(d, canais), TimeProvider.System).LerTudo("teste").Discos[0];

    [Fact]
    public void Pendrive_vira_nao_e_disco_com_o_motivo_do_brief_e_guarda_os_erros()
    {
        var d = Ler(Aparelho("SanDisk", "Cruzer Blade", 8_002_732_032UL, true));
        Assert.True(d.NaoEhDisco);
        Assert.False(d.Coerencia.Coerente);
        Assert.Equal([TextoNaoEhDisco], d.Coerencia.Motivos);
        Assert.NotEmpty(d.Erros);
    }

    [Fact]
    public void Aparelho_sem_midia_vira_nao_e_disco_com_o_motivo_do_brief()
    {
        var d = Ler(Aparelho("BR25", "UDISK", 0, true));
        Assert.True(d.NaoEhDisco);
        Assert.Equal([TextoSemMidia], d.Coerencia.Motivos);
    }

    [Fact]
    public void Disco_de_verdade_que_falha_continua_com_a_mensagem_antiga()
    {
        var d = Ler(Aparelho("WDC", "WD2500BEVT-75ZCT", 250_059_350_016UL, false));
        Assert.False(d.NaoEhDisco);
        Assert.Equal(["Não foi possível ler a identidade do disco."], d.Coerencia.Motivos);
    }

    [Fact]
    public void Removivel_cujo_abrir_falha_com_codigo_5_continua_disco_com_a_mensagem_antiga_e_os_erros()
    {
        var fabrica = new FabricaFalsa().ComDiscoQueNaoAbre(3, Barramento.Usb, codigo: 5);
        var windows = Aparelho("ST500VT0", "", 500_107_862_016UL, true);
        var d = new LeitorDeDiscos(new FabricaDoRemovivel(fabrica, windows), TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.False(d.NaoEhDisco);
        Assert.Equal(["Não foi possível ler a identidade do disco."], d.Coerencia.Motivos);
        Assert.Contains(d.Erros, e => e.Etapa == "Abrir" && e.CodigoWindows == 5);
    }

    [Fact]
    public void Removivel_cujos_canais_falham_com_codigo_do_windows_continua_disco()
    {
        var d = Ler(Aparelho("ST500VT0", "", 500_107_862_016UL, true),
            CanalFalso.QueFalhaNaIdentidade("sat12", 121), CanalFalso.QueFalhaNaIdentidade("sat16", 121));
        Assert.False(d.NaoEhDisco);
        Assert.Equal(["Não foi possível ler a identidade do disco."], d.Coerencia.Motivos);
        Assert.Equal(2, d.Erros.Count);
    }

    [Fact]
    public void Removivel_cujo_canal_lanca_excecao_inesperada_continua_disco()
    {
        var d = Ler(Aparelho("ST500VT0", "", 500_107_862_016UL, true),
            CanalFalso.Hitachi160("sat12").LancandoEm("Identificar", new InvalidOperationException("quebrou")));
        Assert.False(d.NaoEhDisco);
        Assert.Equal(["Não foi possível ler a identidade do disco."], d.Coerencia.Motivos);
    }

    [Fact]
    public void Removivel_com_capacidade_cujos_canais_SAT_recusam_e_nao_e_disco_com_o_texto_honesto()
    {
        var d = Ler(Aparelho("ST500VT0", "", 500_107_862_016UL, true));
        Assert.True(d.NaoEhDisco);
        Assert.Equal([TextoNaoEhDisco], d.Coerencia.Motivos);
    }

    [Fact]
    public void Removivel_de_1_byte_com_recusa_e_nao_e_disco()
    {
        var d = Ler(Aparelho("X", "", 1, true));
        Assert.True(d.NaoEhDisco);
        Assert.Equal([TextoNaoEhDisco], d.Coerencia.Motivos);
    }

    /// <summary>Fabrica que lista o descritor dado, mas delega Abrir (que falha) a outra fabrica.</summary>
    sealed class FabricaDoRemovivel(FabricaFalsa abre, DescritorWindows windows) : IFabricaDeCanais
    {
        public IReadOnlyList<DescritorWindows> Listar() => [windows];

        public IReadOnlyList<ICanalDeDisco> Abrir(DescritorWindows disco) => abre.Abrir(disco);
    }

    [Fact]
    public void NaoEhDisco_vai_e_volta_no_json_e_captura_antiga_sem_o_campo_carrega_como_falso()
    {
        var captura = new LeitorDeDiscos(
            new FabricaFalsa().ComDescritor(Aparelho("BR25", "UDISK", 0, true), CanalFalso.QueRecusa("sat12")),
            TimeProvider.System).LerTudo("teste");
        var json = captura.ParaJson();
        Assert.Contains("\"naoEhDisco\": true", json);
        Assert.True(Captura.DeJson(json).Discos[0].NaoEhDisco);

        var antigo = json.Replace("\"naoEhDisco\": true", "\"outro\": 1");
        Assert.DoesNotContain("naoEhDisco", antigo);
        Assert.False(Captura.DeJson(antigo).Discos[0].NaoEhDisco);
    }
}
