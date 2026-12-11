using System.Buffers.Binary;
using System.Runtime.InteropServices;
using LaudoDisco.Core.Leitura;
using Microsoft.Win32.SafeHandles;

namespace LaudoDisco.Leitura;

/// <summary>
/// As unicas duas funcoes do Windows que o programa chama: CreateFileW (abrir o disco) e DeviceIoControl (fazer
/// uma pergunta ao disco). O identificador e fechado pelo <see cref="SafeFileHandle"/>. Nenhuma funcao de escrita
/// e declarada aqui, de proposito.
/// </summary>
/// <remarks>
/// Os canais de passagem (IOCTL_ATA_PASS_THROUGH e IOCTL_SCSI_PASS_THROUGH) so funcionam com o disco aberto com
/// GENERIC_READ | GENERIC_WRITE: e uma exigencia do Windows para esses pedidos, nao uma intencao de escrever. Os
/// unicos comandos enviados sao os cinco de <see cref="Core.Ata.ComandoAta"/> (quatro de leitura e o autoteste curto do disco, que nao altera dados), conferidos por
/// <c>Validar()</c> antes de cada envio, e as duas consultas NVMe de leitura. Para so listar os discos, o disco e
/// aberto com acesso 0 (sem leitura nem escrita). Para o teste de superficie, o disco e aberto so com GENERIC_READ
/// (<see cref="AbrirSoParaLeitura"/>) e lido por <see cref="System.IO.RandomAccess"/> sobre esse identificador.
/// </remarks>
internal static partial class Nativo
{
    internal const uint GenericRead = 0x80000000;
    internal const uint GenericWrite = 0x40000000;
    internal const uint SemAcesso = 0;
    const uint FileShareRead = 0x00000001;
    const uint FileShareWrite = 0x00000002;
    const uint OpenExisting = 3;
    /// <summary>FILE_FLAG_NO_BUFFERING: le direto do disco, sem passar pelo cache do Windows.</summary>
    const uint FileFlagNoBuffering = 0x20000000;
    /// <summary>FILE_FLAG_OVERLAPPED: leitura assincrona, que volta na hora e pode ser cancelada.</summary>
    const uint FileFlagOverlapped = 0x40000000;
    /// <summary>FILE_FLAG_SEQUENTIAL_SCAN: avisa que o disco sera lido do comeco ao fim.</summary>
    const uint FileFlagSequentialScan = 0x08000000;

    /// <summary>IOCTL_STORAGE_QUERY_PROPERTY (winioctl.h).</summary>
    internal const uint IoctlStorageQueryProperty = 0x002D1400;
    /// <summary>IOCTL_DISK_GET_LENGTH_INFO (winioctl.h).</summary>
    internal const uint IoctlDiskGetLengthInfo = 0x0007405C;
    /// <summary>IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS (winioctl.h): em que discos fisicos um volume esta.</summary>
    internal const uint IoctlVolumeGetVolumeDiskExtents = 0x00560000;
    /// <summary>IOCTL_ATA_PASS_THROUGH (ntddscsi.h).</summary>
    internal const uint IoctlAtaPassThrough = 0x0004D02C;
    /// <summary>IOCTL_SCSI_PASS_THROUGH (ntddscsi.h).</summary>
    internal const uint IoctlScsiPassThrough = 0x0004D004;

    /// <summary>
    /// Tempo limite de cada comando ATA/SAT enviado ao disco, em segundos. Discos de 3,5" usados costumam estar em
    /// repouso (motor parado) e precisam de tempo para girar antes de responder; 30 s cobre essa partida.
    /// </summary>
    internal const uint TempoLimiteSegundos = 30;

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true,
        StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(
        string nome, uint acesso, uint compartilhamento, nint seguranca, uint criacao, uint atributos, nint modelo);

