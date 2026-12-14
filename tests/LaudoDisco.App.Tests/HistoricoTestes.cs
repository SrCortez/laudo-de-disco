using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>
/// O historico das avaliacoes completas: o servico anota no diario (ao comecar, no fim, nunca para avaliacao recusada,
/// nunca no disco avaliado que nao e o do Windows), a janela avisa ao abrir da avaliacao que nao terminou, o comando
/// Historico mostra a lista, e a faixa do resultado avisa quando a leitura ficou guardada no proprio disco avaliado.
/// </summary>
public sealed class HistoricoTestes : IDisposable
{
    private const string Seagate2Tb = "ST2000DM008-2UB102";
    private const long BytesDoDisco = 2_000_000_000_000;

    private readonly string _raiz = Directory.CreateTempSubdirectory("laudodisco-historico-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_raiz, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string PastaDoHistorico => Path.Combine(_raiz, "historico");
    private string PastaDasCapturas => Path.Combine(_raiz, "capturas");
    private DiarioDeAvaliacoes Diario() => new(PastaDoHistorico);

    private sealed class Acordado : IManterAcordado
    {
        public IDisposable Segurar() => new Nada();
        private sealed class Nada : IDisposable { public void Dispose() { } }
    }

    /// <summary>Uma rodada que o teste escreve: recebe o andamento e o cancelamento e devolve o que quiser.</summary>
    private sealed class Rodada(Func<IProgress<AndamentoDaAvaliacao>, CancellationToken, Task<AvaliacaoFeita>> faz) : IRodadaDeAvaliacao
    {
        public Task<AvaliacaoFeita> RodarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct) => faz(andamento, ct);
        public void Pausar() { }
        public void Continuar() { }
    }

    private static DiscoCapturado Disco() => CapturaDeTeste.Disco("rodada-3.json", Seagate2Tb);

    private static AndamentoDaAvaliacao Passo(PassoDaAvaliacao passo) => new(passo, null, null, null);

    private static ResultadoDaSuperficie Superficie(FimDaSuperficie fim, int percentual) =>
        new(fim, BytesDoDisco, BytesDoDisco / 100 * percentual, 0, 0, 0, 0,
            Enumerable.Repeat(EstadoDoBloco.Bom, percentual * 10).Concat(Enumerable.Repeat(EstadoDoBloco.NaoLido, 1000 - percentual * 10)).ToList(),
            3600, 0, true, 44);

