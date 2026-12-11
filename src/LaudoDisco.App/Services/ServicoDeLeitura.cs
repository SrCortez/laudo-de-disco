using LaudoDisco.App.Errors;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Leitura;
using System.Windows.Threading;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Services;

/// <summary>
/// A leitura de verdade: roda o <see cref="LeitorDeDiscos"/> fora da tela e grava a leitura em
/// Documentos\LaudoDisco\capturas como a sonda faz (o mesmo <see cref="ArquivoDeCaptura"/>: nunca sobrescreve uma
/// leitura anterior nem a da sonda no mesmo segundo, arquivo regravado depois de cada disco). Nunca escreve no disco
/// analisado.
/// </summary>
public sealed class ServicoDeLeitura : IServicoDeLeitura
{
    private const string NomeDoPrograma = "laudo-de-disco";

    private readonly IFabricaDeCanais _fabrica;
    private readonly TimeProvider _relogio;
    private readonly string _pasta;
    private readonly Func<bool> _comPermissao;

    public ServicoDeLeitura() : this(new FabricaDeCanais(), TimeProvider.System, PastaPadrao(), () => Environment.IsPrivilegedProcess) { }

    /// <param name="pasta">Onde gravar a leitura; a pasta e criada se nao existir.</param>
    /// <param name="comPermissao">
    /// Diz se o programa esta com a permissao de administrador. Sem ela o Windows nao deixa ler os discos e a leitura nao
    /// tem nada de util: nenhum arquivo e gravado. Nulo: o programa tem a permissao.
    /// </param>
    public ServicoDeLeitura(IFabricaDeCanais fabrica, TimeProvider relogio, string pasta, Func<bool>? comPermissao = null)
    {
        _fabrica = fabrica;
        _relogio = relogio;
        _pasta = pasta;
        _comPermissao = comPermissao ?? (() => true);
    }

    public static string PastaPadrao() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LaudoDisco", "capturas");

    public Task<LeituraFeita> LerAsync(IProgress<string> andamento, CancellationToken ct)
    {
        // A leitura roda em outra thread; quem chamou da tela so ve o andamento de volta na propria thread.
        // Fora do WPF (testes) nao ha para onde voltar e o aviso sai direto.
        var tela = SynchronizationContext.Current as DispatcherSynchronizationContext;
        IProgress<string> aviso = tela is null ? andamento : new NaTela(tela, andamento);
        return Task.Run(() => Ler(aviso, ct), CancellationToken.None);
    }

    private sealed class NaTela(DispatcherSynchronizationContext tela, IProgress<string> destino) : IProgress<string>
    {
        public void Report(string value) => tela.Post(_ => destino.Report(value), null);
    }

    private LeituraFeita Ler(IProgress<string> andamento, CancellationToken ct)
    {
        var lidoEm = _relogio.GetUtcNow();
        // Sem a permissao de administrador nao ha leitura util para guardar: nada e criado em Documentos.
        var guardar = _comPermissao();
        var arquivo = guardar ? Reservar() : null;
        var lidos = new List<DiscoCapturado>();
        var avisouDaGravacao = false;
        var algumaGravou = false;   // o aviso so vale quando nenhuma gravacao da leitura deu certo

        bool Gravar(IReadOnlyList<DiscoCapturado> discos)
        {
            if (arquivo is null) return false;
            var falha = arquivo.Gravar(Captura.Nova(NomeDoPrograma, lidoEm, discos));
            if (falha is null)
            {
                algumaGravou = true;
                return true;
            }
            if (!avisouDaGravacao)
            {
                avisouDaGravacao = true;
                ErrorReporter.Record(falha, Strings.Leitura_NaoGravouArquivo);
            }
            return false;
        }

        try
        {
            var captura = new LeitorDeDiscos(_fabrica, _relogio).LerTudo(NomeDoPrograma,
                aoComecar: w =>
                {
                    ct.ThrowIfCancellationRequested();   // entre um disco e outro; o disco em andamento termina sozinho
                    andamento.Report(TextoDoAndamento(w));
                },
                aoTerminar: d =>
                {
                    lidos.Add(d);
                    Gravar(lidos.ToList());
                });
            Gravar(captura.Discos);
            return new LeituraFeita(captura, algumaGravou || !guardar);   // sem permissao nao havia o que guardar: sem aviso
        }
        finally
        {
            // Interrompida antes do primeiro disco, a reserva ficaria em Documentos vazia.
            arquivo?.DescartarSeVazio();
        }
    }

    /// <summary>"Lendo &lt;fabricante produto&gt;…", sem a serie que alguns adaptadores poem no nome do produto.</summary>
    private static string TextoDoAndamento(DescritorWindows w)
    {
        var nome = SerieEscondida.Em($"{w.Fabricante} {w.Produto}".Trim(), w.Serie).TrimEnd('…', ' ');
        return nome.Length > 0
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Leitura_Lendo, nome)
            : string.Format(IdiomaDoPrograma.Cultura, Strings.Leitura_LendoSemNome, w.Indice);
    }

    /// <summary>O arquivo da leitura, reservado na pasta (mesma regra da sonda); nulo quando a pasta nao pode ser usada.</summary>
    private ArquivoDeCaptura? Reservar()
    {
        try
        {
            return ArquivoDeCaptura.Reservar(_pasta, _relogio.GetLocalNow());
        }
        catch (Exception ex)
        {
            ErrorReporter.Record(ex, Strings.Leitura_NaoGravouArquivo);
            return null;
        }
    }
}
