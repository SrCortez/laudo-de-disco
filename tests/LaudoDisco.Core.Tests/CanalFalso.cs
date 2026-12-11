using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests;

/// <summary>Canal de teste: devolve blocos prontos e falha nas etapas pedidas. Nunca toca em disco.</summary>
public sealed class CanalFalso : ICanalDeDisco
{
    readonly Dictionary<string, byte[]> _blocos = new();
    readonly Dictionary<string, (int Codigo, string? Detalhe)> _falhas = new();
    readonly Dictionary<string, Exception> _excecoes = new();
    bool _falhaEmTudo;
    LeituraDeEstado _estado = new(EstadoGeralSmart.Desconhecido, "devolvidos=0");
    bool _nvme;

    CanalFalso(string nome) => Nome = nome;

    public string Nome { get; }

    public bool EhNvme => _nvme;

    public static CanalFalso Hitachi160(string nome)
    {
        var c = new CanalFalso(nome) { _estado = new LeituraDeEstado(EstadoGeralSmart.Bom, null) };
        c._blocos[nameof(ComandoAta.Identificar)] = LeitorHex.Ler("hitachi160-identify.hex");
        c._blocos[nameof(ComandoAta.SmartLerValores)] = LeitorHex.Ler("hitachi160-valores.hex");
        c._blocos[nameof(ComandoAta.SmartLerLimites)] = LeitorHex.Ler("hitachi160-limites.hex");
        return c;
    }

    public static CanalFalso QueFalhaEmTudo(string nome) => new(nome) { _falhaEmTudo = true };

    /// <summary>Canal cuja identificacao falha com o codigo do Windows dado; codigo 0 e o aparelho recusando o comando.</summary>
    public static CanalFalso QueFalhaNaIdentidade(string nome, int codigoWindows) =>
        new CanalFalso(nome).FalhandoEm(nameof(ComandoAta.Identificar), codigoWindows, "devolvidos=0");

    /// <summary>Canal SAT cujo aparelho recusa o comando de identificacao (codigo do Windows 0), como pendrive e cartao.</summary>
    public static CanalFalso QueRecusa(string nome) => QueFalhaNaIdentidade(nome, 0);

    public static CanalFalso Nvme(string nome, byte[] identidade, byte[] saude)
    {
        var c = new CanalFalso(nome) { _nvme = true };
        c._blocos["NvmeIdentidade"] = identidade;
        c._blocos["NvmeSaude"] = saude;
        return c;
    }

    /// <summary>Troca o bloco devolvido numa etapa (nome do comando ATA, "NvmeIdentidade" ou "NvmeSaude").</summary>
    public CanalFalso ComBloco(string etapa, byte[] bloco)
    {
        _blocos[etapa] = bloco;
        return this;
    }

    /// <summary>Faz a etapa (nome do comando ATA, "SmartEstadoGeral", "NvmeIdentidade" ou "NvmeSaude") lancar ErroDeLeitura.</summary>
    public CanalFalso FalhandoEm(string etapa, int codigoWindows, string? detalhe = null)
    {
        _falhas[etapa] = (codigoWindows, detalhe);
        return this;
    }

    /// <summary>Faz a etapa lancar uma excecao qualquer (nao <see cref="ErroDeLeitura"/>).</summary>
    public CanalFalso LancandoEm(string etapa, Exception excecao)
    {
        _excecoes[etapa] = excecao;
        return this;
    }

    /// <summary>Resposta do autodiagnostico geral (SMART RETURN STATUS).</summary>
    public CanalFalso ComEstado(EstadoGeralSmart estado, string? detalhe)
    {
        _estado = new LeituraDeEstado(estado, detalhe);
        return this;
    }

    public byte[] LerBlocoAta(ComandoAta comando)
    {
        comando.Validar();
        if (_nvme) throw new NotSupportedException();
        var etapa = comando == ComandoAta.Identificar ? nameof(ComandoAta.Identificar)
                  : comando == ComandoAta.SmartLerValores ? nameof(ComandoAta.SmartLerValores)
                  : comando == ComandoAta.SmartLerLimites ? nameof(ComandoAta.SmartLerLimites)
                  : throw new InvalidOperationException("Comando inesperado no canal falso.");
        return Etapa(etapa);
    }

