using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Tests.Julgamento;

public class NomesDosItensTestes
{
    static readonly byte[] Lista =
    [
        0x01, 0x02, 0x03, 0x04, 0x05, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0xB8, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0,
        0xC1, 0xC2, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xDF, 0xF0, 0xF1, 0xF2, 0xFE,
    ];

    [Theory]
    [InlineData(0x05, "Setores realocados")]
    [InlineData(0x09, "Horas ligado")]
    [InlineData(0x0C, "Vezes ligado")]
    [InlineData(0xC1, "Ciclos de estacionamento da cabeça")]
    [InlineData(0xC2, "Temperatura")]
    [InlineData(0xC7, "Erros de comunicação (CRC)")]
    public void Nomes_do_brief(byte codigo, string nome) => Assert.Equal(nome, NomesDosItens.Nome(codigo));

    [Fact]
    public void Todo_item_com_regra_tem_nome()
    {
        foreach (var c in new byte[] { 0x05, 0xC5, 0xC6, 0xBB, 0xBC, 0xB8, 0x0A, 0xC1, 0xC7, 0xBF, 0xFE })
        {
            Assert.True(NomesDosItens.Conhecido(c), $"Item {c:X2} sem nome.");
            Assert.NotEqual("Item do fabricante", NomesDosItens.Nome(c));
        }
    }

    [Fact]
    public void Itens_com_regra_tem_o_nome_do_titulo_da_regra()
    {
        var regras = ArquivoDeRegras.Padrao();
        foreach (var (codigo, regra) in new (byte, string)[]
                 {
                     (0x05, "realocados"), (0xC5, "pendentes"), (0xC6, "incorrigiveis"),
                     (0xBB, "erros-incorrigiveis-registrados"), (0xBC, "tempo-esgotado-de-comando"),
                     (0xB8, "erro-ponta-a-ponta"), (0x0A, "tentativas-de-partida"), (0xC7, "erros-de-cabo"),
                     (0xBF, "pancadas"), (0xFE, "quedas"),
                 })
            Assert.Equal(regras.Regra(regra).Titulo, NomesDosItens.Nome(codigo));
    }

    [Fact]
    public void Todo_item_da_lista_e_conhecido_e_os_nomes_nao_se_repetem()
    {
        Assert.All(Lista, c => Assert.True(NomesDosItens.Conhecido(c)));
        Assert.Equal(Lista.Length, Lista.Select(NomesDosItens.Nome).Distinct().Count());
    }

    [Fact]
    public void Codigo_desconhecido_vira_item_do_fabricante()
    {
        Assert.Equal("Item do fabricante", NomesDosItens.Nome(0xE7));
        Assert.False(NomesDosItens.Conhecido(0xE7));
        Assert.Equal(Lista.Length, Enumerable.Range(0, 256).Count(c => NomesDosItens.Conhecido((byte)c)));
    }
}
