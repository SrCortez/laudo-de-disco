using System.Windows.Threading;
using LaudoDisco.App.Errors;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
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
/// <para>Tambem anota a avaliacao no diario (<see cref="DiarioDeAvaliacoes"/>, em Documentos\LaudoDisco\historico): ao
/// comecar, a cada passo, de 30 em 30 segundos na superficie e no fim, com o estado final. Avaliacao recusada nao deixa
/// registro. Se a pasta do diario fica no disco avaliado e ele nao e o disco do Windows, o diario nao e gravado (a
/// mesma regra do Salvar leitura). Falha ao gravar o diario vai para o registro de erros e nao muda a avaliacao.</para>
/// </summary>
public sealed class ServicoDeAvaliacao : IServicoDeAvaliacao
{
    private const string NomeDoPrograma = "laudo-de-disco";

    private readonly Func<IRodadaDeAvaliacao> _criar;
    private readonly IManterAcordado _acordado;
    private readonly TimeProvider _relogio;
    private readonly string? _pasta;
    private readonly DiarioDeAvaliacoes? _diario;
    private readonly Func<string, IReadOnlyList<int>>? _discosDoCaminho;
    private readonly Lock _trava = new();
    private IRodadaDeAvaliacao? _atual;
    private bool _pausaPedida;

    /// <summary>Quanto o fim da avaliacao espera o diario gravar o estado final (um disco que nao responde nao prende o resultado).</summary>
    private static readonly TimeSpan EsperaDoDiario = TimeSpan.FromSeconds(10);

    public ServicoDeAvaliacao() : this(CriarDeVerdade, new ManterAcordado(), TimeProvider.System, ServicoDeLeitura.PastaPadrao(),
        new DiarioDeAvaliacoes(PastaDoHistorico()), LaudoDisco.Leitura.DiscosDoCaminho.De) { }

    /// <param name="pasta">Onde guardar a avaliacao feita; nulo para nao guardar.</param>
    /// <param name="diario">O diario das avaliacoes; nulo para nao anotar.</param>
    /// <param name="discosDoCaminho">
    /// Em que discos fisicos fica uma pasta (lista vazia quando nao da para saber), para nao gravar o diario no disco
    /// avaliado; nulo para nao conferir.
    /// </param>
    internal ServicoDeAvaliacao(Func<IRodadaDeAvaliacao> criar, IManterAcordado acordado, TimeProvider relogio, string? pasta,
        DiarioDeAvaliacoes? diario = null, Func<string, IReadOnlyList<int>>? discosDoCaminho = null)
    {
        _criar = criar;
        _acordado = acordado;
        _relogio = relogio;
        _pasta = pasta;
        _diario = diario;
        _discosDoCaminho = discosDoCaminho;
    }

