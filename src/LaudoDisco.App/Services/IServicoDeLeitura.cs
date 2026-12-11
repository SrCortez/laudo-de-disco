using LaudoDisco.Core.Capturas;

namespace LaudoDisco.App.Services;

/// <summary>A leitura e se o arquivo dela ficou guardado em Documentos (quando nao ficou, a janela avisa).</summary>
public sealed record LeituraFeita(Captura Captura, bool ArquivoGuardado);

/// <summary>Le todos os discos do computador em segundo plano.</summary>
public interface IServicoDeLeitura
{
    /// <summary>
    /// Le os discos. <paramref name="andamento"/> recebe "Lendo &lt;nome&gt;…" a cada disco. O cancelamento vale entre um
    /// disco e outro: o disco que ja esta sendo lido termina por conta propria.
    /// </summary>
    Task<LeituraFeita> LerAsync(IProgress<string> andamento, CancellationToken ct);
}
