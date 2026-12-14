using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LaudoDisco.App.Errors;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>O que a janela principal mostra para cada situacao, montada com os falsos e nunca mostrada na tela.</summary>
public sealed class JanelaPrincipalTelaTestes
{
    private sealed record Tela(JanelaPrincipal Janela, FrameworkElement Raiz, PainelDoDisco Painel, Cenas.Cena Cena);

    private static async Task<Tela> MontarAsync(Cenas.Cena cena, string? modelo = null)
    {
        if (modelo is not null) Cenas.Escolher(cena.Vm, modelo);
        var janela = new JanelaPrincipal { DataContext = cena.Vm };
        var (raiz, _) = Ui.HostContent(janela, 1084, 681);
        await Ui.SettleAll();
        return new(janela, raiz, (PainelDoDisco)janela.FindName("Painel"), cena);
    }

    private static List<TextBlock> Visiveis(DependencyObject raiz, string texto) =>
        Ui.All<TextBlock>(raiz).Where(t => t.IsVisible && t.Text == texto).ToList();

    private static T Nomeado<T>(Tela t, string nome) where T : class =>
        (t.Janela.FindName(nome) ?? t.Painel.FindName(nome)) as T ?? throw new InvalidOperationException($"Sem o elemento {nome}.");

    [Fact]
    public void Os_tres_grupos_aparecem_mesmo_vazios() => Ui.Run(async () =>
    {
        var t = await MontarAsync(await Cenas.LidaAsync("rodada-3.json"), "ST2000DM008-2UB102");
        foreach (var titulo in new[] { "Tem defeito?", "Quanto já foi usado?", "Foi maltratado?" })
            Assert.Single(Visiveis(t.Painel, titulo));
        // Dois grupos vazios; o terceiro traz o item "para saber" do Seagate, que nao muda a faixa do veredito.
        Assert.Equal(2, Visiveis(t.Painel, "Nada a apontar.").Count);
        Assert.Single(Visiveis(t.Painel, "Voos altos da cabeça de gravação: 566."));
        Assert.Empty(Visiveis(t.Painel, "A leitura"));   // so com achado da leitura
        var faixa = Nomeado<FrameworkElement>(t, "FaixaDoVeredito");
        Assert.Single(Visiveis(faixa, t.Cena.Vm.DiscoEscolhido!.TextoDoVeredito!));
        Assert.Single(Visiveis(faixa, Strings.Disco_NenhumProblema));
    });

    [Fact]
    public void Disco_com_achados_mostra_cada_um_com_o_selo_e_o_grupo_da_leitura_quando_tem() => Ui.Run(async () =>
    {
        var t = await MontarAsync(Cenas.ComRelatorio("hd2.txt"), "ST500VT000-1DK142");
        var d = t.Cena.Vm.DiscoEscolhido!;
        var faixa = Nomeado<FrameworkElement>(t, "FaixaDoVeredito");
        Assert.Single(Visiveis(faixa, d.TextoDoVeredito!));
        Assert.Single(Visiveis(faixa, d.MotivoPrincipal!));
        Assert.Single(Visiveis(faixa, Strings.Painel_MotivoPrincipal));
        Assert.Single(Visiveis(t.Painel, "A leitura"));
        Assert.Single(Visiveis(t.Painel, "Nada a apontar."));   // so "Quanto já foi usado?" esta vazio
        foreach (var achado in d.Defeito.Concat(d.Uso).Concat(d.Trato).Concat(d.Leitura))
            Assert.NotEmpty(Visiveis(t.Painel, achado.Motivo));
        Assert.NotEmpty(Visiveis(t.Painel, "Não usar"));
        Assert.NotEmpty(Visiveis(t.Painel, "Ressalva"));
        Assert.NotEmpty(Visiveis(t.Painel, "Para saber"));
        foreach (var numero in d.Numeros)
        {
            Assert.NotEmpty(Visiveis(t.Painel, numero.Rotulo));
            Assert.NotEmpty(Visiveis(t.Painel, numero.Valor));
        }
        Assert.NotEmpty(Visiveis(t.Painel, d.Rodape!));
    });

