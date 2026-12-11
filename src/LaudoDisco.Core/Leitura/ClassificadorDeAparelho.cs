using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Leitura;

/// <summary>O que o aparelho listado pelo Windows e, para decidir se uma falha de leitura e problema do disco.</summary>
public enum TipoDeAparelho { Disco, NaoEhDisco, SemMidia }

/// <summary>
/// Separa disco de verdade de pendrive, cartao de memoria e adaptador sem disco reconhecido. Medido em 07/12/2026:
/// pendrive e leitor de cartao vem como removiveis; o adaptador SATA, depois de trocar o disco sem tirar o cabo USB,
/// tambem vira removivel, com 0 bytes.
/// </summary>
public static class ClassificadorDeAparelho
{
    /// <summary>Pendrive, cartao de memoria ou adaptador que recusa os comandos de disco, no idioma atual.</summary>
    public static string MotivoNaoEhDisco => Texto.De(nameof(Chaves.Aparelho_NaoEhDisco));

    /// <summary>Leitor de cartao vazio ou adaptador sem disco reconhecido, no idioma atual.</summary>
    public static string MotivoSemMidia => Texto.De(nameof(Chaves.Aparelho_SemMidia));

    /// <summary>O motivo generico de disco sem identidade, no idioma atual.</summary>
    public static string MotivoSemIdentidade => Texto.De(nameof(Chaves.Aparelho_SemIdentidade));

    /// <summary>
    /// A frase exata que as leituras gravadas antes dos codigos (desenho 6.4) trazem no lugar do codigo
    /// <c>Aparelho_SemIdentidade</c>. Serve so para reconhecer esse motivo em arquivo antigo; nunca vai para a tela.
    /// </summary>
    public const string MotivoSemIdentidadeEmArquivoAntigo = "Não foi possível ler a identidade do disco.";

    /// <summary>
    /// Decide o que o aparelho e. Removivel sem identidade so deixa de ser disco quando ha prova positiva: o proprio
    /// aparelho recusou os comandos (<paramref name="oAparelhoRecusou"/>). Qualquer outra falha de leitura continua
    /// sendo problema de disco e mostra os erros dos canais.
    /// </summary>
    public static TipoDeAparelho Classificar(DescritorWindows windows, bool temIdentidade, bool oAparelhoRecusou)
    {
        if (temIdentidade || !windows.Removivel || !oAparelhoRecusou) return TipoDeAparelho.Disco;
        return windows.Bytes > 0 ? TipoDeAparelho.NaoEhDisco : TipoDeAparelho.SemMidia;
    }

    /// <summary>
    /// Verdadeiro so quando ao menos um canal foi tentado e TODO erro registrado e recusa do proprio aparelho:
    /// etapa "Identificar", codigo do Windows 0, em canal SAT ("sat12" ou "sat16"), com o detalhe que o canal
    /// guarda do que o aparelho devolveu. Excecao inesperada (etapa "Inesperado", codigo 0, sem detalhe),
    /// falha ao abrir, codigo do Windows ou falha de canal ATA/NVMe tornam falso. A etapa "Identificar" ja separa
    /// a recusa da excecao inesperada; o detalhe nao vazio e a segunda trava.
    /// </summary>
    public static bool OAparelhoRecusou(IReadOnlyList<ErroRegistrado> erros) =>
        erros.Count > 0 && erros.All(e =>
            e.Etapa == nameof(ComandoAta.Identificar) && e.CodigoWindows == 0 && e.Canal is "sat12" or "sat16"
            && !string.IsNullOrEmpty(e.Detalhe));

    /// <summary>O motivo do tipo de aparelho, como codigo (o que vai para o arquivo de leitura).</summary>
    public static TextoCodificado Motivo(TipoDeAparelho tipo) => TextoCodificado.De(tipo switch
    {
        TipoDeAparelho.NaoEhDisco => nameof(Chaves.Aparelho_NaoEhDisco),
        TipoDeAparelho.SemMidia => nameof(Chaves.Aparelho_SemMidia),
        _ => nameof(Chaves.Aparelho_SemIdentidade),
    });
}
