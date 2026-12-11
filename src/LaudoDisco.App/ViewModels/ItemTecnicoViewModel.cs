namespace LaudoDisco.App.ViewModels;

/// <summary>
/// Uma linha da tabela tecnica. HD e SSD SATA: todas as colunas (codigo com dois digitos hexadecimais, limite "—" quando o
/// disco nao traz). NVMe: so <paramref name="Nome"/> e <paramref name="Atual"/> (o valor) vem preenchido; o resto fica vazio.
/// </summary>
public sealed record ItemTecnicoViewModel(string Codigo, string Nome, string Atual, string Pior, string Limite, string Bruto)
{
    /// <summary>O que o leitor de tela diz da linha: "09 Horas ligado: 70", ou, no NVMe, "Vida usada: 3%".</summary>
    public override string ToString() => (Codigo.Length > 0 ? Codigo + " " : "") + $"{Nome}: {Atual}";
}
