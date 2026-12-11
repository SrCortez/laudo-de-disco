using System.Globalization;
using System.Resources;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Tests.Idiomas;

public class IdiomaDoProgramaTestes
{
    [Theory]
    [InlineData("pt-BR", Idioma.Portugues)] [InlineData("pt-PT", Idioma.Portugues)]
    [InlineData("en-US", Idioma.Ingles)]    [InlineData("es-ES", Idioma.Ingles)]
    [InlineData("ja-JP", Idioma.Ingles)]    [InlineData("", Idioma.Ingles)]   // cultura invariante
    public void Idioma_do_Windows(string cultura, Idioma esperado) =>
        Assert.Equal(esperado, IdiomaDoPrograma.DoWindows(CultureInfo.GetCultureInfo(cultura)));

    [Fact] public void Os_testes_rodam_em_portugues() => Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Atual);

    [Fact]
    public void Escopo_troca_e_devolve()
    {
        using (IdiomaDoPrograma.Escopo(Idioma.Ingles))
        {
            Assert.Equal(Idioma.Ingles, IdiomaDoPrograma.Atual);
            Assert.Equal("en-US", IdiomaDoPrograma.Cultura.Name);
            Assert.Equal("en-US", CultureInfo.CurrentUICulture.Name);
            Assert.Equal("4,149", IdiomaDoPrograma.Numero(4149));
            Assert.Equal("8 Dec 2026 14:30", IdiomaDoPrograma.DataEHora(new DateTimeOffset(2026, 12, 8, 14, 30, 0, TimeSpan.Zero)));
        }
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Atual);
        Assert.Equal("4.149", IdiomaDoPrograma.Numero(4149));
        Assert.Equal("08/12/2026 14:30", IdiomaDoPrograma.DataEHora(new DateTimeOffset(2026, 12, 8, 14, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task Escopo_vale_no_trabalho_em_segundo_plano_que_nasce_dentro_dele()
    {
        using var _ = IdiomaDoPrograma.Escopo(Idioma.Ingles);
        Assert.Equal(Idioma.Ingles, await Task.Run(() => IdiomaDoPrograma.Atual));
    }

    [Fact]
    public void Formato_nao_segue_a_regiao_do_Windows()
    {
        var antes = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US"); Assert.Equal("4.149", IdiomaDoPrograma.Numero(4149)); }
        finally { CultureInfo.CurrentCulture = antes; }
    }

    [Fact]
    public void Data_sem_hora_nos_dois_idiomas()
    {
        var quando = new DateTimeOffset(2026, 12, 8, 14, 30, 0, TimeSpan.Zero);
        Assert.Equal("08/12/2026", IdiomaDoPrograma.Data(quando));
        using (IdiomaDeTeste.Ingles()) Assert.Equal("8 Dec 2026", IdiomaDoPrograma.Data(quando));
    }

    [Theory]
    [InlineData("pt", true, Idioma.Portugues)] [InlineData(" EN\r\n", true, Idioma.Ingles)]
    [InlineData("\uFEFFen", true, Idioma.Ingles)] [InlineData("pt-BR", true, Idioma.Portugues)]
    [InlineData("en-us", true, Idioma.Ingles)] [InlineData("", false, default(Idioma))]
    [InlineData("frances", false, default(Idioma))] [InlineData(null, false, default(Idioma))]
    public void Ler_o_codigo(string? texto, bool ok, Idioma esperado)
    {
        Assert.Equal(ok, IdiomaDoPrograma.TentarLer(texto, out var idioma));
        Assert.Equal(esperado, idioma);
    }

    [Fact]
    public void Codigo_e_leitura_se_casam()
    {
        foreach (var idioma in new[] { Idioma.Portugues, Idioma.Ingles })
        {
            Assert.True(IdiomaDoPrograma.TentarLer(IdiomaDoPrograma.Codigo(idioma), out var volta));
            Assert.Equal(idioma, volta);
        }
    }
    // Sem os textos em ingles do programa (a pasta en do pacote), o programa fala portugues inteiro: textos E formatos.
    // Antes, a escolha "en" sem a pasta dava texto em portugues com numero e data no formato ingles.

    [Fact]
    public void Ingles_sem_os_textos_ingleses_vira_portugues()
    {
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Possivel(Idioma.Ingles, () => false));
        Assert.Equal(Idioma.Ingles, IdiomaDoPrograma.Possivel(Idioma.Ingles, () => true));
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Possivel(Idioma.Portugues, () => throw new InvalidOperationException("nao pergunta")));
    }

    [Fact]
    public void Sem_os_textos_ingleses_o_formato_tambem_e_o_portugues()
    {
        using (IdiomaDoPrograma.Escopo(IdiomaDoPrograma.Possivel(Idioma.Ingles, () => false)))
        {
            Assert.Equal("4.149", IdiomaDoPrograma.Numero(4149));
            Assert.Equal("08/12/2026 14:30", IdiomaDoPrograma.DataEHora(new DateTimeOffset(2026, 12, 8, 14, 30, 0, TimeSpan.Zero)));
        }
    }

    [Fact]
    public void Os_textos_ingleses_do_nucleo_estao_presentes_nos_testes() => Assert.True(Texto.TemOsTextosIngleses());

    [Fact]
    public void Catalogo_sem_versao_inglesa_diz_que_nao_tem_sem_lancar()
    {
        var semIngles = new ResourceManager("LaudoDisco.Core.Tests.CatalogoQueNaoExiste", typeof(IdiomaDoProgramaTestes).Assembly);
        Assert.False(Texto.TemOsTextosIngleses(semIngles));
    }
}
