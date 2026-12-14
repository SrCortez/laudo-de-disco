using LaudoDisco.App.Errors;
using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Tests;

/// <summary>O que o programa faz com erro que ninguem esperava e com a segunda abertura.</summary>
public sealed class AppTestes : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "laudodisco-app-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_pasta, true); } catch (IOException) { }
    }

    private string Registro() => File.ReadAllText(Path.Combine(_pasta, "erros.log"));

    private static int Ocorrencias(string texto, string trecho) =>
        (texto.Length - texto.Replace(trecho, "", StringComparison.Ordinal).Length) / trecho.Length;

    /// <summary>Conta as janelas de erro; pode fazer algo enquanto a janela "esta aberta".</summary>
    private sealed class DialogosQueContam : IDialogos
    {
        public Action? AoMostrar { get; set; }
        public int Mostrados { get; private set; }
        public string? EscolherArquivoParaAbrir() => null;
        public bool? PerguntarEsconderSeries() => null;
        public string? EscolherArquivoParaSalvar(string nomeSugerido) => null;
        public void MostrarAjuda(LaudoDisco.Core.Ajuda.Explicacao explicacao) { }
        public void MostrarItens(DiscoViewModel disco) { }
        public void MostrarHistorico(HistoricoViewModel historico) { }
        public bool ConfirmarAvaliacao(string nomeDoDisco) => false;
        public bool ConfirmarFecharDuranteAvaliacao() => false;
        public bool ConfirmarReabrirNoIdioma(LaudoDisco.Core.Idiomas.Idioma novo, ResultadoNaTela resultado, bool escolhaGuardada) => false;
        public void AvisarInglesIndisponivel() { }
        public void AvisarIdiomaNaoGuardado(LaudoDisco.Core.Idiomas.Idioma novo) { }

        public void MostrarErro(ErrorInfo info)
        {
            Mostrados++;
            AoMostrar?.Invoke();
        }
    }

    [Fact]
    public void Erro_enquanto_a_janela_de_erro_aparece_vai_para_o_registro_e_para_uma_caixa_simples_so()
    {
        var log = new ErrorLog(_pasta);
        var dialogos = new DialogosQueContam();
        var caixas = new List<string>();
        dialogos.AoMostrar = () =>
        {
            App.Report(new InvalidOperationException("segunda-falha"), () => dialogos, () => log, caixas.Add);
            App.Report(new InvalidOperationException("terceira-falha"), () => dialogos, () => log, caixas.Add);
        };

        App.Report(new InvalidOperationException("primeira-falha"), () => dialogos, () => log, caixas.Add);

        Assert.Equal(1, dialogos.Mostrados);
        var caixa = Assert.Single(caixas);
        Assert.StartsWith(Strings.Error_Unexpected, caixa);
        var registro = Registro();
        Assert.Contains("primeira-falha", registro);
        Assert.Contains("segunda-falha", registro);
        Assert.Contains("terceira-falha", registro);

        // A janela fechou: o proximo erro abre a janela de novo.
        dialogos.AoMostrar = null;
        App.Report(new InvalidOperationException("quarta-falha"), () => dialogos, () => log, caixas.Add);
        Assert.Equal(2, dialogos.Mostrados);
        Assert.Single(caixas);
    }

    [Fact]
    public void Tarefa_sem_dono_que_falha_vai_para_o_registro_uma_vez_so_e_para_a_janela()
    {
        var log = new ErrorLog(_pasta);
        var dialogos = new DialogosQueContam();
        Action? naTela = null;

        App.ReportUnobserved(new AggregateException(new InvalidOperationException("tarefa-perdida")), a => naTela = a,
            () => dialogos, () => log);
        Assert.NotNull(naTela);
        naTela();

        Assert.Equal(1, dialogos.Mostrados);
        Assert.Equal(1, Ocorrencias(Registro(), "tarefa-perdida"));
    }

    [Fact]
    public void So_uma_janela_do_programa_aberta_por_vez()
    {
        var nome = "LaudoDisco-teste-" + Guid.NewGuid().ToString("N");
        using var primeira = App.TentarSerAUnica(nome);
        Assert.NotNull(primeira);
        Assert.Null(App.TentarSerAUnica(nome));
        Assert.Equal("O Laudo de Disco já está aberto. Procure a janela na barra de tarefas.", Strings.App_JaAberto);

        var app = File.ReadAllText(Path.Combine(Repositorio.Aplicativo(), "App.xaml.cs"));
        Assert.Contains("TentarSerAUnica(", app);
        Assert.Contains("Strings.App_JaAberto", app);
        // A segunda abertura primeiro tenta trazer para a frente a janela que ja esta aberta; o aviso e a reserva.
        Assert.Matches(@"if \(!JanelaJaAberta\.TrazerParaFrente\(\)\)\s+MessageBox\.Show\(Strings\.App_JaAberto", app);
    }

    [Fact]
    public void Uma_falha_ao_resolver_o_idioma_abre_em_portugues_em_vez_de_derrubar_o_programa()
    {
        // Antes dos tratadores de erro: qualquer falha aqui fecharia o programa sem mensagem.
        Assert.Equal(Idioma.Portugues, App.IdiomaDeAbertura(() => throw new IOException("idioma.txt ilegivel")));
        Assert.Equal(Idioma.Portugues, App.IdiomaDeAbertura(() => throw new InvalidOperationException("falha de teste")));
        Assert.Equal(Idioma.Ingles, App.IdiomaDeAbertura(() => Idioma.Ingles));
    }

    [Fact]
    public void A_mensagem_de_erro_fatal_mostra_o_caminho_do_registro_por_extenso()
    {
        string? mostrado = null;

        App.ReportFatal(new InvalidOperationException("falha de teste"), texto => mostrado = texto);

        Assert.NotNull(mostrado);
        Assert.Contains(Path.Combine(TestErrorLog.Folder, "erros.log"), mostrado);   // o arquivo, onde ele esta de verdade
        Assert.DoesNotContain("%LOCALAPPDATA%", mostrado, StringComparison.Ordinal);
        Assert.Contains("Nada foi gravado nos discos.", mostrado);
    }

    [Fact]
    public void Os_textos_de_erro_do_programa_nao_falam_em_baixar_e_a_permissao_serve_para_abrir_e_salvar()
    {
        Assert.DoesNotContain("aixe", Strings.Error_NaoAbriu);
        Assert.Contains("Copie a pasta do programa de novo", Strings.Error_NaoAbriu);
        // Serve para abrir (escolher outro arquivo) e para salvar (escolher outra pasta).
        Assert.Contains("Escolha outro arquivo ou outra pasta", Strings.Error_DoNoPermission);
    }
}
