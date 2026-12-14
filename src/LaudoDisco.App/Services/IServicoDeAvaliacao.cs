using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;

namespace LaudoDisco.App.Services;

/// <summary>A avaliacao completa de um disco, em segundo plano. Uma por vez (a janela garante).</summary>
public interface IServicoDeAvaliacao
{
    /// <summary>
    /// Avalia o disco como a tela o leu (o disco no mesmo indice tem de ser ele). O andamento volta na thread de quem
    /// chamou. Cancelar deixa o motor terminar o passo, fazer a leitura de depois e devolver o resultado parcial.
    /// Lanca <see cref="LaudoDisco.Core.Leitura.ErroDeLeitura"/> quando o disco nao pode ser listado ou aberto.
    /// </summary>
    Task<AvaliacaoFeita> AvaliarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct);

    /// <summary>Pausa o teste de superficie a partir do proximo bloco (pedida antes, vale quando ele comecar).</summary>
    void Pausar();

    void Continuar();

    /// <summary>
    /// A ultima avaliacao feita (sem recusa) ficou guardada no arquivo em Documentos. Falso quando a gravacao falhou: a
    /// avaliacao vale do mesmo jeito, mas a janela avisa e sugere Salvar leitura. Lido depois de <see cref="AvaliarAsync"/>.
    /// </summary>
    bool UltimaFoiGuardada { get; }

    /// <summary>
    /// O caminho do arquivo em que a ultima avaliacao feita ficou guardada; nulo quando nada foi guardado (recusa, erro
    /// ou falha ao gravar). Lido depois de <see cref="AvaliarAsync"/>.
    /// </summary>
    string? ArquivoDaUltima { get; }
}
