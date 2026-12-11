namespace LaudoDisco.App.Services;

/// <summary>O que os ViewModels precisam do sistema de arquivos; os testes trocam por um falso.</summary>
public interface IArquivos
{
    string LerTexto(string caminho);

    /// <summary>
    /// Grava o texto no arquivo que o usuario escolheu (e, se ja existia, confirmou trocar no dialogo do Windows). O
    /// arquivo antigo so e trocado depois que o texto novo foi gravado inteiro.
    /// </summary>
    void GravarTexto(string caminho, string texto);

    long Tamanho(string caminho);

    /// <summary>
    /// Os indices dos discos fisicos onde fica o caminho; lista vazia quando nao da para saber (pasta de rede, por
    /// exemplo). Serve para recusar gravar a leitura no proprio disco analisado.
    /// </summary>
    IReadOnlyList<int> DiscosDoCaminho(string caminho);
}