    [Fact]
    public void Aparelho_que_nao_e_disco_mostra_so_o_nome_e_o_motivo() => Ui.Run(async () =>
    {
        var t = await MontarAsync(await Cenas.LidaAsync("rodada-3.json"), "BR25 UDISK");
        var d = t.Cena.Vm.DiscoEscolhido!;
        Assert.Single(Visiveis(t.Painel, d.Modelo));
        Assert.Single(Visiveis(t.Painel, d.MotivoCompleto!));
        Assert.Empty(Visiveis(t.Painel, "Tem defeito?"));
        Assert.False(Nomeado<FrameworkElement>(t, "FaixaDoVeredito").IsVisible);
        Assert.False(Nomeado<FrameworkElement>(t, "Numeros").IsVisible);
        // A leitura gravou os erros do adaptador: a janela tecnica os mostra em "Detalhes da leitura".
        Assert.True(d.TemDetalhesDaLeitura);
        Assert.True(Nomeado<Button>(t, "BotaoVerItens").IsEnabled);
    });

    [Fact]
    public void A_lista_mostra_nome_tipo_e_selo_de_cada_disco_e_o_motivo_de_quem_nao_e_disco() => Ui.Run(async () =>
    {
        var t = await MontarAsync(await Cenas.LidaAsync("rodada-3.json"));
        var lista = Nomeado<ListBox>(t, "ListaDeDiscos");
        Assert.Equal(t.Cena.Vm.Discos.Count, lista.Items.Count);
        foreach (var d in t.Cena.Vm.Discos)
        {
            var item = (ListBoxItem)lista.ItemContainerGenerator.ContainerFromItem(d);
            Assert.NotNull(item);
            Assert.NotEmpty(Visiveis(item, d.NomeCurto));
            if (d.EhDisco)
            {
                Assert.NotEmpty(Visiveis(item, d.TipoELigacao));
                Assert.NotEmpty(Visiveis(item, d.TextoDoSelo!));
            }
            else
            {
                Assert.NotEmpty(Visiveis(item, d.MotivoCurto!));
            }
            Assert.Equal(d.TextoParaLeitorDeTela, AutomationProperties.GetName(item));
        }
    });

    [Fact]
    public void Escolher_outro_disco_na_lista_troca_o_painel() => Ui.Run(async () =>
    {
        var t = await MontarAsync(await Cenas.LidaAsync("rodada-3.json"));
        var lista = Nomeado<ListBox>(t, "ListaDeDiscos");
        Assert.Same(t.Cena.Vm.DiscoEscolhido, lista.SelectedItem);
        var seagate = t.Cena.Vm.Discos.Single(d => d.Modelo == "ST500VT000-1DK142");

        lista.SelectedItem = seagate;
        await Ui.SettleAll();
        Assert.Same(seagate, t.Cena.Vm.DiscoEscolhido);
        Assert.Single(Visiveis(t.Painel, seagate.TextoDoVeredito!));

        // A seta para baixo, entregue ao cartao escolhido, passa ao seguinte e o painel acompanha.
        var item = (ListBoxItem)lista.ItemContainerGenerator.ContainerFromItem(seagate);
        Assert.True(item.Focus(), "O cartão não recebeu o foco do teclado.");
        Ui.PressKey(item, Key.Down);
        await Ui.SettleAll();
        var seguinte = t.Cena.Vm.Discos[t.Cena.Vm.Discos.ToList().IndexOf(seagate) + 1];
        Assert.Same(seguinte, t.Cena.Vm.DiscoEscolhido);
        Assert.Single(Visiveis(t.Painel, seguinte.Modelo));
    });

