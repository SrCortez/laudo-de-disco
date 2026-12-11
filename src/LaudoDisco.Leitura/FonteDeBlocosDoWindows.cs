using System.Buffers;
using System.ComponentModel;
using System.Runtime.InteropServices;
using LaudoDisco.Core;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using Microsoft.Win32.SafeHandles;

namespace LaudoDisco.Leitura;

/// <summary>
/// Os blocos de um disco do Windows para o teste de superficie, somente leitura: o disco e aberto por
/// <see cref="Nativo.AbrirSoParaLeitura"/> (so GENERIC_READ, sem cache, leitura assincrona) e cada bloco e lido por
/// <see cref="RandomAccess.ReadAsync(SafeFileHandle, Memory{byte}, long, CancellationToken)"/> num espaco de memoria
/// alinhado a 4096 bytes, como a leitura sem cache exige. O que foi lido e descartado: so importa se o disco leu.
/// </summary>
/// <remarks>
/// Hipotese medida na etapa 4: o RandomAccess usa E/S sobreposta com o identificador do disco e o
/// cancelamento volta na hora. Se nao usar, a troca prevista e ReadFile com OVERLAPPED e CancelIoEx.
/// </remarks>
public sealed class FonteDeBlocosDoWindows : IFonteDeBlocos
{
    /// <summary>Posicao e tamanho de cada leitura sao multiplos disto; serve aos discos de setor de 512 e de 4096.</summary>
    const int Setor = 4096;
    const int OperacaoAbortada = 995;   // ERROR_OPERATION_ABORTED
    const long MiB = 1024 * 1024;

    /// <summary>
    /// Codigos do Windows de "o aparelho nao esta mais la" (desconectado, desligado, removido): viram
    /// <see cref="DiscoSumiu"/>, nunca trecho que o disco nao conseguiu ler. ERROR_FILE_NOT_FOUND (2),
    /// ERROR_INVALID_HANDLE (6), ERROR_NOT_READY (21), ERROR_DEV_NOT_EXIST (55), ERROR_NO_SUCH_DEVICE (433) e
    /// ERROR_DEVICE_NOT_CONNECTED (1167).
    /// </summary>
    static readonly HashSet<int> CodigosDeDiscoQueSumiu = [2, 6, 21, 55, 433, 1167];

    readonly SafeFileHandle _disco;
    readonly Lock _trava = new();
    MemoriaAlinhada? _memoria;
    Task<int>? _emAndamento;
    bool _fechada;

    /// <summary>Sobre um identificador ja aberto para leitura assincrona (os testes usam um arquivo comum).</summary>
    internal FonteDeBlocosDoWindows(SafeFileHandle disco, long bytes)
    {
        _disco = disco;
        Bytes = bytes;
    }

    public long Bytes { get; }

    public int BytesPorSetor => Setor;

    /// <summary>
    /// Abre o disco <paramref name="indice"/>. O tamanho e perguntado por um identificador separado, sem leitura
    /// assincrona (DeviceIoControl sem OVERLAPPED num identificador sobreposto nao e garantido), tambem so de leitura.
    /// </summary>
    public static FonteDeBlocosDoWindows Abrir(int indice)
    {
        ulong? tamanho;
        using (var consulta = Nativo.TentarAbrir(indice, Nativo.GenericRead, out var codigo)
            ?? throw new ErroDeLeitura(Nativo.EtapaSuperficie, codigo, Avisos.NaoAbriuParaASuperficie(indice, codigo)))
        {
            tamanho = Nativo.LerTamanho(consulta);
        }
        if (tamanho is not { } t || t == 0 || t > long.MaxValue)
            throw new ErroDeLeitura(Nativo.EtapaSuperficie, 0, TextoCodificado.De(nameof(Chaves.Superficie_SemTamanho), indice));
        return new FonteDeBlocosDoWindows(Nativo.AbrirSoParaLeitura(indice), (long)t);
    }

    /// <inheritdoc/>
    public ValueTask LerAsync(long posicao, int quantos, CancellationToken ct)
    {
        if (ct.IsCancellationRequested) return ValueTask.FromCanceled(ct);
        if (posicao < 0 || quantos <= 0 || posicao % Setor != 0 || quantos % Setor != 0 || posicao > Bytes - quantos)
            return ValueTask.FromException(new ErroDeLeitura(Nativo.EtapaSuperficie, 0,
                TextoCodificado.De(nameof(Chaves.Superficie_ForaDoDisco), posicao, quantos)));
        return new ValueTask(LerDeVerdadeAsync(posicao, quantos, ct));
    }

    async Task LerDeVerdadeAsync(long posicao, int quantos, CancellationToken ct)
    {
        Task<int> leitura;
        try
        {
            lock (_trava)
            {
                ObjectDisposedException.ThrowIf(_fechada, this);
                if (_emAndamento is { IsCompleted: false })
                    throw new InvalidOperationException("So uma leitura de bloco por vez: a anterior ainda nao voltou.");
                if (_memoria is null || _memoria.Tamanho < quantos)
                {
                    _memoria?.Liberar();   // nenhuma leitura pendente usa a antiga (conferido acima)
                    _memoria = new MemoriaAlinhada(quantos);
                }
                // Dentro da trava: fechar a fonte agora espera esta leitura ser registrada como pendente.
                leitura = RandomAccess.ReadAsync(_disco, _memoria.Memory[..quantos], posicao, ct).AsTask();
                _emAndamento = leitura;
            }
        }
        catch (Exception e) when (Falha(e, ct) is { } erro)
        {
            throw erro(posicao);
        }

        int lidos;
        try
        {
            lidos = await leitura.ConfigureAwait(false);
        }
        catch (Exception e) when (Falha(e, ct) is { } erro)
        {
            throw erro(posicao);
        }
        if (lidos != quantos)
            throw new ErroDeLeitura(Nativo.EtapaSuperficie, 0, Avisos.DadosAMenos(lidos, quantos), $"posicao={posicao}");
    }

