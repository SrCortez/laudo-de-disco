using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Julgamento;

public enum TipoDeDisco { Hd, SsdSata, Nvme }

/// <summary>De onde veio a leitura: do proprio disco, ou de um relatorio de outro programa que o usuario importou.</summary>
public enum OrigemDaLeitura { Direta, RelatorioImportado }

/// <param name="Limite">Limite do item; nulo quando o bloco de limites nao traz o codigo (ou nao foi lido).</param>
public sealed record ItemSmart(byte Codigo, byte Atual, byte Pior, byte? Limite, ulong Bruto, bool PreFalha);

/// <summary>
/// A leitura de um disco como o motor de regras a recebe: tudo ja interpretado, valores e limites casados pelo
/// codigo do item. Nao guarda numero de serie.
/// </summary>
public sealed record LeituraDeDisco(
    TipoDeDisco Tipo, OrigemDaLeitura Origem, string Modelo, FamiliaDeFabricante Familia, FormatoFisico Formato,
    ulong Bytes, IReadOnlyList<ItemSmart> Itens, bool LimitesLidos, EstadoGeralSmart EstadoGeral, SaudeNvme? Saude,
    bool Coerente, IReadOnlyList<string> MotivosDeIncoerencia, bool NaoEhDisco)
{
    public ItemSmart? Item(byte codigo) => Itens.FirstOrDefault(i => i.Codigo == codigo);

    /// <summary>
    /// Normaliza o que foi capturado. Bloco presente mas ilegivel (tamanho errado, hexadecimal invalido) conta como
    /// ausente: nunca lanca. E NVMe quando ha bloco NVMe de identidade ou de saude; sem identidade, o tipo ATA e
    /// <see cref="TipoDeDisco.Hd"/> e o modelo e o nome que o Windows guarda.
    /// </summary>
    public static LeituraDeDisco De(DiscoCapturado disco, OrigemDaLeitura origem)
    {
        var windows = disco.Windows;
        var nvme = disco.NvmeIdentify is not null || disco.NvmeSaude is not null;
        var identidadeNvme = Tentar(disco.NvmeIdentify, IdentidadeNvme.Tamanho, b => IdentidadeNvme.Ler(b));
        var identidadeAta = nvme ? null : Tentar(disco.Identify, IdentidadeAta.Tamanho, b => IdentidadeAta.Ler(b));
        var temIdentidade = nvme ? identidadeNvme is not null : identidadeAta is not null;

        var tipoAparelho = ClassificadorDeAparelho.Classificar(
            windows, temIdentidade, ClassificadorDeAparelho.OAparelhoRecusou(disco.Erros));
        var naoEhDisco = disco.NaoEhDisco || tipoAparelho != TipoDeAparelho.Disco;
        var motivos = disco.Coerencia.MotivosNoIdioma().ToList();
        if (tipoAparelho != TipoDeAparelho.Disco)
        {
            // Capturas anteriores ao campo NaoEhDisco trazem o motivo generico; o classificador sabe dizer mais. O motivo
            // generico se reconhece pelo codigo; sem codigo (arquivo antigo), pela frase em portugues de entao.
            var novo = ClassificadorDeAparelho.Motivo(tipoAparelho).Montar();
            var codigos = disco.Coerencia.Codigos is { } c && c.Count == motivos.Count ? c : null;
            for (var i = 0; i < motivos.Count; i++)
            {
                var codigo = codigos?[i];
                if (codigo?.Chave == nameof(Chaves.Aparelho_SemIdentidade)
                    || (codigo is null && disco.Coerencia.Motivos[i] == ClassificadorDeAparelho.MotivoSemIdentidadeEmArquivoAntigo))
                    motivos[i] = novo;
            }
        }

        var nomeDoWindows = $"{windows.Fabricante} {windows.Produto}".Trim();
        if (nvme)
        {
            var modelo = identidadeNvme?.Modelo ?? nomeDoWindows;
            return new LeituraDeDisco(
                TipoDeDisco.Nvme, origem, modelo, FamiliaDeFabricanteExt.Detectar(modelo), FormatoFisico.NaoInformado,
                windows.Bytes, [], false, disco.EstadoGeral,
                Tentar(disco.NvmeSaude, SaudeNvme.Tamanho, b => SaudeNvme.Ler(b)),
                disco.Coerencia.Coerente, motivos, naoEhDisco);
        }

        var valores = Tentar(disco.SmartValores, BlocoSmart.Tamanho, b => BlocoSmart.LerValores(b));
        var limites = Tentar(disco.SmartLimites, BlocoSmart.Tamanho, b => BlocoSmart.LerLimites(b));
        var itens = (valores ?? []).Select(a => new ItemSmart(
            a.Codigo, a.Atual, a.Pior,
            limites is not null && limites.TryGetValue(a.Codigo, out var limite) ? limite : null,
            a.Bruto, a.PreFalha)).ToList();

        var modeloAta = identidadeAta?.Modelo ?? nomeDoWindows;
        return new LeituraDeDisco(
            identidadeAta is { EhSsd: true } ? TipoDeDisco.SsdSata : TipoDeDisco.Hd, origem, modeloAta,
            FamiliaDeFabricanteExt.Detectar(modeloAta), identidadeAta?.Formato ?? FormatoFisico.NaoInformado,
            identidadeAta is null ? windows.Bytes : identidadeAta.Setores * 512, itens, limites is not null,
            disco.EstadoGeral, null, disco.Coerencia.Coerente, motivos, naoEhDisco);
    }

    /// <summary>Le o bloco em hexadecimal; nulo quando ausente, de tamanho errado ou ilegivel.</summary>
    static T? Tentar<T>(string? hex, int tamanho, Func<byte[], T> ler) where T : class
    {
        if (hex is null) return null;
        try
        {
            var bloco = Convert.FromHexString(hex);
            return bloco.Length == tamanho ? ler(bloco) : null;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return null;
        }
    }
}
