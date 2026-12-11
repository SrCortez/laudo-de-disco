using System.Buffers.Binary;
using System.Text;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Leitura;

namespace LaudoDisco.Core.Tests;

/// <summary>Partes puras dos canais do Windows: montagem dos pedidos e leitura das respostas, sem disco.</summary>
public class CanaisDoWindowsTestes
{
    // ---------- SAT: CDB ----------

    [Fact]
    public void Cdb12_de_smart_ler_valores() =>
        Assert.Equal(
            new byte[] { 0xA1, 0x08, 0x0E, 0xD0, 0x01, 0x00, 0x4F, 0xC2, 0xA0, 0xB0, 0x00, 0x00 },
            CanalSat.MontarCdb(ComandoAta.SmartLerValores, 12));

    [Fact]
    public void Cdb12_de_smart_estado_geral() =>
        Assert.Equal(
            new byte[] { 0xA1, 0x06, 0x20, 0xDA, 0x00, 0x00, 0x4F, 0xC2, 0xA0, 0xB0, 0x00, 0x00 },
            CanalSat.MontarCdb(ComandoAta.SmartEstadoGeral, 12));

    [Fact]
    public void Cdb16_de_identificar() =>
        Assert.Equal(
            new byte[] { 0x85, 0x08, 0x0E, 0, 0x00, 0, 0x01, 0, 0x00, 0, 0x00, 0, 0x00, 0xA0, 0xEC, 0 },
            CanalSat.MontarCdb(ComandoAta.Identificar, 16));

    [Fact]
    public void Cdb_recusa_comando_fora_da_lista() =>
        Assert.Throws<InvalidOperationException>(() =>
            CanalSat.MontarCdb(new ComandoAta(0x30, 0, 1, 0, 0, 0, true), 12));

