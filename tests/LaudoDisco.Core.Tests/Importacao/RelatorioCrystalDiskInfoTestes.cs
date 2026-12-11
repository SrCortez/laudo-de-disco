using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Importacao;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests.Importacao;

public class RelatorioCrystalDiskInfoTestes
{
    static string Relatorio(string nome) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", nome));

    /// <summary>Compara discos pelo JSON: os registros guardam listas, que o Equals de registro compara por referencia.</summary>
    static void MesmoDisco(DiscoCapturado esperado, DiscoCapturado atual) =>
        Assert.Equal(Json(esperado), Json(atual));

    static string Json(DiscoCapturado d) => Captura.Nova("teste", DateTimeOffset.UnixEpoch, [d]).ParaJson();

    static string Hex(string nome) => Convert.ToHexString(LeitorHex.Ler(nome));

    [Fact]
    public void Hd1_traz_quatro_discos_com_os_blocos_certos()
    {
        var captura = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        Assert.Equal(4, captura.Discos.Count);
        Assert.StartsWith("CrystalDiskInfo 9.9.5", captura.Programa);
        var hitachi = captura.Discos[3];
        Assert.Equal(Barramento.Usb, hitachi.Windows.Barramento);
        Assert.Equal(160_041_885_696UL, hitachi.Windows.Bytes);
        Assert.Equal(Hex("hitachi160-valores.hex"), hitachi.SmartValores);
        Assert.Equal(Hex("hitachi160-limites.hex"), hitachi.SmartLimites);
        Assert.Equal(Hex("hitachi160-identify.hex"), hitachi.Identify);   // mesmo bloco, mesma serie trocada (numero 1)
        Assert.True(hitachi.Coerencia.Coerente);
        var x15 = captura.Discos[0];
        Assert.Equal(Barramento.Nvme, x15.Windows.Barramento);
        Assert.Equal(Hex("x15-saude.hex"), x15.NvmeSaude);
        Assert.Equal(8192, x15.NvmeIdentify!.Length);                     // 4096 bytes em hexadecimal
    }

    [Fact]
    public void Identidades_dos_discos_conhecidos_batem_com_os_blocos_de_teste()
    {
        var hd1 = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        var st2000 = hd1.Discos[1];
        Assert.Equal(Barramento.Sata, st2000.Windows.Barramento);
        Assert.Equal(Hex("st2000-identify.hex"), st2000.Identify);
        Assert.Equal(3_907_029_168UL * 512, st2000.Windows.Bytes);

        var hd2 = RelatorioCrystalDiskInfo.Ler(Relatorio("hd2.txt"));
        var seagate = hd2.Discos[3];
        Assert.Equal(Barramento.Usb, seagate.Windows.Barramento);
        Assert.Equal(Hex("seagate500-identify.hex"), seagate.Identify);
        Assert.Equal(Hex("seagate500-valores.hex"), seagate.SmartValores);
        Assert.Equal(Hex("seagate500-limites.hex"), seagate.SmartLimites);
        Assert.Equal("SERIE-TROCADA-0003", seagate.Windows.Serie);
    }

    [Fact]
    public void Mesmo_disco_nos_dois_relatorios_tem_o_mesmo_bloco_de_identidade()
    {
        var hd1 = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        var hd2 = RelatorioCrystalDiskInfo.Ler(Relatorio("hd2.txt"));
        Assert.Equal(hd1.Discos[1].Identify, hd2.Discos[1].Identify);
        Assert.Equal(hd1.Discos[0].NvmeIdentify, hd2.Discos[0].NvmeIdentify);
        Assert.Equal(hd1.Discos[2].NvmeIdentify, hd2.Discos[2].NvmeIdentify);
    }

    [Fact]
    public void Nvme_importado_le_modelo_e_serie_trocada_depois_da_ida_e_volta()
    {
        var captura = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        var x15 = IdentidadeNvme.Ler(Convert.FromHexString(captura.Discos[0].NvmeIdentify!));
        Assert.Equal("X15 Lite SSD 512GB", x15.Modelo);
        Assert.Equal("SERIE-TROCADA-0004", x15.Serie);
        var micron = IdentidadeNvme.Ler(Convert.FromHexString(captura.Discos[2].NvmeIdentify!));
        Assert.Equal("MTFDHBL256TDQ", micron.Modelo);
        Assert.Equal("SERIE-TROCADA-0005", micron.Serie);
        Assert.Equal(0UL, captura.Discos[0].Windows.Bytes);
        Assert.True(captura.Discos[0].Coerencia.Coerente);
        Assert.Null(captura.Discos[0].Identify);
        Assert.Equal(Hex("micron256-saude.hex"), captura.Discos[2].NvmeSaude);
    }

