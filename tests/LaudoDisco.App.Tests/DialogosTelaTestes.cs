using System.Windows;
using System.Windows.Controls;
using LaudoDisco.App.Errors;
using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Ajuda;

namespace LaudoDisco.App.Tests;

/// <summary>Os tres dialogos (ajuda do "?", lista tecnica, erro), montados e nunca mostrados.</summary>
public sealed class DialogosTelaTestes
{
    private static List<TextBlock> Visiveis(DependencyObject raiz, string texto) =>
        Ui.All<TextBlock>(raiz).Where(t => t.IsVisible && t.Text == texto).ToList();

    private static async Task<DiscoViewModel> DiscoAsync(string modelo) =>
        Cenas.Escolher((await Cenas.LidaAsync("rodada-3.json")).Vm, modelo);

    [Fact]
    public void A_ajuda_tem_o_titulo_do_item_as_tres_partes_e_fecha_com_Enter_e_Esc() => Ui.Run(async () =>
    {
        var d = await DiscoAsync("ST500VT000-1DK142");
        var explicacao = d.Defeito[0].Explicacao;
        var janela = new DialogoDeAjuda { DataContext = explicacao };
        await Ui.SettleAll();
        Assert.Equal(explicacao.Titulo, janela.Title);
        Assert.True(janela.MaxWidth <= 520);
        Assert.Equal(WorkAreaMode.Contain, WorkAreaFit.GetMode(janela));
        Assert.False(janela.ShowInTaskbar);

        var (raiz, _) = Ui.HostContent(janela, 504, 600);
        await Ui.SettleAll();
        foreach (var texto in new[] { "O que é", "Por que importa", "Neste disco", explicacao.OQueE, explicacao.PorQueImporta, explicacao.NesteDisco })
            Assert.Single(Visiveis(raiz, texto));
        foreach (var parte in new[] { explicacao.OQueE, explicacao.PorQueImporta, explicacao.NesteDisco })
            Assert.Equal(TextWrapping.Wrap, Visiveis(raiz, parte)[0].TextWrapping);
        var fechar = Ui.All<Button>(raiz).Single();
        Assert.Equal(Strings.Dialogo_Fechar, fechar.Content);
        Assert.True(fechar.IsDefault);
        Assert.True(fechar.IsCancel);
    });

    [Fact]
    public void A_lista_tecnica_mostra_a_identificacao_com_a_serie_e_a_tabela_so_de_leitura() => Ui.Run(async () =>
    {
        var d = await DiscoAsync("ST500VT000-1DK142");
        var janela = new DialogoDeItens { DataContext = d };
        Assert.Equal(WorkAreaMode.Contain, WorkAreaFit.GetMode(janela));
        var (raiz, _) = Ui.HostContent(janela, 744, 560);
        await Ui.SettleAll();

        foreach (var texto in new[] { d.Modelo, d.Firmware, d.Serie, d.Capacidade, d.Ligacao, d.CanalDeLeitura })
            Assert.NotEmpty(Visiveis(raiz, texto));
        Assert.StartsWith("SERIE-TROCADA-", d.Serie);

        var tabela = Ui.All<DataGrid>(raiz).Single();
        Assert.True(tabela.IsReadOnly);
        Assert.False(tabela.CanUserSortColumns);
        Assert.False(tabela.CanUserAddRows);
        Assert.False(tabela.CanUserDeleteRows);
        Assert.Equal(["Código", "Nome", "Atual", "Pior", "Limite", "Valor bruto"],
            tabela.Columns.Where(c => c.Visibility == Visibility.Visible).Select(c => (string)c.Header));
        Assert.Equal(d.ItensTecnicos.Count, tabela.Items.Count);
        // O dialogo nao rola: quem rola e a tabela.
        var daTabela = Ui.All<ScrollViewer>(tabela).ToList();
        Assert.DoesNotContain(Ui.All<ScrollViewer>(raiz), s => !daTabela.Contains(s));
        Assert.Equal(Strings.Itens_Titulo, janela.Title);
    });

    [Fact]
    public void A_lista_tecnica_traz_os_erros_gravados_recolhidos_em_detalhes_da_leitura() => Ui.Run(async () =>
    {
        var disco = LaudoDisco.Core.Tests.CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142") with
        {
            Identify = null,
            Erros = [new LaudoDisco.Core.Capturas.ErroRegistrado("Identificar", 50, "Texto antigo gravado.", "sat12", "estado=02")],
        };
        var d = new DiscoViewModel(disco, LaudoDisco.Core.Julgamento.OrigemDaLeitura.Direta,
            LaudoDisco.Core.Julgamento.ArquivoDeRegras.Padrao(), TextosDeAjuda.Padrao());
        var janela = new DialogoDeItens { DataContext = d };
        var (raiz, _) = Ui.HostContent(janela, 744, 560);
        await Ui.SettleAll();

        var detalhes = (Expander)janela.FindName("DetalhesDaLeitura");
        Assert.True(detalhes.IsVisible);
        Assert.False(detalhes.IsExpanded);
        Assert.Equal(Strings.Itens_DetalhesDaLeitura, detalhes.Header);
        Assert.DoesNotContain(Ui.All<TextBlock>(raiz), t => t.IsVisible && t.Text.Contains("Texto antigo gravado.", StringComparison.Ordinal));

        detalhes.IsExpanded = true;
        await Ui.SettleAll();
        Assert.Single(Ui.All<TextBlock>(raiz), t => t.IsVisible && t.Text.Contains("Texto antigo gravado.", StringComparison.Ordinal));
    });

