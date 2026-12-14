using System.Globalization;
using System.Security.Principal;
using System.Text;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Importacao;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Leitura;

// Codigos de saida da sonda:
//   0  tudo certo: todo disco foi lido (e, no "julgar", todo disco julgado saiu "pode usar" ou "usar com ressalvas");
//      no "avaliar", a superficie foi lida por inteiro e sem bloco com erro ou sem resposta, e o disco de depois e o
//      mesmo de antes;
//   1  algum disco nao foi lido; no "julgar", tambem algum disco reprovado ou sem dados, ou nenhum disco para avaliar;
//      no "ler --julgar", tambem algum disco de verdade que ficou sem veredito (nao lido ou falha ao julgar):
//      o veredito em si ("nao usar") nunca muda o codigo do "ler";
//   2  o comando nao pode ser feito: uso errado, arquivo ou pasta com problema, arquivo sem disco, regras ilegiveis;
//      no "avaliar", tambem o disco recusado antes de comecar (sumiu, mudou, nao e disco, leitura incoerente);
//   3  erro inesperado do programa (a tela mostra so o tipo do erro).

namespace LaudoDisco.Sonda;

/// <summary>
/// A sonda: le o SMART de todos os discos, mostra um resumo e grava a captura em JSON. Nunca escreve no disco
/// analisado; so chama o <see cref="LeitorDeDiscos"/> e grava o arquivo na pasta de saida.
/// </summary>
public static class Programa
{
    const int ErroInesperado = 3;
    /// <summary>O texto de uso, no idioma em uso (com os nomes de comando e de opcao desse idioma).</summary>
    static string Uso => MensagemDaSonda.De(nameof(ChavesDaSonda.Uso), Environment.NewLine);
    const string Recuo = "    ";
    const long MaiorArquivoParaJulgar = 20L * 1024 * 1024;
    const string NomeDoPrograma = "sonda";
    static string NaoELeituraDaSonda => MensagemDaSonda.De(nameof(ChavesDaSonda.NaoELeituraDaSonda));
    static string LeituraCorrompida => MensagemDaSonda.De(nameof(ChavesDaSonda.LeituraCorrompida));

    /// <summary>Os comandos que leem o disco (ler, avaliar) pedem administrador com este texto.</summary>
    internal static string PrecisaDeAdministrador => MensagemDaSonda.De(nameof(ChavesDaSonda.PrecisaDeAdministrador));

    public static int Main(string[] args) =>
        Proteger(() =>
        {
            // O idioma guardado ao lado do programa (ou na pasta reserva), senao o do Windows; --idioma vale so na chamada.
            // Sem a pasta en, tudo em portugues.
            IdiomaDoPrograma.Definir(IdiomaDoPrograma.Possivel(PreferenciaDeIdioma.Resolver(null,
                PreferenciaDeIdioma.Ler(AppContext.BaseDirectory, PreferenciaDeIdioma.PastaReservaPadrao),
                CultureInfo.CurrentUICulture), MensagemDaSonda.TemOsTextosIngleses));
            Console.OutputEncoding = Encoding.UTF8;
            return Executar(args, new FabricaDeCanais(), EhAdministrador, Console.Out, TimeProvider.System,
                fontes: new FabricaDeFontes());
        }, Console.Out);