    /// <summary>A pasta do diario das avaliacoes: Documentos\LaudoDisco\historico, irma da pasta das leituras.</summary>
    public static string PastaDoHistorico() =>
        Path.Combine(Path.GetDirectoryName(ServicoDeLeitura.PastaPadrao())!, "historico");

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
        _arquivoDaUltima = null;
        // Como a leitura: o andamento volta para a thread da tela; fora do WPF (testes) sai direto.
        var tela = SynchronizationContext.Current as DispatcherSynchronizationContext;
        IProgress<AndamentoDaAvaliacao> aviso = tela is null ? andamento : new NaTela(tela, andamento);
        return Task.Run(() => RodarAsync(disco, aviso, ct), CancellationToken.None);
    }

    /// <summary>Gravado na linha da avaliacao e lido na tela depois do await (que garante a ordem).</summary>
    private volatile bool _ultimaFoiGuardada = true;

    public bool UltimaFoiGuardada => _ultimaFoiGuardada;

    /// <summary>Gravado e lido como <see cref="_ultimaFoiGuardada"/>.</summary>
    private volatile string? _arquivoDaUltima;

    public string? ArquivoDaUltima => _arquivoDaUltima;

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
        var anotador = CriarAnotador(disco);
        if (anotador is not null) andamento = new ComDiario(anotador, andamento);
        var rodada = _criar();
        lock (_trava)
        {
            _atual = rodada;
            if (_pausaPedida) rodada.Pausar();   // pausa pedida antes de a rodada existir
        }
        try
        {
            var feita = await rodada.RodarAsync(disco, andamento, ct).ConfigureAwait(false);
            if (feita.Recusa == RecusaDaAvaliacao.Nenhuma && feita.Disco is { Avaliacao: { } avaliacao } depois)
            {
                _ultimaFoiGuardada = Guardar(depois, out var arquivo);
                _arquivoDaUltima = arquivo;
                if (anotador is not null)
                {
                    var estado = EstadoFinal(avaliacao, ct.IsCancellationRequested);
                    await FecharAsync(anotador, estado, avaliacao.Superficie?.PercentualLido,
                        estado == EstadoDoRegistro.Concluida ? VereditoDe(depois) : null, arquivo).ConfigureAwait(false);
                }
            }
            return feita;
        }
        catch (Exception) when (anotador is { Comecou: true })
        {
            // A avaliacao ja tinha comecado (antes disso, o disco so foi recusado ou nem foi achado: sem registro).
            await FecharAsync(anotador, ct.IsCancellationRequested ? EstadoDoRegistro.Cancelada : EstadoDoRegistro.Erro, null, null, null)
                .ConfigureAwait(false);
            throw;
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
    /// O anotador do diario para esta avaliacao; nulo quando nao ha diario ou quando ele ficaria no proprio disco
    /// avaliado. Nunca lanca: sem anotador a avaliacao roda do mesmo jeito.
    /// </summary>
    private AnotadorDaAvaliacao? CriarAnotador(DiscoCapturado disco)
    {
        if (_diario is null) return null;
        try
        {
            if (DiarioNoDiscoAvaliado(_diario.Pasta, disco.Windows.Indice)) return null;
            var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);
            // Sem identidade, o modelo e o nome que o Windows guarda, e alguns adaptadores poem a serie nele.
            var modelo = SerieEscondida.Em(leitura.Modelo ?? "", disco.Windows.Serie);
            var serie = SituacaoDoAparelhoExt.Identidade(disco)?.Serie is { } daIdentidade && !string.IsNullOrWhiteSpace(daIdentidade)
                ? daIdentidade
                : disco.Windows.Serie;
            return new AnotadorDaAvaliacao(_diario, _relogio, modelo, (long)Math.Min(leitura.Bytes, long.MaxValue), serie,
                falha => ErrorReporter.Record(falha, Strings.Historico_NaoGravou));
        }
        catch (Exception ex)
        {
            ErrorReporter.Record(ex, Strings.Historico_NaoGravou);
            return null;
        }
    }

    /// <summary>
    /// A pasta do diario fica no disco que vai ser avaliado, e ele nao e o disco do Windows (nesse o Windows ja grava o
    /// tempo todo, e e o caso de quem avalia o disco do proprio computador). Quando nao da para saber, falso: grava.
    /// </summary>
    private bool DiarioNoDiscoAvaliado(string pasta, int indice)
    {
        if (_discosDoCaminho is null) return false;
        try
        {
            if (!_discosDoCaminho(pasta).Contains(indice)) return false;
            return !_discosDoCaminho(Environment.SystemDirectory).Contains(indice);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Como a avaliacao feita entra no diario: concluida com a superficie lida por inteiro; cancelada quando o usuario
    /// cancelou (na superficie ou antes dela); concluida em parte nos outros casos.
    /// </summary>
    internal static EstadoDoRegistro EstadoFinal(ResultadoDaAvaliacao avaliacao, bool cancelada) =>
        avaliacao.Superficie is { Completa: true } ? EstadoDoRegistro.Concluida
        : avaliacao.Superficie is { Fim: FimDaSuperficie.Cancelada } || (avaliacao.Superficie is null && cancelada) ? EstadoDoRegistro.Cancelada
        : EstadoDoRegistro.ConcluidaEmParte;

    /// <summary>O veredito do laudo feito com a avaliacao, como a janela mostra; nulo quando nao da para julgar.</summary>
    private static Veredito? VereditoDe(DiscoCapturado depois)
    {
        try
        {
            return new Julgador(ArquivoDeRegras.Padrao()).Julgar(LeituraDeDisco.De(depois, OrigemDaLeitura.Direta), depois.Avaliacao).Veredito;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Fecha o registro do diario e espera a gravacao, mas so ate <see cref="EsperaDoDiario"/>. Nunca lanca.</summary>
    private static async Task FecharAsync(AnotadorDaAvaliacao anotador, EstadoDoRegistro estado, int? percentual, Veredito? veredito,
        string? arquivo)
    {
        try
        {
            await anotador.FecharAsync(estado, percentual, veredito, arquivo).WaitAsync(EsperaDoDiario).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Passou do prazo: a gravacao termina sozinha, sem ninguem esperando.
        }
    }

    /// <summary>
    /// Guarda a avaliacao num arquivo novo. Falso quando nao deu (a falha vai para o registro e a janela avisa); a
    /// avaliacao vale do mesmo jeito. Sem pasta (testes) nao ha o que guardar: verdadeiro.
    /// </summary>
    /// <param name="caminho">O arquivo gravado; nulo quando nada foi guardado.</param>
    private bool Guardar(DiscoCapturado depois, out string? caminho)
    {
        caminho = null;
        if (_pasta is null) return true;
        try
        {
            var arquivo = ArquivoDeCaptura.Reservar(_pasta, _relogio.GetLocalNow());
            if (arquivo.Gravar(Captura.Nova(NomeDoPrograma, _relogio.GetUtcNow(), [depois])) is not { } falha)
            {
                caminho = arquivo.Caminho;
                return true;
            }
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

    /// <summary>O andamento passa pelo diario antes de seguir para a tela; o diario nunca derruba o relato.</summary>
    private sealed class ComDiario(AnotadorDaAvaliacao anotador, IProgress<AndamentoDaAvaliacao> destino) : IProgress<AndamentoDaAvaliacao>
    {
        public void Report(AndamentoDaAvaliacao value)
        {
            try { anotador.Anotar(value); } catch (Exception) { /* o diario e o melhor possivel */ }
            destino.Report(value);
        }
    }

    private sealed class NaTela(DispatcherSynchronizationContext tela, IProgress<AndamentoDaAvaliacao> destino) : IProgress<AndamentoDaAvaliacao>
    {
        public void Report(AndamentoDaAvaliacao value) => tela.Post(_ => destino.Report(value), null);
    }
}
