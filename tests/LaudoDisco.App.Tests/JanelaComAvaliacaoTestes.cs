using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>
/// O servico de avaliacao (manter o PC acordado, guardar a avaliacao, repassar a pausa) e a avaliacao desenhada na
/// janela (o mapa com o nome da legenda, o painel de andamento so no disco em avaliacao, o grupo do teste de superficie).
/// </summary>
public sealed class JanelaComAvaliacaoTestes
{
    /// <summary>Conta quantas vezes o PC foi seguro acordado e quantas foi liberado.</summary>
    private sealed class AcordadoFalso : IManterAcordado
    {
        public int Seguros { get; private set; }
        public int Liberados { get; private set; }

        public IDisposable Segurar()
        {
            Seguros++;
            return new Liberar(this);
        }

        private sealed class Liberar(AcordadoFalso dono) : IDisposable
        {
            public void Dispose() => dono.Liberados++;
        }
    }

    /// <summary>Lista que falha: o disco foi desligado (erro de leitura) ou um defeito do programa (outro erro).</summary>
    private sealed class CanaisQueFalham(Exception erro) : IFabricaDeCanais
    {
        public IReadOnlyList<DescritorWindows> Listar() => throw erro;
        public IReadOnlyList<ICanalDeDisco> Abrir(DescritorWindows disco) => throw erro;
    }

    private sealed class FontesQueFalham : IFabricaDeFontes
    {
        public IFonteDeBlocos Abrir(DescritorWindows disco) => throw new ErroDeLeitura("Abrir", 2, "não abriu");
    }

