using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests;

public class VerificadorDeCoerenciaTestes
{
    static readonly DescritorWindows Hitachi =
        new(3, Barramento.Usb, "", "Hitachi HTS543216A7A384", "", 160_041_885_696UL, false);

    [Fact]
    public void Leitura_do_Hitachi_e_coerente()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi,
            LeitorHex.Ler("hitachi160-identify.hex"),
            LeitorHex.Ler("hitachi160-valores.hex"),
            LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.True(c.Coerente);
        Assert.Empty(c.Motivos);
    }

    [Fact]
    public void Valores_do_terceiro_disco_com_limites_do_Seagate_sao_incoerentes()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi with { Produto = "", Bytes = 0 },
            null,
            LeitorHex.Ler("terceiro-valores.hex"),
            LeitorHex.Ler("seagate500-limites.hex"));
        Assert.False(c.Coerente);
        Assert.Contains("Itens sem limite: 0B, C4, C8.", c.Motivos);
        Assert.Contains("Limites sem item: B8, BB, BC, BD, BE, BF, FE.", c.Motivos);
    }

    [Fact]
    public void Bloco_de_valores_corrompido_e_incoerente()
    {
        var valores = LeitorHex.Ler("hitachi160-valores.hex");
        valores[40] ^= 0xFF;
        var c = VerificadorDeCoerencia.Conferir(Hitachi, null, valores, LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.Contains("Bloco de valores com soma de verificação errada.", c.Motivos);
    }

    [Fact]
    public void Bloco_zerado_e_incoerente()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi, null, new byte[512], new byte[512]);
        Assert.Contains("Bloco de valores vazio.", c.Motivos);
        Assert.Contains("Bloco de limites vazio.", c.Motivos);
    }

    [Fact]
    public void Nome_do_Windows_de_outro_disco_e_apontado()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi with { Produto = "ST500VT0", Bytes = 500_107_862_016UL },
            LeitorHex.Ler("hitachi160-identify.hex"),
            LeitorHex.Ler("hitachi160-valores.hex"),
            LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.Contains("Capacidade informada pelo disco difere da que o Windows vê.", c.Motivos);
        Assert.Contains("Modelo informado pelo disco não bate com o nome que o Windows guarda.", c.Motivos);
    }

    [Fact]
    public void Bloco_de_valores_nao_lido_nunca_e_coerente()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi,
            LeitorHex.Ler("hitachi160-identify.hex"), null, LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.False(c.Coerente);
        Assert.Equal(["Bloco de valores não lido."], c.Motivos);
    }

    [Fact]
    public void Bloco_de_limites_nao_lido_nunca_e_coerente()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi,
            LeitorHex.Ler("hitachi160-identify.hex"), LeitorHex.Ler("hitachi160-valores.hex"), null);
        Assert.False(c.Coerente);
        Assert.Equal(["Bloco de limites não lido."], c.Motivos);
    }

    [Fact]
    public void Identidade_com_soma_errada_e_apontada()
    {
        var identify = LeitorHex.Ler("hitachi160-identify.hex");
        Assert.Equal(0xA5, identify[510]);   // o arquivo de teste traz soma de verificação
        identify[20] ^= 0xFF;
        var c = VerificadorDeCoerencia.Conferir(Hitachi, identify,
            LeitorHex.Ler("hitachi160-valores.hex"), LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.Contains("Identidade com soma de verificação errada.", c.Motivos);
    }

    [Fact]
    public void Valores_com_tamanho_inesperado_nao_lancam()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi, null, new byte[100], LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.False(c.Coerente);
        Assert.Contains("Bloco de valores com tamanho inesperado.", c.Motivos);
    }

    [Fact]
    public void Limites_com_tamanho_inesperado_nao_lancam()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi, null, LeitorHex.Ler("hitachi160-valores.hex"), new byte[100]);
        Assert.False(c.Coerente);
        Assert.Contains("Bloco de limites com tamanho inesperado.", c.Motivos);
    }

    [Fact]
    public void Identidade_com_tamanho_inesperado_nao_lanca()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi, new byte[100],
            LeitorHex.Ler("hitachi160-valores.hex"), LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.False(c.Coerente);
        Assert.Contains("Identidade com tamanho inesperado.", c.Motivos);
    }

    [Fact]
    public void Motivos_de_soma_errada_saem_na_ordem_valores_limites_identidade()
    {
        var identify = LeitorHex.Ler("hitachi160-identify.hex");
        var valores = LeitorHex.Ler("hitachi160-valores.hex");
        var limites = LeitorHex.Ler("hitachi160-limites.hex");
        identify[20] ^= 0xFF;
        valores[40] ^= 0xFF;
        limites[40] ^= 0xFF;
        var c = VerificadorDeCoerencia.Conferir(Hitachi, identify, valores, limites);
        var m = c.Motivos.ToList();
        var v = m.IndexOf("Bloco de valores com soma de verificação errada.");
        var l = m.IndexOf("Bloco de limites com soma de verificação errada.");
        var i = m.IndexOf("Identidade com soma de verificação errada.");
        Assert.True(v >= 0 && v < l && l < i, string.Join(" | ", m));
    }

    /// <summary>
    /// Copia do bloco com uma entrada a mais para cada codigo, na primeira entrada livre: byte 1 (limite, ou
    /// bandeiras) = 0 e bruto = <paramref name="bruto"/>. Soma refeita.
    /// </summary>
    internal static byte[] ComRepetido(byte[] original, ulong bruto, params byte[] codigos)
    {
        var bloco = (byte[])original.Clone();
        foreach (var codigo in codigos)
        {
            var livre = Enumerable.Range(0, 30).Select(i => 2 + i * 12).First(p => bloco[p] == 0);
            Array.Clear(bloco, livre, 12);
            bloco[livre] = codigo;
            bloco[livre + 3] = bloco[livre + 4] = 100;
            for (var k = 0; k < 6; k++) bloco[livre + 5 + k] = (byte)(bruto >> (8 * k));
        }
        byte soma = 0;
        for (var i = 0; i < 511; i++) soma += bloco[i];
        bloco[511] = (byte)(0x100 - soma);
        return bloco;
    }

    [Fact]
    public void Item_repetido_no_bloco_de_valores_e_incoerente()
    {
        var valores = LeitorHex.Ler("hitachi160-valores.hex");
        Assert.Equal(1, Enumerable.Range(0, 30).Count(i => valores[2 + i * 12] == 0x05));
        var c = VerificadorDeCoerencia.Conferir(Hitachi, LeitorHex.Ler("hitachi160-identify.hex"),
            ComRepetido(valores, 500, 0xC5, 0x05), LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.False(c.Coerente);
        Assert.Equal(["Item repetido na leitura: 05, C5."], c.Motivos);
    }

    [Fact]
    public void Limite_repetido_no_bloco_de_limites_e_incoerente()
    {
        var c = VerificadorDeCoerencia.Conferir(Hitachi, LeitorHex.Ler("hitachi160-identify.hex"),
            LeitorHex.Ler("hitachi160-valores.hex"), ComRepetido(LeitorHex.Ler("hitachi160-limites.hex"), 0, 0x05));
        Assert.False(c.Coerente);
        Assert.Equal(["Limite repetido na leitura: 05."], c.Motivos);
    }

    const string MotivoDeModelo ="Modelo informado pelo disco não bate com o nome que o Windows guarda.";

    /// <summary>Identify do Hitachi com o modelo trocado (palavras 27-46, bytes de cada par trocados) e a soma refeita.</summary>
    static byte[] IdentifyComModelo(string modelo)
    {
        var bloco = LeitorHex.Ler("hitachi160-identify.hex");
        var texto = modelo.PadRight(40);
        for (var i = 0; i < 20; i++)
        {
            bloco[54 + i * 2] = (byte)texto[i * 2 + 1];
            bloco[54 + i * 2 + 1] = (byte)texto[i * 2];
        }
        byte soma = 0;
        for (var i = 0; i < 511; i++) soma += bloco[i];
        bloco[511] = (byte)(0x100 - soma);
        return bloco;
    }

    static Coerencia ConferirNome(string fabricante, string produto, string modelo) =>
        VerificadorDeCoerencia.Conferir(
            new DescritorWindows(3, Barramento.Usb, fabricante, produto, "", 0, false),
            IdentifyComModelo(modelo),
            LeitorHex.Ler("hitachi160-valores.hex"), LeitorHex.Ler("hitachi160-limites.hex"));

    [Theory]
    [InlineData("ST500VT0", "", "ST500VT000-1DK142")]
    [InlineData("WDC", "WD2500BEVT-75ZCT", "WDC WD2500BEVT-75ZCT2")]
    [InlineData("wdc", "wd2500bevt-75zct", "WDC WD2500BEVT-75ZCT2")]
    [InlineData("ATA", "ST500VT000-1DK142", "ST500VT000-1DK142")]
    public void Nome_do_Windows_com_fabricante_e_produto_concatenados_e_coerente(string fab, string produto, string modelo)
    {
        Assert.DoesNotContain(MotivoDeModelo, ConferirNome(fab, produto, modelo).Motivos);
    }

    [Fact]
    public void Fabricante_e_produto_de_outro_disco_apontam_modelo_diferente()
    {
        Assert.Contains(MotivoDeModelo, ConferirNome("WDC", "WD2500BEVT-75ZCT", "ST500VT000-1DK142").Motivos);
    }

    [Fact]
    public void Fabricante_ATA_com_produto_de_outro_disco_aponta_modelo_diferente()
    {
        Assert.Contains(MotivoDeModelo, ConferirNome("ATA", "WDC WD2500BEVT-7", "ST500VT000-1DK142").Motivos);
    }

    [Fact]
    public void Modelo_vazio_nunca_bate_com_o_nome_do_Windows()
    {
        Assert.Contains(MotivoDeModelo, ConferirNome("ATA", "ST500VT000-1DK142", "").Motivos);
    }

    [Fact]
    public void Nome_do_Windows_vazio_pula_a_conferencia_do_modelo()
    {
        Assert.DoesNotContain(MotivoDeModelo, ConferirNome("", "", "ST500VT000-1DK142").Motivos);
    }
}
