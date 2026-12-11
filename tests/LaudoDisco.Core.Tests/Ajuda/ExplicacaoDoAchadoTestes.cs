using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests.Ajuda;

public class ExplicacaoDoAchadoTestes
{
    static readonly ArquivoDeRegras Regras = ArquivoDeRegras.Padrao();
    static readonly TextosDeAjuda Textos = TextosDeAjuda.Padrao();

    [Fact]
    public void Explicacao_do_achado_do_Seagate_junta_o_motivo_e_a_frase_do_nivel()
    {
        var disco = DiscoDeTeste.Seagate500() with { EstadoGeral = EstadoGeralSmart.Bom };
        var laudo = new Julgador(Regras).Julgar(LeituraDeDisco.De(disco, OrigemDaLeitura.Direta));
        var e = ExplicacaoDoAchado.Para(laudo.Achados[0], Regras, Textos);
        Assert.Equal("Erros incorrigíveis registrados", e.Titulo);
        Assert.StartsWith("Erros incorrigíveis registrados: 4.149.", e.NesteDisco);
        Assert.EndsWith("não usar este disco para guardar dados nem vender.", e.NesteDisco);
        Assert.Equal(Textos.DaRegra("erros-incorrigiveis-registrados").OQueE, e.OQueE);
        Assert.Equal(Textos.DaRegra("erros-incorrigiveis-registrados").PorQueImporta, e.PorQueImporta);
    }

    [Theory]
    [InlineData(Nivel.NaoUsar, "Por isso o programa recomenda não usar este disco para guardar dados nem vender.")]
    [InlineData(Nivel.Ressalva, "O programa não recomenda descartar o disco por causa disso, mas este ponto pede atenção e cópia dos arquivos importantes.")]
    [InlineData(Nivel.Informativo, "Isto não muda a avaliação; fica só para você saber.")]
    [InlineData(Nivel.SemDados, "Sem este dado o programa não consegue avaliar o disco.")]
    public void Cada_nivel_tem_sua_frase(Nivel nivel, string frase)
    {
        var achado = new Achado("pancadas", Grupo.Trato, nivel, "Pancadas registradas: 3.");
        var e = ExplicacaoDoAchado.Para(achado, Regras, Textos);
        Assert.Equal("Pancadas registradas: 3. " + frase, e.NesteDisco);
        Assert.Equal("Pancadas registradas", e.Titulo);
    }

    [Fact]
    public void Numero_nao_informado_diz_isso_e_nao_inventa()
    {
        var e = ExplicacaoDoAchado.ParaNumero("temperatura-maxima", null, Textos);
        Assert.StartsWith("Este disco não informa", e.NesteDisco);
        Assert.Equal("Este disco não informa este dado, ou o programa não sabe lê-lo neste modelo.", e.NesteDisco);
        Assert.Equal(Textos.DoNumero("temperatura-maxima").OQueE, e.OQueE);
    }

    [Theory]
    [InlineData("horas-ligado", 26406L, "Neste disco: 26.406.", "Horas ligado")]
    [InlineData("vezes-ligado", 4617L, "Neste disco: 4.617.", "Vezes ligado")]
    [InlineData("temperatura-atual", 35L, "Neste disco: 35 °C.", "Temperatura agora")]
    [InlineData("temperatura-maxima", 64L, "Neste disco: 64 °C.", "Maior temperatura já registrada")]
    [InlineData("vida-usada", 17L, "Neste disco: 17%.", "Vida usada")]
    public void Numero_informado_sai_com_milhar_e_unidade(string chave, long valor, string esperado, string titulo)
    {
        var e = ExplicacaoDoAchado.ParaNumero(chave, valor, Textos);
        Assert.Equal(esperado, e.NesteDisco);
        Assert.Equal(titulo, e.Titulo);
    }

    [Fact]
    public void Numero_informado_sai_com_milhar() =>
        Assert.Equal("Neste disco: 26.406.", ExplicacaoDoAchado.ParaNumero("horas-ligado", 26406, Textos).NesteDisco);

    [Fact]
    public void Numero_que_nao_existe_e_avisado() =>
        Assert.Throws<KeyNotFoundException>(() => ExplicacaoDoAchado.ParaNumero("peso", 1, Textos));
}
