using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Julgamento;

/// <summary>
/// Os numeros de um disco para a tela. Nulo significa "nao informado": o disco nao da o dado, ou o programa nao sabe
/// le-lo neste modelo. Nenhum valor e estimado, e nada aqui julga o disco (isso e do <see cref="Julgador"/>).
/// </summary>
/// <param name="VezesLigado">HD e SSD SATA: bruto do item 0C; NVMe: ciclos de energia do registro de saude.</param>
/// <param name="TemperaturaMaxima">Maior temperatura que o disco guarda; o NVMe nao informa.</param>
/// <param name="VidaUsadaPercentual">So NVMe, nesta etapa.</param>
/// <param name="CiclosDeEstacionamento">Item C1, so no HD (o SSD e o NVMe nao tem cabeca para estacionar).</param>
/// <remarks>
/// Leitura incoerente ou aparelho que nao e disco fica todo nulo: um dado impossivel poe em duvida os outros, e o
/// <see cref="Julgador"/> tambem nao julga essas leituras.
/// </remarks>
public sealed record ResumoDoDisco(
    long? HorasLigado, long? VezesLigado, int? TemperaturaAtual, int? TemperaturaMaxima, int? VidaUsadaPercentual,
    long? CiclosDeEstacionamento)
{
    const byte VezesLigadoCodigo = 0x0C;
    const byte EstacionamentoCodigo = 0xC1;

    static readonly ResumoDoDisco NadaInformado = new(null, null, null, null, null, null);

    public static ResumoDoDisco De(LeituraDeDisco leitura)
    {
        if (!leitura.Coerente || leitura.NaoEhDisco) return NadaInformado;

        if (leitura.Tipo == TipoDeDisco.Nvme)
            return leitura.Saude is { } saude ? DoNvme(saude) : NadaInformado;

        // Origem do 0C: contador de formato comum (o bruto inteiro e o numero), observado nos discos de teste de
        // 07/12/2026 (Seagate 500 = 4617, Hitachi 160 = 11069); vale para qualquer familia.
        var vezes = leitura.Item(VezesLigadoCodigo) is { } item ? Limitado(item.Bruto) : null;
        return new ResumoDoDisco(
            TabelaDeFabricantes.HorasLigadas(leitura), vezes, TabelaDeFabricantes.TemperaturaAtual(leitura),
            TabelaDeFabricantes.TemperaturaMaxima(leitura), null,
            leitura.Tipo == TipoDeDisco.Hd ? TabelaDeFabricantes.Contagem(leitura, EstacionamentoCodigo) : null);
    }

    static ResumoDoDisco DoNvme(SaudeNvme s) =>
        new(Limitado(s.HorasLigadas), Limitado(s.CiclosDeEnergia),
            s.TemperaturaCelsius is >= 1 and <= 99 ? s.TemperaturaCelsius : null, null, s.VidaUsadaPercentual, null);

    static long? Limitado(UInt128 valor) => valor <= long.MaxValue ? (long)valor : null;
}
