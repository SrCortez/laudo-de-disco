using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Avaliacao;

/// <summary>
/// Em que pe esta uma avaliacao completa no diario. <see cref="EmAndamento"/> so existe enquanto ela roda: achado na
/// abertura do programa, quer dizer que o computador desligou ou o programa foi fechado a forca, e vira
/// <see cref="Interrompida"/>.
/// </summary>
public enum EstadoDoRegistro { EmAndamento, Concluida, ConcluidaEmParte, Cancelada, Interrompida, Erro }

/// <summary>
/// Uma avaliacao completa no diario. Nao guarda o numero de serie: o disco e reconhecido depois pela
/// <paramref name="Impressao"/> (<see cref="DiarioDeAvaliacoes.Impressao"/>).
/// </summary>
/// <param name="Formato">A versao deste arquivo (<see cref="DiarioDeAvaliacoes.FormatoAtual"/>).</param>
/// <param name="AtualizadaEm">A ultima vez que o registro foi gravado: numa avaliacao interrompida, a hora em que ela ainda rodava.</param>
/// <param name="TerminadaEm">Quando a avaliacao terminou; nulo enquanto roda e na interrompida.</param>
/// <param name="Passo">O ultimo passo que a avaliacao relatou.</param>
/// <param name="PercentualDaSuperficie">Quanto da superficie ja tinha sido lido; nulo quando a leitura dela nao comecou.</param>
/// <param name="Veredito">O veredito do laudo feito com a avaliacao; nulo quando nao houve laudo.</param>
/// <param name="ArquivoDaLeitura">So o nome (sem pasta) do arquivo da leitura guardada com a avaliacao; nulo quando nao foi guardada.</param>
/// <param name="Versao">A versao do programa que gravou.</param>
public sealed record RegistroDeAvaliacao(
    int Formato, DateTimeOffset IniciadaEm, DateTimeOffset AtualizadaEm, DateTimeOffset? TerminadaEm,
    EstadoDoRegistro Estado, string Modelo, long TamanhoEmBytes, string Impressao, PassoDaAvaliacao Passo,
    int? PercentualDaSuperficie, Veredito? Veredito, string? ArquivoDaLeitura, string Versao);

/// <summary>
/// O diario das avaliacoes completas: um arquivo JSON por avaliacao (avaliacao-AAAAMMDD-HHMMSS.json) numa pasta. Serve
/// para o programa dizer, ao abrir, que a ultima avaliacao nao terminou e onde parou, e para a tela de historico.
/// Cada gravacao passa por um temporario na mesma pasta antes de ir para o lugar. A leitura ignora arquivo estragado ou
/// de um formato que este programa nao conhece. Nunca toca o disco analisado: so grava na pasta dada (quem chama decide
/// se a pasta pode ser usada).
/// </summary>
public sealed class DiarioDeAvaliacoes(string pasta)
{
    public const int FormatoAtual = 1;

    const string Prefixo = "avaliacao-";

    /// <summary>Nomes tentados no mesmo segundo antes de desistir (-2, -3...).</summary>
    const int Tentativas = 10_000;

    /// <summary>Um registro tem poucas centenas de bytes: arquivo maior que isto nao e do diario.</summary>
    const long MaiorRegistro = 64 * 1024;

    static readonly JsonSerializerOptions Opcoes = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    public string Pasta => pasta;

