using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using LaudoDisco.App.Errors;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>
/// A janela inteira em ingles: a janela principal, o andamento da avaliacao e os dialogos montam sem uma letra de
/// portugues, os numeros e as datas saem no formato do ingles e tudo cabe nos mesmos tamanhos dos testes de layout. O
/// idioma entra dentro do corpo que roda na thread da tela (o escopo vale para o fluxo).
/// </summary>
public sealed partial class JanelaEmInglesTestes
{
    private const string Seagate500 = "ST500VT000-1DK142";
    private const string Seagate2Tb = "ST2000DM008-2UB102";

    [GeneratedRegex("[À-ÿ]")]
    private static partial Regex Acentuada();

    /// <summary>
    /// Todo texto que a pessoa ve ou ouve: TextBlock, conteudo e cabecalho de texto, caixa de texto, dica e nome para o
    /// leitor de tela, so dos elementos visiveis.
    /// </summary>
    private static List<string> TextosVisiveis(DependencyObject raiz)
    {
        var textos = new List<string>();
        void Somar(string? texto)
        {
            if (!string.IsNullOrWhiteSpace(texto)) textos.Add(texto);
        }
        foreach (var e in Ui.All<FrameworkElement>(raiz).Where(e => e.IsVisible))
        {
            if (e is TextBlock t) Somar(t.Text);
            if (e is TextBox caixa) Somar(caixa.Text);
            if (e is ContentControl { Content: string conteudo }) Somar(conteudo);
            if (e is HeaderedContentControl { Header: string cabecalho }) Somar(cabecalho);
            if (e is DataGrid tabela) foreach (var coluna in tabela.Columns) Somar(coluna.Header as string);
            Somar(e.ToolTip as string);
            Somar(AutomationProperties.GetName(e));
            Somar(AutomationProperties.GetHelpText(e));
        }
        return textos;
    }

    private static void SemPortugues(IEnumerable<string> textos)
    {
        var comAcento = textos.Where(t => Acentuada().IsMatch(t)).Distinct().ToList();
        Assert.True(comAcento.Count == 0, "Texto com letra do portugues: " + string.Join(" | ", comAcento));
    }

    [Fact]
    public void Janela_monta_em_ingles() => Ui.Run(async () =>
    {
        using var _ = IdiomaDeTeste.Ingles();
        var cena = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(cena.Vm, Seagate500);
        var janela = new JanelaPrincipal { DataContext = cena.Vm };
        Assert.Equal("Drive Verdict", janela.Title);
        var (raiz, _) = Ui.HostContent(janela, 1084, 681);
        await Ui.SettleAll();

        var textos = TextosVisiveis(raiz);
        Assert.Contains(textos, t => t == "Drive Verdict");
        Assert.Contains(textos, t => t == "Do not use");
        Assert.Contains(textos, t => t == "Is it faulty?");
        Assert.Contains(textos, t => t == "How much has it been used?");
        Assert.Contains(textos, t => t == "Has it been mishandled?");
        Assert.Contains(textos, t => t == "Read again");
        Assert.Contains(textos, t => t == "Full check");
        Assert.Contains(textos, t => t == "Save reading");
        Assert.Contains(textos, t => t == cena.Vm.DiscoEscolhido!.TextoDoVeredito);
        SemPortugues(textos);
    });

