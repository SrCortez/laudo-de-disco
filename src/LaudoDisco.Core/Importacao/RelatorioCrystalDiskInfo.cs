using System.Globalization;
using System.Text.RegularExpressions;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Importacao;

/// <summary>
/// Le o texto que o CrystalDiskInfo copia (Editar > Copiar) e o transforma numa <see cref="Captura"/> para o mesmo
/// motor de regras. So le texto: nao toca em disco. O leitor se guia pelos marcadores e rotulos que
/// o CrystalDiskInfo nao traduz (<c>-- IDENTIFY_DEVICE</c>, <c>Interface</c>, <c># of Sectors</c>...), nunca pelas
/// palavras traduzidas (<c>Saudável</c>, <c>horas</c>).
/// </summary>
public static class RelatorioCrystalDiskInfo
{
    /// <summary>Maior texto aceito, em caracteres: um relatorio de verdade tem uns 30 KB.</summary>
    public const int LimiteDeCaracteres = 5 * 1024 * 1024;

    /// <summary>O texto nao e relatorio do CrystalDiskInfo (no idioma atual): diz como copiar o relatorio certo.</summary>
    public static string MensagemNaoEhRelatorio => Texto.De(nameof(Chaves.Relatorio_NaoEhRelatorio));

    /// <summary>O texto passa de <see cref="LimiteDeCaracteres"/> (no idioma atual).</summary>
    public static string MensagemGrandeDemais => Texto.De(nameof(Chaves.Relatorio_GrandeDemais));

    const string Canal = "relatorio";
    const string Etapa = "Relatorio";
    const string GradeIdentify = "IDENTIFY_DEVICE";
    const string GradeValores = "SMART_READ_DATA";
    const string GradeLimites = "SMART_READ_THRESHOLD";
    const string GradeNvme = "SMART_NVME";
    const int BytesDaGrade = 512;

    /// <summary>
    /// Linha mais longa que o leitor interpreta (cabecalho, campo, titulo, marcador, grade); as mais longas sao
    /// ignoradas. A linha mais longa de um relatorio de verdade e a da grade, com menos de 100 caracteres.
    /// </summary>
    const int MaiorLinhaDeCampo = 4000;

    static readonly Regex Marcador = new(@"^--\s+(\S+)\s+-+\s*$", RegexOptions.CultureInvariant);
    static readonly Regex LinhaDeGrade = new(@"^\s*([0-9A-Fa-f]{3}):(.*)$", RegexOptions.CultureInvariant);

    static bool Tracos(string linha) => linha.Length is >= 5 and <= MaiorLinhaDeCampo && linha.All(c => c == '-');

    sealed record Secao(int Numero, string Modelo, List<string> Linhas);

    /// <summary>
    /// Verdadeiro quando as primeiras 10 linhas contem "CrystalDiskInfo" e o texto nao e JSON: a leitura gravada de um
    /// relatorio convertido cita o CrystalDiskInfo no campo "programa" e continua sendo leitura, nunca relatorio de texto.
    /// </summary>
    public static bool Parece(string texto)
    {
        if (string.IsNullOrEmpty(texto)) return false;
        if (texto.TrimStart('\uFEFF', ' ', '\t', '\r', '\n').StartsWith('{')) return false;
        var inicio = 0;
        for (var n = 0; n < 10 && inicio <= texto.Length; n++)
        {
            var fim = texto.IndexOf('\n', inicio);
            var linha = fim < 0 ? texto[inicio..] : texto[inicio..fim];
            if (linha.Contains("CrystalDiskInfo", StringComparison.Ordinal)) return true;
            if (fim < 0) return false;
            inicio = fim + 1;
        }
        return false;
    }

    /// <summary>
    /// Uma captura com um disco por secao do relatorio. Conteudo malformado ou cortado nunca lanca: o bloco que nao
    /// veio fica nulo e entra um <see cref="ErroRegistrado"/>. So texto que nao e relatorio, ou grande demais, lanca
    /// <see cref="FormatException"/>.
    /// </summary>
    public static Captura Ler(string texto)
    {
        if (texto is { Length: > LimiteDeCaracteres }) throw new FormatException(MensagemGrandeDemais);
        if (!Parece(texto)) throw new FormatException(MensagemNaoEhRelatorio);

        var linhas = texto.Split('\n').Select(l => l.TrimEnd()).ToList();
        var secoes = SepararSecoes(linhas, out var cabecalho);
        var programa = Programa(cabecalho);
        var lidoEm = LidoEm(Valor(cabecalho, "Date"));
        var sistema = Valor(cabecalho, "OS") ?? "";

        var discos = secoes.Select(LerDisco).ToList();
        return Captura.Nova(programa, lidoEm, discos) with { Sistema = sistema };
    }

