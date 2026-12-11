using System.Globalization;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Julgamento;

/// <summary>
/// Aplica as regras a uma leitura e devolve o laudo: o veredito e os motivos. Os limites e titulos vem do arquivo de
/// regras; aqui fica so o "quando cada regra olha o que". Falta de dado nunca vira "pode usar". Os motivos vem do
/// catalogo de textos, no idioma do programa, com os numeros no formato desse idioma.
/// </summary>
public sealed class Julgador(ArquivoDeRegras regras)
{
    static readonly Nivel[] OrdemDosNiveis = [Nivel.NaoUsar, Nivel.SemDados, Nivel.Ressalva, Nivel.Informativo];

    /// <summary>Regras de contador (regra 5) e o item que cada uma le.</summary>
    static readonly (string Regra, byte Codigo)[] Contadores =
    [
        ("realocados", 0x05), ("pendentes", 0xC5), ("incorrigiveis", 0xC6), ("erros-incorrigiveis-registrados", 0xBB),
        ("tempo-esgotado-de-comando", 0xBC), ("erro-ponta-a-ponta", 0xB8), ("tentativas-de-partida", 0x0A),
    ];

    /// <summary>Bits do aviso critico do NVMe que valem "nao usar", com o motivo de cada um (bit 1 e temperatura).</summary>
    static readonly (int Bit, string Chave)[] AvisosCriticos =
    [
        (0, nameof(Chaves.Julgador_AvisoCriticoReserva)),
        (2, nameof(Chaves.Julgador_AvisoCriticoConfiabilidade)),
        (3, nameof(Chaves.Julgador_AvisoCriticoSomenteLeitura)),
        (4, nameof(Chaves.Julgador_AvisoCriticoProtecaoNaQueda)),
    ];

    /// <summary>Como pedir o relatorio do CrystalDiskInfo de novo.</summary>
    public static string PecaDeNovo => Texto.De(nameof(Chaves.Julgador_PecaDeNovo));

    /// <summary>Bits 5 a 7 do aviso critico do NVMe: reservados no padrao 1.4, este programa nao sabe o que dizem.</summary>
    const byte BitsDesconhecidos = 0xE0;

    /// <summary>Regras de "antes e depois" que sao defeito do disco; o CRC que sobe e regra de trato, a parte.</summary>
    static readonly string[] VariacoesDeDefeito =
        ["realocados", "pendentes", "incorrigiveis", "erros-incorrigiveis-registrados", AntesEDepois.ErrosDeMidiaNvme];

    const string VariacaoDeCabo = "erros-de-cabo";

    /// <summary>O que fazer quando o disco para de responder: a causa pode nao ser ele.</summary>
    static string ConselhoDeQuemParou => Texto.De(nameof(Chaves.Julgador_ConselhoDeQuemParou));

    /// <summary>
    /// O que fica sem avaliar quando o disco nao responde a leitura de depois. Nao e regra do arquivo (nao tem limite
    /// nem veredito proprio): so entra na lista do que nao foi avaliado.
    /// </summary>
    public static string ComparacaoAntesEDepois => Texto.De(nameof(Chaves.Julgador_ComparacaoAntesEDepois));

