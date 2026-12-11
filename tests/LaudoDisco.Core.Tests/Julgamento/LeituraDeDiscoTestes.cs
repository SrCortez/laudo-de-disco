using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests.Julgamento;

public class LeituraDeDiscoTestes
{
    [Fact]
    public void Leitura_do_Hitachi160_casa_item_e_limite_pelo_codigo()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Hitachi160(), OrigemDaLeitura.Direta);
        Assert.Equal(TipoDeDisco.Hd, leitura.Tipo);
        Assert.Equal(FamiliaDeFabricante.Hitachi, leitura.Familia);
        Assert.Equal(FormatoFisico.Polegadas25, leitura.Formato);
        Assert.Equal(19, leitura.Itens.Count);
        Assert.Equal((byte)5, leitura.Item(0x05)!.Limite);
        Assert.Equal(2_405_980UL, leitura.Item(0xC1)!.Bruto);
        Assert.True(leitura.LimitesLidos);
    }

    [Fact]
    public void Item_sem_limite_fica_com_limite_nulo()
    {
        // valores do terceiro disco com limites do Seagate: 0B, C4 e C8 nao tem limite
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Misturado(), OrigemDaLeitura.Direta);
        Assert.Null(leitura.Item(0x0B)!.Limite);
        Assert.False(leitura.Coerente);
    }

    [Fact]
    public void Sem_bloco_de_limites_LimitesLidos_e_falso()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Hitachi160() with { SmartLimites = null }, OrigemDaLeitura.Direta);
        Assert.False(leitura.LimitesLidos);
        Assert.All(leitura.Itens, i => Assert.Null(i.Limite));
    }

    [Fact]
    public void Seagate_tem_familia_bytes_e_origem_pela_identidade()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Seagate500(), OrigemDaLeitura.RelatorioImportado);
        Assert.Equal(OrigemDaLeitura.RelatorioImportado, leitura.Origem);
        Assert.Equal("ST500VT000-1DK142", leitura.Modelo);
        Assert.Equal(FamiliaDeFabricante.Seagate, leitura.Familia);
        Assert.Equal(TipoDeDisco.Hd, leitura.Tipo);
        Assert.Equal(IdentidadeAta.Ler(LeitorHex.Ler("seagate500-identify.hex")).Setores * 512, leitura.Bytes);
        Assert.Equal(EstadoGeralSmart.Desconhecido, leitura.EstadoGeral);
        Assert.Null(leitura.Saude);
        Assert.True(leitura.Coerente);
        Assert.Empty(leitura.MotivosDeIncoerencia);
        Assert.False(leitura.NaoEhDisco);
    }

    [Fact]
    public void St2000_e_coerente_e_traz_o_estado_geral_Bom()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.St2000(), OrigemDaLeitura.Direta);
        Assert.True(leitura.Coerente);
        Assert.Equal(EstadoGeralSmart.Bom, leitura.EstadoGeral);
        Assert.Equal(FamiliaDeFabricante.Seagate, leitura.Familia);
        Assert.NotEmpty(leitura.Itens);
        Assert.True(leitura.LimitesLidos);
    }

    [Fact]
    public void Tipo_e_SsdSata_quando_a_identidade_diz_que_nao_gira()
    {
        var identify = LeitorHex.Ler("hitachi160-identify.hex");
        identify[217 * 2] = 0x01;     // palavra 217 = 1: taxa de rotacao "SSD"
        identify[217 * 2 + 1] = 0x00;
        var disco = DiscoDeTeste.Hitachi160() with { Identify = Convert.ToHexString(identify) };
        Assert.Equal(TipoDeDisco.SsdSata, LeituraDeDisco.De(disco, OrigemDaLeitura.Direta).Tipo);
    }

    [Fact]
    public void Nvme_vem_do_bloco_de_saude_e_da_identidade()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.X15(), OrigemDaLeitura.Direta);
        Assert.Equal(TipoDeDisco.Nvme, leitura.Tipo);
        Assert.Equal("X15 Lite SSD 512GB", leitura.Modelo);
        Assert.Equal(FamiliaDeFabricante.Desconhecida, leitura.Familia);
        Assert.Equal(FormatoFisico.NaoInformado, leitura.Formato);
        Assert.Equal(512_110_190_592UL, leitura.Bytes);
        Assert.Empty(leitura.Itens);
        Assert.False(leitura.LimitesLidos);
        Assert.NotNull(leitura.Saude);
        Assert.Equal(16, leitura.Saude!.VidaUsadaPercentual);   // "Percentage Used" 0x10 do relatorio
        Assert.True(leitura.Coerente);
        Assert.False(leitura.NaoEhDisco);
    }

    [Fact]
    public void Nvme_Micron_tem_modelo_proprio()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Micron256(), OrigemDaLeitura.Direta);
        Assert.Equal(TipoDeDisco.Nvme, leitura.Tipo);
        Assert.Equal("MTFDHBL256TDQ", leitura.Modelo);
        Assert.Equal(256_060_514_304UL, leitura.Bytes);
    }

    [Fact]
    public void Nvme_sem_bloco_de_saude_continua_Nvme_com_saude_nula()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.X15() with { NvmeSaude = null }, OrigemDaLeitura.Direta);
        Assert.Equal(TipoDeDisco.Nvme, leitura.Tipo);
        Assert.Null(leitura.Saude);
        Assert.Equal("X15 Lite SSD 512GB", leitura.Modelo);
    }

    [Fact]
    public void Bloco_de_saude_Nvme_de_tamanho_errado_vira_saude_nula_sem_lancar()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.X15() with { NvmeSaude = "00FF" }, OrigemDaLeitura.Direta);
        Assert.Equal(TipoDeDisco.Nvme, leitura.Tipo);
        Assert.Null(leitura.Saude);
    }

    [Fact]
    public void Blocos_ata_de_tamanho_errado_ou_ilegiveis_contam_como_ausentes_sem_lancar()
    {
        var hitachi = DiscoDeTeste.Hitachi160();
        var leitura = LeituraDeDisco.De(
            hitachi with { SmartValores = "00FF", SmartLimites = "NAO-E-HEX", Identify = "ABC" }, OrigemDaLeitura.Direta);
        Assert.Empty(leitura.Itens);
        Assert.False(leitura.LimitesLidos);
        Assert.Equal("Hitachi HTS543216A7A384", leitura.Modelo);   // sem identidade: nome do Windows
        Assert.Equal(hitachi.Windows.Bytes, leitura.Bytes);
        Assert.Equal(FormatoFisico.NaoInformado, leitura.Formato);
    }

    [Fact]
    public void Sem_identidade_e_sem_saude_o_modelo_e_o_nome_do_Windows_com_fabricante_e_produto()
    {
        var windows = new DescritorWindows(7, Barramento.Sata, "WDC", "WD2500BEVT-75ZCT", "SERIE-TROCADA-0001", 250_059_350_016UL, false);
        var disco = new DiscoCapturado(windows, null, null, null, null, EstadoGeralSmart.Desconhecido, null, null,
            new Coerencia(false, [ClassificadorDeAparelho.MotivoSemIdentidade]), []);
        var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);
        Assert.Equal("WDC WD2500BEVT-75ZCT", leitura.Modelo);
        Assert.Equal(FamiliaDeFabricante.WesternDigital, leitura.Familia);
        Assert.Empty(leitura.Itens);
        Assert.Equal(250_059_350_016UL, leitura.Bytes);
        Assert.False(leitura.Coerente);
        Assert.False(leitura.NaoEhDisco);   // sem erros de recusa: e disco com falha de leitura
        Assert.Equal([ClassificadorDeAparelho.MotivoSemIdentidade], leitura.MotivosDeIncoerencia);
    }

    [Fact]
    public void Captura_nova_com_NaoEhDisco_marcado_e_respeitada()
    {
        var disco = DiscoDeTeste.Hitachi160() with { NaoEhDisco = true };
        Assert.True(LeituraDeDisco.De(disco, OrigemDaLeitura.Direta).NaoEhDisco);
    }

    // As tres capturas antigas (07/12/2026) sao anteriores ao campo NaoEhDisco e ao motivo do classificador.

    static LeituraDeDisco DaRodada(string arquivo, Func<DiscoCapturado, bool> escolha) =>
        LeituraDeDisco.De(CapturaDeTeste.Carregar(arquivo).Discos.Single(escolha), OrigemDaLeitura.Direta);

    [Fact]
    public void Rodada1_leitor_BR25_UDISK_sem_midia_recebe_o_motivo_do_classificador()
    {
        var leitura = DaRodada("rodada-1.json", d => d.Windows.Fabricante == "BR25");
        Assert.True(leitura.NaoEhDisco);
        Assert.Equal([ClassificadorDeAparelho.MotivoSemMidia], leitura.MotivosDeIncoerencia);
        Assert.False(leitura.Coerente);
    }

    [Fact]
    public void Rodada2_adaptador_ainda_com_o_nome_do_disco_antigo_tambem_vira_sem_midia()
    {
        var leitura = DaRodada("rodada-2.json", d => d.Windows.Fabricante == "WDC");
        Assert.Equal("WDC WD2500BEVT-75ZCT", leitura.Modelo);
        Assert.True(leitura.NaoEhDisco);
        Assert.Equal([ClassificadorDeAparelho.MotivoSemMidia], leitura.MotivosDeIncoerencia);
    }

    [Fact]
    public void Rodada2_pendrive_Cruzer_Blade_recebe_o_motivo_de_pendrive()
    {
        var leitura = DaRodada("rodada-2.json", d => d.Windows.Produto == "Cruzer Blade");
        Assert.True(leitura.NaoEhDisco);
        Assert.Equal([ClassificadorDeAparelho.MotivoNaoEhDisco], leitura.MotivosDeIncoerencia);
        Assert.Contains("parece pendrive", leitura.MotivosDeIncoerencia[0]);
    }

    [Fact]
    public void Discos_de_verdade_das_capturas_antigas_nao_viram_NaoEhDisco()
    {
        var captura = CapturaDeTeste.Carregar("rodada-1.json");
        var leituras = captura.Discos
            .Where(d => d.Windows.Fabricante != "BR25")
            .Select(d => LeituraDeDisco.De(d, OrigemDaLeitura.Direta)).ToList();
        Assert.NotEmpty(leituras);
        Assert.All(leituras, l => Assert.False(l.NaoEhDisco));
        Assert.Contains(leituras, l => l.Tipo == TipoDeDisco.Nvme);
    }

    [Fact]
    public void CapturaDeTeste_avisa_quando_o_modelo_nao_existe()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => CapturaDeTeste.Disco("rodada-1.json", "NAO-EXISTE"));
        Assert.Contains("NAO-EXISTE", ex.Message);
        Assert.Contains("rodada-1.json", ex.Message);
    }

    [Fact]
    public void Fixtures_nao_trazem_serie_real()
    {
        Assert.StartsWith("SERIE-TROCADA-", IdentidadeAta.Ler(LeitorHex.Ler("seagate500-identify.hex")).Serie);
        Assert.Equal(new byte[8], LeitorHex.Ler("seagate500-identify.hex")[216..224]);   // WWN zerado
    }
}
