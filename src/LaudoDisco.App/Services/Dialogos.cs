using System.Windows;
using Microsoft.Win32;
using LaudoDisco.App.Errors;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Services;

/// <summary>As janelas de verdade. Toda janela daqui e modal e pertence a janela ativa (ou ao ultimo dialogo aberto).</summary>
public sealed class Dialogos : IDialogos
{
    private static Window? Dono =>
        Application.Current is { } app ? DonoEntre(app.Windows.OfType<Window>().ToList(), app.MainWindow) : null;

    /// <summary>
    /// A janela a que um dialogo novo pertence: a ativa; com o programa em segundo plano (nenhuma ativa), o dialogo aberto
    /// por ultimo, que e modal, e so entao a janela principal. (Do PS2 Kit: <c>DialogService.OwnerAmong</c>.)
    /// </summary>
    internal static Window? DonoEntre(IReadOnlyList<Window> janelas, Window? principal) =>
        janelas.FirstOrDefault(w => w.IsActive)
        ?? janelas.LastOrDefault(w => w.IsVisible && !ReferenceEquals(w, principal))
        ?? principal;

    public string? EscolherArquivoParaAbrir()
    {
        var dialogo = new OpenFileDialog { Title = Strings.Janela_Abrir, Filter = Strings.Abrir_Filtro, CheckFileExists = true };
        return dialogo.ShowDialog(Dono) == true ? dialogo.FileName : null;
    }

    public bool? PerguntarEsconderSeries()
    {
        var pergunta = new DialogoDeSalvar { Owner = Dono };
        return pergunta.ShowDialog() == true ? pergunta.EsconderSeries : null;
    }

    public string? EscolherArquivoParaSalvar(string nomeSugerido)
    {
        // OverwritePrompt: o Windows pergunta antes de trocar um arquivo que ja existe; so depois do "sim" ele e trocado.
        var dialogo = new SaveFileDialog
        {
            Title = Strings.Painel_Salvar, FileName = nomeSugerido, Filter = Strings.Salvar_Filtro, DefaultExt = ".json",
            AddExtension = true, OverwritePrompt = true,
        };
        return dialogo.ShowDialog(Dono) == true ? dialogo.FileName : null;
    }

    public void MostrarAjuda(Explicacao explicacao) =>
        new DialogoDeAjuda { DataContext = explicacao, Owner = Dono }.ShowDialog();

    public void MostrarItens(DiscoViewModel disco) =>
        new DialogoDeItens { DataContext = disco, Owner = Dono }.ShowDialog();

    public void MostrarHistorico(HistoricoViewModel historico) =>
        new DialogoDeHistorico { DataContext = historico, Owner = Dono }.ShowDialog();

    public void MostrarErro(ErrorInfo info) =>
        new ErrorDialog { DataContext = new ErrorViewModel(info, ErrorLog.Default.Folder, new ShellService(), Clipboard.SetText), Owner = Dono }
            .ShowDialog();

    public bool ConfirmarAvaliacao(string nomeDoDisco) =>
        Perguntar(string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_Confirmar, nomeDoDisco), Strings.Avaliacao_ConfirmarTitulo,
            MessageBoxImage.Question);

    public bool ConfirmarFecharDuranteAvaliacao() =>
        Perguntar(Strings.Avaliacao_Fechar, Strings.Avaliacao_FecharTitulo, MessageBoxImage.Warning);

    /// <summary>Com algo na tela que a reabertura apaga, o padrao e "nao" (Enter nao tira o resultado da tela por engano).</summary>
    public bool ConfirmarReabrirNoIdioma(Idioma novo, ResultadoNaTela resultado, bool escolhaGuardada)
    {
        var (texto, titulo) = PerguntaDeReabrir(novo, resultado, escolhaGuardada);
        var icone = resultado == ResultadoNaTela.NaoGuardado ? MessageBoxImage.Warning : MessageBoxImage.Question;
        return Perguntar(texto, titulo, icone, resultado == ResultadoNaTela.Nenhum ? MessageBoxResult.Yes : MessageBoxResult.No);
    }

    public void AvisarInglesIndisponivel()
    {
        var (texto, titulo) = AvisoDeInglesIndisponivel();
        if (Dono is { } dono) MessageBox.Show(dono, texto, titulo, MessageBoxButton.OK, MessageBoxImage.Warning);
        else MessageBox.Show(texto, titulo, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>O aviso de ingles indisponivel, no idioma da janela (o ingles nao esta la para escreve-lo).</summary>
    internal static (string Texto, string Titulo) AvisoDeInglesIndisponivel() => (Strings.Idioma_InglesIndisponivel, Strings.Idioma_Titulo);

    public void AvisarIdiomaNaoGuardado(Idioma novo)
    {
        var (texto, titulo) = AvisoDeIdiomaNaoGuardado(novo);
        if (Dono is { } dono) MessageBox.Show(dono, texto, titulo, MessageBoxButton.OK, MessageBoxImage.Warning);
        else MessageBox.Show(texto, titulo, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>
    /// A pergunta de reabrir, lida direto no idioma novo: o idioma do programa so troca depois do "sim". Paragrafos
    /// inteiros: a pergunta (com o aviso do que sai da tela, se houver) e o que acontece com "agora nao".
    /// </summary>
    internal static (string Texto, string Titulo) PerguntaDeReabrir(Idioma novo, ResultadoNaTela resultado, bool escolhaGuardada)
    {
        var pergunta = NoIdioma(resultado switch
        {
            ResultadoNaTela.Guardado => nameof(Strings.Idioma_ReabrirComResultado),
            ResultadoNaTela.NaoGuardado => nameof(Strings.Idioma_ReabrirComResultadoNaoGuardado),
            _ => nameof(Strings.Idioma_Reabrir),
        }, novo);
        var depois = NoIdioma(escolhaGuardada ? nameof(Strings.Idioma_DepoisGuardado) : nameof(Strings.Idioma_DepoisNaoGuardado), novo);
        return (pergunta + Environment.NewLine + Environment.NewLine + depois, NoIdioma(nameof(Strings.Idioma_Titulo), novo));
    }

    /// <summary>O aviso de que a escolha nao foi guardada, no idioma novo.</summary>
    internal static (string Texto, string Titulo) AvisoDeIdiomaNaoGuardado(Idioma novo) =>
        (NoIdioma(nameof(Strings.Idioma_NaoGuardado), novo), NoIdioma(nameof(Strings.Idioma_Titulo), novo));

    private static string NoIdioma(string chave, Idioma idioma) =>
        Strings.ResourceManager.GetString(chave, IdiomaDoPrograma.CulturaDe(idioma))
        ?? throw new InvalidOperationException($"Texto {chave} ausente.");

    /// <summary>Sim ou nao, com "nao" como padrao (Enter nao comeca nem cancela nada por engano).</summary>
    private static bool Perguntar(string texto, string titulo, MessageBoxImage icone, MessageBoxResult padrao = MessageBoxResult.No) =>
        (Dono is { } dono
            ? MessageBox.Show(dono, texto, titulo, MessageBoxButton.YesNo, icone, padrao)
            : MessageBox.Show(texto, titulo, MessageBoxButton.YesNo, icone, padrao)) == MessageBoxResult.Yes;
}
