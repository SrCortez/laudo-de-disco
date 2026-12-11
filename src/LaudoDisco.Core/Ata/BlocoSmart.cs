namespace LaudoDisco.Core.Ata;

/// <summary>Interpretacao dos blocos de 512 bytes SMART_READ_DATA e SMART_READ_THRESHOLD (somente leitura).</summary>
public static class BlocoSmart
{
    public const int Tamanho = 512;
    private const int Entradas = 30;
    private const int TamanhoEntrada = 12;
    private const int Inicio = 2;

    public static bool SomaConfere(ReadOnlySpan<byte> bloco)
    {
        if (bloco.Length != Tamanho) return false;
        byte soma = 0;
        foreach (var b in bloco) soma += b;
        return soma == 0;
    }

    public static bool TodoZerado(ReadOnlySpan<byte> bloco)
    {
        foreach (var b in bloco)
            if (b != 0) return false;
        return true;
    }

    public static IReadOnlyList<AtributoSmart> LerValores(ReadOnlySpan<byte> bloco)
    {
        Validar(bloco);
        var lista = new List<AtributoSmart>();
        for (var i = 0; i < Entradas; i++)
        {
            var e = bloco.Slice(Inicio + i * TamanhoEntrada, TamanhoEntrada);
            if (e[0] == 0) continue;
            ulong bruto = 0;
            for (var k = 5; k >= 0; k--) bruto = (bruto << 8) | e[5 + k];
            lista.Add(new AtributoSmart(e[0], (ushort)(e[1] | (e[2] << 8)), e[3], e[4], bruto));
        }
        return lista;
    }

    public static IReadOnlyDictionary<byte, byte> LerLimites(ReadOnlySpan<byte> bloco)
    {
        Validar(bloco);
        var dic = new Dictionary<byte, byte>();
        for (var i = 0; i < Entradas; i++)
        {
            var e = bloco.Slice(Inicio + i * TamanhoEntrada, TamanhoEntrada);
            if (e[0] == 0) continue;
            dic[e[0]] = e[1];
        }
        return dic;
    }

    /// <summary>Codigos de item (diferentes de 0) que aparecem mais de uma vez no bloco, em ordem crescente.</summary>
    public static IReadOnlyList<byte> CodigosRepetidos(ReadOnlySpan<byte> bloco)
    {
        Validar(bloco);
        var vezes = new int[256];
        for (var i = 0; i < Entradas; i++) vezes[bloco[Inicio + i * TamanhoEntrada]]++;
        var repetidos = new List<byte>();
        for (var codigo = 1; codigo < 256; codigo++)
            if (vezes[codigo] > 1) repetidos.Add((byte)codigo);
        return repetidos;
    }

    /// <summary>Byte 367 (capacidades da coleta off-line), bit 4: o disco sabe rodar autotestes.</summary>
    public static bool SuportaAutoteste(ReadOnlySpan<byte> bloco)
    {
        Validar(bloco);
        return (bloco[367] & 0x10) != 0;
    }

    /// <summary>Byte 363 (estado da coleta off-line), metade alta: 0 = terminou sem erro, 15 = em andamento, 1 e 2 = interrompido, 3 a 8 = falhou.</summary>
    public static byte CodigoDoAutoteste(ReadOnlySpan<byte> bloco)
    {
        Validar(bloco);
        return (byte)(bloco[363] >> 4);
    }

    /// <summary>Byte 363, metade baixa vezes 10: quanto do autoteste ainda falta, em por cento.</summary>
    public static int PercentualQueFaltaDoAutoteste(ReadOnlySpan<byte> bloco)
    {
        Validar(bloco);
        return (bloco[363] & 0x0F) * 10;
    }

    /// <summary>Byte 372: minutos que o disco diz levar no autoteste curto.</summary>
    public static int MinutosDoAutotesteCurto(ReadOnlySpan<byte> bloco)
    {
        Validar(bloco);
        return bloco[372];
    }

    private static void Validar(ReadOnlySpan<byte> bloco)
    {
        if (bloco.Length != Tamanho)
            throw new ArgumentException($"O bloco SMART deve ter {Tamanho} bytes.", nameof(bloco));
    }
}
