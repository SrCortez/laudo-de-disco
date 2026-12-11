# Textos do ponto de interrogação

Gerado a partir de `src/LaudoDisco.Core/Ajuda/ajuda.json`; para mudar um texto, mude o JSON e gere de novo.

# Regras

## Setores realocados

**O que é:** Setor é um pedacinho do disco onde os dados ficam guardados. Quando um setor para de funcionar, o disco deixa de usá-lo e passa a usar um de reserva. Este número conta quantas vezes isso já aconteceu.

**Por que importa:** Um disco saudável costuma ter zero. Qualquer setor trocado costuma indicar risco maior de falha: um estudo com mais de 100 mil discos mostrou que, depois do primeiro, a chance de falhar em pouco tempo sobe muito. Com poucos setores trocados, mantenha cópia dos arquivos importantes em outro lugar; com muitos, o disco não merece confiança.

## Setores pendentes

**O que é:** Setor é um pedacinho do disco onde os dados ficam guardados. Este número conta os setores que o disco não conseguiu ler direito e deixou em observação. É como uma página borrada num caderno: o disco espera para ver se ela ainda serve ou se precisa trocá-la pela reserva.

**Por que importa:** Um estudo com mais de 100 mil discos mostrou que, depois do primeiro setor em observação, a chance de o disco falhar em pouco tempo sobe muito. Um disco saudável costuma ter zero. Com qualquer setor nessa situação, não confie ao disco arquivos que não podem se perder.

## Setores incorrigíveis

**O que é:** Setor é um pedacinho do disco onde os dados ficam guardados. Este número conta os setores que o disco tentou ler ou gravar e não conseguiu, nem com as correções que faz sozinho. O que estava guardado ali pode ter se perdido.

**Por que importa:** Uma empresa que acompanha muitos discos põe este número entre os cinco sinais que mais acompanham as falhas. Um disco saudável costuma ter zero. Com qualquer valor acima disso, não confie ao disco arquivos que não podem se perder.

## Erros incorrigíveis registrados

**O que é:** Este número conta as vezes em que o disco não conseguiu ler um dado e avisou o computador do erro. Na prática, algum arquivo pode ter dado erro ao ser aberto ou copiado. O contador costuma não diminuir: guarda o que já aconteceu na vida do disco.

**Por que importa:** Uma empresa que cuida de muitos discos e publica seus dados troca o disco assim que este número passa de zero. Ela observa que discos com zero quase nunca falham. O programa segue o mesmo critério: um único erro já leva à recomendação de não usar.

## Tempos esgotados de comando

**O que é:** O computador dá ordens ao disco, como ler ou gravar, e espera a resposta. Este número conta as vezes em que a resposta demorou tanto que o computador desistiu de esperar. A demora pode vir do disco, do cabo ou do adaptador.

**Por que importa:** Uma empresa que acompanha muitos discos põe este número entre os que merecem investigação quando passa de zero. Num adaptador USB, use a opção "Remover com segurança" do Windows e tente outro cabo USB ou outro adaptador. Num disco interno, peça ajuda para conferir o cabo com o computador desligado e fora da tomada. Depois, leia o disco de novo daqui a alguns dias e veja se o número sobe.

## Erros ponta a ponta

**O que é:** Dentro do disco, o dado passa por uma memória rápida antes de chegar ao lugar onde fica guardado. No caminho, o disco confere se o dado continua inteiro. Este número conta as vezes em que essa conferência achou o dado estragado.

**Por que importa:** Isso não é desgaste comum de uso: costuma ser sinal de defeito na parte eletrônica do disco. Um disco saudável costuma ter zero. Como esse defeito pode estragar arquivos, o programa recomenda não usar o disco a partir da primeira ocorrência.

## Novas tentativas de partida do motor

**O que é:** HD é o disco com pratos que giram, como um toca-discos muito rápido. Ao ligar, o motor precisa colocar os pratos para girar. Este número conta as vezes em que o motor não conseguiu na primeira e teve de tentar de novo.

**Por que importa:** Em disco saudável, isso quase nunca acontece. Quando acontece, costuma ser sinal de problema no motor ou na mecânica. Por isso o programa recomenda não usar o disco a partir da primeira ocorrência.

## Item essencial abaixo do limite do fabricante