    /// <summary>
    /// Roda a acao; erro inesperado vira uma linha nossa, no idioma em uso, com so o nome do tipo do erro (a mensagem da
    /// excecao vem no idioma do Windows e nunca vai para a tela) e o codigo de saida 3.
    /// </summary>
    public static int Proteger(Func<int> acao, TextWriter saida)
    {
        try
        {
            return acao();
        }
        catch (Exception ex)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.ErroInesperado), ex.GetType().Name));
            return ErroInesperado;
        }
    }

    /// <param name="julgarDisco">
    /// Como um disco e julgado; nulo usa o <see cref="Julgador"/> com as regras do programa. Existe para os testes
    /// provarem que a falha em julgar um disco nao derruba os outros.
    /// </param>
    /// <param name="fontes">De onde o "avaliar" le os blocos do disco; nulo usa a <see cref="FabricaDeFontes"/> do Windows.</param>
    /// <remarks>
    /// <c>--idioma pt|en</c> (ou <c>--lang</c>), em qualquer posicao, vale so para esta chamada; sem ela, vale o idioma
    /// atual. Os comandos e as opcoes aceitam sempre os nomes em portugues e em ingles.
    /// </remarks>
    public static int Executar(
        string[] args, IFabricaDeCanais fabrica, Func<bool> ehAdministrador, TextWriter saida, TimeProvider relogio,
        Func<LeituraDeDisco, Laudo>? julgarDisco = null, IFabricaDeFontes? fontes = null)
    {
        if (!TirarOpcaoDeIdioma(args, out var resto, out var idioma, out var opcaoRuim))
        {
            // A opcao nao foi lida: o uso sai no idioma que ja valia.
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Idioma_Invalido), opcaoRuim, Uso));
            return 2;
        }
        if (idioma is not Idioma escolhido) return ExecutarComando(resto, fabrica, ehAdministrador, saida, relogio, julgarDisco, fontes);
        // O erro inesperado e tratado ainda dentro do escopo, para a linha sair no idioma da opcao (o Proteger do Main
        // ja nao ve excecao nenhuma e nao escreve de novo).
        // Sem a pasta en, "--lang en" tambem sai inteiro em portugues (textos e formatos).
        using (IdiomaDoPrograma.Escopo(IdiomaDoPrograma.Possivel(escolhido, MensagemDaSonda.TemOsTextosIngleses)))
            return Proteger(() => ExecutarComando(resto, fabrica, ehAdministrador, saida, relogio, julgarDisco, fontes), saida);
    }

    /// <summary>
    /// Tira de <paramref name="args"/> toda ocorrencia de --idioma/--lang com o valor (vale a ultima). Falso quando falta
    /// o valor ou ele nao e um idioma conhecido; <paramref name="opcaoRuim"/> diz qual opcao veio errada.
    /// </summary>
    static bool TirarOpcaoDeIdioma(string[] args, out string[] resto, out Idioma? idioma, out string opcaoRuim)
    {
        var sobra = new List<string>(args.Length);
        idioma = null;
        opcaoRuim = "";
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is not ("--idioma" or "--lang"))
            {
                sobra.Add(args[i]);
                continue;
            }
            if (i + 1 >= args.Length || !IdiomaDoPrograma.TentarLer(args[i + 1], out var lido))
            {
                opcaoRuim = args[i];
                resto = [];
                return false;
            }
            idioma = lido;
            i++;
        }
        resto = [.. sobra];
        return true;
    }

    static int ExecutarComando(
        string[] args, IFabricaDeCanais fabrica, Func<bool> ehAdministrador, TextWriter saida, TimeProvider relogio,
        Func<LeituraDeDisco, Laudo>? julgarDisco, IFabricaDeFontes? fontes)
    {
        var comando = args.Length > 0 ? args[0] : "";
        if (comando is "sem-serie" or "strip-serial") return SemSerie(args, saida);
        if (comando is "julgar" or "judge") return Julgar(args, saida, relogio, julgarDisco);
        if (comando is "avaliar" or "check")
            return ComandoAvaliar.Executar(args, fabrica, fontes ?? new FabricaDeFontes(), ehAdministrador, saida, relogio);

        if (!LerArgumentos(args, saida, out var pasta, out var semSerie, out var julgar)) return 2;

        if (!ehAdministrador())
        {
            saida.WriteLine(PrecisaDeAdministrador);
            return 2;
        }

        ArquivoDeCaptura arquivo;
        try
        {
            arquivo = ArquivoDeCaptura.Reservar(pasta, relogio.GetLocalNow());
        }
        catch (Exception ex)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.NaoGravouNaPasta), pasta, ex.GetType().Name));
            return 2;
        }
        Escrever(saida, MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_SeraGravada), arquivo.Caminho));

        Juizo? juiz = null;
        if (julgar)
        {
            try { juiz = Juizo.Criar(julgarDisco); }
            catch (Exception ex)
            {
                Escrever(saida, MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_RegrasIlegiveis), ex.GetType().Name));
            }
        }

        // Depois de cada disco o arquivo e regravado com os discos lidos ate ali: se um disco travar a leitura,
        // o que ja foi lido fica guardado.
        var lidoEm = relogio.GetUtcNow();
        var lidos = new List<DiscoCapturado>();
        Captura captura;
        var avisouDaRegravacao = false;
        var algumSemVeredito = false;   // disco de verdade, nao lido ou que falhou ao julgar (so conta com --julgar)
        try
        {
            captura = new LeitorDeDiscos(fabrica, relogio).LerTudo(NomeDoPrograma,
                aoComecar: w => Escrever(saida, MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_Lendo), w.Indice, NomeDoWindows(w)).TrimEnd() + "..."),
                aoTerminar: d =>
                {
                    Resumir(d, saida);
                    if (juiz is not null && !d.NaoEhDisco)
                    {
                        // Aparelho que nao e disco ja aparece no resumo com o motivo; nao repete.
                        var laudo = juiz.Laudar(d, OrigemDaLeitura.Direta);
                        if (laudo.Julgado || laudo.NaoLido) EscreverBloco(saida, laudo.Texto, Recuo);
                        algumSemVeredito |= laudo.NaoLido || laudo.FalhouAoJulgar;
                    }
                    saida.Flush();
                    lidos.Add(d);
                    var falha = arquivo.Gravar(Captura.Nova(NomeDoPrograma, lidoEm, lidos.ToList()), semSerie);
                    if (falha is not null && !avisouDaRegravacao)
                    {
                        avisouDaRegravacao = true;
                        Escrever(saida, MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_AvisoDaRegravacao), falha.GetType().Name));
                    }
                });
        }
        catch (Exception ex)
        {
            arquivo.DescartarSeVazio();
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.NaoListouOsDiscos), ex.GetType().Name));
            return 1;
        }

        if (captura.Discos.Count == 0)
        {
            arquivo.DescartarSeVazio();
            var codigos = fabrica is FabricaDeCanais f ? f.CodigosDeErroAoListar : [];
            saida.WriteLine(codigos.Count switch
            {
                0 => MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_NenhumDisco)),
                1 => MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_NenhumDiscoComUmCodigo), codigos[0]),
                _ => MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_NenhumDiscoComCodigos), string.Join(", ", codigos)),
            });
            return 1;
        }

        var erro = arquivo.Gravar(captura, semSerie);
        if (erro is not null)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.NaoGravouNaPasta), pasta, erro.GetType().Name));
            return 2;
        }

        if (juiz is not null && juiz.JulgouAlgum)
        {
            saida.WriteLine();
            saida.WriteLine(TextoDoLaudo.Rodape(juiz.Regras));
        }
        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Ler_Gravada), arquivo.Caminho));
        // Sem as regras carregadas, todo disco de verdade fica sem veredito.
        var semVeredito = algumSemVeredito || (julgar && juiz is null && captura.Discos.Any(d => !d.NaoEhDisco));
        return !semVeredito && captura.Discos.All(d => TemIdentidade(d) || d.NaoEhDisco) ? 0 : 1;
    }

    static void Escrever(TextWriter saida, string linha)
    {
        saida.WriteLine(linha);
        saida.Flush();
    }

    /// <summary>sonda sem-serie &lt;entrada.json&gt; &lt;saida.json&gt;: copia uma leitura trocando as series. Nao exige administrador.</summary>
    static int SemSerie(string[] args, TextWriter saida)
    {
        if (args.Length != 3)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Uso_SemSerie)));
            return 2;
        }
        var entrada = args[1];
        var destino = args[2];
        if (EhDispositivo(entrada))
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.EntradaQueEDispositivo)));
            return 2;
        }
        if (EhDispositivo(destino))
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.SemSerie_SaidaQueEDispositivo)));
            return 2;
        }
        if (File.Exists(destino) || Directory.Exists(destino))
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.SemSerie_JaExiste), destino));
            return 2;
        }

        Captura lida;
        try
        {
            lida = Captura.DeJson(File.ReadAllText(entrada));
        }
        catch (FormatException ex)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.SemSerie_ConfiraOArquivo), ex.Message));   // mensagem nossa
            return 2;
        }
        catch (System.Text.Json.JsonException)
        {
            saida.WriteLine(NaoELeituraDaSonda);
            return 2;
        }
        catch (Exception ex)
        {
            saida.WriteLine(FalhaDeArquivo(ex));
            return 2;
        }

        Captura limpa;
        try
        {
            limpa = lida.SemSeries();
        }
        catch (Exception)
        {
            // Bloco que a leitura aceitou mas a limpeza nao entende: o texto da excecao pode vir em ingles.
            saida.WriteLine(LeituraCorrompida);
            return 2;
        }

        try
        {
            GravarNovo(destino, limpa.ParaJson());
        }
        catch (Exception ex)
        {
            saida.WriteLine(FalhaDeArquivo(ex));
            return 2;
        }
        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.SemSerie_Gravada), destino));
        return 0;
    }

    /// <summary>
    /// Cria o arquivo (falha se ja existir) e grava o texto; se a gravacao falhar depois de o arquivo ser criado,
    /// apaga o arquivo parcial e repete o erro. Nunca apaga um arquivo que ja existia.
    /// </summary>
    public static void GravarNovo(string destino, string texto)
    {
        var fluxo = new FileStream(destino, FileMode.CreateNew, FileAccess.Write);   // se falhar aqui, nada foi criado
        try
        {
            using (fluxo)
            using (var escritor = new StreamWriter(fluxo, new UTF8Encoding(false, throwOnInvalidBytes: true)))
                escritor.Write(texto);
        }
        catch
        {
            try { File.Delete(destino); } catch (Exception) { /* o erro original e o que importa */ }
            throw;
        }
    }

    /// <summary>
    /// sonda julgar &lt;arquivo&gt;: mostra o veredito de cada disco de uma leitura da sonda ou de um relatorio do
    /// CrystalDiskInfo. Nao exige administrador, nao le disco nenhum e nao grava nada.
    /// </summary>
    static int Julgar(string[] args, TextWriter saida, TimeProvider relogio, Func<LeituraDeDisco, Laudo>? julgarDisco)
    {
        if (args.Length != 2)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Uso_Julgar)));
            return 2;
        }
        var caminho = args[1];
        if (EhDispositivo(caminho))
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.EntradaQueEDispositivo)));
            return 2;
        }
        if (!File.Exists(caminho))
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_NaoEncontrei), caminho));
            return 2;
        }

        string texto;
        try
        {
            if (new FileInfo(caminho).Length > MaiorArquivoParaJulgar)
            {
                saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_GrandeDemais)));
                return 2;
            }
            texto = File.ReadAllText(caminho);
        }
        catch (Exception ex)
        {
            saida.WriteLine(FalhaDeArquivo(ex));
            return 2;
        }

        Captura? captura = null;
        string instrucao = RelatorioCrystalDiskInfo.MensagemNaoEhRelatorio;
        try
        {
            captura = RelatorioCrystalDiskInfo.Parece(texto) ? RelatorioCrystalDiskInfo.Ler(texto) : Captura.DeJson(texto);
        }
        catch (FormatException ex)
        {
            instrucao = ex.Message;   // mensagem nossa
        }
        catch (Exception) when (texto.TrimStart().StartsWith('{'))
        {
            // Parece JSON da sonda, mas nao le: arquivo cortado ou estragado. Ensinar a exportar o relatorio nao ajuda.
            instrucao = LeituraCorrompida;
        }
        catch (Exception)
        {
            // Nao e JSON nem relatorio: a instrucao padrao ensina a exportar o relatorio.
        }
        if (captura?.Discos is null)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_NaoConseguiLer), caminho, instrucao));
            return 2;
        }
        // Relatorio do CrystalDiskInfo, ou a conversao dele gravada como leitura: a regra e a da Captura, a mesma da janela.
        var origem = captura.Origem;
        if (captura.Discos.Count == 0)
        {
            saida.WriteLine(origem == OrigemDaLeitura.RelatorioImportado
                ? MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_RelatorioSemDisco))
                : MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_LeituraSemDisco)));
            return 2;
        }

        Juizo juiz;
        try { juiz = Juizo.Criar(julgarDisco); }
        catch (Exception ex)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_RegrasIlegiveis), ex.GetType().Name));
            return 2;
        }

        var blocos = new List<string>();
        var tudoCerto = true;
        foreach (var disco in captura.Discos)
        {
            var resultado = juiz.Laudar(disco, origem);
            blocos.Add(resultado.Texto);
            if (resultado.Julgado) tudoCerto &= resultado.Aceitavel;
            if (resultado.NaoLido) tudoCerto = false;
        }

        saida.WriteLine(CabecalhoDaLeitura(captura, relogio));
        saida.WriteLine();
        EscreverBloco(saida, string.Join("\n\n", blocos), "");
        if (!juiz.JulgouAlgum)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_NenhumDiscoParaAvaliar)));
            return 1;
        }
        saida.WriteLine();
        saida.WriteLine(TextoDoLaudo.Rodape(juiz.Regras));
        return tudoCerto ? 0 : 1;
    }

    /// <summary>
    /// "Leitura de dd/MM/aaaa HH:mm · programa", na hora local; "Leitura sem data · programa" quando a leitura nao tem
    /// data (ou ela nao cabe no calendario depois de passar para a hora local).
    /// </summary>
    static string CabecalhoDaLeitura(Captura captura, TimeProvider relogio)
    {
        var programa = string.IsNullOrWhiteSpace(captura.Programa) ? "" : " · " + captura.Programa;
        var semData = MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_LeituraSemData), programa);
        if (captura.LidoEm == DateTimeOffset.MinValue) return semData;
        try
        {
            var local = TimeZoneInfo.ConvertTime(captura.LidoEm, relogio.LocalTimeZone);
            return MensagemDaSonda.De(nameof(ChavesDaSonda.Julgar_LeituraDe), IdiomaDoPrograma.DataEHora(local), programa);
        }
        catch (ArgumentOutOfRangeException)
        {
            return semData;
        }
    }

    /// <summary>Escreve o texto linha a linha (o fim de linha e o do escritor), com o recuo nas linhas que nao sao vazias.</summary>
    static void EscreverBloco(TextWriter saida, string texto, string recuo)
    {
        foreach (var linha in texto.Split('\n'))
            saida.WriteLine(linha.Length == 0 ? "" : recuo + linha);
    }

    /// <summary>
    /// O que saiu de julgar um disco: o texto, se o disco chegou a ser julgado e deu "pode usar" ou "com ressalvas",
    /// e se e um disco que nao foi lido (sem identidade ATA nem saude NVMe), que fica sem veredito e conta como falha.
    /// </summary>
    sealed record Resultado(string Texto, bool Julgado, bool Aceitavel, bool NaoLido = false, bool FalhouAoJulgar = false);

    /// <summary>
    /// As regras carregadas e o jeito de julgar; guarda se algum disco chegou a ser julgado (para o rodape). O disco que
    /// traz uma avaliacao completa gravada e julgado com ela (autoteste, superficie, antes e depois), como na janela e
    /// no "avaliar".
    /// </summary>
    sealed class Juizo
    {
        readonly Func<LeituraDeDisco, ResultadoDaAvaliacao?, Laudo> _julgar;

        Juizo(ArquivoDeRegras regras, Func<LeituraDeDisco, ResultadoDaAvaliacao?, Laudo> julgar)
        {
            Regras = regras;
            _julgar = julgar;
        }

        public ArquivoDeRegras Regras { get; }

        public bool JulgouAlgum { get; private set; }

        public static Juizo Criar(Func<LeituraDeDisco, Laudo>? julgarDisco)
        {
            var regras = ArquivoDeRegras.Padrao();
            var julgador = new Julgador(regras);
            return new Juizo(regras, julgarDisco is null ? julgador.Julgar : (leitura, _) => julgarDisco(leitura));
        }

        /// <summary>Nunca lanca: falha em julgar um disco vira uma linha de aviso para ele e os outros seguem.</summary>
        public Resultado Laudar(DiscoCapturado disco, OrigemDaLeitura origem)
        {
            LeituraDeDisco leitura;
            try { leitura = LeituraDeDisco.De(disco, origem); }
            catch (Exception ex) { return Falha(NomeSeguro(disco), ex); }

            if (leitura.NaoEhDisco)
            {
                var motivo = leitura.MotivosDeIncoerencia.FirstOrDefault() ?? ClassificadorDeAparelho.MotivoSemIdentidade;
                return new Resultado($"{leitura.Modelo} · {motivo}", Julgado: false, Aceitavel: false);
            }
            if (!FoiLido(disco, leitura))
            {
                return new Resultado(
                    MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_NaoLido), NomeSeguro(disco), MotivoDeNaoLido(disco, leitura, origem)),
                    Julgado: false, Aceitavel: false, NaoLido: true);
            }
            try
            {
                var laudo = _julgar(leitura, disco.Avaliacao);
                JulgouAlgum = true;
                return new Resultado(
                    TextoDoLaudo.Escrever(leitura, laudo, Regras), Julgado: true,
                    Aceitavel: laudo.Veredito is Veredito.PodeUsar or Veredito.UsarComRessalvas);
            }
            catch (Exception ex)
            {
                JulgouAlgum = true;
                return Falha(leitura.Modelo, ex);
            }
        }

        static Resultado Falha(string modelo, Exception ex) =>
            new(modelo + "\n" + MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_FalhaAoJulgar), ex.GetType().Name),
                Julgado: true, Aceitavel: false, FalhouAoJulgar: true);

        /// <summary>
        /// Por que o disco ficou sem veredito: identidade que veio ilegivel, ou o ultimo erro registrado, ou "sem
        /// resposta". De um relatorio, o texto nao cita grade nenhuma e manda pedir o relatorio de novo.
        /// </summary>
        static string MotivoDeNaoLido(DiscoCapturado disco, LeituraDeDisco leitura, OrigemDaLeitura origem)
        {
            var ilegivel = leitura.Tipo != TipoDeDisco.Nvme && disco.Identify is not null;
            if (origem == OrigemDaLeitura.RelatorioImportado)
            {
                var motivo = ilegivel ? MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_IdentificacaoIlegivel))
                    : leitura.Tipo == TipoDeDisco.Nvme ? MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_RelatorioSemSaude))
                    : MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_RelatorioSemIdentificacao));
                return $"{motivo}. {Julgador.PecaDeNovo}";
            }
            if (ilegivel) return MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_IdentificacaoIlegivel));
            return disco.Erros is { Count: > 0 } erros && erros[^1] is { } ultimo && !string.IsNullOrWhiteSpace(ultimo.Mensagem)
                ? ultimo.MensagemNoIdioma()
                : MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_SemResposta));
        }

        /// <summary>Ha o que julgar: identidade ATA legivel ou, no NVMe, o registro de saude.</summary>
        static bool FoiLido(DiscoCapturado disco, LeituraDeDisco leitura) =>
            leitura.Tipo == TipoDeDisco.Nvme
                ? leitura.Saude is not null
                : disco.Identify is not null && Tentar(() => IdentidadeAta.Ler(Convert.FromHexString(disco.Identify))) is not null;

        /// <summary>Nome do Windows sem lancar, mesmo com o descritor faltando (usado dentro do tratamento de falha).</summary>
        static string NomeSeguro(DiscoCapturado? disco) =>
            disco?.Windows is { } w && NomeDoWindows(w) is { Length: > 0 } nome ? nome : MensagemDaSonda.De(nameof(ChavesDaSonda.Laudo_DiscoSemNome));
    }

    static bool EhAdministrador()
    {
        using var identidade = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identidade).IsInRole(WindowsBuiltInRole.Administrator);
    }

    static bool LerArgumentos(string[] args, TextWriter saida, out string pasta, out bool semSerie, out bool julgar)
    {
        pasta = PastaDasCapturas();
        semSerie = false;
        julgar = false;
        var lerJaVeio = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "ler" or "read" when !lerJaVeio:
                    lerJaVeio = true;
                    break;
                case "--sem-serie" or "--no-serial":
                    semSerie = true;
                    break;
                case "--julgar" or "--judge":
                    julgar = true;
                    break;
                case "--saida" or "--output":
                    if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.FaltouAPasta), args[i], Uso));
                        return false;
                    }
                    pasta = args[++i];
                    if (EhDispositivo(pasta))
                    {
                        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.PastaQueEDispositivo)));
                        return false;
                    }
                    break;
                default:
                    saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.OpcaoDesconhecida), args[i], Uso));
                    return false;
            }
        }
        return true;
    }

    /// <summary>Onde o "ler" e o "avaliar" gravam a captura quando --saida nao e dado: Documentos\LaudoDisco\capturas.</summary>
    internal static string PastaDasCapturas() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LaudoDisco", "capturas");

    /// <summary>Caminho de dispositivo do Windows (\\.\, \\?\, \??\ ou GLOBALROOT, com barra normal ou invertida).</summary>
    internal static bool EhDispositivo(string caminho)
    {
        var c = caminho.Replace('/', '\\');
        return c.StartsWith(@"\\.\", StringComparison.Ordinal)
            || c.StartsWith(@"\\?\", StringComparison.Ordinal)
            || c.StartsWith(@"\??\", StringComparison.Ordinal)
            || c.Contains("GLOBALROOT", StringComparison.OrdinalIgnoreCase);
    }

    static bool TemIdentidade(DiscoCapturado d) => d.Identify is not null || d.NvmeIdentify is not null;

    static void Resumir(DiscoCapturado disco, TextWriter saida)
    {
        var w = disco.Windows;
        var inicio = $"[{w.Indice}] {Rotulo(w.Barramento),-4}";
        var errosJaMostrados = 0;

        if (disco.NaoEhDisco)
        {
            // Pendrive, cartao ou adaptador sem disco: o motivo ja explica; os erros dos canais ficam so no arquivo.
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_NaoEhDisco), inicio, NomeDoWindows(w),
                disco.Coerencia.MotivosNoIdioma().FirstOrDefault()).TrimEnd());
            return;
        }

        if (disco.Identify is not null)
        {
            var identidade = Tentar(() => IdentidadeAta.Ler(Convert.FromHexString(disco.Identify)));
            var quantos = disco.SmartValores is null
                ? null
                : Tentar<int?>(() => BlocoSmart.LerValores(Convert.FromHexString(disco.SmartValores)).Count);
            var itens = disco.SmartValores is null ? MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_SemAtributos))
                : quantos is not int n ? MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_AtributosIlegiveis))
                : n == 1 ? MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_UmItem), n)
                : MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_Itens), n);
            var coerente = disco.Coerencia.Coerente
                ? MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_Coerente))
                : MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_Incoerente));
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_Ata), inicio, disco.Canal,
                identidade?.Modelo ?? NomeDoWindows(w), Tamanho(w.Bytes, identidade is null ? 0 : identidade.Setores * 512), itens,
                Estado(disco.EstadoGeral), coerente));
            if (!disco.Coerencia.Coerente)
                foreach (var motivo in disco.Coerencia.MotivosNoIdioma()) saida.WriteLine(Recuo + motivo);
        }
        else if (disco.NvmeIdentify is not null)
        {
            var identidade = Tentar(() => IdentidadeNvme.Ler(Convert.FromHexString(disco.NvmeIdentify)));
            var saude = disco.NvmeSaude is null
                ? null
                : Tentar(() => SaudeNvme.Ler(Convert.FromHexString(disco.NvmeSaude)));
            var situacao = saude is null
                ? MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_SemDadosDeSaude))
                : MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_VidaUsada), saude.VidaUsadaPercentual, saude.TemperaturaCelsius);
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_Nvme), inicio, disco.Canal,
                identidade?.Modelo ?? NomeDoWindows(w), Tamanho(w.Bytes, 0), situacao));
        }
        else
        {
            var ultimo = disco.Erros.Count > 0
                ? Linha(disco.Erros[^1])
                : MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_NaoRespondeu), ConselhoDeCabo.ConfiraOCabo);
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Resumo_NaoLido), inicio, NomeDoWindows(w), ultimo));
            errosJaMostrados = disco.Erros.Count > 0 ? 1 : 0;   // o ultimo ja esta na linha
        }

        foreach (var erro in disco.Erros.Take(disco.Erros.Count - errosJaMostrados))
            saida.WriteLine(Recuo + Linha(erro));
    }

    /// <summary>Erro na tela: o canal (quando houver) antes da mensagem; o detalhe fica so no arquivo.</summary>
    static string Linha(ErroRegistrado erro) =>
        erro.Canal is null ? erro.MensagemNoIdioma() : $"{erro.Canal}: {erro.MensagemNoIdioma()}";

    static string Rotulo(Barramento b) => b switch
    {
        Barramento.Sata => "SATA",
        Barramento.Usb => "USB",
        Barramento.Nvme => "NVMe",
        _ => MensagemDaSonda.De(nameof(ChavesDaSonda.Barramento_Outro)),
    };

    static string Estado(EstadoGeralSmart estado) => estado switch
    {
        EstadoGeralSmart.Bom => MensagemDaSonda.De(nameof(ChavesDaSonda.Estado_Bom)),
        EstadoGeralSmart.VaiFalhar => MensagemDaSonda.De(nameof(ChavesDaSonda.Estado_VaiFalhar)),
        _ => MensagemDaSonda.De(nameof(ChavesDaSonda.Estado_Desconhecido)),
    };

    static string NomeDoWindows(DescritorWindows w) => $"{w.Fabricante} {w.Produto}".Trim();

    /// <summary>"  160,0 GB" / "  160.0 GB" (GB decimal, uma casa, no idioma em uso); vazio sem capacidade informada.</summary>
    static string Tamanho(ulong bytesDoWindows, ulong bytesDoDisco)
    {
        var bytes = bytesDoWindows > 0 ? bytesDoWindows : bytesDoDisco;
        return bytes == 0 ? "" : "  " + (bytes / 1_000_000_000.0).ToString("0.0", IdiomaDoPrograma.Cultura) + " GB";
    }

    static T? Tentar<T>(Func<T> leitura)
    {
        try { return leitura(); }
        catch { return default; }
    }

    /// <summary>
    /// Falha ao ler ou gravar um arquivo: texto fixo nosso e so o nome do tipo do erro (a mensagem da excecao vem no
    /// idioma do Windows e nunca vai para a tela).
    /// </summary>
    static string FalhaDeArquivo(Exception ex) => MensagemDaSonda.De(nameof(ChavesDaSonda.FalhaDeArquivo), ex.GetType().Name);
}
