using System.Windows.Threading;
using LaudoDisco.App.Errors;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Leitura;

namespace LaudoDisco.App.Services;

/// <summary>Uma rodada da avaliacao completa (os testes trocam por uma falsa).</summary>
internal interface IRodadaDeAvaliacao
{
    Task<AvaliacaoFeita> RodarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct);
    void Pausar();
    void Continuar();
}

/// <summary>A rodada de verdade: a <see cref="AvaliacaoCompleta"/> do Core, sempre com o autoteste (a janela nao pula passo).</summary>
internal sealed class RodadaCompleta(AvaliacaoCompleta avaliacao) : IRodadaDeAvaliacao
{
    public Task<AvaliacaoFeita> RodarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct) =>
        avaliacao.RodarAsync(disco, soSuperficie: false, andamento, ct);

    public void Pausar() => avaliacao.Pausar();
    public void Continuar() => avaliacao.Continuar();
}

/// <summary>
/// A avaliacao de verdade: roda fora da tela, com o computador seguro acordado do comeco ao fim (desfeito em qualquer
/// caminho, inclusive erro), e guarda a leitura de depois, com a avaliacao, num arquivo novo em
/// Documentos\LaudoDisco\capturas (o mesmo <see cref="ArquivoDeCaptura"/> da leitura: nunca sobrescreve outro arquivo).
/// Cada avaliacao usa uma <see cref="AvaliacaoCompleta"/> nova: a pausa pedida numa rodada nao passa para a seguinte.
/// Nunca escreve no disco analisado.
/// </summary>
public sealed class ServicoDeAvaliacao : IServicoDeAvaliacao
{
    private const string NomeDoPrograma = "laudo-de-disco";

    private readonly Func<IRodadaDeAvaliacao> _criar;
    private readonly IManterAcordado _acordado;
    private readonly TimeProvider _relogio;
    private readonly string? _pasta;
    private readonly Lock _trava = new();
    private IRodadaDeAvaliacao? _atual;
    private bool _pausaPedida;

    public ServicoDeAvaliacao() : this(CriarDeVerdade, new ManterAcordado(), TimeProvider.System, ServicoDeLeitura.PastaPadrao()) { }

    /// <param name="pasta">Onde guardar a avaliacao feita; nulo para nao guardar.</param>
    internal ServicoDeAvaliacao(Func<IRodadaDeAvaliacao> criar, IManterAcordado acordado, TimeProvider relogio, string? pasta)
    {
        _criar = criar;
        _acordado = acordado;
        _relogio = relogio;
        _pasta = pasta;
    }

    private static IRodadaDeAvaliacao CriarDeVerdade()
    {
        var canais = new FabricaDeCanais();
        var relogio = TimeProvider.System;
        return new RodadaCompleta(new AvaliacaoCompleta(canais, new FabricaDeFontes(), new LeitorDeDiscos(canais, relogio), relogio,
            new OpcoesDeSuperficie()));
    }

    public Task<AvaliacaoFeita> AvaliarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct)
    {
        lock (_trava) _pausaPedida = false;
        _ultimaFoiGuardada = true;   // recusa e erro nao gravam nada, e nada falhou ao gravar
        // Como a leitura: o andamento volta para a thread da tela; fora do WPF (testes) sai direto.
        var tela = SynchronizationContext.Current as DispatcherSynchronizationContext;
        IProgress<AndamentoDaAvaliacao> aviso = tela is null ? andamento : new NaTela(tela, andamento);
        return Task.Run(() => RodarAsync(disco, aviso, ct), CancellationToken.None);
    }

    /// <summary>Gravado na linha da avaliacao e lido na tela depois do await (que garante a ordem).</summary>
    private volatile bool _ultimaFoiGuardada = true;

    public bool UltimaFoiGuardada => _ultimaFoiGuardada;

    public void Pausar()
    {
        lock (_trava)
        {
            _pausaPedida = true;
            _atual?.Pausar();
        }
    }

    public void Continuar()
    {
        lock (_trava)
        {
            _pausaPedida = false;
            _atual?.Continuar();
        }
    }

    private async Task<AvaliacaoFeita> RodarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct)
    {
        using var acordado = _acordado.Segurar();
        var rodada = _criar();
        lock (_trava)
        {
            _atual = rodada;
            if (_pausaPedida) rodada.Pausar();   // pausa pedida antes de a rodada existir
        }
        try
        {
            var feita = await rodada.RodarAsync(disco, andamento, ct).ConfigureAwait(false);
            if (feita.Recusa == RecusaDaAvaliacao.Nenhuma && feita.Disco is { Avaliacao: not null } depois)
                _ultimaFoiGuardada = Guardar(depois);
            return feita;
        }
        finally
        {
            lock (_trava)
            {
                if (ReferenceEquals(_atual, rodada)) _atual = null;
            }
        }
    }

    /// <summary>
    /// Guarda a avaliacao num arquivo novo. Falso quando nao deu (a falha vai para o registro e a janela avisa); a
    /// avaliacao vale do mesmo jeito. Sem pasta (testes) nao ha o que guardar: verdadeiro.
    /// </summary>
    private bool Guardar(DiscoCapturado depois)
    {
        if (_pasta is null) return true;
        try
        {
            var arquivo = ArquivoDeCaptura.Reservar(_pasta, _relogio.GetLocalNow());
            if (arquivo.Gravar(Captura.Nova(NomeDoPrograma, _relogio.GetUtcNow(), [depois])) is not { } falha) return true;
            arquivo.DescartarSeVazio();
            ErrorReporter.Record(falha, Strings.Avaliacao_NaoGuardouArquivo);
            return false;
        }
        catch (Exception ex)
        {
            ErrorReporter.Record(ex, Strings.Avaliacao_NaoGuardouArquivo);
            return false;
        }
    }

    private sealed class NaTela(DispatcherSynchronizationContext tela, IProgress<AndamentoDaAvaliacao> destino) : IProgress<AndamentoDaAvaliacao>
    {
        public void Report(AndamentoDaAvaliacao value) => tela.Post(_ => destino.Report(value), null);
    }
}
