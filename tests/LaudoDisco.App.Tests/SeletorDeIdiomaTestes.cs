using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Windows.Controls;
using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>
/// O seletor "Idioma / Language" no topo da janela: mostra o idioma em que a janela esta, guarda a escolha, pergunta no
/// idioma novo se reabre agora e fica desligado, com o motivo, durante a leitura e a avaliacao completa.
/// </summary>
public sealed partial class SeletorDeIdiomaTestes
{
    private const string Seagate2Tb = "ST2000DM008-2UB102";

    [GeneratedRegex("[À-ÿ]")]
    private static partial Regex Acentuada();

    private static OpcaoDeIdioma Opcao(JanelaPrincipalViewModel vm, Idioma idioma) => vm.Idiomas.Single(o => o.Idioma == idioma);

    [Fact]
    public async Task Abre_mostrando_o_idioma_atual()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        Assert.Equal(Idioma.Portugues, c.Vm.IdiomaEscolhido.Idioma);
        Assert.Equal(["Português", "English"], c.Vm.Idiomas.Select(o => o.Nome));
        Assert.Equal([Idioma.Portugues, Idioma.Ingles], c.Vm.Idiomas.Select(o => o.Idioma));
        Assert.Null(c.Vm.IdiomaDisabledReason);
        Assert.True(c.Vm.IdiomaLigado);
    }

    [Fact]
    public async Task Os_nomes_dos_idiomas_sao_os_mesmos_com_a_janela_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var c = await Cenas.LidaAsync("rodada-3.json");
        Assert.Equal(Idioma.Ingles, c.Vm.IdiomaEscolhido.Idioma);
        Assert.Equal(["Português", "English"], c.Vm.Idiomas.Select(o => o.Nome));
    }

    [Fact]
    public async Task Trocar_guarda_pergunta_e_reabre()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Dialogos.ConfirmaReabrir = true;
        // Guarda antes de perguntar e so reabre depois do "sim".
        c.Idioma.AoGuardar = () => Assert.Empty(c.Dialogos.ReaberturasPerguntadas);
        c.Idioma.AoReabrir = () => Assert.Single(c.Dialogos.ReaberturasPerguntadas);

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal([Idioma.Ingles], c.Idioma.Guardados);
        Assert.Equal([(Idioma.Ingles, ResultadoNaTela.Nenhum, true)], c.Dialogos.ReaberturasPerguntadas);
        Assert.Equal([Idioma.Ingles], c.Idioma.Reabertos);
        Assert.Empty(c.Dialogos.IdiomasNaoGuardados);
    }

    // A troca de janela da reabertura (App.TrocarDeJanela), sem a Application: a janela nova pode nao abrir.

    [Theory]
    [InlineData(true)]    // a janela nova lancou
    [InlineData(false)]   // a janela nova nao montou
    public async Task Se_a_janela_nova_nao_abre_a_antiga_segue_no_idioma_dela_e_pode_reabrir_de_novo(bool lanca)
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Dialogos.ConfirmaReabrir = true;
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        Assert.Equal([Idioma.Ingles], c.Idioma.Reabertos);

        var definidos = new List<Idioma>();
        var registrados = new List<Exception>();
        string? aviso = null;
        var fechou = false;
        var trocou = App.TrocarDeJanela(Idioma.Ingles, c.Vm,
            () => lanca ? throw new InvalidOperationException("a janela nova falhou") : false,
            () => fechou = true, definidos.Add, registrados.Add, texto => aviso = texto);

        Assert.False(trocou);
        Assert.False(fechou);
        Assert.Equal([Idioma.Ingles, Idioma.Portugues], definidos);   // o idioma volta ao de antes
        Assert.Equal(lanca ? 1 : 0, registrados.Count);
        Assert.Equal("A janela no idioma novo não abriu. Esta janela continua aberta, no idioma de antes. Feche o programa e "
            + "abra de novo; se o problema continuar, copie a pasta do programa de novo.", aviso);

        // A janela antiga nao ficou presa na reabertura: o seletor troca e pergunta de novo.
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Portugues);
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        Assert.Equal([Idioma.Ingles, Idioma.Ingles], c.Idioma.Reabertos);
    }

    [Fact]
    public async Task Com_a_janela_nova_aberta_a_antiga_fecha()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Dialogos.ConfirmaReabrir = true;
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        var definidos = new List<Idioma>();
        string? aviso = null;
        var fechou = false;

        Assert.True(App.TrocarDeJanela(Idioma.Ingles, c.Vm, () => true, () => fechou = true, definidos.Add, _ => { },
            texto => aviso = texto));
        Assert.True(fechou);
        Assert.Equal([Idioma.Ingles], definidos);
        Assert.Null(aviso);
    }

    [Fact]
    public async Task Depois_nao_reabre_e_mantem_a_escolha()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Dialogos.ConfirmaReabrir = false;

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Single(c.Dialogos.ReaberturasPerguntadas);
        Assert.Empty(c.Idioma.Reabertos);
        Assert.Equal(Idioma.Ingles, c.Vm.IdiomaEscolhido.Idioma);
        // A janela segue no idioma de antes ate fechar.
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Atual);
    }

    [Fact]
    public async Task Voltar_ao_idioma_da_janela_guarda_e_nao_pergunta()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Dialogos.ConfirmaReabrir = false;
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Portugues);

        Assert.Equal([Idioma.Ingles, Idioma.Portugues], c.Idioma.Guardados);
        Assert.Single(c.Dialogos.ReaberturasPerguntadas);   // so a primeira troca perguntou
        Assert.Empty(c.Idioma.Reabertos);
        Assert.Equal(Idioma.Portugues, c.Vm.IdiomaEscolhido.Idioma);
    }

    [Fact]
    public async Task Com_resultado_de_avaliacao_na_tela_a_pergunta_avisa()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        var disco = Cenas.Escolher(c.Vm, Seagate2Tb).Capturado!;
        c.Dialogos.ConfirmaReabrir = false;
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        var superficie = new ResultadoDaSuperficie(FimDaSuperficie.Completa, 2_000_000_000_000, 2_000_000_000_000, 0, 0, 0, 0,
            Enumerable.Repeat(EstadoDoBloco.Bom, 1000).ToList(), 3600, 0, true, 44);
        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false),
        }));
        await clique;
        Assert.Null(c.Vm.Avaliacao);

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal([(Idioma.Ingles, ResultadoNaTela.Guardado, true)], c.Dialogos.ReaberturasPerguntadas);
    }

    /// <summary>Avalia o Seagate ate o fim; o servico diz se guardou o arquivo da avaliacao em Documentos.</summary>
    private static async Task<Cenas.Cena> AvaliadaAsync(bool guardada)
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        var disco = Cenas.Escolher(c.Vm, Seagate2Tb).Capturado!;
        c.Avaliacao.UltimaFoiGuardada = guardada;
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        var superficie = new ResultadoDaSuperficie(FimDaSuperficie.Completa, 2_000_000_000_000, 2_000_000_000_000, 0, 0, 0, 0,
            Enumerable.Repeat(EstadoDoBloco.Bom, 1000).ToList(), 3600, 0, true, 44);
        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false),
        }));
        await clique;
        Assert.Null(c.Vm.Avaliacao);
        return c;
    }

    [Fact]
    public async Task Com_resultado_que_nao_foi_guardado_a_pergunta_diz_que_ele_se_perde()
    {
        var c = await AvaliadaAsync(guardada: false);
        c.Dialogos.ConfirmaReabrir = false;

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal([(Idioma.Ingles, ResultadoNaTela.NaoGuardado, true)], c.Dialogos.ReaberturasPerguntadas);
    }

    [Fact]
    public async Task Resultado_nao_guardado_e_depois_salvo_volta_a_contar_como_guardado()
    {
        var c = await AvaliadaAsync(guardada: false);
        c.Dialogos.ConfirmaReabrir = false;
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\leitura.json";
        c.Vm.SalvarCommand.Execute(null);
        Assert.Single(c.Arquivos.Gravados);

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal([(Idioma.Ingles, ResultadoNaTela.Guardado, true)], c.Dialogos.ReaberturasPerguntadas);
    }

    [Fact]
    public async Task Sem_os_textos_em_ingles_escolher_ingles_avisa_e_nao_guarda_nem_reabre()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Idioma.InglesDisponivel = false;

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal(1, c.Dialogos.IdiomaIndisponivelAvisado);
        Assert.Empty(c.Idioma.Guardados);
        Assert.Empty(c.Dialogos.ReaberturasPerguntadas);
        Assert.Empty(c.Idioma.Reabertos);
        Assert.Equal(Idioma.Portugues, c.Vm.IdiomaEscolhido.Idioma);
    }

    [Fact]
    public void O_aviso_de_ingles_indisponivel_diz_por_que_e_o_que_fazer()
    {
        var (texto, titulo) = Dialogos.AvisoDeInglesIndisponivel();
        Assert.Equal("Idioma", titulo);
        Assert.Contains("pasta en", texto);
        Assert.Contains("Extraia de novo a pasta inteira", texto);

        using var _ = IdiomaDeTeste.Ingles();
        var (emIngles, _) = Dialogos.AvisoDeInglesIndisponivel();
        Assert.Contains("en folder", emIngles);
        Assert.Contains("Extract the whole", emIngles);
    }

    [Fact]
    public void O_idioma_de_verdade_sabe_que_o_ingles_esta_ao_lado_do_programa()
    {
        // Nos testes, a pasta en esta ao lado: o ingles esta disponivel.
        var idioma = new IdiomaDaJanela(_ => { }, Path.GetTempPath(), Path.GetTempPath());
        Assert.True(idioma.InglesDisponivel);
    }

    [Fact]
    public void Com_arquivo_aberto_a_pergunta_avisa()
    {
        var c = Cenas.ComRelatorio("hd2.txt");
        Assert.True(c.Vm.VendoArquivo);
        c.Dialogos.ConfirmaReabrir = false;

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal([(Idioma.Ingles, ResultadoNaTela.Guardado, true)], c.Dialogos.ReaberturasPerguntadas);
    }

    [Fact]
    public async Task Sem_conseguir_guardar_avisa_e_ainda_oferece_reabrir()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Idioma.Guarda = false;
        c.Dialogos.ConfirmaReabrir = true;

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal([Idioma.Ingles], c.Dialogos.IdiomasNaoGuardados);
        Assert.Equal([(Idioma.Ingles, ResultadoNaTela.Nenhum, false)], c.Dialogos.ReaberturasPerguntadas);
        Assert.Equal([Idioma.Ingles], c.Idioma.Reabertos);
        Assert.Equal(Idioma.Ingles, c.Vm.IdiomaEscolhido.Idioma);
    }

    [Fact]
    public async Task Sem_conseguir_guardar_e_sem_reabrir_o_seletor_volta_ao_idioma_da_janela()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Idioma.Guarda = false;
        c.Dialogos.ConfirmaReabrir = false;
        var avisos = new List<string?>();
        c.Vm.PropertyChanged += (_, e) => avisos.Add(e.PropertyName);

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);

        Assert.Equal([(Idioma.Ingles, ResultadoNaTela.Nenhum, false)], c.Dialogos.ReaberturasPerguntadas);
        Assert.Empty(c.Idioma.Reabertos);
        Assert.Equal(Idioma.Portugues, c.Vm.IdiomaEscolhido.Idioma);
        Assert.True(avisos.Count(p => p == nameof(JanelaPrincipalViewModel.IdiomaEscolhido)) >= 2);
    }

    [Fact]
    public void Sem_conseguir_guardar_e_sem_reabrir_o_seletor_da_janela_volta() => Ui.Run(async () =>
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Idioma.Guarda = false;
        c.Dialogos.ConfirmaReabrir = false;
        var janela = new JanelaPrincipal { DataContext = c.Vm };
        Ui.HostContent(janela, 1084, 681);
        await Ui.SettleAll();

        var seletor = (ComboBox)janela.FindName("SeletorDeIdioma");
        seletor.SelectedItem = Opcao(c.Vm, Idioma.Ingles);
        await Ui.SettleAll();

        Assert.Equal(Opcao(c.Vm, Idioma.Portugues), seletor.SelectedItem);
    });

    [Fact]
    public async Task Durante_a_leitura_o_seletor_esta_desligado_com_motivo()
    {
        var c = Cenas.Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        var leitura = c.Vm.InicializarAsync();
        Assert.Equal(Strings.Reason_Aguarde, c.Vm.IdiomaDisabledReason);
        Assert.False(c.Vm.IdiomaLigado);

        // Mesmo que alguem tente trocar (o comando, nao so a tela, recusa): nada e guardado nem reaberto.
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        Assert.Equal(Idioma.Portugues, c.Vm.IdiomaEscolhido.Idioma);
        Assert.Empty(c.Idioma.Guardados);
        Assert.Empty(c.Dialogos.ReaberturasPerguntadas);
        Assert.Empty(c.Idioma.Reabertos);

        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await leitura;
        Assert.Null(c.Vm.IdiomaDisabledReason);
        Assert.True(c.Vm.IdiomaLigado);
    }

    [Fact]
    public async Task Durante_a_avaliacao_o_seletor_esta_desligado_com_motivo()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(c.Vm, Seagate2Tb);
        var avisos = new List<string?>();
        c.Vm.PropertyChanged += (_, e) => avisos.Add(e.PropertyName);
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        Assert.NotNull(c.Vm.Avaliacao);
        Assert.Equal(Strings.Reason_AguardeAvaliacao, c.Vm.IdiomaDisabledReason);
        Assert.False(c.Vm.IdiomaLigado);
        Assert.Contains(nameof(JanelaPrincipalViewModel.IdiomaDisabledReason), avisos);
        Assert.Contains(nameof(JanelaPrincipalViewModel.IdiomaLigado), avisos);

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        Assert.Equal(Idioma.Portugues, c.Vm.IdiomaEscolhido.Idioma);
        Assert.Empty(c.Idioma.Guardados);
        Assert.Empty(c.Idioma.Reabertos);

        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;
        Assert.Null(c.Vm.IdiomaDisabledReason);
    }

    [Fact]
    public async Task Escolher_o_mesmo_idioma_nao_faz_nada()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");

        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Portugues);

        Assert.Empty(c.Idioma.Guardados);
        Assert.Empty(c.Dialogos.ReaberturasPerguntadas);
        Assert.Empty(c.Dialogos.IdiomasNaoGuardados);
        Assert.Empty(c.Idioma.Reabertos);
    }

    [Theory]
    [InlineData(ResultadoNaTela.Nenhum, true)]
    [InlineData(ResultadoNaTela.Guardado, true)]
    [InlineData(ResultadoNaTela.NaoGuardado, true)]
    [InlineData(ResultadoNaTela.Nenhum, false)]
    [InlineData(ResultadoNaTela.Guardado, false)]
    [InlineData(ResultadoNaTela.NaoGuardado, false)]
    public void A_pergunta_sai_no_idioma_novo(ResultadoNaTela resultado, bool guardada)
    {
        // O programa esta em portugues: a pergunta de ir para o ingles ja sai em ingles, sem trocar o idioma antes.
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Atual);
        var (texto, titulo) = Dialogos.PerguntaDeReabrir(Idioma.Ingles, resultado, guardada);
        Assert.DoesNotMatch(Acentuada(), texto);
        Assert.DoesNotMatch(Acentuada(), titulo);
        Assert.StartsWith("Reopen the window in English now?", texto);
        // So o resultado guardado aponta o arquivo; o nao guardado diz que se perde e ensina a guardar antes.
        Assert.Equal(resultado == ResultadoNaTela.Guardado, texto.Contains(@"Documents\LaudoDisco\capturas", StringComparison.Ordinal));
        Assert.Equal(resultado == ResultadoNaTela.NaoGuardado, texto.Contains("was not saved to a file and will be lost", StringComparison.Ordinal));
        Assert.Equal(resultado == ResultadoNaTela.NaoGuardado, texto.Contains("do not reopen now: use Save reading first", StringComparison.Ordinal));
        // Guardada, "agora nao" vale na proxima abertura; nao guardada, a escolha nao fica.
        Assert.Equal(guardada, texto.Contains("the next time you open the program, it opens in English", StringComparison.Ordinal));
        Assert.Equal(!guardada, texto.Contains("could not be saved", StringComparison.Ordinal));
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Atual);

        using var _ = IdiomaDeTeste.Ingles();
        var (emPortugues, _) = Dialogos.PerguntaDeReabrir(Idioma.Portugues, resultado, guardada);
        Assert.StartsWith("Reabrir a janela em português agora?", emPortugues);
        Assert.Equal(resultado == ResultadoNaTela.Guardado, emPortugues.Contains(@"Documentos\LaudoDisco\capturas", StringComparison.Ordinal));
        Assert.Equal(resultado == ResultadoNaTela.NaoGuardado, emPortugues.Contains("não foi guardado em arquivo e se perde", StringComparison.Ordinal));
        Assert.Equal(resultado == ResultadoNaTela.NaoGuardado, emPortugues.Contains("não reabra agora: use Salvar leitura antes", StringComparison.Ordinal));
        Assert.Equal(guardada, emPortugues.Contains("da próxima vez que você abrir o programa, ele abre em português", StringComparison.Ordinal));
        Assert.Equal(!guardada, emPortugues.Contains("não pôde ser guardada", StringComparison.Ordinal));
    }

    [Fact]
    public void O_aviso_de_escolha_nao_guardada_sai_no_idioma_novo()
    {
        var (texto, titulo) = Dialogos.AvisoDeIdiomaNaoGuardado(Idioma.Ingles);
        Assert.DoesNotMatch(Acentuada(), texto + titulo);
        Assert.Contains("only this time", texto);

        using var _ = IdiomaDeTeste.Ingles();
        var (emPortugues, _) = Dialogos.AvisoDeIdiomaNaoGuardado(Idioma.Portugues);
        Assert.Contains("só desta vez", emPortugues);
    }

    [Fact]
    public void O_seletor_existe_na_janela_e_tem_nome_para_leitor_de_tela() => Ui.Run(async () =>
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        var janela = new JanelaPrincipal { DataContext = c.Vm };
        var (raiz, _) = Ui.HostContent(janela, 1084, 681);
        await Ui.SettleAll();

        var seletor = (ComboBox)janela.FindName("SeletorDeIdioma");
        Assert.True(seletor.IsVisible);
        Assert.True(seletor.IsEnabled);
        Assert.Equal("Idioma / Language", AutomationProperties.GetName(seletor));
        Assert.Equal(2, seletor.Items.Count);
        Assert.Equal(c.Vm.IdiomaEscolhido, seletor.SelectedItem);
        Assert.Contains(Ui.All<TextBlock>(seletor), t => t.IsVisible && t.Text == "Português");
        Assert.Contains(Ui.All<ComboBox>(raiz), s => ReferenceEquals(s, seletor));
    });

    [Fact]
    public void Durante_a_leitura_o_seletor_da_janela_fica_desligado_e_diz_por_que() => Ui.Run(async () =>
    {
        var c = Cenas.Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        var janela = new JanelaPrincipal { DataContext = c.Vm };
        Ui.HostContent(janela, 1084, 681);
        var leitura = c.Vm.InicializarAsync();
        await Ui.SettleAll();

        var seletor = (ComboBox)janela.FindName("SeletorDeIdioma");
        Assert.False(seletor.IsEnabled);
        Assert.Equal(Strings.Reason_Aguarde, seletor.ToolTip);
        Assert.True(ToolTipService.GetShowOnDisabled(seletor));

        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await leitura;
        await Ui.SettleAll();
        Assert.True(seletor.IsEnabled);
        Assert.NotEqual(Strings.Reason_Aguarde, seletor.ToolTip);
    });

    [Fact]
    public void Escolher_na_janela_chega_ao_view_model() => Ui.Run(async () =>
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Dialogos.ConfirmaReabrir = false;
        var janela = new JanelaPrincipal { DataContext = c.Vm };
        Ui.HostContent(janela, 1084, 681);
        await Ui.SettleAll();

        var seletor = (ComboBox)janela.FindName("SeletorDeIdioma");
        seletor.SelectedItem = Opcao(c.Vm, Idioma.Ingles);
        await Ui.SettleAll();

        Assert.Equal([Idioma.Ingles], c.Idioma.Guardados);
        Assert.Equal(Idioma.Ingles, c.Vm.IdiomaEscolhido.Idioma);
    });

    // ---- a janela antiga, fechada pela troca, nao comeca mais nada ----

    [Fact]
    public async Task Fechada_nao_le_quando_a_espera_do_aviso_de_disco_vence_depois()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Vm.EsperaDaMudanca = TimeSpan.FromMilliseconds(50);
        var mudou = c.Vm.DiscosMudaramAsync();
        c.Vm.CancelarLeitura();
        c.Vm.JanelaFechou();
        await mudou;

        Assert.Equal(1, c.Servico.Chamadas);   // so a primeira leitura
        Assert.False(c.Vm.Ocupado);
    }

    [Fact]
    public async Task Fechada_nao_le_nem_avalia_nem_atende_aviso_novo()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(c.Vm, Seagate2Tb);
        c.Vm.EsperaDaMudanca = TimeSpan.Zero;
        c.Vm.JanelaFechou();

        await c.Vm.DiscosMudaramAsync();
        await c.Vm.LerDeNovoCommand.ExecuteAsync(null);
        await c.Vm.AvaliarCommand.ExecuteAsync(null);

        Assert.Equal(1, c.Servico.Chamadas);
        Assert.Empty(c.Dialogos.AvaliacoesPerguntadas);
        Assert.Equal(0, c.Avaliacao.Chamadas);
        Assert.False(c.Vm.LerDeNovoCommand.CanExecute(null));
        Assert.False(c.Vm.AvaliarCommand.CanExecute(null));
    }

    [Fact]
    public void Fechar_a_janela_avisa_o_view_model() => Ui.Run(async () =>
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        // Nunca mostrada: fechar uma janela que nao apareceu tambem chega ao OnClosed.
        var janela = new JanelaPrincipal { DataContext = c.Vm };
        janela.Close();
        await Ui.SettleAll();
        Assert.True(c.Vm.Fechada);
    });

    [Fact]
    public async Task Pedida_a_reabertura_o_aviso_de_disco_nao_le_ate_a_janela_nova()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Vm.EsperaDaMudanca = TimeSpan.Zero;
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        Assert.Single(c.Idioma.Reabertos);

        await c.Vm.DiscosMudaramAsync();

        Assert.Equal(1, c.Servico.Chamadas);
        Assert.True(c.Vm.ConfirmarReabertura());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reabertura_desiste_se_a_janela_antiga_ficou_ocupada(bool guardou)
    {
        var servico = ServicoDeLeituraFalso.ProntaDepoisPendente(CapturaDeTeste.Carregar("rodada-3.json"), out var pendente);
        var c = Cenas.Criar(servico);
        await c.Vm.InicializarAsync();
        c.Idioma.Guarda = guardou;
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        Assert.Single(c.Idioma.Reabertos);

        // Entre o pedido e a janela nova, uma leitura comecou (por exemplo, F5).
        var leitura = c.Vm.LerDeNovoCommand.ExecuteAsync(null);
        Assert.True(c.Vm.Ocupado);
        Assert.False(c.Vm.ConfirmarReabertura());

        // A janela fica no idioma dela; a escolha guardada continua mostrada, a nao guardada volta.
        Assert.Equal(guardou ? Idioma.Ingles : Idioma.Portugues, c.Vm.IdiomaEscolhido.Idioma);
        Assert.Equal([Idioma.Ingles], c.Idioma.Guardados);
        Assert.False(c.Vm.Fechada);

        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await leitura;
        Assert.True(c.Vm.IdiomaLigado);

        // Depois de desistir, o aviso de disco volta a ler a lista.
        c.Vm.EsperaDaMudanca = TimeSpan.Zero;
        await c.Vm.DiscosMudaramAsync();
        Assert.Equal(3, servico.Chamadas);
    }

    [Fact]
    public async Task Fechada_nao_aceita_reabrir()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        c.Vm.JanelaFechou();
        Assert.False(c.Vm.ConfirmarReabertura());
        c.Vm.IdiomaEscolhido = Opcao(c.Vm, Idioma.Ingles);
        Assert.Empty(c.Idioma.Guardados);
    }

    [Fact]
    public void O_idioma_da_janela_de_verdade_guarda_ao_lado_do_programa_e_reabre_pelo_programa()
    {
        var pasta = Path.Combine(Path.GetTempPath(), "laudodisco-idioma-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        try
        {
            var reabertos = new List<Idioma>();
            var idioma = new IdiomaDaJanela(reabertos.Add, pasta, Path.Combine(pasta, "reserva"));
            Assert.Equal(IdiomaDoPrograma.Atual, idioma.Atual);

            Assert.True(idioma.Guardar(Idioma.Ingles));
            Assert.Equal(Idioma.Ingles, PreferenciaDeIdioma.Ler(pasta, Path.Combine(pasta, "reserva")));

            idioma.Reabrir(Idioma.Ingles);
            Assert.Equal([Idioma.Ingles], reabertos);
        }
        finally
        {
            Directory.Delete(pasta, true);
        }
    }

    [Fact]
    public void O_programa_resolve_o_idioma_antes_de_qualquer_texto_e_reabre_montando_outra_janela()
    {
        var app = File.ReadAllText(Path.Combine(Repositorio.Aplicativo(), "App.xaml.cs"));
        var resolve = app.IndexOf("IdiomaDoPrograma.Definir(IdiomaDeAbertura(() => IdiomaDoPrograma.Possivel(", StringComparison.Ordinal);
        Assert.True(resolve >= 0, "O OnStartup define o idioma que o programa consegue falar inteiro.");
        Assert.Contains("PreferenciaDeIdioma.Resolver(null, PreferenciaDeIdioma.Ler(AppContext.BaseDirectory, "
            + "PreferenciaDeIdioma.PastaReservaPadrao), CultureInfo.CurrentUICulture)", app);
        var inicio = app.IndexOf("protected override void OnStartup", StringComparison.Ordinal);
        var primeiroTexto = app.IndexOf("Strings.", inicio, StringComparison.Ordinal);
        Assert.True(resolve < primeiroTexto, "O idioma e resolvido antes do primeiro texto (inclusive o de \"ja aberto\").");

        // A janela e montada num metodo so, usado na abertura e ao reabrir; a ordem da troca (confere, define o idioma,
        // monta a nova, fecha a antiga, ou volta tudo se a nova nao abre) e provada nos testes de App.TrocarDeJanela.
        Assert.Contains("new IdiomaDaJanela(", app);
        var reabrir = app.IndexOf("internal void Reabrir(Idioma idioma)", StringComparison.Ordinal);
        Assert.True(reabrir >= 0);
        var corpo = app[reabrir..];
        Assert.Contains("TrocarDeJanela(IdiomaDoPrograma.Possivel(idioma, TemOsTextosIngleses)", corpo);
        Assert.Contains("AbrirJanela(reabrindo: true)", corpo);
        Assert.Contains("antiga?.Close()", corpo);
        Assert.Contains("if (AbrirJanela() is null) Shutdown(1);", app);
    }
}
