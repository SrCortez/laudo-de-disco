using LaudoDisco.Core;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Leitura;
using Microsoft.Win32.SafeHandles;

namespace LaudoDisco.Leitura;

/// <summary>Lista os discos do Windows e abre, para cada um, os canais a tentar na ordem certa para o barramento.</summary>
public sealed class FabricaDeCanais : IFabricaDeCanais
{
    const string EtapaAbrir = "Abrir";

    readonly Func<List<int>, IReadOnlyList<DescritorWindows>> _listar;

    public FabricaDeCanais() : this(ListaDeDiscos.Listar) { }

    /// <summary>Para teste: troca a listagem dos discos do Windows.</summary>
    internal FabricaDeCanais(Func<List<int>, IReadOnlyList<DescritorWindows>> listar) => _listar = listar;

    /// <summary>
    /// Codigos do Windows de cada disco que nao abriu na ultima <see cref="Listar"/> (menos o 2, "nao existe").
    /// Explicam por que nenhum disco apareceu.
    /// </summary>
    public IReadOnlyList<int> CodigosDeErroAoListar { get; private set; } = [];

    public IReadOnlyList<DescritorWindows> Listar()
    {
        var codigos = new List<int>();
        try
        {
            return _listar(codigos);
        }
        finally
        {
            CodigosDeErroAoListar = codigos;
        }
    }

    public IReadOnlyList<ICanalDeDisco> Abrir(DescritorWindows disco)
    {
        var canais = new List<ICanalDeDisco>();
        try
        {
            foreach (var nome in OrdemDosCanais(disco.Barramento))
            {
                // O tipo do canal e decidido antes de abrir o disco: nome desconhecido nao deixa identificador aberto.
                Func<SafeFileHandle, ICanalDeDisco> criar = nome switch
                {
                    "ata" => h => new CanalAta(h),
                    "sat12" => h => new CanalSat(h, 12),
                    "sat16" => h => new CanalSat(h, 16),
                    "nvme" => h => new CanalNvme(h),
                    _ => throw new InvalidOperationException(Texto.De(nameof(Chaves.Fabrica_CanalDesconhecido), nome)),
                };
                var identificador = Nativo.AbrirParaComandos(disco.Indice, EtapaAbrir);
                try
                {
                    canais.Add(criar(identificador));
                }
                catch
                {
                    identificador.Dispose();
                    throw;
                }
            }
            return canais;
        }
        catch
        {
            foreach (var canal in canais) canal.Dispose();
            throw;
        }
    }

    /// <summary>Nomes dos canais a tentar, em ordem, para cada barramento.</summary>
    internal static IReadOnlyList<string> OrdemDosCanais(Barramento barramento) => barramento switch
    {
        Barramento.Sata => ["ata", "sat12"],
        Barramento.Usb => ["sat12", "sat16"],
        Barramento.Nvme => ["nvme"],
        _ => ["sat12", "sat16", "ata"],
    };
}
