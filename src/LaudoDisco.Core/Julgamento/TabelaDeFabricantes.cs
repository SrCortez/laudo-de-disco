namespace LaudoDisco.Core.Julgamento;

/// <summary>
/// Como ler o valor bruto (48 bits) de alguns itens SMART, que muda de formato conforme o fabricante.
/// Todo metodo devolve nulo quando nao sabe ler (familia fora da tabela, item ausente ou valor impossivel):
/// nulo significa "nao sei", e quem chama nao julga.
/// Origem de cada linha: indicada no comentario dela; so as linhas da Western Digital tem fonte primaria, as outras
/// vieram dos discos de teste (pesquisa completa em docs/regras/fontes.md).
/// </summary>
public static class TabelaDeFabricantes
{
    const byte HorasLigadasCodigo = 0x09;
    const byte TemperaturaCodigo = 0xC2;
    const byte TemperaturaDoArCodigo = 0xBE;
    const byte TempoEsgotadoCodigo = 0xBC;

    // Contadores de formato comum em qualquer familia: o bruto inteiro e o numero.
    // Origem: Western Digital, base de conhecimento, "S.M.A.R.T. Self-Monitoring Analysis and Reporting
    // Technology", https://support-en.wd.com/app/answers/detail/a_id/12163
    // (itens 05, C1, C5, C6 e C7 como contagens). Outras familias: observado nos discos de teste de 07/12/2026;
    // sem fonte publica do fabricante (ver docs/regras/fontes.md).
    static readonly byte[] ContadoresSimples =
        [0x05, 0xC4, 0xC5, 0xC6, 0xC7, 0xC1, 0x0A, 0xB8, 0xBB, 0xBD, 0xBF, 0xFE];

    /// <summary>Contador do item <paramref name="codigo"/>; lanca <see cref="ArgumentException"/> para codigo
    /// fora da lista.</summary>
    public static long? Contagem(LeituraDeDisco l, byte codigo)
    {
        if (codigo == TempoEsgotadoCodigo)
        {
            var item = l.Item(codigo);
            if (item is null) return null;
            return l.Familia switch
            {
                // Origem: Observado nos discos de teste de 07/12/2026; sem fonte publica do
                // fabricante (ver docs/regras/fontes.md). Seagate 500, bruto 0x003200320032 = 50 (so
                // os 16 bits baixos contam).
                FamiliaDeFabricante.Seagate => (long)(item.Bruto & 0xFFFF),
                // Origem: sem fonte publica e sem disco de teste com BC acima de zero nestas familias
                // (ver docs/regras/fontes.md).
                FamiliaDeFabricante.WesternDigital or FamiliaDeFabricante.Hitachi or FamiliaDeFabricante.Toshiba
                    => (long)item.Bruto,
                _ => null,
            };
        }

        if (!ContadoresSimples.Contains(codigo))
            throw new ArgumentException($"O item {codigo:X2} nao e um contador conhecido da tabela de fabricantes.", nameof(codigo));
        return l.Item(codigo) is { } simples ? (long)simples.Bruto : null;
    }

    /// <summary>Horas ligadas (item 09).</summary>
    public static long? HorasLigadas(LeituraDeDisco l)
    {
        var item = l.Item(HorasLigadasCodigo);
        if (item is null) return null;
        return l.Familia switch
        {
            // Origem: Observado nos discos de teste de 07/12/2026; sem fonte publica do fabricante (ver
            // docs/regras/fontes.md). Seagate 500, bruto 0xCD5500001FCA = 8138 (32 bits baixos); ST2000
            // 0x6726 = 26406.
            FamiliaDeFabricante.Seagate => (long)(item.Bruto & 0xFFFFFFFF),
            // Origem: WD: Western Digital, base de conhecimento, "S.M.A.R.T. Self-Monitoring Analysis and
            // Reporting Technology", https://support-en.wd.com/app/answers/detail/a_id/12163 (o bruto do
            // item 09 e a contagem de horas;
            // o WD de teste deu 0x3C39 = 15417). Hitachi 160 (19333): observado nos discos de teste de
            // 07/12/2026; sem fonte publica do fabricante (ver docs/regras/fontes.md).
            FamiliaDeFabricante.WesternDigital or FamiliaDeFabricante.Hitachi => (long)item.Bruto,
            // Toshiba: sem fonte nem disco de teste, entao fica "nao avaliado" ate medir um (decisao de 10/12/2026).
            _ => null,
        };
    }

    /// <summary>Temperatura agora (item C2, byte mais baixo do bruto); nula fora de 1..99.</summary>
    public static int? TemperaturaAtual(LeituraDeDisco l)
    {
        // Toshiba: sem fonte nem disco de teste, entao fica "nao avaliado" ate medir um (decisao de 10/12/2026).
        if (l.Familia is FamiliaDeFabricante.Desconhecida or FamiliaDeFabricante.Toshiba) return null;
        // Origem: WD: Western Digital, base de conhecimento, "S.M.A.R.T. Self-Monitoring Analysis and
        // Reporting Technology", https://support-en.wd.com/app/answers/detail/a_id/12163
        // ("Lowest byte of the raw value contains the exact temperature value"). Seagate 500 (35) e Hitachi 160
        // (bruto 0x003200120025 -> 37): observado nos discos de teste de 07/12/2026; sem fonte publica do
        // fabricante (ver docs/regras/fontes.md).
        return l.Item(TemperaturaCodigo) is { } c2 ? Valida((int)(c2.Bruto & 0xFF)) : null;
    }

    /// <summary>Maior temperatura ja registrada; so Seagate e Hitachi guardam esse dado.</summary>
    public static int? TemperaturaMaxima(LeituraDeDisco l)
    {
        switch (l.Familia)
        {
            case FamiliaDeFabricante.Seagate:
                // Origem: Observado nos discos de teste de 07/12/2026; sem fonte publica do
                // fabricante (ver docs/regras/fontes.md). Seagate 500: o valor "pior" do C2 guarda a
                // maior temperatura (64).
                if (l.Item(TemperaturaCodigo) is { } c2) return Valida(c2.Pior);
                // Sem C2, o BE guarda 100 menos a temperatura. Sem fonte publica; observado nos dois Seagate de teste,
                // que tem os dois itens (pior do BE 36 -> C2 64; 52 -> 48). Ver docs/regras/fontes.md, proposta P9.
                return l.Item(TemperaturaDoArCodigo) is { } be ? Valida(100 - be.Pior) : null;
            case FamiliaDeFabricante.Hitachi:
                // Origem: Observado nos discos de teste de 07/12/2026; sem fonte publica do
                // fabricante (ver docs/regras/fontes.md). Hitachi 160: bytes 4-5 do bruto de C2
                // (0x0032 = 50).
                return l.Item(TemperaturaCodigo) is { } h ? Valida((int)((h.Bruto >> 32) & 0xFFFF)) : null;
            default:
                return null;
        }
    }

    static int? Valida(int graus) => graus is >= 1 and <= 99 ? graus : null;
}
