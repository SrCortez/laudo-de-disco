using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Julgamento;

/// <summary>O que um aparelho da leitura e, para a tela: disco lido, pendrive, adaptador sem disco, ou disco que nao foi lido.</summary>
public enum SituacaoDoAparelho { Disco, Pendrive, SemMidia, NaoLido }

public static class SituacaoDoAparelhoExt
{
    /// <summary>
    /// Decide a situacao. Aparelho que nao e disco segue o <see cref="ClassificadorDeAparelho"/> (e, para leitura
    /// antiga que so traz a marca "nao e disco", o tamanho que o Windows informou). Disco "lido" e o que tem identidade
    /// legivel (ATA) ou registro de saude legivel (NVMe): sem isso nao ha o que julgar.
    /// </summary>
    public static SituacaoDoAparelho De(DiscoCapturado disco, LeituraDeDisco leitura)
    {
        if (leitura.NaoEhDisco)
        {
            var tipo = ClassificadorDeAparelho.Classificar(
                disco.Windows, TemIdentidade(disco), ClassificadorDeAparelho.OAparelhoRecusou(disco.Erros));
            if (tipo == TipoDeAparelho.NaoEhDisco) return SituacaoDoAparelho.Pendrive;
            if (tipo == TipoDeAparelho.SemMidia) return SituacaoDoAparelho.SemMidia;
            return disco.Windows.Bytes > 0 ? SituacaoDoAparelho.Pendrive : SituacaoDoAparelho.SemMidia;
        }
        var lido = leitura.Tipo == TipoDeDisco.Nvme ? leitura.Saude is not null : IdentidadeAtaLegivel(disco);
        return lido ? SituacaoDoAparelho.Disco : SituacaoDoAparelho.NaoLido;
    }

    /// <summary>Texto do <see cref="ClassificadorDeAparelho"/> para quem nao e disco; o motivo generico para os outros.</summary>
    public static string Motivo(this SituacaoDoAparelho situacao) => situacao switch
    {
        SituacaoDoAparelho.Pendrive => ClassificadorDeAparelho.MotivoNaoEhDisco,
        SituacaoDoAparelho.SemMidia => ClassificadorDeAparelho.MotivoSemMidia,
        _ => ClassificadorDeAparelho.MotivoSemIdentidade,
    };

    /// <summary>Serie e firmware da identidade do disco; nulo quando a identidade nao foi lida ou esta ilegivel.</summary>
    public static (string Serie, string Firmware)? Identidade(DiscoCapturado disco)
    {
        if (disco.NvmeIdentify is not null || disco.NvmeSaude is not null)
            return Tentar(disco.NvmeIdentify, IdentidadeNvme.Tamanho, b => IdentidadeNvme.Ler(b)) is { } nvme
                ? (nvme.Serie, nvme.Firmware)
                : null;
        return Tentar(disco.Identify, IdentidadeAta.Tamanho, b => IdentidadeAta.Ler(b)) is { } ata
            ? (ata.Serie, ata.Firmware)
            : null;
    }

    static bool TemIdentidade(DiscoCapturado disco) =>
        IdentidadeAtaLegivel(disco) || Tentar(disco.NvmeIdentify, IdentidadeNvme.Tamanho, b => IdentidadeNvme.Ler(b)) is not null;

    static bool IdentidadeAtaLegivel(DiscoCapturado disco) =>
        Tentar(disco.Identify, IdentidadeAta.Tamanho, b => IdentidadeAta.Ler(b)) is not null;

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
