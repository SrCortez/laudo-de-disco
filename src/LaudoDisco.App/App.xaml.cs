using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using LaudoDisco.App.Errors;
using LaudoDisco.App.Services;
using LaudoDisco.App.ViewModels;
using LaudoDisco.App.Views;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App;

public partial class App : Application
{
    /// <summary>Os textos em ingles do nucleo e da janela estao ao lado do programa (a pasta en do pacote).</summary>
    private static bool TemOsTextosIngleses() => Texto.TemOsTextosIngleses(Strings.ResourceManager);

    /// <summary>
    /// O idioma da abertura, sem poder derrubar o programa: qualquer falha ao resolver (ler o idioma.txt, conferir a
    /// pasta en) vira portugues, que esta sempre dentro do programa.
    /// </summary>
    internal static Idioma IdiomaDeAbertura(Func<Idioma> resolver)
    {
        try
        {
            return resolver();
        }
        catch (Exception)
        {
            return Idioma.Portugues;
        }
    }

    /// <summary>Nome do sinal que marca o programa aberto nesta sessao do Windows.</summary>
    private const string NomeDaInstancia = @"Local\LaudoDisco.Janela";

    /// <summary>Segura o sinal enquanto o programa esta aberto; a segunda abertura ve o sinal e fecha.</summary>
    private static Mutex? _instanciaUnica;

    /// <summary>Quantas janelas de erro estao sendo mostradas agora nesta thread (a janela e modal e roda o laco da tela).</summary>
    [ThreadStatic] private static int _mostrandoErro;

    /// <summary>A caixa simples ja apareceu para os erros que vieram durante a janela de erro atual.</summary>
    [ThreadStatic] private static bool _caixaSimplesJaMostrada;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // O idioma vem antes de qualquer texto: a escolha guardada, senao o idioma do Windows. Sem a pasta en, portugues.
        // Isto roda antes dos tratadores de erro: qualquer falha aqui abre em portugues em vez de fechar sem mensagem.
        IdiomaDoPrograma.Definir(IdiomaDeAbertura(() => IdiomaDoPrograma.Possivel(
            PreferenciaDeIdioma.Resolver(null, PreferenciaDeIdioma.Ler(AppContext.BaseDirectory, PreferenciaDeIdioma.PastaReservaPadrao), CultureInfo.CurrentUICulture),
            TemOsTextosIngleses)));
        _instanciaUnica = TentarSerAUnica(NomeDaInstancia);
        if (_instanciaUnica is null)
        {
            // Duas janelas lendo os mesmos discos ao mesmo tempo atrapalham uma a outra: a que ja esta aberta vem para a
            // frente. O aviso fica para quando nao da para acha-la (ainda abrindo, por exemplo).
            if (!JanelaJaAberta.TrazerParaFrente())
                MessageBox.Show(Strings.App_JaAberto, Strings.App_Title, MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        // Cores claras, ou as do Alto Contraste do Windows, e acompanha o Windows mudando isso com o programa aberto.
        Themes.ThemeManager.Attach(this);
        AccessKeyGuard.Register();
        DispatcherUnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            // Uma caixa simples, sem dono: isto roda na thread que falhou, onde nenhuma janela nossa pode ser tocada.
            if (args.ExceptionObject is Exception ex)
                ReportFatal(ex, text => MessageBox.Show(text, Strings.App_Title, MessageBoxButton.OK, MessageBoxImage.Error));
        };

        if (AbrirJanela() is null) Shutdown(1);
    }

