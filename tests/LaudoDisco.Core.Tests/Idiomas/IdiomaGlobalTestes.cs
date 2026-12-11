using System.Globalization;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Tests.Idiomas;

[CollectionDefinition("IdiomaGlobal", DisableParallelization = true)]
public class IdiomaGlobalColecao { }

[Collection("IdiomaGlobal")]
public class IdiomaGlobalTestes
{
    [Fact]
    public void Definir_vale_para_thread_nova()
    {
        try
        {
            IdiomaDoPrograma.Definir(Idioma.Ingles);
            Idioma? atual = null;
            string? cultura = null;
            var thread = new Thread(() => { atual = IdiomaDoPrograma.Atual; cultura = CultureInfo.CurrentUICulture.Name; });
            // Sem levar o contexto desta thread: a nova so ve o idioma pelo que vale para todas (a cultura padrao das
            // threads e o idioma global), nao por heranca de quem a criou.
            using (ExecutionContext.SuppressFlow()) thread.Start();
            thread.Join();
            Assert.Equal(Idioma.Ingles, atual);
            Assert.Equal("en-US", cultura);
        }
        finally { IdiomaDoPrograma.Definir(Idioma.Portugues); }
    }
}
