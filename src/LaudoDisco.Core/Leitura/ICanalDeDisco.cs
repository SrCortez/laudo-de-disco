using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Leitura;

public enum EstadoGeralSmart { Desconhecido, Bom, VaiFalhar }

public enum Barramento { Desconhecido, Sata, Usb, Nvme, Outro }

/// <summary>O que o Windows sabe sobre um disco fisico, sem perguntar ao proprio disco.</summary>
public sealed record DescritorWindows(
    int Indice, Barramento Barramento, string Fabricante, string Produto, string Serie, ulong Bytes, bool Removivel);

/// <summary>
/// Falha ao ler um disco; carrega a etapa, o codigo de erro do Windows e o diagnostico do canal. A mensagem vem do
/// catalogo como <see cref="TextoCodificado"/> (o que vai para o arquivo de leitura); o construtor com texto pronto fica
/// para excecao sem codigo.
/// </summary>
public class ErroDeLeitura : Exception
{
    /// <param name="detalhe">Pares "chave=valor" separados por "; " com o que o Windows devolveu (para analise).</param>
    public ErroDeLeitura(string etapa, int codigoWindows, string mensagem, string? detalhe = null) : base(mensagem)
    {
        Etapa = etapa;
        CodigoWindows = codigoWindows;
        Detalhe = detalhe;
    }

    /// <summary>A mensagem e <paramref name="texto"/> montado no idioma atual.</summary>
    public ErroDeLeitura(string etapa, int codigoWindows, TextoCodificado texto, string? detalhe = null)
        : this(etapa, codigoWindows, texto.Montar(), detalhe) => Texto = texto;

    public string Etapa { get; }
    public int CodigoWindows { get; }
    public string? Detalhe { get; }

    /// <summary>A mensagem como codigo e lacunas; nulo quando a excecao foi criada com texto pronto.</summary>
    public TextoCodificado? Texto { get; }
}

/// <summary>
/// O disco sumiu no meio da leitura (desconectado, desligado, o Windows ja nao o encontra): nao e um trecho que o disco
/// nao conseguiu ler. Quem pega <see cref="ErroDeLeitura"/> pega este tambem; o teste de superficie o separa para parar
/// na hora sem contar o bloco como defeito.
/// </summary>
public sealed class DiscoSumiu : ErroDeLeitura
{
    public DiscoSumiu(string etapa, int codigoWindows, string mensagem, string? detalhe = null)
        : base(etapa, codigoWindows, mensagem, detalhe) { }

    public DiscoSumiu(string etapa, int codigoWindows, TextoCodificado texto, string? detalhe = null)
        : base(etapa, codigoWindows, texto, detalhe) { }
}

/// <summary>
/// Resposta do autodiagnostico geral (SMART RETURN STATUS). Quando o estado fica <see cref="EstadoGeralSmart.Desconhecido"/>,
/// <paramref name="Detalhe"/> diz o que o disco devolveu, no mesmo formato de <see cref="ErroDeLeitura.Detalhe"/>.
/// </summary>
public sealed record LeituraDeEstado(EstadoGeralSmart Estado, string? Detalhe);

/// <summary>
/// Um jeito de falar com um disco, somente para leitura. Todo canal ATA/SAT chama
/// <see cref="ComandoAta.Validar"/> antes de enviar. O canal ATA/SAT lanca
/// <see cref="NotSupportedException"/> nos dois metodos NVMe, e o canal NVMe nos metodos ATA (incluindo o autoteste).
/// </summary>
public interface ICanalDeDisco : IDisposable
{
    /// <summary>"ata", "sat12", "sat16" ou "nvme".</summary>
    string Nome { get; }

    /// <summary>Verdadeiro quando o canal fala NVMe (e nao ATA/SAT).</summary>
    bool EhNvme { get; }

    /// <summary>Bloco de 512 bytes devolvido por um dos comandos da lista permitida.</summary>
    byte[] LerBlocoAta(ComandoAta comando);

    LeituraDeEstado LerEstadoGeral();

    /// <summary>
    /// Manda o disco comecar o proprio autoteste curto (<see cref="ComandoAta.SmartAutotesteCurto"/>, sem dados e sem
    /// alterar o disco). Volta assim que o disco aceita; o andamento se le pelos valores SMART. Lanca
    /// <see cref="ErroDeLeitura"/> se o disco ou o adaptador recusar. O canal NVMe lanca <see cref="NotSupportedException"/>.
    /// </summary>
    void DispararAutotesteCurto();

    /// <summary>Bloco Identify Controller, 4096 bytes.</summary>
    byte[] LerIdentidadeNvme();

    /// <summary>Bloco de saude (SMART/Health Information log), 512 bytes.</summary>
    byte[] LerSaudeNvme();
}

public interface IFabricaDeCanais
{
    IReadOnlyList<DescritorWindows> Listar();

    /// <summary>Canais a tentar, em ordem, para o disco.</summary>
    IReadOnlyList<ICanalDeDisco> Abrir(DescritorWindows disco);
}
