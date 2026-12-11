namespace LaudoDisco.App.Tests;

public sealed class IconeTestes
{
    private static readonly int[] TamanhosEsperados = [16, 20, 24, 32, 40, 48, 64, 256];

    private static string Ler(string relativo) => File.ReadAllText(Path.Combine(Repositorio.Raiz(), relativo));

    [Fact]
    public void O_ico_tem_todos_os_tamanhos_e_cada_imagem_cabe_no_arquivo()
    {
        var bytes = File.ReadAllBytes(Path.Combine(Repositorio.Aplicativo(), "Assets", "laudodisco.ico"));
        Assert.Equal(0, BitConverter.ToUInt16(bytes, 0));
        Assert.Equal(1, BitConverter.ToUInt16(bytes, 2));
        int quantidade = BitConverter.ToUInt16(bytes, 4);

        var tamanhos = new List<int>();
        for (int i = 0; i < quantidade; i++)
        {
            int entrada = 6 + i * 16;
            int largura = bytes[entrada] == 0 ? 256 : bytes[entrada];
            int altura = bytes[entrada + 1] == 0 ? 256 : bytes[entrada + 1];
            Assert.Equal(largura, altura);
            tamanhos.Add(largura);
            uint comprimento = BitConverter.ToUInt32(bytes, entrada + 8);
            uint posicao = BitConverter.ToUInt32(bytes, entrada + 12);
            Assert.True(comprimento > 0 && posicao + comprimento <= bytes.Length, $"A imagem de {largura} px sai do arquivo.");
        }

        Assert.Equal(TamanhosEsperados, tamanhos.Order());
    }

    [Fact]
    public void O_desenho_de_origem_esta_ao_lado_do_ico_com_as_duas_versoes()
    {
        var desenho = Ler("src/LaudoDisco.App/Assets/IconDrawing.xaml");
        Assert.Contains("x:Key=\"AppIconDrawing\"", desenho);
        Assert.Contains("x:Key=\"AppIconDrawingSmall\"", desenho);
    }

    [Fact]
    public void A_janela_e_a_sonda_usam_o_mesmo_icone()
    {
        Assert.Contains(@"<ApplicationIcon>Assets\laudodisco.ico</ApplicationIcon>", Ler("src/LaudoDisco.App/LaudoDisco.App.csproj"));
        Assert.Contains(@"<ApplicationIcon>..\LaudoDisco.App\Assets\laudodisco.ico</ApplicationIcon>", Ler("src/LaudoDisco.Sonda/LaudoDisco.Sonda.csproj"));
    }
}
