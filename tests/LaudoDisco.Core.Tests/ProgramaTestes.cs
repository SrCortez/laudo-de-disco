using System.Text;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Sonda;

namespace LaudoDisco.Core.Tests;

public sealed class ProgramaTestes : IDisposable
{
    const string SegundaLinhaDoUso =
        "Abra o Terminal como administrador antes; se abrir a sonda com dois cliques, a janela fecha sozinha no fim.";

    readonly List<string> _pastas = [];

    public void Dispose()
    {
        foreach (var pasta in _pastas)
        {
            try { Directory.Delete(pasta, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    static (int codigo, string texto) Rodar(IFabricaDeCanais fabrica, bool admin, params string[] args) =>
        Rodar(fabrica, admin, TimeProvider.System, args);

    static (int codigo, string texto) Rodar(IFabricaDeCanais fabrica, bool admin, TimeProvider relogio, params string[] args)
    {
        var saida = new StringWriter();
        var codigo = Programa.Executar(args, fabrica, () => admin, saida, relogio);
        return (codigo, saida.ToString());
    }

    string PastaTemporaria()
    {
        var pasta = Directory.CreateTempSubdirectory().FullName;
        _pastas.Add(pasta);
        return pasta;
    }

    static string[] Linhas(string texto) => texto.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Relogio parado num instante fixo, em UTC, para o nome do arquivo ser previsivel.</summary>
    sealed class RelogioParado(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void Sem_administrador_explica_o_que_fazer_e_sai_com_2()
    {
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: false);
        Assert.Equal(2, codigo);
        Assert.Contains("Executar como administrador", texto);
        Assert.DoesNotContain("Exception", texto);
    }

    [Fact]
    public void Le_grava_o_arquivo_e_sai_com_0()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "ler", "--saida", pasta);
        Assert.Equal(0, codigo);
        Assert.Contains("Hitachi HTS543216A7A384", texto);
        Assert.Contains("19 itens", texto);
        var arquivo = Assert.Single(Directory.GetFiles(pasta, "captura-*.json"));
        Assert.Single(Captura.DeJson(File.ReadAllText(arquivo)).Discos);
    }

    [Fact]
    public void Resumo_de_disco_ata_tem_o_formato_combinado()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDisco(1, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (_, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        var linhas = Linhas(texto);
        Assert.StartsWith("A leitura será gravada em " + pasta, linhas[0]);
        Assert.Equal("Lendo disco [1] Hitachi HTS543216A7A384...", linhas[1]);
        Assert.Equal(
            "[1] USB  sat12  Hitachi HTS543216A7A384  160,0 GB  19 itens  estado geral: Bom  coerente", linhas[2]);
        Assert.StartsWith("Leitura gravada em " + pasta, linhas[^1]);
        Assert.Equal(linhas[0]["A leitura será gravada em ".Length..], linhas[^1]["Leitura gravada em ".Length..]);
        Assert.Matches(@"captura-\d{8}-\d{6}\.json$", linhas[^1]);
    }

    [Fact]
    public void Resumo_de_disco_nvme_mostra_vida_usada_e_temperatura()
    {
        var pasta = PastaTemporaria();
        var identidade = new byte[4096];
        Encoding.ASCII.GetBytes("X15 Lite SSD 512GB").CopyTo(identidade, 24);
        var canal = CanalFalso.Nvme("nvme", identidade, LeitorHex.Ler("x15-saude.hex"));
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Nvme, canal);
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.Equal(0, codigo);
        var linha = Linhas(texto).Single(l => l.StartsWith('['));
        Assert.StartsWith("[0] NVMe nvme  X15 Lite SSD 512GB  ", linha);
        Assert.Matches(@"vida usada \d+%  -?\d+ °C$", linha);
    }

    [Fact]
    public void Disco_sem_leitura_da_codigo_1_e_mesmo_assim_grava()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.QueFalhaEmTudo("sat12"))
            .ComDisco(1, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.Equal(1, codigo);
        Assert.Contains("não foi possível ler", texto);
        Assert.Contains("Falha simulada em Identificar", texto);
        Assert.Single(Directory.GetFiles(pasta, "captura-*.json"));
    }

    [Fact]
    public void Disco_que_nao_abre_aparece_como_nao_foi_possivel_ler()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDiscoQueNaoAbre(2, Barramento.Usb, 5);
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.Equal(1, codigo);
        Assert.Contains("[2] USB  -  Hitachi HTS543216A7A384", texto);
        Assert.Contains("não foi possível ler: Falha simulada ao abrir o disco.", texto);
    }

