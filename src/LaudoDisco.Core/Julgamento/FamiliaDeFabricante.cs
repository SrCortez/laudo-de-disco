namespace LaudoDisco.Core.Julgamento;

/// <summary>Familia do fabricante, deduzida do modelo; decide qual leitura dos itens SMART vale para o disco.</summary>
public enum FamiliaDeFabricante { Desconhecida, Seagate, WesternDigital, Hitachi, Toshiba }

public static class FamiliaDeFabricanteExt
{
    static readonly string[] PrefixosHitachi = ["HITACHI", "HGST", "HTS", "HDS", "HUA", "HDT", "HTE"];

    /// <summary>
    /// Familia pelo comeco do modelo, sem diferenca de maiusculas: "ST" e digito, "WDC" ou "WD" e digito, os
    /// prefixos da Hitachi/HGST, "TOSHIBA", "MK" e digito, "MQ0" e "DT0". O resto e <see cref="FamiliaDeFabricante.Desconhecida"/>.
    /// </summary>
    public static FamiliaDeFabricante Detectar(string modelo)
    {
        var m = (modelo ?? "").Trim().ToUpperInvariant();
        if (ComecaCom(m, "ST") && DigitoEm(m, 2)) return FamiliaDeFabricante.Seagate;
        if (ComecaCom(m, "WDC") || (ComecaCom(m, "WD") && DigitoEm(m, 2))) return FamiliaDeFabricante.WesternDigital;
        if (PrefixosHitachi.Any(p => ComecaCom(m, p))) return FamiliaDeFabricante.Hitachi;
        if (ComecaCom(m, "TOSHIBA") || (ComecaCom(m, "MK") && DigitoEm(m, 2))
            || ComecaCom(m, "MQ0") || ComecaCom(m, "DT0")) return FamiliaDeFabricante.Toshiba;
        return FamiliaDeFabricante.Desconhecida;
    }

    static bool ComecaCom(string texto, string prefixo) => texto.StartsWith(prefixo, StringComparison.Ordinal);

    static bool DigitoEm(string texto, int posicao) => posicao < texto.Length && char.IsAsciiDigit(texto[posicao]);
}