    /// <summary>
    /// Como o diario reconhece um disco sem guardar o numero de serie: os 12 primeiros digitos hexadecimais do SHA-256
    /// da serie (sem os espacos em volta). Vazio quando nao ha serie.
    /// </summary>
    public static string Impressao(string? serie)
    {
        var limpa = (serie ?? "").Trim(' ', '\0');
        return limpa.Length == 0 ? "" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(limpa)))[..12];
    }

    /// <summary>
    /// Cria a pasta e reserva o primeiro nome livre para a hora dada; devolve so o nome do arquivo. Lanca a excecao do
    /// Windows quando a pasta nao pode ser criada ou o arquivo nao pode ser reservado.
    /// </summary>
    public string Reservar(DateTimeOffset horaLocal)
    {
        Directory.CreateDirectory(pasta);
        var nome = Prefixo + horaLocal.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        for (var n = 1; n <= Tentativas; n++)
        {
            var arquivo = n == 1 ? nome + ".json" : $"{nome}-{n}.json";
            var caminho = Path.Combine(pasta, arquivo);
            try
            {
                using (new FileStream(caminho, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
                return arquivo;
            }
            catch (IOException) when (File.Exists(caminho) || Directory.Exists(caminho))
            {
                // Nome ja usado: o proximo.
            }
        }
        throw new IOException(Texto.De(nameof(Chaves.Captura_SemNomeLivre), pasta));
    }

    /// <summary>
    /// Grava o registro no arquivo reservado, por um temporario novo na mesma pasta. Devolve o erro em vez de lancar: a
    /// avaliacao nao pode parar porque o diario nao foi gravado.
    /// </summary>
    public Exception? Gravar(string arquivo, RegistroDeAvaliacao registro)
    {
        var caminho = Path.Combine(pasta, Path.GetFileName(arquivo));
        var temporario = $"{caminho}.{Guid.NewGuid():N}.gravando";
        try
        {
            using (var fluxo = new FileStream(temporario, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var escritor = new StreamWriter(fluxo, new UTF8Encoding(false)))
                escritor.Write(JsonSerializer.Serialize(registro, Opcoes));
            File.Move(temporario, caminho, overwrite: true);
            return null;
        }
        catch (Exception ex)
        {
            try { File.Delete(temporario); } catch (Exception) { /* quem chamou avisa o erro original */ }
            return ex;
        }
    }

    /// <summary>
    /// As avaliacoes do diario, da mais recente para a mais antiga. Nunca lanca: pasta que nao existe ou nao abre da
    /// lista vazia, e arquivo estragado, vazio ou de formato desconhecido fica de fora.
    /// </summary>
    public IReadOnlyList<RegistroDeAvaliacao> Listar() => Guardados().Select(g => g.Registro).ToList();

    /// <summary>
    /// Chamado quando o programa abre (ele so tem uma janela por vez): todo registro ainda "em andamento" e de uma
    /// avaliacao que nao terminou, e passa a "interrompida", com o passo, o percentual e a hora da ultima gravacao.
    /// Devolve as interrompidas, da mais recente para a mais antiga. Nunca lanca; a falha ao regravar vai para
    /// <paramref name="aoFalhar"/> e o registro e devolvido do mesmo jeito.
    /// </summary>
    public IReadOnlyList<RegistroDeAvaliacao> FecharInterrompidas(Action<Exception>? aoFalhar = null)
    {
        var interrompidas = new List<RegistroDeAvaliacao>();
        foreach (var (arquivo, registro) in Guardados())
        {
            if (registro.Estado != EstadoDoRegistro.EmAndamento) continue;
            var interrompida = registro with { Estado = EstadoDoRegistro.Interrompida };
            if (Gravar(arquivo, interrompida) is { } falha) aoFalhar?.Invoke(falha);
            interrompidas.Add(interrompida);
        }
        return interrompidas;
    }

    List<(string Arquivo, RegistroDeAvaliacao Registro)> Guardados()
    {
        var lista = new List<(string Arquivo, RegistroDeAvaliacao Registro)>();
        string[] arquivos;
        try
        {
            if (!Directory.Exists(pasta)) return lista;
            arquivos = Directory.GetFiles(pasta, Prefixo + "*.json");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return lista;
        }
        foreach (var caminho in arquivos)
        {
            if (Ler(caminho) is { } registro) lista.Add((Path.GetFileName(caminho), registro));
        }
        // Mesma hora de inicio (duas no mesmo segundo): a ordem do nome do arquivo desempata, sempre igual.
        return lista
            .OrderByDescending(g => g.Registro.IniciadaEm)
            .ThenByDescending(g => g.Arquivo, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>O registro do arquivo; nulo quando ele nao e um registro que este programa entende.</summary>
    static RegistroDeAvaliacao? Ler(string caminho)
    {
        try
        {
            if (!caminho.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return null;
            if (new FileInfo(caminho).Length is 0 or > MaiorRegistro) return null;
            var registro = JsonSerializer.Deserialize<RegistroDeAvaliacao>(File.ReadAllText(caminho), Opcoes);
            if (registro is null || registro.Formato != FormatoAtual) return null;
            if (!Enum.IsDefined(registro.Estado) || !Enum.IsDefined(registro.Passo)) return null;
            if (registro.Veredito is { } veredito && !Enum.IsDefined(veredito)) return null;
            return registro with
            {
                Modelo = registro.Modelo ?? "", Impressao = registro.Impressao ?? "", Versao = registro.Versao ?? "",
                // So o nome: um caminho escrito a mao no arquivo nunca vira caminho na tela.
                ArquivoDaLeitura = string.IsNullOrWhiteSpace(registro.ArquivoDaLeitura) ? null : Path.GetFileName(registro.ArquivoDaLeitura),
            };
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }
}

/// <summary>
/// Anota uma avaliacao completa no diario enquanto ela roda: o registro nasce quando a avaliacao passa da leitura de
/// antes (avaliacao recusada nao deixa registro), e regravado a cada troca de passo e, durante a superficie, no maximo
/// uma vez a cada <see cref="IntervaloNaSuperficie"/>, e fechado com o estado final. Se o computador desligar sem
/// aviso, sobra o registro "em andamento" com o ultimo percentual e a hora.
/// <para>As gravacoes saem da linha de quem relata, uma depois da outra: gravar o diario nunca atrasa nem derruba a
/// avaliacao. A primeira falha vai para <c>aoFalhar</c>; as seguintes da mesma avaliacao ficam caladas.</para>
/// </summary>
public sealed class AnotadorDaAvaliacao
{
    public static readonly TimeSpan IntervaloNaSuperficie = TimeSpan.FromSeconds(30);

    readonly DiarioDeAvaliacoes _diario;
    readonly TimeProvider _relogio;
    readonly Action<Exception>? _aoFalhar;
    readonly Lock _trava = new();
    RegistroDeAvaliacao _registro;
    Task _fila = Task.CompletedTask;
    DateTimeOffset _ultimaGravacao;
    bool _comecou;
    bool _fechou;

    // So a fila de gravacao mexe nestes dois (uma gravacao por vez).
    string? _arquivo;
    bool _avisou;

    /// <param name="serie">O numero de serie do disco: so vira a impressao, em memoria; nao vai para o arquivo.</param>
    public AnotadorDaAvaliacao(DiarioDeAvaliacoes diario, TimeProvider relogio, string modelo, long tamanhoEmBytes,
        string? serie, Action<Exception>? aoFalhar = null)
    {
        _diario = diario;
        _relogio = relogio;
        _aoFalhar = aoFalhar;
        var agora = relogio.GetUtcNow();
        _registro = new RegistroDeAvaliacao(DiarioDeAvaliacoes.FormatoAtual, agora, agora, null, EstadoDoRegistro.EmAndamento,
            modelo, tamanhoEmBytes, DiarioDeAvaliacoes.Impressao(serie), PassoDaAvaliacao.LeituraDeAntes, null, null, null,
            Captura.VersaoDoPrograma());
    }

    /// <summary>A avaliacao passou da leitura de antes (ou foi fechada): ha registro dela no diario.</summary>
    public bool Comecou
    {
        get { lock (_trava) return _comecou; }
    }

    /// <summary>Termina quando tudo o que foi anotado ate agora esta gravado (ou falhou). Nunca falha.</summary>
    public Task Pendentes
    {
        get { lock (_trava) return _fila; }
    }

    /// <summary>Um relato do andamento. Barato: so decide se e hora de gravar; a gravacao acontece fora desta linha.</summary>
    public void Anotar(AndamentoDaAvaliacao andamento)
    {
        lock (_trava)
        {
            if (_fechou) return;
            // A leitura de antes ainda pode recusar o disco: so depois dela a avaliacao comecou.
            if (!_comecou && andamento.Passo == PassoDaAvaliacao.LeituraDeAntes) return;
            var agora = _relogio.GetUtcNow();
            var trocouDePasso = !_comecou || andamento.Passo != _registro.Passo;
            var percentual = andamento.Superficie is { BytesDoDisco: > 0 } s
                ? (int)(s.BytesLidos * 100 / s.BytesDoDisco)
                : _registro.PercentualDaSuperficie;
            _registro = _registro with { Passo = andamento.Passo, PercentualDaSuperficie = percentual };
            var naHora = andamento.Passo == PassoDaAvaliacao.Superficie && andamento.Superficie is not null
                && (agora - _ultimaGravacao >= IntervaloNaSuperficie || agora < _ultimaGravacao);
            if (!trocouDePasso && !naHora) return;
            _comecou = true;
            Enfileirar(agora);
        }
    }

    /// <summary>
    /// Fecha o registro com o estado final. Vale mesmo sem nenhum relato antes (o registro nasce fechado).
    /// <paramref name="percentualDaSuperficie"/> nulo mantem o ultimo percentual visto. A tarefa termina com o registro
    /// gravado (ou a falha avisada); nunca falha.
    /// </summary>
    public Task FecharAsync(EstadoDoRegistro estado, int? percentualDaSuperficie, Veredito? veredito, string? arquivoDaLeitura)
    {
        lock (_trava)
        {
            if (_fechou) return _fila;
            _fechou = _comecou = true;
            var agora = _relogio.GetUtcNow();
            _registro = _registro with
            {
                Estado = estado, TerminadaEm = agora, Veredito = veredito,
                PercentualDaSuperficie = percentualDaSuperficie ?? _registro.PercentualDaSuperficie,
                ArquivoDaLeitura = string.IsNullOrWhiteSpace(arquivoDaLeitura) ? null : Path.GetFileName(arquivoDaLeitura),
            };
            return Enfileirar(agora);
        }
    }

    /// <summary>Chamado com a trava: poe na fila a gravacao do registro como esta agora.</summary>
    Task Enfileirar(DateTimeOffset agora)
    {
        _ultimaGravacao = agora;
        var registro = _registro = _registro with { AtualizadaEm = agora };
        return _fila = _fila.ContinueWith(_ => Gravar(registro), CancellationToken.None,
            TaskContinuationOptions.None, TaskScheduler.Default);
    }

    void Gravar(RegistroDeAvaliacao registro)
    {
        try
        {
            _arquivo ??= _diario.Reservar(TimeZoneInfo.ConvertTime(registro.IniciadaEm, _relogio.LocalTimeZone));
            if (_diario.Gravar(_arquivo, registro) is { } falha) Avisar(falha);
        }
        catch (Exception ex)
        {
            Avisar(ex);
        }
    }

    void Avisar(Exception falha)
    {
        if (_avisou) return;
        _avisou = true;
        try { _aoFalhar?.Invoke(falha); } catch (Exception) { /* avisar nao pode derrubar a avaliacao */ }
    }
}
