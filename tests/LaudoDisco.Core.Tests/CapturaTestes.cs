using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Importacao;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Tests;

public class CapturaTestes
{
    // ---- de onde veio a leitura: uma regra so, para a janela e para a sonda ----

    [Theory]
    [InlineData("CrystalDiskInfo 9.7.0 x64", OrigemDaLeitura.RelatorioImportado)]
    [InlineData("CrystalDiskInfo", OrigemDaLeitura.RelatorioImportado)]
    [InlineData("crystaldiskinfo 8.17.14", OrigemDaLeitura.RelatorioImportado)]
    [InlineData("CRYSTALDISKINFO 9", OrigemDaLeitura.RelatorioImportado)]
    [InlineData("sonda", OrigemDaLeitura.Direta)]
    [InlineData("laudo-de-disco", OrigemDaLeitura.Direta)]
    [InlineData("", OrigemDaLeitura.Direta)]
    [InlineData("Programa do CrystalDiskInfo", OrigemDaLeitura.Direta)]
    public void A_origem_vem_do_programa_que_fez_a_leitura(string programa, OrigemDaLeitura esperada) =>
        Assert.Equal(esperada, Captura.Nova(programa, DateTimeOffset.UnixEpoch, []).Origem);

    [Fact]
    public void Captura_sem_programa_no_arquivo_e_leitura_direta() =>
        Assert.Equal(OrigemDaLeitura.Direta, Captura.DeJson("{\"discos\":[]}").Origem);

    [Fact]
    public void O_relatorio_importado_e_a_conversao_dele_tem_a_mesma_origem_e_a_origem_nao_vai_para_o_arquivo()
    {
        var relatorio = RelatorioCrystalDiskInfo.Ler(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", "hd2.txt")));
        Assert.Equal(OrigemDaLeitura.RelatorioImportado, relatorio.Origem);
        var json = relatorio.ParaJson();
        Assert.DoesNotContain("\"origem\"", json);
        Assert.Equal(OrigemDaLeitura.RelatorioImportado, Captura.DeJson(json).Origem);
    }

    [Fact]
    public void Json_vai_e_volta_igual()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var captura = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste");
        var volta = Captura.DeJson(captura.ParaJson());
        Assert.Equal(captura.ParaJson(), volta.ParaJson());
        Assert.Equal(1, volta.Formato);
        Assert.Equal(Environment.OSVersion.VersionString, volta.Sistema);
        Assert.Equal(captura.Versao, volta.Versao);
        Assert.Equal(captura.Discos[0].DuracaoMs, volta.Discos[0].DuracaoMs);
    }

    [Theory]
    [InlineData("{}", "falta a lista de discos")]
    [InlineData("{\"programa\":\"x\",\"discos\":null}", "falta a lista de discos")]
    [InlineData("{\"discos\":[null]}", "o disco 1 está vazio")]
    [InlineData("{\"programa\":\"x\",\"discos\":[{}]}", "o disco 1 não traz o campo windows")]
    [InlineData("{\"discos\":[{\"windows\":{},\"erros\":[]}]}", "o disco 1 não traz o campo coerencia")]
    [InlineData("{\"discos\":[{\"windows\":{},\"coerencia\":{\"coerente\":true},\"erros\":[]}]}",
        "o disco 1 não traz o campo coerencia.motivos")]
    [InlineData("{\"discos\":[{\"windows\":{},\"coerencia\":{\"coerente\":true,\"motivos\":[]}}]}",
        "o disco 1 não traz o campo erros")]
    [InlineData("{\"discos\":[{\"windows\":{},\"coerencia\":{\"coerente\":true,\"motivos\":[]},\"erros\":[null]}]}",
        "o disco 1 tem um erro vazio")]
    public void Arquivo_incompleto_e_recusado_dizendo_o_que_falta(string json, string falta)
    {
        var erro = Assert.Throws<FormatException>(() => Captura.DeJson(json));
        Assert.Equal($"O arquivo de leitura está incompleto: {falta}.", erro.Message);
    }

