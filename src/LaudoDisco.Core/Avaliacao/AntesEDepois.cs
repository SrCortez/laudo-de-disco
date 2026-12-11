using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Avaliacao;

/// <summary>
/// Um contador que aumentou entre a leitura de antes e a de depois da avaliacao. <see cref="Chave"/> e o id da regra
/// que olha esse contador: <c>realocados</c>, <c>pendentes</c>, <c>incorrigiveis</c>,
/// <c>erros-incorrigiveis-registrados</c>, <c>erros-de-cabo</c> ou <c>nvme-erros-de-midia</c>.
/// </summary>
public sealed record Variacao(string Chave, long Antes, long Depois);

/// <summary>Compara a leitura de antes com a de depois: o que aumentou e se o disco ainda e o mesmo.</summary>
public static class AntesEDepois
{
    /// <summary>Contadores ATA comparados, com o item que cada um le.</summary>
    static readonly (string Chave, byte Codigo)[] ContadoresAta =
    [
        ("realocados", 0x05), ("pendentes", 0xC5), ("incorrigiveis", 0xC6), ("erros-incorrigiveis-registrados", 0xBB),
        ("erros-de-cabo", 0xC7),
    ];

    public const string ErrosDeMidiaNvme = "nvme-erros-de-midia";

    /// <summary>
    /// So o que <b>aumentou</b>, na ordem fixa dos contadores, e so contador que as duas leituras souberam ler
    /// (<see cref="TabelaDeFabricantes.Contagem"/> nos ATA; o registro de saude nos dois lados, no NVMe). Contador que
    /// falta numa das leituras nao vira "nao mudou": fica fora da comparacao.
    /// </summary>
    public static IReadOnlyList<Variacao> Comparar(LeituraDeDisco antes, LeituraDeDisco depois)
    {
        var variacoes = new List<Variacao>();
        foreach (var (chave, codigo) in ContadoresAta)
        {
            if (TabelaDeFabricantes.Contagem(antes, codigo) is { } a
                && TabelaDeFabricantes.Contagem(depois, codigo) is { } d && d > a)
                variacoes.Add(new Variacao(chave, a, d));
        }

        if (antes.Saude is { } sa && depois.Saude is { } sd && sd.ErrosDeMidia > sa.ErrosDeMidia)
            variacoes.Add(new Variacao(ErrosDeMidiaNvme, Limitar(sa.ErrosDeMidia), Limitar(sd.ErrosDeMidia)));
        return variacoes;
    }

    /// <summary>
    /// Verdadeiro quando o disco de depois e o mesmo de antes pelo que o proprio disco informa: modelo, numero de serie
    /// e capacidade (no ATA, os setores da identidade; no NVMe, que nao traz a capacidade na identidade do controlador,
    /// o tamanho que o Windows le do disco). Identidade ausente ou ilegivel em qualquer lado nao prova que e o mesmo:
    /// devolve falso. A serie so e comparada aqui, em memoria; nao vai para lugar nenhum.
    /// </summary>
    public static bool MesmoDisco(DiscoCapturado antes, DiscoCapturado depois)
    {
        if (Ata(antes) is { } ataAntes)
            return Ata(depois) is { } ataDepois
                && ataAntes.Modelo == ataDepois.Modelo && ataAntes.Serie == ataDepois.Serie
                && ataAntes.Setores == ataDepois.Setores;

        if (Nvme(antes) is { } nvmeAntes)
            return Nvme(depois) is { } nvmeDepois
                && nvmeAntes.Modelo == nvmeDepois.Modelo && nvmeAntes.Serie == nvmeDepois.Serie
                && antes.Windows.Bytes == depois.Windows.Bytes;

        return false;
    }

    /// <summary>
    /// A leitura traz identidade legivel (ATA ou NVMe, do tamanho certo): so com ela <see cref="MesmoDisco"/> reconhece
    /// o disco, inclusive nele mesmo. Falso quando o disco nao respondeu a leitura.
    /// </summary>
    public static bool TemIdentidade(DiscoCapturado disco) => MesmoDisco(disco, disco);

    static long Limitar(UInt128 valor) => valor > (UInt128)long.MaxValue ? long.MaxValue : (long)valor;

    static IdentidadeAta? Ata(DiscoCapturado d) =>
        d.NvmeIdentify is null && Bloco(d.Identify, IdentidadeAta.Tamanho) is { } b ? IdentidadeAta.Ler(b) : null;

    static IdentidadeNvme? Nvme(DiscoCapturado d) =>
        Bloco(d.NvmeIdentify, IdentidadeNvme.Tamanho) is { } b ? IdentidadeNvme.Ler(b) : null;

    /// <summary>O bloco em hexadecimal, quando presente, legivel e do tamanho certo; senao nulo.</summary>
    static byte[]? Bloco(string? hex, int tamanho)
    {
        if (hex is null) return null;
        try
        {
            var bloco = Convert.FromHexString(hex);
            return bloco.Length == tamanho ? bloco : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
