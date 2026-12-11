namespace LaudoDisco.Core.Ata;

/// <summary>
/// Um comando ATA que o programa aceita enviar a um disco. Existem exatamente cinco: quatro de leitura e o autoteste curto do proprio disco (que nao altera dados);
/// qualquer outro valor e recusado por <see cref="Validar"/>, que todo canal chama antes de enviar.
/// </summary>
public readonly record struct ComandoAta(
    byte Comando, byte Recurso, byte Contagem, byte LbaBaixo, byte LbaMedio, byte LbaAlto, bool DevolveDados)
{
    /// <summary>IDENTIFY DEVICE (um setor de 512 bytes; a contagem 1 e exigida pelo SAT).</summary>
    public static readonly ComandoAta Identificar = new(0xEC, 0x00, 1, 0, 0x00, 0x00, true);

    /// <summary>SMART READ DATA.</summary>
    public static readonly ComandoAta SmartLerValores = new(0xB0, 0xD0, 1, 0, 0x4F, 0xC2, true);

    /// <summary>SMART READ THRESHOLDS.</summary>
    public static readonly ComandoAta SmartLerLimites = new(0xB0, 0xD1, 1, 0, 0x4F, 0xC2, true);

    /// <summary>SMART RETURN STATUS (sem dados; o resultado vem nos registradores).</summary>
    public static readonly ComandoAta SmartEstadoGeral = new(0xB0, 0xDA, 0, 0, 0x4F, 0xC2, false);

    /// <summary>
    /// SMART EXECUTE OFF-LINE IMMEDIATE (comando B0h, subcomando D4h), com LBA baixo 01h = autoteste curto em modo
    /// off-line (em segundo plano: o disco segue atendendo leituras). [ACS3] 7.48.5 "SMART EXECUTE OFF-LINE
    /// IMMEDIATE" (docs/regras/fontes.md); conferido so pela citacao, o PDF nao foi aberto. Nao tem fase de dados e
    /// nao altera os dados do disco. Os outros valores de LBA baixo (02h longo, 7Fh abortar, 81h/82h em modo
    /// cativo, em que o disco fica ocupado ate o teste terminar) nao entram na lista.
    /// </summary>
    public static readonly ComandoAta SmartAutotesteCurto = new(0xB0, 0xD4, 0, 0x01, 0x4F, 0xC2, false);

    public void Validar()
    {
        if (this != Identificar && this != SmartLerValores && this != SmartLerLimites && this != SmartEstadoGeral
            && this != SmartAutotesteCurto)
            throw new InvalidOperationException("Comando fora da lista permitida.");
    }
}