    [Fact]
    public void Durante_a_leitura_aparece_o_andamento_e_os_botoes_dizem_por_que_estao_desligados() => Ui.Run(async () =>
    {
        var cena = Cenas.Criar(ServicoDeLeituraFalso.RelatandoDepoisPendente(["Lendo ST500VT000-1DK142…"], out var pendente));
        var t = await MontarAsync(cena);
        var leitura = cena.Vm.InicializarAsync();
        await Ui.SettleAll();

        var faixa = Nomeado<FrameworkElement>(t, "FaixaDeAndamento");
        Assert.True(faixa.IsVisible);
        Assert.Single(Visiveis(faixa, "Lendo ST500VT000-1DK142…"));
        Assert.True(Assert.Single(Ui.All<ProgressBar>(faixa)).IsIndeterminate);
        foreach (var nome in new[] { "BotaoLerDeNovo", "BotaoAbrir" })
        {
            var botao = Nomeado<Button>(t, nome);
            Assert.False(botao.IsEnabled);
            Assert.Equal(Strings.Reason_Aguarde, botao.ToolTip);
            Assert.True(ToolTipService.GetShowOnDisabled(botao));
        }

        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await leitura;
        await Ui.SettleAll();
        Assert.False(faixa.IsVisible);
        Assert.True(Nomeado<Button>(t, "BotaoLerDeNovo").IsEnabled);
        Assert.NotEqual(Strings.Reason_Aguarde, Nomeado<Button>(t, "BotaoLerDeNovo").ToolTip);
    });

    [Fact]
    public void Os_atalhos_sao_F5_Ctrl_O_e_Ctrl_S() => Ui.Run(async () =>
    {
        var t = await MontarAsync(await Cenas.LidaAsync("rodada-3.json"));
        var atalhos = t.Janela.InputBindings.OfType<KeyBinding>().ToList();
        ICommand? Comando(Key tecla, ModifierKeys mod) => atalhos.Single(k => k.Key == tecla && k.Modifiers == mod).Command;
        Assert.Same(t.Cena.Vm.LerDeNovoCommand, Comando(Key.F5, ModifierKeys.None));
        Assert.Same(t.Cena.Vm.AbrirCommand, Comando(Key.O, ModifierKeys.Control));
        Assert.Same(t.Cena.Vm.SalvarCommand, Comando(Key.S, ModifierKeys.Control));
    });

    [Fact]
    public void O_aviso_de_arquivo_fica_e_a_faixa_de_erro_aparece_embaixo_dele() => Ui.Run(async () =>
    {
        var cena = Cenas.ComRelatorio("hd2.txt");
        var t = await MontarAsync(cena);
        var arquivo = Nomeado<FrameworkElement>(t, "FaixaDeArquivo");
        var erro = Nomeado<FrameworkElement>(t, "FaixaDeErro");
        Assert.True(arquivo.IsVisible);
        Assert.False(erro.IsVisible);
        Assert.Single(Visiveis(arquivo, Strings.Abrir_VendoArquivo));

        cena.Dialogos.ArquivoParaAbrir = "oi.txt";
        cena.Arquivos.Textos["oi.txt"] = "oi";
        cena.Vm.AbrirCommand.Execute(null);
        await Ui.SettleAll();
        Assert.True(arquivo.IsVisible);
        Assert.True(erro.IsVisible);
        Assert.Single(Visiveis(erro, cena.Vm.Faixa!));
        Assert.True(Caixa(erro, t.Raiz).Top >= Caixa(arquivo, t.Raiz).Bottom, "A faixa de erro fica embaixo do aviso de arquivo.");

        cena.Vm.LerDeNovoCommand.Execute(null);
        await Ui.SettleAll();
        Assert.False(arquivo.IsVisible);
    });

