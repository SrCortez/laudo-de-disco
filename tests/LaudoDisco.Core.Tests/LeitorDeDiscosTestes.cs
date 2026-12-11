using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests;

public class LeitorDeDiscosTestes
{
    // CanalFalso: implementa ICanalDeDisco com blocos entregues no construtor e
    // uma lista de etapas que devem lancar ErroDeLeitura. FabricaFalsa devolve os
    // discos e canais configurados; "Abrir" pode ser configurado para lancar.

    [Fact]
    public void Disco_que_nao_responde_nao_impede_a_leitura_dos_outros()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.QueFalhaEmTudo("sat12"), CanalFalso.QueFalhaEmTudo("sat16"))
            .ComDisco(1, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var captura = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste");
        Assert.Equal(2, captura.Discos.Count);
        Assert.Null(captura.Discos[0].Identify);
        Assert.NotEmpty(captura.Discos[0].Erros);
        Assert.NotNull(captura.Discos[1].Identify);
        Assert.True(captura.Discos[1].Coerencia.Coerente);
    }

    [Fact]
    public void Disco_removido_no_meio_fica_com_o_que_foi_lido_e_o_erro_registrado()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata").FalhandoEm("SmartLerLimites", 21));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.NotNull(disco.SmartValores);
        Assert.Null(disco.SmartLimites);
        Assert.Contains(disco.Erros, e => e.CodigoWindows == 21);
        Assert.False(disco.Coerencia.Coerente);
    }

    [Fact]
    public void Segundo_canal_e_usado_quando_o_primeiro_falha()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.QueFalhaEmTudo("sat12"), CanalFalso.Hitachi160("sat16"));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.Equal("sat16", disco.Canal);
        Assert.NotNull(disco.Identify);
        Assert.Contains(disco.Erros, e => e.Etapa == "Identificar");   // erro do canal anterior fica registrado
    }

    [Fact]
    public void Abrir_que_lanca_vira_erro_do_disco()
    {
        var fabrica = new FabricaFalsa().ComDiscoQueNaoAbre(0, Barramento.Usb, codigo: 5);
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.Contains(disco.Erros, e => e.CodigoWindows == 5);
        Assert.Null(disco.Canal);
    }

    [Fact]
    public void Sem_identidade_o_disco_nao_e_coerente()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.QueFalhaEmTudo("sat12"));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.Null(disco.Canal);
        Assert.False(disco.Coerencia.Coerente);
        Assert.Equal(["Não foi possível ler a identidade do disco."], disco.Coerencia.Motivos);
    }

    [Fact]
    public void Leitura_completa_guarda_blocos_estado_e_data()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata"));
        var captura = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste");
        var disco = captura.Discos[0];
        Assert.Equal(1, captura.Formato);
        Assert.Equal("teste", captura.Programa);
        Assert.Equal("ata", disco.Canal);
        Assert.Equal(EstadoGeralSmart.Bom, disco.EstadoGeral);
        Assert.Equal(Convert.ToHexString(LeitorHex.Ler("hitachi160-identify.hex")), disco.Identify);
        Assert.Empty(disco.Erros);
        Assert.Null(disco.NvmeIdentify);
    }

    [Fact]
    public void Canal_nvme_le_identidade_e_saude()
    {
        var saude = LeitorHex.Ler("x15-saude.hex");
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Nvme, CanalFalso.Nvme("nvme", new byte[4096], saude));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.Equal("nvme", disco.Canal);
        Assert.Equal(Convert.ToHexString(saude), disco.NvmeSaude);
        Assert.NotNull(disco.NvmeIdentify);
        Assert.Null(disco.Identify);
        Assert.True(disco.Coerencia.Coerente);
    }

    [Fact]
    public void Conferencia_que_falha_guarda_os_blocos_e_diz_o_que_fazer()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata"));
        var leitor = new LeitorDeDiscos(fabrica, TimeProvider.System,
            (_, _, _, _) => throw new InvalidOperationException("falha simulada na conferência."));
        var disco = leitor.LerTudo("teste").Discos[0];
        Assert.NotNull(disco.Identify);
        Assert.NotNull(disco.SmartValores);
        Assert.NotNull(disco.SmartLimites);
        Assert.False(disco.Coerencia.Coerente);
        Assert.Equal(
            ["Não foi possível conferir a leitura (InvalidOperationException). Leia de novo; se repetir, " +
             "guarde a captura para análise."],
            disco.Coerencia.Motivos);
    }

    [Fact]
    public void Bloco_de_tamanho_errado_vira_erro_que_diz_o_que_fazer()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Nvme, CanalFalso.Nvme("nvme", new byte[100], new byte[512]));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.Null(disco.NvmeIdentify);
        Assert.Contains(disco.Erros, e => e.Canal == "nvme" && e.Mensagem ==
            "O disco devolveu um bloco de 100 bytes em vez de 4096. Se o disco estiver num adaptador USB, use a opção \"Remover com segurança\" do Windows, confira o cabo USB e o adaptador, troque de porta e leia de novo. Se o disco for interno, desligue o computador e tire-o da tomada antes de mexer no cabo; se nunca fez isso, peça ajuda a quem entende.");
    }

    [Fact]
    public void Erro_registrado_leva_o_canal_e_o_detalhe_do_canal_sem_prefixo_na_mensagem()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12").FalhandoEm("SmartLerLimites", 121, "devolvidos=0"));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        var erro = Assert.Single(disco.Erros);
        Assert.Equal(new ErroRegistrado("SmartLerLimites", 121, "Falha simulada em SmartLerLimites.", "sat12", "devolvidos=0"),
            erro with { Codigo = null });
    }

    [Fact]
    public void Erro_ao_abrir_nao_tem_canal()
    {
        var fabrica = new FabricaFalsa().ComDiscoQueNaoAbre(0, Barramento.Usb, codigo: 5);
        var erro = Assert.Single(new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0].Erros);
        Assert.Null(erro.Canal);
        Assert.Null(erro.Detalhe);
    }

    [Fact]
    public void Excecao_inesperada_numa_etapa_vira_etapa_Inesperado_sem_o_texto_da_excecao()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb,
            CanalFalso.Hitachi160("sat12").LancandoEm("SmartLerLimites", new InvalidOperationException("Object reference not set")));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        var erro = Assert.Single(disco.Erros);
        Assert.Equal(
            new ErroRegistrado("Inesperado", 0, "Erro inesperado ao ler este disco (InvalidOperationException).", "sat12"),
            erro with { Codigo = null });
    }

    [Fact]
    public void Excecao_inesperada_ao_abrir_fica_sem_canal_e_sem_o_texto_da_excecao()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        fabrica.AoAbrir = _ => throw new InvalidOperationException("Sequence contains no elements");
        var erro = Assert.Single(new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0].Erros);
        Assert.Equal(new ErroRegistrado("Inesperado", 0, "Erro inesperado ao ler este disco (InvalidOperationException)."), erro with { Codigo = null });
    }

    [Fact]
    public void Estado_geral_desconhecido_vira_aviso_com_o_motivo_do_canal()
    {
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb,
            CanalFalso.Hitachi160("sat12").ComEstado(EstadoGeralSmart.Desconhecido, "devolvidos=88; sense=70"));
        var disco = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste").Discos[0];
        Assert.Equal(EstadoGeralSmart.Desconhecido, disco.EstadoGeral);
        Assert.Equal(
            new ErroRegistrado("SmartEstadoGeral", 0,
                "O disco não informou o autodiagnóstico geral por este caminho. Isso é comum em adaptadores USB; " +
                "os outros dados continuam valendo.", "sat12", "devolvidos=88; sense=70"),
            Assert.Single(disco.Erros) with { Codigo = null });
        Assert.NotNull(disco.SmartValores);
    }

    [Fact]
    public void Duracao_de_cada_disco_vem_do_relogio_injetado()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata"))
            .ComDiscoQueNaoAbre(1, Barramento.Usb, 5);
        var captura = new LeitorDeDiscos(fabrica, new RelogioFalso(passoMs: 250)).LerTudo("teste");
        Assert.All(captura.Discos, d => Assert.Equal(250, d.DuracaoMs));
    }

    [Fact]
    public void Avisa_antes_e_depois_de_cada_disco_na_ordem()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata"))
            .ComDiscoQueNaoAbre(3, Barramento.Usb, 5)
            .ComDisco(4, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var eventos = new List<string>();
        var terminados = new List<DiscoCapturado>();
        var captura = new LeitorDeDiscos(fabrica, TimeProvider.System).LerTudo("teste",
            aoComecar: w => eventos.Add($"comecar {w.Indice}"),
            aoTerminar: d => { eventos.Add($"terminar {d.Windows.Indice}"); terminados.Add(d); });
        Assert.Equal(
            ["comecar 0", "terminar 0", "comecar 3", "terminar 3", "comecar 4", "terminar 4"], eventos);
        Assert.Equal(captura.Discos, terminados);
    }

    [Fact]
    public void Captura_registra_sistema_e_versao()
    {
        var captura = new LeitorDeDiscos(new FabricaFalsa(), TimeProvider.System).LerTudo("teste");
        Assert.Equal(Environment.OSVersion.VersionString, captura.Sistema);
        Assert.False(string.IsNullOrWhiteSpace(captura.Versao));
    }
}

/// <summary>Relogio de teste: cada leitura do contador anda <c>passoMs</c> milissegundos.</summary>
sealed class RelogioFalso(long passoMs) : TimeProvider
{
    long _agora;

    public override long TimestampFrequency => 1000;

    public override long GetTimestamp()
    {
        var t = _agora;
        _agora += passoMs;
        return t;
    }
}
