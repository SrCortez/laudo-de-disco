using System.Globalization;
using LaudoDisco.Core;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Leitura;

/// <summary>
/// Todos os textos de erro dos canais do Windows, num lugar so. Regra do projeto: cada texto diz o que aconteceu e
/// termina com uma frase que diz o que fazer. Os textos moram no catalogo do nucleo (Textos.resx), porque o nucleo precisa
/// deles para mostrar um arquivo de leitura; aqui saem como <see cref="TextoCodificado"/>, o que vai para o arquivo.
/// Os conselhos repetidos (conferir o cabo, fechar outros programas) entram nos valores por inclusao.
/// </summary>
internal static class Avisos
{
    /// <summary>O disco ou o Windows devolveu menos que o cabecalho da resposta.</summary>
    internal static TextoCodificado RespostaIncompleta => TextoCodificado.De(nameof(Chaves.Avisos_RespostaIncompleta));

    /// <summary>A resposta do Windows nao tem o formato que o programa espera (consulta NVMe).</summary>
    internal static TextoCodificado FormatoDesconhecido => TextoCodificado.De(nameof(Chaves.Avisos_FormatoDesconhecido));

    /// <summary>O disco devolveu um bloco menor que o pedido.</summary>
    internal static TextoCodificado DadosAMenos(long recebidos, int esperados) =>
        TextoCodificado.De(nameof(Chaves.Avisos_DadosAMenos), recebidos, esperados);

    /// <summary>O Windows diz ter devolvido mais bytes do que cabem no espaco reservado.</summary>
    internal static TextoCodificado RespostaGrandeDemais(uint informados, int espaco) =>
        TextoCodificado.De(nameof(Chaves.Avisos_RespostaGrandeDemais), informados, espaco);

    /// <summary>O disco ligou o bit ERR do registrador de estado (canal ATA direto).</summary>
    internal static TextoCodificado AtaRecusou(byte estado, byte erro) =>
        TextoCodificado.De(nameof(Chaves.Avisos_AtaRecusou), estado.ToString("X2", CultureInfo.InvariantCulture), erro.ToString("X2", CultureInfo.InvariantCulture));

    /// <summary>O adaptador devolveu um estado SCSI diferente de GOOD num comando com dados (canal SAT).</summary>
    internal static TextoCodificado AdaptadorRecusou(byte estadoScsi) =>
        TextoCodificado.De(nameof(Chaves.Avisos_AdaptadorRecusou), estadoScsi.ToString("X2", CultureInfo.InvariantCulture));

    /// <summary>Explica em palavras simples um codigo de erro do Windows e diz o que fazer.</summary>
    internal static TextoCodificado ExplicarCodigo(int codigo) => TextoCodificado.De(Grupo(codigo).Simples, codigo);

    /// <summary>"Nao foi possivel abrir o disco N." seguido da explicacao do codigo, numa chave so (vai para o arquivo).</summary>
    internal static TextoCodificado NaoAbriu(int indice, int codigo) => TextoCodificado.De(Grupo(codigo).NaoAbriu, codigo, indice);

    /// <summary>
    /// "Nao foi possivel abrir o disco N para o teste de superficie." seguido da explicacao do codigo. Nao vai para o arquivo
    /// de leitura (so para a mensagem da excecao): sao duas frases inteiras do idioma atual, uma depois da outra.
    /// </summary>
    internal static string NaoAbriuParaASuperficie(int indice, int codigo) =>
        Texto.De(nameof(Chaves.Superficie_NaoAbriu), indice) + " " + ExplicarCodigo(codigo).Montar();

    /// <summary>"O pedido ao disco falhou." seguido da explicacao do codigo, numa chave so (vai para o arquivo).</summary>
    internal static TextoCodificado PedidoFalhou(int codigo) => TextoCodificado.De(Grupo(codigo).PedidoFalhou, codigo);

    /// <summary>As tres chaves de um grupo de codigos do Windows: a explicacao sozinha e as duas com a frase de abertura.</summary>
    sealed record ChavesDoCodigo(string Simples, string NaoAbriu, string PedidoFalhou);

    static readonly ChavesDoCodigo AcessoNegado = new(nameof(Chaves.Avisos_Codigo_AcessoNegado),
        nameof(Chaves.Avisos_NaoAbriu_AcessoNegado), nameof(Chaves.Avisos_PedidoFalhou_AcessoNegado));
    static readonly ChavesDoCodigo Desconectado = new(nameof(Chaves.Avisos_Codigo_Desconectado),
        nameof(Chaves.Avisos_NaoAbriu_Desconectado), nameof(Chaves.Avisos_PedidoFalhou_Desconectado));
    static readonly ChavesDoCodigo AdaptadorNaoDeixa = new(nameof(Chaves.Avisos_Codigo_AdaptadorNaoDeixa),
        nameof(Chaves.Avisos_NaoAbriu_AdaptadorNaoDeixa), nameof(Chaves.Avisos_PedidoFalhou_AdaptadorNaoDeixa));
    static readonly ChavesDoCodigo Recusou = new(nameof(Chaves.Avisos_Codigo_Recusou),
        nameof(Chaves.Avisos_NaoAbriu_Recusou), nameof(Chaves.Avisos_PedidoFalhou_Recusou));
    static readonly ChavesDoCodigo SemRespostaATempo = new(nameof(Chaves.Avisos_Codigo_SemRespostaATempo),
        nameof(Chaves.Avisos_NaoAbriu_SemRespostaATempo), nameof(Chaves.Avisos_PedidoFalhou_SemRespostaATempo));
    static readonly ChavesDoCodigo Ocupado = new(nameof(Chaves.Avisos_Codigo_Ocupado),
        nameof(Chaves.Avisos_NaoAbriu_Ocupado), nameof(Chaves.Avisos_PedidoFalhou_Ocupado));
    static readonly ChavesDoCodigo Comunicacao = new(nameof(Chaves.Avisos_Codigo_Comunicacao),
        nameof(Chaves.Avisos_NaoAbriu_Comunicacao), nameof(Chaves.Avisos_PedidoFalhou_Comunicacao));
    static readonly ChavesDoCodigo Outro = new(nameof(Chaves.Avisos_Codigo_Outro),
        nameof(Chaves.Avisos_NaoAbriu_Outro), nameof(Chaves.Avisos_PedidoFalhou_Outro));

    static ChavesDoCodigo Grupo(int codigo) => codigo switch
    {
        5 => AcessoNegado,
        // 2 arquivo nao achado, 21 nao pronto, 55 e 433 dispositivo nao existe, 1167 dispositivo nao conectado.
        2 or 21 or 55 or 433 or 1167 => Desconectado,
        // 1 funcao invalida, 50 pedido nao suportado: o adaptador ou o driver nao repassa o comando.
        1 or 50 => AdaptadorNaoDeixa,
        31 => Recusou,
        121 => SemRespostaATempo,
        // 170 recurso ocupado: outro programa esta usando o disco.
        170 => Ocupado,
        1117 => Comunicacao,
        _ => Outro,
    };
}
