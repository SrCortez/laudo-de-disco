using System.Text;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// Discos prontos para os testes do julgamento, montados so com os .hex e as capturas de Dados (todos sem serie
/// real). O estado geral sai como a leitura de verdade o deixaria; o teste troca o que precisar com <c>with</c>.
/// A coerencia e calculada pelo <see cref="VerificadorDeCoerencia"/>, como na leitura.
/// </summary>
public static class DiscoDeTeste
{
    const string ModeloDoSeagate = "ST500VT000-1DK142";

    /// <summary>Seagate 500 GB (ST500VT000) num adaptador USB. Estado geral desconhecido.</summary>
    public static DiscoCapturado Seagate500() =>
        Ata(WindowsDoSeagate(), "seagate500-identify.hex", "seagate500-valores.hex", "seagate500-limites.hex",
            EstadoGeralSmart.Desconhecido);

    /// <summary>Hitachi HTS543216A7A384 de 160 GB num adaptador USB. Estado geral desconhecido.</summary>
    public static DiscoCapturado Hitachi160() =>
        Ata(new DescritorWindows(1, Barramento.Usb, "", "Hitachi HTS543216A7A384", "SERIE-TROCADA-0001",
                160_041_885_696UL, false),
            "hitachi160-identify.hex", "hitachi160-valores.hex", "hitachi160-limites.hex", EstadoGeralSmart.Desconhecido);

    /// <summary>
    /// Seagate ST2000DM008 (HD de 2 TB, direto na placa-mae). A identidade vem de st2000-identify.hex; valores,
    /// limites e descritor do Windows vem da rodada-1. Estado geral: Bom.
    /// </summary>
    public static DiscoCapturado St2000()
    {
        var real = CapturaDeTeste.Disco("rodada-1.json", "ST2000DM008-2UB102");
        var identify = LeitorHex.Ler("st2000-identify.hex");
        var coerencia = VerificadorDeCoerencia.Conferir(
            real.Windows, identify, Convert.FromHexString(real.SmartValores!), Convert.FromHexString(real.SmartLimites!));
        return real with
        {
            Identify = Convert.ToHexString(identify), EstadoGeral = EstadoGeralSmart.Bom, Coerencia = coerencia,
        };
    }

    /// <summary>NVMe "X15 Lite SSD 512GB": saude de x15-saude.hex, identidade sintetica de 4096 bytes.</summary>
    public static DiscoCapturado X15() =>
        Nvme(1, "X15 Lite SSD 512GB", "SERIE-TROCADA-0004", 512_110_190_592UL, "x15-saude.hex");

    /// <summary>NVMe "MTFDHBL256TDQ": saude de micron256-saude.hex, identidade sintetica de 4096 bytes.</summary>
    public static DiscoCapturado Micron256() =>
        Nvme(2, "MTFDHBL256TDQ", "SERIE-TROCADA-0005", 256_060_514_304UL, "micron256-saude.hex");

    /// <summary>
    /// Disco que mistura blocos de aparelhos diferentes: identidade e limites do Seagate com os valores de
    /// terceiro-valores.hex. A coerencia sai incoerente (itens sem limite).
    /// </summary>
    public static DiscoCapturado Misturado() =>
        Ata(WindowsDoSeagate(), "seagate500-identify.hex", "terceiro-valores.hex", "seagate500-limites.hex",
            EstadoGeralSmart.Desconhecido);

