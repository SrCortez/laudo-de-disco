# Laudo de Disco (Drive Verdict)

> **Versão de testes (0.5.0).** A leitura dos discos e o veredito foram conferidos em HDs e NVMe de verdade. A
> "Avaliação completa" (que lê a superfície inteira) ainda não foi conferida até o fim num disco ligado direto na
> placa-mãe. Não use o resultado como única base para confiar dados importantes a um disco.

Programa grátis para Windows que lê o que HDs, SSDs e NVMe informam sobre a própria saúde e diz, em palavras simples,
se o disco pode ser usado: **pode usar**, **usar com ressalvas**, **não usar** ou **sem dados suficientes**, sempre
com os motivos. Cada item tem um "?" que explica o que ele é e por que importa.

*English: Drive Verdict is a free Windows program that reads what hard drives, SSDs and NVMe drives report about their
own health and tells you, in plain words, whether each one is worth using. The program works in English and in
Portuguese; this page and the developer documents are in Portuguese.*

## Baixar

Página de versões: <https://github.com/SrCortez/laudo-de-disco/releases>.

- Windows 10 ou 11, de 64 bits.
- Nada a instalar: o programa vem numa pasta e já leva tudo o que precisa. Extraia o zip, abra a pasta e dê dois
  cliques em **LaudoDisco.exe**.
- O Windows pede permissão de administrador, porque só assim dá para ler os discos.
- O Windows pode mostrar "Editor desconhecido", porque o programa não é assinado.
- As instruções de uso viajam na pasta: `LEIA-ME.txt` (português) e `README.txt` (inglês).

## O que ele faz

- **Lista os discos do computador** e dá um veredito para cada um, com os motivos separados em três perguntas: tem
  defeito, quanto já foi usado e se foi maltratado.
- **Lê por conta própria**: HD e SSD SATA ligados na placa-mãe, discos em adaptador USB e NVMe. Não usa programa nem
  base de dados de terceiros.
- **Avaliação completa**: pede ao disco o autoteste curto dele, lê a superfície inteira mostrando um mapa do que leu
  bem, devagar ou não leu, e compara o estado do disco antes e depois. Dá para pausar e cancelar.
- **Salvar leitura**: grava o que foi lido num arquivo, com a opção de esconder os números de série (para mandar a
  outra pessoa ou pôr num anúncio).
- **Abrir leitura**: abre um arquivo salvo pelo programa ou um relatório de texto do CrystalDiskInfo e dá o veredito.
- **Linha de comando** (`sonda.exe`): lê, julga e avalia sem a janela.
- **Português e inglês**, trocados por um seletor no topo da janela.

## O que ele nunca faz

- **Nunca escreve no disco analisado.** Nenhum comando de escrita, formatação, apagamento ou ajuste do disco. Há
  testes automáticos que travam isso no código.
- Não envia nada para a internet.
- Não se atualiza sozinho e não tem anúncio.
- Não diz que um disco é bom quando faltam dados: nesse caso o resultado é "sem dados suficientes".

## Limites conhecidos

- "Pode usar" **não é garantia**. Nenhum programa garante que um disco não vai falhar. Mantenha sempre uma cópia do
  que é importante em outro lugar.
- **SSD SATA:** o programa ainda não mede o desgaste; todo SSD SATA sai "usar com ressalvas" por esse motivo.
- **Toshiba:** horas ligadas e temperatura aparecem como "não avaliado", porque não há documento do fabricante nem
  disco de teste.
- **Adaptador USB:** alguns não deixam ler os dados de saúde, e outros derrubam o disco no meio de uma leitura longa.
  Para a avaliação completa, o melhor é ligar o disco direto na placa-mãe.
- As regras do veredito e de onde cada limite veio estão em [docs/regras/fontes.md](docs/regras/fontes.md). Vários
  limites são escolha do projeto, e o documento diz quais.

## Apoie o projeto

O programa é grátis e continua grátis. Se ele ajudou você, um Pix a partir de R$ 2 ajuda a manter o desenvolvimento: [apoiar com Pix](https://livepix.gg/srcortez). Doar não libera nada a mais.

## Para quem programa

C# / .NET 10 + WPF. Com o SDK do .NET 10 instalado:

```
dotnet build
dotnet test
```

- `src/LaudoDisco.Core`: leitura dos blocos, regras e veredito, sem depender do Windows.
- `src/LaudoDisco.Leitura`: as chamadas ao Windows que falam com o disco.
- `src/LaudoDisco.App`: a janela.
- `src/LaudoDisco.Sonda`: a linha de comando.
- `scripts/empacotar.ps1`: monta a pasta do programa em `publish\LaudoDisco`.
- Ícone: o desenho fica em `src/LaudoDisco.App/Assets/IconDrawing.xaml`; depois de mudar, refaça o `.ico` com
  `dotnet run --project tools/IconMaker -- src/LaudoDisco.App/Assets/laudodisco.ico`.

Os testes automáticos não tocam em disco nenhum: usam leituras gravadas, com o número de série trocado.

Como contribuir: [CONTRIBUTING.md](CONTRIBUTING.md). Falha de segurança: [SECURITY.md](SECURITY.md). O que mudou em
cada versão: [CHANGELOG.md](CHANGELOG.md).

## Licença

[GNU GPL versão 3](LICENSE). O programa é oferecido como está, sem garantia de nenhum tipo. As licenças do que é de
terceiros e acompanha o programa estão em [docs/licencas-de-terceiros.md](docs/licencas-de-terceiros.md).