    [Theory]
    [InlineData("identify", "ZZ")]
    [InlineData("smartValores", "ABC")]
    [InlineData("smartLimites", "0G")]
    [InlineData("nvmeIdentify", "0x00")]
    [InlineData("nvmeSaude", "12 34")]
    public void Bloco_que_nao_e_hexadecimal_valido_e_recusado_dizendo_qual(string campo, string valor)
    {
        var json = "{\"discos\":[{\"windows\":{},\"coerencia\":{\"coerente\":true,\"motivos\":[]},\"erros\":[]," +
                   $"\"{campo}\":\"{valor}\"}}]}}";
        var erro = Assert.Throws<FormatException>(() => Captura.DeJson(json));
        Assert.Equal(
            $"O arquivo de leitura está incompleto: o bloco {campo} do disco 1 não é hexadecimal válido.", erro.Message);
    }

    [Fact]
    public void Bloco_hexadecimal_curto_carrega_porque_o_tamanho_e_conferido_depois()
    {
        const string json = "{\"discos\":[{\"windows\":{},\"coerencia\":{\"coerente\":true,\"motivos\":[]},\"erros\":[]," +
                            "\"identify\":\"00ff\",\"smartValores\":\"\"}]}";
        var disco = Captura.DeJson(json).Discos[0];
        Assert.Equal("00ff", disco.Identify);
    }

    [Fact]
    public void Bloco_ruim_do_segundo_disco_cita_o_indice_dele()
    {
        const string ok = "{\"windows\":{},\"coerencia\":{\"coerente\":true,\"motivos\":[]},\"erros\":[]";
        var erro = Assert.Throws<FormatException>(() => Captura.DeJson($"{{\"discos\":[{ok}}},{ok},\"nvmeSaude\":\"1\"}}]}}"));
        Assert.Equal(
            "O arquivo de leitura está incompleto: o bloco nvmeSaude do disco 2 não é hexadecimal válido.", erro.Message);
    }

    [Theory]
    [InlineData("rodada-1.json")]
    [InlineData("rodada-2.json")]
    [InlineData("rodada-3.json")]
    public void As_capturas_reais_continuam_carregando(string nome)
    {
        var caminho = Path.Combine(AppContext.BaseDirectory, "Dados", "capturas", nome);
        Assert.NotEmpty(Captura.DeJson(File.ReadAllText(caminho)).Discos);
    }

    [Fact]
    public void Lista_de_discos_vazia_carrega()
    {
        Assert.Empty(Captura.DeJson("{\"programa\":\"x\",\"discos\":[]}").Discos);
    }

    [Fact]
    public void Captura_antiga_sem_os_campos_opcionais_carrega()
    {
        // Formato antigo: sem versao, sistema, naoEhDisco, duracaoMs, e erro sem canal nem detalhe.
        const string json = """
            {
              "formato": 1,
              "programa": "sonda",
              "lidoEm": "2026-12-07T10:00:00+00:00",
              "discos": [
                {
                  "windows": { "indice": 0, "barramento": "Usb", "fabricante": "", "produto": "Disco",
                               "serie": "SERIE-TROCADA-0001", "bytes": 0, "removivel": false },
                  "canal": null,
                  "estadoGeral": "Desconhecido",
                  "coerencia": { "coerente": false, "motivos": ["Bloco de valores não lido."] },
                  "erros": [ { "etapa": "Identificar", "codigoWindows": 5, "mensagem": "Acesso negado." } ]
                }
              ]
            }
            """;
        var captura = Captura.DeJson(json);
        var disco = Assert.Single(captura.Discos);
        Assert.False(disco.NaoEhDisco);
        Assert.Equal(0, disco.DuracaoMs);
        Assert.Null(disco.Erros[0].Canal);
        Assert.Null(captura.Versao);
    }