    /// <summary>
    /// HD sintetico de 3,5" e 7200 rpm, "Hitachi HDS721050DLE630" (976.773.168 setores), com os numeros da ficha do
    /// PC 01: 05 = 616, C5 = 0, C6 = 0, C7 = 208.062, 09 = 23.255, C1 = 1.000, C2 = agora 41 / min 20 / max 45.
    /// Montado em memoria a partir de uma copia dos blocos do Hitachi 160 (os arquivos nao mudam); valores
    /// normalizados saudaveis, somas refeitas, estado geral Bom, ligado direto (SATA). A coerencia sai coerente.
    /// </summary>
    public static DiscoCapturado Hitachi500Sintetico()
    {
        const string modelo = "Hitachi HDS721050DLE630";
        const string serie = "SERIE-TROCADA-0006";
        const ulong setores = 976_773_168;
        var identify = LeitorHex.Ler("hitachi160-identify.hex");
        EscreverTextoAta(identify, 10, 10, serie);
        EscreverTextoAta(identify, 27, 20, modelo);
        for (var i = 0; i < 4; i++) EscreverPalavra(identify, 100 + i, (ushort)(setores >> (16 * i)));
        var setores28 = Math.Min(setores, 0x0FFF_FFFFUL);   // palavras 60-61: no maximo 28 bits
        EscreverPalavra(identify, 60, (ushort)setores28);
        EscreverPalavra(identify, 61, (ushort)(setores28 >> 16));
        EscreverPalavra(identify, 168, 2);      // 3,5"
        EscreverPalavra(identify, 217, 7200);   // rpm
        RefazerSomaDaIdentidade(identify);

        var windows = new DescritorWindows(6, Barramento.Sata, "", modelo, serie, setores * 512, false);
        var disco = new DiscoCapturado(
            windows, "ata", Convert.ToHexString(identify), Convert.ToHexString(LeitorHex.Ler("hitachi160-valores.hex")),
            Convert.ToHexString(LeitorHex.Ler("hitachi160-limites.hex")), EstadoGeralSmart.Bom, null, null,
            new Coerencia(true, []), []);
        disco = Com(disco, 0x05, bruto: 616);
        disco = Com(disco, 0xC5, bruto: 0);
        disco = Com(disco, 0xC6, bruto: 0);
        disco = Com(disco, 0xC7, bruto: 208_062);
        disco = Com(disco, 0x09, bruto: 23_255);
        disco = Com(disco, 0xC1, bruto: 1_000, atual: 100, pior: 100);
        // Formato Hitachi do C2: byte 0 = agora, bytes 2-3 = minima, bytes 4-5 = maxima.
        return Com(disco, 0xC2, bruto: 41UL | 20UL << 16 | 45UL << 32);
    }

    /// <summary>
    /// Copia do disco com o item <paramref name="codigo"/> trocado no bloco de valores (e o limite dele no bloco de
    /// limites); so muda o que for informado. Item que nao existe entra na primeira entrada livre dos dois blocos,
    /// com atual 100, pior 100, bruto 0, limite 0 e sem pre-falha, antes das trocas. Somas e coerencia refeitas.
    /// </summary>
    public static DiscoCapturado Com(
        DiscoCapturado baseDisco, byte codigo, ulong? bruto = null, byte? atual = null, byte? pior = null,
        byte? limite = null, bool? preFalha = null)
    {
        var valores = Convert.FromHexString(baseDisco.SmartValores!);
        var limites = baseDisco.SmartLimites is null ? null : Convert.FromHexString(baseDisco.SmartLimites);
        var v = Entrada(valores, codigo);
        if (v < 0)
        {
            v = Entrada(valores, 0);
            if (v < 0) throw new InvalidOperationException("O bloco de valores nao tem entrada livre.");
            Array.Clear(valores, v, 12);
            valores[v] = codigo;
            valores[v + 3] = valores[v + 4] = 100;
            if (limites is not null)
            {
                var livre = Entrada(limites, 0);
                if (livre < 0) throw new InvalidOperationException("O bloco de limites nao tem entrada livre.");
                Array.Clear(limites, livre, 12);
                limites[livre] = codigo;
            }
        }

        if (preFalha is { } pf) valores[v + 1] = (byte)(pf ? valores[v + 1] | 1 : valores[v + 1] & ~1);
        if (atual is { } a) valores[v + 3] = a;
        if (pior is { } p) valores[v + 4] = p;
        if (bruto is { } b)
            for (var k = 0; k < 6; k++) valores[v + 5 + k] = (byte)(b >> (8 * k));
        if (limite is { } l && limites is not null)
        {
            var e = Entrada(limites, codigo);
            if (e < 0) throw new InvalidOperationException($"O bloco de limites nao tem o item {codigo:X2}.");
            limites[e + 1] = l;
        }

        RefazerSoma(valores);
        if (limites is not null) RefazerSoma(limites);
        var identify = baseDisco.Identify is null ? null : Convert.FromHexString(baseDisco.Identify);
        return baseDisco with
        {
            SmartValores = Convert.ToHexString(valores),
            SmartLimites = limites is null ? null : Convert.ToHexString(limites),
            Coerencia = VerificadorDeCoerencia.Conferir(baseDisco.Windows, identify, valores, limites),
        };
    }

