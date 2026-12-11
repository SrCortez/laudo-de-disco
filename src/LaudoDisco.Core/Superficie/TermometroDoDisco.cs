using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Superficie;

/// <summary>
/// Le a temperatura do disco durante o teste de superficie: abre os canais, le os valores SMART (ou a saude NVMe),
/// interpreta a temperatura com a familia da leitura feita antes do teste e fecha os canais. Somente leitura; usa
/// os mesmos comandos permitidos da leitura normal. Qualquer falha devolve nulo.
/// </summary>
public sealed class TermometroDoDisco(IFabricaDeCanais fabrica, DescritorWindows disco, LeituraDeDisco leituraDeAntes)
    : ITermometro
{
    /// <summary>Faixa aceita para a temperatura do NVMe; fora dela, o valor e tido como ilegivel.</summary>
    const int MaiorTemperaturaNvme = 125;

    public int? LerTemperatura()
    {
        // HD ou SSD SATA de marca desconhecida: nao sei qual item e a temperatura, entao nem abro o disco.
        if (leituraDeAntes.Tipo != TipoDeDisco.Nvme && leituraDeAntes.Familia == FamiliaDeFabricante.Desconhecida)
            return null;
        IReadOnlyList<ICanalDeDisco> canais;
        try
        {
            canais = fabrica.Abrir(disco);
        }
        catch (Exception)
        {
            return null;
        }

        try
        {
            var nvme = leituraDeAntes.Tipo == TipoDeDisco.Nvme;
            foreach (var canal in canais)
            {
                int? graus;
                try
                {
                    if (canal.EhNvme != nvme) continue;
                    graus = nvme ? DoNvme(canal) : DoAta(canal);
                }
                catch (Exception)
                {
                    continue;   // este canal nao serve; o proximo, se houver, tenta
                }
                if (graus is not null) return graus;
            }
            return null;
        }
        finally
        {
            foreach (var canal in canais)
            {
                try { canal.Dispose(); } catch (Exception) { /* fechar nao pode derrubar o teste */ }
            }
        }
    }

    int? DoAta(ICanalDeDisco canal)
    {
        var bloco = canal.LerBlocoAta(ComandoAta.SmartLerValores);
        if (bloco.Length != BlocoSmart.Tamanho) return null;
        var itens = BlocoSmart.LerValores(bloco)
            .Select(a => new ItemSmart(a.Codigo, a.Atual, a.Pior, null, a.Bruto, a.PreFalha))
            .ToList();
        return TabelaDeFabricantes.TemperaturaAtual(leituraDeAntes with { Itens = itens });
    }

    static int? DoNvme(ICanalDeDisco canal)
    {
        var bloco = canal.LerSaudeNvme();
        if (bloco.Length != SaudeNvme.Tamanho) return null;
        var graus = SaudeNvme.Ler(bloco).TemperaturaCelsius;
        return graus is >= 1 and <= MaiorTemperaturaNvme ? graus : null;
    }
}