    /// <summary>Uma rodada que o teste controla: devolve o resultado dado e conta pausas.</summary>
    private sealed class RodadaFalsa(Func<CancellationToken, Task<AvaliacaoFeita>> faz) : IRodadaDeAvaliacao
    {
        public int Pausas { get; private set; }
        public int Continuacoes { get; private set; }
        public Task<AvaliacaoFeita> RodarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct) => faz(ct);
        public void Pausar() => Pausas++;
        public void Continuar() => Continuacoes++;
    }

    private static DiscoCapturado Disco() => CapturaDeTeste.Disco("rodada-3.json", "ST2000DM008-2UB102");

    private static IRodadaDeAvaliacao Real(Exception erro)
    {
        var canais = new CanaisQueFalham(erro);
        var relogio = TimeProvider.System;
        return new RodadaCompleta(new AvaliacaoCompleta(canais, new FontesQueFalham(), new LeitorDeDiscos(canais, relogio), relogio,
            new OpcoesDeSuperficie()));
    }

    [Fact]
    public async Task Manter_acordado_e_desfeito_mesmo_quando_a_avaliacao_falha()
    {
        foreach (var erro in new Exception[] { new ErroDeLeitura("Listar", 21, "O disco não está pronto."), new InvalidOperationException("defeito") })
        {
            var acordado = new AcordadoFalso();
            var servico = new ServicoDeAvaliacao(() => Real(erro), acordado, TimeProvider.System, pasta: null);

            var falha = await Assert.ThrowsAnyAsync<Exception>(() =>
                servico.AvaliarAsync(Disco(), new Progress<AndamentoDaAvaliacao>(), CancellationToken.None));

            Assert.Same(erro, falha);
            Assert.Equal(1, acordado.Seguros);
            Assert.Equal(1, acordado.Liberados);
        }
    }

    [Fact]
    public async Task Manter_acordado_vale_do_comeco_ao_fim_e_e_desfeito_quando_termina()
    {
        var acordado = new AcordadoFalso();
        var liberar = new TaskCompletionSource<AvaliacaoFeita>();
        var servico = new ServicoDeAvaliacao(() => new RodadaFalsa(_ => liberar.Task), acordado, TimeProvider.System, pasta: null);

        var tarefa = servico.AvaliarAsync(Disco(), new Progress<AndamentoDaAvaliacao>(), CancellationToken.None);
        await Esperar(() => acordado.Seguros == 1);
        Assert.Equal(0, acordado.Liberados);
        liberar.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await tarefa;
        Assert.Equal(1, acordado.Liberados);
    }

    [Fact]
    public async Task Pausa_pedida_logo_no_comeco_chega_a_rodada()
    {
        var liberar = new TaskCompletionSource<AvaliacaoFeita>();
        var rodada = new RodadaFalsa(_ => liberar.Task);
        var servico = new ServicoDeAvaliacao(() => rodada, new AcordadoFalso(), TimeProvider.System, pasta: null);

        var tarefa = servico.AvaliarAsync(Disco(), new Progress<AndamentoDaAvaliacao>(), CancellationToken.None);
        servico.Pausar();
        await Esperar(() => rodada.Pausas >= 1);
        servico.Continuar();
        await Esperar(() => rodada.Continuacoes >= 1);
        liberar.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await tarefa;
    }

    [Fact]
    public async Task A_avaliacao_feita_fica_guardada_na_pasta_das_leituras()
    {
        var pasta = Path.Combine(Path.GetTempPath(), "laudodisco-avaliacao-" + Guid.NewGuid().ToString("N"));
        try
        {
            var disco = Disco();
            var superficie = new ResultadoDaSuperficie(FimDaSuperficie.Completa, 1000, 1000, 0, 0, 0, 0,
                Enumerable.Repeat(EstadoDoBloco.Bom, 1000).ToList(), 10, 0, true, 40);
            var depois = disco with { Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false) };
            var servico = new ServicoDeAvaliacao(() => new RodadaFalsa(_ => Task.FromResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, depois))),
                new AcordadoFalso(), new RelogioFalso(Cenas.Agora), pasta);

            await servico.AvaliarAsync(disco, new Progress<AndamentoDaAvaliacao>(), CancellationToken.None);

            var arquivo = Assert.Single(Directory.GetFiles(pasta, "captura-*.json"));
            var guardada = Captura.DeJson(File.ReadAllText(arquivo));
            Assert.NotNull(Assert.Single(guardada.Discos).Avaliacao);
        }
        finally
        {
            if (Directory.Exists(pasta)) Directory.Delete(pasta, recursive: true);
        }
    }

    [Fact]
    public async Task Pasta_que_nao_aceita_gravar_devolve_a_avaliacao_e_diz_que_nao_guardou()
    {
        // Um arquivo com o nome da pasta: a pasta nao pode ser criada nem usada.
        var ocupado = Path.Combine(Path.GetTempPath(), "laudodisco-nao-e-pasta-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(ocupado, "");
        try
        {
            var disco = Disco();
            var superficie = new ResultadoDaSuperficie(FimDaSuperficie.Completa, 1000, 1000, 0, 0, 0, 0,
                Enumerable.Repeat(EstadoDoBloco.Bom, 1000).ToList(), 10, 0, true, 40);
            var depois = disco with { Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false) };
            var servico = new ServicoDeAvaliacao(() => new RodadaFalsa(_ => Task.FromResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, depois))),
                new AcordadoFalso(), new RelogioFalso(Cenas.Agora), Path.Combine(ocupado, "capturas"));

            var feita = await servico.AvaliarAsync(disco, new Progress<AndamentoDaAvaliacao>(), CancellationToken.None);

            Assert.Same(depois, feita.Disco);
            Assert.False(servico.UltimaFoiGuardada);
            Assert.Contains("Não foi possível guardar o arquivo da avaliação em Documentos.", TestErrorLog.Read());

            // A seguinte, numa pasta que aceita, volta a dizer que guardou.
            var pasta = Path.Combine(Path.GetTempPath(), "laudodisco-avaliacao-" + Guid.NewGuid().ToString("N"));
            try
            {
                var outro = new ServicoDeAvaliacao(() => new RodadaFalsa(_ => Task.FromResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, depois))),
                    new AcordadoFalso(), new RelogioFalso(Cenas.Agora), pasta);
                await outro.AvaliarAsync(disco, new Progress<AndamentoDaAvaliacao>(), CancellationToken.None);
                Assert.True(outro.UltimaFoiGuardada);
            }
            finally
            {
                if (Directory.Exists(pasta)) Directory.Delete(pasta, recursive: true);
            }
        }
        finally
        {
            File.Delete(ocupado);
        }
    }

    [Fact]
    public async Task Recusa_nao_guarda_arquivo()
    {
        var pasta = Path.Combine(Path.GetTempPath(), "laudodisco-avaliacao-" + Guid.NewGuid().ToString("N"));
        var servico = new ServicoDeAvaliacao(
            () => new RodadaFalsa(_ => Task.FromResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoMudou, null))),
            new AcordadoFalso(), new RelogioFalso(Cenas.Agora), pasta);
        await servico.AvaliarAsync(Disco(), new Progress<AndamentoDaAvaliacao>(), CancellationToken.None);
        Assert.False(Directory.Exists(pasta) && Directory.GetFiles(pasta).Length > 0);
    }

    [Fact]
    public void Manter_acordado_de_verdade_segura_e_libera_na_mesma_linha()
    {
        // A funcao do Windows vale por linha de execucao: as duas chamadas acontecem na linha propria do ManterAcordado.
        var linhas = new List<int>();
        var acordado = new ManterAcordado((_, linha) => { lock (linhas) linhas.Add(linha); return 1; });
        using (acordado.Segurar()) { }
        Assert.Equal(2, linhas.Count);
        Assert.Equal(linhas[0], linhas[1]);
        Assert.NotEqual(Environment.CurrentManagedThreadId, linhas[0]);
    }

    private static async Task Esperar(Func<bool> condicao)
    {
        for (var i = 0; i < 500 && !condicao(); i++) await Task.Delay(10);
        Assert.True(condicao());
    }

    // ---- a tela ----

    private static async Task<(JanelaPrincipal Janela, FrameworkElement Raiz, Cenas.Cena Cena, Task Clique)> EmAndamentoNaTelaAsync()
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(cena.Vm, "ST2000DM008-2UB102");
        var clique = cena.Vm.AvaliarCommand.ExecuteAsync(null);
        var mapa = Enumerable.Repeat(EstadoDoBloco.Bom, 368).Concat(Enumerable.Repeat(EstadoDoBloco.Lento, 2))
            .Concat(Enumerable.Repeat(EstadoDoBloco.NaoLido, 630)).ToList();
        cena.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou,
            new AndamentoDaSuperficie(370, 1000, 96_000_000, 4320, mapa, 41, false, false, 2, 0, 0)));
        var janela = new JanelaPrincipal { DataContext = cena.Vm };
        var (raiz, _) = Ui.HostContent(janela, 1084, 681);
        await Ui.SettleAll();
        return (janela, raiz, cena, clique);
    }

    [Fact]
    public void O_mapa_e_desenhado_sem_um_elemento_por_celula_e_o_leitor_de_tela_ouve_a_legenda() => Ui.Run(async () =>
    {
        var (janela, _, cena, clique) = await EmAndamentoNaTelaAsync();
        var painel = (PainelDoDisco)janela.FindName("Painel");
        var mapa = Assert.Single(Ui.All<MapaDoDisco>(painel), m => m.IsVisible);
        Assert.Equal(0, VisualTreeHelper.GetChildrenCount(mapa));
        Assert.Equal(cena.Vm.Avaliacao!.Legenda, AutomationProperties.GetName(mapa));
        Assert.Equal(cena.Vm.Avaliacao.Legenda, new MapaDoDisco.Par(mapa).GetName());
        foreach (var parte in new[]
                 {
                     "Regiões boas: 368", "Regiões lentas: 2", "Regiões com erro: 0", "Regiões sem resposta: 0",
                     "Regiões ainda não lidas: 630",
                 })
            Assert.Contains(Ui.All<System.Windows.Controls.TextBlock>(painel), t => t.IsVisible && t.Text == parte);

        // Outro disco escolhido: o andamento nao aparece no painel dele.
        Cenas.Escolher(cena.Vm, "ST500VT000-1DK142");
        await Ui.SettleAll();
        Assert.False(((FrameworkElement)painel.FindName("PainelDaAvaliacao")).IsVisible);

        cena.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;
    });

    [Fact]
    public void Depois_da_avaliacao_o_grupo_do_teste_de_superficie_mostra_o_mapa_e_a_legenda() => Ui.Run(async () =>
    {
        var (janela, _, cena, clique) = await EmAndamentoNaTelaAsync();
        var disco = cena.Avaliacao.Disco!;
        var superficie = new ResultadoDaSuperficie(FimDaSuperficie.Completa, 1000, 1000, 0, 0, 0, 0,
            Enumerable.Repeat(EstadoDoBloco.Bom, 1000).ToList(), 10, 0, true, 40);
        cena.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma,
            disco with { Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false) }));
        await clique;
        await Ui.SettleAll();

        var painel = (PainelDoDisco)janela.FindName("Painel");
        var d = cena.Vm.DiscoEscolhido!;
        Assert.False(((FrameworkElement)painel.FindName("PainelDaAvaliacao")).IsVisible);
        Assert.True(((FrameworkElement)painel.FindName("GrupoDaSuperficie")).IsVisible);
        Assert.Contains(Ui.All<System.Windows.Controls.TextBlock>(painel), t => t.IsVisible && t.Text == "Teste de superfície");
        // A legenda conta regioes do mapa, nao os trechos do laudo: o grupo diz o que e cada quadrado.
        Assert.Contains(Ui.All<System.Windows.Controls.TextBlock>((FrameworkElement)painel.FindName("GrupoDaSuperficie")),
            t => t.IsVisible && t.Text == "Mapa do disco (cada quadrado é uma região do disco)");
        foreach (var parte in d.PartesDaLegendaDaSuperficie)
            Assert.Contains(Ui.All<System.Windows.Controls.TextBlock>(painel), t => t.IsVisible && t.Text == parte.Texto);
        Assert.Contains(Ui.All<System.Windows.Controls.TextBlock>(painel), t => t.IsVisible && t.Text == d.TextoDaSuperficie);
        Assert.Contains(Ui.All<System.Windows.Controls.TextBlock>(painel), t => t.IsVisible && t.Text == d.Rodape);
        var mapa = Assert.Single(Ui.All<MapaDoDisco>(painel), m => m.IsVisible);
        Assert.Equal(d.LegendaDaSuperficie, AutomationProperties.GetName(mapa));
    });

    [Fact]
    public void A_barra_de_tarefas_mostra_o_percentual() => Ui.Run(async () =>
    {
        var (janela, _, cena, clique) = await EmAndamentoNaTelaAsync();
        Assert.NotNull(janela.TaskbarItemInfo);
        Assert.Equal(System.Windows.Shell.TaskbarItemProgressState.Normal, janela.TaskbarItemInfo.ProgressState);
        Assert.Equal(0.37, janela.TaskbarItemInfo.ProgressValue, 3);

        cena.Vm.Avaliacao!.PausarOuContinuarCommand.Execute(null);
        await Ui.SettleAll();
        Assert.Equal(System.Windows.Shell.TaskbarItemProgressState.Paused, janela.TaskbarItemInfo.ProgressState);

        cena.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;
        await Ui.SettleAll();
        Assert.Equal(System.Windows.Shell.TaskbarItemProgressState.None, janela.TaskbarItemInfo.ProgressState);
    });
}