**O que é:** Para cada item que acompanha, o disco dá uma nota de saúde e guarda uma nota mínima, escolhida pelo fabricante. Alguns itens são marcados pelo fabricante como sinais de falha próxima. Esta regra olha se a nota de um desses itens chegou à nota mínima ou ficou abaixo dela.

**Por que importa:** É o próprio fabricante dizendo que aquele ponto passou do aceitável. A norma técnica dos discos trata isso como aviso de falha próxima. Copie o que for importante e não use o disco para guardar dados nem para vender.

## Item de desgaste abaixo do limite do fabricante

**O que é:** Para cada item que acompanha, o disco dá uma nota de saúde e guarda uma nota mínima. Alguns itens medem desgaste de uso, e não defeito. Esta regra olha se a nota de um desses itens chegou à nota mínima ou ficou abaixo dela.

**Por que importa:** Costuma indicar desgaste naquele ponto: o fabricante não marca esses itens como sinal de falha próxima. Mesmo assim, o ponto pede atenção. Mantenha cópia dos arquivos importantes em outro lugar.

## Item que já esteve abaixo do limite

**O que é:** Além da nota de saúde de agora, o disco guarda a pior nota que cada item já teve. Esta regra olha se alguma dessas piores notas chegou à nota mínima, mesmo que hoje a nota esteja boa de novo. Os itens de temperatura ficam de fora, porque o calor já é julgado pela regra da maior temperatura registrada.

**Por que importa:** É sinal de que o disco já passou por um momento fora do aceitável, como uma febre que já passou. Isso pede atenção e cópia dos arquivos importantes. Leia o disco de novo daqui a alguns dias e veja se a nota volta a cair.

## Autodiagnóstico geral do disco

**O que é:** O disco faz uma avaliação de si mesmo e responde, de forma resumida, se está bem ou se espera falhar. É como a luz de aviso no painel de um carro.

**Por que importa:** Quando o próprio disco avisa que vai falhar, o aviso é sério: a norma técnica dos discos criou esse aviso para isso. O contrário não vale, porque muitos discos falham sem nunca dar esse aviso. Se o aviso apareceu, copie o que for importante o quanto antes e não use o disco para guardar dados nem para vender.

## Erros de mídia (NVMe)

**O que é:** NVMe é um tipo de disco feito só de memória, sem peças que giram, normalmente encaixado direto na placa-mãe. Este número conta as vezes em que o disco achou um dado estragado e não conseguiu consertá-lo.

**Por que importa:** Cada ocorrência quer dizer que, em algum momento, o disco não conseguiu entregar um dado corretamente. Um disco saudável costuma ter zero. Para quem vai guardar fotos e documentos, o programa recomenda não usar o disco a partir do primeiro erro.

## Reserva de blocos abaixo do limite (NVMe)

**O que é:** NVMe é um tipo de disco feito só de memória, sem peças que giram. Ele guarda uma reserva de memória para substituir as partes que se gastam. O disco informa quanto ainda resta dessa reserva e qual é o mínimo aceitável.

**Por que importa:** Abaixo do mínimo que o próprio disco indica, a reserva está perto do fim e o fabricante considera o disco em estado de alerta. A norma técnica desses discos trata isso como aviso grave. Copie o que for importante e não use o disco para guardar dados nem para vender.

## Aviso crítico do NVMe

**O que é:** NVMe é um tipo de disco feito só de memória, sem peças que giram. Ele tem um conjunto de avisos graves que se acendem sozinhos quando algo sai do normal. Entre eles estão a reserva de memória abaixo do mínimo, a confiabilidade comprometida, o disco travado só para leitura e a falha na proteção contra queda de energia.

**Por que importa:** Cada aviso desses é o próprio disco dizendo que não está em condição normal de uso. O motivo mostrado para este disco diz qual aviso está aceso. Copie o que for importante antes de qualquer outra coisa.

## Autoteste do disco

**O que é:** O próprio disco sabe fazer um exame rápido de si mesmo, de poucos minutos, sem apagar nada. O programa pede esse exame e espera o resultado, que o disco dá como passou ou falhou.

**Por que importa:** Quando o exame falha, o disco achou um defeito em si mesmo, e a norma técnica dos discos registra isso como falha. Por isso o programa recomenda não usar o disco. Se o exame foi pulado, não terminou, não teve o resultado confirmado ou o disco não sabe fazê-lo, o ponto fica como não avaliado e não muda o veredito.