    [Fact]
    public void Cabecalho_e_campos_do_windows_saem_dos_rotulos_em_ingles()
    {
        var captura = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        Assert.Equal(new DateTime(2026, 12, 7, 19, 13, 28), captura.LidoEm.DateTime);
        Assert.Contains("Windows 11", captura.Sistema);
        Assert.Equal(Captura.FormatoAtual, captura.Formato);
        var hitachi = captura.Discos[3];
        Assert.Equal(3, hitachi.Windows.Indice);
        Assert.Equal("Hitachi HTS543216A7A384", hitachi.Windows.Produto);
        Assert.Equal("", hitachi.Windows.Fabricante);
        Assert.False(hitachi.Windows.Removivel);
        Assert.Equal("SERIE-TROCADA-0001", hitachi.Windows.Serie);
        Assert.Equal("relatorio", hitachi.Canal);
        Assert.Equal(EstadoGeralSmart.Desconhecido, hitachi.EstadoGeral);
        Assert.Equal(0, hitachi.DuracaoMs);
        Assert.Empty(hitachi.Erros);
        Assert.Equal(Barramento.Sata, captura.Discos[1].Windows.Barramento);
    }

    [Fact]
    public void Relatorio_importado_e_julgado_pelo_mesmo_motor()
    {
        var captura = RelatorioCrystalDiskInfo.Ler(Relatorio("hd2.txt"));
        var julgador = new Julgador(ArquivoDeRegras.Padrao());
        var seagate = julgador.Julgar(LeituraDeDisco.De(captura.Discos[3], OrigemDaLeitura.RelatorioImportado));
        Assert.Equal(Veredito.NaoUsar, seagate.Veredito);
        Assert.Contains(seagate.Achados, a => a.Motivo.Contains("4.149"));
        var st2000 = julgador.Julgar(LeituraDeDisco.De(captura.Discos[1], OrigemDaLeitura.RelatorioImportado));
        Assert.Equal(Veredito.UsarComRessalvas, st2000.Veredito);         // so pela falta do autodiagnostico geral
        Assert.Single(st2000.Achados, a => a.Nivel == Nivel.Ressalva);
    }

    [Fact]
    public void Relatorio_cortado_importa_os_discos_inteiros_e_registra_o_que_faltou()
    {
        var captura = RelatorioCrystalDiskInfo.Ler(Relatorio("cortado.txt"));
        Assert.Equal(4, captura.Discos.Count);
        Assert.NotNull(captura.Discos[1].SmartLimites);
        var ultimo = captura.Discos[3];
        Assert.Null(ultimo.SmartValores);
        Assert.Null(ultimo.SmartLimites);
        Assert.NotNull(ultimo.Identify);
        Assert.Contains(ultimo.Erros, e => e.Etapa == "Relatorio" && e.Mensagem.Contains("cortado"));
        Assert.Contains(ultimo.Erros, e => e.Mensagem.Contains("SMART_READ_DATA"));
        Assert.Contains(ultimo.Erros, e => e.Mensagem.Contains("SMART_READ_THRESHOLD"));
        Assert.All(captura.Discos.Take(3), d => Assert.Empty(d.Erros));
    }

    [Fact]
    public void Texto_qualquer_e_recusado_com_instrucao() =>
        Assert.Contains("Editar > Copiar", Assert.Throws<FormatException>(() => RelatorioCrystalDiskInfo.Ler("oi")).Message);

    [Fact]
    public void Relatorio_com_fim_de_linha_unix_e_espacos_extras_e_lido()
    {
        var original = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        var texto = string.Join("\n", Relatorio("hd1.txt").Split('\n').Select(l => l.TrimEnd('\r') + "   "));
        var captura = RelatorioCrystalDiskInfo.Ler(texto);
        Assert.Equal(4, captura.Discos.Count);
        for (var i = 0; i < 4; i++) MesmoDisco(original.Discos[i], captura.Discos[i]);
        Assert.Equal(original.Programa, captura.Programa);
    }