    static List<Secao> SepararSecoes(List<string> linhas, out List<string> cabecalho)
    {
        var inicios = new List<(int Linha, int Numero, string Modelo)>();
        for (var i = 1; i + 1 < linhas.Count; i++)
            if (Tracos(linhas[i - 1]) && Tracos(linhas[i + 1]) && Titulo(linhas[i]) is { } titulo)
                inicios.Add((i, titulo.Numero, titulo.Modelo));

        cabecalho = linhas.Take(inicios.Count > 0 ? inicios[0].Linha : linhas.Count).ToList();
        var secoes = new List<Secao>();
        for (var k = 0; k < inicios.Count; k++)
        {
            var (inicio, numero, modelo) = inicios[k];
            var fim = k + 1 < inicios.Count ? inicios[k + 1].Linha - 1 : linhas.Count;
            secoes.Add(new Secao(numero, modelo, linhas[(inicio + 2)..Math.Max(inicio + 2, fim)]));
        }
        return secoes;
    }

    static string Programa(List<string> cabecalho)
    {
        var linha = cabecalho.Take(10).FirstOrDefault(l => l.Contains("CrystalDiskInfo", StringComparison.Ordinal)) ?? "CrystalDiskInfo";
        var corte = linha.IndexOf(" (C)", StringComparison.Ordinal);
        return (corte >= 0 ? linha[..corte] : linha).Trim();
    }

    /// <summary>
    /// A data do relatorio, no fuso desta maquina. Data ilegivel, ou a menos de 14 horas (o maior fuso) do comeco ou do
    /// fim do calendario, vira <see cref="DateTimeOffset.MinValue"/> ("sem data"): perto das pontas o fuso a empurraria
    /// para fora do calendario, em qualquer maquina.
    /// </summary>
    static DateTimeOffset LidoEm(string? valor)
    {
        if (!DateTime.TryParseExact(valor, "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data)
            || data < DateTime.MinValue.AddHours(14) || data > DateTime.MaxValue.AddHours(-14))
            return DateTimeOffset.MinValue;
        return new DateTimeOffset(data);
    }

    /// <summary>
    /// Valor do primeiro campo com esse rotulo antes do primeiro marcador de grade; nulo quando nao ha. Linha longa
    /// demais nao e campo.
    /// </summary>
    static string? Valor(List<string> linhas, string rotulo)
    {
        foreach (var linha in linhas)
        {
            if (linha.Length > MaiorLinhaDeCampo) continue;
            if (Marcador.IsMatch(linha)) break;
            if (Campo(linha) is { } campo && campo.Rotulo == rotulo) return campo.Valor.Trim();
        }
        return null;
    }

    /// <summary>
    /// "  Rotulo : valor": o rotulo vai ate o primeiro " :" e nao tem ':'; depois do " :" vem o fim da linha ou um
    /// espaco e o valor. Nulo quando a linha nao e campo. Tempo linear no tamanho da linha.
    /// </summary>
    static (string Rotulo, string Valor)? Campo(string linha)
    {
        var separador = linha.IndexOf(" :", StringComparison.Ordinal);
        if (separador < 0) return null;
        var rotulo = linha[..separador].TrimStart();
        if (rotulo.Length == 0 || rotulo.Contains(':')) return null;
        var resto = linha[(separador + 2)..];
        if (resto.Length == 0) return (rotulo, "");
        return char.IsWhiteSpace(resto[0]) ? (rotulo, resto[1..]) : null;
    }

    /// <summary>
    /// " (NN) Modelo": numero decimal que cabe num int, entre parenteses, e o modelo depois de espaco. Nulo quando a
    /// linha nao e titulo de secao. Tempo linear no tamanho da linha.
    /// </summary>
    static (int Numero, string Modelo)? Titulo(string linha)
    {
        if (linha.Length > MaiorLinhaDeCampo) return null;
        var t = linha.TrimStart();
        if (t.Length == 0 || t[0] != '(') return null;
        var fecha = t.IndexOf(')');
        if (fecha < 2 || !t[1..fecha].All(char.IsAsciiDigit)) return null;
        if (!int.TryParse(t[1..fecha], NumberStyles.None, CultureInfo.InvariantCulture, out var numero)) return null;
        var resto = t[(fecha + 1)..];
        if (resto.Length == 0 || !char.IsWhiteSpace(resto[0])) return null;
        var modelo = resto.Trim();
        return modelo.Length == 0 ? null : (numero, modelo);
    }

    static DiscoCapturado LerDisco(Secao secao)
    {
        var barramento = BarramentoDoRelatorio(Valor(secao.Linhas, "Interface"));
        var bytes = Setores(Valor(secao.Linhas, "# of Sectors"));
        var windows = new DescritorWindows(
            secao.Numero - 1, barramento, "", secao.Modelo, Valor(secao.Linhas, "Serial Number") ?? "", bytes, false);
        var erros = new List<ErroRegistrado>();

        if (barramento == Barramento.Nvme)
        {
            var identidade = Grade(secao.Linhas, GradeIdentify, palavras: true, erros);
            var saude = Grade(secao.Linhas, GradeNvme, palavras: false, erros);
            var completa = new byte[IdentidadeNvme.Tamanho];
            identidade?.CopyTo(completa, 0);
            return new DiscoCapturado(
                windows, Canal, null, null, null, EstadoGeralSmart.Desconhecido,
                identidade is null ? null : Convert.ToHexString(completa),
                saude is null ? null : Convert.ToHexString(saude),
                new Coerencia(true, []), erros);
        }

        var identify = Grade(secao.Linhas, GradeIdentify, palavras: true, erros);
        var valores = Grade(secao.Linhas, GradeValores, palavras: false, erros);
        var limites = Grade(secao.Linhas, GradeLimites, palavras: false, erros);
        return new DiscoCapturado(
            windows, Canal, Hex(identify), Hex(valores), Hex(limites), EstadoGeralSmart.Desconhecido, null, null,
            Coerencia(windows, identify, valores, limites), erros);
    }

    /// <summary>
    /// Coerencia dos blocos que o relatorio traz. A grade que falta no relatorio ja esta nos erros e e julgada como
    /// falta de dado; nao e motivo de incoerencia (que manda reconectar o cabo, o que nao vale para um relatorio).
    /// </summary>
    static Coerencia Coerencia(DescritorWindows windows, byte[]? identify, byte[]? valores, byte[]? limites)
    {
        var conferida = VerificadorDeCoerencia.Conferir(windows, identify, valores, limites);
        var motivos = (conferida.Codigos ?? []).OfType<TextoCodificado>()
            .Where(m => !(valores is null && m.Chave == nameof(Chaves.Coerencia_ValoresNaoLidos))
                        && !(limites is null && m.Chave == nameof(Chaves.Coerencia_LimitesNaoLidos)))
            .ToList();
        return Capturas.Coerencia.De(motivos.Count == 0, motivos);
    }

    static string? Hex(byte[]? bloco) => bloco is null ? null : Convert.ToHexString(bloco);

    static Barramento BarramentoDoRelatorio(string? texto)
    {
        if (texto is null) return Barramento.Desconhecido;
        if (texto.Contains("NVM Express", StringComparison.OrdinalIgnoreCase)) return Barramento.Nvme;
        if (texto.Contains("UASP", StringComparison.OrdinalIgnoreCase)
            || texto.Contains("USB", StringComparison.OrdinalIgnoreCase)) return Barramento.Usb;
        if (texto.Contains("Serial ATA", StringComparison.OrdinalIgnoreCase)) return Barramento.Sata;
        return Barramento.Outro;
    }

    static ulong Setores(string? valor) =>
        ulong.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var setores) && setores <= ulong.MaxValue / 512
            ? setores * 512
            : 0;

