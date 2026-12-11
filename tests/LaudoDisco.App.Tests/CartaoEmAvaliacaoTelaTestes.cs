using System.Windows;
using System.Windows.Controls;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.App.Tests;

/// <summary>A janela de verdade com uma avaliacao em andamento: a marca no cartao do disco e o aviso no painel aparecem.</summary>
public sealed class CartaoEmAvaliacaoTelaTestes
{
    private const string Seagate2Tb = "ST2000DM008-2UB102";

    [Theory]
    [InlineData(1100, 720)]
    [InlineData(900, 600)]
    public void O_cartao_mostra_a_marca_e_o_painel_mostra_o_aviso(int largura, int altura) => Ui.Run(async () =>
    {
        var cena = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(cena.Vm, Seagate2Tb);
        var clique = cena.Vm.AvaliarCommand.ExecuteAsync(null);
        const long bytes = 2_000_000_000_000;
        var mapa = Enumerable.Repeat(EstadoDoBloco.Bom, 370).Concat(Enumerable.Repeat(EstadoDoBloco.NaoLido, 630)).ToList();
        cena.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou,
            new AndamentoDaSuperficie(bytes / 100 * 37, bytes, 96_000_000, 4320, mapa, 41, false, false, 0, 0, 0)));

        var janela = new JanelaPrincipal { DataContext = cena.Vm };   // nunca mostrada
        var (raiz, _) = Ui.HostContent(janela, largura, altura);
        await Ui.SettleAll();

        var lista = (ListBox)janela.FindName("ListaDeDiscos");
        var textos = Ui.All<TextBlock>(lista).Where(t => t.IsVisible).Select(t => t.Text).ToList();
        Assert.Single(textos, t => t == "Avaliação completa em andamento · 37%");
        // O selo do veredito do disco em avaliacao sai; os dos outros discos ficam.
        var selos = cena.Vm.Discos.Where(d => d.MostrarSelo).Select(d => d.TextoDoSelo).ToList();
        Assert.Equal(cena.Vm.Discos.Count(d => d.TemVeredito) - 1, selos.Count);

        var aviso = Ui.All<TextBlock>(raiz).Single(t => t.Name == "AvisoDeDeixarRodar");
        Assert.True(aviso.IsVisible);
        Assert.Equal("Não retire o disco nem feche o programa enquanto a avaliação roda. Para parar, clique em Cancelar.", aviso.Text);
        var caixa = aviso.TransformToAncestor(raiz).TransformBounds(new Rect(aviso.RenderSize));
        Assert.True(caixa.Right <= largura + 0.5 && caixa.Bottom <= altura + 0.5, $"O aviso passa da janela: {caixa}");
        var botao = (Button)janela.FindName("BotaoLerDeNovo");
        Assert.Equal("Atualizar lista", botao.Content);

        cena.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;
    });
}