    [Fact]
    public void Painel_da_avaliacao_e_dialogos_montam_em_ingles_sem_portugues() => Ui.Run(async () =>
    {
        using var _ = IdiomaDeTeste.Ingles();
        var todos = new List<string>();

        // O andamento da avaliacao completa, com o teste de superficie rodando.
        var cena = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(cena.Vm, Seagate2Tb);
        var clique = cena.Vm.AvaliarCommand.ExecuteAsync(null);
        var mapa = Enumerable.Repeat(EstadoDoBloco.Bom, 368).Concat(Enumerable.Repeat(EstadoDoBloco.NaoLido, 632)).ToList();
        cena.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou,
            new AndamentoDaSuperficie(370, 1000, 96_000_000, 4320, mapa, 57, true, false, 0, 0, 0)));
        var principal = new JanelaPrincipal { DataContext = cena.Vm };
        var (raizPrincipal, _) = Ui.HostContent(principal, 1084, 681);
        await Ui.SettleAll();
        var painel = (PainelDaAvaliacao)((PainelDoDisco)principal.FindName("Painel")).FindName("PainelDaAvaliacao");
        Assert.True(painel.IsVisible);
        var doPainel = TextosVisiveis(painel);
        Assert.Contains(doPainel, t => t == "Pause");
        Assert.Contains(doPainel, t => t == "Cancel");
        todos.AddRange(doPainel);
        todos.AddRange(TextosVisiveis(raizPrincipal));
        cena.Avaliacao.Pendente.SetResult(new(RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;

        var disco = Cenas.Escolher((await Cenas.LidaAsync("rodada-3.json")).Vm, Seagate500);

        var ajuda = new DialogoDeAjuda { DataContext = disco.Defeito[0].Explicacao };
        todos.Add(ajuda.Title);
        var (raizDaAjuda, _) = Ui.HostContent(ajuda, 504, 600);
        await Ui.SettleAll();
        var daAjuda = TextosVisiveis(raizDaAjuda);
        Assert.Contains(daAjuda, t => t == "Close");
        todos.AddRange(daAjuda);

        var itens = new DialogoDeItens { DataContext = disco };
        todos.Add(itens.Title);
        var (raizDosItens, _) = Ui.HostContent(itens, 744, 560);
        await Ui.SettleAll();
        var dosItens = TextosVisiveis(raizDosItens);
        Assert.Contains(dosItens, t => t == "Copy all");
        todos.AddRange(dosItens);

        var salvar = new DialogoDeSalvar();
        todos.Add(salvar.Title);
        var (raizDeSalvar, _) = Ui.HostContent(salvar, 444, 300);
        await Ui.SettleAll();
        var deSalvar = TextosVisiveis(raizDeSalvar);
        Assert.Contains(deSalvar, t => t == "Continue");
        todos.AddRange(deSalvar);

        var info = ErrorText.For(new UnauthorizedAccessException("x"), Strings.Salvar_NaoGravou, Ocasiao.SalvarArquivo);
        var erro = new ErrorDialog { DataContext = new ErrorViewModel(info, @"C:\registro") };
        todos.Add(erro.Title);
        var (raizDoErro, _) = Ui.HostContent(erro, 584, 500);
        await Ui.SettleAll();
        var doErro = TextosVisiveis(raizDoErro);
        Assert.Contains(doErro, t => t == "What happened");
        todos.AddRange(doErro);

        SemPortugues(todos);
    });