## Trechos que o disco não conseguiu ler

**O que é:** No teste de superfície, o programa lê o disco inteiro, pedaço por pedaço, sem gravar nada. Este número conta os trechos que o disco não conseguiu entregar: deram erro ou ficaram sem resposta.

**Por que importa:** Um trecho que não se lê é um lugar onde arquivos podem ter se perdido, ou ainda vão se perder. Um disco saudável lê a superfície inteira sem erro. Por isso o programa recomenda não usar o disco a partir do primeiro trecho assim. Se ele tem arquivos importantes, copie-os para outro lugar o quanto antes.

## Trechos muito lentos na leitura

**O que é:** No teste de superfície, o programa lê o disco inteiro e mede quanto tempo cada pedaço leva. Este número conta os trechos que demoraram muitas vezes mais do que num disco bom.

**Por que importa:** A demora costuma ser o disco tentando ler de novo um ponto fraco, que pode virar um setor com defeito. Um ou outro trecho lento pode ser só um atraso do Windows ou do adaptador, então até quatro o programa só mostra. A partir de cinco, o ponto pede atenção e cópia dos arquivos importantes.

## O disco parou de responder durante o teste

**O que é:** Durante o teste de superfície, o programa pede um pedaço do disco de cada vez e espera a resposta. Esta regra se aplica quando o disco deixou de responder de vez e o teste teve de parar antes do fim.

**Por que importa:** Pode ser defeito do disco, mas também pode ser o adaptador USB ou o cabo. Por isso o programa dá uma ressalva, e a parte que não foi lida fica como não testada. Num adaptador USB, use a opção "Remover com segurança" do Windows, desconecte o cabo USB, conecte de novo e teste outra vez.

## Defeitos que aumentaram durante o teste

**O que é:** O programa lê os números de defeito do disco antes e depois do teste, como os setores trocados pela reserva e os que ficaram em observação. Esta regra se aplica quando algum desses números aumentou durante o teste.

**Por que importa:** Um número de defeito que sobe em poucas horas mostra um disco piorando agora, e não um problema antigo. Por isso o programa recomenda não usar o disco. Se ele tem arquivos importantes, copie-os para outro lugar o quanto antes.

## Ciclos de estacionamento da cabeça (2,5")

**O que é:** HD é o disco com pratos que giram. A cabeça que lê os dados fica sobre os pratos e, quando o disco descansa, recolhe para um apoio na borda: isso é estacionar. Este número conta quantas vezes isso já aconteceu, num disco de 2,5 polegadas, o tamanho usado em notebook.

**Por que importa:** Cada estacionamento gasta um pouco a mecânica, e os fabricantes projetam esses discos para cerca de 600 mil. Um número alto mostra um disco muito rodado, mesmo que tenha poucas horas ligado. Muito além desse limite, o programa recomenda não usar o disco.

## Ciclos de estacionamento da cabeça (3,5" ou tamanho não informado)

**O que é:** HD é o disco com pratos que giram. A cabeça que lê os dados fica sobre os pratos e, quando o disco descansa, recolhe para um apoio na borda: isso é estacionar. Esta regra vale para o disco de 3,5 polegadas, o tamanho de computador de mesa, e para o disco que não informa o tamanho.

**Por que importa:** Cada estacionamento gasta um pouco a mecânica, e ela tem um limite de uso. Esse limite muda muito de um modelo para outro, por isso o programa usa o valor mais comum nas fichas técnicas de fabricantes que consultamos. Um número alto mostra um disco muito rodado; muito alto, um disco que não merece confiança.

## Horas ligadas (HD)

**O que é:** HD é o disco com pratos que giram. Este número conta quantas horas o disco já passou ligado, somando a vida toda. É como o hodômetro de um carro, que mostra quanto ele já rodou.

**Por que importa:** Com o tempo de uso, as peças que giram e se movem vão se gastando. Muitas horas não querem dizer defeito, mas mostram um disco bem rodado, e a chance de falha cresce com a idade. Mantenha cópia dos arquivos importantes em outro lugar.

## Vida usada (SSD e NVMe)

**O que é:** SSD e NVMe são discos feitos só de memória, sem peças que giram. Essa memória se gasta um pouco a cada gravação. O próprio disco estima quanto da vida prevista já foi usada: 0% é novo, 100% é o fim da vida prevista.

