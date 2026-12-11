using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests.Fakes;

/// <summary>A janela com os falsos e uma leitura de teste ja na tela, do jeito que o usuario a veria.</summary>
internal static class Cenas
{
    public static readonly DateTimeOffset Agora = new(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);

    public sealed record Cena(
        JanelaPrincipalViewModel Vm, ServicoDeLeituraFalso Servico, DialogosFalsos Dialogos, ArquivosFalsos Arquivos,
        ServicoDeAvaliacaoFalso Avaliacao, IdiomaDaJanelaFalso Idioma);

    public static Cena Criar(ServicoDeLeituraFalso servico)
    {
        var dialogos = new DialogosFalsos();
        var arquivos = new ArquivosFalsos();
        var avaliacao = new ServicoDeAvaliacaoFalso();
        var idioma = new IdiomaDaJanelaFalso();
        return new(new JanelaPrincipalViewModel(servico, dialogos, arquivos, new RelogioFalso(Agora), avaliacao, idioma),
            servico, dialogos, arquivos, avaliacao, idioma);
    }

    /// <summary>A leitura de uma das capturas de teste ("rodada-3.json"), como se tivesse acabado de ser feita.</summary>
    public static async Task<Cena> LidaAsync(string captura)
    {
        var cena = Criar(ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar(captura)));
        await cena.Vm.InicializarAsync();
        return cena;
    }

    /// <summary>Um relatorio do CrystalDiskInfo dos dados de teste ("hd2.txt") aberto pelo comando Abrir.</summary>
    public static Cena ComRelatorio(string relatorio)
    {
        var cena = Criar(ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json")));
        var caminho = Path.Combine(@"C:\teste", relatorio);
        cena.Dialogos.ArquivoParaAbrir = caminho;
        cena.Arquivos.Textos[caminho] = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", relatorio));
        cena.Vm.AbrirCommand.Execute(null);
        return cena;
    }

    public static DiscoViewModel Escolher(JanelaPrincipalViewModel vm, string modelo)
    {
        var disco = vm.Discos.First(d => d.Modelo == modelo);
        vm.DiscoEscolhido = disco;
        return disco;
    }
}