    /// <summary>
    /// O que lancar no lugar da falha: cancelamento continua cancelamento (o motor separa "sem resposta" de "com
    /// erro" por isso); falha do Windows ou do disco vira <see cref="ErroDeLeitura"/>. Nulo: deixa passar como veio.
    /// </summary>
    static Func<long, Exception>? Falha(Exception e, CancellationToken ct)
    {
        if (e is OperationCanceledException) return null;
        if (ct.IsCancellationRequested && e is IOException && Codigo(e) == OperacaoAbortada)
            return _ => new OperationCanceledException(ct);
        return e switch
        {
            ObjectDisposedException => p => new DiscoSumiu(Nativo.EtapaSuperficie, 0,
                TextoCodificado.De(nameof(Chaves.Superficie_Fechado), p / MiB), $"posicao={p}"),
            IOException or Win32Exception when CodigosDeDiscoQueSumiu.Contains(Codigo(e)) => p => new DiscoSumiu(
                Nativo.EtapaSuperficie, Codigo(e), NoTrecho(nameof(Chaves.Superficie_ParouDeResponder), p, Codigo(e)),
                $"posicao={p}; tipo={e.GetType().Name}"),
            IOException or Win32Exception or UnauthorizedAccessException => p => new ErroDeLeitura(
                Nativo.EtapaSuperficie, Codigo(e), NoTrecho(nameof(Chaves.Superficie_NaoConseguiuLer), p, Codigo(e)),
                $"posicao={p}; tipo={e.GetType().Name}"),
            _ => null,
        };
    }

    /// <summary>
    /// A frase do trecho (em MB) seguida da explicacao do codigo do Windows: duas frases inteiras do idioma atual. So vai
    /// para a mensagem da excecao, nunca para o arquivo de leitura.
    /// </summary>
    static string NoTrecho(string chave, long posicao, int codigo) =>
        Texto.De(chave, posicao / MiB) + " " + Avisos.ExplicarCodigo(codigo).Montar();

    /// <summary>A excecao que a leitura lanca no lugar de <paramref name="e"/> (a propria, quando passa como veio).</summary>
    internal static Exception Traduzir(Exception e, long posicao, CancellationToken ct) => Falha(e, ct)?.Invoke(posicao) ?? e;

    /// <summary>Codigo do Windows guardado na excecao (HRESULT 0x8007xxxx), ou 0.</summary>
    static int Codigo(Exception e) => e switch
    {
        Win32Exception w => w.NativeErrorCode,
        UnauthorizedAccessException => 5,
        _ when (e.HResult & 0xFFFF0000) == 0x80070000 => e.HResult & 0xFFFF,
        _ => 0,
    };

    /// <summary>
    /// Fecha o disco. Se uma leitura abandonada ainda estiver pendente, a memoria dela so e devolvida quando ela
    /// voltar (o Windows ainda pode escrever nela); se nunca voltar, fica reservada ate o programa fechar.
    /// </summary>
    public ValueTask DisposeAsync()
    {
        Task<int>? pendente;
        MemoriaAlinhada? memoria;
        lock (_trava)
        {
            if (_fechada) return ValueTask.CompletedTask;
            _fechada = true;
            pendente = _emAndamento;
            memoria = _memoria;
            _memoria = null;
        }
        _disco.Dispose();
        if (memoria is not null)
        {
            if (pendente is null || pendente.IsCompleted)
                memoria.Liberar();
            else
                _ = pendente.ContinueWith(static (_, m) => ((MemoriaAlinhada)m!).Liberar(), memoria,
                    CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        return ValueTask.CompletedTask;
    }

    /// <summary>Memoria fora do coletor, alinhada ao setor, para a leitura sem cache.</summary>
    sealed unsafe class MemoriaAlinhada : MemoryManager<byte>
    {
        readonly void* _ponteiro;
        int _liberada;

        public MemoriaAlinhada(int tamanho)
        {
            Tamanho = tamanho;
            _ponteiro = NativeMemory.AlignedAlloc((nuint)tamanho, Setor);
        }

        public int Tamanho { get; }

        public override Span<byte> GetSpan()
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberada) != 0, this);
            return new Span<byte>(_ponteiro, Tamanho);
        }

        public override MemoryHandle Pin(int elementIndex = 0)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberada) != 0, this);
            return new MemoryHandle((byte*)_ponteiro + elementIndex);
        }

        public override void Unpin() { }

        public void Liberar()
        {
            if (Interlocked.Exchange(ref _liberada, 1) == 0) NativeMemory.AlignedFree(_ponteiro);
        }

        protected override void Dispose(bool disposing) => Liberar();
    }
}
