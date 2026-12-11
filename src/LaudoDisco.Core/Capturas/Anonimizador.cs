using System.Text;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Capturas;

/// <summary>
/// Remove dados que identificam um disco (serie, WWN, OUI, FGUID, SUBNQN, area do fabricante) de blocos IDENTIFY
/// antes de guardar, e apaga com 'X' qualquer outra copia da serie que tenha ficado no bloco.
/// </summary>
public static class Anonimizador
{
    /// <summary>Series mais curtas que isto nao sao varridas: apagariam pedacos comuns de texto.</summary>
    public const int MinimoDaSerieVarrida = 4;

    /// <param name="outrasSeries">Outras formas da serie do mesmo disco (por exemplo a do Windows), tambem varridas.</param>
    public static byte[] IdentifyAta(ReadOnlySpan<byte> bloco512, int numero, IEnumerable<string>? outrasSeries = null)
    {
        if (bloco512.Length != IdentidadeAta.Tamanho)
            throw new ArgumentException($"O bloco IDENTIFY_DEVICE deve ter {IdentidadeAta.Tamanho} bytes.", nameof(bloco512));

        var saida = bloco512.ToArray();
        // A varredura vem antes da troca dos campos: assim a serie trocada nunca e apagada por coincidencia.
        // O modelo vem do proprio disco: serie curta e comum nao pode cortar um pedaco dele (palavras 27-46).
        VarrerSemOModelo(saida, ModeloAta, Series(IdentidadeAta.Ler(saida).Serie, outrasSeries), tambemTrocada: true);

        // Palavras 10-19: 20 caracteres ASCII, os dois bytes de cada palavra trocados.
        var trocada = SerieTrocada(numero).PadRight(20);
        for (var i = 0; i < 10; i++)
        {
            saida[20 + i * 2] = (byte)trocada[i * 2 + 1];
            saida[20 + i * 2 + 1] = (byte)trocada[i * 2];
        }
        // Palavras 108-111: WWN.
        saida.AsSpan(216, 8).Clear();

        if (saida[510] == 0xA5)
        {
            byte soma = 0;
            for (var i = 0; i < 511; i++) soma += saida[i];
            saida[511] = (byte)(0x100 - soma);
        }
        return saida;
    }

    /// <param name="outrasSeries">Outras formas da serie do mesmo disco (por exemplo a do Windows), tambem varridas.</param>
    public static byte[] IdentifyNvme(ReadOnlySpan<byte> bloco4096, int numero, IEnumerable<string>? outrasSeries = null)
    {
        if (bloco4096.Length != IdentidadeNvme.Tamanho)
            throw new ArgumentException($"O bloco Identify Controller deve ter {IdentidadeNvme.Tamanho} bytes.", nameof(bloco4096));

        var saida = bloco4096.ToArray();
        VarrerSemOModelo(saida, ModeloNvme, Series(IdentidadeNvme.Ler(saida).Serie, outrasSeries), tambemTrocada: false);

        Encoding.ASCII.GetBytes(SerieTrocada(numero).PadRight(20)).CopyTo(saida, 4);
        saida.AsSpan(73, 3).Clear();       // OUI do fabricante
        saida.AsSpan(112, 16).Clear();     // FGUID (identificador da unidade substituivel)
        saida.AsSpan(768, 256).Clear();    // SUBNQN: o nome NVMe costuma levar a serie ou um identificador unico
        saida.AsSpan(3072, 1024).Clear();  // area especifica do fabricante
        return saida;
    }

    /// <summary>Onde o modelo mora no IDENTIFY_DEVICE ATA (palavras 27-46) e no Identify Controller NVMe (bytes 24-63).</summary>
    static readonly Range ModeloAta = 54..94, ModeloNvme = 24..64;

    /// <summary>
    /// Varre as copias da serie no bloco. Serie longa (pelo menos <see cref="Captura.MinimoDaSerieDoWindowsNosBlocos"/>
    /// caracteres) e apagada primeiro, em todo o bloco, inclusive no modelo e nas bordas dele: se a curta viesse antes e
    /// fosse pedaco da longa, a longa deixaria de ser achada e sobrariam as pontas dela. Serie curta pode coincidir com um
    /// pedaco do modelo lido do proprio disco: para ela o trecho do modelo e devolvido como estava depois da longa.
    /// </summary>
    static void VarrerSemOModelo(byte[] bloco, Range modelo, IEnumerable<string> series, bool tambemTrocada)
    {
        var lista = series.ToList();
        foreach (var serie in lista.Where(s => s.Length >= Captura.MinimoDaSerieDoWindowsNosBlocos))
            ApagarCopias(bloco, serie, tambemTrocada);
        var guardado = bloco[modelo];
        foreach (var serie in lista.Where(s => s.Length < Captura.MinimoDaSerieDoWindowsNosBlocos))
            ApagarCopias(bloco, serie, tambemTrocada);
        guardado.CopyTo(bloco, modelo.Start.Value);
    }

    public static string SerieTrocada(int numero) => $"SERIE-TROCADA-{numero:D4}";

    /// <summary>
    /// Troca por 'X' (mesmo tamanho) toda copia da serie no bloco: em ASCII simples e, com
    /// <paramref name="tambemTrocada"/>, tambem no formato ATA (bytes de cada par trocados), nos dois alinhamentos.
    /// Serie com menos de <see cref="MinimoDaSerieVarrida"/> caracteres (sem espacos e zeros) nao e varrida.
    /// </summary>
    public static void ApagarCopias(Span<byte> bloco, string serie, bool tambemTrocada)
    {
        serie = serie.Trim(' ', '\0');
        if (serie.Length < MinimoDaSerieVarrida) return;
        var alvo = Encoding.Latin1.GetBytes(serie);

        Apagar(bloco, bloco, alvo, (q, _) => q);
        if (!tambemTrocada) return;

        for (var alinhamento = 0; alinhamento < 2; alinhamento++)
        {
            var vista = bloco.ToArray();
            for (var i = alinhamento; i + 1 < vista.Length; i += 2) (vista[i], vista[i + 1]) = (vista[i + 1], vista[i]);
            var a = alinhamento;
            Apagar(vista, bloco, alvo, (q, n) => Par(q, a, n));
        }
    }

    /// <summary>Procura o alvo em <paramref name="vista"/> e escreve 'X' nas posicoes correspondentes do bloco.</summary>
    static void Apagar(Span<byte> vista, Span<byte> bloco, byte[] alvo, Func<int, int, int> posicaoNoBloco)
    {
        var inicio = 0;
        while (inicio <= vista.Length - alvo.Length)
        {
            var achado = vista[inicio..].IndexOf(alvo);
            if (achado < 0) return;
            var p = inicio + achado;
            for (var q = p; q < p + alvo.Length; q++)
            {
                vista[q] = (byte)'X';
                bloco[posicaoNoBloco(q, bloco.Length)] = (byte)'X';
            }
            inicio = p + alvo.Length;
        }
    }

    /// <summary>Posicao no bloco do byte <paramref name="q"/> da vista com os pares trocados a partir de <paramref name="a"/>.</summary>
    static int Par(int q, int a, int n)
    {
        if (q < a) return q;
        var par = (q - a) % 2 == 0 ? q + 1 : q - 1;
        return par < n ? par : q;
    }

    static IEnumerable<string> Series(string daIdentidade, IEnumerable<string>? outras) =>
        new[] { daIdentidade }.Concat(outras ?? [])
            .Select(s => s.Trim(' ', '\0'))
            .Where(s => s.Length >= MinimoDaSerieVarrida)
            .Distinct(StringComparer.Ordinal);
}
