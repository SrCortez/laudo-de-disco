using LaudoDisco.Core.Ata;

namespace LaudoDisco.Core.Tests;

public class ComandoAtaTestes
{
    [Fact]
    public void Os_comandos_da_lista_sao_aceitos()
    {
        ComandoAta.Identificar.Validar();
        ComandoAta.SmartLerValores.Validar();
        ComandoAta.SmartLerLimites.Validar();
        ComandoAta.SmartEstadoGeral.Validar();
        ComandoAta.SmartAutotesteCurto.Validar();
    }

    [Fact]
    public void A_lista_permitida_tem_cinco_comandos_e_recusa_o_resto()
    {
        var permitidos = new[]
        {
            ComandoAta.Identificar, ComandoAta.SmartLerValores, ComandoAta.SmartLerLimites,
            ComandoAta.SmartEstadoGeral, ComandoAta.SmartAutotesteCurto,
        };
        Assert.Equal(5, permitidos.Distinct().Count());
        foreach (var c in permitidos) c.Validar();

        // D4 com outro LBA baixo: 02h = autoteste longo, 7Fh = abortar. Nenhum dos dois entra.
        Assert.Throws<InvalidOperationException>(() => (ComandoAta.SmartAutotesteCurto with { LbaBaixo = 0x02 }).Validar());
        Assert.Throws<InvalidOperationException>(() => (ComandoAta.SmartAutotesteCurto with { LbaBaixo = 0x7F }).Validar());
        Assert.Throws<InvalidOperationException>(() => (ComandoAta.SmartAutotesteCurto with { LbaBaixo = 0x81 }).Validar());
        Assert.Throws<InvalidOperationException>(() => (ComandoAta.SmartAutotesteCurto with { DevolveDados = true }).Validar());
    }

    [Theory]
    [InlineData(0x30, 0x00)]   // WRITE SECTORS
    [InlineData(0xCA, 0x00)]   // WRITE DMA
    [InlineData(0xF4, 0x00)]   // SECURITY ERASE UNIT
    [InlineData(0xB0, 0xD9)]   // SMART DISABLE
    [InlineData(0xB0, 0xD6)]   // SMART WRITE LOG
    [InlineData(0xEF, 0x00)]   // SET FEATURES
    public void Qualquer_outro_comando_e_recusado(byte comando, byte recurso) =>
        Assert.Throws<InvalidOperationException>(() =>
            new ComandoAta(comando, recurso, 0, 0, 0x4F, 0xC2, false).Validar());

    [Fact]
    public void Comando_permitido_com_campo_alterado_e_recusado() =>
        Assert.Throws<InvalidOperationException>(() =>
            (ComandoAta.SmartLerValores with { LbaMedio = 0 }).Validar());

    [Fact]
    public void Comando_com_dados_e_contagem_zero_e_recusado()
    {
        Assert.Throws<InvalidOperationException>(() => (ComandoAta.Identificar with { Contagem = 0 }).Validar());
        Assert.Throws<InvalidOperationException>(() => (ComandoAta.SmartLerValores with { Contagem = 0 }).Validar());
        Assert.Throws<InvalidOperationException>(() => (ComandoAta.SmartLerLimites with { Contagem = 0 }).Validar());
    }

    [Fact]
    public void Estrutura_zerada_e_recusada_pelo_Validar() =>
        Assert.Throws<InvalidOperationException>(() => default(ComandoAta).Validar());

    [Fact]
    public void Mensagem_de_recusa_e_a_combinada()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => default(ComandoAta).Validar());
        Assert.Equal("Comando fora da lista permitida.", ex.Message);
    }

    [Fact]
    public void Valores_dos_quatro_comandos_batem_com_o_desenho()
    {
        Assert.Equal(new ComandoAta(0xEC, 0x00, 1, 0, 0x00, 0x00, true), ComandoAta.Identificar);
        Assert.Equal(new ComandoAta(0xB0, 0xD0, 1, 0, 0x4F, 0xC2, true), ComandoAta.SmartLerValores);
        Assert.Equal(new ComandoAta(0xB0, 0xD1, 1, 0, 0x4F, 0xC2, true), ComandoAta.SmartLerLimites);
        Assert.Equal(new ComandoAta(0xB0, 0xDA, 0, 0, 0x4F, 0xC2, false), ComandoAta.SmartEstadoGeral);
        Assert.Equal(new ComandoAta(0xB0, 0xD4, 0, 0x01, 0x4F, 0xC2, false), ComandoAta.SmartAutotesteCurto);
    }
}