    [Fact]
    public void Captura_antiga_sem_o_campo_abre_e_captura_com_avaliacao_vai_e_volta()
    {
        // Antiga: as capturas reais nao tem o campo.
        var caminho = Path.Combine(AppContext.BaseDirectory, "Dados", "capturas", "rodada-1.json");
        Assert.All(Captura.DeJson(File.ReadAllText(caminho)).Discos, d => Assert.Null(d.Avaliacao));

        var superficie = new ResultadoDaSuperficie(
            FimDaSuperficie.Cancelada, 1_000, 375, 10, 2, 1, 1,
            [
                EstadoDoBloco.NaoLido, EstadoDoBloco.Bom, EstadoDoBloco.Lento,
                EstadoDoBloco.ComErro, EstadoDoBloco.SemResposta, EstadoDoBloco.Bom,
            ],
            3_600.5, 120, true, 47);
        var avaliacao = new ResultadoDaAvaliacao(
            new DateTimeOffset(2026, 12, 8, 15, 30, 0, TimeSpan.FromHours(-3)), ResultadoDoAutoteste.NaoTerminou,
            superficie, [new Variacao("pendentes", 0, 8), new Variacao("erros-de-cabo", 31, 47)], false);
        var disco = DiscoDeTeste.Hitachi160() with { Avaliacao = avaliacao };
        var captura = Captura.Nova("teste", DateTimeOffset.UnixEpoch, [disco]);

        var json = captura.ParaJson();
        Assert.Contains("\"mapa\": \"012341\"", json);
        Assert.Contains("\"autoteste\": \"NaoTerminou\"", json);
        Assert.Contains("\"fim\": \"Cancelada\"", json);

        var volta = Captura.DeJson(json);
        Assert.Equal(json, volta.ParaJson());
        var lida = volta.Discos[0].Avaliacao!;
        Assert.Equal(superficie.Mapa, lida.Superficie!.Mapa);
        Assert.Equal(superficie with { Mapa = lida.Superficie.Mapa }, lida.Superficie);
        Assert.Equal(avaliacao.Variacoes, lida.Variacoes);
        Assert.Equal(avaliacao.TerminouEm, lida.TerminouEm);
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, lida.Autoteste);
        Assert.False(lida.DiscoTrocado);

