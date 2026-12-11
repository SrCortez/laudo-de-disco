using System.Globalization;
using System.Resources;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Tests.Idiomas;

public class TextoTestes
{
    [Fact]
    public void Texto_no_idioma_atual()
    {
        Assert.Equal("Disco 3", Texto.De(nameof(Chaves.Teste_Simples), 3));
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Drive 3", Texto.De(nameof(Chaves.Teste_Simples), 3));
    }

    [Fact]
    public void Inclusao_de_outra_chave() => Assert.Equal("A. Disco 7", Texto.De(nameof(Chaves.Teste_ComInclusao), 7));

    [Fact]
    public void Inclusao_de_outra_chave_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("B. Drive 7", Texto.De(nameof(Chaves.Teste_ComInclusao), 7));
    }

    // A lacuna entra como veio; quem quer separador de milhar passa IdiomaDoPrograma.Numero.
    [Fact]
    public void Lacuna_numerica_entra_como_veio() => Assert.Equal("Disco 4149", Texto.De(nameof(Chaves.Teste_Simples), 4149));

    [Fact]
    public void Lacuna_formatada_pelo_idioma_do_programa()
    {
        Assert.Equal("Disco 4.149", Texto.De(nameof(Chaves.Teste_Simples), IdiomaDoPrograma.Numero(4149)));
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Drive 4,149", Texto.De(nameof(Chaves.Teste_Simples), IdiomaDoPrograma.Numero(4149)));
    }

    [Fact]
    public void Lacuna_decimal_usa_a_cultura_do_programa()
    {
        Assert.Equal("Disco 0,5", Texto.De(nameof(Chaves.Teste_Simples), 0.5));
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Drive 0.5", Texto.De(nameof(Chaves.Teste_Simples), 0.5));
    }

    [Fact]
    public void Chave_desconhecida_ou_lacuna_a_menos_nao_lanca_no_Tentar()
    {
        Assert.Null(Texto.Tentar("Nao_Existe", []));
        Assert.Null(Texto.Tentar(nameof(Chaves.Teste_Simples), []));          // falta a lacuna {0}
        Assert.Equal("Disco x", Texto.Tentar(nameof(Chaves.Teste_Simples), ["x", "sobra"]));
    }

    [Fact]
    public void Tentar_resolve_a_inclusao()
        => Assert.Equal("A. Disco x", Texto.Tentar(nameof(Chaves.Teste_ComInclusao), ["x"]));

    [Fact]
    public void De_com_chave_desconhecida_lanca_com_o_nome_da_chave()
    {
        var erro = Assert.Throws<InvalidOperationException>(() => Texto.De("Nao_Existe"));
        Assert.Contains("Nao_Existe", erro.Message);
    }

    [Fact]
    public void DeRecursos_usa_o_catalogo_dado()
    {
        Assert.Equal("Disco 9", Texto.DeRecursos(Chaves.ResourceManager, nameof(Chaves.Teste_Simples), 9));
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("B. Drive 9", Texto.DeRecursos(Chaves.ResourceManager, nameof(Chaves.Teste_ComInclusao), 9));
    }

    [Fact]
    public void Cultura_sem_arquivo_cai_no_portugues_sem_lancar()   // Review Focus 5
        => Assert.Equal("Disco {0}", Chaves.ResourceManager.GetString(nameof(Chaves.Teste_Simples), CultureInfo.GetCultureInfo("fr-FR")));

    [Fact]
    public void TextoCodificado_guarda_lacunas_neutras()
        => Assert.Equal(["4149", "0.5"], TextoCodificado.De("X", 4149L, 0.5).Lacunas);

    [Fact]
    public void TextoCodificado_monta_no_idioma_atual()
    {
        var codificado = TextoCodificado.De(nameof(Chaves.Teste_Simples), 5);
        Assert.Equal("Disco 5", codificado.Montar());
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Drive 5", codificado.Montar());
        Assert.Equal("Drive 5", codificado.TentarMontar());
        Assert.Null(TextoCodificado.De("Nao_Existe").TentarMontar());
    }
}