**Por que importa:** Chegar a 100% quer dizer que acabou a vida estimada pelo fabricante, e não que o disco parou. Mesmo assim, a partir daí o programa recomenda não usar, porque o disco já passou do previsto. A partir de 80%, o ponto já pede atenção e cópia dos arquivos importantes.

## Desgaste do SSD não avaliado

**O que é:** SSD é o disco feito só de memória, sem peças que giram, e essa memória se gasta com as gravações. Esta versão do programa não mede o desgaste dos SSDs que não são NVMe, como este.

**Por que importa:** Sem saber o desgaste, o programa não pode dizer com honestidade que o disco pode ser usado sem ressalva. Isso não quer dizer que o disco tem problema: quer dizer que este ponto ficou sem avaliação. Mantenha cópia dos arquivos importantes em outro lugar.

## Maior temperatura já registrada

**O que é:** Alguns discos guardam na memória a maior temperatura que já tiveram. Este número é essa lembrança: o ponto mais quente que o disco registrou na vida, e não a temperatura de hoje.

**Por que importa:** Calor acima do que o fabricante prevê pode encurtar a vida das peças. Dentro da faixa prevista, os estudos veem pouco efeito. Um número alto costuma mostrar que o disco já trabalhou num lugar quente ou mal ventilado. Confira a ventilação onde o disco fica.

## Temperatura agora (HD)

**O que é:** HD é o disco com pratos que giram. Este número é a temperatura do disco agora, no momento da leitura. Normalmente, durante a leitura o disco está em repouso ou com pouco trabalho.

**Por que importa:** Disco quente com pouco trabalho costuma indicar ventilação ruim, e calor acima do que o fabricante prevê pode encurtar a vida das peças. Dentro da faixa prevista, os estudos veem pouco efeito. Se você acabou de copiar arquivos, espere alguns minutos e leia de novo. Se continuar quente, confira se o ar circula em volta do disco.

## Disco quente demais na hora da leitura

**O que é:** Para a temperatura, o disco dá uma nota que cai quando ele esquenta, e guarda uma nota mínima escolhida pelo fabricante. Esta regra olha se, na hora da leitura, a nota da temperatura estava nesse mínimo ou abaixo dele. Isso quer dizer que o disco estava mais quente do que o fabricante aceita.

**Por que importa:** Calor de momento não é defeito: o disco pode ter acabado de trabalhar muito ou estar num lugar sem ventilação. Por isso o programa dá uma ressalva, e não manda deixar de usar. Espere o disco esfriar e leia de novo. Se a ressalva continuar com o disco frio, confira se o ar circula em volta dele.

## Aviso de temperatura do NVMe

**O que é:** NVMe é um tipo de disco feito só de memória, normalmente encaixado direto na placa-mãe. Ele acende um aviso sozinho quando fica mais quente ou mais frio do que os limites que ele mesmo informa. O aviso mostra como o disco está agora, e não o que já passou.

**Por que importa:** Calor acima do que o fabricante prevê pode encurtar a vida das peças. Quando o disco volta à temperatura normal, o aviso se apaga. Confira a ventilação do computador e leia o disco de novo depois que ele esfriar.

## Erros de comunicação (CRC)

**O que é:** Os dados passam por um cabo entre o disco e o computador. A cada pedaço que chega, o disco confere se veio inteiro, e CRC é o nome dessa conferência. Este número conta as vezes em que um pedaço chegou com defeito.

**Por que importa:** Um estudo com mais de 100 mil discos mostrou que esses erros costumam vir do cabo ou do adaptador, e dizem pouco sobre a saúde do disco. O contador costuma não voltar a zero. Se o número subir num adaptador USB, use a opção "Remover com segurança" do Windows e tente outro cabo ou adaptador. Num disco interno, peça ajuda para trocar o cabo com o computador desligado e fora da tomada.

## Erros de comunicação aumentando agora

**O que é:** Os dados passam por um cabo entre o disco e o computador, e o disco conta as vezes em que um pedaço chegou com defeito. Esta regra compara esse número antes e depois do teste e se aplica quando ele aumentou.

**Por que importa:** Erro que aumenta agora costuma ser cabo ou adaptador com problema neste momento, e não defeito do disco. Num adaptador USB, use a opção "Remover com segurança" do Windows e tente outro cabo ou adaptador. Num disco interno, peça ajuda para trocar o cabo com o computador desligado e fora da tomada. Depois, teste de novo.

