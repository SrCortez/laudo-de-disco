namespace LaudoDisco.Core.Superficie;

/// <summary>Todos os limites do teste de superficie, num lugar so.</summary>
/// <param name="BytesPorBloco">Tamanho de cada leitura (arredondado para baixo ao setor).</param>
/// <param name="CelulasDoMapa">Quantas celulas tem o mapa do disco.</param>
/// <param name="SegundosDoBlocoLento">Bloco lido neste tempo ou mais e lento.</param>
/// <param name="SegundosDeTempoLimite">Sem resposta neste tempo, a leitura e cancelada.</param>
/// <param name="SegundosParaDesistir">Leitura cancelada que nao volta neste tempo: o disco parou de responder.</param>
/// <param name="FalhasSeguidasParaPular">Blocos seguidos com erro ou sem resposta antes de pular para a proxima celula.</param>
/// <param name="LimiteDeBlocosSemLeitura">Blocos que o disco nao conseguiu ler (com erro de leitura mais sem resposta) no total que param o teste.</param>
/// <param name="PausarAcimaDe">Acima desta temperatura (graus Celsius) o teste pausa sozinho.</param>
/// <param name="VoltarEm">Pausado por temperatura, volta nesta temperatura ou menos.</param>
/// <param name="SegundosEntreTemperaturas">
/// Intervalo entre leituras da temperatura. Disco que nao informa a temperatura e consultado de novo a cada intervalo:
/// a vigia liga na primeira leitura que der certo.
/// </param>
/// <param name="LeiturasSemTemperaturaParaRetomar">
/// Pausado por temperatura, esta quantidade de leituras seguidas sem temperatura retoma o teste.
/// </param>
public sealed record OpcoesDeSuperficie(
    int BytesPorBloco = 1024 * 1024, int CelulasDoMapa = 1000,
    double SegundosDoBlocoLento = 1, double SegundosDeTempoLimite = 20, double SegundosParaDesistir = 30,
    int FalhasSeguidasParaPular = 3, int LimiteDeBlocosSemLeitura = 30,
    int PausarAcimaDe = 55, int VoltarEm = 50, double SegundosEntreTemperaturas = 60,
    int LeiturasSemTemperaturaParaRetomar = 3);