    [Fact]
    public void Secao_de_disco_sem_smart_vira_disco_com_erro()
    {
        var linhas = Relatorio("hd1.txt").Replace("\r", "").Split('\n').ToList();
        // o titulo da secao e a linha entre duas linhas de tracos (a lista de discos do inicio tem as mesmas linhas)
        int Titulo(string numero) => linhas.FindIndex(1, l => l.StartsWith($" ({numero}) ")) is var i && i > 0
            && !linhas[i - 1].StartsWith("-----") ? linhas.FindIndex(i + 1, l => l.StartsWith($" ({numero}) ")) : i;
        var inicio = Titulo("02");
        var fim = Titulo("03") - 1;   // linha de tracos antes do titulo
        var primeiraGrade = linhas.FindIndex(inicio, l => l.StartsWith("-- IDENTIFY_DEVICE"));
        linhas.RemoveRange(primeiraGrade, fim - primeiraGrade);

        var original = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        var captura = RelatorioCrystalDiskInfo.Ler(string.Join("\n", linhas));
        Assert.Equal(4, captura.Discos.Count);
        var st2000 = captura.Discos[1];
        Assert.Null(st2000.Identify);
        Assert.Null(st2000.SmartValores);
        Assert.Null(st2000.SmartLimites);
        Assert.Equal(3, st2000.Erros.Count(e => e.Etapa == "Relatorio"));
        Assert.True(st2000.Coerencia.Coerente);   // a falta das grades fica nos erros, nao vira incoerencia
        MesmoDisco(original.Discos[0], captura.Discos[0]);
        MesmoDisco(original.Discos[2], captura.Discos[2]);
        MesmoDisco(original.Discos[3], captura.Discos[3]);
    }

    [Fact]
    public void Relatorio_em_outro_idioma_da_o_mesmo_resultado()
    {
        var texto = Relatorio("hd1.txt")
            .Replace("Saudável", "Good").Replace("horas", "hours").Replace("vezes", "count").Replace("Desconhecido", "Unknown");
        Assert.NotEqual(Relatorio("hd1.txt"), texto);
        var original = RelatorioCrystalDiskInfo.Ler(Relatorio("hd1.txt"));
        var traduzido = RelatorioCrystalDiskInfo.Ler(texto);
        Assert.Equal(original.Discos.Count, traduzido.Discos.Count);
        for (var i = 0; i < original.Discos.Count; i++) MesmoDisco(original.Discos[i], traduzido.Discos[i]);
    }

    [Fact]
    public void Texto_grande_demais_e_recusado_antes_de_ler()
    {
        var texto = "CrystalDiskInfo 9.9.5\n" + new string('a', 5 * 1024 * 1024);
        var erro = Assert.Throws<FormatException>(() => RelatorioCrystalDiskInfo.Ler(texto));
        Assert.Equal("Este arquivo é grande demais para ser um relatório do CrystalDiskInfo.", erro.Message);
    }

    /// <summary>
    /// A leitura gravada (JSON) de um relatorio convertido cita o CrystalDiskInfo no campo "programa", nas primeiras
    /// linhas: nunca e tomada por relatorio de texto, na janela nem na sonda.
    /// </summary>
    [Fact]
    public void Leitura_gravada_em_JSON_nunca_parece_relatorio_de_texto()
    {
        var json = RelatorioCrystalDiskInfo.Ler(Relatorio("hd2.txt")).ParaJson();
        Assert.Contains("CrystalDiskInfo", string.Concat(json.Split('\n').Take(10)));
        Assert.False(RelatorioCrystalDiskInfo.Parece(json));
        Assert.False(RelatorioCrystalDiskInfo.Parece("\uFEFF \r\n\t" + json));
        Assert.True(RelatorioCrystalDiskInfo.Parece("  " + Relatorio("hd2.txt")));
    }

    [Fact]
    public void Parece_olha_so_as_dez_primeiras_linhas()
    {
        Assert.True(RelatorioCrystalDiskInfo.Parece(Relatorio("hd1.txt")));
        Assert.False(RelatorioCrystalDiskInfo.Parece("oi"));
        Assert.False(RelatorioCrystalDiskInfo.Parece(string.Concat(Enumerable.Repeat("x\n", 10)) + "CrystalDiskInfo"));
        Assert.False(RelatorioCrystalDiskInfo.Parece(""));
    }