    [Fact]
    public void Numeros_e_datas_em_ingles() => Ui.Run(async () =>
    {
        using var _ = IdiomaDeTeste.Ingles();
        var cena = await Cenas.LidaAsync("rodada-3.json");
        var d = Cenas.Escolher(cena.Vm, Seagate500);
        Assert.Equal("Read on 8 Dec 2026 02:10", cena.Vm.TextoDaOrigem);
        Assert.Equal(["8,138", "4,618", "33 °C", "64 °C"], d.Numeros.Select(n => n.Valor));
        Assert.Equal("2.5\" hard drive · 500.1 GB · USB adapter", d.Subtitulo);
        Assert.Equal("500.1 GB", d.Capacidade);
        Assert.Equal("Seagate 500 GB", d.NomeCurto);

        // A data do teste de superficie e a contagem de trechos no rodape e no texto da superficie.
        var capturado = CapturaDeTeste.Disco("rodada-3.json", Seagate2Tb);
        var superficie = new ResultadoDaSuperficie(FimDaSuperficie.ParadaPorExcessoDeFalhas, 2_000_000_000_000, 740_000_000_000,
            0, 0, 1200, 300, Enumerable.Repeat(EstadoDoBloco.Bom, 370).Concat(Enumerable.Repeat(EstadoDoBloco.NaoLido, 630)).ToList(),
            3600, 0, true, 44);
        var avaliado = new DiscoViewModel(capturado with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false),
        }, OrigemDaLeitura.Direta, ArquivoDeRegras.Padrao(), LaudoDisco.Core.Ajuda.TextosDeAjuda.Padrao(), fuso: TimeZoneInfo.Utc);
        Assert.StartsWith("Surface partly tested (37%)", avaliado.Rodape);
        Assert.StartsWith("Partly read (37%) on 9 Dec 2026 10:30.", avaliado.TextoDaSuperficie);
        Assert.Contains("1,500", avaliado.TextoDaSuperficie);
        SemPortugues([avaliado.Rodape!, avaliado.TextoDaSuperficie, avaliado.LegendaDaSuperficie]);
    });

    [Theory]
    [InlineData(1366, 728)]
    [InlineData(1100, 720)]
    [InlineData(900, 600)]
    public void A_janela_cabe_em_ingles(int largura, int altura) => Ui.Run(async () =>
    {
        using var _ = IdiomaDeTeste.Ingles();
        var m = await LayoutTestes.MedirAsync(await Cenas.LidaAsync("rodada-3.json"), Seagate500, largura, altura);
        LayoutTestes.VereditoENumerosAVista(m);
        LayoutTestes.BotoesDaLateralAVista(m);
        LayoutTestes.SemRolagemParaOLado(m);
        LayoutTestes.AVista((Button)m.Painel.FindName("BotaoVerItens"), m, "See all items");
        LayoutTestes.AVista((Button)m.Painel.FindName("BotaoSalvar"), m, "Save reading");
        LayoutTestes.AVista((Button)m.Painel.FindName("BotaoAvaliar"), m, "Full check");

        var comAchados = Cenas.ComRelatorio("hd2.txt");
        var m2 = await LayoutTestes.MedirAsync(comAchados, Seagate500, largura, altura);
        LayoutTestes.VereditoENumerosAVista(m2);
        LayoutTestes.BotoesDaLateralAVista(m2);
        LayoutTestes.SemRolagemParaOLado(m2);

        // O disco ligado na placa-mae: o subtitulo traz a legenda mais comprida da ligacao.
        var naPlacaMae = await Cenas.LidaAsync("rodada-3.json");
        var m3 = await LayoutTestes.MedirAsync(naPlacaMae, Seagate2Tb, largura, altura);
        Assert.EndsWith("connected to the motherboard", naPlacaMae.Vm.DiscoEscolhido!.Subtitulo);
        Assert.Contains(Ui.All<TextBlock>(m3.Painel), t => t.IsVisible && t.Text == naPlacaMae.Vm.DiscoEscolhido.Subtitulo);
        LayoutTestes.VereditoENumerosAVista(m3);
        LayoutTestes.BotoesDaLateralAVista(m3);
        LayoutTestes.SemRolagemParaOLado(m3);
    });

    [Theory]
    [InlineData(1366, 728, true)]
    [InlineData(900, 600, false)]
    public void A_avaliacao_em_andamento_cabe_em_ingles(int largura, int altura, bool tudoSemRolar) => Ui.Run(async () =>
    {
        using var _ = IdiomaDeTeste.Ingles();
        await LayoutTestes.AvaliacaoEmAndamentoAsync(largura, altura, tudoSemRolar);
    });

    [Theory]
    [InlineData(900, 600, false)]
    [InlineData(900, 600, true)]
    [InlineData(910, 470, true)]
    public void Com_o_aviso_de_arquivo_e_outra_faixa_cabe_em_ingles(int largura, int altura, bool erro) => Ui.Run(async () =>
    {
        using var _ = IdiomaDeTeste.Ingles();
        await LayoutTestes.AvisoDeArquivoEOutraFaixaAsync(largura, altura, erro);
    });

    [Fact]
    public void Erro_de_leitura_em_ingles_diz_o_que_fazer()
    {
        // O erro nasceu em portugues (uma leitura de antes da troca) e e mostrado em ingles: o texto vem do codigo.
        var e = new ErroDeLeitura("Identificar", 5, TextoCodificado.De("Avisos_FormatoDesconhecido"));
        Assert.Matches("[À-ÿ]", e.Message);
        using var _ = IdiomaDeTeste.Ingles();
        var info = ErrorText.For(e, Strings.Erro_NaoLeu);
        Assert.Equal("Could not read the drives.", info.What);
        Assert.Equal("No drive was changed: the program only reads the drives.", info.Safe);
        Assert.StartsWith("Windows returned the drive's answer in a format this program does not know.", info.Do);
        foreach (var parte in new[] { info.What, info.Safe, info.Do })
            Assert.DoesNotMatch("[À-ÿ]", parte);
    }
}
