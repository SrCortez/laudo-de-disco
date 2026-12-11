using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App;

/// <summary>
/// "Seagate 500 GB": a marca (so quando o programa a reconhece pelo modelo) e a capacidade comercial. Marca
/// desconhecida: o proprio modelo, sem mexer. Nao julga nada; so da nome.
/// </summary>
public static class NomeCurtoDoDisco
{
    /// <summary>Tamanhos de venda mais comuns, em GB; o tamanho lido vira o mais proximo quando esta a menos de 5%.</summary>
    private static readonly int[] Comerciais = [120, 128, 160, 240, 250, 256, 320, 480, 500, 512, 640, 750, 960, 1000];

    private const double Tolerancia = 0.05;

    public static string Para(string modelo, FamiliaDeFabricante familia, ulong bytes)
    {
        var marca = Marca(familia);
        if (marca is null) return modelo;
        return Capacidade(bytes) is { } capacidade ? $"{marca} {capacidade}" : marca;
    }

    /// <summary>"500 GB", "2 TB", "1,5 TB"; nulo quando o tamanho nao e conhecido.</summary>
    public static string? Capacidade(ulong bytes)
    {
        if (bytes == 0) return null;
        var gb = bytes / 1_000_000_000.0;
        var perto = Comerciais.Where(c => Math.Abs(gb - c) / c <= Tolerancia).OrderBy(c => Math.Abs(gb - c)).ToList();
        var valor = perto.Count > 0 ? perto[0] : gb;
        if (Math.Round(valor, MidpointRounding.AwayFromZero) < 1000)
            return string.Format(IdiomaDoPrograma.Cultura, Strings.Capacidade_GB, ((int)Math.Round(valor, MidpointRounding.AwayFromZero)).ToString(IdiomaDoPrograma.Cultura));
        var tb = Math.Round(valor / 1000, 1, MidpointRounding.AwayFromZero);
        return string.Format(IdiomaDoPrograma.Cultura, Strings.Capacidade_TB, tb.ToString("0.#", IdiomaDoPrograma.Cultura));
    }

    private static string? Marca(FamiliaDeFabricante familia) => familia switch
    {
        FamiliaDeFabricante.Seagate => Strings.Marca_Seagate,
        FamiliaDeFabricante.WesternDigital => Strings.Marca_WesternDigital,
        FamiliaDeFabricante.Hitachi => Strings.Marca_Hitachi,
        FamiliaDeFabricante.Toshiba => Strings.Marca_Toshiba,
        _ => null,
    };
}
