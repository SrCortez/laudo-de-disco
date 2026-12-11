using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Julgamento;

/// <summary>
/// Nome de cada item que o disco informa, escrito por nos, no idioma do programa (catalogo de textos). Onde ha regra para
/// o item, o nome e o titulo da regra no <c>regras.json</c>. Item fora da lista aparece como "Item do fabricante".
/// </summary>
public static class NomesDosItens
{
    static readonly Dictionary<byte, string> ChaveDoItem = new()
    {
        [0x01] = nameof(Chaves.Item_01),
        [0x02] = nameof(Chaves.Item_02),
        [0x03] = nameof(Chaves.Item_03),
        [0x04] = nameof(Chaves.Item_04),
        [0x05] = nameof(Chaves.Item_05),
        [0x07] = nameof(Chaves.Item_07),
        [0x08] = nameof(Chaves.Item_08),
        [0x09] = nameof(Chaves.Item_09),
        [0x0A] = nameof(Chaves.Item_0A),
        [0x0B] = nameof(Chaves.Item_0B),
        [0x0C] = nameof(Chaves.Item_0C),
        [0xB8] = nameof(Chaves.Item_B8),
        [0xBB] = nameof(Chaves.Item_BB),
        [0xBC] = nameof(Chaves.Item_BC),
        [0xBD] = nameof(Chaves.Item_BD),
        [0xBE] = nameof(Chaves.Item_BE),
        [0xBF] = nameof(Chaves.Item_BF),
        [0xC0] = nameof(Chaves.Item_C0),
        [0xC1] = nameof(Chaves.Item_C1),
        [0xC2] = nameof(Chaves.Item_C2),
        [0xC4] = nameof(Chaves.Item_C4),
        [0xC5] = nameof(Chaves.Item_C5),
        [0xC6] = nameof(Chaves.Item_C6),
        [0xC7] = nameof(Chaves.Item_C7),
        [0xC8] = nameof(Chaves.Item_C8),
        [0xDF] = nameof(Chaves.Item_DF),
        [0xF0] = nameof(Chaves.Item_F0),
        [0xF1] = nameof(Chaves.Item_F1),
        [0xF2] = nameof(Chaves.Item_F2),
        [0xFE] = nameof(Chaves.Item_FE),
    };

    public static string Nome(byte codigo) =>
        Texto.De(ChaveDoItem.TryGetValue(codigo, out var chave) ? chave : nameof(Chaves.Item_Desconhecido));

    public static bool Conhecido(byte codigo) => ChaveDoItem.ContainsKey(codigo);
}
