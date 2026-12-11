using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Leitura;

/// <summary>Abre a fonte de blocos de um disco do Windows, somente leitura, para o teste de superficie.</summary>
public sealed class FabricaDeFontes : IFabricaDeFontes
{
    public IFonteDeBlocos Abrir(DescritorWindows disco) => FonteDeBlocosDoWindows.Abrir(disco.Indice);
}
