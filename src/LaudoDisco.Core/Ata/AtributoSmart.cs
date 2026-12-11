namespace LaudoDisco.Core.Ata;

/// <summary>Um atributo SMART do bloco SMART_READ_DATA. Bruto = 6 bytes em little-endian.</summary>
public sealed record AtributoSmart(byte Codigo, ushort Sinalizadores, byte Atual, byte Pior, ulong Bruto)
{
    public bool PreFalha => (Sinalizadores & 1) != 0;
}