    private static AvaliacaoFeita Feita(DiscoCapturado disco, ResultadoDaSuperficie? superficie) =>
        new(RecusaDaAvaliacao.Nenhuma,
            disco with { Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false) });

    private ServicoDeAvaliacao Servico(Func<IProgress<AndamentoDaAvaliacao>, CancellationToken, Task<AvaliacaoFeita>> faz,
        Func<string, IReadOnlyList<int>>? discosDoCaminho = null, bool guardarLeitura = true) =>
        new(() => new Rodada(faz), new Acordado(), new RelogioFalso(Cenas.Agora), guardarLeitura ? PastaDasCapturas : null, Diario(),
            discosDoCaminho);

    private static Task<AvaliacaoFeita> Avaliar(ServicoDeAvaliacao servico, DiscoCapturado disco, CancellationToken ct = default) =>
        servico.AvaliarAsync(disco, new Progress<AndamentoDaAvaliacao>(), ct);

    private static async Task Esperar(Func<bool> condicao)
    {
        for (var i = 0; i < 500 && !condicao(); i++) await Task.Delay(10);
        Assert.True(condicao());
    }

    // ---- o servico anota no diario ----

    [Fact]
    public async Task Avaliacao_concluida_fica_no_diario_com_o_veredito_e_o_nome_do_arquivo_da_leitura()
    {
        var disco = Disco();
        var servico = Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.LeituraDeAntes));
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            andamento.Report(Passo(PassoDaAvaliacao.Superficie));
            andamento.Report(Passo(PassoDaAvaliacao.LeituraDeDepois));
            return Task.FromResult(Feita(disco, Superficie(FimDaSuperficie.Completa, 100)));
        });

        await Avaliar(servico, disco);

        var registro = Assert.Single(Diario().Listar());
        Assert.Equal(EstadoDoRegistro.Concluida, registro.Estado);
        Assert.Equal(Veredito.PodeUsar, registro.Veredito);
        Assert.Equal(100, registro.PercentualDaSuperficie);
        Assert.Equal(Seagate2Tb, registro.Modelo);
        Assert.True(registro.TamanhoEmBytes > 1_900_000_000_000);
        Assert.Equal(Cenas.Agora, registro.IniciadaEm);
        Assert.Equal(Cenas.Agora, registro.TerminadaEm);
        var captura = Assert.Single(Directory.GetFiles(PastaDasCapturas, "captura-*.json"));
        Assert.Equal(Path.GetFileName(captura), registro.ArquivoDaLeitura);
        Assert.Equal(captura, servico.ArquivoDaUltima);
        // A serie do disco de teste nao foi para o diario: so a impressao dela.
        var texto = File.ReadAllText(Assert.Single(Directory.GetFiles(PastaDoHistorico)));
        Assert.DoesNotContain("SERIE-TROCADA", texto);
        Assert.Equal(12, registro.Impressao.Length);
    }

    [Fact]
    public async Task Enquanto_a_avaliacao_roda_o_diario_ja_tem_o_registro_em_andamento()
    {
        var disco = Disco();
        var liberar = new TaskCompletionSource<AvaliacaoFeita>();
        var servico = Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.LeituraDeAntes));
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            andamento.Report(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou,
                new AndamentoDaSuperficie(BytesDoDisco / 100 * 42, BytesDoDisco, 96_000_000, 4320, [], 41, false, false, 0, 0, 0)));
            return liberar.Task;
        });

        var tarefa = Avaliar(servico, disco);

        // Se o computador desligasse agora, e isto que sobraria.
        await Esperar(() => Diario().Listar() is [{ Passo: PassoDaAvaliacao.Superficie }]);
        var emAndamento = Assert.Single(Diario().Listar());
        Assert.Equal(EstadoDoRegistro.EmAndamento, emAndamento.Estado);
        Assert.Equal(42, emAndamento.PercentualDaSuperficie);
        Assert.Null(emAndamento.TerminadaEm);

        liberar.SetResult(Feita(disco, Superficie(FimDaSuperficie.Completa, 100)));
        await tarefa;
        Assert.Equal(EstadoDoRegistro.Concluida, Assert.Single(Diario().Listar()).Estado);
    }

    [Fact]
    public async Task Avaliacao_recusada_nao_deixa_registro()
    {
        var servico = Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.LeituraDeAntes));
            return Task.FromResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoMudou, null));
        });

        await Avaliar(servico, Disco());

        Assert.Empty(Diario().Listar());
        Assert.False(Directory.Exists(PastaDoHistorico) && Directory.GetFiles(PastaDoHistorico).Length > 0);
        Assert.Null(servico.ArquivoDaUltima);
    }

    [Fact]
    public async Task Cancelada_na_superficie_ou_antes_dela_fica_como_cancelada()
    {
        var disco = Disco();
        await Avaliar(Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            return Task.FromResult(Feita(disco, Superficie(FimDaSuperficie.Cancelada, 37)));
        }), disco);
        var naSuperficie = Assert.Single(Diario().Listar());
        Assert.Equal(EstadoDoRegistro.Cancelada, naSuperficie.Estado);
        Assert.Equal(37, naSuperficie.PercentualDaSuperficie);
        Assert.Null(naSuperficie.Veredito);
        Directory.Delete(PastaDoHistorico, recursive: true);

        // Cancelada no autoteste: a superficie nem comecou.
        using var cancelar = new CancellationTokenSource();
        await Avaliar(Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            cancelar.Cancel();
            return Task.FromResult(Feita(disco, null));
        }), disco, cancelar.Token);
        var antes = Assert.Single(Diario().Listar());
        Assert.Equal(EstadoDoRegistro.Cancelada, antes.Estado);
        Assert.Null(antes.PercentualDaSuperficie);
    }

    [Fact]
    public async Task Superficie_que_parou_sozinha_ou_nao_comecou_fica_como_concluida_em_parte()
    {
        var disco = Disco();
        await Avaliar(Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            return Task.FromResult(Feita(disco, Superficie(FimDaSuperficie.ParadaPorExcessoDeFalhas, 12)));
        }), disco);
        var parada = Assert.Single(Diario().Listar());
        Assert.Equal(EstadoDoRegistro.ConcluidaEmParte, parada.Estado);
        Assert.Equal(12, parada.PercentualDaSuperficie);
        Directory.Delete(PastaDoHistorico, recursive: true);

        // A superficie nao comecou e ninguem cancelou (o disco nao abriu para o teste).
        await Avaliar(Servico((_, _) => Task.FromResult(Feita(disco, null))), disco);
        var semSuperficie = Assert.Single(Diario().Listar());
        Assert.Equal(EstadoDoRegistro.ConcluidaEmParte, semSuperficie.Estado);
        Assert.Null(semSuperficie.PercentualDaSuperficie);
    }

    [Fact]
    public async Task Erro_depois_de_comecar_fica_como_erro_e_antes_de_comecar_nao_deixa_registro()
    {
        var disco = Disco();
        var defeito = new InvalidOperationException("defeito");
        var comecou = Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.LeituraDeAntes));
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            return Task.FromException<AvaliacaoFeita>(defeito);
        });
        Assert.Same(defeito, await Assert.ThrowsAsync<InvalidOperationException>(() => Avaliar(comecou, disco)));
        var registro = Assert.Single(Diario().Listar());
        Assert.Equal(EstadoDoRegistro.Erro, registro.Estado);
        Assert.Equal(PassoDaAvaliacao.Autoteste, registro.Passo);
        Directory.Delete(PastaDoHistorico, recursive: true);

        var naoComecou = Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.LeituraDeAntes));
            return Task.FromException<AvaliacaoFeita>(defeito);
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => Avaliar(naoComecou, disco));
        Assert.Empty(Diario().Listar());
    }

    [Fact]
    public async Task Diario_no_disco_avaliado_nao_e_gravado_a_nao_ser_que_seja_o_disco_do_Windows()
    {
        var disco = Disco();
        var indice = disco.Windows.Indice;
        Task<AvaliacaoFeita> Faz(IProgress<AndamentoDaAvaliacao> andamento, CancellationToken _)
        {
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            return Task.FromResult(Feita(disco, Superficie(FimDaSuperficie.Completa, 100)));
        }

        // A pasta do historico fica no disco avaliado, e o Windows esta em outro: nada e gravado nele.
        var pedidos = new List<string>();
        IReadOnlyList<int> NoAvaliado(string caminho)
        {
            pedidos.Add(caminho);
            return caminho == PastaDoHistorico ? [indice] : [indice + 100];
        }
        var feita = await Avaliar(Servico(Faz, NoAvaliado, guardarLeitura: false), disco);
        Assert.NotNull(feita.Disco);
        Assert.False(Directory.Exists(PastaDoHistorico));
        Assert.Contains(PastaDoHistorico, pedidos);
        Assert.Contains(Environment.SystemDirectory, pedidos);

        // O disco avaliado e o do Windows (o caso de quem avalia o disco do proprio computador): grava.
        await Avaliar(Servico(Faz, _ => [indice], guardarLeitura: false), disco);
        Assert.Equal(EstadoDoRegistro.Concluida, Assert.Single(Diario().Listar()).Estado);
        Directory.Delete(PastaDoHistorico, recursive: true);

        // Pasta em outro disco, ou em disco que nao da para saber: grava.
        await Avaliar(Servico(Faz, _ => [indice + 1], guardarLeitura: false), disco);
        await Avaliar(Servico(Faz, _ => [], guardarLeitura: false), disco);
        await Avaliar(Servico(Faz, _ => throw new IOException("sem resposta"), guardarLeitura: false), disco);
        Assert.Equal(3, Diario().Listar().Count);
    }

    [Fact]
    public async Task Diario_que_nao_grava_nao_muda_a_avaliacao_e_vai_para_o_registro_de_erros()
    {
        // Um arquivo com o nome da pasta do historico: ela nao pode ser criada.
        File.WriteAllText(PastaDoHistorico, "");
        var disco = Disco();
        var esperada = Feita(disco, Superficie(FimDaSuperficie.Completa, 100));
        var servico = Servico((andamento, _) =>
        {
            andamento.Report(Passo(PassoDaAvaliacao.Autoteste));
            return Task.FromResult(esperada);
        });

        var feita = await Avaliar(servico, disco);

        Assert.Same(esperada, feita);
        Assert.True(servico.UltimaFoiGuardada);
        Assert.Contains("Não foi possível gravar o histórico da avaliação em Documentos.", TestErrorLog.Read());
    }

    [Theory]
    [InlineData(FimDaSuperficie.Completa, 100, false, EstadoDoRegistro.Concluida)]
    [InlineData(FimDaSuperficie.Cancelada, 40, true, EstadoDoRegistro.Cancelada)]
    [InlineData(FimDaSuperficie.Cancelada, 40, false, EstadoDoRegistro.Cancelada)]
    [InlineData(FimDaSuperficie.ParadaPorExcessoDeFalhas, 12, false, EstadoDoRegistro.ConcluidaEmParte)]
    [InlineData(FimDaSuperficie.DiscoParouDeResponder, 42, true, EstadoDoRegistro.ConcluidaEmParte)]
    public void O_estado_final_vem_de_como_a_superficie_terminou(FimDaSuperficie fim, int percentual, bool cancelada, EstadoDoRegistro esperado)
    {
        var avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, Superficie(fim, percentual), [], false);
        Assert.Equal(esperado, ServicoDeAvaliacao.EstadoFinal(avaliacao, cancelada));
    }

    [Fact]
    public void Superficie_lida_ate_o_fim_mas_com_trecho_pulado_e_concluida_em_parte()
    {
        var pulou = Superficie(FimDaSuperficie.Completa, 99) with { BytesPulados = BytesDoDisco / 100 };
        var avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, pulou, [], false);
        Assert.Equal(EstadoDoRegistro.ConcluidaEmParte, ServicoDeAvaliacao.EstadoFinal(avaliacao, cancelada: false));
    }

    [Fact]
    public void A_pasta_do_historico_e_irma_da_pasta_das_leituras()
    {
        var historico = ServicoDeAvaliacao.PastaDoHistorico();
        Assert.Equal("historico", Path.GetFileName(historico));
        Assert.Equal(Path.GetDirectoryName(ServicoDeLeitura.PastaPadrao()), Path.GetDirectoryName(historico));
    }

    // ---- a janela: o aviso ao abrir ----

    private static readonly DateTimeOffset Inicio = new(2026, 12, 8, 22, 15, 0, TimeSpan.Zero);

    private RegistroDeAvaliacao Guardar(EstadoDoRegistro estado, int? percentual, DateTimeOffset? inicio = null, TimeSpan? duracao = null,
        Veredito? veredito = null, string? arquivo = null, string modelo = Seagate2Tb, long bytes = 2_000_398_934_016,
        PassoDaAvaliacao passo = PassoDaAvaliacao.Superficie)
    {
        var comeco = inicio ?? Inicio;
        var registro = new RegistroDeAvaliacao(DiarioDeAvaliacoes.FormatoAtual, comeco, comeco + (duracao ?? TimeSpan.Zero),
            duracao is { } d ? comeco + d : null, estado, modelo, bytes, "0123456789AB", passo, percentual, veredito, arquivo, "0.4.0");
        var diario = Diario();
        Assert.Null(diario.Gravar(diario.Reservar(comeco), registro));
        return registro;
    }

    private (JanelaPrincipalViewModel Vm, DialogosFalsos Dialogos, ServicoDeLeituraFalso Leitura) Janela(bool comHistorico = true)
    {
        var leitura = ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json"));
        var dialogos = new DialogosFalsos();
        var vm = new JanelaPrincipalViewModel(leitura, dialogos, new ArquivosFalsos(), new RelogioFalso(Cenas.Agora),
            new ServicoDeAvaliacaoFalso(), new IdiomaDaJanelaFalso(), comHistorico ? Diario() : null);
        return (vm, dialogos, leitura);
    }

    [Fact]
    public async Task Ao_abrir_avisa_da_avaliacao_que_nao_terminou_e_onde_parou()
    {
        Guardar(EstadoDoRegistro.Concluida, 100, Inicio.AddDays(-2), TimeSpan.FromHours(3), Veredito.PodeUsar);
        Guardar(EstadoDoRegistro.EmAndamento, 42);
        var (vm, _, _) = Janela();

        await vm.InicializarAsync();

        Assert.Equal("A avaliação completa de ST2000DM008-2UB102, iniciada em 08/12/2026 22:15, não terminou: parou em 42% da "
            + "leitura da superfície. O computador desligou ou o programa foi fechado antes do fim. Para ter o resultado, "
            + "avalie o disco de novo. O Histórico de avaliações guarda onde ela parou.", vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, vm.TipoDaFaixa);
        Assert.False(vm.FaixaEhErro);
        Assert.NotEmpty(vm.Discos);   // a leitura dos discos aconteceu do mesmo jeito
        Assert.Equal([EstadoDoRegistro.Interrompida, EstadoDoRegistro.Concluida], Diario().Listar().Select(r => r.Estado));

        // A abertura seguinte nao repete o aviso: a avaliacao ja esta no historico como interrompida.
        var (segunda, _, _) = Janela();
        await segunda.InicializarAsync();
        Assert.Null(segunda.Faixa);
    }

    [Fact]
    public async Task O_aviso_tem_a_variante_de_quando_parou_antes_da_superficie_e_fala_da_mais_recente()
    {
        Guardar(EstadoDoRegistro.EmAndamento, 80, Inicio.AddDays(-1), modelo: "DISCO ANTIGO");
        Guardar(EstadoDoRegistro.EmAndamento, null, passo: PassoDaAvaliacao.Autoteste);
        var (vm, _, _) = Janela();

        await vm.InicializarAsync();

        Assert.Equal("A avaliação completa de ST2000DM008-2UB102, iniciada em 08/12/2026 22:15, não terminou: parou antes da "
            + "leitura da superfície. O computador desligou ou o programa foi fechado antes do fim. Para ter o resultado, "
            + "avalie o disco de novo. O Histórico de avaliações guarda onde ela parou.", vm.Faixa);
        Assert.All(Diario().Listar(), r => Assert.Equal(EstadoDoRegistro.Interrompida, r.Estado));
    }

    [Fact]
    public async Task Sem_avaliacao_pendente_ou_sem_historico_a_janela_abre_sem_aviso()
    {
        Guardar(EstadoDoRegistro.Cancelada, 12, duracao: TimeSpan.FromMinutes(20));
        var (vm, _, _) = Janela();
        await vm.InicializarAsync();
        Assert.Null(vm.Faixa);

        Guardar(EstadoDoRegistro.EmAndamento, 5, Inicio.AddHours(1));
        var (semHistorico, _, _) = Janela(comHistorico: false);
        await semHistorico.InicializarAsync();
        Assert.Null(semHistorico.Faixa);
        Assert.Contains(Diario().Listar(), r => r.Estado == EstadoDoRegistro.EmAndamento);
    }

    [Fact]
    public async Task O_aviso_de_leitura_nao_guardada_continua_depois_do_aviso_da_avaliacao()
    {
        Guardar(EstadoDoRegistro.EmAndamento, 42);
        var (vm, _, leitura) = Janela();
        leitura.SemGuardarOArquivo = true;

        await vm.InicializarAsync();

        Assert.StartsWith("A avaliação completa de ST2000DM008-2UB102,", vm.Faixa);
        Assert.EndsWith(Strings.Leitura_NaoGuardou, vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, vm.TipoDaFaixa);
    }

    [Fact]
    public async Task O_aviso_sai_em_ingles_com_a_janela_em_ingles()
    {
        Guardar(EstadoDoRegistro.EmAndamento, 42);
        using (IdiomaDeTeste.Ingles())
        {
            var (vm, _, _) = Janela();
            await vm.InicializarAsync();
            Assert.Equal("The full check on ST2000DM008-2UB102, started on 8 Dec 2026 22:15, did not finish: it stopped at 42% of "
                + "the surface reading. The computer shut down or the program was closed before the end. To get the result, run "
                + "the full check on the drive again. Check history keeps where it stopped.", vm.Faixa);
        }
    }

    // ---- a tela de historico ----

    [Fact]
    public async Task Historico_mostra_as_avaliacoes_da_mais_recente_para_a_mais_antiga_com_o_resultado_em_uma_frase()
    {
        Guardar(EstadoDoRegistro.Concluida, 100, Inicio.AddDays(-5), TimeSpan.FromMinutes(192), Veredito.UsarComRessalvas, "captura-20261203-221500.json");
        Guardar(EstadoDoRegistro.ConcluidaEmParte, 12, Inicio.AddDays(-4), TimeSpan.FromMinutes(31), arquivo: "captura-20261204-221500.json");
        Guardar(EstadoDoRegistro.Cancelada, 37, Inicio.AddDays(-3), TimeSpan.FromSeconds(20));
        Guardar(EstadoDoRegistro.Interrompida, 42, Inicio.AddDays(-2));
        Guardar(EstadoDoRegistro.Erro, null, Inicio.AddDays(-1), TimeSpan.FromMinutes(2), modelo: "", bytes: 0);
        var (vm, dialogos, _) = Janela();
        await vm.InicializarAsync();
        Assert.True(vm.HistoricoCommand.CanExecute(null));

        vm.HistoricoCommand.Execute(null);

        var historico = Assert.Single(dialogos.Historicos);
        Assert.False(historico.Vazio);
        Assert.True(historico.TemItens);
        Assert.Equal(
            [
                ("07/12/2026 22:15", "Disco sem nome", "Erro", "2 min", ""),
                ("06/12/2026 22:15", "ST2000DM008-2UB102 · 2000,4 GB", "Interrompida em 42%", "", ""),
                ("05/12/2026 22:15", "ST2000DM008-2UB102 · 2000,4 GB", "Cancelada em 37%", "menos de 1 min", ""),
                ("04/12/2026 22:15", "ST2000DM008-2UB102 · 2000,4 GB", "Concluída em parte (12% lido)", "31 min", "captura-20261204-221500.json"),
                ("03/12/2026 22:15", "ST2000DM008-2UB102 · 2000,4 GB", "Concluída: Com ressalvas", "3 h 12 min", "captura-20261203-221500.json"),
            ],
            historico.Itens.Select(i => (i.Inicio, i.Disco, i.Resultado, i.Duracao, i.Arquivo)));
    }

    [Fact]
    public void Cada_estado_tem_a_sua_frase_tambem_sem_percentual_e_sem_veredito()
    {
        string Frase(EstadoDoRegistro estado, int? percentual, Veredito? veredito = null) =>
            new ItemDoHistorico(new RegistroDeAvaliacao(1, Inicio, Inicio, null, estado, "X", 1, "", PassoDaAvaliacao.Superficie, percentual,
                veredito, null, "0.4.0"), TimeZoneInfo.Utc).Resultado;

        Assert.Equal("Concluída: Pode usar", Frase(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar));
        Assert.Equal("Concluída: Não usar", Frase(EstadoDoRegistro.Concluida, 100, Veredito.NaoUsar));
        Assert.Equal("Concluída: Sem dados", Frase(EstadoDoRegistro.Concluida, 100, Veredito.SemDadosSuficientes));
        Assert.Equal("Concluída", Frase(EstadoDoRegistro.Concluida, 100));
        Assert.Equal("Concluída sem a leitura da superfície", Frase(EstadoDoRegistro.ConcluidaEmParte, null));
        Assert.Equal("Cancelada antes da leitura da superfície", Frase(EstadoDoRegistro.Cancelada, null));
        Assert.Equal("Interrompida antes da leitura da superfície", Frase(EstadoDoRegistro.Interrompida, null));
        Assert.Equal("Em andamento", Frase(EstadoDoRegistro.EmAndamento, 10));

        using (IdiomaDeTeste.Ingles())
        {
            Assert.Equal("Finished: OK to use", Frase(EstadoDoRegistro.Concluida, 100, Veredito.PodeUsar));
            Assert.Equal("Partly finished (12% read)", Frase(EstadoDoRegistro.ConcluidaEmParte, 12));
            Assert.Equal("Canceled at 37%", Frase(EstadoDoRegistro.Cancelada, 37));
            Assert.Equal("Interrupted at 42%", Frase(EstadoDoRegistro.Interrompida, 42));
            Assert.Equal("Error", Frase(EstadoDoRegistro.Erro, null));
        }
    }

    [Fact]
    public async Task Historico_vazio_ou_janela_sem_historico_mostra_que_nenhuma_avaliacao_foi_feita()
    {
        foreach (var comHistorico in new[] { true, false })
        {
            var (vm, dialogos, _) = Janela(comHistorico);
            await vm.InicializarAsync();
            vm.HistoricoCommand.Execute(null);
            var historico = Assert.Single(dialogos.Historicos);
            Assert.True(historico.Vazio);
            Assert.Empty(historico.Itens);
        }
        Assert.Equal("Nenhuma avaliação completa foi feita ainda. Para fazer uma, escolha um disco na lista e clique em Avaliação completa.",
            Strings.Historico_Vazio);
    }

    [Fact]
    public async Task Historico_abre_tambem_durante_a_avaliacao_e_nao_abre_depois_que_a_janela_fechou()
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(cena.Vm, Seagate2Tb);
        var clique = cena.Vm.AvaliarCommand.ExecuteAsync(null);
        Assert.NotNull(cena.Vm.Avaliacao);
        Assert.True(cena.Vm.HistoricoCommand.CanExecute(null));
        cena.Vm.HistoricoCommand.Execute(null);
        Assert.Single(cena.Dialogos.Historicos);

        cena.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;
        cena.Vm.JanelaFechou();
        Assert.False(cena.Vm.HistoricoCommand.CanExecute(null));
    }

    [Fact]
    public void O_dialogo_de_historico_mostra_a_tabela_so_de_leitura_ou_o_texto_de_lista_vazia() => Ui.Run(async () =>
    {
        var registros = new[]
        {
            new RegistroDeAvaliacao(1, Inicio, Inicio.AddHours(3), Inicio.AddHours(3), EstadoDoRegistro.Concluida, Seagate2Tb,
                2_000_398_934_016, "0123456789AB", PassoDaAvaliacao.Pronto, 100, Veredito.PodeUsar, "captura-20261208-221500.json", "0.4.0"),
            new RegistroDeAvaliacao(1, Inicio.AddDays(-1), Inicio.AddDays(-1), null, EstadoDoRegistro.Interrompida, Seagate2Tb,
                2_000_398_934_016, "0123456789AB", PassoDaAvaliacao.Superficie, 42, null, null, "0.4.0"),
        };
        var vm = new HistoricoViewModel(registros, TimeZoneInfo.Utc);
        var janela = new DialogoDeHistorico { DataContext = vm };
        Assert.Equal(WorkAreaMode.Contain, WorkAreaFit.GetMode(janela));
        Assert.False(janela.ShowInTaskbar);
        Assert.Equal("Histórico das avaliações completas", janela.Title);
        var (raiz, _) = Ui.HostContent(janela, 884, 480);
        await Ui.SettleAll();

        var tabela = Ui.All<DataGrid>(raiz).Single();
        Assert.True(tabela.IsVisible);
        Assert.True(tabela.IsReadOnly);
        Assert.False(tabela.CanUserAddRows);
        Assert.False(tabela.CanUserDeleteRows);
        Assert.Equal(["Início", "Disco", "Resultado", "Duração", "Arquivo da leitura"], tabela.Columns.Select(c => (string)c.Header));
        Assert.Equal(2, tabela.Items.Count);
        foreach (var texto in new[]
                 {
                     "08/12/2026 22:15", "ST2000DM008-2UB102 · 2000,4 GB", "Concluída: Pode usar", "3 h 0 min", "captura-20261208-221500.json",
                     "07/12/2026 22:15", "Interrompida em 42%",
                 })
            Assert.Contains(Ui.All<TextBlock>(tabela), t => t.IsVisible && t.Text == texto);
        Assert.False(((FrameworkElement)janela.FindName("TextoVazio")).IsVisible);
        Assert.True(((FrameworkElement)janela.FindName("OndeFicam")).IsVisible);
        // Sem botao de apagar: so o Fechar, que responde a Enter e a Esc.
        var fechar = Ui.All<Button>(raiz).Single(b => b.IsVisible && b.Content is string);
        Assert.Equal(Strings.Dialogo_Fechar, fechar.Content);
        Assert.True(fechar.IsDefault);
        Assert.True(fechar.IsCancel);

        var vazia = new DialogoDeHistorico { DataContext = new HistoricoViewModel([], TimeZoneInfo.Utc) };
        var (raizVazia, _) = Ui.HostContent(vazia, 884, 480);
        await Ui.SettleAll();
        Assert.False(Ui.All<DataGrid>(raizVazia).Single().IsVisible);
        var texto0 = (TextBlock)vazia.FindName("TextoVazio");
        Assert.True(texto0.IsVisible);
        Assert.Equal(Strings.Historico_Vazio, texto0.Text);
        Assert.Equal(TextWrapping.Wrap, texto0.TextWrapping);
        Assert.False(((FrameworkElement)vazia.FindName("OndeFicam")).IsVisible);
    });

    [Fact]
    public void A_janela_tem_o_botao_Historico_com_dica_e_o_atalho_Ctrl_H() => Ui.Run(async () =>
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        var janela = new JanelaPrincipal { DataContext = cena.Vm };
        Ui.HostContent(janela, 1084, 681);
        await Ui.SettleAll();

        var botao = (Button)janela.FindName("BotaoHistorico");
        Assert.True(botao.IsVisible);
        Assert.True(botao.IsEnabled);
        Assert.Equal("Histórico de avaliações", botao.Content);
        Assert.Equal(Strings.Janela_HistoricoTip, botao.ToolTip);
        Assert.Contains("(Ctrl+H)", Strings.Janela_HistoricoTip);
        Assert.Same(cena.Vm.HistoricoCommand, botao.Command);
        var atalho = janela.InputBindings.OfType<KeyBinding>().Single(k => k.Key == Key.H && k.Modifiers == ModifierKeys.Control);
        Assert.Same(cena.Vm.HistoricoCommand, atalho.Command);

        atalho.Command.Execute(null);
        Assert.Single(cena.Dialogos.Historicos);
    });

    // ---- a pergunta de comecar e a faixa do resultado ----

    [Fact]
    public void A_pergunta_de_comecar_avisa_que_reiniciar_o_Windows_para_a_avaliacao_e_que_o_historico_mostra_onde_parou()
    {
        Assert.Contains("Se o Windows reiniciar (para se atualizar, por exemplo) ou o computador desligar, a avaliação também para, "
            + "e o Histórico de avaliações mostra onde ela parou.", Strings.Avaliacao_Confirmar);
        using (IdiomaDeTeste.Ingles())
            Assert.Contains("If Windows restarts (to update itself, for example) or the computer shuts down, the check also stops, "
                + "and Check history shows where it stopped.", Strings.Avaliacao_Confirmar);
    }

    private static async Task<Cenas.Cena> AvaliadaAsync(Action<Cenas.Cena, DiscoViewModel> antesDeTerminar, int percentual = 100)
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        var disco = Cenas.Escolher(cena.Vm, Seagate2Tb);
        var clique = cena.Vm.AvaliarCommand.ExecuteAsync(null);
        antesDeTerminar(cena, disco);
        cena.Avaliacao.Pendente.SetResult(Feita(cena.Avaliacao.Disco!,
            Superficie(percentual == 100 ? FimDaSuperficie.Completa : FimDaSuperficie.ParadaPorExcessoDeFalhas, percentual)));
        await clique;
        return cena;
    }

    private const string NoMesmoDisco = "A leitura com este resultado ficou guardada neste mesmo disco. Vale ter uma cópia em outro lugar: "
        + "clique em Salvar leitura e escolha um pendrive ou outro disco.";

    [Fact]
    public async Task Leitura_guardada_no_proprio_disco_avaliado_ganha_o_aviso_de_copiar_para_outro_lugar()
    {
        const string arquivo = @"D:\Leituras\LaudoDisco\capturas\captura-20261209-103000.json";
        var cena = await AvaliadaAsync((c, disco) =>
        {
            c.Avaliacao.ArquivoDaUltima = arquivo;
            c.Arquivos.DiscosDosCaminhos[arquivo] = [disco.Indice];
        });
        Assert.Equal("Avaliação concluída. " + NoMesmoDisco, cena.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Sucesso, cena.Vm.TipoDaFaixa);

        // Tambem quando a faixa e de aviso (superficie lida so em parte).
        var emParte = await AvaliadaAsync((c, disco) =>
        {
            c.Avaliacao.ArquivoDaUltima = arquivo;
            c.Arquivos.DiscosDosCaminhos[arquivo] = [disco.Indice];
        }, percentual: 12);
        Assert.EndsWith(" " + NoMesmoDisco, emParte.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, emParte.Vm.TipoDaFaixa);
    }

    [Fact]
    public async Task Leitura_guardada_em_outro_disco_ou_em_disco_desconhecido_ou_nao_guardada_nao_ganha_o_aviso()
    {
        const string arquivo = @"D:\Leituras\LaudoDisco\capturas\captura-20261209-103000.json";

        var emOutro = await AvaliadaAsync((c, disco) =>
        {
            c.Avaliacao.ArquivoDaUltima = arquivo;
            c.Arquivos.DiscosDosCaminhos[arquivo] = [disco.Indice + 1];
        });
        Assert.Equal("Avaliação concluída.", emOutro.Vm.Faixa);

        var desconhecido = await AvaliadaAsync((c, _) => c.Avaliacao.ArquivoDaUltima = arquivo);
        Assert.Equal("Avaliação concluída.", desconhecido.Vm.Faixa);

        var semArquivo = await AvaliadaAsync((c, disco) => c.Arquivos.DiscosDosCaminhos[arquivo] = [disco.Indice]);
        Assert.Equal("Avaliação concluída.", semArquivo.Vm.Faixa);

        // Nao guardou: vale o aviso de que nao guardou, nunca os dois.
        var naoGuardou = await AvaliadaAsync((c, disco) =>
        {
            c.Avaliacao.UltimaFoiGuardada = false;
            c.Avaliacao.ArquivoDaUltima = null;
            c.Arquivos.DiscosDosCaminhos[arquivo] = [disco.Indice];
        });
        Assert.Equal(Strings.Avaliacao_ConcluidaSemArquivo, naoGuardou.Vm.Faixa);
    }
}
