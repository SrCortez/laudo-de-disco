using LaudoDisco.App.Errors;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Services;

/// <summary>As janelas e caixas que os ViewModels pedem; quem implementa decide como aparecem.</summary>
public interface IDialogos
{
    /// <summary>O arquivo escolhido para abrir, ou nulo quando o usuario cancelou.</summary>
    string? EscolherArquivoParaAbrir();

    /// <summary>
    /// "Esconder os numeros de serie?", perguntado antes do dialogo de salvar: verdadeiro para esconder (o que vem
    /// marcado), falso para manter, nulo quando o usuario desistiu de salvar.
    /// </summary>
    bool? PerguntarEsconderSeries();

    /// <summary>O arquivo escolhido para salvar, ou nulo quando o usuario cancelou.</summary>
    string? EscolherArquivoParaSalvar(string nomeSugerido);

    void MostrarAjuda(Explicacao explicacao);

    void MostrarItens(DiscoViewModel disco);

    void MostrarErro(ErrorInfo info);

    /// <summary>O historico das avaliacoes completas: a lista, ou o texto de que nenhuma foi feita ainda.</summary>
    void MostrarHistorico(HistoricoViewModel historico);

    /// <summary>
    /// "Avaliar este disco por completo?", com o que sera feito, que pode levar horas, que da para pausar e cancelar e que
    /// nada e gravado no disco. Verdadeiro para comecar.
    /// </summary>
    bool ConfirmarAvaliacao(string nomeDoDisco);

    /// <summary>"Ha uma avaliacao em andamento. Fechar mesmo assim?" Verdadeiro para cancelar a avaliacao e fechar.</summary>
    bool ConfirmarFecharDuranteAvaliacao();

    /// <summary>
    /// "Reabrir a janela no idioma novo agora?", escrita no idioma <paramref name="novo"/>. Com resultado de avaliacao
    /// completa ou arquivo aberto na tela, avisa que ele sai da tela e o padrao passa a ser "nao": guardado, diz onde fica
    /// o arquivo; nao guardado, diz que ele se perde e ensina a guardar antes. Diz o que acontece com "agora nao": com a
    /// escolha guardada, o programa abre no idioma novo da proxima vez; sem ela, a escolha nao fica. Verdadeiro para
    /// reabrir agora.
    /// </summary>
    bool ConfirmarReabrirNoIdioma(Idioma novo, ResultadoNaTela resultado, bool escolhaGuardada);

    /// <summary>A escolha de idioma nao pode ser guardada: vale so desta vez. Escrito no idioma <paramref name="novo"/>.</summary>
    void AvisarIdiomaNaoGuardado(Idioma novo);

    /// <summary>O ingles nao esta disponivel: falta a pasta en que vem com o programa. Diz o que fazer.</summary>
    void AvisarInglesIndisponivel();
}

/// <summary>O que reabrir a janela tira da tela.</summary>
public enum ResultadoNaTela
{
    /// <summary>Nada que se perca: so a leitura dos discos, que a janela nova faz de novo.</summary>
    Nenhum,

    /// <summary>Um arquivo aberto, ou resultado de avaliacao completa que esta guardado em arquivo.</summary>
    Guardado,

    /// <summary>Resultado de avaliacao completa que nao foi guardado em arquivo: reabrir perde o resultado.</summary>
    NaoGuardado,
}
