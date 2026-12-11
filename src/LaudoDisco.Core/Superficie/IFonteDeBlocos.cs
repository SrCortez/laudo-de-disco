using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Superficie;

/// <summary>De onde o teste de superficie le os blocos do disco. Somente leitura.</summary>
public interface IFonteDeBlocos : IAsyncDisposable
{
    /// <summary>Tamanho do disco em bytes.</summary>
    long Bytes { get; }

    int BytesPorSetor { get; }

    /// <summary>
    /// Le <paramref name="quantos"/> bytes a partir de <paramref name="posicao"/> (multiplos do setor).
    /// Erro do disco: <see cref="ErroDeLeitura"/>. Disco que sumiu: <see cref="DiscoSumiu"/>. Cancelado:
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <remarks>
    /// Contrato do qual depende o tempo limite do <see cref="TesteDeSuperficie"/>:
    /// <list type="number">
    /// <item>Volta sem bloquear quem chama (leitura de fato assincrona, com identificador sobreposto); uma leitura
    /// que bloqueia a chamada anula o tempo limite.</item>
    /// <item>Com <paramref name="ct"/> cancelado, termina com <see cref="OperationCanceledException"/>; nunca troca o
    /// cancelamento por <see cref="ErroDeLeitura"/> (senao o bloco sai "com erro" em vez de "sem resposta").</item>
    /// <item>O que roda ao cancelar o <paramref name="ct"/> nao bloqueia.</item>
    /// <item>Disco que nao esta mais la (desconectado, desligado ou removido: os codigos do Windows de aparelho
    /// inexistente ou nao conectado, identificador invalido, ou <see cref="ObjectDisposedException"/>) lanca
    /// <see cref="DiscoSumiu"/>: o motor para na hora com <see cref="FimDaSuperficie.DiscoParouDeResponder"/> e nao
    /// conta o bloco como trecho que o disco nao conseguiu ler.</item>
    /// <item>Toda outra falha da leitura (<see cref="IOException"/>, Win32Exception,
    /// <see cref="UnauthorizedAccessException"/>) vira <see cref="ErroDeLeitura"/>: o trecho que o disco nao conseguiu
    /// ler. O motor guarda o resultado parcial em vez de lancar.</item>
    /// </list>
    /// </remarks>
    ValueTask LerAsync(long posicao, int quantos, CancellationToken ct);
}

/// <summary>Abre a fonte de blocos de um disco.</summary>
public interface IFabricaDeFontes
{
    IFonteDeBlocos Abrir(DescritorWindows disco);
}