    /// <summary>
    /// Julga a leitura e, quando houver, o resultado da avaliacao completa (para a avaliacao, <paramref name="leitura"/>
    /// e a leitura de depois, ou a de antes quando o disco nao respondeu a de depois). Sem avaliacao o laudo e o de
    /// sempre. Leitura incoerente ou disco trocado durante a avaliacao saem sem veredito, e nada da avaliacao e julgado
    /// nem conta como superficie testada. Sem a leitura de depois, o que a superficie e o autoteste acharam vale, o
    /// disco que parou de responder da a ressalva, a superficie nao conta como testada e a comparacao antes e depois fica
    /// sem avaliar. Lanca
    /// <see cref="ArgumentException"/> para aparelho que nao e disco (quem chama filtra antes).
    /// </summary>
    public Laudo Julgar(LeituraDeDisco leitura, ResultadoDaAvaliacao? avaliacao = null)
    {
        if (leitura.NaoEhDisco) throw new ArgumentException("Este aparelho não é um disco.");

        var apuracao = new Apuracao(regras);
        if (!leitura.Coerente)
        {
            // Dados misturados nao sao julgados.
            apuracao.Achar("leitura-incoerente", Nivel.SemDados,
                Texto.De(nameof(Chaves.Julgador_LeituraIncoerente), string.Join(" ", leitura.MotivosDeIncoerencia)));
            return apuracao.Laudo(superficie: null);
        }

        if (avaliacao is { DiscoTrocado: true })
        {
            // A leitura de depois e de outro disco: nem ela nem o teste sao julgados.
            apuracao.Achar("leitura-incoerente", Nivel.SemDados, Texto.De(nameof(Chaves.Julgador_DiscoTrocado)));
            return apuracao.Laudo(superficie: null);
        }

        if (leitura.Tipo == TipoDeDisco.Nvme) JulgarNvme(apuracao, leitura.Saude);
        else JulgarAta(apuracao, leitura);
        if (avaliacao is not null) JulgarAvaliacao(apuracao, avaliacao);

        // Sem a leitura de depois falta a comparacao que completa a avaliacao: a superficie nao conta como testada.
        return apuracao.Laudo(avaliacao?.Superficie, comparacaoFeita: avaliacao?.SemLeituraDeDepois != true);
    }

    /// <summary>
    /// Regras do teste de superficie, do autoteste e do antes e depois. Os limites vem do arquivo de regras; superficie
    /// incompleta (cancelada, parada ou com trecho pulado) nao rebaixa por si: so deixa de contar como testada.
    /// </summary>
    static void JulgarAvaliacao(Apuracao j, ResultadoDaAvaliacao a)
    {
        if (a.Superficie is { } s)
        {
            j.Contador("superficie-sem-leitura", (long)s.BlocosComErro + s.BlocosSemResposta);
            j.ContadorQueInformaAbaixoDaRessalva("superficie-lenta", s.BlocosLentos);
        }

        // O disco que parou no meio do teste, ou que nao respondeu a leitura de depois: uma ressalva so, com o que fazer.
        if (a.Superficie is { Fim: FimDaSuperficie.DiscoParouDeResponder } parou)
            j.PorLimite("parou-de-responder", 1,
                Texto.De(nameof(Chaves.Julgador_ParouNaSuperficie), parou.PercentualLido) + " " + ConselhoDeQuemParou);
        else if (a.SemLeituraDeDepois)
            j.PorLimite("parou-de-responder", 1,
                (a.Superficie is { } lida
                    ? Texto.De(nameof(Chaves.Julgador_ParouAntesDaLeituraFinalComSuperficie), lida.PercentualLido)
                    : Texto.De(nameof(Chaves.Julgador_ParouAntesDaLeituraFinal)))
                + " " + ConselhoDeQuemParou);
        if (a.SemLeituraDeDepois) j.NaoAvaliadoSemRegra(ComparacaoAntesEDepois);

        var defeitos = a.Variacoes.Where(v => VariacoesDeDefeito.Contains(v.Chave)).ToList();
        if (defeitos.Count > 0)
            j.PorLimite("piorou-durante-o-teste", defeitos.Count,
                Texto.De(nameof(Chaves.Julgador_DefeitosQueAumentaram), string.Join("; ", defeitos.Select(v =>
                    Texto.De(nameof(Chaves.Julgador_VariacaoDeItem), j.TituloNoMeioDaFrase(v.Chave), Numero(v.Antes), Numero(v.Depois))))));

        if (a.Variacoes.FirstOrDefault(v => v.Chave == VariacaoDeCabo) is { } cabo)
            j.PorLimite("erros-de-cabo-subindo", 1,
                Texto.De(nameof(Chaves.Julgador_ErrosDeCaboSubindo), Numero(cabo.Antes), Numero(cabo.Depois)));

        switch (a.Autoteste)
        {
            case ResultadoDoAutoteste.Passou:
                break;
            case ResultadoDoAutoteste.Falhou:
                j.PorLimite("autoteste", 1, Texto.De(nameof(Chaves.Julgador_AutotesteFalhou)));
                break;
            default:
                // Pulado, sem suporte, interrompido ou sem resultado confirmado: fica sem avaliar e nao rebaixa.
                j.NaoAvaliado("autoteste");
                break;
        }
    }