## Pancadas registradas

**O que é:** Alguns discos têm um sensor que percebe trancos e batidas. Este número conta quantas vezes o sensor registrou uma pancada forte.

**Por que importa:** Cada fabricante conta de um jeito, e não há um número que separe o normal do perigoso. Por isso o programa mostra este dado sem julgar o disco. Serve como pista de que o disco pode ter sido maltratado.

## Quedas detectadas

**O que é:** Alguns discos de notebook têm um sensor que percebe quando o aparelho está caindo. Nesse instante, o disco recolhe a cabeça de leitura para proteger os pratos. Este número conta quantas quedas o sensor percebeu.

**Por que importa:** Uma queda percebida não quer dizer que o disco bateu no chão nem que ficou com defeito. Não há um número que separe o normal do perigoso, então o programa mostra o dado sem julgar. Um número alto é pista de que o aparelho levou muitos trancos.

## Voos altos da cabeça de gravação

**O que é:** HD é o disco com pratos que giram, e a cabeça que grava os dados passa muito perto deles, sem encostar. Este número conta as vezes em que a cabeça ficou mais alta do que devia na hora de gravar. Quando isso acontece, o disco percebe e grava de novo.

**Por que importa:** Uma vibração ou um tranco podem causar isso, e o disco costuma se corrigir sozinho. Não há um número que separe o normal do perigoso, e o fabricante não publica como ler este dado. Por isso o programa mostra o número para você saber, sem mudar o veredito.

## Desligamentos sem aviso (NVMe)

**O que é:** NVMe é um tipo de disco feito só de memória, sem peças que giram. Este número conta as vezes em que ele perdeu a energia sem ser avisado antes, como numa queda de luz ou quando o computador é desligado segurando o botão. Desligar pelo menu do Windows não entra nessa conta.

**Por que importa:** Quase todo disco usado tem alguns, e isso é normal. Um número muito alto mostra um computador que era desligado à força com frequência, o que aumenta a chance de um arquivo ficar gravado pela metade. O programa mostra o número para você saber, sem mudar o veredito.

## Reduções de velocidade por temperatura (NVMe)

**O que é:** NVMe é um tipo de disco feito só de memória, sem peças que giram. Quando esquenta demais, ele trabalha mais devagar de propósito para esfriar. Este número conta quantas vezes isso já aconteceu.

**Por que importa:** O disco fazer isso é uma proteção, e não um defeito. Um número alto mostra que ele trabalhou muito tempo num lugar quente ou sem ventilação, e calor acima do que o fabricante prevê pode encurtar a vida das peças. O programa mostra o número para você saber, sem mudar o veredito.

## Leitura incoerente

**O que é:** Antes de julgar, o programa confere se os dados lidos fazem sentido juntos. Esta regra se aplica quando aparece algo impossível, como dados que parecem vir de discos diferentes. Isso costuma acontecer por causa do adaptador USB. Para ler de novo, feche o que estiver usando o disco, use a opção "Remover com segurança" do Windows, desconecte o cabo USB do adaptador e conecte outra vez.

**Por que importa:** Com um dado impossível, nenhum outro dado da leitura merece confiança, então o programa não julga o disco. Se ler de novo não resolver, desligue o computador, tire o cabo da tomada e só então ligue o disco direto na placa-mãe. Se nunca fez isso, peça ajuda; o disco de um notebook costuma ter de ser tirado dele e ligado num computador de mesa.

## Dados mínimos para avaliar

**O que é:** Para dar um veredito, o programa precisa dos dados que mais pesam: os pedacinhos do disco trocados pela reserva, os que estão em observação e as notas mínimas do fabricante. No NVMe, o essencial é o registro de saúde. A avaliação que o disco faz de si mesmo também conta: na leitura direta, sem ela o resultado é "sem dados suficientes". Esta regra se aplica quando algum desses dados não veio.

**Por que importa:** Sem esses dados, aprovar o disco seria adivinhação. Num adaptador USB, use a opção "Remover com segurança" do Windows e tente outro adaptador, ou peça ajuda para ligar o disco na placa-mãe com o computador desligado e fora da tomada. Se o disco já está dentro do computador, leia de novo. Se você importou um relatório, peça um novo, completo.

