using System.Text;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests;

public class AnonimizadorTestes
{
    /// <summary>Serie obviamente falsa, usada so nos testes de varredura.</summary>
    internal const string SerieFalsa = "FALSA-SN-1234567";

    [Fact]
    public void Troca_a_serie_zera_o_WWN_e_mantem_o_resto()
    {
        var original = LeitorHex.Ler("hitachi160-identify.hex");
        original[20] = (byte)'X';                       // suja a serie
        original[216] = 0x12;                           // suja o WWN (palavra 108)
        var limpo = Anonimizador.IdentifyAta(original, 7);
        var id = IdentidadeAta.Ler(limpo);
        Assert.Equal("SERIE-TROCADA-0007", id.Serie);
        Assert.Equal("Hitachi HTS543216A7A384", id.Modelo);
        Assert.All(limpo[216..224], b => Assert.Equal(0, b));
        Assert.Equal(0, limpo.Sum(b => (int)b) % 256);       // soma de verificacao refeita
    }

    [Fact]
    public void IdentifyNvme_troca_a_serie_zera_OUI_FGUID_SUBNQN_e_area_do_fabricante_e_nao_altera_o_resto()
    {
        var original = IdentidadeNvmeTestes.BlocoSintetico();
        original.AsSpan(73, 3).Fill(0xAA);
        original.AsSpan(112, 16).Fill(0xBB);
        original.AsSpan(768, 256).Fill(0xCC);
        original.AsSpan(3072, 1024).Fill(0xDD);
        var copia = (byte[])original.Clone();

        var limpo = Anonimizador.IdentifyNvme(original, 3);

        var id = IdentidadeNvme.Ler(limpo);
        Assert.Equal("SERIE-TROCADA-0003", id.Serie);
        Assert.Equal("Modelo Falso NVMe 1TB", id.Modelo);
        Assert.Equal("FW1.0", id.Firmware);
        Assert.All(limpo[73..76], b => Assert.Equal(0, b));
        Assert.All(limpo[112..128], b => Assert.Equal(0, b));
        Assert.All(limpo[768..1024], b => Assert.Equal(0, b));
        Assert.All(limpo[3072..4096], b => Assert.Equal(0, b));
        for (var i = 0; i < limpo.Length; i++)
        {
            var alterado = (i >= 4 && i < 24) || (i >= 73 && i < 76) || (i >= 112 && i < 128)
                           || (i >= 768 && i < 1024) || i >= 3072;
            if (!alterado) Assert.Equal(original[i], limpo[i]);
        }
        Assert.Equal(copia, original);
    }

    [Fact]
    public void IdentifyNvme_apaga_copias_da_serie_em_qualquer_lugar_do_bloco()
    {
        var bloco = BlocoNvmeComCopias();

        var limpo = Anonimizador.IdentifyNvme(bloco, 1);

        Assert.Equal(-1, limpo.AsSpan().IndexOf(Encoding.ASCII.GetBytes(SerieFalsa)));
        Assert.Equal(Encoding.ASCII.GetBytes(new string('X', SerieFalsa.Length)), limpo[2000..(2000 + SerieFalsa.Length)]);
        Assert.Equal("SERIE-TROCADA-0001", IdentidadeNvme.Ler(limpo).Serie);
    }

    [Fact]
    public void IdentifyAta_apaga_copias_simples_e_trocadas_nos_dois_alinhamentos_e_refaz_a_soma()
    {
        var bloco = BlocoAtaComCopias();

        var limpo = Anonimizador.IdentifyAta(bloco, 2);

        AssertSemSerie(limpo);
        Assert.Equal("SERIE-TROCADA-0002", IdentidadeAta.Ler(limpo).Serie);
        Assert.Equal(0xA5, limpo[510]);
        Assert.Equal(0, limpo.Sum(b => (int)b) % 256);
    }

    [Fact]
    public void Serie_curta_demais_nao_e_varrida()
    {
        var bloco = IdentidadeNvmeTestes.BlocoSintetico();
        Escrever(bloco, 4, "AB1".PadRight(20));
        Escrever(bloco, 2000, "AB1");
        var limpo = Anonimizador.IdentifyNvme(bloco, 1);
        Assert.Equal((byte)'A', limpo[2000]);
    }

    [Fact]
    public void Outra_serie_informada_tambem_e_varrida()
    {
        var bloco = IdentidadeNvmeTestes.BlocoSintetico();
        Escrever(bloco, 2000, "SN-DA-PONTE-99");
        var limpo = Anonimizador.IdentifyNvme(bloco, 1, ["SN-DA-PONTE-99"]);
        Assert.Equal(-1, limpo.AsSpan().IndexOf("SN-DA-PONTE-99"u8));
    }