    static void JulgarAta(Apuracao j, LeituraDeDisco l)
    {
        // Regra 3: dados minimos. No relatorio importado, bloco que falta e falta do relatorio, nao do disco: o texto
        // diz isso e ensina a pedir o relatorio de novo.
        var relatorio = l.Origem == OrigemDaLeitura.RelatorioImportado;
        if (relatorio && l.Itens.Count == 0)
        {
            j.Achar("dados-minimos", Nivel.SemDados, Texto.De(nameof(Chaves.Julgador_RelatorioSemValores)));
        }
        else
        {
            if (l.Item(0x05) is null) j.Achar("dados-minimos", Nivel.SemDados, Texto.De(nameof(Chaves.Julgador_SemRealocados)));
            if (l.Item(0xC5) is null) j.Achar("dados-minimos", Nivel.SemDados, Texto.De(nameof(Chaves.Julgador_SemPendentes)));
        }
        if (!l.LimitesLidos)
            j.Achar("dados-minimos", Nivel.SemDados,
                Texto.De(relatorio ? nameof(Chaves.Julgador_RelatorioSemLimites) : nameof(Chaves.Julgador_SemLimites)));
        if (l.EstadoGeral == EstadoGeralSmart.Desconhecido)
        {
            if (l.Origem == OrigemDaLeitura.RelatorioImportado)
                j.Achar("dados-minimos", Nivel.Ressalva, Texto.De(nameof(Chaves.Julgador_RelatorioSemAutodiagnostico)));
            else
                j.Achar("dados-minimos", Nivel.SemDados, Texto.De(nameof(Chaves.Julgador_SemAutodiagnosticoPorEsteCaminho)));
        }

        // Regra 4: autodiagnostico geral.
        if (l.EstadoGeral == EstadoGeralSmart.VaiFalhar)
            j.PorLimite("autodiagnostico-geral", 1, Texto.De(nameof(Chaves.Julgador_VaiFalhar)));

        // Regra 5: contadores. Item ausente nao gera nada aqui (a falta de 05 e C5 e da regra 3).
        foreach (var (regra, codigo) in Contadores)
        {
            if (l.Item(codigo) is null) continue;
            var valor = TabelaDeFabricantes.Contagem(l, codigo);
            if (valor is null) j.NaoAvaliado(regra);
            else j.Contador(regra, valor.Value);
        }

        // Regra 6: limites do fabricante, para todo item da leitura.
        foreach (var item in l.Itens) JulgarLimite(j, item);

        // Regras 7 e 8: uso.
        if (l.Tipo == TipoDeDisco.Hd)
        {
            var estacionamento = l.Formato == FormatoFisico.Polegadas25 ? "estacionamento-2-5" : "estacionamento-3-5";
            if (TabelaDeFabricantes.Contagem(l, 0xC1) is { } ciclos) j.Contador(estacionamento, ciclos);
            Medida(j, l, "horas-ligadas", 0x09, TabelaDeFabricantes.HorasLigadas(l));
        }
        else
        {
            j.PorLimite("desgaste-nao-avaliado", 1, Texto.De(nameof(Chaves.Julgador_DesgasteNaoMedido)));
        }

        // Regra 9: trato.
        Medida(j, l, "temperatura-maxima", 0xC2, TabelaDeFabricantes.TemperaturaMaxima(l), " °C");
        if (l.Tipo == TipoDeDisco.Hd)
            Medida(j, l, "temperatura-atual", 0xC2, TabelaDeFabricantes.TemperaturaAtual(l), " °C");
        if (TabelaDeFabricantes.Contagem(l, 0xC7) is { } crc)
            j.PorLimite("erros-de-cabo", crc, Texto.De(nameof(Chaves.Julgador_ErrosDeCabo), Numero(crc)));
        if (TabelaDeFabricantes.Contagem(l, 0xBF) is { } pancadas) j.Contador("pancadas", pancadas);
        if (TabelaDeFabricantes.Contagem(l, 0xFE) is { } quedas) j.Contador("quedas", quedas);
        // So no Seagate, onde o item foi visto nos discos de teste; nas outras marcas o formato nao e conhecido.
        if (l.Familia == FamiliaDeFabricante.Seagate && TabelaDeFabricantes.Contagem(l, 0xBD) is { } voos)
            j.Contador("voos-altos", voos);
    }