    /// <summary>Copia do disco com a palavra <paramref name="palavra"/> da identidade trocada e a soma refeita.</summary>
    public static DiscoCapturado ComPalavraDaIdentidade(DiscoCapturado baseDisco, int palavra, ushort valor)
    {
        var identify = Convert.FromHexString(baseDisco.Identify!);
        EscreverPalavra(identify, palavra, valor);
        RefazerSomaDaIdentidade(identify);
        return baseDisco with { Identify = Convert.ToHexString(identify) };
    }

    /// <summary>Posicao da entrada do item no bloco de 512 bytes (30 entradas de 12 bytes a partir do byte 2); -1 se nao ha.</summary>
    static int Entrada(byte[] bloco, byte codigo)
    {
        for (var i = 0; i < 30; i++)
            if (bloco[2 + i * 12] == codigo) return 2 + i * 12;
        return -1;
    }

    /// <summary>Ultimo byte = complemento da soma dos 511 anteriores (soma do bloco inteiro = 0).</summary>
    static void RefazerSoma(byte[] bloco)
    {
        byte soma = 0;
        for (var i = 0; i < 511; i++) soma += bloco[i];
        bloco[511] = (byte)-soma;
    }

    static void RefazerSomaDaIdentidade(byte[] identify)
    {
        identify[510] = 0xA5;
        RefazerSoma(identify);
    }

    static void EscreverPalavra(byte[] bloco, int palavra, ushort valor)
    {
        bloco[palavra * 2] = (byte)valor;
        bloco[palavra * 2 + 1] = (byte)(valor >> 8);
    }

    /// <summary>Texto ATA: primeiro caractere de cada palavra no byte alto, completado com espacos.</summary>
    static void EscreverTextoAta(byte[] bloco, int primeiraPalavra, int palavras, string texto)
    {
        var t = texto.PadRight(palavras * 2);
        for (var i = 0; i < palavras; i++)
            EscreverPalavra(bloco, primeiraPalavra + i, (ushort)(t[2 * i] << 8 | t[2 * i + 1]));
    }

    static DescritorWindows WindowsDoSeagate() =>
        new(2, Barramento.Usb, "ST500VT0", "", "SERIE-TROCADA-0003", 500_107_862_016UL, false);

    static DiscoCapturado Ata(
        DescritorWindows windows, string identify, string valores, string limites, EstadoGeralSmart estado)
    {
        var (i, v, l) = (LeitorHex.Ler(identify), LeitorHex.Ler(valores), LeitorHex.Ler(limites));
        return new DiscoCapturado(
            windows, "sat12", Convert.ToHexString(i), Convert.ToHexString(v), Convert.ToHexString(l), estado,
            null, null, VerificadorDeCoerencia.Conferir(windows, i, v, l), []);
    }

    static DiscoCapturado Nvme(int indice, string modelo, string serie, ulong bytes, string saude)
    {
        var identidade = new byte[IdentidadeNvme.Tamanho];
        Encoding.ASCII.GetBytes(serie.PadRight(20)).CopyTo(identidade, 4);
        Encoding.ASCII.GetBytes(modelo.PadRight(40)).CopyTo(identidade, 24);
        Encoding.ASCII.GetBytes("FW000001").CopyTo(identidade, 64);
        var windows = new DescritorWindows(indice, Barramento.Nvme, "", modelo, serie, bytes, false);
        return new DiscoCapturado(
            windows, "nvme", null, null, null, EstadoGeralSmart.Desconhecido,
            Convert.ToHexString(identidade), Convert.ToHexString(LeitorHex.Ler(saude)),
            new Coerencia(true, []), []);
    }
}