    [Theory]
    [InlineData("HTS5")]      // pedaco do modelo "Hitachi HTS543216A7A384", no nome de outra forma da serie
    [InlineData("Hita")]
    public void Serie_curta_que_aparece_no_modelo_lido_do_disco_nao_corta_o_modelo_ATA(string serieCurta)
    {
        var bloco = LeitorHex.Ler("hitachi160-identify.hex");
        EscreverTrocado(bloco, 352, serieCurta);   // uma copia fora do modelo (formato ATA)
        Escrever(bloco, 440, serieCurta);          // e outra em ASCII simples

        var limpo = Anonimizador.IdentifyAta(bloco, 1, [serieCurta]);

        Assert.Equal("Hitachi HTS543216A7A384", IdentidadeAta.Ler(limpo).Modelo);   // o modelo do disco fica inteiro
        Assert.Equal(Encoding.ASCII.GetBytes("XXXX"), limpo[440..444]);              // a copia fora do modelo some
        Assert.Equal(Encoding.ASCII.GetBytes("XXXX"), Destrocado(limpo, 0)[352..356]);
    }

    [Fact]
    public void Serie_curta_que_aparece_no_modelo_lido_do_disco_nao_corta_o_modelo_NVMe()
    {
        var bloco = IdentidadeNvmeTestes.BlocoSintetico();
        Escrever(bloco, 4, "Fals".PadRight(20));   // serie curta, e pedaco de "Modelo Falso NVMe 1TB"
        Escrever(bloco, 2000, "Fals");

        var limpo = Anonimizador.IdentifyNvme(bloco, 1);

        var id = IdentidadeNvme.Ler(limpo);
        Assert.Equal("Modelo Falso NVMe 1TB", id.Modelo);
        Assert.Equal("SERIE-TROCADA-0001", id.Serie);
        Assert.Equal(Encoding.ASCII.GetBytes("XXXX"), limpo[2000..2004]);
    }

    [Theory]
    [InlineData(54)]   // inteira dentro do modelo (bytes 54..93)
    [InlineData(46)]   // atravessa a borda de baixo: comeca na revisao do firmware (46..53) e entra no modelo
    [InlineData(80)]   // atravessa a borda de cima: termina depois do byte 93
    public void Serie_longa_dentro_do_modelo_ou_na_borda_dele_e_apagada_no_bloco_ATA(int inicio)
    {
        var bloco = LeitorHex.Ler("hitachi160-identify.hex");
        EscreverTrocado(bloco, inicio, SerieFalsa);
        EscreverTrocado(bloco, 352, SerieFalsa);
        Assert.NotEqual(-1, Destrocado(bloco, 0).AsSpan().IndexOf(Encoding.ASCII.GetBytes(SerieFalsa)));

        var limpo = Anonimizador.IdentifyAta(bloco, 1, [SerieFalsa]);

        AssertSemSerie(limpo);   // o invariante: nenhuma copia da serie longa em lugar nenhum do bloco
        Assert.Equal(0, limpo.Sum(b => (int)b) % 256);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(56)]   // atravessa a borda de cima do modelo (24..63) e entra no firmware
    public void Serie_longa_dentro_do_modelo_ou_na_borda_dele_e_apagada_no_bloco_NVMe(int inicio)
    {
        var bloco = IdentidadeNvmeTestes.BlocoSintetico();
        Escrever(bloco, inicio, SerieFalsa);

        var limpo = Anonimizador.IdentifyNvme(bloco, 1, [SerieFalsa]);

        Assert.Equal(-1, limpo.AsSpan().IndexOf(Encoding.ASCII.GetBytes(SerieFalsa)));
    }

    [Fact]
    public void Nenhuma_copia_da_serie_fica_no_bloco_e_o_modelo_continua_inteiro()
    {
        // O invariante do arquivo sem serie: nenhuma copia da serie fica em lugar nenhum do bloco (ASCII simples e formato
        // ATA nos dois alinhamentos), e o modelo lido do disco continua inteiro.
        var bloco = BlocoAtaComCopias();
        var limpo = Anonimizador.IdentifyAta(bloco, 2);
        AssertSemSerie(limpo);
        Assert.Equal("Hitachi HTS543216A7A384", IdentidadeAta.Ler(limpo).Modelo);
    }