    [Fact]
    public void Disco_lido_sem_erros_nao_mostra_detalhes_da_leitura() => Ui.Run(async () =>
    {
        var d = await DiscoAsync("ST2000DM008-2UB102");
        Assert.False(d.TemDetalhesDaLeitura);
        var janela = new DialogoDeItens { DataContext = d };
        Ui.HostContent(janela, 744, 560);
        await Ui.SettleAll();
        Assert.False(((Expander)janela.FindName("DetalhesDaLeitura")).IsVisible);
    });

    [Fact]
    public void A_lista_tecnica_do_nvme_tem_nome_e_valor() => Ui.Run(async () =>
    {
        var d = await DiscoAsync("X15 Lite SSD 512GB");
        var janela = new DialogoDeItens { DataContext = d };
        var (raiz, _) = Ui.HostContent(janela, 744, 560);
        await Ui.SettleAll();
        var tabela = Ui.All<DataGrid>(raiz).Single();
        Assert.Equal(["Nome", "Valor"], tabela.Columns.Where(c => c.Visibility == Visibility.Visible).Select(c => (string)c.Header));
        Assert.Equal(d.ItensTecnicos.Count, tabela.Items.Count);
    });

    [Fact]
    public void Copiar_tudo_poe_o_texto_sem_a_serie_na_area_de_transferencia() => Ui.Run(async () =>
    {
        var d = await DiscoAsync("ST500VT000-1DK142");
        string? copiado = null;
        var janela = new DialogoDeItens { DataContext = d, Copiar = texto => copiado = texto };
        var (raiz, _) = Ui.HostContent(janela, 744, 560);
        await Ui.SettleAll();
        var botao = Ui.All<Button>(raiz).Single(b => Equals(b.Content, Strings.Itens_CopiarTudo));
        botao.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        await Ui.SettleAll();
        Assert.Equal(d.TextoParaCopiar, copiado);
        Assert.DoesNotContain(d.Serie, copiado);
        Assert.Single(Visiveis(raiz, Strings.Itens_Copiado));

        janela.Copiar = _ => throw new System.Runtime.InteropServices.COMException("clipboard");
        botao.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        await Ui.SettleAll();
        Assert.Single(Visiveis(raiz, Strings.Itens_NaoCopiou));
    });

    [Fact]
    public void A_janela_de_erro_mostra_as_quatro_partes() => Ui.Run(async () =>
    {
        var info = new ErrorInfo("Houve isto.", "Nada se perdeu.", "Faça aquilo.", "detalhe técnico");
        var pastas = new List<string>();
        string? copiado = null;
        var vm = new ErrorViewModel(info, @"C:\registro", new ShellFalso(pastas), t => copiado = t);
        var janela = new ErrorDialog { DataContext = vm };
        Assert.Equal(WorkAreaMode.Contain, WorkAreaFit.GetMode(janela));
        var (raiz, _) = Ui.HostContent(janela, 584, 500);
        await Ui.SettleAll();
        foreach (var texto in new[] { info.What, info.Safe, info.Do, Strings.Failure_What, Strings.Failure_Safe, Strings.Failure_Do })
            Assert.Single(Visiveis(raiz, texto));

        vm.CopyCommand.Execute(null);
        Assert.Contains(info.Details, copiado);
        Assert.Contains(info.What, copiado);
        Assert.Equal(Strings.Failure_Copied, vm.CopyStatus);
        vm.OpenLogFolderCommand.Execute(null);
        Assert.Equal([@"C:\registro"], pastas);
    });

    private sealed class ShellFalso(List<string> pastas) : IShellService
    {
        public void OpenFolder(string path) => pastas.Add(path);
    }

    [Fact]
    public void A_pergunta_de_salvar_vem_com_esconder_a_serie_marcado() => Ui.Run(async () =>
    {
        var janela = new DialogoDeSalvar();
        Assert.Equal(WorkAreaMode.Contain, WorkAreaFit.GetMode(janela));
        Assert.True(janela.EsconderSeries);
        var (raiz, _) = Ui.HostContent(janela, 444, 300);
        await Ui.SettleAll();

        Assert.Single(Visiveis(raiz, "Esconder os números de série?"));
        var conselho = Assert.Single(Visiveis(raiz, "Não salve no disco que está sendo testado."));
        Assert.Equal(TextWrapping.Wrap, conselho.TextWrapping);
        var opcoes = Ui.All<RadioButton>(raiz).ToList();
        Assert.Equal(["Esconder os números de série (recomendado)", "Manter os números de série"], opcoes.Select(o => (string)o.Content));
        Assert.True(opcoes[0].IsChecked);
        Assert.False(opcoes[1].IsChecked);

        var botoes = Ui.All<Button>(raiz).ToList();
        var continuar = botoes.Single(b => Equals(b.Content, "Continuar"));
        var cancelar = botoes.Single(b => Equals(b.Content, "Cancelar"));
        Assert.True(continuar.IsDefault);
        Assert.True(cancelar.IsCancel);

        opcoes[1].IsChecked = true;
        Assert.False(janela.EsconderSeries);
        opcoes[0].IsChecked = true;
        Assert.True(janela.EsconderSeries);
    });

    [Fact]
    public void O_dono_de_um_dialogo_e_a_janela_ativa_ou_o_ultimo_dialogo_aberto() => Ui.Run(() =>
    {
        var principal = new Window();
        var outra = new Window();
        Assert.Same(principal, Dialogos.DonoEntre([principal, outra], principal));
        Assert.Null(Dialogos.DonoEntre([], null));
        return Task.CompletedTask;
    });
}