    /// <summary>
    /// Monta a janela principal no idioma do programa, mostra, faz dela a <see cref="Application.MainWindow"/> e comeca a
    /// primeira leitura. Nulo se a janela nao pode ser montada ou mostrada: na abertura do programa, com o aviso ja
    /// mostrado; na reabertura (<paramref name="reabrindo"/>), sem aviso, porque quem chamou avisa no idioma de antes.
    /// </summary>
    private JanelaPrincipal? AbrirJanela(bool reabrindo = false)
    {
        JanelaPrincipalViewModel principal;
        JanelaPrincipal? janela = null;
        try
        {
            // As regras e os textos do "?" vem embutidos no programa: se nao abrirem, o programa nao tem como julgar.
            principal = new JanelaPrincipalViewModel(new ServicoDeLeitura(), new Dialogos(), new ArquivosDoWindows(), TimeProvider.System,
                new ServicoDeAvaliacao(), new IdiomaDaJanela(Reabrir), new DiarioDeAvaliacoes(ServicoDeAvaliacao.PastaDoHistorico()));
            janela = new JanelaPrincipal { DataContext = principal };
            janela.Show();
        }
        catch (Exception ex)
        {
            LogOnly(ex);
            try { janela?.Close(); } catch (Exception) { /* a janela que nao montou nao tem o que fechar */ }
            if (!reabrindo) MessageBox.Show(Strings.Error_NaoAbriu, Strings.App_Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }

        MainWindow = janela;
        // A primeira leitura comeca com a janela ja na tela. Sem esperar, de proposito: a janela abre aconteca o que acontecer.
        _ = RunStartupAsync(principal.InicializarAsync, ShowUnexpected);
        return janela;
    }

    /// <summary>
    /// A janela em outro idioma, no mesmo processo (o sinal de programa unico continua com este): troca o idioma, monta e
    /// mostra a janela nova e so entao fecha a antiga. O seletor so troca sem leitura nem avaliacao em andamento, entao a
    /// antiga fecha sem pergunta. Roda depois que a escolha no seletor termina, nao no meio dela; por isso confere de novo:
    /// se a janela antiga comecou uma leitura ou uma avaliacao nesse meio tempo, desiste e ela fica no idioma dela.
    /// </summary>
    internal void Reabrir(Idioma idioma) => Dispatcher.BeginInvoke(() =>
    {
        var antiga = MainWindow;
        TrocarDeJanela(IdiomaDoPrograma.Possivel(idioma, TemOsTextosIngleses), antiga?.DataContext as JanelaPrincipalViewModel,
            () => AbrirJanela(reabrindo: true) is not null, () => antiga?.Close(), IdiomaDoPrograma.Definir, LogOnly,
            texto => MessageBox.Show(texto, Strings.App_Title, MessageBoxButton.OK, MessageBoxImage.Warning));
    });

    /// <summary>
    /// A troca de janela da reabertura: confere com a janela antiga, troca o idioma, abre a nova e so entao fecha a antiga.
    /// Se a nova nao abre (nulo ou excecao), o idioma volta ao de antes, a antiga segue no idioma dela, livre para reabrir
    /// de novo, e <paramref name="avisar"/> recebe a frase no idioma de antes. Verdadeiro quando trocou.
    /// </summary>
    internal static bool TrocarDeJanela(Idioma idioma, JanelaPrincipalViewModel? vmAntigo, Func<bool> abrirNova, Action fecharAntiga,
        Action<Idioma> definir, Action<Exception> registrar, Action<string> avisar)
    {
        if (vmAntigo is not null && !vmAntigo.ConfirmarReabertura()) return false;
        var anterior = IdiomaDoPrograma.Atual;
        definir(idioma);
        bool abriu;
        try
        {
            abriu = abrirNova();
        }
        catch (Exception ex)
        {
            registrar(ex);
            abriu = false;
        }
        if (!abriu)
        {
            definir(anterior);
            vmAntigo?.DesistirDaReabertura();
            avisar(Strings.Error_NaoReabriu);
            return false;
        }
        fecharAntiga();
        return true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanciaUnica?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// O sinal de programa aberto com este nome, ou nulo quando outro processo (ou outra chamada) ja o criou. Nao e preciso
    /// ser dono do sinal: basta ele existir enquanto o programa esta aberto.
    /// </summary>
    internal static Mutex? TentarSerAUnica(string nome)
    {
        var sinal = new Mutex(false, nome, out var criadoAgora);
        if (criadoAgora) return sinal;
        sinal.Dispose();
        return null;
    }

    /// <summary>
    /// Roda o que o programa faz depois de mostrar a janela e nunca deixa isso fechar o programa: uma falha inesperada vira
    /// a janela de erro, como qualquer outra. (Do PS2 Kit.)
    /// </summary>
    internal static async Task RunStartupAsync(Func<Task> startup, Action<Exception> report)
    {
        try
        {
            await startup();
        }
        catch (OperationCanceledException)
        {
            // A janela fechou no meio: cancelar nao e erro.
        }
        catch (Exception e)
        {
            report(e);
        }
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ShowUnexpected(e.Exception);
        e.Handled = true;
    }

    /// <summary>Uma tarefa em segundo plano falhou e ninguem esperou por ela: o registro agora, a janela de erro na thread da tela.</summary>
    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        ReportUnobserved(e.Exception, acao => Dispatcher.BeginInvoke(acao), () => new Dialogos(), () => ErrorLog.Default);
    }

    /// <summary>
    /// Grava a falha da tarefa no registro uma vez so (aqui, na thread que avisou, para nao perder nada se a tela ja estiver
    /// fechando) e pede a janela de erro na tela, sem gravar de novo. Nunca lanca.
    /// </summary>
    internal static void ReportUnobserved(AggregateException e, Action<Action> naTela, Func<IDialogos> dialogs, Func<ErrorLog> log)
    {
        var error = e.InnerExceptions.Count == 1 ? e.InnerExceptions[0] : e;
        WriteLog(error, log);
        try { naTela(() => Report(error, dialogs, log, registrar: false)); }
        catch (Exception) { /* a tela ja fechou: o registro guardou a falha */ }
    }

    /// <summary>Grava no registro e mostra a janela de erro; nunca lanca, aconteca o que acontecer ao mostrar.</summary>
    internal static void ShowUnexpected(Exception error) => Report(error, () => new Dialogos(), () => ErrorLog.Default);

    /// <summary>
    /// O registro e a janela tambem sao montados dentro da protecao: ate eles podem falhar, e isto roda nos tratadores de
    /// erro. Um erro que chega enquanto a janela de erro esta aberta (ela e modal e a tela continua rodando) nao abre outra
    /// janela por cima: vai so para o registro e, uma vez, para a caixa simples.
    /// </summary>
    /// <param name="registrar">Falso quando quem chamou ja gravou a falha no registro.</param>
    internal static void Report(
        Exception error, Func<IDialogos> dialogs, Func<ErrorLog> log, Action<string>? lastResort = null, bool registrar = true)
    {
        if (_mostrandoErro > 0)
        {
            if (registrar) WriteLog(error, log);
            if (_caixaSimplesJaMostrada) return;
            _caixaSimplesJaMostrada = true;
            ShowPlainBox(lastResort);
            return;
        }

        _mostrandoErro++;
        try
        {
            var info = ErrorText.For(error, Strings.Error_Unexpected);
            if (registrar) WriteLog(error, log);
            dialogs().MostrarErro(info);
        }
        catch (Exception)
        {
            // A propria janela de erro falhou: sobra a caixa simples, que tambem nao pode lancar.
            ShowPlainBox(lastResort);
        }
        finally
        {
            _mostrandoErro--;
            if (_mostrandoErro == 0) _caixaSimplesJaMostrada = false;
        }
    }

    private static void ShowPlainBox(Action<string>? lastResort)
    {
        try
        {
            var text = Strings.Error_Unexpected + Environment.NewLine + Environment.NewLine + Strings.Error_DoUnknown;
            if (lastResort is not null) lastResort(text);
            else MessageBox.Show(text, Strings.App_Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception) { }
    }

    private static void WriteLog(Exception error, Func<ErrorLog> log)
    {
        try { log().Write(ErrorText.For(error, Strings.Error_Unexpected), error); }
        catch (Exception) { /* o registro e o melhor possivel */ }
    }

    /// <summary>Falha fora da thread da tela, com o Windows prestes a fechar o programa: primeiro o registro, depois uma frase.</summary>
    internal static void ReportFatal(Exception error, Action<string> show)
    {
        LogOnly(error);
        try { show(string.Format(IdiomaDoPrograma.Cultura, Strings.Error_Fatal, ErrorLog.Default.FilePath)); }
        catch (Exception) { /* nada mais a fazer: o programa esta fechando */ }
    }

    /// <summary>So o registro, nunca lanca: onde nenhuma janela pode aparecer.</summary>
    internal static void LogOnly(Exception error) => WriteLog(error, () => ErrorLog.Default);
}
