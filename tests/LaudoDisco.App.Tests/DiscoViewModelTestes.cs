using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

public sealed class DiscoViewModelTestes
{
    private static readonly ArquivoDeRegras Regras = ArquivoDeRegras.Padrao();
    private static readonly LaudoDisco.Core.Ajuda.TextosDeAjuda Textos = LaudoDisco.Core.Ajuda.TextosDeAjuda.Padrao();

    private static DiscoViewModel Criar(DiscoCapturado d, OrigemDaLeitura origem = OrigemDaLeitura.Direta) =>
        new(d, origem, Regras, Textos);

    private static DiscoViewModel Seagate500() => Criar(CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142"));

    [Fact]
    public void Seagate_500_pelo_adaptador_USB_mostra_nome_subtitulo_e_tipo()
    {
        var d = Seagate500();
        Assert.Equal("Seagate 500 GB", d.NomeCurto);
        Assert.Equal("HD de 2,5\" · 500,1 GB · adaptador USB", d.Subtitulo);
        Assert.Equal("HD de 2,5\" · USB", d.TipoELigacao);
        Assert.True(d.EhDisco);
        Assert.Null(d.MotivoCurto);
        Assert.Null(d.MotivoCompleto);
    }

    [Fact]
    public void Seagate_500_tem_o_veredito_do_julgador_e_o_rodape_das_regras()
    {
        var d = Seagate500();
        Assert.Equal(Veredito.NaoUsar, d.Veredito);
        Assert.True(d.TemVeredito);
        Assert.Equal("Não usar", d.TextoDoSelo);
        Assert.Equal("Superfície não testada · Regras " + Regras.Versao, d.Rodape);
        Assert.All(d.Defeito.Concat(d.Trato), a => Assert.NotNull(a.Explicacao));
        Assert.Equal("Erros incorrigíveis registrados", d.Defeito[0].Explicacao.Titulo);
        Assert.Equal("Não usar", d.Defeito[0].TextoDoNivel);
    }

    [Fact]
    public void Os_numeros_trazem_a_explicacao_de_cada_um()
    {
        var d = Seagate500();
        Assert.Equal(["Horas ligado", "Vezes ligado", "Temperatura", "Máxima"], d.Numeros.Select(n => n.Rotulo));
        Assert.Equal(["Horas ligado", "Vezes ligado", "Temperatura agora", "Maior temperatura já registrada"],
            d.Numeros.Select(n => n.Explicacao.Titulo));
        Assert.Contains("8.138", d.Numeros[0].Explicacao.NesteDisco);
    }

    [Fact]
    public void Identificacao_para_a_janela_tecnica()
    {
        var d = Seagate500();
        Assert.StartsWith("SERIE-TROCADA-", d.Serie);
        Assert.NotEqual("não informado", d.Firmware);
        Assert.Equal("500,1 GB", d.Capacidade);
        Assert.Equal("adaptador USB", d.Ligacao);
        Assert.Equal("SAT (leitura por USB)", d.CanalDeLeitura);
        Assert.Equal(4, d.Indice);
    }

    [Fact]
    public void Itens_tecnicos_do_HD_casam_por_codigo_com_nome_limite_e_bruto()
    {
        var itens = Seagate500().ItensTecnicos;
        Assert.All(itens, i => Assert.Matches("^[0-9A-F]{2}$", i.Codigo));
        var bb = Assert.Single(itens, i => i.Codigo == "BB");
        Assert.Equal("Erros incorrigíveis registrados", bb.Nome);
        Assert.Equal("4.149", bb.Bruto);
        Assert.All(itens, i => Assert.NotEqual("", i.Limite));
    }

    [Fact]
    public void Sem_o_bloco_de_limites_o_limite_de_cada_item_e_um_traco()
    {
        var sem = CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142") with { SmartLimites = null };
        var itens = Criar(sem).ItensTecnicos;
        Assert.NotEmpty(itens);
        Assert.All(itens, i => Assert.Equal("—", i.Limite));
    }

    [Fact]
    public void Disco_aprovado_nao_tem_nada_a_apontar_e_os_numeros_vem_preenchidos()
    {
        var d = Criar(CapturaDeTeste.Disco("rodada-3.json", "ST2000DM008-2UB102"));
        Assert.Equal(Veredito.PodeUsar, d.Veredito);
        Assert.Equal("Pode usar", d.TextoDoSelo);
        Assert.Equal("Nenhum problema encontrado nos dados que o disco informa.", d.MotivoPrincipal);
        Assert.False(d.TemMotivoPrincipal);
        Assert.Equal(4, d.Numeros.Count);
        Assert.DoesNotContain(d.Numeros, n => n.Valor == "não informado");
        Assert.Empty(d.Defeito);
        Assert.Empty(d.Uso);
        // O item "para saber" do Seagate aparece no grupo dele sem virar motivo do veredito.
        var paraSaber = Assert.Single(d.Trato);
        Assert.Equal(("Para saber", "Voos altos da cabeça de gravação: 566."), (paraSaber.TextoDoNivel, paraSaber.Motivo));
        Assert.Empty(d.Leitura);
        Assert.Equal("HD de 3,5\"", d.TipoELigacao);
        Assert.EndsWith("ligado na placa-mãe", d.Subtitulo);
    }

    [Fact]
    public void Nvme_troca_a_maxima_pela_vida_usada()
    {
        var d = Criar(CapturaDeTeste.Disco("rodada-3.json", "X15 Lite SSD 512GB"));
        Assert.Equal(["Horas ligado", "Vezes ligado", "Temperatura", "Vida usada"], d.Numeros.Select(n => n.Rotulo));
        Assert.EndsWith("%", d.Numeros[3].Valor);
        Assert.Equal("SSD NVMe · 512 GB", d.TipoELigacao);
        Assert.True(d.EhNvme);
        Assert.Equal("X15 Lite SSD 512GB", d.NomeCurto);
    }

    [Fact]
    public void Nvme_tem_as_linhas_do_registro_de_saude_so_com_nome_e_valor()
    {
        var itens = Criar(CapturaDeTeste.Disco("rodada-3.json", "MTFDHBL256TDQ")).ItensTecnicos;
        Assert.Equal(
            ["Aviso crítico", "Temperatura", "Reserva de blocos", "Limite da reserva", "Vida usada", "Horas ligado",
             "Vezes ligado", "Desligamentos sem aviso", "Erros de mídia", "Entradas no registro de erros", "Dados lidos",
             "Dados gravados"],
            itens.Select(i => i.Nome));
        Assert.All(itens, i =>
        {
            Assert.NotEqual("", i.Atual);
            Assert.Equal("", i.Codigo + i.Pior + i.Limite + i.Bruto);
        });
        Assert.EndsWith("°C", itens[1].Atual);
        Assert.Matches(@"^[\d.,]+ [GT]B$", itens[10].Atual);
    }

    [Fact]
    public void WD_pelo_USB_mostra_a_maxima_como_nao_informada()
    {
        var d = Criar(CapturaDeTeste.Disco("rodada-1.json", "WDC WD2500BEVT-75ZCT2"));
        Assert.Equal("WD 250 GB", d.NomeCurto);
        Assert.Equal("não informado", d.Numeros[3].Valor);
        Assert.StartsWith("Este disco não informa este dado", d.Numeros[3].Explicacao.NesteDisco);
    }

    [Fact]
    public void Adaptador_sem_disco_fica_sem_veredito_com_o_motivo()
    {
        var d = Criar(CapturaDeTeste.Carregar("rodada-3.json").Discos.Single(x => x.Windows.Produto == "UDISK"));
        Assert.False(d.EhDisco);
        Assert.Null(d.Veredito);
        Assert.False(d.TemVeredito);
        Assert.Null(d.TextoDoSelo);
        Assert.Null(d.MotivoPrincipal);
        Assert.Equal("Sem disco reconhecido", d.MotivoCurto);
        Assert.Equal(ClassificadorDeAparelho.MotivoSemMidia, d.MotivoCompleto);
        Assert.Equal("BR25 UDISK", d.NomeCurto);
        Assert.Empty(d.Numeros);
        Assert.Empty(d.Defeito);
        Assert.Empty(d.ItensTecnicos);
        Assert.Equal("", d.TipoELigacao);
    }

    [Fact]
    public void Pendrive_parece_pendrive()
    {
        var d = Criar(CapturaDeTeste.Carregar("rodada-3.json").Discos.Single(x => x.Windows.Produto == "Cruzer Blade"));
        Assert.False(d.EhDisco);
        Assert.Equal("Parece pendrive", d.MotivoCurto);
        Assert.Equal(ClassificadorDeAparelho.MotivoNaoEhDisco, d.MotivoCompleto);
        Assert.Null(d.Veredito);
    }

    private static DiscoCapturado SemIdentidade(string modelo, Barramento barramento) =>
        CapturaDeTeste.Disco("rodada-3.json", modelo) with
        {
            Windows = CapturaDeTeste.Disco("rodada-3.json", modelo).Windows with { Barramento = barramento },
            Identify = null,
            Erros = [new ErroRegistrado("Identificar", 50, "Ligue o disco direto na placa-mãe ou use outro adaptador.", "sat12", "estado=02")],
        };

    [Fact]
    public void Disco_nao_lido_pelo_USB_diz_o_que_fazer_com_remover_com_seguranca_e_nao_mostra_o_erro_gravado()
    {
        var d = Criar(SemIdentidade("ST500VT000-1DK142", Barramento.Usb));
        Assert.False(d.EhDisco);
        Assert.Null(d.Veredito);
        Assert.Equal("Não foi possível ler", d.MotivoCurto);
        Assert.Equal(
            "Não foi possível ler este disco. Use a opção \"Remover com segurança\" do Windows, confira o cabo USB do " +
            "adaptador e clique em Atualizar lista.", d.MotivoCompleto);
    }

    [Theory]
    [InlineData(Barramento.Sata)]
    [InlineData(Barramento.Nvme)]
    [InlineData(Barramento.Outro)]
    [InlineData(Barramento.Desconhecido)]
    public void Disco_nao_lido_interno_ou_desconhecido_manda_ler_de_novo_e_desligar_antes_de_mexer_no_cabo(Barramento barramento)
    {
        var d = Criar(SemIdentidade("ST2000DM008-2UB102", barramento));
        Assert.Equal(
            "Não foi possível ler este disco. Clique em Atualizar lista. Se continuar assim, o cabo de dentro do computador " +
            "pode estar solto: desligue o computador, tire da tomada e peça ajuda a quem entende para conferir.",
            d.MotivoCompleto);
    }

    [Fact]
    public void Disco_nao_lido_de_um_relatorio_pede_o_relatorio_de_novo_sem_conselho_de_cabo()
    {
        var d = Criar(SemIdentidade("ST500VT000-1DK142", Barramento.Usb), OrigemDaLeitura.RelatorioImportado);
        Assert.Equal("Não foi possível ler este disco. " + Julgador.PecaDeNovo, d.MotivoCompleto);
        Assert.DoesNotContain("IDENTIFY", d.MotivoCompleto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cabo", d.MotivoCompleto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disco_nao_lido_de_um_arquivo_de_leitura_do_programa_nao_manda_pedir_relatorio_do_CrystalDiskInfo()
    {
        var d = new DiscoViewModel(SemIdentidade("ST500VT000-1DK142", Barramento.Usb), OrigemDaLeitura.Direta, Regras, Textos,
            deArquivo: true);
        Assert.Equal(
            "Não foi possível ler este disco. Este arquivo não traz a leitura deste disco. " +
            "Faça a leitura de novo no computador onde o disco está ligado.",
            d.MotivoCompleto);
        Assert.DoesNotContain("CrystalDiskInfo", d.MotivoCompleto, StringComparison.Ordinal);
        Assert.DoesNotContain("cabo", d.MotivoCompleto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disco_nao_lido_sem_permissao_de_administrador_diz_isso_e_nao_fala_de_cabo()
    {
        var d = new DiscoViewModel(SemIdentidade("ST500VT000-1DK142", Barramento.Sata), OrigemDaLeitura.Direta, Regras, Textos,
            semPermissao: true);
        Assert.StartsWith("Não foi possível ler este disco. ", d.MotivoCompleto);
        Assert.Contains("permissão de administrador", d.MotivoCompleto);
        Assert.DoesNotContain("cabo", d.MotivoCompleto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disco_com_achado_mostra_o_rotulo_do_motivo_e_os_itens_tem_nome_para_o_leitor_de_tela()
    {
        var d = Criar(CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142"));
        Assert.True(d.TemMotivoPrincipal);
        Assert.Equal(d.Numeros[0].Rotulo + ": " + d.Numeros[0].Valor, d.Numeros[0].ToString());
        Assert.Equal(d.Defeito[0].TextoDoNivel + ": " + d.Defeito[0].Motivo, d.Defeito[0].ToString());
        Assert.Equal($"{d.ItensTecnicos[0].Codigo} {d.ItensTecnicos[0].Nome}: {d.ItensTecnicos[0].Atual}", d.ItensTecnicos[0].ToString());
    }

    [Fact]
    public void Disco_sem_identidade_e_sem_erro_registrado_tem_o_mesmo_texto_fixo()
    {
        var disco = CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142") with { Identify = null, Erros = [] };
        Assert.StartsWith("Não foi possível ler este disco. ", Criar(disco).MotivoCompleto);
        Assert.False(Criar(disco).TemDetalhesDaLeitura);
    }

    [Fact]
    public void Os_erros_gravados_ficam_so_nos_detalhes_da_leitura_como_dados()
    {
        var d = Criar(SemIdentidade("ST500VT000-1DK142", Barramento.Usb));
        Assert.True(d.TemDetalhesDaLeitura);
        Assert.Contains("Identificar", d.DetalhesDaLeitura);
        Assert.Contains("sat12", d.DetalhesDaLeitura);
        Assert.Contains("50", d.DetalhesDaLeitura);
        Assert.Contains("estado=02", d.DetalhesDaLeitura);
        Assert.Contains("Ligue o disco direto na placa-mãe ou use outro adaptador.", d.DetalhesDaLeitura);
        Assert.DoesNotContain("Ligue o disco", d.MotivoCompleto);
        Assert.DoesNotContain("estado=02", d.TextoParaCopiar);
    }

    [Fact]
    public void Aparelho_que_nao_e_disco_mostra_o_texto_atual_do_classificador_e_nao_o_gravado()
    {
        var pendrive = CapturaDeTeste.Carregar("rodada-3.json").Discos.Single(x => x.Windows.Produto == "Cruzer Blade");
        Assert.Contains(pendrive.Erros, e => e.Mensagem.Contains("use outro adaptador", StringComparison.Ordinal));
        var d = Criar(pendrive);
        Assert.Equal(ClassificadorDeAparelho.MotivoNaoEhDisco, d.MotivoCompleto);
        Assert.True(d.TemDetalhesDaLeitura);
    }

    // ---- a serie do Windows nunca aparece no nome ----

    [Fact]
    public void A_serie_do_Windows_some_do_nome_montado_pelo_Windows()
    {
        var disco = CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142") with
        {
            Windows = CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142").Windows with
            {
                Fabricante = "Generic", Produto = "USB Disk SERIE-FALSA-77", Serie = "SERIE-FALSA-77",
            },
            Identify = null,
            Erros = [],
        };
        var d = Criar(disco);
        Assert.DoesNotContain("SERIE-FALSA-77", d.Modelo);
        Assert.DoesNotContain("SERIE-FALSA-77", d.NomeCurto);
        Assert.DoesNotContain("SERIE-FALSA-77", d.TextoParaLeitorDeTela);
        Assert.Equal("Generic USB Disk …", d.Modelo);
    }

    [Theory]
    [InlineData("Generic Disk ABCD1234", "ABCD1234", "Generic Disk …")]
    [InlineData("Generic Disk abcd1234", "ABCD1234", "Generic Disk …")]
    [InlineData("Generic Disk ABCD1234", "  ABCD1234\0 ", "Generic Disk …")]
    [InlineData("Disco 123 da marca", "123", "Disco 123 da marca")]   // serie curta demais: apagaria pedacos comuns
    [InlineData("Disco sem serie", "", "Disco sem serie")]
    [InlineData("Disco sem serie", null, "Disco sem serie")]
    [InlineData("X ABCD X ABCD", "ABCD", "X … X …")]
    public void A_mascara_de_serie_troca_toda_ocorrencia_da_serie(string texto, string? serie, string esperado) =>
        Assert.Equal(esperado, SerieEscondida.Em(texto, serie));

    // ---- disco que nao pode ser mostrado ----

    [Fact]
    public void Disco_que_nao_pode_ser_mostrado_vira_item_com_o_tipo_do_erro_so_nos_detalhes()
    {
        var disco = CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142");
        var d = DiscoViewModel.NaoMostrado(disco, new InvalidOperationException("texto-cru-em-ingles"));
        Assert.False(d.EhDisco);
        Assert.Null(d.Veredito);
        Assert.Equal("Não foi possível mostrar", d.MotivoCurto);
        Assert.StartsWith("Não foi possível mostrar este disco.", d.MotivoCompleto);
        Assert.Contains("InvalidOperationException", d.DetalhesDaLeitura);
        Assert.DoesNotContain("texto-cru-em-ingles", d.DetalhesDaLeitura + d.MotivoCompleto + d.Modelo);
        Assert.DoesNotContain("InvalidOperationException", d.MotivoCompleto);
        Assert.Equal(disco.Windows.Indice, d.Indice);
        Assert.Empty(d.Numeros);
        Assert.Empty(d.ItensTecnicos);
    }

    [Fact]
    public void Disco_que_nao_pode_ser_mostrado_sem_nem_o_descritor_do_Windows_tem_nome_generico()
    {
        var d = DiscoViewModel.NaoMostrado(null, new NullReferenceException());
        Assert.Equal("Disco sem nome", d.Modelo);
        Assert.Contains("NullReferenceException", d.DetalhesDaLeitura);
    }

    [Fact]
    public void Leitura_incoerente_nao_vira_pode_usar()
    {
        var disco = CapturaDeTeste.Disco("rodada-3.json", "ST2000DM008-2UB102") with
        {
            Coerencia = new Coerencia(false, ["Os dados parecem de outro disco."]),
        };
        var d = Criar(disco);
        Assert.Equal(Veredito.SemDadosSuficientes, d.Veredito);
        Assert.Equal("Sem dados", d.TextoDoSelo);
        Assert.NotEmpty(d.Leitura);
    }

    [Fact]
    public void Relatorio_importado_vira_discos_com_veredito_e_diz_que_nao_tem_canal()
    {
        var captura = LaudoDisco.Core.Importacao.RelatorioCrystalDiskInfo.Ler(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", "hd2.txt")));
        var discos = captura.Discos.Select(x => Criar(x, OrigemDaLeitura.RelatorioImportado)).ToList();
        Assert.Equal(4, discos.Count);
        Assert.All(discos, d => Assert.Equal("relatório do CrystalDiskInfo", d.CanalDeLeitura));
        Assert.Equal(Veredito.NaoUsar, discos.Single(d => d.Modelo == "ST500VT000-1DK142").Veredito);
    }

    // ---- textos montados para a tela (so apresentacao) ----

    [Fact]
    public void A_lista_tecnica_copiada_nao_leva_a_serie()
    {
        var d = Seagate500();
        Assert.StartsWith("SERIE-TROCADA-", d.Serie);
        var texto = d.TextoParaCopiar;
        Assert.DoesNotContain(d.Serie, texto);
        Assert.DoesNotContain("SERIE", texto);
        var linhas = texto.Split(Environment.NewLine);
        Assert.Equal("Modelo\t" + d.Modelo, linhas[0]);
        Assert.Contains("Firmware\t" + d.Firmware, linhas);
        Assert.Contains("Capacidade\t" + d.Capacidade, linhas);
        Assert.Contains("Ligação\t" + d.Ligacao, linhas);
        Assert.Contains("Canal usado na leitura\t" + d.CanalDeLeitura, linhas);
        Assert.Contains("Código\tNome\tAtual\tPior\tLimite\tValor bruto", linhas);
        foreach (var i in d.ItensTecnicos)
            Assert.Contains(string.Join('\t', i.Codigo, i.Nome, i.Atual, i.Pior, i.Limite, i.Bruto), linhas);
    }

    [Fact]
    public void A_lista_tecnica_copiada_do_nvme_tem_nome_e_valor()
    {
        var d = Criar(CapturaDeTeste.Disco("rodada-3.json", "X15 Lite SSD 512GB"));
        Assert.DoesNotContain(d.Serie, d.TextoParaCopiar);
        var linhas = d.TextoParaCopiar.Split(Environment.NewLine);
        Assert.Contains("Nome\tValor", linhas);
        foreach (var i in d.ItensTecnicos) Assert.Contains(i.Nome + "\t" + i.Atual, linhas);
    }

    [Fact]
    public void O_leitor_de_tela_ouve_nome_tipo_e_selo_ou_o_motivo()
    {
        Assert.Equal("Seagate 500 GB, HD de 2,5\" · USB, Não usar", Seagate500().TextoParaLeitorDeTela);
        var pendrive = CapturaDeTeste.Carregar("rodada-3.json").Discos.Select(x => Criar(x)).Single(x => x.Modelo == "BR25 UDISK");
        Assert.Equal(pendrive.NomeCurto + ", " + pendrive.MotivoCurto, pendrive.TextoParaLeitorDeTela);
    }
}