    [Fact]
    public void A_leitura_sem_arquivo_guardado_mostra_a_faixa_de_aviso() => Ui.Run(async () =>
    {
        var servico = ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json"));
        servico.SemGuardarOArquivo = true;
        var cena = Cenas.Criar(servico);
        await cena.Vm.InicializarAsync();
        var t = await MontarAsync(cena);

        var aviso = Nomeado<FrameworkElement>(t, "FaixaDeAviso");
        Assert.True(aviso.IsVisible);
        Assert.Single(Visiveis(aviso, Strings.Leitura_NaoGuardou));
        Assert.False(Nomeado<FrameworkElement>(t, "FaixaDeArquivo").IsVisible);
    });

    private static Rect Caixa(FrameworkElement elemento, Visual ancestral) =>
        elemento.TransformToAncestor(ancestral).TransformBounds(new Rect(0, 0, elemento.ActualWidth, elemento.ActualHeight));

    [Fact]
    public void Depois_de_salvar_aparece_a_faixa_de_sucesso_com_o_caminho() => Ui.Run(async () =>
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        var t = await MontarAsync(cena);
        cena.Dialogos.ArquivoParaSalvar = @"C:\teste\leitura.json";
        cena.Vm.SalvarCommand.Execute(null);
        await Ui.SettleAll();

        var sucesso = Nomeado<FrameworkElement>(t, "FaixaDeSucesso");
        Assert.True(sucesso.IsVisible);
        Assert.Single(Visiveis(sucesso, @"Leitura salva em C:\teste\leitura.json."));
        Assert.False(Nomeado<FrameworkElement>(t, "FaixaDeArquivo").IsVisible);
        Assert.False(Nomeado<FrameworkElement>(t, "FaixaDeAviso").IsVisible);
        Assert.False(Nomeado<FrameworkElement>(t, "FaixaDeErro").IsVisible);
    });

    [Fact]
    public void O_ponto_de_interrogacao_abre_a_ajuda_do_item_e_diz_o_titulo_ao_leitor_de_tela() => Ui.Run(async () =>
    {
        var t = await MontarAsync(await Cenas.LidaAsync("rodada-3.json"), "ST500VT000-1DK142");
        var d = t.Cena.Vm.DiscoEscolhido!;
        var botoes = Ui.All<Button>(t.Painel).Where(b => b.IsVisible && Equals(b.Content, "?")).ToList();
        Assert.Equal(d.Numeros.Count + d.Defeito.Count + d.Uso.Count + d.Trato.Count + d.Leitura.Count, botoes.Count);
        Assert.All(botoes, b => Assert.Equal("O que é isto?", AutomationProperties.GetName(b)));

        var primeiroAchado = d.Defeito[0];
        var botao = botoes.Single(b => Equals(b.CommandParameter, primeiroAchado.Explicacao));
        Assert.Equal(primeiroAchado.Explicacao.Titulo, AutomationProperties.GetHelpText(botao));
        botao.Command.Execute(botao.CommandParameter);
        Assert.Same(primeiroAchado.Explicacao, Assert.Single(t.Cena.Dialogos.Ajudas));

        var botaoDoNumero = botoes.Single(b => Equals(b.CommandParameter, d.Numeros[0].Explicacao));
        botaoDoNumero.Command.Execute(botaoDoNumero.CommandParameter);
        Assert.Equal(2, t.Cena.Dialogos.Ajudas.Count);
    });

    [Fact]
    public void Ver_todos_os_itens_e_salvar_estao_no_rodape_do_painel() => Ui.Run(async () =>
    {
        var t = await MontarAsync(await Cenas.LidaAsync("rodada-3.json"), "ST500VT000-1DK142");
        var ver = Nomeado<Button>(t, "BotaoVerItens");
        Assert.Same(t.Cena.Vm.MostrarItensCommand, ver.Command);
        Assert.True(ver.IsEnabled);
        ver.Command.Execute(null);
        Assert.Same(t.Cena.Vm.DiscoEscolhido, Assert.Single(t.Cena.Dialogos.Itens));
        Assert.Same(t.Cena.Vm.SalvarCommand, Nomeado<Button>(t, "BotaoSalvar").Command);
    });

    [Fact]
    public void Lista_vazia_diz_o_que_fazer() => Ui.Run(async () =>
    {
        var cena = Cenas.Criar(ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json") with { Discos = [] }));
        await cena.Vm.InicializarAsync();
        var t = await MontarAsync(cena);
        Assert.Single(Visiveis(t.Raiz, Strings.Lista_Vazia));
    });

    [Fact]
    public void Fechar_a_janela_pede_para_nao_comecar_outro_disco() => Ui.Run(async () =>
    {
        var cena = Cenas.Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        var janela = new JanelaPrincipal { DataContext = cena.Vm };
        var leitura = cena.Vm.InicializarAsync();
        janela.AoFechar(janela, new System.ComponentModel.CancelEventArgs());
        Assert.True(cena.Servico.UltimoToken.IsCancellationRequested);
        pendente.SetCanceled();
        await leitura;
    });

    [Fact]
    public void O_programa_monta_os_servicos_de_verdade_e_le_depois_de_mostrar_a_janela()
    {
        var app = File.ReadAllText(Path.Combine(Repositorio.Aplicativo(), "App.xaml.cs"));
        Assert.Contains("new ServicoDeLeitura()", app);
        Assert.Contains("new Dialogos()", app);
        Assert.Contains("new ArquivosDoWindows()", app);
        Assert.True(app.IndexOf("janela.Show()", StringComparison.Ordinal) < app.IndexOf("InicializarAsync", StringComparison.Ordinal));
        Assert.Contains("DispatcherUnhandledException", app);
        Assert.Contains("UnobservedTaskException", app);
    }

    [Fact]
    public async Task A_primeira_leitura_que_falha_por_fora_vai_para_a_janela_de_erro()
    {
        Exception? relatado = null;
        await App.RunStartupAsync(() => Task.FromException(new InvalidOperationException("x")), e => relatado = e);
        Assert.IsType<InvalidOperationException>(relatado);

        relatado = null;
        await App.RunStartupAsync(() => Task.FromCanceled(new CancellationToken(true)), e => relatado = e);
        Assert.Null(relatado);   // cancelar nao e erro
    }

    [Fact]
    public void Se_a_propria_janela_de_erro_falhar_sobra_a_caixa_simples_em_portugues()
    {
        string? caixa = null;
        var dialogos = new DialogosQueFalham();
        App.Report(new InvalidOperationException("boom"), () => dialogos, () => ErrorLog.Default, texto => caixa = texto);
        Assert.NotNull(caixa);
        Assert.StartsWith(Strings.Error_Unexpected, caixa);
        Assert.DoesNotContain("boom", caixa);
        Assert.Contains("boom", TestErrorLog.Read());
    }

    private sealed class DialogosQueFalham : LaudoDisco.App.Services.IDialogos
    {
        public string? EscolherArquivoParaAbrir() => null;
        public bool? PerguntarEsconderSeries() => null;
        public string? EscolherArquivoParaSalvar(string nomeSugerido) => null;
        public void MostrarAjuda(LaudoDisco.Core.Ajuda.Explicacao explicacao) { }
        public void MostrarItens(DiscoViewModel disco) { }
        public void MostrarHistorico(HistoricoViewModel historico) { }
        public bool ConfirmarAvaliacao(string nomeDoDisco) => false;
        public bool ConfirmarFecharDuranteAvaliacao() => false;
        public bool ConfirmarReabrirNoIdioma(LaudoDisco.Core.Idiomas.Idioma novo, LaudoDisco.App.Services.ResultadoNaTela resultado, bool escolhaGuardada) => false;
        public void AvisarInglesIndisponivel() { }
        public void AvisarIdiomaNaoGuardado(LaudoDisco.Core.Idiomas.Idioma novo) { }
        public void MostrarErro(ErrorInfo info) => throw new InvalidOperationException("a janela falhou");
    }
}