    [Fact]
    public void Conteudo_malformado_nunca_lanca()
    {
        var cabecalho = "CrystalDiskInfo 9.9.5 Aoi Edition x64 (C) 2008-2026 hiyohiyo\n";
        Assert.Empty(RelatorioCrystalDiskInfo.Ler(cabecalho).Discos);

        var lixo = cabecalho + "  Date : ontem\n----------\n (01) Disco\n----------\n   Interface : Serial ATA\n" +
                   "    # of Sectors : muitos\n-- IDENTIFY_DEVICE -----\nxx\n000: ZZZZ 12\n-- SMART_READ_DATA ---\n000: 0A\n";
        var captura = RelatorioCrystalDiskInfo.Ler(lixo);
        var disco = Assert.Single(captura.Discos);
        Assert.Equal(0UL, disco.Windows.Bytes);
        Assert.Null(disco.Identify);
        Assert.Null(disco.SmartValores);
        Assert.Equal(3, disco.Erros.Count);
    }

    const string Cabecalho = "CrystalDiskInfo 9.9.5 Aoi Edition x64 (C) 2008-2026 hiyohiyo\n";

    [Theory]
    [InlineData("9999/12/31 23:59:59")]
    [InlineData("0001/01/01 00:00:00")]
    public void Data_valida_mas_extrema_vira_sem_data(string data)
    {
        var captura = RelatorioCrystalDiskInfo.Ler(Cabecalho + $"           Date : {data}\n");
        Assert.Equal(DateTimeOffset.MinValue, captura.LidoEm);
    }

    /// <summary>A leitura tem de terminar bem antes de 5 s (medido por fora, nao por tempo limite de regex).</summary>
    static void TerminaRapido(string texto)
    {
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        var tarefa = Task.Run(() => RelatorioCrystalDiskInfo.Ler(texto));
        Assert.True(tarefa.Wait(TimeSpan.FromSeconds(5)), "a leitura demorou mais de 5 s");
        relogio.Stop();
        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(5), $"levou {relogio.Elapsed}");
    }

    [Fact]
    public void Linha_enorme_no_cabecalho_nao_trava_a_leitura()
    {
        var texto = Cabecalho + new string(' ', 200_000) + "x\n           Date : 2026/12/07 19:13:28\n";
        TerminaRapido(texto);
        Assert.Equal(new DateTime(2026, 12, 7, 19, 13, 28), RelatorioCrystalDiskInfo.Ler(texto).LidoEm.DateTime);
    }

    [Fact]
    public void Titulo_enorme_entre_tracos_nao_trava_a_leitura_e_e_ignorado()
    {
        var texto = Cabecalho + "----------\n(1) a" + new string(' ', 200_000) + "b\n----------\n";
        TerminaRapido(texto);
        Assert.Empty(RelatorioCrystalDiskInfo.Ler(texto).Discos);
    }

    [Fact]
    public void Numero_de_secao_grande_demais_nao_e_titulo()
    {
        var texto = Cabecalho + "----------\n (99999999999) Disco\n----------\n   Interface : Serial ATA\n";
        Assert.Empty(RelatorioCrystalDiskInfo.Ler(texto).Discos);
    }

    [Fact]
    public void Relatorio_sem_nenhuma_secao_de_disco_devolve_captura_vazia()
    {
        var captura = RelatorioCrystalDiskInfo.Ler(Cabecalho + "           Date : 2026/12/07 19:13:28\n");
        Assert.Empty(captura.Discos);
        Assert.StartsWith("CrystalDiskInfo 9.9.5", captura.Programa);
    }

    [Fact]
    public void Grade_que_o_relatorio_nao_traz_vira_erro_e_nao_incoerencia()
    {
        // O bloco que falta no relatorio ja esta registrado como erro e e julgado como falta de dado (regra 3);
        // nao e leitura incoerente, que manda reconectar o cabo.
        var ultimo = RelatorioCrystalDiskInfo.Ler(Relatorio("cortado.txt")).Discos[3];
        Assert.True(ultimo.Coerencia.Coerente, string.Join(" ", ultimo.Coerencia.Motivos));
    }

    [Fact]
    public void Series_nos_arquivos_de_teste_sao_todas_trocadas()
    {
        foreach (var nome in new[] { "hd1.txt", "hd2.txt", "cortado.txt" })
        {
            var series = Relatorio(nome).Replace("\r", "").Split('\n')
                .Where(l => l.TrimStart().StartsWith("Serial Number :", StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(series);
            Assert.All(series, l => Assert.Matches(@"Serial Number : SERIE-TROCADA-000[1-5]$", l));
        }
    }
}