    [Fact]
    public void Serie_curta_que_e_pedaco_da_serie_longa_nao_deixa_sobra_da_longa_ATA()
    {
        // A forma curta ("1234") e pedaco da longa ("FALSA-SN-1234567"). Se a curta fosse apagada antes, a longa deixaria
        // de ser achada e sobrariam "FALSA-SN-" e "567" no arquivo.
        var bloco = BlocoAtaComCopias();
        var limpo = Anonimizador.IdentifyAta(bloco, 3, ["1234"]);

        var xis = Enumerable.Repeat((byte)'X', SerieFalsa.Length).ToArray();
        Assert.Equal(xis, limpo[440..(440 + SerieFalsa.Length)]);
        Assert.Equal(xis, Destrocado(limpo, 0)[352..(352 + SerieFalsa.Length)]);
        Assert.Equal(xis, Destrocado(limpo, 1)[381..(381 + SerieFalsa.Length)]);
        Assert.Equal("Hitachi HTS543216A7A384", IdentidadeAta.Ler(limpo).Modelo);
    }

    [Fact]
    public void Serie_curta_que_e_pedaco_da_serie_longa_nao_deixa_sobra_da_longa_NVMe()
    {
        var bloco = BlocoNvmeComCopias();
        var limpo = Anonimizador.IdentifyNvme(bloco, 3, ["1234"]);

        Assert.Equal(Enumerable.Repeat((byte)'X', SerieFalsa.Length).ToArray(), limpo[2000..(2000 + SerieFalsa.Length)]);
        Assert.Equal("SERIE-TROCADA-0003", IdentidadeNvme.Ler(limpo).Serie);
    }

    /// <summary>Bloco NVMe sintetico com a serie falsa no campo SN, no SUBNQN, na area do fabricante e na reservada.</summary>
    internal static byte[] BlocoNvmeComCopias()
    {
        var bloco = IdentidadeNvmeTestes.BlocoSintetico();
        Escrever(bloco, 4, SerieFalsa.PadRight(20));
        Escrever(bloco, 800, "nqn.2014-08.org.nvmexpress:uuid:" + SerieFalsa);   // dentro do SUBNQN
        Escrever(bloco, 3500, SerieFalsa);                                          // area do fabricante
        Escrever(bloco, 2000, SerieFalsa);                                          // area reservada
        return bloco;
    }

    /// <summary>
    /// Hitachi com a serie falsa nas palavras 10-19 e copias: trocada alinhada (palavra 176), trocada desalinhada
    /// (pares a partir do byte 381) e simples (byte 440).
    /// </summary>
    internal static byte[] BlocoAtaComCopias()
    {
        var bloco = LeitorHex.Ler("hitachi160-identify.hex");
        EscreverTrocado(bloco, 20, SerieFalsa.PadRight(20));
        EscreverTrocado(bloco, 352, SerieFalsa);
        EscreverTrocado(bloco, 381, SerieFalsa);   // pares comecando em byte impar
        Escrever(bloco, 440, SerieFalsa);
        byte soma = 0;
        for (var i = 0; i < 511; i++) soma += bloco[i];
        bloco[511] = (byte)(0x100 - soma);
        AssertTemCopias(bloco);
        return bloco;
    }

    /// <summary>Escreve o texto no formato ATA (bytes de cada par trocados), com os pares a partir de <paramref name="inicio"/>.</summary>
    static void EscreverTrocado(byte[] bloco, int inicio, string texto)
    {
        for (var i = 0; i < texto.Length; i++)
            bloco[inicio + (i % 2 == 0 ? i + 1 : i - 1)] = (byte)texto[i];
    }

    static void Escrever(byte[] bloco, int inicio, string texto) => Encoding.ASCII.GetBytes(texto).CopyTo(bloco, inicio);

    static void AssertTemCopias(byte[] bloco)
    {
        var alvo = Encoding.ASCII.GetBytes(SerieFalsa);
        Assert.NotEqual(-1, bloco.AsSpan().IndexOf(alvo));
        Assert.NotEqual(-1, Destrocado(bloco, 0).AsSpan().IndexOf(alvo));
        Assert.NotEqual(-1, Destrocado(bloco, 1).AsSpan().IndexOf(alvo));
    }

    internal static void AssertSemSerie(byte[] bloco)
    {
        var alvo = Encoding.ASCII.GetBytes(SerieFalsa);
        Assert.Equal(-1, bloco.AsSpan().IndexOf(alvo));
        Assert.Equal(-1, Destrocado(bloco, 0).AsSpan().IndexOf(alvo));
        Assert.Equal(-1, Destrocado(bloco, 1).AsSpan().IndexOf(alvo));
    }

    static byte[] Destrocado(byte[] bloco, int alinhamento)
    {
        var v = (byte[])bloco.Clone();
        for (var i = alinhamento; i + 1 < v.Length; i += 2) (v[i], v[i + 1]) = (v[i + 1], v[i]);
        return v;
    }
}