    /// <summary>Valor lido pela tabela de fabricantes: nulo com o item presente vira "nao avaliado".</summary>
    static void Medida(Apuracao j, LeituraDeDisco l, string regra, byte codigo, long? valor, string unidade = "")
    {
        if (valor is { } v) j.Contador(regra, v, unidade);
        else if (l.Item(codigo) is not null) j.NaoAvaliado(regra);
    }

    /// <summary>
    /// Regra 6, limites do fabricante, item a item. A regra tem por principio nao condenar disco saudavel por valor que
    /// nao e medida, entao:
    /// <list type="bullet">
    /// <item>Limite 0 (o fabricante nao da piso) e limite 254 ou 255 (nenhum valor normalizado normal passa disso, entao
    /// nao e piso de verdade) deixam o item fora das duas regras de limite.</item>
    /// <item>Valor ATUAL 0, 253, 254 ou 255 ("nao e medida": ainda nao medido ou campo sem sentido) tambem deixa o item
    /// fora das DUAS regras de limite.</item>
    /// <item>Valor PIOR nesses mesmos valores pula so a conferencia "ja esteve abaixo do limite" (limite-no-passado); o
    /// "atual no limite" continua valendo.</item>
    /// <item>Itens de temperatura (lista do arquivo de regras) saem de limite-no-passado: o episodio de calor e assunto
    /// da regra temperatura-maxima (um evento, um motivo). "Atual no limite" neles e calor na hora da leitura, que passa:
    /// da ressalva pela regra limite-do-fabricante-temperatura, com o pedido de ler de novo com o disco frio, e nao o
    /// "nao usar" dos outros itens essenciais (decisao de 10/12/2026).</item>
    /// </list>
    /// </summary>
    static void JulgarLimite(Apuracao j, ItemSmart item)
    {
        if (item.Limite is not { } limite || limite is 0 or 254 or 255 || Especial(item.Atual)) return;
        var codigo = item.Codigo.ToString("X2", CultureInfo.InvariantCulture);
        if (item.Atual <= limite && j.ForaDoLimiteNoPassado(item.Codigo))
        {
            j.PorLimite("limite-do-fabricante-temperatura", 1,
                Texto.De(nameof(Chaves.Julgador_TemperaturaNoLimite), codigo, item.Atual, limite));
        }
        else if (item.Atual <= limite)
        {
            j.PorLimite(item.PreFalha ? "limite-do-fabricante-prefalha" : "limite-do-fabricante-desgaste", 1,
                Texto.De(nameof(Chaves.Julgador_ItemNoLimite), codigo, item.Atual, limite));
        }
        else if (!Especial(item.Pior) && item.Pior <= limite && !j.ForaDoLimiteNoPassado(item.Codigo))
        {
            j.PorLimite("limite-no-passado", 1,
                Texto.De(nameof(Chaves.Julgador_ItemJaEsteveNoLimite), codigo, item.Pior, limite));
        }
    }

    /// <summary>Valores normalizados que nao sao medida: 0, 253 ("ainda nao medido"), 254 e 255.</summary>
    static bool Especial(byte valor) => valor is 0 or 253 or 254 or 255;