    /// <summary>
    /// Le a grade que vem depois do marcador: 512 bytes, em palavras de 16 bits (little-endian, linhas numeradas em
    /// decimal) ou em bytes (linhas numeradas em hexadecimal). Grade ausente ou incompleta devolve nulo e registra o erro.
    /// </summary>
    static byte[]? Grade(List<string> linhas, string nome, bool palavras, List<ErroRegistrado> erros)
    {
        var bloco = TentarGrade(linhas, nome, palavras);
        if (bloco is null)
            erros.Add(ErroRegistrado.De(Etapa, 0, TextoCodificado.De(nameof(Chaves.Relatorio_SemGrade), nome)));
        return bloco;
    }

    static byte[]? TentarGrade(List<string> linhas, string nome, bool palavras)
    {
        var marcador = linhas.FindIndex(l =>
            l.Length <= MaiorLinhaDeCampo && Marcador.Match(l) is { Success: true } m && m.Groups[1].Value == nome);
        if (marcador < 0) return null;

        var bytes = new List<byte>(BytesDaGrade);
        var larguraDoNumero = palavras ? 4 : 2;
        for (var j = marcador + 1; j < linhas.Count; j++)
        {
            var linha = linhas[j].Length <= MaiorLinhaDeCampo ? LinhaDeGrade.Match(linhas[j]) : Match.Empty;
            if (!linha.Success)
            {
                if (j == marcador + 1) continue;   // linha de cabecalho das colunas
                break;
            }
            var numero = int.TryParse(linha.Groups[1].Value,
                palavras ? NumberStyles.None : NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var n) ? n : -1;
            if (numero < 0 || numero * (palavras ? 2 : 1) != bytes.Count) break;

            foreach (var item in linha.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (item.Length != larguraDoNumero
                    || !int.TryParse(item, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var valor)
                    || bytes.Count + (palavras ? 2 : 1) > BytesDaGrade)
                    return null;
                bytes.Add((byte)valor);
                if (palavras) bytes.Add((byte)(valor >> 8));
            }
        }
        return bytes.Count == BytesDaGrade ? bytes.ToArray() : null;
    }
}
