using LaudoDisco.Leitura;

namespace LaudoDisco.Core.Tests;

/// <summary>Em que disco fisico fica uma pasta: a conta que deixa o Salvar recusar o proprio disco analisado.</summary>
public class DiscosDoCaminhoTestes
{
    static byte[] Resposta(params uint[] discos)
    {
        var bytes = new byte[8 + 24 * discos.Length];
        BitConverter.TryWriteBytes(bytes.AsSpan(0, 4), (uint)discos.Length);
        for (var i = 0; i < discos.Length; i++)
            BitConverter.TryWriteBytes(bytes.AsSpan(8 + 24 * i, 4), discos[i]);
        return bytes;
    }

    [Fact]
    public void Le_os_numeros_de_disco_da_resposta_do_Windows_sem_repetir()
    {
        Assert.Equal([2], DiscosDoCaminho.Ler(Resposta(2)));
        Assert.Equal([0, 3], DiscosDoCaminho.Ler(Resposta(3, 0, 3)));
        Assert.Empty(DiscosDoCaminho.Ler(Resposta()));
    }

    [Fact]
    public void Resposta_curta_ou_cortada_nao_inventa_disco()
    {
        Assert.Empty(DiscosDoCaminho.Ler([1, 0, 0]));
        // Diz ter dois trechos e so traz um inteiro: vale o que veio.
        var cortada = Resposta(5, 6).AsSpan(0, 8 + 24 + 10);
        Assert.Equal([5], DiscosDoCaminho.Ler(cortada));
    }

    [Theory]
    [InlineData(@"C:\pasta\leitura.json", 'C')]
    [InlineData(@"e:\leitura.json", 'E')]
    public void Letra_da_unidade_sai_do_caminho_completo(string caminho, char letra) =>
        Assert.Equal(letra, DiscosDoCaminho.LetraDe(caminho));

    [Theory]
    [InlineData(@"\\servidor\pasta\leitura.json")]
    [InlineData("")]
    public void Caminho_sem_letra_nao_tem_disco_conhecido(string caminho)
    {
        Assert.Null(DiscosDoCaminho.LetraDe(caminho));
        Assert.Empty(DiscosDoCaminho.De(caminho));
    }

    [Fact]
    public void A_pasta_do_Windows_fica_em_algum_disco_desta_maquina()
    {
        // Consulta de verdade, sem permissao de administrador: o volume e aberto sem acesso nenhum.
        var discos = DiscosDoCaminho.De(Environment.SystemDirectory);
        Assert.NotEmpty(discos);
        Assert.All(discos, d => Assert.InRange(d, 0, 255));
    }
}