    static void JulgarNvme(Apuracao j, SaudeNvme? saude)
    {
        if (saude is null)
        {
            j.Achar("dados-minimos", Nivel.SemDados, Texto.De(nameof(Chaves.Julgador_SemRegistroDeSaude)));
            return;
        }

        foreach (var (bit, chave) in AvisosCriticos)
            if ((saude.AvisoCritico & (1 << bit)) != 0) j.PorLimite("nvme-aviso-critico", 1, Texto.De(chave));
        // Bit que o programa nao conhece: um achado so, de ressalva, fora dos limites da regra (o "nao usar" da regra
        // vale para os bits conhecidos).
        if ((saude.AvisoCritico & BitsDesconhecidos) is var desconhecidos and not 0)
            j.Achar("nvme-aviso-critico", Nivel.Ressalva,
                Texto.De(nameof(Chaves.Julgador_AvisoCriticoDesconhecido), desconhecidos.ToString("X2", CultureInfo.InvariantCulture)));
        if ((saude.AvisoCritico & 0x02) != 0)
            j.PorLimite("nvme-aviso-de-temperatura", 1, Texto.De(nameof(Chaves.Julgador_AvisoDeTemperatura)));

        if (saude.ReservaPercentual < saude.LimiteDaReserva)
            j.PorLimite("nvme-reserva", 1,
                Texto.De(nameof(Chaves.Julgador_Reserva), saude.ReservaPercentual, saude.LimiteDaReserva));

        if (saude.ErrosDeMidia > 0)
        {
            var erros = saude.ErrosDeMidia > long.MaxValue ? long.MaxValue : (long)saude.ErrosDeMidia;
            j.PorLimite("nvme-erros-de-midia", erros,
                Texto.De(nameof(Chaves.Julgador_ErrosDeMidia), saude.ErrosDeMidia.ToString("N0", IdiomaDoPrograma.Cultura)));
        }

        // Em 100% o motivo diz o que o numero quer dizer (o padrao NVMe diz que 100% nao indica falha).
        j.Contador("vida-usada", saude.VidaUsadaPercentual, "%", noNaoUsar: Texto.De(nameof(Chaves.Julgador_VidaUtilAcabou)));

        // Para saber, sem julgar: o padrao define os contadores e nao da limite.
        j.Contador("nvme-desligamentos-sem-aviso", Limitado(saude.DesligamentosInseguros));
        j.Contador("nvme-reducao-por-temperatura", saude.ReducoesPorTemperatura);
    }

    static long Limitado(UInt128 valor) => valor > long.MaxValue ? long.MaxValue : (long)valor;

    static string Numero(long valor) => IdiomaDoPrograma.Numero(valor);

    /// <summary>Os achados e o que ficou sem avaliar, enquanto a leitura e julgada.</summary>
    sealed class Apuracao(ArquivoDeRegras regras)
    {
        readonly List<Achado> _achados = [];
        readonly HashSet<string> _naoAvaliados = new(StringComparer.Ordinal);
        readonly List<string> _naoAvaliadosSemRegra = [];

        public void Achar(string regraId, Nivel nivel, string motivo) =>
            _achados.Add(new Achado(regraId, regras.Regra(regraId).Grupo, nivel, motivo));

        /// <summary>Marca a regra como nao avaliada; o id e conferido no arquivo de regras, entao erro de digitacao falha alto.</summary>
        public void NaoAvaliado(string regraId) => _naoAvaliados.Add(regras.Regra(regraId).Id);

        public bool ForaDoLimiteNoPassado(byte codigo) => regras.ItensForaDoLimiteNoPassado.Contains(codigo);

        /// <summary>
        /// Nivel que o valor atinge pelos limites da regra: "nao usar" a partir de <see cref="Regra.NaoUsar"/>,
        /// ressalva a partir de <see cref="Regra.Ressalva"/>; regra sem limite nenhum so informa, se o valor passa de zero.
        /// </summary>
        Nivel? NivelDe(Regra r, long valor)
        {
            if (r.NaoUsar is { } naoUsar && valor >= naoUsar) return Nivel.NaoUsar;
            if (r.Ressalva is { } ressalva && valor >= ressalva) return Nivel.Ressalva;
            if (r.NaoUsar is null && r.Ressalva is null && valor > 0) return Nivel.Informativo;
            return null;
        }

        /// <summary>Achado com motivo proprio, quando o valor atinge algum nivel da regra.</summary>
        public void PorLimite(string regraId, long valor, string motivo)
        {
            if (NivelDe(regras.Regra(regraId), valor) is { } nivel) Achar(regraId, nivel, motivo);
        }