        // A avaliacao nao traz serie, e a copia sem series a mantem.
        Assert.Same(avaliacao, captura.SemSeries().Discos[0].Avaliacao);
    }

    [Fact]
    public void Sem_leitura_de_depois_vai_e_volta_e_avaliacao_antiga_sem_o_campo_carrega_como_falso()
    {
        var avaliacao = new ResultadoDaAvaliacao(
            DateTimeOffset.UnixEpoch, ResultadoDoAutoteste.Passou, null, [], false, SemLeituraDeDepois: true);
        var json = Captura.Nova("teste", DateTimeOffset.UnixEpoch, [DiscoDeTeste.Hitachi160() with { Avaliacao = avaliacao }])
            .ParaJson();
        Assert.Contains("\"semLeituraDeDepois\": true", json);
        var volta = Captura.DeJson(json);
        Assert.True(volta.Discos[0].Avaliacao!.SemLeituraDeDepois);
        Assert.Equal(json, volta.ParaJson());

        // Uma avaliacao gravada antes do campo existir: carrega como falso.
        var antiga = System.Text.RegularExpressions.Regex.Replace(json, @",\s*""semLeituraDeDepois"": true", "");
        Assert.DoesNotContain("semLeituraDeDepois", antiga);
        var lida = Captura.DeJson(antiga).Discos[0].Avaliacao!;
        Assert.False(lida.SemLeituraDeDepois);
        Assert.False(lida.DiscoTrocado);
    }

    [Theory]
    [InlineData("\"mapa\": \"0125\"")]
    [InlineData("\"mapa\": \"01a\"")]
    [InlineData("\"mapa\": 3")]
    public void Mapa_com_digito_que_nao_e_estado_e_recusado(string mapa)
    {
        var json = Captura.Nova("teste", DateTimeOffset.UnixEpoch, [DiscoDeTeste.Hitachi160() with
            {
                Avaliacao = new ResultadoDaAvaliacao(
                    DateTimeOffset.UnixEpoch, ResultadoDoAutoteste.Passou,
                    new ResultadoDaSuperficie(
                        FimDaSuperficie.Completa, 1, 1, 0, 0, 0, 0, [EstadoDoBloco.Bom], 1, 0, false, null),
                    [], false),
            }]).ParaJson().Replace("\"mapa\": \"1\"", mapa, StringComparison.Ordinal);
        Assert.Contains(mapa, json);
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => Captura.DeJson(json));
    }

    [Fact]
    public void Json_usa_camelCase_e_enums_como_texto()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var json = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").ParaJson();
        Assert.Contains("\"formato\": 1", json);
        Assert.Contains("\"estadoGeral\": \"Bom\"", json);
        Assert.Contains("\"barramento\": \"Usb\"", json);
        Assert.Contains("\"sistema\": ", json);
        Assert.Contains("\"versao\": ", json);
        Assert.Contains("\"duracaoMs\": ", json);
    }

    [Fact]
    public void SemSeries_troca_a_serie_no_bloco_e_no_descritor()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "ABC123");
        var limpa = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").SemSeries();
        Assert.Equal("SERIE-TROCADA-0001", limpa.Discos[0].Windows.Serie);
        Assert.DoesNotContain("ABC123", limpa.ParaJson());
        var id = IdentidadeAta.Ler(Convert.FromHexString(limpa.Discos[0].Identify!));
        Assert.Equal("SERIE-TROCADA-0001", id.Serie);
    }

    [Fact]
    public void SemSeries_numera_pela_posicao_do_disco()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "AAA")
            .ComDisco(7, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "BBB");
        var limpa = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").SemSeries();
        Assert.Equal("SERIE-TROCADA-0001", limpa.Discos[0].Windows.Serie);
        Assert.Equal("SERIE-TROCADA-0002", limpa.Discos[1].Windows.Serie);
        Assert.Equal("SERIE-TROCADA-0002",
            IdentidadeAta.Ler(Convert.FromHexString(limpa.Discos[1].Identify!)).Serie);
    }

    const string SerieDoWindows = "SN-WINDOWS-FALSA-77";

    static void AssertSemTextoNemHex(string json, string serie)
    {
        Assert.DoesNotContain(serie, json);
        Assert.DoesNotContain(Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes(serie)), json);
    }

    [Fact]
    public void SemSeries_de_disco_nvme_nao_deixa_a_serie_nem_em_texto_nem_em_hexadecimal()
    {
        var saude = LeitorHex.Ler("x15-saude.hex");
        System.Text.Encoding.ASCII.GetBytes(SerieDoWindows).CopyTo(saude, 300);   // copia num bloco que nao e identidade
        var canal = CanalFalso.Nvme("nvme", AnonimizadorTestes.BlocoNvmeComCopias(), saude);
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Nvme, canal, serieWindows: SerieDoWindows);
        var captura = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste");
        var d = captura.Discos[0];
        captura = captura with
        {
            Discos =
            [
                d with
                {
                    Windows = d.Windows with { Produto = "Ponte " + AnonimizadorTestes.SerieFalsa },
                    Erros =
                    [
                        new ErroRegistrado("NvmeSaude", 0, "Falha com " + SerieDoWindows + ".", "nvme",
                            "inicio=" + Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes(AnonimizadorTestes.SerieFalsa))),
                    ],
                },
            ],
        };
        Assert.Contains(AnonimizadorTestes.SerieFalsa, captura.ParaJson());

        var json = captura.SemSeries().ParaJson();

        AssertSemTextoNemHex(json, AnonimizadorTestes.SerieFalsa);
        AssertSemTextoNemHex(json, SerieDoWindows);
        Assert.Contains("Ponte SERIE-TROCADA-0001", json);
        Assert.Contains("Falha com SERIE-TROCADA-0001.", json);
        Assert.Contains("\"canal\": \"nvme\"", json);
    }

    [Fact]
    public void SemSeries_de_disco_ata_nao_deixa_a_serie_em_hexadecimal()
    {
        var valores = LeitorHex.Ler("hitachi160-valores.hex");
        System.Text.Encoding.ASCII.GetBytes(AnonimizadorTestes.SerieFalsa).CopyTo(valores, 400);
        var canal = CanalFalso.Hitachi160("sat12")
            .ComBloco("Identificar", AnonimizadorTestes.BlocoAtaComCopias())
            .ComBloco("SmartLerValores", valores);
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, canal, serieWindows: SerieDoWindows);
        var captura = new LeitorDeDiscos(fabrica, TimeProvider.System, (_, _, _, _) => new Coerencia(true, []))
            .LerTudo("teste");
        Assert.Contains(Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes(AnonimizadorTestes.SerieFalsa)),
            captura.ParaJson());

        var limpa = captura.SemSeries();
        var json = limpa.ParaJson();

        AssertSemTextoNemHex(json, AnonimizadorTestes.SerieFalsa);
        AssertSemTextoNemHex(json, SerieDoWindows);
        AnonimizadorTestes.AssertSemSerie(Convert.FromHexString(limpa.Discos[0].Identify!));
        Assert.Equal(0, Convert.FromHexString(limpa.Discos[0].Identify!).Sum(b => (int)b) % 256);
    }

    static Captura CapturaComSerieNoBlocoSmart(string serieWindows, string textoNoBloco)
    {
        var valores = LeitorHex.Ler("hitachi160-valores.hex");
        System.Text.Encoding.ASCII.GetBytes(textoNoBloco).CopyTo(valores, 400);   // area de fabricante
        byte soma = 0;
        for (var i = 0; i < 511; i++) soma += valores[i];
        valores[511] = (byte)(0x100 - soma);
        Assert.True(BlocoSmart.SomaConfere(valores));
        var limites = LeitorHex.Ler("hitachi160-limites.hex");
        System.Text.Encoding.ASCII.GetBytes(textoNoBloco).CopyTo(limites, 400);
        soma = 0;
        for (var i = 0; i < 511; i++) soma += limites[i];
        limites[511] = (byte)(0x100 - soma);
        var canal = CanalFalso.Hitachi160("sat12").ComBloco("SmartLerValores", valores).ComBloco("SmartLerLimites", limites);
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, canal, serieWindows: serieWindows);
        return new LeitorDeDiscos(fabrica, TimeProvider.System, (_, _, _, _) => new Coerencia(true, [])).LerTudo("teste");
    }

    [Fact]
    public void SemSeries_mantem_a_soma_do_bloco_smart_valida()
    {
        var limpa = CapturaComSerieNoBlocoSmart("SERIEFALSA9", "SERIEFALSA9").SemSeries();
        foreach (var hex in new[] { limpa.Discos[0].SmartValores!, limpa.Discos[0].SmartLimites! })
        {
            var bloco = Convert.FromHexString(hex);
            Assert.True(BlocoSmart.SomaConfere(bloco));
            Assert.DoesNotContain("SERIEFALSA9", System.Text.Encoding.ASCII.GetString(bloco));
        }
    }

    [Fact]
    public void Serie_curta_do_windows_nao_e_varrida_nos_blocos_mas_e_trocada_no_campo()
    {
        var antes = CapturaComSerieNoBlocoSmart("0000", "0000");
        var depois = antes.SemSeries();
        Assert.Equal(antes.Discos[0].SmartValores, depois.Discos[0].SmartValores);
        Assert.Equal(antes.Discos[0].SmartLimites, depois.Discos[0].SmartLimites);
        Assert.Equal("SERIE-TROCADA-0001", depois.Discos[0].Windows.Serie);
    }

    [Fact]
    public void Serie_do_windows_com_oito_caracteres_e_varrida_nos_blocos()
    {
        var depois = CapturaComSerieNoBlocoSmart("ABCD1234", "ABCD1234").SemSeries();
        var bloco = Convert.FromHexString(depois.Discos[0].SmartValores!);
        Assert.DoesNotContain("ABCD1234", System.Text.Encoding.ASCII.GetString(bloco));
        Assert.True(BlocoSmart.SomaConfere(bloco));
    }
}
