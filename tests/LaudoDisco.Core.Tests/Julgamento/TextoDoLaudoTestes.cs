using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests.Julgamento;

public class TextoDoLaudoTestes
{
    static readonly ArquivoDeRegras Regras = ArquivoDeRegras.Padrao();

    static string Laudar(DiscoCapturado d, OrigemDaLeitura o = OrigemDaLeitura.Direta) =>
        Laudar(LeituraDeDisco.De(d, o));

    static string Laudar(LeituraDeDisco leitura) =>
        TextoDoLaudo.Escrever(leitura, new Julgador(Regras).Julgar(leitura), Regras);

    static string[] Linhas(string texto) => texto.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();

    [Fact]
    public void Texto_do_Seagate_500_traz_veredito_grupos_e_prefixos()
    {
        var texto = Laudar(DiscoDeTeste.Seagate500() with { EstadoGeral = EstadoGeralSmart.Bom });
        var linhas = Linhas(texto);
        Assert.Equal("ST500VT000-1DK142 · HD de 2,5\" · 500,1 GB", linhas[0]);
        Assert.Equal("NÃO USAR para guardar dados nem vender", linhas[1]);
        Assert.Equal("", linhas[2]);
        Assert.Equal(
            new[]
            {
                "  Tem defeito?",
                "    NÃO USAR: Erros incorrigíveis registrados: 4.149.",
                "    Ressalva: Tempos esgotados de comando: 50.",
                "  Foi maltratado?",
                "    Ressalva: Maior temperatura já registrada: 64 °C.",
                "    Para saber: Pancadas registradas: 1.",
            },
            linhas[3..]);
        Assert.DoesNotContain("  Quanto já foi usado?", linhas);
    }

    [Fact]
    public void Disco_bom_diz_pode_usar_com_a_ressalva_da_superficie()
    {
        var linhas = Linhas(Laudar(DiscoDeTeste.St2000()));
        Assert.StartsWith("ST2000DM008-2UB102 · HD", linhas[0]);
        Assert.Equal("PODE USAR (superfície não testada)", linhas[1]);
        // O item "para saber" (voos altos, so no Seagate) aparece sem mudar o veredito.
        Assert.Equal(["", "  Foi maltratado?", "    Para saber: Voos altos da cabeça de gravação: 566."], linhas[2..]);
    }

    [Fact]
    public void Leitura_misturada_diz_sem_dados_e_usa_o_prefixo_faltou()
    {
        var linhas = Linhas(Laudar(DiscoDeTeste.Misturado()));
        Assert.Equal("SEM DADOS SUFICIENTES para avaliar", linhas[1]);
        Assert.Contains("  A leitura", linhas);
        Assert.Contains(linhas, l => l.StartsWith("    Faltou: A leitura veio incoerente"));
    }

    [Fact]
    public void Nao_avaliados_aparecem_numa_linha()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Hitachi500Sintetico(), OrigemDaLeitura.Direta) with { Familia = FamiliaDeFabricante.Desconhecida };
        var linha = Assert.Single(Linhas(Laudar(leitura)), l => l.StartsWith("  Não avaliado: "));
        Assert.Contains("Horas ligadas", linha);
        Assert.Contains("; ", linha);
    }

    [Fact]
    public void Cabecalho_de_nvme_e_hd_de_3_5_e_sem_tamanho()
    {
        Assert.Equal("X15 Lite SSD 512GB · SSD NVMe · 512,1 GB", Linhas(Laudar(DiscoDeTeste.X15()))[0]);
        Assert.Equal("Hitachi HDS721050DLE630 · HD de 3,5\" · 500,1 GB", Linhas(Laudar(DiscoDeTeste.Hitachi500Sintetico()))[0]);
        var sem = LeituraDeDisco.De(DiscoDeTeste.St2000(), OrigemDaLeitura.Direta) with { Bytes = 0, Formato = Core.Ata.FormatoFisico.Outro };
        Assert.Equal("ST2000DM008-2UB102 · HD", Linhas(Laudar(sem))[0]);
    }

    [Fact]
    public void Rodape_usa_a_versao_carregada()
    {
        Assert.Equal(
            $"Regras versão {Regras.Versao}. Nenhum programa garante que um disco não vai falhar.",
            TextoDoLaudo.Rodape(Regras));
        Assert.Contains("2026.12.5", TextoDoLaudo.Rodape(Regras));
    }
}
