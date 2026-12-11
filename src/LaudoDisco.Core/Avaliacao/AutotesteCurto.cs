using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Avaliacao;

public enum ResultadoDoAutoteste { NaoRodou, NaoSuportado, Passou, Falhou, Interrompido, NaoTerminou }

/// <summary>
/// Manda o disco rodar o proprio autoteste curto (em segundo plano, sem alterar dados) e acompanha ate o fim, lendo
/// os valores SMART (a primeira vez 2 segundos depois do disparo, para pegar SSD rapido; depois a cada 10 segundos).
/// <para>Prova de que o autoteste rodou: so conta como resultado desta rodada o codigo lido depois de pelo menos uma
/// leitura "em andamento" (15) ou que difere do codigo lido antes do disparo. Codigo 0 sem essa prova pode ser "nunca
/// rodou" ou "o teste antigo passou", entao nao vira <see cref="ResultadoDoAutoteste.Passou"/>: o programa segue
/// lendo ate o limite e termina em <see cref="ResultadoDoAutoteste.NaoTerminou"/>. Do mesmo modo, um codigo de falha
/// igual ao do disparo e nunca precedido de 15 e resto de um teste antigo.</para>
/// Nunca envia comando de abortar: se o usuario cancela, o disco termina o
/// autoteste sozinho. Nunca lanca: qualquer falha ao disparar ou ao ler o andamento (do disco, do adaptador, do
/// Windows ou bloco de tamanho errado) devolve <see cref="ResultadoDoAutoteste.NaoTerminou"/>; o cancelamento devolve
/// <see cref="ResultadoDoAutoteste.Interrompido"/>.
/// </summary>
public sealed class AutotesteCurto(ICanalDeDisco canal, TimeProvider relogio)
{
    static readonly TimeSpan PrimeiraEspera = TimeSpan.FromSeconds(2);
    static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(10);
    static readonly TimeSpan LimiteMinimo = TimeSpan.FromMinutes(5);

    public async Task<ResultadoDoAutoteste> RodarAsync(IProgress<int>? percentual, CancellationToken ct)
    {
        if (canal.EhNvme) return ResultadoDoAutoteste.NaoSuportado;

        TimeSpan limite;
        byte codigoInicial;
        try
        {
            var inicial = canal.LerBlocoAta(ComandoAta.SmartLerValores);
            codigoInicial = BlocoSmart.CodigoDoAutoteste(inicial);
            if (!BlocoSmart.SuportaAutoteste(inicial)) return ResultadoDoAutoteste.NaoSuportado;
            var declarado = TimeSpan.FromMinutes(BlocoSmart.MinutosDoAutotesteCurto(inicial));
            limite = TimeSpan.FromTicks(Math.Max(LimiteMinimo.Ticks, declarado.Ticks * 2));
            if (ct.IsCancellationRequested) return ResultadoDoAutoteste.Interrompido;
            canal.DispararAutotesteCurto();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return ResultadoDoAutoteste.Interrompido;
        }
        catch (Exception)
        {
            // Qualquer falha do canal (do disco, do adaptador ou bloco de tamanho errado): sem resultado, sem lancar.
            return ResultadoDoAutoteste.NaoTerminou;
        }

        var comeco = relogio.GetTimestamp();
        percentual?.Report(0);
        var viuAndamento = false;
        var espera = PrimeiraEspera;
        while (true)
        {
            try
            {
                await Task.Delay(espera, relogio, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return ResultadoDoAutoteste.Interrompido;
            }

            byte codigo;
            int falta;
            try
            {
                var bloco = canal.LerBlocoAta(ComandoAta.SmartLerValores);
                codigo = BlocoSmart.CodigoDoAutoteste(bloco);
                falta = BlocoSmart.PercentualQueFaltaDoAutoteste(bloco);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return ResultadoDoAutoteste.Interrompido;
            }
            catch (Exception)
            {
                return ResultadoDoAutoteste.NaoTerminou;
            }

            espera = Intervalo;
            if (codigo == 15)
            {
                viuAndamento = true;
                percentual?.Report(100 - falta);
            }
            else if (viuAndamento || codigo != codigoInicial)
            {
                switch (codigo)
                {
                    case 0:
                        percentual?.Report(100);
                        return ResultadoDoAutoteste.Passou;
                    case 1 or 2:
                        return ResultadoDoAutoteste.Interrompido;
                    case >= 3 and <= 8:
                        return ResultadoDoAutoteste.Falhou;
                }
            }

            if (relogio.GetElapsedTime(comeco) >= limite) return ResultadoDoAutoteste.NaoTerminou;
        }
    }
}