    [Fact]
    public void Sem_serie_nao_mostra_nem_grava_a_serie()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "ABC123");
        var (_, texto) = Rodar(fabrica, admin: true, "--saida", pasta, "--sem-serie");
        Assert.DoesNotContain("ABC123", texto);
        Assert.DoesNotContain("ABC123", File.ReadAllText(Directory.GetFiles(pasta).Single()));
    }

    [Fact]
    public void Sem_a_opcao_a_serie_do_windows_vai_para_o_arquivo_mas_nao_para_a_tela()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "ABC123");
        var (_, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.DoesNotContain("ABC123", texto);
        Assert.Contains("ABC123", File.ReadAllText(Directory.GetFiles(pasta).Single()));
    }

    [Fact]
    public void Opcao_desconhecida_sai_com_2()
    {
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: true, "--apagar");
        Assert.Equal(2, codigo);
        Assert.Contains("Opção desconhecida: --apagar", texto);
        Assert.Contains("Use: sonda ler [--saida <pasta>] [--sem-serie] [--julgar]", texto);
        Assert.Contains(Environment.NewLine + "     sonda julgar <arquivo da sonda ou relatório do CrystalDiskInfo>", texto);
        Assert.Contains(Environment.NewLine + "     sonda sem-serie <entrada.json> <saida.json>", texto);
        Assert.Contains(Environment.NewLine + SegundaLinhaDoUso, texto);
    }

    [Fact]
    public void Ler_pode_vir_em_qualquer_posicao()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "ABC123");
        var (codigo, _) = Rodar(fabrica, admin: true, "--sem-serie", "ler", "--saida", pasta);
        Assert.Equal(0, codigo);
        Assert.DoesNotContain("ABC123", File.ReadAllText(Directory.GetFiles(pasta).Single()));
    }

    [Fact]
    public void Ler_repetido_e_opcao_desconhecida()
    {
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: true, "ler", "ler");
        Assert.Equal(2, codigo);
        Assert.Contains("Opção desconhecida: ler.", texto);
    }

    [Theory]
    [InlineData(@"\\.\PhysicalDrive0")]
    [InlineData(@"\\?\C:\pasta")]
    [InlineData(@"\\?\GLOBALROOT\Device\Harddisk0\Partition0")]
    [InlineData(@"capturas\globalroot\y")]   // relativa: se um dia passar, cai na pasta de execucao do teste
    [InlineData(@"//./PhysicalDrive1")]
    [InlineData(@"\??\C:\pasta")]
    [InlineData(@"\??\GLOBALROOT\Device\Harddisk0\Partition0")]
    public void Saida_que_e_um_dispositivo_e_recusada(string valor)
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "ler", "--saida", valor);
        Assert.Equal(2, codigo);
        Assert.Equal(
            "A pasta de saída não pode ser um dispositivo. Escolha uma pasta comum, por exemplo em Documentos, com --saida.",
            Linhas(texto).Single());
    }

    [Fact]
    public void Saida_seguida_de_outra_opcao_e_pasta_faltando()
    {
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: true, "ler", "--saida", "--sem-serie");
        Assert.Equal(2, codigo);
        Assert.Contains("Faltou a pasta depois de --saida.", texto);
    }

    [Fact]
    public void Arquivo_de_leitura_anterior_nunca_e_sobrescrito()
    {
        var pasta = PastaTemporaria();
        var relogio = new RelogioParado(new DateTimeOffset(2026, 12, 7, 10, 15, 0, TimeSpan.Zero));
        File.WriteAllText(Path.Combine(pasta, "captura-20261207-101500.json"), "anterior");
        File.WriteAllText(Path.Combine(pasta, "captura-20261207-101500-2.json"), "anterior 2");
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));

        var (codigo, texto) = Rodar(fabrica, admin: true, relogio, "--saida", pasta);

        Assert.Equal(0, codigo);
        Assert.Equal("anterior", File.ReadAllText(Path.Combine(pasta, "captura-20261207-101500.json")));
        Assert.Equal("anterior 2", File.ReadAllText(Path.Combine(pasta, "captura-20261207-101500-2.json")));
        var novo = Path.Combine(pasta, "captura-20261207-101500-3.json");
        Assert.Single(Captura.DeJson(File.ReadAllText(novo)).Discos);
        Assert.EndsWith("Leitura gravada em " + novo, Linhas(texto)[^1]);
    }

    [Fact]
    public void Mostra_cada_disco_logo_depois_de_ler()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"))
            .ComDisco(1, Barramento.Usb, CanalFalso.Hitachi160("sat16"));
        var linhas = Linhas(Rodar(fabrica, admin: true, "--saida", pasta).texto).ToList();
        var lendo0 = linhas.IndexOf("Lendo disco [0] Hitachi HTS543216A7A384...");
        var resumo0 = linhas.FindIndex(l => l.StartsWith("[0] USB  sat12"));
        var lendo1 = linhas.IndexOf("Lendo disco [1] Hitachi HTS543216A7A384...");
        var resumo1 = linhas.FindIndex(l => l.StartsWith("[1] USB  sat16"));
        Assert.True(lendo0 >= 0 && lendo0 < resumo0 && resumo0 < lendo1 && lendo1 < resumo1,
            string.Join(Environment.NewLine, linhas));
    }

    [Fact]
    public void Arquivo_e_gravado_a_cada_disco_e_fica_com_todos_mesmo_com_falha_inesperada()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"))
            .ComDisco(1, Barramento.Usb,
                CanalFalso.Hitachi160("sat12").LancandoEm("Identificar", new InvalidOperationException("quebrou")));
        int? discosNoArquivoAntesDoSegundo = null;
        fabrica.AoAbrir = w =>
        {
            if (w.Indice != 1) return;
            var arquivo = Directory.GetFiles(pasta, "captura-*.json").Single();
            discosNoArquivoAntesDoSegundo = Captura.DeJson(File.ReadAllText(arquivo)).Discos.Count;
        };

        var (codigo, _) = Rodar(fabrica, admin: true, "--saida", pasta);

        Assert.Equal(1, codigo);
        Assert.Equal(1, discosNoArquivoAntesDoSegundo);
        var final = Captura.DeJson(File.ReadAllText(Directory.GetFiles(pasta, "captura-*.json").Single()));
        Assert.Equal(2, final.Discos.Count);
        Assert.Contains(final.Discos[1].Erros, e => e is { Etapa: "Inesperado", Mensagem: "Erro inesperado ao ler este disco (InvalidOperationException)." });
    }

    [Fact]
    public void Saida_sem_pasta_sai_com_2()
    {
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: true, "ler", "--saida");
        Assert.Equal(2, codigo);
        Assert.Contains("Faltou a pasta depois de --saida. Use: sonda ler [--saida <pasta>] [--sem-serie] [--julgar]", texto);
    }

    [Fact]
    public void Nenhum_disco_encontrado_sai_com_1_sem_gravar()
    {
        var pasta = PastaTemporaria();
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: true, "--saida", pasta);
        Assert.Equal(1, codigo);
        Assert.Contains("Nenhum disco encontrado. Confira se o disco está conectado e tente de novo.", texto);
        Assert.Empty(Directory.GetFiles(pasta));
    }

    [Fact]
    public void Nenhum_disco_com_codigos_do_windows_mostra_os_codigos()
    {
        var fabrica = new LaudoDisco.Leitura.FabricaDeCanais(codigos =>
        {
            codigos.Add(5);
            codigos.Add(5);
            return [];
        });
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", PastaTemporaria());
        Assert.Equal(1, codigo);
        Assert.Contains(
            "Nenhum disco encontrado (códigos do Windows: 5, 5). Confira se o disco está conectado e tente de novo.",
            texto);
    }

    // Os dois ramos de "um so" saem no singular desde 10/12/2026 (decisao do autor): "1 item" e "codigo do Windows: 5".

    [Fact]
    public void Nenhum_disco_com_um_codigo_do_windows_sai_como_antes()
    {
        var fabrica = new LaudoDisco.Leitura.FabricaDeCanais(codigos =>
        {
            codigos.Add(5);
            return [];
        });
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", PastaTemporaria());
        Assert.Equal(1, codigo);
        Assert.Contains(
            "Nenhum disco encontrado (código do Windows: 5). Confira se o disco está conectado e tente de novo.",
            texto);
    }

    /// <summary>O bloco de valores do Hitachi com so o primeiro item (os outros 29 zerados).</summary>
    internal static byte[] ValoresComUmItem()
    {
        var valores = LeitorHex.Ler("hitachi160-valores.hex");
        Array.Clear(valores, 2 + 12, 12 * 29);
        return valores;
    }

    [Fact]
    public void Resumo_de_disco_com_um_item_sai_como_antes()
    {
        var canal = CanalFalso.Hitachi160("sat12").ComBloco(nameof(LaudoDisco.Core.Ata.ComandoAta.SmartLerValores), ValoresComUmItem());
        var fabrica = new FabricaFalsa().ComDisco(1, Barramento.Usb, canal);
        var (_, texto) = Rodar(fabrica, admin: true, "--saida", PastaTemporaria());
        // (Com um item so, a leitura sai incoerente com os limites do Hitachi: aqui so importa o "1 item".)
        Assert.StartsWith("[1] USB  sat12  Hitachi HTS543216A7A384  160,0 GB  1 item  estado geral: Bom  ", Linhas(texto)[2]);
    }

    [Fact]
    public void Erro_na_tela_mostra_o_canal_antes_da_mensagem()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12").FalhandoEm("SmartLerLimites", 121));
        var (_, texto) = Rodar(fabrica, admin: true, "--saida", PastaTemporaria());
        Assert.Contains("    sat12: Falha simulada em SmartLerLimites.", texto);
    }

    [Fact]
    public void Falha_ao_listar_os_discos_explica_e_sai_com_1()
    {
        var (codigo, texto) = Rodar(new FabricaQueNaoLista(), admin: true, "--saida", PastaTemporaria());
        Assert.Equal(1, codigo);
        Assert.Contains(
            "Não foi possível listar os discos (IOException). Feche outros programas de disco e tente de novo.",
            texto);
        Assert.DoesNotContain("Falha simulada", texto);   // so o nome do tipo, nunca a mensagem
    }

    [Fact]
    public void Pasta_que_nao_pode_ser_criada_sai_com_2()
    {
        var arquivo = Path.Combine(PastaTemporaria(), "arquivo.txt");
        File.WriteAllText(arquivo, "x");
        var pasta = Path.Combine(arquivo, "filha");
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.Equal(2, codigo);
        Assert.Contains($"Não foi possível gravar em {pasta} (", texto);
        Assert.Contains("Escolha outra pasta com --saida.", texto);
        Assert.DoesNotContain(" em ", texto.Replace($"gravar em {pasta}", ""));   // sem texto da excecao do Windows
        Assert.DoesNotContain("Could not", texto);
    }

    static DescritorWindows Aparelho(string fab, string produto, ulong bytes, bool removivel) =>
        new(3, Barramento.Usb, fab, produto, "", bytes, removivel);

    [Fact]
    public void Leitor_de_cartao_vazio_aparece_com_o_motivo_sem_linhas_de_erro_e_nao_conta_para_o_codigo_1()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDescritor(Aparelho("BR25", "UDISK", 0, true), CanalFalso.QueRecusa("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.Equal(0, codigo);
        var linhas = Linhas(texto);
        Assert.Contains(
            "[3] USB  -  BR25 UDISK  " + ClassificadorDeAparelho.MotivoSemMidia, linhas);
        Assert.DoesNotContain(linhas, l => l.StartsWith("    "));
        Assert.DoesNotContain("não foi possível ler", texto);
        Assert.True(Captura.DeJson(File.ReadAllText(Directory.GetFiles(pasta).Single())).Discos[0].NaoEhDisco);
    }

    [Fact]
    public void Pendrive_aparece_como_nao_e_disco_e_nao_conta_para_o_codigo_1_mas_disco_sem_leitura_conta()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa()
            .ComDescritor(Aparelho("SanDisk", "Cruzer Blade", 8_002_732_032UL, true), CanalFalso.QueRecusa("sat12"))
            .ComDescritor(Aparelho("WDC", "WD2500BEVT-75ZCT", 250_059_350_016UL, false) with { Indice = 4 },
                CanalFalso.QueFalhaEmTudo("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.Equal(1, codigo);
        Assert.Contains(
            "[3] USB  -  SanDisk Cruzer Blade  " + ClassificadorDeAparelho.MotivoNaoEhDisco,
            Linhas(texto));
        Assert.Contains("[4] USB  -  WDC WD2500BEVT-75ZCT  não foi possível ler:", texto);
    }

    [Fact]
    public void So_pendrive_sai_com_0_e_o_resumo_lista_o_aparelho()
    {
        var fabrica = new FabricaFalsa()
            .ComDescritor(Aparelho("SanDisk", "Cruzer Blade", 8_002_732_032UL, true), CanalFalso.QueRecusa("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", PastaTemporaria());
        Assert.Equal(0, codigo);
        Assert.Contains("SanDisk Cruzer Blade", texto);
    }

    [Fact]
    public void Falha_ao_regravar_apaga_o_temporario_avisa_uma_vez_e_a_leitura_continua()
    {
        var pasta = PastaTemporaria();
        var relogio = new RelogioParado(new DateTimeOffset(2026, 12, 7, 10, 15, 0, TimeSpan.Zero));
        // O arquivo reservado fica somente leitura assim que o primeiro disco comeca: toda gravacao falha.
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"))
            .ComDisco(1, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        fabrica.AoAbrir = _ =>
        {
            foreach (var reservado in Directory.GetFiles(pasta, "*.json")) File.SetAttributes(reservado, FileAttributes.ReadOnly);
        };

        try
        {
            var (codigo, texto) = Rodar(fabrica, admin: true, relogio, "--saida", pasta);

            var avisos = Linhas(texto).Where(l => l.StartsWith("Aviso: não foi possível atualizar o arquivo da leitura (")).ToList();
            var aviso = Assert.Single(avisos);
            Assert.EndsWith("). A leitura continua.", aviso);
            Assert.Contains("[1] USB  sat12", texto);   // o segundo disco foi lido depois do aviso
            Assert.Empty(Directory.GetFiles(pasta, "*.gravando"));
            Assert.Equal(2, codigo);   // a gravacao final tambem falhou
        }
        finally
        {
            foreach (var reservado in Directory.GetFiles(pasta)) File.SetAttributes(reservado, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Sem_serie_grava_a_captura_sem_series_sem_pedir_administrador()
    {
        var pasta = PastaTemporaria();
        var entrada = Path.Combine(pasta, "entrada.json");
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "ABC123XYZ9");
        File.WriteAllText(entrada, new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").ParaJson());
        var saida = Path.Combine(pasta, "saida.json");

        var (codigo, _) = Rodar(new FabricaFalsa(), admin: false, "sem-serie", entrada, saida);

        Assert.Equal(0, codigo);
        var limpa = Captura.DeJson(File.ReadAllText(saida));
        Assert.Equal("SERIE-TROCADA-0001", limpa.Discos[0].Windows.Serie);
        Assert.DoesNotContain("ABC123XYZ9", File.ReadAllText(saida));
    }

    [Fact]
    public void Sem_serie_recusa_saida_que_ja_existe()
    {
        var pasta = PastaTemporaria();
        var entrada = Path.Combine(pasta, "entrada.json");
        var saida = Path.Combine(pasta, "saida.json");
        File.WriteAllText(entrada, "{}");
        File.WriteAllText(saida, "antes");
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: false, "sem-serie", entrada, saida);
        Assert.Equal(2, codigo);
        Assert.Equal($"O arquivo {saida} já existe. Escolha outro nome.", Linhas(texto).Single());
        Assert.Equal("antes", File.ReadAllText(saida));
    }

    [Fact]
    public void Sem_serie_com_entrada_ilegivel_explica_e_sai_com_2()
    {
        var pasta = PastaTemporaria();
        var entrada = Path.Combine(pasta, "nao-existe.json");
        var saida = Path.Combine(pasta, "saida.json");
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: false, "sem-serie", entrada, saida);
        Assert.Equal(2, codigo);
        Assert.Equal(
            "Não foi possível ler ou gravar o arquivo (FileNotFoundException). Confira se ele existe e se você tem permissão.",
            Linhas(texto).Single());
        Assert.False(File.Exists(saida));
    }

    [Fact]
    public void Removivel_que_falha_por_erro_do_windows_conta_como_falha_e_mostra_os_erros()
    {
        var fabrica = new FabricaFalsa().ComDescritor(Aparelho("ST500VT0", "", 500_107_862_016UL, true),
            CanalFalso.QueFalhaNaIdentidade("sat12", 121));
        var pasta = PastaTemporaria();
        var (codigo, texto) = Rodar(fabrica, admin: true, "--saida", pasta);
        Assert.Equal(1, codigo);
        Assert.Contains("não foi possível ler:", texto);
        Assert.Contains("sat12: Falha simulada em Identificar.", texto);
        Assert.False(Captura.DeJson(File.ReadAllText(Directory.GetFiles(pasta).Single())).Discos[0].NaoEhDisco);
    }

    [Fact]
    public void Sem_serie_recusa_entrada_que_e_dispositivo()
    {
        var saida = Path.Combine(PastaTemporaria(), "saida.json");
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: false, "sem-serie", @"\\.\PhysicalDrive0", saida);
        Assert.Equal(2, codigo);
        Assert.Equal(
            "O arquivo de entrada não pode ser um dispositivo. Escolha um arquivo de leitura da sonda.",
            Linhas(texto).Single());
        Assert.False(File.Exists(saida));
    }

    [Fact]
    public void Gravar_novo_apaga_o_arquivo_parcial_quando_a_gravacao_falha_depois_de_criar()
    {
        var destino = Path.Combine(PastaTemporaria(), "saida.json");
        // um substituto solitario nao tem codificacao em UTF-8: a gravacao falha com o arquivo ja criado
        Assert.ThrowsAny<Exception>(() => Programa.GravarNovo(destino, "abc\uD800"));
        Assert.False(File.Exists(destino));
    }

    [Fact]
    public void Gravar_novo_nao_apaga_arquivo_que_ja_existia()
    {
        var destino = Path.Combine(PastaTemporaria(), "saida.json");
        File.WriteAllText(destino, "antes");
        Assert.ThrowsAny<IOException>(() => Programa.GravarNovo(destino, "novo"));
        Assert.Equal("antes", File.ReadAllText(destino));
    }

    // ---- sonda julgar e sonda ler --julgar ----

    static string Dado(string pasta, string nome) => Path.Combine(AppContext.BaseDirectory, "Dados", pasta, nome);

    static (int codigo, string texto) Julgar(
        string caminho, Func<LeituraDeDisco, Laudo>? julgador = null, TimeProvider? relogio = null)
    {
        var saida = new StringWriter();
        var codigo = Programa.Executar(
            ["julgar", caminho], new FabricaFalsa(), () => false, saida, relogio ?? TimeProvider.System, julgador);
        return (codigo, saida.ToString());
    }

    /// <summary>Grava a captura num arquivo temporario e devolve o caminho.</summary>
    string GravarCaptura(Captura captura, string nome = "captura.json")
    {
        var caminho = Path.Combine(PastaTemporaria(), nome);
        File.WriteAllText(caminho, captura.ParaJson());
        return caminho;
    }

    static readonly TimeProvider RelogioUtc = new RelogioParado(DateTimeOffset.UnixEpoch);

    static string NaoConsegui(string caminho) =>
        $"Não consegui ler {caminho} como leitura da sonda nem como relatório do CrystalDiskInfo. ";

    // ---- item 1: a sonda abre sem pedir administrador; so o "ler" exige ----

    [Fact]
    public void Manifesto_nao_pede_administrador()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "src", "LaudoDisco.Sonda", "app.manifest")))
            pasta = pasta.Parent;
        Assert.NotNull(pasta);
        var manifesto = File.ReadAllText(Path.Combine(pasta.FullName, "src", "LaudoDisco.Sonda", "app.manifest"));
        Assert.Contains("level=\"asInvoker\"", manifesto);
        Assert.DoesNotContain("requireAdministrator", manifesto);
    }

    [Fact]
    public void Ler_sem_administrador_continua_explicando_o_que_fazer()
    {
        var (codigo, texto) = Rodar(new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12")),
            admin: false, "ler", "--saida", PastaTemporaria());
        Assert.Equal(2, codigo);
        Assert.Equal(
            "A sonda precisa ser aberta como administrador. Clique com o botão direito no Terminal, escolha " +
            "\"Executar como administrador\" e rode o comando de novo.", Linhas(texto).Single());
    }

    // ---- item 6: erro inesperado e arquivo de leitura incompleto ----

    [Fact]
    public void Erro_inesperado_mostra_so_o_tipo_e_sai_com_3()
    {
        var saida = new StringWriter();
        var codigo = Programa.Proteger(() => throw new InvalidOperationException("Object reference not set"), saida);
        Assert.Equal(3, codigo);
        Assert.Equal(
            "A sonda parou por um erro inesperado. Rode de novo; se repetir, anote o que você fez e este código: " +
            "InvalidOperationException.", Linhas(saida.ToString()).Single());
    }

    [Fact]
    public void Proteger_devolve_o_codigo_da_acao_quando_nada_quebra()
    {
        Assert.Equal(1, Programa.Proteger(() => 1, new StringWriter()));
    }

    [Theory]
    [InlineData("{\"programa\":\"x\",\"discos\":[{}]}", "O arquivo de leitura está incompleto: o disco 1 não traz o campo windows.")]
    [InlineData("{\"discos\":[null]}", "O arquivo de leitura está incompleto: o disco 1 está vazio.")]
    public void Julgar_captura_incompleta_diz_o_que_falta_e_sai_com_2(string json, string motivo)
    {
        var caminho = Path.Combine(PastaTemporaria(), "incompleta.json");
        File.WriteAllText(caminho, json);
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Equal(NaoConsegui(caminho) + motivo, Linhas(texto).Single());
    }

    // ---- item 7: cabecalho, arquivo sem disco e disco que nao foi lido ----

    [Fact]
    public void Julgar_comeca_pela_data_e_pelo_programa_da_leitura()
    {
        var lidoEm = new DateTimeOffset(2026, 12, 7, 10, 15, 30, TimeSpan.Zero);
        var caminho = GravarCaptura(Captura.Nova("sonda", lidoEm, [DiscoDeTeste.St2000()]));
        var (codigo, texto) = Julgar(caminho, relogio: RelogioUtc);
        Assert.Equal(0, codigo);
        var linhas = texto.Split(Environment.NewLine);
        Assert.Equal("Leitura de 07/12/2026 10:15 · sonda", linhas[0]);
        Assert.Equal("", linhas[1]);
        Assert.StartsWith("ST2000DM008-2UB102 · HD", linhas[2]);
    }

    [Fact]
    public void Julgar_leitura_sem_data()
    {
        var caminho = GravarCaptura(Captura.Nova("sonda", DateTimeOffset.MinValue, [DiscoDeTeste.St2000()]));
        Assert.Equal("Leitura sem data · sonda", Linhas(Julgar(caminho).texto)[0]);
    }

    [Fact]
    public void Julgar_relatorio_mostra_a_data_do_relatorio()
    {
        var (_, texto) = Julgar(Dado("relatorios", "hd1.txt"));
        Assert.Equal("Leitura de 07/12/2026 19:13 · CrystalDiskInfo 9.9.5 Aoi Edition x64", Linhas(texto)[0]);
    }

    [Fact]
    public void Julgar_relatorio_sem_nenhum_disco_sai_com_2()
    {
        var caminho = Path.Combine(PastaTemporaria(), "vazio.txt");
        File.WriteAllText(caminho, "CrystalDiskInfo 9.9.5 Aoi Edition x64 (C) 2008-2026 hiyohiyo\n  Date : 2026/12/07 19:13:28\n");
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Equal(
            "Este relatório do CrystalDiskInfo não traz nenhum disco. Gere o relatório de novo com os discos conectados.",
            Linhas(texto).Single());
    }

    [Fact]
    public void Julgar_captura_sem_nenhum_disco_sai_com_2()
    {
        var caminho = GravarCaptura(Captura.Nova("sonda", DateTimeOffset.UnixEpoch, []));
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Equal("Este arquivo de leitura não traz nenhum disco.", Linhas(texto).Single());
    }

    static DiscoCapturado DiscoSemLeitura(params ErroRegistrado[] erros) => new(
        Aparelho("WDC", "WD2500BEVT-75ZCT", 250_059_350_016UL, false), "sat12", null, null, null,
        EstadoGeralSmart.Desconhecido, null, null, new Coerencia(false, [ClassificadorDeAparelho.MotivoSemIdentidade]),
        erros);

    [Fact]
    public void Julgar_disco_que_nao_foi_lido_mostra_o_ultimo_erro_sem_veredito_e_sai_com_1()
    {
        var caminho = GravarCaptura(Captura.Nova("sonda", DateTimeOffset.UnixEpoch,
        [
            DiscoSemLeitura(
                new ErroRegistrado("Identificar", 121, "Primeira falha.", "sat12"),
                new ErroRegistrado("Identificar", 121, "Falha simulada em Identificar.", "sat16")),
            DiscoSemLeitura() with { Windows = Aparelho("WDC", "WD5000LPVX", 0, false) },
            DiscoDeTeste.St2000(),
        ]));
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(1, codigo);
        var linhas = Linhas(texto);
        Assert.Contains("WDC WD2500BEVT-75ZCT · não foi possível ler este disco: Falha simulada em Identificar.", linhas);
        Assert.Contains("WDC WD5000LPVX · não foi possível ler este disco: sem resposta", linhas);
        Assert.Equal(1, Ocorrencias(texto, "PODE USAR (superfície não testada)"));   // so o ST2000
        Assert.DoesNotContain("SEM DADOS", texto);
    }

    [Fact]
    public void Julgar_nvme_com_saude_e_sem_identidade_e_julgado_pelo_nome_do_windows()
    {
        var caminho = GravarCaptura(Captura.Nova("sonda", DateTimeOffset.UnixEpoch,
            [DiscoDeTeste.X15() with { NvmeIdentify = null }]));
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(0, codigo);
        var linhas = Linhas(texto);
        Assert.Equal("X15 Lite SSD 512GB · SSD NVMe · 512,1 GB", linhas[1]);
        Assert.Equal("PODE USAR (superfície não testada)", linhas[2]);
    }

    [Fact]
    public void Julgar_disco_com_identidade_e_leitura_incoerente_continua_sem_dados()
    {
        var caminho = GravarCaptura(Captura.Nova("sonda", DateTimeOffset.UnixEpoch, [DiscoDeTeste.Misturado()]));
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(1, codigo);
        Assert.Contains("SEM DADOS SUFICIENTES para avaliar", texto);
        Assert.Contains("conecte de novo", texto);
    }

    [Fact]
    public void Julgar_relatorio_cortado_diz_que_o_relatorio_nao_traz_e_nao_manda_reconectar()
    {
        var (codigo, texto) = Julgar(Dado("relatorios", "cortado.txt"));
        Assert.Equal(1, codigo);
        Assert.Contains("O relatório não traz os valores SMART deste disco, ou veio cortado.", texto);
        Assert.DoesNotContain("Desconecte o cabo USB", texto);
    }

    static string RodapeEsperado() => TextoDoLaudo.Rodape(ArquivoDeRegras.Padrao());

    static int Ocorrencias(string texto, string trecho) =>
        (texto.Length - texto.Replace(trecho, "", StringComparison.Ordinal).Length) / trecho.Length;

    [Fact]
    public void Julgar_relatorio_do_CrystalDiskInfo_sem_administrador()
    {
        var (codigo, texto) = Julgar(Dado("relatorios", "hd2.txt"));
        Assert.Equal(1, codigo);
        Assert.Contains("ST500VT000-1DK142", texto);
        Assert.Contains("NÃO USAR para guardar dados nem vender", texto);
        Assert.Equal(1, Ocorrencias(texto, RodapeEsperado()));
        Assert.EndsWith(RodapeEsperado() + Environment.NewLine, texto);
    }

    /// <summary>
    /// O relatorio convertido (importado e gravado como leitura, como o "Salvar" da janela faz) continua sendo julgado como
    /// relatorio: a regra de origem e a da <see cref="Captura.Origem"/>, a mesma da janela.
    /// </summary>
    [Fact]
    public void Julgar_o_relatorio_convertido_da_os_mesmos_vereditos_que_o_relatorio()
    {
        var relatorio = Dado("relatorios", "hd2.txt");
        var convertido = GravarCaptura(
            LaudoDisco.Core.Importacao.RelatorioCrystalDiskInfo.Ler(File.ReadAllText(relatorio)), "hd2-convertido.json");

        var (codigoDoRelatorio, textoDoRelatorio) = Julgar(relatorio, relogio: RelogioUtc);
        var (codigoDoConvertido, textoDoConvertido) = Julgar(convertido, relogio: RelogioUtc);

        Assert.Equal(codigoDoRelatorio, codigoDoConvertido);
        Assert.Equal(textoDoRelatorio, textoDoConvertido);
        Assert.Contains("O relatório não traz o autodiagnóstico geral do disco.", textoDoConvertido);
    }

    [Fact]
    public void Julgar_captura_da_sonda()
    {
        var (codigo, texto) = Julgar(Dado("capturas", "rodada-1.json"));
        Assert.Equal(0, codigo);
        Assert.Equal(4, Ocorrencias(texto, "PODE USAR (superfície não testada)"));
        var linha = Assert.Single(Linhas(texto), l => l.Contains("BR25 UDISK"));
        Assert.Contains("sem disco reconhecido", linha);
        Assert.Equal(1, Ocorrencias(texto, RodapeEsperado()));
    }

    [Fact]
    public void Julgar_rodada_3()
    {
        var (codigo, texto) = Julgar(Dado("capturas", "rodada-3.json"));
        Assert.Equal(1, codigo);
        var linhas = Linhas(texto).ToList();
        var seagate = linhas.FindIndex(l => l.StartsWith("ST500VT000-1DK142"));
        Assert.True(seagate >= 0, texto);
        Assert.Equal("NÃO USAR para guardar dados nem vender", linhas[seagate + 1]);
    }

    [Fact]
    public void Julgar_rodada_2_deixa_o_WD2500BEVT_sem_veredito()
    {
        var (_, texto) = Julgar(Dado("capturas", "rodada-2.json"));
        var linhas = Linhas(texto).ToList();
        var wd = linhas.FindIndex(l => l.Contains("WD2500BEVT"));
        Assert.True(wd >= 0, texto);
        Assert.Contains("sem disco reconhecido", linhas[wd]);
        var seguinte = wd + 1 < linhas.Count ? linhas[wd + 1] : "";
        Assert.DoesNotContain(seguinte, new[]
        {
            "PODE USAR (superfície não testada)", "USAR COM RESSALVAS", "NÃO USAR para guardar dados nem vender",
            "SEM DADOS SUFICIENTES para avaliar",
        });
    }

    [Fact]
    public void Julgar_arquivo_que_nao_existe_sai_com_2()
    {
        var caminho = Path.Combine(PastaTemporaria(), "nao-existe.json");
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Equal($"Não encontrei o arquivo {caminho}. Confira o nome e tente de novo.", Linhas(texto).Single());
    }

    [Fact]
    public void Julgar_arquivo_qualquer_sai_com_2_e_ensina_a_exportar()
    {
        var caminho = Path.Combine(PastaTemporaria(), "qualquer.txt");
        File.WriteAllText(caminho, "isto nao e uma leitura");
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.StartsWith(
            $"Não consegui ler {caminho} como leitura da sonda nem como relatório do CrystalDiskInfo. ", texto);
        Assert.Contains("Editar > Copiar", texto);
        Assert.DoesNotContain("Exception", texto);
    }

    [Fact]
    public void Julgar_json_sem_discos_sai_com_2()
    {
        var caminho = Path.Combine(PastaTemporaria(), "vazio.json");
        File.WriteAllText(caminho, "{}");
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Contains("Não consegui ler", texto);
    }

    [Fact]
    public void Julgar_arquivo_grande_demais_e_recusado()
    {
        var caminho = Path.Combine(PastaTemporaria(), "grande.json");
        using (var f = new FileStream(caminho, FileMode.CreateNew)) f.SetLength(20L * 1024 * 1024 + 1);
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Equal(
            "Este arquivo é grande demais para ser uma leitura da sonda ou um relatório.", Linhas(texto).Single());
    }

    [Fact]
    public void Julgar_dispositivo_e_recusado_e_sem_argumento_mostra_o_uso()
    {
        var (codigo, texto) = Julgar(@"\\.\PhysicalDrive0");
        Assert.Equal(2, codigo);
        Assert.Equal(
            "O arquivo de entrada não pode ser um dispositivo. Escolha um arquivo de leitura da sonda.",
            Linhas(texto).Single());

        var (c2, t2) = Rodar(new FabricaFalsa(), admin: false, "julgar");
        Assert.Equal(2, c2);
        Assert.Equal("Use: sonda julgar <arquivo da sonda ou relatório do CrystalDiskInfo>", Linhas(t2).Single());
    }

    [Fact]
    public void Julgar_so_com_aparelhos_que_nao_sao_disco_diz_que_nao_ha_o_que_avaliar_e_sai_com_1()
    {
        var pendrive = new DiscoCapturado(
            Aparelho("SanDisk", "Cruzer Blade", 8_002_732_032UL, true), null, null, null, null,
            EstadoGeralSmart.Desconhecido, null, null,
            new Coerencia(false, [ClassificadorDeAparelho.MotivoNaoEhDisco]), [], NaoEhDisco: true);
        var caminho = Path.Combine(PastaTemporaria(), "pendrive.json");
        File.WriteAllText(caminho, Captura.Nova("teste", DateTimeOffset.UnixEpoch, [pendrive]).ParaJson());
        var (codigo, texto) = Julgar(caminho, relogio: RelogioUtc);
        Assert.Equal(1, codigo);
        var linhas = Linhas(texto);
        Assert.Equal("Leitura de 01/01/1970 00:00 · teste", linhas[0]);
        Assert.Equal("SanDisk Cruzer Blade · " + ClassificadorDeAparelho.MotivoNaoEhDisco, linhas[1]);
        Assert.Equal("Nenhum disco para avaliar neste arquivo.", linhas[^1]);
        Assert.DoesNotContain("Regras versão", texto);
    }

    [Fact]
    public void Julgar_com_falha_em_um_disco_avisa_e_segue_com_os_outros()
    {
        var chamadas = 0;
        var julgador = new Julgador(ArquivoDeRegras.Padrao());
        Laudo Quebra(LeituraDeDisco l) =>
            ++chamadas == 1 ? throw new InvalidOperationException("quebrou") : julgador.Julgar(l);

        var (codigo, texto) = Julgar(Dado("capturas", "rodada-1.json"), Quebra);

        Assert.Equal(1, codigo);
        Assert.Equal(1, Ocorrencias(texto, "Não foi possível avaliar este disco (InvalidOperationException). A leitura dele continua no arquivo."));
        Assert.Equal(3, Ocorrencias(texto, "PODE USAR (superfície não testada)"));
        Assert.DoesNotContain("quebrou", texto);   // so o nome do tipo, nunca a mensagem
    }

    [Fact]
    public void Ler_com_julgar_mostra_o_laudo_de_cada_disco()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "ler", "--saida", pasta, "--julgar");
        Assert.Equal(0, codigo);   // o codigo de saida so fala de falha de leitura
        var linhas = Linhas(texto).ToList();
        var resumo = linhas.FindIndex(l => l.StartsWith("[0] USB  sat12  Hitachi HTS543216A7A384"));
        Assert.True(resumo >= 0, texto);
        Assert.Equal("    Hitachi HTS543216A7A384 · HD de 2,5\" · 160,0 GB", linhas[resumo + 1]);
        Assert.Equal("    NÃO USAR para guardar dados nem vender", linhas[resumo + 2]);
        Assert.StartsWith("        NÃO USAR: ", Assert.Single(linhas, l => l.Contains("2.405.980")));
        // o rodape vem uma vez, logo antes da linha final
        Assert.Equal(1, Ocorrencias(texto, RodapeEsperado()));
        Assert.StartsWith("Leitura gravada em ", linhas[^1]);
        Assert.Equal(RodapeEsperado(), linhas[^2]);
    }

    [Fact]
    public void Ler_sem_julgar_nao_mostra_laudo()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (_, texto) = Rodar(fabrica, admin: true, "ler", "--saida", PastaTemporaria());
        Assert.DoesNotContain("NÃO USAR", texto);
        Assert.DoesNotContain("Regras versão", texto);
    }

    [Fact]
    public void Ler_com_julgar_nao_julga_aparelho_que_nao_e_disco_nem_disco_sem_identidade()
    {
        var fabrica = new FabricaFalsa()
            .ComDescritor(Aparelho("SanDisk", "Cruzer Blade", 8_002_732_032UL, true), CanalFalso.QueRecusa("sat12"))
            .ComDescritor(Aparelho("WDC", "WD2500BEVT-75ZCT", 250_059_350_016UL, false) with { Indice = 4 },
                CanalFalso.QueFalhaEmTudo("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "ler", "--saida", PastaTemporaria(), "--julgar");
        Assert.Equal(1, codigo);   // so a falha de leitura do WDC conta
        Assert.Contains("não foi possível ler:", texto);
        Assert.Contains("sat12: Falha simulada em Identificar.", texto);
        // o mesmo tratamento do "sonda julgar": uma linha sem veredito para o disco que nao foi lido
        Assert.Single(Linhas(texto), l => l.StartsWith("    WDC WD2500BEVT-75ZCT · não foi possível ler este disco: "));
        Assert.DoesNotContain(Linhas(texto), l => l.Contains("SanDisk Cruzer Blade · "));
        Assert.DoesNotContain("PODE USAR", texto);
        Assert.DoesNotContain("NÃO USAR", texto);
        Assert.DoesNotContain("Regras versão", texto);
    }

    [Fact]
    public void Ler_com_julgar_e_falha_ao_julgar_um_disco_avisa_e_continua()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"))
            .ComDisco(1, Barramento.Usb, CanalFalso.Hitachi160("sat16"));
        var chamadas = 0;
        var julgador = new Julgador(ArquivoDeRegras.Padrao());
        var saida = new StringWriter();
        var codigo = Programa.Executar(
            ["ler", "--julgar", "--saida", PastaTemporaria()], fabrica, () => true, saida, TimeProvider.System,
            l => ++chamadas == 1 ? throw new InvalidOperationException("quebrou") : julgador.Julgar(l));
        var texto = saida.ToString();
        Assert.Equal(1, codigo);   // um disco de verdade ficou sem veredito
        Assert.Equal(1, Ocorrencias(texto, "Não foi possível avaliar este disco (InvalidOperationException). A leitura dele continua no arquivo."));
        Assert.Contains("[1] USB  sat16", texto);
        Assert.Equal(1, Ocorrencias(texto, "NÃO USAR para guardar dados nem vender"));
        Assert.StartsWith("Leitura gravada em ", Linhas(texto)[^1]);
    }

    [Fact]
    public void Sem_serie_com_argumento_sobrando_mostra_o_uso()
    {
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: false, "sem-serie", "a.json", "b.json", "--julgar");
        Assert.Equal(2, codigo);
        Assert.Contains("Use: sonda sem-serie", texto);
    }

    // ---- acabamentos da sonda (etapa 3, tarefa 7) ----

    [Fact]
    public void Sem_serie_com_json_de_tipo_errado_nao_mostra_texto_da_excecao()
    {
        var pasta = PastaTemporaria();
        var entrada = Path.Combine(pasta, "errado.json");
        File.WriteAllText(entrada, "{\"discos\": 5}");
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: false, "sem-serie", entrada, Path.Combine(pasta, "saida.json"));
        Assert.Equal(2, codigo);
        Assert.Equal("O arquivo não é uma leitura válida da sonda.", Linhas(texto).Single());
    }

    [Fact]
    public void Sem_serie_com_leitura_incompleta_diz_o_que_falta_com_o_texto_nosso()
    {
        var pasta = PastaTemporaria();
        var entrada = Path.Combine(pasta, "incompleta.json");
        File.WriteAllText(entrada, "{\"discos\":[null]}");
        var (codigo, texto) = Rodar(new FabricaFalsa(), admin: false, "sem-serie", entrada, Path.Combine(pasta, "saida.json"));
        Assert.Equal(2, codigo);
        Assert.Equal(
            "O arquivo de leitura está incompleto: o disco 1 está vazio. Confira se é um arquivo de leitura da sonda.",
            Linhas(texto).Single());
    }

    static readonly string[] PalavrasEmIngles = ["(?i:hex)", "(?i:character)", "(?i:input string)", "(?i:length)", "Exception", "Object", "Index"];

    void ConferirTextoPortuguesDeLeituraRuim(string[] comando, Captura captura)
    {
        var pasta = PastaTemporaria();
        var entrada = Path.Combine(pasta, "ruim.json");
        File.WriteAllText(entrada, captura.ParaJson());
        var args = comando.Select(c => c == "ENTRADA" ? entrada : c == "SAIDA" ? Path.Combine(pasta, "saida.json") : c).ToArray();
        var saida = new StringWriter();
        var codigo = Programa.Executar(args, new FabricaFalsa(), () => false, saida, TimeProvider.System, null);
        var texto = saida.ToString();
        Assert.Equal(2, codigo);
        Assert.Contains("O arquivo de leitura está incompleto: o bloco", texto);
        foreach (var palavra in PalavrasEmIngles)
            Assert.DoesNotMatch($@"{palavra}", texto);
        Assert.False(File.Exists(Path.Combine(pasta, "saida.json")));
    }

    [Fact]
    public void Sem_serie_com_identify_que_nao_e_hexadecimal_diz_em_portugues_e_sai_com_2() =>
        ConferirTextoPortuguesDeLeituraRuim(["sem-serie", "ENTRADA", "SAIDA"],
            Captura.Nova("sonda", DateTimeOffset.UnixEpoch, [DiscoDeTeste.St2000() with { Identify = "ZZ" }]));

    [Fact]
    public void Sem_serie_com_bloco_smart_de_tamanho_impar_diz_em_portugues_e_sai_com_2()
    {
        var disco = DiscoDeTeste.St2000();
        ConferirTextoPortuguesDeLeituraRuim(["sem-serie", "ENTRADA", "SAIDA"],
            Captura.Nova("sonda", DateTimeOffset.UnixEpoch, [disco with { SmartValores = disco.SmartValores![..^1] }]));
    }

    [Fact]
    public void Julgar_com_identify_que_nao_e_hexadecimal_diz_em_portugues_e_sai_com_2() =>
        ConferirTextoPortuguesDeLeituraRuim(["julgar", "ENTRADA"],
            Captura.Nova("sonda", DateTimeOffset.UnixEpoch, [DiscoDeTeste.St2000() with { Identify = "ZZ" }]));

    [Fact]
    public void Julgar_com_bloco_smart_de_tamanho_impar_diz_em_portugues_e_sai_com_2()
    {
        var disco = DiscoDeTeste.St2000();
        ConferirTextoPortuguesDeLeituraRuim(["julgar", "ENTRADA"],
            Captura.Nova("sonda", DateTimeOffset.UnixEpoch, [disco with { SmartValores = disco.SmartValores![..^1] }]));
    }

    [Fact]
    public void Sem_serie_com_bloco_que_a_limpeza_nao_entende_mostra_o_texto_fixo_e_nao_o_da_excecao()
    {
        var pasta = PastaTemporaria();
        var entrada = Path.Combine(pasta, "curto.json");
        // hexadecimal valido, mas curto demais para a limpeza: o erro dela nao pode chegar a tela
        File.WriteAllText(entrada, Captura.Nova("sonda", DateTimeOffset.UnixEpoch,
            [DiscoDeTeste.St2000() with { Identify = "00FF" }]).ParaJson());
        var saida = new StringWriter();
        var codigo = Programa.Executar(["sem-serie", entrada, Path.Combine(pasta, "saida.json")],
            new FabricaFalsa(), () => false, saida, TimeProvider.System, null);
        Assert.Equal(2, codigo);
        Assert.Equal("O arquivo de leitura está corrompido ou incompleto. Faça a leitura de novo.", Linhas(saida.ToString()).Single());
        Assert.False(File.Exists(Path.Combine(pasta, "saida.json")));
    }

    [Fact]
    public void Julgar_arquivo_em_uso_diz_o_tipo_do_erro_e_nao_a_mensagem_da_excecao()
    {
        var caminho = GravarCaptura(Captura.Nova("sonda", DateTimeOffset.UnixEpoch, [DiscoDeTeste.St2000()]));
        using var trava = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.None);
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Equal(
            "Não foi possível ler ou gravar o arquivo (IOException). Confira se ele existe e se você tem permissão.",
            Linhas(texto).Single());
    }

    [Fact]
    public void Julgar_json_da_sonda_cortado_diz_que_a_leitura_esta_corrompida()
    {
        var caminho = Path.Combine(PastaTemporaria(), "cortado.json");
        File.WriteAllText(caminho, "{\"formato\": 1, \"programa\": \"sonda\", \"discos\": [ {\"windows\": ");
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(2, codigo);
        Assert.Equal(
            NaoConsegui(caminho) + "O arquivo de leitura está corrompido ou incompleto. Faça a leitura de novo.",
            Linhas(texto).Single());
        Assert.DoesNotContain("CrystalDiskInfo, Editar", texto);
    }

    [Fact]
    public void Ler_com_julgar_sai_com_1_quando_um_disco_de_verdade_ficou_sem_veredito()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var saida = new StringWriter();
        var codigo = Programa.Executar(
            ["ler", "--julgar", "--saida", PastaTemporaria()], fabrica, () => true, saida, TimeProvider.System,
            _ => throw new InvalidOperationException("quebrou"));
        Assert.Equal(1, codigo);
        Assert.DoesNotContain("quebrou", saida.ToString());
    }

    [Fact]
    public void Ler_com_julgar_continua_com_0_quando_so_o_veredito_e_ruim()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (codigo, texto) = Rodar(fabrica, admin: true, "ler", "--julgar", "--saida", PastaTemporaria());
        Assert.Equal(0, codigo);
        Assert.Contains("NÃO USAR para guardar dados nem vender", texto);
    }

    [Fact]
    public void Julgar_disco_com_identidade_ilegivel_diz_que_a_identificacao_veio_ilegivel()
    {
        var caminho = GravarCaptura(Captura.Nova("sonda", DateTimeOffset.UnixEpoch,
            [DiscoSemLeitura() with { Identify = "ABCD" }]));
        var (codigo, texto) = Julgar(caminho);
        Assert.Equal(1, codigo);
        Assert.Contains("WDC WD2500BEVT-75ZCT · não foi possível ler este disco: a identificação veio ilegível", Linhas(texto));
        Assert.DoesNotContain("sem resposta", texto);
    }

    [Fact]
    public void Julgar_relatorio_com_disco_nao_lido_termina_com_o_pedido_de_novo_e_nao_cita_grade()
    {
        var texto = File.ReadAllText(Dado("relatorios", "hd1.txt")).Replace("-- IDENTIFY_DEVICE -", "-- OUTRA_COISA -");
        var caminho = Path.Combine(PastaTemporaria(), "sem-identificacao.txt");
        File.WriteAllText(caminho, texto);
        var (codigo, saida) = Julgar(caminho);
        Assert.Equal(1, codigo);
        var naoLidas = Linhas(saida).Where(l => l.Contains("não foi possível ler este disco")).ToList();
        Assert.NotEmpty(naoLidas);
        Assert.All(naoLidas, l =>
        {
            Assert.EndsWith(
                "Peça o relatório de novo: no CrystalDiskInfo, Editar > Copiar, e cole tudo num arquivo de texto.", l);
            Assert.DoesNotContain("IDENTIFY_DEVICE", l);
            Assert.DoesNotContain("grade", l);
        });
    }

    /// <summary>
    /// Nenhum texto de excecao (que pode vir em ingles) vai para a tela da sonda: toda linha de Programa.cs que usa
    /// ".Message" precisa dizer, no comentario, que a mensagem e nossa (escrita por nos, em portugues).
    /// </summary>
    [Fact]
    public void Programa_nao_escreve_mensagem_de_excecao_a_nao_ser_a_marcada_como_nossa()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "src", "LaudoDisco.Sonda", "Programa.cs")))
            pasta = pasta.Parent;
        Assert.NotNull(pasta);
        var linhas = File.ReadAllLines(Path.Combine(pasta.FullName, "src", "LaudoDisco.Sonda", "Programa.cs"));

        var proibidas = linhas
            .Select((l, i) => (Texto: l.Trim(), Numero: i + 1))
            .Where(p => System.Text.RegularExpressions.Regex.IsMatch(p.Texto, @"\.Message\b")
                        && !p.Texto.Contains("// mensagem nossa", StringComparison.Ordinal))
            .Select(p => $"Programa.cs:{p.Numero}: {p.Texto}")
            .ToList();
        Assert.True(proibidas.Count == 0, string.Join(Environment.NewLine, proibidas));

        // e as marcadas sao so as duas de FormatException nossa (leitores da sonda e do relatorio)
        Assert.Equal(2, linhas.Count(l => l.Contains(".Message", StringComparison.Ordinal)));
    }

    sealed class FabricaQueNaoLista : IFabricaDeCanais
    {
        public IReadOnlyList<DescritorWindows> Listar() => throw new IOException("Falha simulada ao listar.");

        public IReadOnlyList<ICanalDeDisco> Abrir(DescritorWindows disco) => throw new NotSupportedException();
    }
}