    public LeituraDeEstado LerEstadoGeral()
    {
        if (_nvme) throw new NotSupportedException();
        VerificarFalha("SmartEstadoGeral");
        return _estado;
    }

    public void DispararAutotesteCurto()
    {
        if (_nvme) throw new NotSupportedException();
        VerificarFalha(nameof(ComandoAta.SmartAutotesteCurto));
    }

    public byte[] LerIdentidadeNvme()
    {
        if (!_nvme) throw new NotSupportedException();
        return Etapa("NvmeIdentidade");
    }

    public byte[] LerSaudeNvme()
    {
        if (!_nvme) throw new NotSupportedException();
        return Etapa("NvmeSaude");
    }

    public void Dispose() { }

    byte[] Etapa(string etapa)
    {
        VerificarFalha(etapa);
        return (byte[])_blocos[etapa].Clone();
    }

    void VerificarFalha(string etapa)
    {
        if (_excecoes.TryGetValue(etapa, out var excecao))
            throw excecao;
        if (_falhas.TryGetValue(etapa, out var falha))
            throw new ErroDeLeitura(etapa, falha.Codigo, $"Falha simulada em {etapa}.", falha.Detalhe);
        if (_falhaEmTudo)
            throw new ErroDeLeitura(etapa, 31, $"Falha simulada em {etapa}.");
    }
}

/// <summary>Fabrica de teste: devolve os discos e canais configurados.</summary>
public sealed class FabricaFalsa : IFabricaDeCanais
{
    readonly List<DescritorWindows> _discos = new();
    readonly Dictionary<int, IReadOnlyList<ICanalDeDisco>> _canais = new();
    readonly Dictionary<int, int> _naoAbre = new();

    /// <summary>Chamado no comeco de cada <see cref="Abrir"/>, antes de devolver os canais.</summary>
    public Action<DescritorWindows>? AoAbrir { get; set; }

    public FabricaFalsa ComDisco(int indice, Barramento barramento, params ICanalDeDisco[] canais) =>
        AdicionarDisco(indice, barramento, "", canais);

    /// <summary>Disco com um unico canal e serie guardada pelo Windows.</summary>
    public FabricaFalsa ComDisco(int indice, Barramento barramento, ICanalDeDisco canal, string serieWindows) =>
        AdicionarDisco(indice, barramento, serieWindows, [canal]);

    /// <summary>Disco com o descritor do Windows dado por inteiro (removivel, bytes, nome) e os canais indicados.</summary>
    public FabricaFalsa ComDescritor(DescritorWindows descritor, params ICanalDeDisco[] canais)
    {
        _discos.Add(descritor);
        _canais[descritor.Indice] = canais;
        return this;
    }

    public FabricaFalsa ComDiscoQueNaoAbre(int indice, Barramento barramento, int codigo)
    {
        _discos.Add(Descritor(indice, barramento, ""));
        _naoAbre[indice] = codigo;
        return this;
    }

    FabricaFalsa AdicionarDisco(int indice, Barramento barramento, string serie, ICanalDeDisco[] canais)
    {
        _discos.Add(Descritor(indice, barramento, serie));
        _canais[indice] = canais;
        return this;
    }

    static DescritorWindows Descritor(int indice, Barramento barramento, string serie) =>
        new(indice, barramento, "", "Hitachi HTS543216A7A384", serie, 160_041_885_696UL, false);

    public IReadOnlyList<DescritorWindows> Listar() => _discos;

    public IReadOnlyList<ICanalDeDisco> Abrir(DescritorWindows disco)
    {
        AoAbrir?.Invoke(disco);
        return _naoAbre.TryGetValue(disco.Indice, out var codigo)
            ? throw new ErroDeLeitura("Abrir", codigo, "Falha simulada ao abrir o disco.")
            : _canais[disco.Indice];
    }
}
