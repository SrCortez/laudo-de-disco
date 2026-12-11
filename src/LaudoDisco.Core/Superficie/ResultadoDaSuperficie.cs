namespace LaudoDisco.Core.Superficie;

/// <summary>Estado de um bloco; a celula do mapa guarda o pior (a ordem vai do melhor para o pior).</summary>
public enum EstadoDoBloco { NaoLido, Bom, Lento, ComErro, SemResposta }

public enum FimDaSuperficie { Completa, Cancelada, ParadaPorExcessoDeFalhas, DiscoParouDeResponder }

/// <summary>
/// O que o teste de superficie achou. <see cref="BytesLidos"/> conta todo bloco tentado (bom, lento, com erro ou sem
/// resposta); o que foi pulado fica em <see cref="BytesPulados"/>. Teste cancelado, parado ou com trecho pulado nao
/// deixa a superficie testada por inteiro (<see cref="Completa"/> falso).
/// <see cref="BlocosSemResposta"/> conta os blocos que estouraram o tempo limite e voltaram do cancelamento. O bloco em
/// que o disco parou de responder de vez (a leitura abandonada, ou a fonte avisou que o disco sumiu) fica fora dessa
/// conta e de <see cref="BlocosComErro"/>: aparece no mapa como
/// <see cref="EstadoDoBloco.SemResposta"/>, para mostrar onde parou, e o fato vai so no
/// <see cref="FimDaSuperficie.DiscoParouDeResponder"/>.
/// </summary>
public sealed record ResultadoDaSuperficie(
    FimDaSuperficie Fim, long BytesDoDisco, long BytesLidos, long BytesPulados,
    int BlocosLentos, int BlocosComErro, int BlocosSemResposta, IReadOnlyList<EstadoDoBloco> Mapa,
    double SegundosDeTeste, double SegundosPausadoPorTemperatura, bool TemperaturaVigiada, int? MaiorTemperatura)
{
    public bool Completa => Fim == FimDaSuperficie.Completa && BytesPulados == 0;

    /// <summary>BytesLidos / BytesDoDisco, em porcentagem arredondada para baixo.</summary>
    public int PercentualLido => BytesDoDisco <= 0 ? 0 : (int)(BytesLidos * 100 / BytesDoDisco);
}

/// <summary>
/// Andamento do teste, relatado no maximo uma vez por segundo e sempre ao terminar; a entrada e a saida de uma pausa
/// (do usuario ou por temperatura) sao relatadas na hora.
/// </summary>
/// <param name="BytesPorSegundo">Media dos ultimos 30 segundos de leitura (sem contar pausas).</param>
/// <param name="SegundosQueFaltam">Nulo ate haver 10 segundos de medida.</param>
public sealed record AndamentoDaSuperficie(
    long BytesLidos, long BytesDoDisco, double BytesPorSegundo, double? SegundosQueFaltam,
    IReadOnlyList<EstadoDoBloco> Mapa, int? Temperatura, bool PausadoPorTemperatura, bool PausadoPeloUsuario,
    int BlocosLentos, int BlocosComErro, int BlocosSemResposta);