        /// <summary>
        /// Achado no formato "Titulo: valor." e, em regra que tem "nao usar", a regua: na ressalva, quando passa a
        /// ser; no "nao usar", a partir de quanto vale (so quando o limite e maior que 1 e diferente do valor, para
        /// nao repetir o obvio). <paramref name="noNaoUsar"/>, quando dado, e a frase que entra no lugar da regua no
        /// "nao usar".
        /// </summary>
        public void Contador(string regraId, long valor, string unidade = "", string? noNaoUsar = null)
        {
            var regra = regras.Regra(regraId);
            if (NivelDe(regra, valor) is not { } nivel) return;
            var motivo = Texto.De(nameof(Chaves.Julgador_Contador), regra.Titulo, Numero(valor) + unidade);
            if (nivel == Nivel.Ressalva && regra.NaoUsar is { } naoUsar)
                motivo += " " + (naoUsar > 1 && (naoUsar - 1) % 1_000 == 0
                    ? Texto.De(nameof(Chaves.Julgador_PassaANaoUsarAcimaDe), Numero(naoUsar - 1) + unidade)
                    : Texto.De(nameof(Chaves.Julgador_PassaANaoUsarAPartirDe), Numero(naoUsar) + unidade));
            else if (nivel == Nivel.NaoUsar && noNaoUsar is not null)
                motivo += " " + noNaoUsar;
            else if (nivel == Nivel.NaoUsar && regra.NaoUsar is { } limite and > 1 && valor != limite)
                motivo += " " + (limite - 1 > 0 && (limite - 1) % 1_000 == 0
                    ? Texto.De(nameof(Chaves.Julgador_NaoUsarValeAcimaDe), Numero(limite - 1) + unidade)
                    : Texto.De(nameof(Chaves.Julgador_NaoUsarValeAPartirDe), Numero(limite) + unidade));
            Achar(regraId, nivel, motivo);
        }

        /// <summary>
        /// Como <see cref="Contador"/>, para regra que so tem ressalva mas mostra o valor mesmo abaixo dela: acima de
        /// zero e abaixo da ressalva o achado so informa ("Titulo: valor.").
        /// </summary>
        public void ContadorQueInformaAbaixoDaRessalva(string regraId, long valor)
        {
            var regra = regras.Regra(regraId);
            if (valor > 0 && NivelDe(regra, valor) is null)
                Achar(regraId, Nivel.Informativo, Texto.De(nameof(Chaves.Julgador_Contador), regra.Titulo, Numero(valor)));
            else Contador(regraId, valor);
        }

        /// <summary>
        /// Titulo da regra para entrar no meio de uma frase: em portugues com a primeira letra minuscula ("setores
        /// realocados, de 2 para 5"); em ingles como esta, porque a frase em ingles nao depende disso.
        /// </summary>
        public string TituloNoMeioDaFrase(string regraId)
        {
            var titulo = regras.Regra(regraId).Titulo;
            return IdiomaDoPrograma.Atual == Idioma.Portugues
                ? char.ToLower(titulo[0], IdiomaDoPrograma.Cultura) + titulo[1..]
                : titulo;
        }

        /// <summary>O que ficou sem avaliar e nao e regra do arquivo; vai no fim da lista, na ordem em que entrou.</summary>
        public void NaoAvaliadoSemRegra(string texto)
        {
            if (!_naoAvaliadosSemRegra.Contains(texto)) _naoAvaliadosSemRegra.Add(texto);
        }

        /// <param name="superficie">O teste de superficie que vale para este laudo; nulo quando nao houve ou nao vale.</param>
        /// <param name="comparacaoFeita">Falso quando falta a leitura de depois: a superficie nao conta como testada.</param>
        public Laudo Laudo(ResultadoDaSuperficie? superficie, bool comparacaoFeita = true)
        {
            var ordem = regras.Todas.Select((r, i) => (r.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
            var achados = _achados
                .OrderBy(a => Array.IndexOf(OrdemDosNiveis, a.Nivel))
                .ThenBy(a => ordem[a.RegraId])
                .ToList();
            var naoAvaliados = regras.Todas.Where(r => _naoAvaliados.Contains(r.Id)).Select(r => r.Titulo)
                .Concat(_naoAvaliadosSemRegra).ToList();

            var veredito =
                achados.Any(a => a.Nivel == Nivel.NaoUsar) ? Veredito.NaoUsar
                : achados.Any(a => a.Nivel == Nivel.SemDados) ? Veredito.SemDadosSuficientes
                : achados.Any(a => a.Nivel == Nivel.Ressalva) ? Veredito.UsarComRessalvas
                : Veredito.PodeUsar;
            return new Laudo(
                veredito, SuperficieTestada: comparacaoFeita && superficie?.Completa == true, achados, naoAvaliados, regras.Versao,
                superficie?.PercentualLido);
        }
    }
}
