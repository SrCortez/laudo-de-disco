using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Leitura;

/// <summary>
/// Confere se os blocos lidos formam um conjunto que faz sentido e se pertencem ao disco que o Windows mostra. Cada motivo
/// e um codigo do catalogo (frase inteira por bloco, nunca "valores" ou "limites" encaixado numa frase so).
/// </summary>
public static class VerificadorDeCoerencia
{
    private const ulong ToleranciaDeCapacidade = 1024 * 1024;

    public static Coerencia Conferir(DescritorWindows windows, byte[]? identify, byte[]? valores, byte[]? limites)
    {
        var motivos = new List<TextoCodificado>();

        ConferirBloco(valores, Valores, motivos);
        ConferirBloco(limites, Limites, motivos);
        // Codigo repetido: o item ou o limite repetido nao diz qual das entradas vale, e casar pelo codigo deixaria
        // uma delas de fora em silencio.
        if (Utilizavel(valores) && BlocoSmart.CodigosRepetidos(valores) is { Count: > 0 } itensRepetidos)
            motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_ItemRepetido), Codigos(itensRepetidos)));
        if (Utilizavel(limites) && BlocoSmart.CodigosRepetidos(limites) is { Count: > 0 } limitesRepetidos)
            motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_LimiteRepetido), Codigos(limitesRepetidos)));
        if (identify is { Length: IdentidadeAta.Tamanho } && identify[510] == 0xA5 && !BlocoSmart.SomaConfere(identify))
            motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_IdentidadeSomaErrada)));
        else if (identify is not null && identify.Length != IdentidadeAta.Tamanho)
            motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_IdentidadeTamanhoInesperado)));

        if (Utilizavel(valores) && Utilizavel(limites))
        {
            var codigosValores = BlocoSmart.LerValores(valores!).Select(a => a.Codigo).ToHashSet();
            var codigosLimites = BlocoSmart.LerLimites(limites!).Keys.ToHashSet();
            var semLimite = codigosValores.Except(codigosLimites).Order().ToList();
            var semItem = codigosLimites.Except(codigosValores).Order().ToList();
            if (semLimite.Count > 0) motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_ItensSemLimite), Codigos(semLimite)));
            if (semItem.Count > 0) motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_LimitesSemItem), Codigos(semItem)));
        }

        if (identify is { Length: IdentidadeAta.Tamanho })
        {
            var id = IdentidadeAta.Ler(identify);

            if (windows.Bytes != 0)
            {
                var doDisco = id.Setores * 512;
                var diferenca = doDisco > windows.Bytes ? doDisco - windows.Bytes : windows.Bytes - doDisco;
                if (diferenca > ToleranciaDeCapacidade)
                    motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_CapacidadeDifere)));
            }

            var fabricante = Normalizar(windows.Fabricante);
            var produto = Normalizar(windows.Produto);
            if (fabricante.Length + produto.Length > 0)
            {
                // "ATA" e o texto padrao que adaptadores SAT e o Windows poem na frente de discos SATA; por isso o
                // produto sozinho tambem vale como nome.
                var candidatos = new List<string>();
                if (produto.Length > 0) candidatos.Add(produto);
                candidatos.Add(fabricante + produto);
                if (produto.Length == 0) candidatos.Add(fabricante);
                var modelo = Normalizar(id.Modelo);
                if (modelo.Length == 0 || !candidatos.Any(c =>
                        modelo.Contains(c, StringComparison.Ordinal) || c.Contains(modelo, StringComparison.Ordinal)))
                    motivos.Add(TextoCodificado.De(nameof(Chaves.Coerencia_ModeloNaoBate)));
            }
        }

        return Coerencia.De(motivos.Count == 0, motivos);
    }

    /// <summary>As chaves dos motivos de um bloco SMART: nao lido, tamanho inesperado, vazio, soma errada.</summary>
    private sealed record ChavesDoBloco(string NaoLido, string TamanhoInesperado, string Vazio, string SomaErrada);

    private static readonly ChavesDoBloco Valores = new(nameof(Chaves.Coerencia_ValoresNaoLidos),
        nameof(Chaves.Coerencia_ValoresTamanhoInesperado), nameof(Chaves.Coerencia_ValoresVazio),
        nameof(Chaves.Coerencia_ValoresSomaErrada));

    private static readonly ChavesDoBloco Limites = new(nameof(Chaves.Coerencia_LimitesNaoLidos),
        nameof(Chaves.Coerencia_LimitesTamanhoInesperado), nameof(Chaves.Coerencia_LimitesVazio),
        nameof(Chaves.Coerencia_LimitesSomaErrada));

    private static void ConferirBloco(byte[]? bloco, ChavesDoBloco chaves, List<TextoCodificado> motivos)
    {
        if (bloco is null)
            motivos.Add(TextoCodificado.De(chaves.NaoLido));
        else if (bloco.Length != BlocoSmart.Tamanho)
            motivos.Add(TextoCodificado.De(chaves.TamanhoInesperado));
        else if (BlocoSmart.TodoZerado(bloco))
            motivos.Add(TextoCodificado.De(chaves.Vazio));
        else if (!BlocoSmart.SomaConfere(bloco))
            motivos.Add(TextoCodificado.De(chaves.SomaErrada));
    }

    private static bool Utilizavel(byte[]? bloco) =>
        bloco is { Length: BlocoSmart.Tamanho } && !BlocoSmart.TodoZerado(bloco);

    private static string Codigos(IEnumerable<byte> ids) => string.Join(", ", ids.Select(i => i.ToString("X2")));

    private static string Normalizar(string texto) =>
        new string(texto.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
}
