using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.Views;

namespace LaudoDisco.App.Tests;

/// <summary>
/// A janela em telas pequenas: o veredito, os quatro numeros e os dois botoes da lateral ficam a vista sem rolar para o
/// lado; nenhuma tela tem rolagem dentro de rolagem; toda janela fica dentro da area de trabalho.
/// Medido por Measure/Arrange numa janela de mensagens (nada aparece na area de trabalho), com o cromo suposto da janela
/// do Windows: as bordas (8 + 8) na largura, a barra de titulo e as bordas (31 + 8) na altura.
/// </summary>
public sealed class LayoutTestes
{
    private const double LarguraDoCromo = 16;
    private const double AlturaDoCromo = 39;

    private static IEnumerable<string> Xamls() => Directory.GetFiles(Path.Combine(Repositorio.Aplicativo(), "Views"), "*.xaml");

    private static Rect Caixa(FrameworkElement elemento, Visual ancestral) =>
        elemento.TransformToAncestor(ancestral).TransformBounds(new Rect(0, 0, elemento.ActualWidth, elemento.ActualHeight));

    /// <summary>Largura que o texto pede numa linha so, para achar texto cortado (que nao quebra e nao cabe).</summary>
    private static double LarguraDoTexto(TextBlock t) =>
        new FormattedText(t.Text, CultureInfo.CurrentCulture, t.FlowDirection, new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch),
            t.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(t).PixelsPerDip).WidthIncludingTrailingWhitespace;

    internal sealed record Medida(JanelaPrincipal Janela, FrameworkElement Raiz, PainelDoDisco Painel, double Largura, double Altura);

    internal static async Task<Medida> MedirAsync(Cenas.Cena cena, string modelo, double larguraDaJanela, double alturaDaJanela)
    {
        Cenas.Escolher(cena.Vm, modelo);
        var janela = new JanelaPrincipal { DataContext = cena.Vm };   // nunca mostrada
        var largura = larguraDaJanela - LarguraDoCromo;
        var altura = alturaDaJanela - AlturaDoCromo;
        var (raiz, _) = Ui.HostContent(janela, largura, altura);
        await Ui.SettleAll();
        return new(janela, raiz, (PainelDoDisco)janela.FindName("Painel"), largura, altura);
    }

    internal static void AVista(FrameworkElement elemento, Medida m, string nome)
    {
        Assert.True(elemento.IsVisible, $"{nome} nao aparece.");
        var caixa = Caixa(elemento, m.Raiz);
        Assert.True(caixa.Left >= -0.5 && caixa.Top >= -0.5, $"{nome} fora da area: {caixa}");
        Assert.True(caixa.Right <= m.Largura + 0.5, $"{nome} passa da largura {m.Largura}: {caixa}");
        Assert.True(caixa.Bottom <= m.Altura + 0.5, $"{nome} passa da altura {m.Altura}: {caixa}");
    }

    /// <summary>Dentro da parte do painel que se ve sem rolar (a rolagem esta no comeco).</summary>
    private static void AVistaNoPainel(FrameworkElement elemento, Medida m, string nome)
    {
        AVista(elemento, m, nome);
        var rolagem = (ScrollViewer)m.Painel.FindName("Rolagem");
        Assert.Equal(0, rolagem.VerticalOffset);
        var visivel = Caixa(rolagem, m.Raiz);
        var caixa = Caixa(elemento, m.Raiz);
        Assert.True(caixa.Bottom <= visivel.Top + rolagem.ViewportHeight + 0.5, $"{nome} so aparece rolando: {caixa}, area {visivel}");
    }

    /// <summary>Sem rolagem para o lado e nenhum texto cortado no painel.</summary>
    internal static void SemRolagemParaOLado(Medida m)
    {
        var rolagem = (ScrollViewer)m.Painel.FindName("Rolagem");
        Assert.Equal(ScrollBarVisibility.Disabled, rolagem.HorizontalScrollBarVisibility);
        Assert.True(rolagem.ExtentWidth <= rolagem.ViewportWidth + 0.5, $"O painel e mais largo que a area: {rolagem.ExtentWidth} > {rolagem.ViewportWidth}");
        foreach (var texto in Ui.All<TextBlock>(m.Raiz).Where(t => t.IsVisible && t.Text.Length > 0))
        {
            var caixa = Caixa(texto, m.Raiz);
            Assert.True(caixa.Right <= m.Largura + 0.5, $"Texto passa da janela: \"{texto.Text}\" {caixa}");
            if (texto.TextWrapping == TextWrapping.NoWrap && texto.TextTrimming == TextTrimming.None)
                Assert.True(LarguraDoTexto(texto) <= texto.ActualWidth + 1, $"Texto cortado: \"{texto.Text}\" ({texto.ActualWidth})");
        }
    }

    internal static void BotoesDaLateralAVista(Medida m)
    {
        AVista((Button)m.Janela.FindName("BotaoLerDeNovo"), m, "Atualizar lista");
        AVista((Button)m.Janela.FindName("BotaoAbrir"), m, "Abrir leitura ou relatório");
    }

    internal static void VereditoENumerosAVista(Medida m)
    {
        AVistaNoPainel((FrameworkElement)m.Painel.FindName("FaixaDoVeredito"), m, "A faixa do veredito");
        var numeros = (ItemsControl)m.Painel.FindName("Numeros");
        Assert.Equal(4, numeros.Items.Count);
        AVistaNoPainel(numeros, m, "Os quatro números");
    }

    [Theory]
    [InlineData(1366, 728)]   // 1366 x 768 com a barra de tarefas, janela maximizada
    [InlineData(1100, 720)]   // o tamanho com que a janela abre
    [InlineData(900, 600)]    // o minimo da janela
    public void A_janela_cabe_e_o_veredito_fica_visivel(int largura, int altura) => Ui.Run(async () =>
    {
        var m = await MedirAsync(await Cenas.LidaAsync("rodada-3.json"), "ST500VT000-1DK142", largura, altura);
        VereditoENumerosAVista(m);
        BotoesDaLateralAVista(m);
        SemRolagemParaOLado(m);
        AVista((Button)m.Painel.FindName("BotaoVerItens"), m, "Ver todos os itens");
        AVista((Button)m.Painel.FindName("BotaoSalvar"), m, "Salvar leitura");
        AVista((Button)m.Painel.FindName("BotaoAvaliar"), m, "Avaliação completa");
    });

    [Theory]
    [InlineData(1366, 728)]
    [InlineData(900, 600)]
    public void Cinco_achados_rolam_o_painel_para_baixo_e_nunca_para_o_lado(int largura, int altura) => Ui.Run(async () =>
    {
        // O Seagate 500 do relatorio hd2.txt: quatro achados do disco e um da leitura (o relatorio nao traz o autodiagnostico).
        var cena = Cenas.ComRelatorio("hd2.txt");
        var m = await MedirAsync(cena, "ST500VT000-1DK142", largura, altura);
        var d = cena.Vm.DiscoEscolhido!;
        Assert.Equal(5, d.Defeito.Count + d.Uso.Count + d.Trato.Count + d.Leitura.Count);
        VereditoENumerosAVista(m);
        BotoesDaLateralAVista(m);
        SemRolagemParaOLado(m);
    });

    /// <summary>
    /// 1366 x 768 com escala de 125 % e de 150 % (o tamanho que sobra para a janela): o veredito e os dois botoes da lateral
    /// ficam a vista e nada rola para o lado. Os quatro numeros nao sao garantidos a 910 x 470: podem ficar abaixo da dobra,
    /// e o painel rola ate eles.
    /// </summary>
    [Theory]
    [InlineData(1093, 550, true)]
    [InlineData(910, 470, false)]
    public void Em_tela_com_escala_o_veredito_e_os_botoes_ficam_a_vista(int largura, int altura, bool numerosAVista) => Ui.Run(async () =>
    {
        var m = await MedirAsync(await Cenas.LidaAsync("rodada-3.json"), "ST500VT000-1DK142", largura, altura);
        AVistaNoPainel((FrameworkElement)m.Painel.FindName("FaixaDoVeredito"), m, "A faixa do veredito");
        if (numerosAVista) VereditoENumerosAVista(m);
        BotoesDaLateralAVista(m);
        SemRolagemParaOLado(m);
    });

    /// <summary>O aviso de arquivo e mais uma faixa (sucesso ou erro) ao mesmo tempo, que e o caso mais alto.</summary>
    [Theory]
    [InlineData(900, 600, false)]
    [InlineData(900, 600, true)]
    [InlineData(1093, 550, true)]
    [InlineData(910, 470, true)]
    public void Com_o_aviso_de_arquivo_e_outra_faixa_o_veredito_e_os_botoes_ficam_a_vista(int largura, int altura, bool erro) =>
        Ui.Run(() => AvisoDeArquivoEOutraFaixaAsync(largura, altura, erro));

    /// <summary>O corpo do teste acima, tambem usado pelo teste da janela em ingles (que entra no idioma antes).</summary>
    internal static async Task AvisoDeArquivoEOutraFaixaAsync(int largura, int altura, bool erro)
    {
        var cena = Cenas.ComRelatorio("hd2.txt");
        if (erro)
        {
            cena.Dialogos.ArquivoParaAbrir = @"C:\teste\oi.txt";
            cena.Arquivos.Textos[@"C:\teste\oi.txt"] = "oi";
            cena.Vm.AbrirCommand.Execute(null);
        }
        else
        {
            cena.Dialogos.ArquivoParaSalvar = @"C:\teste\uma-pasta-com-nome-comprido\leitura-20261209-103000.json";
            cena.Vm.SalvarCommand.Execute(null);
        }
        var m = await MedirAsync(cena, "ST500VT000-1DK142", largura, altura);

        AVista((FrameworkElement)m.Janela.FindName("FaixaDeArquivo"), m, "O aviso de arquivo");
        AVista((FrameworkElement)m.Janela.FindName(erro ? "FaixaDeErro" : "FaixaDeSucesso"), m, "A outra faixa");
        AVistaNoPainel((FrameworkElement)m.Painel.FindName("FaixaDoVeredito"), m, "A faixa do veredito");
        BotoesDaLateralAVista(m);
        SemRolagemParaOLado(m);
    }

    /// <summary>
    /// A avaliacao em andamento no disco escolhido, com o andamento do teste de superficie: a faixa do veredito, o mapa,
    /// a legenda, Pausar e Cancelar ficam a vista sem rolar, e nada rola para o lado.
    /// </summary>
    [Fact]
    public void A_janela_com_a_avaliacao_em_andamento_cabe_em_1366_por_768() => AvaliacaoEmAndamento(1366, 728, tudoSemRolar: true);

    /// <summary>No tamanho minimo da janela o andamento pode pedir rolagem (para baixo), mas nada corta nem rola para o lado.</summary>
    [Fact]
    public void A_avaliacao_em_andamento_no_tamanho_minimo_nao_rola_para_o_lado() => AvaliacaoEmAndamento(900, 600, tudoSemRolar: false);

    private static void AvaliacaoEmAndamento(int largura, int altura, bool tudoSemRolar) =>
        Ui.Run(() => AvaliacaoEmAndamentoAsync(largura, altura, tudoSemRolar));

    /// <summary>O corpo dos dois testes acima, tambem usado pelo teste da janela em ingles (que entra no idioma antes).</summary>
    internal static async Task AvaliacaoEmAndamentoAsync(int largura, int altura, bool tudoSemRolar)
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(cena.Vm, "ST2000DM008-2UB102");
        var clique = cena.Vm.AvaliarCommand.ExecuteAsync(null);
        var mapa = Enumerable.Repeat(LaudoDisco.Core.Superficie.EstadoDoBloco.Bom, 368)
            .Concat(Enumerable.Repeat(LaudoDisco.Core.Superficie.EstadoDoBloco.NaoLido, 632)).ToList();
        cena.Avaliacao.Relatar(new(LaudoDisco.Core.Avaliacao.PassoDaAvaliacao.Superficie, null,
            LaudoDisco.Core.Avaliacao.ResultadoDoAutoteste.Passou,
            new LaudoDisco.Core.Superficie.AndamentoDaSuperficie(370, 1000, 96_000_000, 4320, mapa, 57, true, false, 0, 0, 0)));

        var m = await MedirAsync(cena, "ST2000DM008-2UB102", largura, altura);
        var andamento = (PainelDaAvaliacao)m.Painel.FindName("PainelDaAvaliacao");
        AVistaNoPainel((FrameworkElement)m.Painel.FindName("FaixaDoVeredito"), m, "A faixa do veredito");
        if (tudoSemRolar)
        {
            AVistaNoPainel((FrameworkElement)andamento.FindName("MapaDaAvaliacao"), m, "O mapa do disco");
            AVistaNoPainel((FrameworkElement)andamento.FindName("LegendaDaAvaliacao"), m, "A legenda do mapa");
            AVistaNoPainel((Button)andamento.FindName("BotaoPausar"), m, "Pausar");
            AVistaNoPainel((Button)andamento.FindName("BotaoCancelar"), m, "Cancelar");
        }
        AVista((Button)m.Painel.FindName("BotaoAvaliar"), m, "Avaliação completa");
        BotoesDaLateralAVista(m);
        SemRolagemParaOLado(m);

        cena.Avaliacao.Pendente.SetResult(new(LaudoDisco.Core.Avaliacao.RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;
    }

    [Fact]
    public void O_motivo_mais_comprido_dos_dados_de_teste_quebra_a_linha_e_cabe() => Ui.Run(async () =>
    {
        // O Hitachi do relatorio hd1.txt tem o motivo mais comprido dos dados de teste (ciclos de estacionamento, com o limite).
        var cena = Cenas.ComRelatorio("hd1.txt");
        var m = await MedirAsync(cena, "Hitachi HTS543216A7A384", 900, 600);
        var maisComprido = cena.Vm.DiscoEscolhido!.Defeito.Concat(cena.Vm.DiscoEscolhido.Uso).Concat(cena.Vm.DiscoEscolhido.Trato)
            .MaxBy(a => a.Motivo.Length)!.Motivo;
        Assert.True(maisComprido.Length > 80);
        // Aparece na linha do achado e, por ser o primeiro, tambem como motivo principal na faixa do veredito.
        var textos = Ui.All<TextBlock>(m.Painel).Where(t => t.Text == maisComprido && t.IsVisible).ToList();
        Assert.Equal(2, textos.Count);
        Assert.All(textos, t => Assert.Equal(TextWrapping.Wrap, t.TextWrapping));
        VereditoENumerosAVista(m);
        BotoesDaLateralAVista(m);
        SemRolagemParaOLado(m);
    });

    [Fact]
    public void Aparelho_que_nao_e_disco_mostra_o_motivo_inteiro_sem_cortar() => Ui.Run(async () =>
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        var m = await MedirAsync(cena, "BR25 UDISK", 900, 600);
        var motivo = cena.Vm.DiscoEscolhido!.MotivoCompleto!;
        Assert.Single(Ui.All<TextBlock>(m.Painel), t => t.Text == motivo && t.IsVisible);
        BotoesDaLateralAVista(m);
        SemRolagemParaOLado(m);
    });

    /// <summary>Lista cujo modelo nao tem rolagem propria, ou que passa a roda para a pagina, deixa a roda com a pagina.</summary>
    private static bool NaoRolaSozinha(XElement elemento) =>
        elemento.Name.LocalName != "ScrollViewer"
        && (elemento.Elements().Any(c => c.Name.LocalName == elemento.Name.LocalName + ".Template")
            || elemento.Attributes().Any(a => a.Name.LocalName == "PassWheelToParent.Enabled" && (string)a == "True"));

    [Fact]
    public void Nenhuma_tela_tem_rolagem_dentro_de_rolagem()
    {
        var achados = new List<string>();
        foreach (var arquivo in Xamls())
        {
            var raiz = XDocument.Load(arquivo, LoadOptions.SetLineInfo).Root!;
            // Listas rolam sozinhas: uma dentro de um ScrollViewer prenderia a roda do mouse do mesmo jeito.
            foreach (var rolagem in raiz.Descendants().Where(e => e.Name.LocalName is "ScrollViewer" or "ListBox" or "ListView" or "DataGrid" or "TreeView"))
                if (!NaoRolaSozinha(rolagem) && rolagem.Ancestors().Any(a => a.Name.LocalName == "ScrollViewer"))
                    achados.Add($"{Path.GetFileName(arquivo)}:{((System.Xml.IXmlLineInfo)rolagem).LineNumber}");
        }
        Assert.Empty(achados);
    }

    [Fact]
    public void O_painel_inteiro_rola_e_a_lista_rola_sozinha_mas_nunca_um_dentro_do_outro() => Ui.Run(async () =>
    {
        var m = await MedirAsync(await Cenas.LidaAsync("rodada-3.json"), "ST500VT000-1DK142", 900, 600);
        var lista = (ListBox)m.Janela.FindName("ListaDeDiscos");
        var rolagem = (ScrollViewer)m.Painel.FindName("Rolagem");
        Assert.DoesNotContain(lista, Ui.All<ListBox>(rolagem));
        Assert.DoesNotContain(rolagem, Ui.All<ScrollViewer>(lista));
        Assert.Single(Ui.All<ScrollViewer>(m.Painel));
    });

    [Fact]
    public void Toda_janela_fica_na_area_de_trabalho()
    {
        var soltas = new List<string>();
        foreach (var arquivo in Xamls())
        {
            var doc = XDocument.Load(arquivo);
            if (doc.Root!.Name.LocalName != "Window") continue;
            var modo = doc.Root.Attributes().FirstOrDefault(a => a.Name.LocalName == "WorkAreaFit.Mode");
            var esperado = Path.GetFileName(arquivo) == "JanelaPrincipal.xaml" ? "Center" : "Contain";
            if ((string?)modo != esperado) soltas.Add(Path.GetFileName(arquivo));
            // O WorkAreaFit guarda o tamanho que a janela ja tem: ele vem depois dos tamanhos no XAML.
            var nomes = doc.Root.Attributes().Select(a => a.Name.LocalName).ToList();
            foreach (var tamanho in new[] { "Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight" })
                if (nomes.IndexOf(tamanho) > nomes.IndexOf("WorkAreaFit.Mode")) soltas.Add($"{Path.GetFileName(arquivo)}: {tamanho} depois do WorkAreaFit");
        }
        Assert.Empty(soltas);
    }

    [Fact]
    public void Todo_botao_de_ponto_de_interrogacao_tem_nome_acessivel()
    {
        var achados = new List<string>();
        var vistos = 0;
        foreach (var arquivo in Xamls())
            foreach (var botao in XDocument.Load(arquivo, LoadOptions.SetLineInfo).Descendants().Where(e => e.Name.LocalName == "Button"))
            {
                if ((string?)botao.Attribute("Content") != "?") continue;
                vistos++;
                var nome = botao.Attributes().FirstOrDefault(a => a.Name.LocalName == "AutomationProperties.Name");
                var dica = botao.Attributes().FirstOrDefault(a => a.Name.LocalName == "AutomationProperties.HelpText");
                if ((string?)nome != "{x:Static app:Strings.Painel_OQueEIsto}" || dica is null)
                    achados.Add($"{Path.GetFileName(arquivo)}:{((System.Xml.IXmlLineInfo)botao).LineNumber}");
            }
        Assert.True(vistos >= 2, "Os botões \"?\" dos números e dos achados não foram encontrados.");
        Assert.Empty(achados);
        Assert.Equal("O que é isto?", Strings.Painel_OQueEIsto);
    }

    [Fact]
    public void Todo_botao_que_e_so_simbolo_tem_nome_para_o_leitor_de_tela()
    {
        var achados = new List<string>();
        foreach (var arquivo in Xamls())
            foreach (var botao in XDocument.Load(arquivo, LoadOptions.SetLineInfo).Descendants().Where(e => e.Name.LocalName == "Button"))
            {
                var conteudo = (string?)botao.Attribute("Content") ?? "";
                if (conteudo.Length == 0 || conteudo.StartsWith('{') || conteudo.Any(char.IsLetter)) continue;
                if (botao.Attributes().All(a => a.Name.LocalName != "AutomationProperties.Name"))
                    achados.Add($"{Path.GetFileName(arquivo)}:{((System.Xml.IXmlLineInfo)botao).LineNumber} \"{conteudo}\"");
            }
        Assert.Empty(achados);
    }

    // Textos que mudam sozinhos sao anunciados: LiveSetting sozinho nao fala nada no WPF.
    [Theory]
    [InlineData("PainelDoDisco.xaml", "TextoDoVeredito")]
    [InlineData("JanelaPrincipal.xaml", "Andamento")]
    [InlineData("JanelaPrincipal.xaml", "Faixa")]
    [InlineData("JanelaPrincipal.xaml", "TextoDoAvisoDeArquivo")]
    public void Textos_que_mudam_sozinhos_sao_falados(string arquivo, string propriedade)
    {
        var raiz = XDocument.Load(Path.Combine(Repositorio.Aplicativo(), "Views", arquivo)).Root!;
        var textos = raiz.Descendants().Where(e => e.Name.LocalName == "TextBlock"
            && System.Text.RegularExpressions.Regex.IsMatch((string?)e.Attribute("Text") ?? "", @"^\{Binding " + propriedade + @"\b")).ToList();
        Assert.NotEmpty(textos);
        foreach (var texto in textos)
        {
            Assert.Contains("NotifyOnTargetUpdated=True", (string)texto.Attribute("Text")!);
            Assert.Equal("OnSpoken", (string?)texto.Attributes().SingleOrDefault(a => a.Name.LocalName == "Binding.TargetUpdated"));
            Assert.NotNull(texto.Attributes().SingleOrDefault(a => a.Name.LocalName == "AutomationProperties.LiveSetting"));
        }
    }

    [Fact]
    public void Teclas_de_acesso_so_com_Alt_e_Enter_e_Esc_passam() => Ui.Run(async () =>
    {
        Assert.True(AccessKeyGuard.ShouldIgnore(System.Windows.Input.ModifierKeys.None));
        Assert.False(AccessKeyGuard.ShouldIgnore(System.Windows.Input.ModifierKeys.Alt));
        Assert.Contains("AccessKeyGuard.Register()", File.ReadAllText(Path.Combine(Repositorio.Aplicativo(), "App.xaml.cs")));

        AccessKeyGuard.Register();
        int ok = 0, cancelar = 0, letra = 0;
        var botaoOk = new Button { Content = "OK", IsDefault = true };
        botaoOk.Click += (_, _) => ok++;
        var botaoCancelar = new Button { Content = "Cancelar", IsCancel = true };
        botaoCancelar.Click += (_, _) => cancelar++;
        var botaoLetra = new Button { Content = "_Pegar" };
        botaoLetra.Click += (_, _) => letra++;
        var painel = new StackPanel();
        painel.Children.Add(botaoOk);
        painel.Children.Add(botaoCancelar);
        painel.Children.Add(botaoLetra);
        using var fonte = Ui.Host(painel, 300, 200);
        await Ui.Settle();

        System.Windows.Input.AccessKeyManager.ProcessKey(fonte, "\r", false);
        System.Windows.Input.AccessKeyManager.ProcessKey(fonte, "\x001B", false);
        System.Windows.Input.AccessKeyManager.ProcessKey(fonte, "p", false);

        Assert.Equal(1, ok);
        Assert.Equal(1, cancelar);
        Assert.Equal(0, letra);
    });
}
