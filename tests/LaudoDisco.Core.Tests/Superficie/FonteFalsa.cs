using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Tests.Superficie;

/// <summary>O que a fonte falsa faz ao ler uma posicao.</summary>
public abstract record Comportamento
{
    /// <summary>Responde depois de tantos segundos do relogio falso (cancelavel).</summary>
    public sealed record Demora(double Segundos) : Comportamento;
    /// <summary>Lanca ErroDeLeitura, como um setor que nao le.</summary>
    public sealed record Erro : Comportamento;
    /// <summary>So volta quando a leitura e cancelada.</summary>
    public sealed record NuncaResponde : Comportamento;
    /// <summary>Nao volta nunca, nem cancelada.</summary>
    public sealed record NuncaRespondeNemAoCancelamento : Comportamento;
    /// <summary>Lanca DiscoSumiu na hora, como o disco desconectado no meio do teste.</summary>
    public sealed record Sumiu : Comportamento;
}

/// <summary>
/// Disco falso: toda posicao responde na hora, salvo as configuradas. Uma posicao pode ter uma sequencia de
/// comportamentos (um por leitura; o ultimo se repete). Guarda cada leitura pedida.
/// </summary>
public sealed class FonteFalsa(RelogioFalso relogio, long bytes, int bytesPorSetor = 512) : IFonteDeBlocos
{
    readonly Dictionary<long, Comportamento[]> _comportamentos = [];
    readonly Dictionary<long, int> _vezes = [];

    public long Bytes => bytes;
    public int BytesPorSetor => bytesPorSetor;
    public List<(long Posicao, int Quantos)> Leituras { get; } = [];
    /// <summary>Chamado no comeco de cada leitura, com a posicao.</summary>
    public Action<long>? AoLer { get; set; }

    public FonteFalsa Com(long posicao, params Comportamento[] emSequencia)
    {
        _comportamentos[posicao] = emSequencia;
        return this;
    }

    public async ValueTask LerAsync(long posicao, int quantos, CancellationToken ct)
    {
        if (posicao < 0 || quantos <= 0 || posicao % bytesPorSetor != 0 || quantos % bytesPorSetor != 0
            || posicao + quantos > bytes)
            throw new InvalidOperationException($"Leitura fora do disco ou desalinhada: {posicao} + {quantos}.");
        Leituras.Add((posicao, quantos));
        AoLer?.Invoke(posicao);

        var comportamento = Proximo(posicao);
        switch (comportamento)
        {
            case null:
                ct.ThrowIfCancellationRequested();
                return;
            case Comportamento.Demora d:
                await Esperar(TimeSpan.FromSeconds(d.Segundos), ct).ConfigureAwait(false);
                return;
            case Comportamento.Erro:
                throw new ErroDeLeitura("Superficie", 23, "Erro de dados (CRC).");
            case Comportamento.Sumiu:
                throw new DiscoSumiu("Superficie", 1167, "O disco foi desconectado.");
            case Comportamento.NuncaResponde:
                await Esperar(null, ct).ConfigureAwait(false);
                return;
            case Comportamento.NuncaRespondeNemAoCancelamento:
                await new TaskCompletionSource().Task.ConfigureAwait(false);
                return;
        }
    }

    /// <summary>
    /// Espera o tempo do relogio falso (nulo = para sempre) ou o cancelamento. Feito com TaskCompletionSource porque
    /// Task.Delay cancelado continua em outra thread e o teste deixaria de ser deterministico.
    /// </summary>
    async Task Esperar(TimeSpan? tempo, CancellationToken ct)
    {
        var fim = new TaskCompletionSource();
        using var temporizador = tempo is { } t
            ? relogio.CreateTimer(_ => fim.TrySetResult(), null, t, Timeout.InfiniteTimeSpan)
            : null;
        using var registro = ct.Register(() => fim.TrySetCanceled(ct));
        await fim.Task.ConfigureAwait(false);
    }

    Comportamento? Proximo(long posicao)
    {
        if (!_comportamentos.TryGetValue(posicao, out var sequencia)) return null;
        int vez = _vezes.GetValueOrDefault(posicao);
        _vezes[posicao] = vez + 1;
        return sequencia[Math.Min(vez, sequencia.Length - 1)];
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>Termometro que devolve as leituras em ordem (a ultima se repete); os indices em Falhas lancam.</summary>
public sealed class TermometroFalso(params int?[] leituras) : ITermometro
{
    public int Leituras { get; private set; }
    public HashSet<int> Falhas { get; } = [];

    public int? LerTemperatura()
    {
        int vez = Leituras++;
        if (Falhas.Contains(vez)) throw new ErroDeLeitura("Temperatura", 31, "O dispositivo nao respondeu.");
        return leituras[Math.Min(vez, leituras.Length - 1)];
    }
}

/// <summary>IProgress sincrono, para guardar o andamento junto com a hora do relogio falso.</summary>
public sealed class AndamentoGuardado(RelogioFalso relogio) : IProgress<AndamentoDaSuperficie>
{
    public List<(TimeSpan Quando, AndamentoDaSuperficie Andamento)> Relatos { get; } = [];
    public void Report(AndamentoDaSuperficie value) => Relatos.Add((relogio.Decorrido, value));
}