    [LibraryImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool DeviceIoControl(
        SafeFileHandle disco, uint codigo, byte* entrada, uint tamanhoEntrada, byte* saida, uint tamanhoSaida,
        out uint devolvidos, nint sobreposto);

    /// <summary>Abre \\.\PhysicalDriveN; devolve null (e o codigo do Windows) se nao abrir.</summary>
    internal static SafeFileHandle? TentarAbrir(int indice, uint acesso, out int codigoWindows) =>
        TentarAbrir(indice, acesso, 0, out codigoWindows);

    static SafeFileHandle? TentarAbrir(int indice, uint acesso, uint atributos, out int codigoWindows)
    {
        var disco = CreateFileW($@"\\.\PhysicalDrive{indice}", acesso, FileShareRead | FileShareWrite, 0,
            OpenExisting, atributos, 0);
        if (!disco.IsInvalid)
        {
            codigoWindows = 0;
            return disco;
        }
        codigoWindows = Marshal.GetLastWin32Error();
        disco.Dispose();
        return null;
    }

    /// <summary>
    /// Abre o volume de uma letra (\\.\X:) sem acesso nenhum, so para perguntar em que disco ele esta; null se nao abrir.
    /// </summary>
    internal static SafeFileHandle? TentarAbrirVolume(char letra)
    {
        var volume = CreateFileW($@"\\.\{letra}:", SemAcesso, FileShareRead | FileShareWrite, 0, OpenExisting, 0, 0);
        if (!volume.IsInvalid) return volume;
        volume.Dispose();
        return null;
    }

    /// <summary>Abre o disco para os canais de passagem (leitura e escrita no identificador, ver a nota da classe).</summary>
    internal static SafeFileHandle AbrirParaComandos(int indice, string etapa) =>
        TentarAbrir(indice, GenericRead | GenericWrite, out var codigo)
        ?? throw new ErroDeLeitura(etapa, codigo, Avisos.NaoAbriu(indice, codigo));

    /// <summary>
    /// Abre o disco para o teste de superficie: so GENERIC_READ, sem cache do Windows, com leitura assincrona
    /// (sobreposta) e aviso de leitura do comeco ao fim. Falha vira <see cref="ErroDeLeitura"/>.
    /// </summary>
    internal static SafeFileHandle AbrirSoParaLeitura(int indice) =>
        TentarAbrir(indice, GenericRead, FileFlagNoBuffering | FileFlagOverlapped | FileFlagSequentialScan, out var codigo)
        ?? throw new ErroDeLeitura(EtapaSuperficie, codigo, Avisos.NaoAbriuParaASuperficie(indice, codigo));

    /// <summary>Etapa dos erros do teste de superficie.</summary>
    internal const string EtapaSuperficie = "Superficie";

    /// <summary>
    /// Envia um pedido ao disco usando o mesmo buffer para entrada e saida. Devolve quantos bytes o Windows
    /// diz ter devolvido. Falha do Windows vira <see cref="ErroDeLeitura"/>.
    /// </summary>
    internal static unsafe int Enviar(SafeFileHandle disco, uint ioctl, byte[] buffer, int tamanhoEntrada, string etapa)
    {
        if (tamanhoEntrada < 0 || tamanhoEntrada > buffer.Length)
            throw new ArgumentOutOfRangeException(nameof(tamanhoEntrada));

        bool certo;
        uint devolvidos;
        fixed (byte* p = buffer)
        {
            certo = DeviceIoControl(disco, ioctl, p, (uint)tamanhoEntrada, p, (uint)buffer.Length, out devolvidos, 0);
        }
        if (!certo)
        {
            var codigo = Marshal.GetLastWin32Error();
            throw new ErroDeLeitura(etapa, codigo, Avisos.PedidoFalhou(codigo), $"devolvidos={devolvidos}");
        }
        if (devolvidos > buffer.Length)
            throw new ErroDeLeitura(etapa, 0, Avisos.RespostaGrandeDemais(devolvidos, buffer.Length),
                $"devolvidos={devolvidos}");
        return (int)devolvidos;
    }

    /// <summary>Tamanho do disco em bytes (IOCTL_DISK_GET_LENGTH_INFO devolve GET_LENGTH_INFORMATION, 8 bytes).</summary>
    internal static ulong? LerTamanho(SafeFileHandle disco)
    {
        var buffer = new byte[8];
        try
        {
            var devolvidos = Enviar(disco, IoctlDiskGetLengthInfo, buffer, 0, "Tamanho");
            if (devolvidos < 8) return null;
            return BinaryPrimitives.ReadUInt64LittleEndian(buffer);
        }
        catch (ErroDeLeitura)
        {
            return null;
        }
    }
}
