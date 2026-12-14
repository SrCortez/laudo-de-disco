using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Superficie;
using RelogioQueAnda = LaudoDisco.Core.Tests.Superficie.RelogioFalso;

namespace LaudoDisco.Core.Tests.Avaliacao;

/// <summary>
/// O diario das avaliacoes completas: um arquivo por avaliacao, sem numero de serie, gravado ao comecar, a cada passo e
/// de 30 em 30 segundos na superficie; leitura que ignora arquivo estragado; e a avaliacao que ficou "em andamento"
/// (o computador desligou) vira "interrompida" na abertura seguinte.
/// </summary>
public sealed class DiarioDeAvaliacoesTestes : IDisposable
{
    const string Serie = "SERIE-TROCADA-0001";
    const long Tamanho = 500_107_862_016;

    readonly string _pasta = Path.Combine(Directory.CreateTempSubdirectory().FullName, "historico");
    readonly RelogioQueAnda _relogio = new();
    readonly List<Exception> _falhas = [];

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_pasta)!, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    DiarioDeAvaliacoes Diario() => new(_pasta);

    AnotadorDaAvaliacao Anotador(DiarioDeAvaliacoes? diario = null) =>
        new(diario ?? Diario(), _relogio, "ST500VT000-1DK142", Tamanho, Serie, _falhas.Add);

    static AndamentoDaAvaliacao Passo(PassoDaAvaliacao passo) => new(passo, null, null, null);

    static AndamentoDaAvaliacao Superficie(int percentual) =>
        new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou,
            new AndamentoDaSuperficie(percentual * 10L, 1_000, 100_000_000, null, [], 40, false, false, 0, 0, 0));

    RegistroDeAvaliacao Unico() => Assert.Single(Diario().Listar());

    [Fact]
    public async Task Leitura_de_antes_nao_deixa_registro_e_o_primeiro_passo_aceito_grava_em_andamento()
    {
        var anotador = Anotador();
        var inicio = _relogio.GetUtcNow();
        _relogio.Avancar(TimeSpan.FromSeconds(2));

        anotador.Anotar(Passo(PassoDaAvaliacao.LeituraDeAntes));
        await anotador.Pendentes;
        Assert.Empty(Diario().Listar());
        Assert.False(Directory.Exists(_pasta) && Directory.GetFiles(_pasta).Length > 0);

        anotador.Anotar(Passo(PassoDaAvaliacao.Autoteste));
        await anotador.Pendentes;

        var registro = Unico();
        Assert.Equal(EstadoDoRegistro.EmAndamento, registro.Estado);
        Assert.Equal(PassoDaAvaliacao.Autoteste, registro.Passo);
        Assert.Equal(inicio, registro.IniciadaEm);
        Assert.Equal(_relogio.GetUtcNow(), registro.AtualizadaEm);
        Assert.Null(registro.TerminadaEm);
        Assert.Null(registro.PercentualDaSuperficie);
        Assert.Null(registro.Veredito);
        Assert.Null(registro.ArquivoDaLeitura);
        Assert.Equal("ST500VT000-1DK142", registro.Modelo);
        Assert.Equal(Tamanho, registro.TamanhoEmBytes);
        Assert.Equal(DiarioDeAvaliacoes.FormatoAtual, registro.Formato);
        Assert.False(string.IsNullOrWhiteSpace(registro.Versao));
        Assert.Empty(_falhas);
    }

    [Fact]
    public async Task O_arquivo_nao_guarda_o_numero_de_serie_so_a_impressao_dele()
    {
        var anotador = Anotador();
        anotador.Anotar(Passo(PassoDaAvaliacao.Autoteste));
        await anotador.FecharAsync(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar, "captura-20261213-180000.json");

        var arquivo = Assert.Single(Directory.GetFiles(_pasta));
        Assert.StartsWith("avaliacao-", Path.GetFileName(arquivo));
        Assert.EndsWith(".json", arquivo);
        var texto = File.ReadAllText(arquivo);
        Assert.DoesNotContain(Serie, texto);
        Assert.DoesNotContain("SERIE", texto, StringComparison.OrdinalIgnoreCase);

        var impressao = Unico().Impressao;
        Assert.Equal(12, impressao.Length);
        Assert.All(impressao, c => Assert.True(char.IsAsciiHexDigit(c)));
        Assert.Equal(DiarioDeAvaliacoes.Impressao(Serie), impressao);
        // Espacos em volta da serie (como o ATA devolve) nao mudam a impressao; outra serie muda.
        Assert.Equal(impressao, DiarioDeAvaliacoes.Impressao("  " + Serie + " "));
        Assert.NotEqual(impressao, DiarioDeAvaliacoes.Impressao("SERIE-TROCADA-0002"));
        Assert.Equal("", DiarioDeAvaliacoes.Impressao("   "));
    }

    [Fact]
    public async Task Na_superficie_grava_no_maximo_uma_vez_a_cada_30_segundos()
    {
        var anotador = Anotador();
        anotador.Anotar(Passo(PassoDaAvaliacao.Autoteste));
        anotador.Anotar(Passo(PassoDaAvaliacao.Superficie));
        await anotador.Pendentes;
        var naTroca = Unico();
        Assert.Equal(PassoDaAvaliacao.Superficie, naTroca.Passo);

        // 29 segundos de relatos, um por segundo: nenhum vai para o arquivo.
        for (var s = 1; s <= 29; s++)
        {
            _relogio.Avancar(TimeSpan.FromSeconds(1));
            anotador.Anotar(Superficie(s));
        }
        await anotador.Pendentes;
        Assert.Equal(naTroca, Unico());

        _relogio.Avancar(TimeSpan.FromSeconds(1));
        anotador.Anotar(Superficie(30));
        await anotador.Pendentes;
        var aos30 = Unico();
        Assert.Equal(30, aos30.PercentualDaSuperficie);
        Assert.Equal(_relogio.GetUtcNow(), aos30.AtualizadaEm);
        Assert.Equal(EstadoDoRegistro.EmAndamento, aos30.Estado);

        _relogio.Avancar(TimeSpan.FromSeconds(29));
        anotador.Anotar(Superficie(59));
        await anotador.Pendentes;
        Assert.Equal(30, Unico().PercentualDaSuperficie);

        // A troca de passo grava na hora, com o ultimo percentual visto.
        anotador.Anotar(Passo(PassoDaAvaliacao.LeituraDeDepois));
        await anotador.Pendentes;
        var depois = Unico();
        Assert.Equal(PassoDaAvaliacao.LeituraDeDepois, depois.Passo);
        Assert.Equal(59, depois.PercentualDaSuperficie);
        Assert.Single(Directory.GetFiles(_pasta));
    }

    [Fact]
    public async Task Fechar_grava_o_estado_final_com_o_veredito_e_o_nome_do_arquivo_da_leitura()
    {
        var anotador = Anotador();
        anotador.Anotar(Passo(PassoDaAvaliacao.Autoteste));
        anotador.Anotar(Superficie(40));
        _relogio.Avancar(TimeSpan.FromHours(3));

        await anotador.FecharAsync(EstadoDoRegistro.Concluida, 100, Veredito.UsarComRessalvas, "captura-20261213-180000.json");

        var registro = Unico();
        Assert.Equal(EstadoDoRegistro.Concluida, registro.Estado);
        Assert.Equal(100, registro.PercentualDaSuperficie);
        Assert.Equal(Veredito.UsarComRessalvas, registro.Veredito);
        Assert.Equal("captura-20261213-180000.json", registro.ArquivoDaLeitura);
        Assert.Equal(_relogio.GetUtcNow(), registro.TerminadaEm);
        Assert.Equal(TimeSpan.FromHours(3), registro.TerminadaEm - registro.IniciadaEm);
        Assert.Single(Directory.GetFiles(_pasta));
    }

    [Fact]
    public async Task Fechar_sem_percentual_novo_mantem_o_ultimo_visto_e_vale_mesmo_sem_nenhum_relato()
    {
        var anotador = Anotador();
        anotador.Anotar(Passo(PassoDaAvaliacao.Superficie));
        anotador.Anotar(Superficie(37));
        await anotador.FecharAsync(EstadoDoRegistro.Erro, null, null, null);
        var comErro = Unico();
        Assert.Equal(EstadoDoRegistro.Erro, comErro.Estado);
        Assert.Equal(37, comErro.PercentualDaSuperficie);

        // Uma rodada que nao relatou nada e terminou: o registro nasce ja fechado.
        var pasta = _pasta + "-2";
        var semRelato = new AnotadorDaAvaliacao(new DiarioDeAvaliacoes(pasta), _relogio, "X", 1, Serie);
        await semRelato.FecharAsync(EstadoDoRegistro.Cancelada, null, null, null);
        var cancelada = Assert.Single(new DiarioDeAvaliacoes(pasta).Listar());
        Assert.Equal(EstadoDoRegistro.Cancelada, cancelada.Estado);
        Assert.Null(cancelada.PercentualDaSuperficie);
    }

    [Fact]
    public async Task Depois_de_fechar_nenhum_relato_atrasado_reabre_o_registro()
    {
        var anotador = Anotador();
        anotador.Anotar(Passo(PassoDaAvaliacao.Superficie));
        await anotador.FecharAsync(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar, null);
        _relogio.Avancar(TimeSpan.FromMinutes(5));
        anotador.Anotar(Superficie(50));
        anotador.Anotar(Passo(PassoDaAvaliacao.Pronto));
        await anotador.Pendentes;
        Assert.Equal(EstadoDoRegistro.Concluida, Unico().Estado);
        Assert.Equal(100, Unico().PercentualDaSuperficie);
    }

    [Fact]
    public async Task Pasta_que_nao_aceita_gravar_nao_lanca_e_avisa_uma_vez_so()
    {
        // Um arquivo com o nome da pasta: ela nao pode ser criada.
        Directory.CreateDirectory(Path.GetDirectoryName(_pasta)!);
        File.WriteAllText(_pasta, "");
        var anotador = Anotador();

        anotador.Anotar(Passo(PassoDaAvaliacao.Autoteste));
        anotador.Anotar(Passo(PassoDaAvaliacao.Superficie));
        await anotador.FecharAsync(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar, null);

        Assert.Single(_falhas);
        Assert.Empty(Diario().Listar());
    }

    [Fact]
    public async Task A_lista_vem_da_mais_recente_para_a_mais_antiga_e_ignora_arquivo_estragado_ou_de_outro_formato()
    {
        var diario = Diario();
        var primeira = Anotador(diario);
        await primeira.FecharAsync(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar, null);
        _relogio.Avancar(TimeSpan.FromHours(1));
        var segunda = Anotador(diario);
        await segunda.FecharAsync(EstadoDoRegistro.Cancelada, 12, null, null);

        var boa = File.ReadAllText(Directory.GetFiles(_pasta)[0]);
        File.WriteAllText(Path.Combine(_pasta, "avaliacao-20200101-000000.json"), "{ isto nao e json");
        File.WriteAllText(Path.Combine(_pasta, "avaliacao-20200101-000001.json"), "");
        File.WriteAllText(Path.Combine(_pasta, "avaliacao-20200101-000002.json"), "null");
        File.WriteAllText(Path.Combine(_pasta, "avaliacao-20200101-000003.json"), "[1, 2]");
        File.WriteAllText(Path.Combine(_pasta, "avaliacao-20200101-000004.json"), boa.Replace("\"formato\": 1", "\"formato\": 99"));
        File.WriteAllText(Path.Combine(_pasta, "avaliacao-20200101-000005.json"), boa.Replace("\"Concluida\"", "\"EstadoDoFuturo\"").Replace("\"Cancelada\"", "\"EstadoDoFuturo\""));
        File.WriteAllText(Path.Combine(_pasta, "outra-coisa.json"), boa);
        File.WriteAllText(Path.Combine(_pasta, "avaliacao-20200101-000006.json.abc.gravando"), boa);

        var lista = diario.Listar();

        Assert.Equal([EstadoDoRegistro.Cancelada, EstadoDoRegistro.Concluida], lista.Select(r => r.Estado));
        Assert.True(lista[0].IniciadaEm > lista[1].IniciadaEm);
    }

    [Fact]
    public void Pasta_que_nao_existe_da_lista_vazia_e_nada_para_fechar()
    {
        Assert.Empty(Diario().Listar());
        Assert.Empty(Diario().FecharInterrompidas());
        Assert.False(Directory.Exists(_pasta));
    }

    [Fact]
    public async Task Duas_avaliacoes_no_mesmo_segundo_ficam_em_arquivos_diferentes()
    {
        var diario = Diario();
        await Anotador(diario).FecharAsync(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar, null);
        await Anotador(diario).FecharAsync(EstadoDoRegistro.Cancelada, 5, null, null);
        Assert.Equal(2, Directory.GetFiles(_pasta).Length);
        Assert.Equal(2, diario.Listar().Count);
    }

    [Fact]
    public async Task Ao_abrir_o_programa_o_que_ficou_em_andamento_vira_interrompida_com_o_ultimo_percentual_e_hora()
    {
        var diario = Diario();
        await Anotador(diario).FecharAsync(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar, null);
        _relogio.Avancar(TimeSpan.FromHours(1));

        // O computador desligou no meio: o anotador nunca fechou.
        var cortada = Anotador(diario);
        cortada.Anotar(Passo(PassoDaAvaliacao.Autoteste));
        cortada.Anotar(Passo(PassoDaAvaliacao.Superficie));
        _relogio.Avancar(TimeSpan.FromSeconds(45));
        cortada.Anotar(Superficie(42));
        await cortada.Pendentes;
        var ultimaHora = _relogio.GetUtcNow();
        _relogio.Avancar(TimeSpan.FromHours(8));

        var interrompidas = diario.FecharInterrompidas();

        var uma = Assert.Single(interrompidas);
        Assert.Equal(EstadoDoRegistro.Interrompida, uma.Estado);
        Assert.Equal(42, uma.PercentualDaSuperficie);
        Assert.Equal(PassoDaAvaliacao.Superficie, uma.Passo);
        Assert.Equal(ultimaHora, uma.AtualizadaEm);
        Assert.Null(uma.TerminadaEm);

        // Ficou gravado: a lista mostra interrompida e a segunda abertura nao acha mais nada em andamento.
        Assert.Equal([EstadoDoRegistro.Interrompida, EstadoDoRegistro.Concluida], diario.Listar().Select(r => r.Estado));
        Assert.Empty(diario.FecharInterrompidas());
        Assert.Equal(2, Directory.GetFiles(_pasta).Length);
    }

    [Fact]
    public async Task Varias_em_andamento_viram_interrompidas_da_mais_recente_para_a_mais_antiga()
    {
        var diario = Diario();
        var antiga = Anotador(diario);
        antiga.Anotar(Passo(PassoDaAvaliacao.Autoteste));
        await antiga.Pendentes;
        _relogio.Avancar(TimeSpan.FromDays(1));
        var recente = Anotador(diario);
        recente.Anotar(Passo(PassoDaAvaliacao.Superficie));
        recente.Anotar(Superficie(7));
        await recente.Pendentes;

        var interrompidas = diario.FecharInterrompidas();

        Assert.Equal(2, interrompidas.Count);
        Assert.Equal(PassoDaAvaliacao.Superficie, interrompidas[0].Passo);
        Assert.Equal(PassoDaAvaliacao.Autoteste, interrompidas[1].Passo);
        Assert.Null(interrompidas[1].PercentualDaSuperficie);
    }
}