    [Fact]
    public void Pedido_sat_com_dados_tem_cabecalho_de_56_sense_e_bloco()
    {
        var p = CanalSat.MontarPedido(ComandoAta.SmartLerLimites, 16);
        Assert.Equal(56 + 32 + 512, p.Length);
        Assert.Equal(56, BinaryPrimitives.ReadUInt16LittleEndian(p));            // Length
        Assert.Equal(16, p[6]);                                                  // CdbLength
        Assert.Equal(32, p[7]);                                                  // SenseInfoLength
        Assert.Equal(1, p[8]);                                                   // DataIn = SCSI_IOCTL_DATA_IN
        Assert.Equal(512u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(12)));  // DataTransferLength
        Assert.Equal(30u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(16)));   // TimeOutValue
        Assert.Equal(88ul, BinaryPrimitives.ReadUInt64LittleEndian(p.AsSpan(24)));  // DataBufferOffset
        Assert.Equal(56u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(32)));   // SenseInfoOffset
        Assert.Equal(CanalSat.MontarCdb(ComandoAta.SmartLerLimites, 16), p[36..52]);
    }

    [Fact]
    public void Pedido_sat_sem_dados_nao_reserva_bloco()
    {
        var p = CanalSat.MontarPedido(ComandoAta.SmartEstadoGeral, 12);
        Assert.Equal(56 + 32, p.Length);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(12)));
        Assert.Equal(0ul, BinaryPrimitives.ReadUInt64LittleEndian(p.AsSpan(24)));
    }

    // ---------- SAT: sense ----------

    static byte[] SenseComDescritorAta(byte lbaMedio, byte lbaAlto)
    {
        var s = new byte[32];
        s[0] = 0x72;      // formato de descritor, erro atual
        s[1] = 0x01;      // RECOVERED ERROR
        s[2] = 0x00;
        s[3] = 0x1D;      // ATA PASS THROUGH INFORMATION AVAILABLE
        s[7] = 14;        // tamanho adicional: um descritor de 14 bytes
        s[8] = 0x09;      // ATA Status Return
        s[9] = 0x0C;
        s[8 + 9] = lbaMedio;
        s[8 + 11] = lbaAlto;
        s[8 + 13] = 0x50; // estado
        return s;
    }

    [Fact]
    public void Sense_com_assinatura_boa_e_bom() =>
        Assert.Equal(EstadoGeralSmart.Bom, CanalSat.LerEstadoDoSense(SenseComDescritorAta(0x4F, 0xC2)));

    [Fact]
    public void Sense_com_assinatura_de_limite_ultrapassado_vai_falhar() =>
        Assert.Equal(EstadoGeralSmart.VaiFalhar, CanalSat.LerEstadoDoSense(SenseComDescritorAta(0xF4, 0x2C)));

    [Fact]
    public void Sense_acha_o_descritor_ata_depois_de_outro_descritor()
    {
        var s = new byte[32];
        s[0] = 0x72;
        s[7] = 4 + 14;
        s[8] = 0x00; s[9] = 0x02;              // descritor qualquer de 4 bytes
        s[12] = 0x09; s[13] = 0x0C;
        s[12 + 9] = 0x4F; s[12 + 11] = 0xC2;
        Assert.Equal(EstadoGeralSmart.Bom, CanalSat.LerEstadoDoSense(s));
    }

    [Fact]
    public void Sense_sem_descritor_ata_e_desconhecido()
    {
        var s = new byte[32];
        s[0] = 0x72;
        s[7] = 0;
        Assert.Equal(EstadoGeralSmart.Desconhecido, CanalSat.LerEstadoDoSense(s));
    }

    // Formato fixo (SAT, ATA PASS-THROUGH com CK_COND): bytes 3-6 = ERROR, STATUS, DEVICE, COUNT;
    // bytes 8-11 = flags, LBA(7:0), LBA(15:8) (medio), LBA(23:16) (alto).
    static byte[] SenseFixo(byte codigoDeResposta, byte lbaMedio, byte lbaAlto, int tamanho = 18)
    {
        var s = new byte[32];
        s[0] = codigoDeResposta;
        s[2] = 0x01;      // RECOVERED ERROR
        s[4] = 0x50;      // estado
        s[7] = 10;
        s[10] = lbaMedio;
        s[11] = lbaAlto;
        s[12] = 0x00; s[13] = 0x1D;
        return s[..tamanho];
    }

    [Theory]
    [InlineData(0x70)]
    [InlineData(0x71)]
    [InlineData(0xF0)]   // bit 7 (VALID) ligado: so os 7 bits de baixo contam
    public void Sense_em_formato_fixo_com_assinatura_boa_e_bom(byte codigo) =>
        Assert.Equal(EstadoGeralSmart.Bom, CanalSat.LerEstadoDoSense(SenseFixo(codigo, 0x4F, 0xC2)));

    [Fact]
    public void Sense_em_formato_fixo_com_limite_ultrapassado_vai_falhar() =>
        Assert.Equal(EstadoGeralSmart.VaiFalhar, CanalSat.LerEstadoDoSense(SenseFixo(0x70, 0xF4, 0x2C)));

    [Theory]
    [InlineData(0x00, 0x00)]
    [InlineData(0x4F, 0x2C)]
    [InlineData(0xC2, 0x4F)]
    public void Sense_em_formato_fixo_com_outros_valores_e_desconhecido(byte medio, byte alto) =>
        Assert.Equal(EstadoGeralSmart.Desconhecido, CanalSat.LerEstadoDoSense(SenseFixo(0x70, medio, alto)));

    [Fact]
    public void Sense_em_formato_fixo_cortado_em_11_bytes_e_desconhecido() =>
        Assert.Equal(EstadoGeralSmart.Desconhecido, CanalSat.LerEstadoDoSense(SenseFixo(0x70, 0x4F, 0xC2, 11)));

    [Fact]
    public void Sense_em_formato_fixo_com_assinatura_fora_do_lugar_e_desconhecido()
    {
        var s = new byte[32];
        s[0] = 0x70;
        s[7] = 10;
        s[9] = 0x4F; s[11] = 0x00;
        Assert.Equal(EstadoGeralSmart.Desconhecido, CanalSat.LerEstadoDoSense(s));
    }

    [Fact]
    public void Sense_com_codigo_de_resposta_desconhecido_e_desconhecido() =>
        Assert.Equal(EstadoGeralSmart.Desconhecido, CanalSat.LerEstadoDoSense(SenseFixo(0x7F, 0x4F, 0xC2)));

    [Fact]
    public void Sense_em_descritor_adiado_73_tambem_e_lido()
    {
        var s = SenseComDescritorAta(0x4F, 0xC2);
        s[0] = 0x73;
        Assert.Equal(EstadoGeralSmart.Bom, CanalSat.LerEstadoDoSense(s));
    }

    [Fact]
    public void Sense_cortado_antes_do_fim_do_descritor_e_desconhecido()
    {
        var s = SenseComDescritorAta(0x4F, 0xC2)[..18];   // descritor declarado com 14 bytes, so 10 chegaram
        Assert.Equal(EstadoGeralSmart.Desconhecido, CanalSat.LerEstadoDoSense(s));
    }

    [Fact]
    public void Sense_vazio_e_desconhecido() =>
        Assert.Equal(EstadoGeralSmart.Desconhecido, CanalSat.LerEstadoDoSense([]));

    // ---------- ATA ----------

    [Fact]
    public void Pedido_ata_com_dados_tem_cabecalho_de_48_e_task_file()
    {
        var p = CanalAta.MontarPedido(ComandoAta.SmartLerValores);
        Assert.Equal(48 + 512, p.Length);
        Assert.Equal(48, BinaryPrimitives.ReadUInt16LittleEndian(p));            // Length
        Assert.Equal(0x03, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(2))); // DRDY_REQUIRED | DATA_IN
        Assert.Equal(512u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(8)));
        Assert.Equal(30u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(12)));   // TimeOutValue
        Assert.Equal(48ul, BinaryPrimitives.ReadUInt64LittleEndian(p.AsSpan(24)));
        Assert.Equal(new byte[] { 0xD0, 0x01, 0x00, 0x4F, 0xC2, 0xA0, 0xB0, 0x00 }, p[40..48]);
    }

    [Fact]
    public void Pedido_ata_sem_dados_so_pede_drdy()
    {
        var p = CanalAta.MontarPedido(ComandoAta.SmartEstadoGeral);
        Assert.Equal(48, p.Length);
        Assert.Equal(0x01, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(2)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(8)));
        Assert.Equal(new byte[] { 0xDA, 0x00, 0x00, 0x4F, 0xC2, 0xA0, 0xB0, 0x00 }, p[40..48]);
    }

    [Theory]
    [InlineData(0x4F, 0xC2, EstadoGeralSmart.Bom)]
    [InlineData(0xF4, 0x2C, EstadoGeralSmart.VaiFalhar)]
    [InlineData(0x00, 0x00, EstadoGeralSmart.Desconhecido)]
    public void Assinatura_do_estado_geral(byte medio, byte alto, EstadoGeralSmart esperado) =>
        Assert.Equal(esperado, CanalAta.EstadoPorAssinatura(medio, alto));

    // ---------- ATA: leitura da resposta ----------

    /// <summary>Resposta do ATA_PASS_THROUGH_EX como o Windows devolve: cabecalho com task file e, se pedido, bloco.</summary>
    static byte[] RespostaAta(byte estado, byte erro = 0, byte lbaMedio = 0, byte lbaAlto = 0,
        uint transferidos = 512, int tamanho = 48 + 512)
    {
        var r = new byte[tamanho];
        if (tamanho >= 48)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(8), transferidos);
            r[40] = erro;
            r[43] = lbaMedio;
            r[44] = lbaAlto;
            r[46] = estado;
        }
        for (var i = 48; i < tamanho; i++) r[i] = (byte)i;
        return r;
    }

    [Fact]
    public void Resposta_ata_boa_devolve_o_bloco()
    {
        var r = RespostaAta(0x50);
        Assert.Equal(r[48..], CanalAta.ExtrairBloco(r, "Identificar"));
    }

    [Fact]
    public void Resposta_ata_sem_cabecalho_inteiro_e_erro()
    {
        var erro = Assert.Throws<ErroDeLeitura>(() => CanalAta.ExtrairBloco(RespostaAta(0x50, tamanho: 40), "Identificar"));
        Assert.Equal("Identificar", erro.Etapa);
        Assert.Equal("O disco não respondeu por inteiro. Se o disco estiver num adaptador USB, use a opção \"Remover com segurança\" do Windows, confira o cabo USB e o adaptador, troque de porta e leia de novo. Se o disco for interno, desligue o computador e tire-o da tomada antes de mexer no cabo; se nunca fez isso, peça ajuda a quem entende.", erro.Message);
    }

    [Fact]
    public void Resposta_ata_com_bloco_cortado_e_erro()
    {
        var erro = Assert.Throws<ErroDeLeitura>(() =>
            CanalAta.ExtrairBloco(RespostaAta(0x50, tamanho: 48 + 100), "SmartLerValores"));
        Assert.Equal(
            "O disco devolveu menos dados que o esperado (100 de 512 bytes). Se o disco estiver num adaptador USB, use a opção \"Remover com segurança\" do Windows, confira o cabo USB e o adaptador, troque de porta e leia de novo. Se o disco for interno, desligue o computador e tire-o da tomada antes de mexer no cabo; se nunca fez isso, peça ajuda a quem entende.",
            erro.Message);
    }

    [Fact]
    public void Resposta_ata_com_transferencia_declarada_menor_e_erro() =>
        Assert.Throws<ErroDeLeitura>(() => CanalAta.ExtrairBloco(RespostaAta(0x50, transferidos: 256), "Identificar"));

    [Fact]
    public void Resposta_ata_com_bit_err_e_erro_mesmo_com_bloco_inteiro()
    {
        var erro = Assert.Throws<ErroDeLeitura>(() =>
            CanalAta.ExtrairBloco(RespostaAta(0x51, erro: 0x04), "SmartLerValores"));
        Assert.Equal(0, erro.CodigoWindows);
        Assert.Equal(
            "O disco recusou o pedido de leitura (estado 0x51, erro 0x04). Confira na configuração da BIOS " +
            "do computador se o SMART está ligado e leia de novo.",
            erro.Message);
    }

    [Fact]
    public void Estado_geral_ata_com_bit_err_e_erro() =>
        Assert.Throws<ErroDeLeitura>(() =>
            CanalAta.LerEstadoDaResposta(RespostaAta(0x51, erro: 0x04, lbaMedio: 0x4F, lbaAlto: 0xC2, tamanho: 48),
                "SmartEstadoGeral"));

    [Fact]
    public void Estado_geral_ata_com_resposta_curta_e_erro() =>
        Assert.Throws<ErroDeLeitura>(() =>
            CanalAta.LerEstadoDaResposta(RespostaAta(0x50, tamanho: 47), "SmartEstadoGeral"));

    [Theory]
    [InlineData(0x4F, 0xC2, EstadoGeralSmart.Bom)]
    [InlineData(0xF4, 0x2C, EstadoGeralSmart.VaiFalhar)]
    [InlineData(0x00, 0x00, EstadoGeralSmart.Desconhecido)]
    [InlineData(0x4F, 0x2C, EstadoGeralSmart.Desconhecido)]
    public void Estado_geral_ata_pela_resposta(byte medio, byte alto, EstadoGeralSmart esperado) =>
        Assert.Equal(esperado,
            CanalAta.LerEstadoDaResposta(RespostaAta(0x50, lbaMedio: medio, lbaAlto: alto, tamanho: 48),
                "SmartEstadoGeral").Estado);

    // ---------- Textos de erro ----------

    [Theory]
    [InlineData(5, "O Windows negou o acesso ao disco (código 5). Feche o programa e abra de novo como administrador.")]
    [InlineData(1, "Esse adaptador não deixa ler o SMART (código 1). Se ele for USB, use a opção \"Remover com segurança\" do Windows e tente outro adaptador, ou ligue o disco direto na placa-mãe com o computador desligado e fora da tomada (se nunca fez isso, peça ajuda a quem entende).")]
    [InlineData(50, "Esse adaptador não deixa ler o SMART (código 50). Se ele for USB, use a opção \"Remover com segurança\" do Windows e tente outro adaptador, ou ligue o disco direto na placa-mãe com o computador desligado e fora da tomada (se nunca fez isso, peça ajuda a quem entende).")]
    [InlineData(2, "O disco foi desconectado durante a leitura (código 2). Use a opção \"Remover com segurança\" do Windows, tire o cabo USB, conecte de novo e leia outra vez.")]
    [InlineData(21, "O disco foi desconectado durante a leitura (código 21). Use a opção \"Remover com segurança\" do Windows, tire o cabo USB, conecte de novo e leia outra vez.")]
    [InlineData(55, "O disco foi desconectado durante a leitura (código 55). Use a opção \"Remover com segurança\" do Windows, tire o cabo USB, conecte de novo e leia outra vez.")]
    [InlineData(1167, "O disco foi desconectado durante a leitura (código 1167). Use a opção \"Remover com segurança\" do Windows, tire o cabo USB, conecte de novo e leia outra vez.")]
    [InlineData(31, "O disco recusou o pedido (código 31). Feche outros programas que leem discos (CrystalDiskInfo, LibreHardwareMonitor) e leia de novo. Se o disco estiver num adaptador USB, use a opção \"Remover com segurança\" do Windows, confira o cabo USB e o adaptador, troque de porta e leia de novo. Se o disco for interno, desligue o computador e tire-o da tomada antes de mexer no cabo; se nunca fez isso, peça ajuda a quem entende. Se ainda repetir, ligue o disco direto na placa-mãe com o computador desligado e fora da tomada (se nunca fez isso, peça ajuda a quem entende).")]
    [InlineData(121, "O disco não respondeu a tempo (código 121). Feche outros programas que leem discos (CrystalDiskInfo, LibreHardwareMonitor) e leia de novo. Se o disco estiver num adaptador USB, use a opção \"Remover com segurança\" do Windows, confira o cabo USB e o adaptador, troque de porta e leia de novo. Se o disco for interno, desligue o computador e tire-o da tomada antes de mexer no cabo; se nunca fez isso, peça ajuda a quem entende.")]
    [InlineData(170, "O disco está ocupado com outro pedido (código 170). Feche outros programas que leem discos (CrystalDiskInfo, LibreHardwareMonitor) e leia de novo.")]
    [InlineData(1117, "Houve erro de comunicação com o disco (código 1117). Feche outros programas que leem discos (CrystalDiskInfo, LibreHardwareMonitor) e leia de novo. Se o disco estiver num adaptador USB, use a opção \"Remover com segurança\" do Windows, confira o cabo USB e o adaptador, troque de porta e leia de novo. Se o disco for interno, desligue o computador e tire-o da tomada antes de mexer no cabo; se nunca fez isso, peça ajuda a quem entende.")]
    [InlineData(4242, "O Windows devolveu o código 4242. Leia de novo; se repetir, anote esse código.")]
    public void Cada_codigo_do_windows_diz_o_que_fazer(int codigo, string esperado) =>
        Assert.Equal(esperado, Avisos.ExplicarCodigo(codigo).Montar());

    /// <summary>
    /// "Nao abriu" e "o pedido falhou" sao uma chave so por grupo de codigos (vao para o arquivo de leitura), e precisam dar
    /// exatamente a frase de abertura seguida da explicacao do codigo, nos dois idiomas.
    /// </summary>
    [Theory]
    [InlineData(5)] [InlineData(2)] [InlineData(1)] [InlineData(31)] [InlineData(121)] [InlineData(170)] [InlineData(1117)] [InlineData(4242)]
    public void Nao_abriu_e_pedido_falhou_sao_a_abertura_mais_a_explicacao_do_codigo(int codigo)
    {
        Assert.Equal("Não foi possível abrir o disco 3. " + Avisos.ExplicarCodigo(codigo).Montar(), Avisos.NaoAbriu(3, codigo).Montar());
        Assert.Equal("O pedido ao disco falhou. " + Avisos.ExplicarCodigo(codigo).Montar(), Avisos.PedidoFalhou(codigo).Montar());
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Could not open drive 3. " + Avisos.ExplicarCodigo(codigo).Montar(), Avisos.NaoAbriu(3, codigo).Montar());
        Assert.Equal("The request to the drive failed. " + Avisos.ExplicarCodigo(codigo).Montar(), Avisos.PedidoFalhou(codigo).Montar());
        Assert.Contains(codigo.ToString(System.Globalization.CultureInfo.InvariantCulture), Avisos.ExplicarCodigo(codigo).Montar());
    }

    [Fact]
    public void Erros_do_adaptador_e_do_formato_dizem_o_que_fazer()
    {
        Assert.Equal(
            "Esse adaptador USB não deixa ler o SMART (estado 0x02). Use a opção \"Remover com segurança\" do Windows e tente outro adaptador, ou ligue o disco direto na placa-mãe com o computador desligado e fora da tomada (se nunca fez isso, peça ajuda a quem entende).",
            Avisos.AdaptadorRecusou(0x02).Montar());
        Assert.Equal(
            "O Windows devolveu a resposta do disco num formato que o programa não conhece. Leia de novo; se repetir, " +
            "anote o modelo do disco.",
            Avisos.FormatoDesconhecido.Montar());
        Assert.Equal(
            "O Windows informou 900 bytes devolvidos num espaço de 600, e a resposta foi descartada. Leia de novo; " +
            "se repetir, anote esse aviso.",
            Avisos.RespostaGrandeDemais(900, 600).Montar());
    }

    [Fact]
    public void Etapas_tem_os_nomes_do_leitor()
    {
        Assert.Equal("Identificar", CanalAta.EtapaDe(ComandoAta.Identificar));
        Assert.Equal("SmartLerValores", CanalAta.EtapaDe(ComandoAta.SmartLerValores));
        Assert.Equal("SmartLerLimites", CanalAta.EtapaDe(ComandoAta.SmartLerLimites));
        Assert.Equal("SmartEstadoGeral", CanalAta.EtapaDe(ComandoAta.SmartEstadoGeral));
    }

    // ---------- NVMe ----------

    [Fact]
    public void Consulta_nvme_de_saude()
    {
        var p = CanalNvme.MontarConsulta(50, 2, 2, 0, 512);
        Assert.Equal(8 + 40 + 512, p.Length);
        uint Ler(int pos) => BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(pos));
        Assert.Equal(50u, Ler(0));    // PropertyId
        Assert.Equal(0u, Ler(4));     // QueryType
        Assert.Equal(3u, Ler(8));     // ProtocolType NVMe
        Assert.Equal(2u, Ler(12));    // DataType
        Assert.Equal(2u, Ler(16));    // ProtocolDataRequestValue
        Assert.Equal(0u, Ler(20));    // ProtocolDataRequestSubValue
        Assert.Equal(40u, Ler(24));   // ProtocolDataOffset
        Assert.Equal(512u, Ler(28));  // ProtocolDataLength
    }

    static byte[] RespostaNvme(uint deslocamento, uint tamanhoDeclarado, int tamanhoTotal)
    {
        var r = new byte[tamanhoTotal];
        BinaryPrimitives.WriteUInt32LittleEndian(r, 48);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(4), 48);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(8 + 16), deslocamento);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(8 + 20), tamanhoDeclarado);
        for (var i = 48; i < tamanhoTotal; i++) r[i] = (byte)i;
        return r;
    }

    [Fact]
    public void Resposta_nvme_boa_devolve_os_dados_do_deslocamento()
    {
        var r = RespostaNvme(40, 512, 48 + 512);
        var dados = CanalNvme.ExtrairDados(r, 512, "NvmeSaude");
        Assert.Equal(r[48..], dados);
    }

    [Fact]
    public void Resposta_nvme_curta_e_erro_de_leitura()
    {
        var erro = Assert.Throws<ErroDeLeitura>(() =>
            CanalNvme.ExtrairDados(RespostaNvme(40, 512, 48 + 100), 512, "NvmeSaude"));
        Assert.Equal("NvmeSaude", erro.Etapa);
        Assert.Equal(
            "O disco devolveu menos dados que o esperado (100 de 512 bytes). Se o disco estiver num adaptador USB, use a opção \"Remover com segurança\" do Windows, confira o cabo USB e o adaptador, troque de porta e leia de novo. Se o disco for interno, desligue o computador e tire-o da tomada antes de mexer no cabo; se nunca fez isso, peça ajuda a quem entende.",
            erro.Message);
    }

    [Fact]
    public void Resposta_nvme_com_deslocamento_fora_e_erro_de_leitura() =>
        Assert.Throws<ErroDeLeitura>(() =>
            CanalNvme.ExtrairDados(RespostaNvme(0xFFFFFFF0, 512, 48 + 512), 512, "NvmeSaude"));

    [Fact]
    public void Resposta_nvme_com_menos_dados_declarados_e_erro_de_leitura() =>
        Assert.Throws<ErroDeLeitura>(() =>
            CanalNvme.ExtrairDados(RespostaNvme(40, 100, 48 + 512), 512, "NvmeSaude"));

    [Fact]
    public void Resposta_nvme_com_cabecalho_estranho_e_erro_de_leitura()
    {
        var r = RespostaNvme(40, 512, 48 + 512);
        r[0] = 0;
        Assert.Throws<ErroDeLeitura>(() => CanalNvme.ExtrairDados(r, 512, "NvmeSaude"));
    }

    // ---------- Lista de discos ----------

    static byte[] DescritorDeDispositivo(uint barramento, bool removivel, string fabricante, string produto, string serie)
    {
        var r = new byte[200];
        var pos = 40;
        uint Escrever(string texto)
        {
            if (texto.Length == 0) return 0;
            var inicio = (uint)pos;
            pos += Encoding.ASCII.GetBytes(texto, r.AsSpan(pos)) + 1;
            return inicio;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(12), Escrever(fabricante));
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(16), Escrever(produto));
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(24), Escrever(serie));
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(0), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(4), (uint)pos);
        r[10] = removivel ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(28), barramento);
        return r[..pos];
    }

    [Fact]
    public void Descritor_de_dispositivo_e_lido_com_textos_aparados()
    {
        var d = ListaDeDiscos.LerDescritor(
            DescritorDeDispositivo(11, false, "", "  MODELO X  ", " SERIE-FALSA "), 2, 1000);
        Assert.Equal(new DescritorWindows(2, Barramento.Sata, "", "MODELO X", "SERIE-FALSA", 1000, false), d);
    }

    [Fact]
    public void Descritor_usb_removivel()
    {
        var d = ListaDeDiscos.LerDescritor(DescritorDeDispositivo(7, true, "Fab", "Prod", ""), 0, 0);
        Assert.Equal(Barramento.Usb, d.Barramento);
        Assert.True(d.Removivel);
        Assert.Equal("", d.Serie);
    }

    [Fact]
    public void Descritor_com_deslocamento_fora_da_resposta_deixa_o_texto_vazio()
    {
        var r = DescritorDeDispositivo(17, false, "", "Prod", "");
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(16), 5000);
        Assert.Equal("", ListaDeDiscos.LerDescritor(r, 0, 0).Produto);
    }

    [Fact]
    public void Descritor_curto_demais_vira_barramento_desconhecido() =>
        Assert.Equal(Barramento.Desconhecido, ListaDeDiscos.LerDescritor(new byte[20], 0, 0).Barramento);

    [Theory]
    [InlineData(3u, Barramento.Sata)]
    [InlineData(11u, Barramento.Sata)]
    [InlineData(7u, Barramento.Usb)]
    [InlineData(17u, Barramento.Nvme)]
    [InlineData(1u, Barramento.Outro)]
    [InlineData(8u, Barramento.Outro)]
    public void Tipo_de_barramento_do_windows(uint tipo, Barramento esperado) =>
        Assert.Equal(esperado, ListaDeDiscos.BarramentoDe(tipo));

    // ---------- Ordem dos canais ----------

    [Theory]
    [InlineData(Barramento.Sata, "ata,sat12")]
    [InlineData(Barramento.Usb, "sat12,sat16")]
    [InlineData(Barramento.Nvme, "nvme")]
    [InlineData(Barramento.Outro, "sat12,sat16,ata")]
    [InlineData(Barramento.Desconhecido, "sat12,sat16,ata")]
    public void Ordem_dos_canais_por_barramento(Barramento barramento, string esperado) =>
        Assert.Equal(esperado, string.Join(",", FabricaDeCanais.OrdemDosCanais(barramento)));

    // ---------- Diagnostico (Detalhe) ----------

    [Fact]
    public void Erro_ata_com_bloco_cortado_traz_os_dois_contadores_e_o_task_file()
    {
        var erro = Assert.Throws<ErroDeLeitura>(() =>
            CanalAta.ExtrairBloco(RespostaAta(0x50, tamanho: 48 + 100), "SmartLerValores"));
        Assert.Equal("devolvidos=148; transferidos=512; arquivoDeTarefa=0000000000005000", erro.Detalhe);
    }

    [Fact]
    public void Erro_ata_sem_cabecalho_so_traz_os_bytes_devolvidos()
    {
        var erro = Assert.Throws<ErroDeLeitura>(() => CanalAta.ExtrairBloco(RespostaAta(0x50, tamanho: 40), "Identificar"));
        Assert.Equal("devolvidos=40", erro.Detalhe);
    }

    [Fact]
    public void Erro_ata_com_bit_err_traz_o_task_file()
    {
        var erro = Assert.Throws<ErroDeLeitura>(() =>
            CanalAta.ExtrairBloco(RespostaAta(0x51, erro: 0x04, transferidos: 0), "SmartLerValores"));
        Assert.Equal("devolvidos=560; transferidos=0; arquivoDeTarefa=0400000000005100", erro.Detalhe);
    }

    [Fact]
    public void Estado_geral_ata_desconhecido_diz_por_que()
    {
        var leitura = CanalAta.LerEstadoDaResposta(
            RespostaAta(0x50, lbaMedio: 0x12, lbaAlto: 0x34, transferidos: 0, tamanho: 48), "SmartEstadoGeral");
        Assert.Equal(EstadoGeralSmart.Desconhecido, leitura.Estado);
        Assert.Equal("devolvidos=48; transferidos=0; arquivoDeTarefa=0000001234005000", leitura.Detalhe);
    }

    [Fact]
    public void Estado_geral_ata_conhecido_nao_tem_detalhe() =>
        Assert.Null(CanalAta.LerEstadoDaResposta(
            RespostaAta(0x50, lbaMedio: 0x4F, lbaAlto: 0xC2, tamanho: 48), "SmartEstadoGeral").Detalhe);

    /// <summary>Buffer do SCSI_PASS_THROUGH como o Windows devolve, para os testes de diagnostico do SAT.</summary>
    static byte[] RespostaSat(ComandoAta comando, byte estadoScsi, uint transferidos, byte tamanhoDoSense, byte[] sense)
    {
        var b = CanalSat.MontarPedido(comando, 12);
        b[2] = estadoScsi;
        b[7] = tamanhoDoSense;
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(12), transferidos);
        sense.CopyTo(b, 56);
        return b;
    }

    [Fact]
    public void Erro_sat_de_adaptador_traz_estado_transferencia_e_sense_devolvido()
    {
        var b = RespostaSat(ComandoAta.SmartLerValores, 0x02, 0, 18, [0x70, 0x00, 0x05, 0x00, 0x00, 0x00, 0x00, 0x0A]);
        var erro = Assert.Throws<ErroDeLeitura>(() => CanalSat.ExtrairBloco(b, b.Length, "SmartLerValores"));
        Assert.Equal(Avisos.AdaptadorRecusou(0x02).Montar(), erro.Message);
        // 18 bytes de sense pedidos e devolvidos: os 8 escritos e 10 zeros.
        Assert.Equal(
            "devolvidos=600; estadoScsi=02; transferidos=0; tamanhoDoSense=18; sense=700005000000000A" +
            new string('0', 20),
            erro.Detalhe);
    }

    [Fact]
    public void Erro_sat_com_bloco_cortado_mostra_os_dois_contadores()
    {
        var b = RespostaSat(ComandoAta.Identificar, 0, 512, 0, []);
        var erro = Assert.Throws<ErroDeLeitura>(() => CanalSat.ExtrairBloco(b, 88 + 100, "Identificar"));
        Assert.Equal("devolvidos=188; estadoScsi=00; transferidos=512; tamanhoDoSense=0; sense=", erro.Detalhe);
    }

    [Fact]
    public void Sense_do_sat_e_cortado_nos_bytes_devolvidos()
    {
        var b = RespostaSat(ComandoAta.SmartEstadoGeral, 0x02, 0, 32, [0x72, 0x01, 0x00, 0x1D]);
        var leitura = CanalSat.LerEstadoDaResposta(b, 60, "SmartEstadoGeral");
        Assert.Equal(EstadoGeralSmart.Desconhecido, leitura.Estado);
        Assert.Equal("devolvidos=60; estadoScsi=02; transferidos=0; tamanhoDoSense=32; sense=7201001D", leitura.Detalhe);
    }

    [Fact]
    public void Estado_geral_sat_conhecido_nao_tem_detalhe()
    {
        var b = RespostaSat(ComandoAta.SmartEstadoGeral, 0x02, 0, 32, SenseComDescritorAta(0x4F, 0xC2));
        var leitura = CanalSat.LerEstadoDaResposta(b, b.Length, "SmartEstadoGeral");
        Assert.Equal(EstadoGeralSmart.Bom, leitura.Estado);
        Assert.Null(leitura.Detalhe);
    }

    [Fact]
    public void Resposta_sat_sem_cabecalho_e_erro_com_os_bytes_devolvidos()
    {
        var b = RespostaSat(ComandoAta.SmartEstadoGeral, 0, 0, 0, []);
        var erro = Assert.Throws<ErroDeLeitura>(() => CanalSat.LerEstadoDaResposta(b, 20, "SmartEstadoGeral"));
        Assert.Equal("devolvidos=20", erro.Detalhe);
    }

    [Fact]
    public void Cdb12_e_cdb16_do_autoteste_curto_sao_sem_dados_com_lba_baixo_01()
    {
        Assert.Equal(
            new byte[] { 0xA1, 0x06, 0x20, 0xD4, 0x00, 0x01, 0x4F, 0xC2, 0xA0, 0xB0, 0x00, 0x00 },
            CanalSat.MontarCdb(ComandoAta.SmartAutotesteCurto, 12));
        Assert.Equal(
            new byte[] { 0x85, 0x06, 0x20, 0, 0xD4, 0, 0x00, 0, 0x01, 0, 0x4F, 0, 0xC2, 0xA0, 0xB0, 0 },
            CanalSat.MontarCdb(ComandoAta.SmartAutotesteCurto, 16));
    }

    [Fact]
    public void Pedido_ata_do_autoteste_curto_e_sem_dados()
    {
        var p = CanalAta.MontarPedido(ComandoAta.SmartAutotesteCurto);
        Assert.Equal(48, p.Length);
        Assert.Equal(0x01, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(2)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(8)));
        Assert.Equal(new byte[] { 0xD4, 0x00, 0x01, 0x4F, 0xC2, 0xA0, 0xB0, 0x00 }, p[40..48]);
        Assert.Equal("SmartAutotesteCurto", CanalAta.EtapaDe(ComandoAta.SmartAutotesteCurto));
    }

    [Fact]
    public void Sat_aceita_o_autoteste_aceito_e_recusa_o_que_vem_com_erro()
    {
        var aceito = RespostaSat(ComandoAta.SmartAutotesteCurto, 0x02, 0, 32, SenseComDescritorAta(0x4F, 0xC2));
        CanalSat.ConferirComandoSemDados(aceito, aceito.Length, "SmartAutotesteCurto");

        var sense = SenseComDescritorAta(0x4F, 0xC2);
        sense[8 + 13] = 0x51;   // ERR ligado no estado ATA
        var recusado = RespostaSat(ComandoAta.SmartAutotesteCurto, 0x02, 0, 32, sense);
        Assert.Throws<ErroDeLeitura>(() =>
            CanalSat.ConferirComandoSemDados(recusado, recusado.Length, "SmartAutotesteCurto"));

        var scsiRuim = RespostaSat(ComandoAta.SmartAutotesteCurto, 0x08, 0, 0, []);
        Assert.Throws<ErroDeLeitura>(() =>
            CanalSat.ConferirComandoSemDados(scsiRuim, scsiRuim.Length, "SmartAutotesteCurto"));
    }

    static byte[] SenseFixoComChave(byte chave, byte asc, byte ascq, byte statusAta = 0x50)
    {
        var s = new byte[32];
        s[0] = 0x70;
        s[2] = chave;
        s[4] = statusAta;
        s[7] = 10;
        s[12] = asc;
        s[13] = ascq;
        return s;
    }

    [Fact]
    public void Sat_aceita_sense_fixo_de_informacao_ata_disponivel()
    {
        var b = RespostaSat(ComandoAta.SmartAutotesteCurto, 0x02, 0, 32, SenseFixoComChave(0x01, 0x00, 0x1D));
        CanalSat.ConferirComandoSemDados(b, b.Length, "SmartAutotesteCurto");
    }

    [Fact]
    public void Sat_recusa_illegal_request_em_formato_fixo()
    {
        // Ponte que recusa o CDB: ILLEGAL REQUEST / INVALID FIELD IN CDB, com o byte 4 zerado (parece "sem ERR").
        var b = RespostaSat(ComandoAta.SmartAutotesteCurto, 0x02, 0, 32, SenseFixoComChave(0x05, 0x24, 0x00, 0x00));
        Assert.Throws<ErroDeLeitura>(() => CanalSat.ConferirComandoSemDados(b, b.Length, "SmartAutotesteCurto"));
    }

    [Fact]
    public void Sat_recusa_good_sem_sense()
    {
        var b = RespostaSat(ComandoAta.SmartAutotesteCurto, 0x00, 0, 0, []);
        Assert.Throws<ErroDeLeitura>(() => CanalSat.ConferirComandoSemDados(b, b.Length, "SmartAutotesteCurto"));
    }

    [Fact]
    public void Erro_nvme_traz_o_inicio_da_resposta()
    {
        var r = RespostaNvme(40, 100, 48 + 512);
        var erro = Assert.Throws<ErroDeLeitura>(() => CanalNvme.ExtrairDados(r, 512, "NvmeSaude"));
        Assert.Equal("devolvidos=560; inicio=" + Convert.ToHexString(r[..48]), erro.Detalhe);
    }

    [Fact]
    public void Erro_nvme_curto_traz_so_o_que_veio()
    {
        var r = RespostaNvme(40, 512, 48)[..20];
        var erro = Assert.Throws<ErroDeLeitura>(() => CanalNvme.ExtrairDados(r, 512, "NvmeSaude"));
        Assert.Equal("devolvidos=20; inicio=" + Convert.ToHexString(r), erro.Detalhe);
    }
}
