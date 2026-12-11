using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Avaliacao;

/// <summary>
/// O que a avaliacao completa produziu, guardado junto do disco na captura (<c>DiscoCapturado.Avaliacao</c>).
/// </summary>
/// <param name="TerminouEm">Quando a avaliacao terminou (ou foi cancelada).</param>
/// <param name="Autoteste">Resultado do autoteste curto; <see cref="ResultadoDoAutoteste.NaoRodou"/> quando foi pulado.</param>
/// <param name="Superficie">Resultado do teste de superficie; nulo quando ele nao comecou.</param>
/// <param name="Variacoes">Contadores que aumentaram entre a leitura de antes e a de depois (<see cref="AntesEDepois.Comparar"/>).</param>
/// <param name="DiscoTrocado">
/// A leitura de depois tem identidade legivel e ela e de outro disco (<see cref="AntesEDepois.MesmoDisco"/>). Leitura de
/// depois sem identidade nao e disco trocado: e <paramref name="SemLeituraDeDepois"/>.
/// </param>
/// <param name="SemLeituraDeDepois">
/// O disco nao respondeu a leitura de depois (sem identidade legivel, <see cref="AntesEDepois.TemIdentidade"/>): a
/// comparacao antes e depois nao foi feita (<paramref name="Variacoes"/> vazio) e <paramref name="DiscoTrocado"/> fica
/// falso. Capturas antigas sem o campo carregam como falso.
/// </param>
public sealed record ResultadoDaAvaliacao(
    DateTimeOffset TerminouEm, ResultadoDoAutoteste Autoteste, ResultadoDaSuperficie? Superficie,
    IReadOnlyList<Variacao> Variacoes, bool DiscoTrocado, bool SemLeituraDeDepois = false);
