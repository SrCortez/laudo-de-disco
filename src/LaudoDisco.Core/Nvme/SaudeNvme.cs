namespace LaudoDisco.Core.Nvme;

/// <summary>Log de saude NVMe (SMART / Health Information), bloco de 512 bytes, somente leitura.</summary>
/// <param name="CiclosDeEnergia">Vezes que o disco foi ligado (Power Cycles, bytes 112 a 127).</param>
public sealed record SaudeNvme(
    byte AvisoCritico, int TemperaturaCelsius, byte ReservaPercentual, byte LimiteDaReserva,
    byte VidaUsadaPercentual, UInt128 UnidadesLidas, UInt128 UnidadesEscritas, UInt128 HorasLigadas,
    UInt128 DesligamentosInseguros, UInt128 ErrosDeMidia, UInt128 EntradasNoLogDeErros, UInt128 CiclosDeEnergia)
{
    public const int Tamanho = 512;

    /// <summary>
    /// Vezes que o disco reduziu a velocidade para esfriar: a soma de Thermal Management Temperature 1 e 2 Transition
    /// Count (bytes 216 a 219 e 220 a 223; NVMe 1.4, Figura 194). Zero em disco que nao tem o recurso.
    /// </summary>
    public long ReducoesPorTemperatura { get; init; }

    public static SaudeNvme Ler(ReadOnlySpan<byte> bloco512)
    {
        if (bloco512.Length != Tamanho)
            throw new ArgumentException($"O log de saude NVMe deve ter {Tamanho} bytes.", nameof(bloco512));

        var kelvin = bloco512[1] | bloco512[2] << 8;
        return new SaudeNvme(
            bloco512[0], kelvin - 273, bloco512[3], bloco512[4], bloco512[5],
            Campo(bloco512, 32), Campo(bloco512, 48), Campo(bloco512, 128),
            Campo(bloco512, 144), Campo(bloco512, 160), Campo(bloco512, 176), Campo(bloco512, 112))
        {
            ReducoesPorTemperatura =
                (long)System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bloco512.Slice(216, 4))
                + System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bloco512.Slice(220, 4)),
        };
    }

    private static UInt128 Campo(ReadOnlySpan<byte> bloco, int deslocamento) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt128LittleEndian(bloco.Slice(deslocamento, 16));
}