# Números do disco

## Horas ligado

**O que é:** Quantas horas o disco já passou ligado, somando a vida toda. É como o hodômetro de um carro. Um ano ligado sem parar dá cerca de 8.760 horas.

**Por que importa:** Mostra quanto o disco já foi usado. Muitas horas não são defeito, mas mostram um disco bem rodado. Ajuda a comparar discos parecidos.

## Vezes ligado

**O que é:** Quantas vezes o disco foi ligado desde que saiu da fábrica. Cada vez que o disco recebe energia e começa a funcionar, o número sobe um.

**Por que importa:** No disco com pratos que giram, cada partida exige esforço do motor e da mecânica. Este número sozinho não muda o veredito. Serve para entender como o disco foi usado.

## Temperatura agora

**O que é:** A temperatura do disco agora, no momento da leitura. Normalmente, durante a leitura o disco está em repouso ou com pouco trabalho. Se você acabou de copiar arquivos, espere alguns minutos e leia de novo.

**Por que importa:** Disco quente com pouco trabalho costuma indicar ventilação ruim. Calor acima do que o fabricante prevê pode encurtar a vida das peças. Dentro da faixa prevista, os estudos veem pouco efeito. Confira se o ar circula em volta do disco.

## Maior temperatura já registrada

**O que é:** A maior temperatura que o disco já teve e guardou na memória. É o ponto mais quente da vida dele, e não a temperatura de hoje. Nem todo disco guarda esse dado.

**Por que importa:** Calor acima do que o fabricante prevê pode encurtar a vida das peças. Dentro da faixa prevista, os estudos veem pouco efeito. Um número alto costuma mostrar que o disco já trabalhou num lugar quente ou mal ventilado. Confira a ventilação onde o disco fica.

## Vida usada

**O que é:** Nos discos feitos só de memória, a memória se gasta um pouco a cada gravação. O disco estima quanto da vida prevista já foi usada: 0% é novo, 100% é o fim da vida prevista.

**Por que importa:** Mostra quanto da vida estimada já se foi: quanto mais perto de 100%, menos sobra do previsto. Chegar a 100% não quer dizer que o disco parou, mas que ele passou do previsto.

# Vereditos

## Pode usar

**O que é:** O programa não achou nada de errado no que o disco informa sobre si mesmo. Nenhum dos pontos avaliados passou do limite. Alguns itens aparecem na lista só para informação e não entram no veredito.

**Por que importa:** O rodapé do painel diz se a superfície do disco foi testada: sem esse teste, o programa leu só o que o disco conta sobre si, e não cada pedacinho dele; com o teste, leu também o disco inteiro, pedaço por pedaço. Mesmo assim, nenhum programa consegue garantir que um disco não vai falhar. Mantenha sempre cópia dos arquivos importantes em outro lugar.

## Usar com ressalvas

**O que é:** O programa achou pontos que pedem atenção, mas nenhum que o leve a recomendar não usar o disco. Cada ponto aparece na lista, com o motivo.

**Por que importa:** Esses pontos pedem atenção: mostram desgaste, maus-tratos ou algo que não foi possível avaliar. Alguns, como setores trocados pela reserva, costumam indicar risco maior de falha. Leia cada motivo antes de decidir e mantenha cópia dos arquivos importantes em outro lugar.

## Não usar para guardar dados nem vender

**O que é:** O programa achou pelo menos um sinal sério de defeito, ou de desgaste além do aceitável. O motivo aparece na lista.

**Por que importa:** Um disco assim não merece confiança para guardar dados nem para ser vendido. Se ele tem arquivos importantes, copie-os para outro lugar o quanto antes. Isso não quer dizer que o disco vai parar hoje, e sim que o risco é alto demais.

## Sem dados suficientes

**O que é:** O programa não conseguiu ler dados suficientes para dar um veredito. Isso não quer dizer que o disco está bom nem que está ruim. Muitas vezes o adaptador USB não deixa passar todos os dados, e o motivo na lista diz o que faltou.

**Por que importa:** Num adaptador USB, use a opção "Remover com segurança" do Windows e tente outro adaptador, ou peça ajuda para ligar o disco na placa-mãe com o computador desligado e fora da tomada. Se o disco já está dentro do computador, leia de novo. Se você importou um relatório, peça um novo, completo.
