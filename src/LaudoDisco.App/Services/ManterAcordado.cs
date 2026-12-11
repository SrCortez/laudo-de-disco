using System.Runtime.InteropServices;

namespace LaudoDisco.App.Services;

/// <summary>Impede o computador de entrar em suspensao enquanto o que foi seguro nao for liberado.</summary>
public interface IManterAcordado
{
    /// <summary>Segura o computador acordado; liberar (Dispose) devolve ao normal. Liberar duas vezes nao faz nada.</summary>
    IDisposable Segurar();
}

/// <summary>
/// O pedido ao Windows de nao suspender o computador durante a avaliacao (<c>SetThreadExecutionState</c> com
/// <c>ES_CONTINUOUS | ES_SYSTEM_REQUIRED</c>). A tela pode apagar; o computador nao dorme.
/// <para>O pedido vale para a linha de execucao que o fez, e so ela pode desfaze-lo. A avaliacao e assincrona e troca de
/// linha a cada espera, entao o pedido nao e feito nela: cada <see cref="Segurar"/> cria uma linha propria, que faz o
/// pedido, espera a liberacao e desfaz o pedido antes de terminar. Assim pedir e desfazer acontecem sempre na mesma
/// linha, venha a liberacao de onde vier. Se o programa fechar sem liberar, o Windows desfaz o pedido ao acabar a linha
/// (ela e de segundo plano e acaba com o programa).</para>
/// </summary>
public sealed class ManterAcordado : IManterAcordado
{
    private const uint Continuo = 0x80000000;          // ES_CONTINUOUS
    private const uint SistemaNecessario = 0x00000001; // ES_SYSTEM_REQUIRED

    /// <summary>A chamada ao Windows: o estado pedido e a linha que pede (os testes trocam para conferir a linha).</summary>
    private readonly Func<uint, int, uint> _chamar;

    public ManterAcordado() : this((estado, _) => SetThreadExecutionState(estado)) { }

    internal ManterAcordado(Func<uint, int, uint> chamar) => _chamar = chamar;

    public IDisposable Segurar() => new Pedido(_chamar);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint estado);

    private sealed class Pedido : IDisposable
    {
        private readonly ManualResetEventSlim _liberar = new(false);
        private readonly Thread _linha;
        private int _liberado;

        public Pedido(Func<uint, int, uint> chamar)
        {
            using var pedido = new ManualResetEventSlim(false);
            _linha = new Thread(() =>
            {
                try
                {
                    chamar(Continuo | SistemaNecessario, Environment.CurrentManagedThreadId);
                }
                catch (Exception)
                {
                    // Sem o pedido o computador pode suspender, mas a avaliacao segue: nada mais a fazer aqui.
                }
                finally
                {
                    pedido.Set();
                }
                _liberar.Wait();
                try { chamar(Continuo, Environment.CurrentManagedThreadId); }
                catch (Exception) { /* a linha acaba agora, e com ela o pedido */ }
            })
            {
                IsBackground = true,
                Name = "Laudo de Disco: manter acordado",
            };
            _linha.Start();
            pedido.Wait();   // quando Segurar devolve, o pedido ja foi feito
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _liberado, 1) != 0) return;
            _liberar.Set();
            _linha.Join();   // o pedido ja foi desfeito quando Dispose devolve
            _liberar.Dispose();
        }
    }
}
