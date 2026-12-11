using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Leitura;

/// <summary>Le todos os discos listados pela fabrica de canais. Falha em um disco ou em uma etapa nunca interrompe o resto.</summary>
/// <param name="conferir">Conferencia de coerencia dos blocos ATA; sem valor, <see cref="VerificadorDeCoerencia.Conferir"/>.</param>
public sealed class LeitorDeDiscos(IFabricaDeCanais fabrica, TimeProvider relogio,
    Func<DescritorWindows, byte[]?, byte[]?, byte[]?, Coerencia>? conferir = null)
{
    readonly Func<DescritorWindows, byte[]?, byte[]?, byte[]?, Coerencia> _conferir =
        conferir ?? VerificadorDeCoerencia.Conferir;

    const string EtapaEstadoGeral = "SmartEstadoGeral";
    const string EtapaNvmeIdentidade = "NvmeIdentidade";
    const string EtapaNvmeSaude = "NvmeSaude";

    /// <summary>Etapa dos erros que nao eram falha de leitura prevista (excecao inesperada de canal, fabrica ou conferencia).</summary>
    public const string EtapaInesperado = "Inesperado";

    /// <summary>Texto registrado quando o canal leu o disco mas o autodiagnostico geral ficou sem resposta (idioma atual).</summary>
    public static string EstadoGeralSemResposta => Texto.De(nameof(Chaves.Leitor_EstadoGeralSemResposta));

    /// <param name="aoComecar">Chamado antes de ler cada disco.</param>
    /// <param name="aoTerminar">Chamado logo depois de cada disco, com o que foi lido dele.</param>
    public Captura LerTudo(string programa, Action<DescritorWindows>? aoComecar = null,
        Action<DiscoCapturado>? aoTerminar = null)
    {
        var lidoEm = relogio.GetUtcNow();
        var discos = new List<DiscoCapturado>();
        foreach (var windows in fabrica.Listar())
        {
            aoComecar?.Invoke(windows);
            var disco = LerDisco(windows);
            discos.Add(disco);
            aoTerminar?.Invoke(disco);
        }
        return Captura.Nova(programa, lidoEm, discos);
    }

    /// <summary>
    /// Le um disco so, do mesmo jeito que <see cref="LerTudo"/> le cada um: nunca lanca (falha vira disco sem leitura,
    /// com o erro registrado) e preenche <see cref="DiscoCapturado.DuracaoMs"/>.
    /// </summary>
    public DiscoCapturado LerDisco(DescritorWindows disco)
    {
        var inicio = relogio.GetTimestamp();
        DiscoCapturado lido;
        try
        {
            lido = LerCanais(disco);
        }
        catch (Exception ex)
        {
            lido = SemLeitura(disco, [Registrar(ex, null)]);
        }
        return lido with { DuracaoMs = (long)relogio.GetElapsedTime(inicio).TotalMilliseconds };
    }

    DiscoCapturado LerCanais(DescritorWindows windows)
    {
        var erros = new List<ErroRegistrado>();
        IReadOnlyList<ICanalDeDisco> canais;
        try
        {
            canais = fabrica.Abrir(windows);
        }
        catch (Exception ex)
        {
            erros.Add(Registrar(ex, null));
            return SemLeitura(windows, erros);
        }

        try
        {
            foreach (var canal in canais)
            {
                var disco = canal.EhNvme ? LerNvme(windows, canal, erros) : LerAta(windows, canal, erros);
                if (disco is not null) return disco;
            }
        }
        finally
        {
            foreach (var canal in canais)
            {
                try { canal.Dispose(); } catch { /* fechar nao pode derrubar a leitura */ }
            }
        }
        return SemLeitura(windows, erros);
    }

    DiscoCapturado? LerAta(DescritorWindows windows, ICanalDeDisco canal, List<ErroRegistrado> erros)
    {
        var identify = Tentar(canal, erros,
            () => Bloco(nameof(ComandoAta.Identificar), canal.LerBlocoAta(ComandoAta.Identificar), IdentidadeAta.Tamanho));
        if (identify is null) return null;   // este canal nao serve; o proximo, se houver, tenta de novo

        var valores = Tentar(canal, erros,
            () => Bloco(nameof(ComandoAta.SmartLerValores), canal.LerBlocoAta(ComandoAta.SmartLerValores), BlocoSmart.Tamanho));
        var limites = Tentar(canal, erros,
            () => Bloco(nameof(ComandoAta.SmartLerLimites), canal.LerBlocoAta(ComandoAta.SmartLerLimites), BlocoSmart.Tamanho));
        var leituraDoEstado = Tentar(canal, erros, canal.LerEstadoGeral);
        var estado = leituraDoEstado?.Estado ?? EstadoGeralSmart.Desconhecido;
        if (leituraDoEstado is { Estado: EstadoGeralSmart.Desconhecido })   // respondeu, mas sem a assinatura
            erros.Add(ErroRegistrado.De(EtapaEstadoGeral, 0, TextoCodificado.De(nameof(Chaves.Leitor_EstadoGeralSemResposta)),
                canal.Nome, leituraDoEstado.Detalhe));

        Coerencia coerencia;
        try
        {
            coerencia = _conferir(windows, identify, valores, limites);
        }
        catch (Exception ex)
        {
            coerencia = Coerencia.De(false, [NaoConferiu(ex)]);
        }

        return new DiscoCapturado(
            windows, canal.Nome, Hex(identify), Hex(valores), Hex(limites), estado, null, null, coerencia, erros);
    }

    static DiscoCapturado? LerNvme(DescritorWindows windows, ICanalDeDisco canal, List<ErroRegistrado> erros)
    {
        var identidade = Tentar(canal, erros, () => Bloco(EtapaNvmeIdentidade, canal.LerIdentidadeNvme(), 4096));
        if (identidade is null) return null;

        var saude = Tentar(canal, erros, () => Bloco(EtapaNvmeSaude, canal.LerSaudeNvme(), 512));
        return new DiscoCapturado(
            windows, canal.Nome, null, null, null, EstadoGeralSmart.Desconhecido, Hex(identidade), Hex(saude),
            new Coerencia(true, []), erros);
    }

    /// <summary>Motivo registrado quando a propria conferencia falha: diz o que houve e o que fazer.</summary>
    static TextoCodificado NaoConferiu(Exception ex) => TextoCodificado.De(nameof(Chaves.Leitor_NaoConferiu), ex.GetType().Name);

    static DiscoCapturado SemLeitura(DescritorWindows windows, IReadOnlyList<ErroRegistrado> erros)
    {
        var tipo = ClassificadorDeAparelho.Classificar(
            windows, temIdentidade: false, ClassificadorDeAparelho.OAparelhoRecusou(erros));
        return new(windows, null, null, null, null, EstadoGeralSmart.Desconhecido, null, null,
            Coerencia.De(false, [ClassificadorDeAparelho.Motivo(tipo)]), erros, NaoEhDisco: tipo != TipoDeAparelho.Disco);
    }

    /// <summary>Roda uma etapa; se falhar, registra o erro e devolve null.</summary>
    static T? Tentar<T>(ICanalDeDisco canal, List<ErroRegistrado> erros, Func<T?> leitura)
    {
        try
        {
            return leitura();
        }
        catch (Exception ex)
        {
            erros.Add(Registrar(ex, canal.Nome));
            return default;
        }
    }

    /// <summary>Confere o tamanho do bloco; o erro e nosso (texto do catalogo, com o que fazer), entao leva a etapa.</summary>
    static byte[] Bloco(string etapa, byte[] bloco, int tamanho) =>
        bloco.Length == tamanho
            ? bloco
            : throw new ErroDeLeitura(etapa, 0,
                TextoCodificado.De(nameof(Chaves.Leitor_BlocoDeTamanhoErrado), bloco.Length, tamanho));

    static string? Hex(byte[]? bloco) => bloco is null ? null : Convert.ToHexString(bloco);

    /// <summary>
    /// Falha prevista (<see cref="ErroDeLeitura"/>) guarda o que o canal disse; qualquer outra excecao entra como
    /// "Inesperado" so com o nome do tipo, porque a mensagem dela pode vir em ingles e nunca vai para a tela.
    /// </summary>
    static ErroRegistrado Registrar(Exception ex, string? canal) =>
        ex is ErroDeLeitura e
            ? new(e.Etapa, e.CodigoWindows, e.Message, canal, e.Detalhe, e.Texto)
            : ErroRegistrado.De(EtapaInesperado, 0, TextoCodificado.De(nameof(Chaves.Leitor_ErroInesperado), ex.GetType().Name), canal);

}
