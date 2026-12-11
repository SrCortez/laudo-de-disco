# Fontes das regras e da tabela de fabricantes

Pesquisa feita em 08/12/2026 para a etapa 2 (Task 7, passo 1). Todas as fontes abaixo foram abertas
nesta data; "data de acesso" vale 2026-12-08 para todas. Os números das regras vêm da tabela da
tabela de regras do projeto (`src/LaudoDisco.Core/Julgamento/regras.json`). Nenhum limite foi mudado aqui:
o que a pesquisa sugere mudar está em "Propostas de mudança para o autor decidir", no fim.

Regras da pesquisa: só fonte primária (padrão ATA/NVMe, folha de dados, manual e base de conhecimento
do fabricante, estudo público com dados). Fórum, wiki, blog e código ou banco de atributos de outros
programas não foram usados. Quando um documento do fabricante só estava disponível em site de
terceiro (distribuidor ou acervo de manuais), isso está dito.

Vereditos:
- **sustentada**: há fonte pública que apoia o limite ou o comportamento.
- **escolha nossa**: não há fonte para o número; diz-se por que ele é razoável.
- **a fonte discorda**: a fonte indica outra coisa; diz-se o quê.

## Fontes usadas (lista única)

Cada regra abaixo cita estas fontes pelo código entre colchetes.

| Código | Fonte | Endereço | Observação |
|---|---|---|---|
| [GOOGLE] | Pinheiro, Weber, Barroso, "Failure Trends in a Large Disk Drive Population", FAST 2007 (Google) | https://static.googleusercontent.com/media/research.google.com/en//archive/disk_failures.pdf | estudo com mais de 100 mil discos |
| [SCHROEDER07] | Schroeder, Gibson, "Disk failures in the real world: What does an MTTF of 1,000,000 hours mean to you?", FAST 2007 | https://www.usenix.org/legacy/events/fast07/tech/schroeder/schroeder.pdf | cerca de 100 mil discos |
| [FAST16] | Schroeder, Lagisetty, Merchant, "Flash Reliability in Production: The Expected and the Unexpected", FAST 2016 | https://www.usenix.org/system/files/conference/fast16/fast16-papers-schroeder.pdf | SSDs em datacenter do Google |
| [BB2014] | Backblaze, "Analyzing Hard Drive S.M.A.R.T. Stats: A Look at Drive Health" (Brian Beach; a página não traz data, imagens de 2014) | https://www.backblaze.com/blog/hard-drive-smart-stats/ | |
| [BB2016] | Backblaze, "What S.M.A.R.T. Hard Drive Errors Actually Tell Us About Failures" (Andy Klein; sem data na página, imagens de 2016) | https://www.backblaze.com/blog/what-smart-stats-indicate-hard-drive-failures/ | |
| [BBVIDA] | Backblaze, "Hard Drive Lifespan: How Long Do Disk Drives Really Last?" (publicado em 2013, atualizado) | https://www.backblaze.com/blog/how-long-do-disk-drives-last/ | |
| [BBTEMP] | Backblaze, "What Is a Safe Hard Drive Temperature Range? Does It Matter?" (Brian Beach) | https://www.backblaze.com/blog/hard-drive-temperature-does-it-matter/ | |
| [NVME14] | NVM Express Base Specification, Revision 1.4 (10/06/2019), seção 5.14.1.2, Figura 194 | https://nvmexpress.org/wp-content/uploads/NVM-Express-1_4-2019.06.10-Ratified.pdf | |
| [ACS3] | T13/2161-D, ATA/ATAPI Command Set - 3 (ACS-3), Working Draft Revision 5, 28/10/2013 | https://read.seas.harvard.edu/cs161/2019/pdf/ata-atapi-8.pdf | rascunho público do padrão, hospedado numa universidade (o nome do arquivo engana: o conteúdo é o ACS-3) |
| [WDKB] | Western Digital, base de conhecimento, "S.M.A.R.T. Self-Monitoring Analysis and Reporting Technology" | https://support-en.wd.com/app/answers/detail/a_id/12163 (o endereço antigo https://support.wdc.com/knowledgebase/answer.aspx?ID=251 redireciona para ele) | |
| [SGKB] | Seagate, base de conhecimento, "How do I interpret SMART diagnostic utilities results?" | https://www.seagate.com/support/kb/how-do-i-interpret-smart-diagnostic-utilities-results-203971en/ | |
| [SG-VIDEO] | Seagate, folha de dados Video 2.5 HDD (ST500VT000 / ST320VT000), DS1772.3-1407RU, julho de 2014 (versão em russo, no site da Seagate) | https://www.seagate.com/www-content/product-content/seagate-video-hdd-fam/video-2-5-hdd/_shared/docs/video-2-5-hdd-ds1772-3-1407ru.pdf | |
| [SG-BARRA] | Seagate, BarraCuda 3.5 HDD Data Sheet, DS1900.12-1908US, agosto de 2019 | https://www.seagate.com/www-content/datasheets/pdfs/3-5-barracudaDS1900-12-1908US-en_CA.pdf | traz o ST2000DM008 |
| [WD-SCORPIO] | Western Digital, folha de especificação WD Scorpio Blue Mobile Hard Drives (lista o WD2500BEVT entre os modelos) | https://archive.org/download/manualsonline-id-2685502a-437a-44ca-a250-6686d4d887f1/2685502a-437a-44ca-a250-6686d4d887f1.pdf | documento da WD em acervo de terceiro |
| [HIT-7K1000D] | Hitachi GST, Deskstar 7K1000.D Data Sheet, DSDS7210D11EN-01 (lista o HDS721050DLE630) | https://fitness.manualsonline.com/manuals/mfg/hitachi/7k1000d.html?p=1 (PDF: https://pdfstore-manualsonline.prod.a.ki/pdfres_01/15/e3/15e3aeae-1b81-4304-b037-a220da36446b.pdf) | documento da Hitachi em acervo de terceiro |
| [HIT-7K1000] | Hitachi GST, Deskstar 7K1000 Data Sheet (primeira geração, HDS721075KLA330 / HDS721010KLA330) | https://cdn.inet.se/pdf/4303431_0.pdf | documento da Hitachi em site de loja; serve só de comparação |
| [HIT-Z5K320] | Ficha "TravelStar Z5K320", 160 GB, peça 0A78601 (Farnell) | https://www.farnell.com/datasheets/2786104.pdf | ficha de distribuidor, sem logotipo nem número de documento do fabricante: fonte fraca |

## Parte 1: as 37 regras

Em 10/12/2026 (regras 2026.12.5) entraram quatro regras, todas por decisão do autor sobre as propostas deste
documento: `limite-do-fabricante-temperatura`, `voos-altos`, `nvme-desligamentos-sem-aviso` e
`nvme-reducao-por-temperatura`. No mesmo dia o Toshiba deixou de ter horas e temperatura lidas, e o motivo de
100% de vida usada mudou de texto.

As seis regras da avaliação completa (`autoteste`, `superficie-sem-leitura`, `superficie-lenta`,
`parou-de-responder`, `piorou-durante-o-teste` e `erros-de-cabo-subindo`) entraram em 08/12/2026, na
etapa 4 (regras 2026.12.4). Os níveis vêm da seção 5 do desenho e do plano da etapa 4; nenhuma fonte nova
foi aberta para elas.

### `realocados` (item 05) — Defeito

**O que a regra diz:** 1 a 9 setores realocados → usar com ressalvas; 10 ou mais → não usar.

**Fonte:**
- [GOOGLE], seção 3.5.2: depois da primeira realocação, o disco fica mais de 14 vezes mais propenso a
  falhar em 60 dias; o estudo diz que o "limite crítico" desse item também é 1.
- [BB2016]: o item 5 é um dos cinco que a Backblaze acompanha; valor bruto acima de zero é "we have a
  reason to investigate" (motivo para investigar), não prova de falha.
- [WDKB]: o bruto do item 5 conta setores defeituosos achados e remapeados; discos com realocação têm
  chance bem maior de falhar logo.

**Veredito:** **sustentada** para a ressalva a partir de 1. O salto para "não usar" em 10 é **escolha
nossa**: nenhum estudo dá um número; o [GOOGLE] mostra que o risco já sobe muito a partir de 1 e
cresce com a contagem. O 10 separa "um punhado de setores" de "superfície se degradando". Para revenda
o limite pode ser apertado (proposta P5).

### `pendentes` (item C5) — Defeito

**O que a regra diz:** qualquer valor acima de 0 → não usar.

**Fonte:**
- [GOOGLE], seção 3.5.4 ("probational counts", setores em observação, que é o que o item C5 conta):
  depois do primeiro, o disco fica 16 vezes mais propenso a falhar em 60 dias; limite crítico 1.
  O estudo avisa que o setor pode sair da observação sem ser realocado.
- [BB2016] e [BB2014]: o item 197 (C5) está entre os cinco sinais de falha da Backblaze.
- [WDKB]: o item 197 conta setores "instáveis", à espera de remapeamento por erro de leitura.

**Veredito:** **sustentada**.

### `incorrigiveis` (item C6) — Defeito

**O que a regra diz:** qualquer valor acima de 0 → não usar.

**Fonte:**
- [BB2014] e [BB2016]: o item 198 (C6) está entre os cinco sinais de falha; a Backblaze nota que 197
  e 198 andam juntos. Não há número por item no texto (os números estão em gráficos).
- [WDKB]: o item 198 é o total de erros incorrigíveis ao ler ou gravar um setor.
- Cuidado: o "offline reallocation" do [GOOGLE] (21 vezes mais risco) **não** é o item C6; é outra
  contagem. Não usar o 21 como apoio desta regra.

**Veredito:** **sustentada** (de forma qualitativa: as fontes dizem que é sinal de falha, não que 1 é
o número exato). Um setor que o disco não consegue ler é defeito, e para venda isso basta.

### `erros-incorrigiveis-registrados` (item BB) — Defeito

**O que a regra diz:** 1 a 99 → usar com ressalvas; 100 ou mais → não usar.

**Fonte:**
- [BB2014]: sobre o item 187 (BB), a Backblaze diz "once SMART 187 goes above zero, we schedule the
  drive for replacement" (quando passa de zero, o disco entra na fila de troca). Diz também que
  discos com zero erros desse tipo quase nunca falham.
- [BB2016]: o 187 é um dos cinco sinais; lembra que o contador é acumulado e que o ritmo importa
  (20 erros num dia é pior que 60 em cinco anos).
- [ACS3], A.5.5.3: o padrão tem um contador equivalente nas estatísticas do dispositivo ("Number of
  Reported Uncorrectable Errors", página 04h), que conta cada erro incorrigível informado ao computador.

**Veredito:** **a fonte discorda**. A Backblaze troca o disco no primeiro erro; a nossa regra só manda
"não usar" a partir de 100. O próprio desenho já marcava esta faixa como branda para venda. Proposta P1.

**Decidido pelo autor em 08/12/2026:** "não usar" a partir do primeiro erro (1 ou mais), sem faixa de
ressalva; a regra passa a concordar com a fonte [BB2014] e deixa de ser escolha nossa (versão 2026.12.3).

### `tempo-esgotado-de-comando` (item BC) — Defeito

**O que a regra diz:** acima de 0 → usar com ressalvas.

**Fonte:**
- [BB2014] e [BB2016]: o item 188 ("Command Timeout") está entre os cinco sinais de falha da Backblaze;
  acima de zero é motivo para investigar.

**Veredito:** **sustentada** (nível ressalva). O formato do bruto no Seagate não tem fonte pública
(ver a linha "BC do Seagate" na Parte 2).

### `erro-ponta-a-ponta` (item B8) — Defeito

**O que a regra diz:** acima de 0 → não usar.

**Fonte:** não encontrei fonte pública primária sobre o item B8 (nem estudo com dados, nem documento de
fabricante que eu tenha conseguido abrir).

**Veredito:** **escolha nossa**. O nome do item diz que o disco detectou dado corrompido no caminho
interno entre a memória do disco e o prato. Isso é defeito de eletrônica, não desgaste, e é raro.
Para um disco de revenda, qualquer ocorrência justifica não usar.

### `tentativas-de-partida` (item 0A) — Defeito

**O que a regra diz:** acima de 0 → não usar.

**Fonte:** [GOOGLE], seção 3.5.5: "Spin Retries" (novas tentativas de girar o motor). O estudo não
registrou nenhuma ocorrência em toda a população. Isso mostra que é raríssimo, mas não diz que
prevê falha. [ACS3], A.5.6.8, tem um contador padrão parecido ("Number of Mechanical Start Failures").

**Veredito:** **escolha nossa**. Motor que precisa de nova tentativa para girar é defeito mecânico.
Como o evento quase não existe em disco saudável, "acima de 0" é um corte razoável.

### `limite-do-fabricante-prefalha` — Defeito

**O que a regra diz:** item marcado como pré-falha com valor atual igual ou abaixo do limite do
fabricante (limite maior que zero) → não usar.

**Fonte:**
- [ACS3], 4.19.5: quando o estado de confiabilidade do SMART indica falha iminente, ocorre a
  "condição de limite excedido".
- [WDKB]: cada item tem um limite posto pelo fabricante; disco que falha um item crítico deve ser
  trocado; limite 0 não prevê nada.

**Veredito:** **sustentada**.

**Exceção desde 10/12/2026:** os itens de temperatura (BE e C2) não entram nesta regra, nem quando o
fabricante os marca como pré-falha; vão para `limite-do-fabricante-temperatura`, que dá ressalva.

### `limite-do-fabricante-desgaste` — Defeito

**O que a regra diz:** item que não é pré-falha, com valor atual igual ou abaixo do limite → ressalva.

**Fonte:** [WDKB] separa os itens críticos (que preveem falha) dos demais, mas não diz o que fazer com
os demais.

**Veredito:** **escolha nossa**. O fabricante marca esses itens como desgaste, não falha. Ressalva é o
nível certo: o disco está gasto naquele aspecto, mas o próprio fabricante não o dá como quebrado.

### `limite-no-passado` — Defeito

**O que a regra diz:** o pior valor já registrado ficou igual ou abaixo do limite, e o atual voltou →
ressalva.

**Fonte:** não encontrei fonte pública.

**Veredito:** **escolha nossa**. Mostra que o disco já esteve fora do aceitável alguma vez. Ressalva
avisa sem condenar.

### Limite do fabricante 254 ou 255 ignorado — Defeito (regras `limite-do-fabricante-*` e `limite-no-passado`)

**O que a regra diz:** item cujo limite do fabricante seja 254 ou 255 fica de fora das duas regras de limite,
como já acontece com limite 0. O 253 continua sendo piso legítimo.

**Fonte:** não encontrei fonte pública.

**Veredito:** **escolha nossa**. Nenhum valor normalizado normal passa de 253 (254 e 255 são valores
reservados), então um limite de 254 ou 255 não é um piso de verdade: comparar com ele condenaria um disco
saudável. Convenção não conferida em fonte pública. Regras de 08/12/2026 (versão 2026.12.2).

### Itens de temperatura fora da regra limite-no-passado — Defeito (regra `limite-no-passado`)

**O que a regra diz:** os itens listados em `itensForaDoLimiteNoPassado` no `regras.json` (hoje BE e C2, os
de temperatura) não entram na regra `limite-no-passado`. A conferência "valor atual no limite"
(`limite-do-fabricante-*`) continua valendo para eles.

**Fonte:** não encontrei fonte pública.

**Veredito:** **escolha nossa**. O mesmo episódio de calor estava sendo contado duas vezes, com cortes um
grau distantes: o limite do BE é 45, o que equivale a 55 °C, e a regra `temperatura-maxima` só começa em
56 °C. Um evento, um motivo: o assunto fica com `temperatura-maxima`. Regras de 08/12/2026 (versão 2026.12.2).

### `autodiagnostico-geral` — Defeito

**O que a regra diz:** o disco diz que vai falhar (estado geral do SMART) → não usar.

**Fonte:** [ACS3], 4.19.5 e 7.48.8 (SMART RETURN STATUS): é a forma padrão de o disco avisar condição
de falha iminente.

**Veredito:** **sustentada**.

### `nvme-erros-de-midia` — Defeito

**O que a regra diz:** 1 ou mais erros de mídia e integridade de dados (NVMe) → não usar.

**Fonte:**
- [NVME14], Figura 194, bytes 175:160: conta as vezes em que o controlador achou erro de integridade
  não recuperado (ECC incorrigível, falha de checagem, etiqueta de endereço errada).
- [FAST16], seção 3: em SSDs de datacenter, entre 20% e 63% dos discos, conforme o modelo, tiveram ao
  menos um erro de leitura final (incorrigível). Na seção 5, erros incorrigíveis anteriores aumentam
  em mais de dez vezes a chance de novos.

**Veredito:** **escolha nossa**. O padrão define o contador mas não dá limite. O estudo mostra os dois
lados: um erro desses prevê outros (apoia a regra), mas é comum em SSD de uso intenso (a regra vai
reprovar muitos SSDs usados de servidor). Para venda a pessoa comum, um erro que perdeu dado justifica
não usar. Ver ponto fraco na proposta P7.

### `nvme-reserva` — Defeito

**O que a regra diz:** reserva de blocos abaixo do limite informado pelo próprio disco → não usar.

**Fonte:** [NVME14], Figura 194: "Available Spare" é a reserva restante em percentual; "Available Spare
Threshold" é o limite; abaixo dele o bit 0 do aviso crítico liga.

**Veredito:** **sustentada**.

### `nvme-aviso-critico` — Defeito

**O que a regra diz:** bits 0 (reserva), 2 (confiabilidade), 3 (somente leitura) e 4 (proteção de
dados na queda de energia) do aviso crítico → não usar, cada um com seu motivo; o bit 1 vai para a
regra de temperatura.

**Fonte:** [NVME14], Figura 194, byte 00: bit 0 = reserva abaixo do limite; bit 1 = temperatura acima
ou abaixo do limite; bit 2 = confiabilidade degradada por erros de mídia ou erro interno; bit 3 = mídia
posta em somente leitura; bit 4 = falhou o dispositivo de reserva da memória volátil (a proteção que
segura os dados se a energia cai); bit 5 = a região de memória persistente ficou somente leitura ou não
confiável; bits 7:6 reservados. O padrão diz que os bits mostram o estado atual e não são permanentes.

**Veredito:** **sustentada**. Ponto a completar: o bit 5 não está tratado (proposta P6). O nome "proteção
de dados na queda de energia" para o bit 4 é uma tradução livre aceitável.

### `autoteste` — Defeito

**O que a regra diz:** o autoteste curto do próprio disco terminou com falha → não usar. Autoteste pulado,
sem suporte, interrompido ou sem resultado confirmado (o programa não viu prova de que ele rodou) → "não
avaliado", sem mudar o veredito.

**Fonte:** [ACS3], 7.48.5 (SMART EXECUTE OFF-LINE IMMEDIATE, que dispara o autoteste curto) e 7.48.6
(SMART READ DATA, byte 363, estado da execução do autoteste: 0 terminou sem erro, 1 e 2 interrompido,
3 a 8 o teste falhou, 15 em andamento). Os números de seção seguem a citação já usada em
`ComandoAta.SmartAutotesteCurto`; o PDF não foi reaberto nesta etapa.

**Veredito:** **sustentada** quanto ao que é falha: é o padrão que diz quais códigos significam que o
teste falhou. Mandar não usar a partir de uma falha segue a seção 5 do desenho; o padrão não fala de
veredito.

### `superficie-sem-leitura` — Defeito

**O que a regra diz:** qualquer trecho do teste de superfície com erro de leitura ou sem resposta → não
usar. Os dois contam juntos.

**Fonte:** não há fonte pública com número para isso; a seção 5 do desenho pede não usar para "qualquer
setor que não lê".

**Veredito:** **escolha nossa**. Trecho que o disco não consegue ler é dado que já se perdeu ou vai se
perder; para venda a pessoa comum, um basta.

### `superficie-lenta` — Defeito

**O que a regra diz:** de 1 a 4 trechos muito lentos → só informa; 5 ou mais → ressalva. "Muito lento" é
1 segundo ou mais para ler 1 MiB (`OpcoesDeSuperficie.SegundosDoBlocoLento`).

**Fonte:** não há fonte pública com número para isso.

**Veredito:** **escolha nossa**. Um disco bom lê 1 MiB em centésimos de segundo; a demora costuma ser o
disco tentando de novo um ponto fraco. Um soluço isolado do Windows ou do adaptador também atrasa uma
leitura, por isso só a repetição (5 trechos) rebaixa.

### `parou-de-responder` — Defeito

**O que a regra diz:** o teste de superfície terminou porque o disco parou de responder → ressalva; o
resto da superfície fica como não testado.

**Fonte:** não há fonte pública para isso.

**Veredito:** **escolha nossa**. O disco que some no meio da leitura pode ter defeito, mas a causa também
pode ser o adaptador USB, o cabo ou a energia do adaptador; ressalva avisa sem condenar. Se o disco
voltar com outra identidade, a avaliação sai sem veredito (ver `leitura-incoerente`).

### `piorou-durante-o-teste` — Defeito

**O que a regra diz:** setores realocados (05), pendentes (C5) ou incorrigíveis (C6), erros incorrigíveis
registrados (BB) ou erros de mídia do NVMe que aumentaram entre a leitura de antes e a de depois do
teste → não usar. Só entra contador que as duas leituras souberam ler.

**Fonte:** as fontes de cada contador estão nas regras deles ([GOOGLE] 3.5.2 e 3.5.4, [BB2016],
[NVME14]); nenhuma trata do aumento durante uma sessão.

**Veredito:** **escolha nossa**, pedida na seção 5 do desenho ("antes e depois"). Defeito que sobe em
poucas horas de leitura mostra o disco piorando agora.

### `estacionamento-2-5` (item C1, disco de 2,5") — Uso

**O que a regra diz:** acima de 600 mil → ressalva; acima de 1,2 milhão → não usar.

**Fonte:**
- [SG-VIDEO] (ST500VT000): ciclos de carga e descarga da cabeça: 600.000 com desligamento controlado e
  20.000 com corte brusco de energia. Temperatura máxima da carcaça ligada: 60 °C.
- [WD-SCORPIO] (família que inclui o WD2500BEVT): 600.000 ciclos em todas as colunas que li, com a nota
  "descarga controlada em condição ambiente". (A coluna de 250 GB ficou na parte do PDF que não consegui
  ler; o valor é da família.)
- [HIT-Z5K320] (Z5K320 de 160 GB): 600.000 ciclos. Fonte fraca, e não confirmei em documento primário que
  o HTS543216A7A384 é dessa família.

**Veredito:** **sustentada** para a ressalva (600 mil é o valor nominal dos três fabricantes). O "não
usar" em 1,2 milhão (o dobro do nominal) é **escolha nossa**: passar do dobro do que o fabricante
garante é uso muito além do projeto. O Hitachi 160 GB, com 2.405.980 ciclos, está a quatro vezes o
nominal da família.

### `estacionamento-3-5` (item C1, 3,5" ou tamanho não informado) — Uso

**O que a regra diz:** acima de 300 mil → ressalva (sem "não usar").

**Fonte:**
- [HIT-7K1000D] (HDS721050DLE630): 300.000 ciclos a 40 °C.
- [SG-BARRA]: o ST2000DM008 tem **600.000**; outros BarraCuda de 7200 rpm da mesma folha
  (ST2000DM006, ST1000DM010, ST500DM009) têm 300.000.
- [HIT-7K1000] (primeira geração do 7K1000): só 50.000.

**Veredito:** **escolha nossa**. O desenho pedia "o valor da folha de dados; sem ela, 300 mil", mas a
regra só tem o 300 mil fixo. As folhas mostram valores de 50 mil a 600 mil em discos de 3,5". O 300 mil
é o valor mais comum entre os modelos que consultei e serve de padrão, mas erra para os dois lados:
avisa cedo demais no ST2000DM008 e tarde demais num 7K1000 antigo. Proposta P3.

**Decidido pelo autor em 08/12/2026:** ressalva acima de 300 mil (como antes) e "não usar" acima de
1.200.000 ciclos, o mesmo corte do disco de 2,5", em qualquer tamanho (versão 2026.12.3). Continua escolha
nossa.

### `horas-ligadas` (item 09, HD) — Uso

**O que a regra diz:** acima de 30 mil horas → ressalva.

**Fonte:**
- [SG-BARRA]: BarraCuda é projetado para 2.400 horas ligadas por ano, com garantia de 2 anos.
- [HIT-7K1000D]: disponibilidade 24x7, mas "para aplicações de baixo ciclo de trabalho".
- [BBVIDA]: em uso 24 horas, a taxa de falha fica abaixo de 2% ao ano nos primeiros três anos e meio e
  sobe a partir do quarto ano (perto de 35 mil horas); cerca de 90% dos discos chegam a quatro anos.
- [SCHROEDER07]: a taxa de troca "grew constantly with age" (cresce sem parar com a idade), sem esperar
  os 5 anos nominais.

**Veredito:** **escolha nossa**. Nenhuma fonte dá um número de horas. 30 mil horas são uns 3 anos e meio
ligado sem parar, perto de onde a Backblaze vê o desgaste começar. Para disco de mesa projetado para
2.400 h por ano, 30 mil horas são mais de 12 anos de uso nominal, então o limite não é severo.

### `vida-usada` (SSD e NVMe) — Uso

**O que a regra diz:** 80% a 99% → ressalva; 100% ou mais → não usar.

**Fonte:**
- [NVME14], Figura 194, byte 05 ("Percentage Used"): estimativa do fabricante; 100 quer dizer que a
  resistência prevista acabou, mas "may not indicate an NVM subsystem failure"; pode passar de 100 e
  satura em 255.
- [ACS3], A.5.7.3: o SSD SATA tem o mesmo indicador, com a mesma ressalva.
- [FAST16], seção 4.2.1: os erros não disparam de repente quando o SSD passa do limite de ciclos de
  gravação previsto; crescem devagar.

**Veredito:** **escolha nossa**. O significado de 80 e 100 é o do padrão (sustentado). Mandar "não usar"
em 100 é decisão de negócio: o padrão e o estudo dizem que 100 não é falha. Desde 10/12/2026 (proposta P8,
aprovada) o motivo em 100% diz "A vida útil prevista pelo fabricante acabou. Isso não quer dizer que o disco
parou, mas ele passou do que era esperado."

### `desgaste-nao-avaliado` (SSD SATA) — Uso

**O que a regra diz:** SSD SATA sempre recebe ressalva nesta etapa, porque o programa ainda não lê o
desgaste.

**Fonte:** [ACS3], A.5 e A.5.7: o padrão tem o "Percentage Used Endurance Indicator" (detalhes na
Parte 3). O indicador é opcional: o disco diz, nos sinalizadores, se o suporta e se o valor é válido.

**Veredito:** **escolha nossa** (provisória até a etapa 5). Sem medir o desgaste, não dá para dizer
"pode usar" com honestidade.

### `temperatura-maxima` — Trato

**O que a regra diz:** maior temperatura já registrada acima de 55 °C → ressalva.

**Fonte:**
- Folhas de dados: [SG-VIDEO] carcaça até 60 °C; [SG-BARRA] carcaça até 60 °C; [WD-SCORPIO] operação de
  0 a 60 °C; [HIT-7K1000D] ambiente de 0 a 60 °C; [HIT-Z5K320] operação até 55 °C.
- [GOOGLE], seção 3.4: pouca relação entre temperatura média e falha; efeito só nas temperaturas mais
  altas e em discos de 3 a 4 anos.
- [BBTEMP]: dentro da faixa do fabricante, nenhuma relação geral entre temperatura e falha.
- [ACS3], A.5.8: o padrão tem um registro de temperatura com a maior temperatura desde a fabricação e
  a temperatura máxima de operação especificada pelo próprio disco.

**Veredito:** **escolha nossa**, compatível com as folhas. 55 °C deixa 5 °C de folga abaixo do limite de
60 °C da maioria. Os estudos dizem que calor moderado pesa pouco, então ressalva (não "não usar") é o
nível certo. O Seagate 500 GB, com 64 °C, passou do limite de 60 °C da carcaça da sua própria folha.

### `temperatura-atual` (HD) — Trato

**O que a regra diz:** temperatura agora acima de 50 °C → ressalva.

**Fonte:** as mesmas folhas (limite de 55 a 60 °C) e os mesmos estudos da regra anterior.

**Veredito:** **escolha nossa**. Na leitura o disco está parado ou com pouco trabalho; 50 °C nesse estado
indica ventilação ruim. O número fica abaixo dos limites das folhas, por isso ressalva.

### `limite-do-fabricante-temperatura` (itens BE e C2) — Trato

**O que a regra diz:** item de temperatura (os da lista `itensForaDoLimiteNoPassado`, hoje BE e C2) com
valor atual igual ou abaixo do limite do fabricante na hora da leitura → ressalva, com o pedido de esperar o
disco esfriar e ler de novo. Vale também quando o fabricante marca o item como pré-falha.

**Fonte:** não encontrei fonte pública. O [WDKB] diz que disco que falha um item crítico deve ser trocado,
sem separar a temperatura dos outros.

**Veredito:** **escolha nossa**, decisão do autor em 10/12/2026. Até as regras 2026.12.4 o item de
temperatura marcado como pré-falha dava "não usar" pela regra `limite-do-fabricante-prefalha`. Calor na hora
da leitura passa quando o disco esfria, ao contrário de setor realocado ou erro de leitura: condenar o disco
por isso reprovaria um disco bom lido logo depois de trabalhar muito. O ponto fraco: um disco que esquenta
sempre, por defeito dele, também sai só com ressalva; a ressalva continua na leitura com o disco frio, e a
regra `temperatura-maxima` guarda o histórico.

### `nvme-aviso-de-temperatura` — Trato

**O que a regra diz:** bit 1 do aviso crítico → ressalva.

**Fonte:** [NVME14], Figura 194: bit 1 liga quando a temperatura está acima do limite de
superaquecimento ou abaixo do limite de frio. O bit mostra o estado atual, não o passado.

**Veredito:** **sustentada**. Ressalva é coerente: é condição de agora, que some quando o disco esfria.

### `erros-de-cabo` (item C7) — Trato

**O que a regra diz:** só aviso informativo, não muda o veredito.

**Fonte:**
- [GOOGLE], seção 3.5.5: os erros de CRC indicam mais problema de cabo e conector do que de disco; a
  relação com falha é fraca; 2% da população tinha esses erros.
- [WDKB]: o item 199 conta erros de transferência pelo cabo da interface.

**Veredito:** **sustentada**. O Hitachi 500 GB, com cerca de 208 mil erros de CRC, mostra cabo ou
adaptador ruim em algum momento, não disco ruim por si.

### `erros-de-cabo-subindo` (item C7) — Trato

**O que a regra diz:** o contador de erros de comunicação aumentou entre a leitura de antes e a de depois
do teste → ressalva, com o conselho de cabo (o mesmo do `ConselhoDeCabo`, que segue a regra do conselho
seguro).

**Fonte:** a mesma da regra `erros-de-cabo` ([GOOGLE] 3.5.5): esses erros indicam mais cabo e conector do
que disco. Nenhuma fonte trata do aumento durante uma sessão.

**Veredito:** **escolha nossa**, pedida na seção 5 do desenho ("CRC subindo durante a sessão"). O valor
antigo só informa; o que sobe agora mostra cabo ou adaptador com problema neste momento, e a ressalva
avisa sem condenar o disco.

### `pancadas` (item BF) — Trato

**O que a regra diz:** só aviso informativo.

**Fonte:** não encontrei fonte pública primária sobre o item BF.

**Veredito:** **escolha nossa**. O significado e a escala variam por fabricante, e não achei estudo
ligando o item a falha. Mostrar sem julgar é o mais honesto.

### `quedas` (item FE) — Trato

**O que a regra diz:** só aviso informativo.

**Fonte:** não encontrei fonte pública primária sobre o item FE. O [ACS3], A.5.3, tem uma página padrão
de estatísticas de queda livre ("Free Fall Statistics", página 02h), o que mostra que o conceito existe
no padrão, mas sem limite.

**Veredito:** **escolha nossa**, pelo mesmo motivo de `pancadas`.

### `voos-altos` (item BD, só Seagate) — Trato

**O que a regra diz:** só aviso informativo, e só nos discos Seagate.

**Fonte:** não encontrei fonte pública primária sobre o item BD; a Seagate não publica o formato [SGKB].

**Veredito:** **escolha nossa**, decisão do autor em 10/12/2026. O item foi visto nos dois Seagate de teste
(o ST2000DM008 tem 566 e continua "pode usar"). Sem escala publicada e sem estudo ligando o item a falha,
mostrar sem julgar é o mais honesto. Nas outras marcas o item não é lido.

### `nvme-desligamentos-sem-aviso` — Trato

**O que a regra diz:** só aviso informativo, quando o contador é maior que zero.

**Fonte:** [NVME14], Figura 194, bytes 144 a 159 ("Unsafe Shutdowns"): o padrão define o contador e não dá
limite.

**Veredito:** **escolha nossa**, decisão do autor em 10/12/2026. Quase todo disco usado tem alguns (os dois
NVMe de teste têm 56 e 122 e continuam "pode usar").

### `nvme-reducao-por-temperatura` — Trato

**O que a regra diz:** só aviso informativo, com a soma das vezes em que o disco reduziu a velocidade para
esfriar, quando a soma é maior que zero.

**Fonte:** [NVME14], Figura 194, bytes 216 a 219 e 220 a 223 ("Thermal Management Temperature 1 Transition
Count" e "Temperature 2"): o padrão define os contadores e não dá limite. Disco sem o recurso informa zero.

**Veredito:** **escolha nossa**, decisão do autor em 10/12/2026. A redução é proteção do disco, não
defeito. Os deslocamentos dos bytes vêm do padrão e batem com um dos NVMe de teste (33 vezes); não foram
conferidos contra outro programa.

### `leitura-incoerente` — Leitura

**O que a regra diz:** leitura incoerente → sem dados suficientes, e nenhuma outra regra é aplicada.

**Fonte:** [GOOGLE], seção 3: quando um dado do disco era claramente impossível, o estudo descartava
**todo** o registro daquele disco, porque um dado falso põe em dúvida os outros.

**Veredito:** **escolha nossa**, com apoio no método do [GOOGLE], que faz a mesma coisa.

### `dados-minimos` — Leitura

**O que a regra diz:** sem 05, C5, limites ou autodiagnóstico (HD), ou sem o registro de saúde (NVMe) →
sem dados suficientes.

**Fonte:** [GOOGLE], seção 3.5.6: mais de 56% dos discos que falharam não tinham nenhuma contagem nos
quatro sinais fortes, e mais de 36% não tinham nenhum sinal. Isso apoia a frase do laudo de que nenhum
programa garante que o disco não vai falhar.

**Veredito:** **escolha nossa**. Os itens exigidos são os que os estudos mostram ter mais peso; sem
eles, aprovar seria chute.

## Parte 2: a tabela de fabricantes

Fato geral, antes das linhas:

- [ACS3], tabela 130: no bloco de dados do SMART, os bytes 0 a 361 (onde ficam os itens e seus valores
  brutos) são **específicos de cada fabricante**. O padrão não define o formato dos brutos.
- [SGKB]: "As a matter of policy, Seagate does not publish attributes and thresholds." A Seagate diz
  que os itens e limites são proprietários e que não dá suporte a programa de terceiros que os leia.
- Existe um documento da Seagate chamado "SMART Attribute Specification" (março de 2011), citado em
  resultados de busca e hospedado em https://grimore.org/_media/fuss/seagate_smart_attribute_specification.pdf.
  **Não consegui abrir**: o site devolveu uma página de verificação contra robôs. Não o cito como apoio.

Por isso, quase todas as linhas abaixo só têm como base o que foi visto nos discos de teste do autor.

### Contagem simples (05, C4, C5, C6, C7, C1, 0A, B8, BB, BF, FE): os 6 bytes brutos inteiros, em qualquer família

**O que a tabela diz:** o bruto inteiro é a contagem, em qualquer fabricante, inclusive família
desconhecida.

**Fonte:** [WDKB] descreve o bruto do 05 como "contagem dos setores ruins remapeados" e o do 193 (C1),
197 (C5), 198 (C6) e 199 (C7) como contagens. Para os outros fabricantes não há documento público, e o
[ACS3] diz que o formato é do fabricante.

**Veredito:** **escolha nossa** (sustentada só para Western Digital). Ler o bruto inteiro como contagem é
o costume geral e bateu com todos os discos de teste. O risco é algum fabricante empacotar mais de um
número nesses itens, como a Seagate faz no BC.

### BC (tempo esgotado de comando), Seagate: 16 bits baixos

**O que a tabela diz:** no Seagate, o bruto `0x003200320032` são três contadores de 16 bits, e o
primeiro (50) é o total.

**Fonte:** não encontrei fonte pública que eu tenha conseguido abrir (ver nota sobre o documento da
Seagate acima).

**Veredito:** **escolha nossa: observado nos discos de teste de 07/12/2026**, sem fonte primária. A
leitura em três partes iguais (50, 50, 50) torna a interpretação bem provável, mas não confirmada.

### BC, Western Digital, Hitachi e Toshiba: bruto inteiro

**Fonte:** não encontrei fonte pública.

**Veredito:** **escolha nossa** (sem disco de teste com BC diferente de zero nessas famílias).

### 09 (horas ligadas), Seagate: 32 bits baixos

**O que a tabela diz:** o bruto `0xCD5500001FCA` vale 8.138 horas; os bytes de cima guardam outra coisa.

**Fonte:** [WDKB] diz que a unidade do 09 muda conforme o fabricante (horas, minutos ou segundos). Para o
formato da Seagate, não encontrei fonte pública que eu tenha conseguido abrir.

**Veredito:** **escolha nossa: observado nos discos de teste**. Os 32 bits baixos dão um número coerente
com o uso do disco; o bruto inteiro daria um número impossível. O [ACS3], A.5.4.4, tem as horas ligadas
num campo padrão de 32 bits (proposta P2), o que permitiria conferir.

### 09, Western Digital e Hitachi: bruto inteiro (Toshiba: não avaliado desde 10/12/2026)

**Fonte:** [WDKB]: o bruto do 09 é a contagem de horas ligadas (ou minutos/segundos conforme o fabricante).
Para Hitachi e Toshiba não há fonte.

**Veredito:** **sustentada** para Western Digital (o WD de teste deu 15.417 horas, coerente);
**escolha nossa: observado nos discos de teste** para Hitachi (19.333 h). Toshiba não tem fonte nem disco
de teste: por decisão do autor em 10/12/2026, horas, temperatura atual e temperatura máxima do Toshiba saem
como "não avaliado" até um Toshiba ser medido. As contagens simples (05, C5, C6 e as outras) continuam lidas.

### Temperatura atual: byte mais baixo do bruto do C2, nas quatro famílias

**Fonte:** [WDKB]: "Lowest byte of the raw value contains the exact temperature value" (graus Celsius).

**Veredito:** **sustentada** para Western Digital; **escolha nossa: observado nos discos de teste** para
Seagate (35 °C) e Hitachi (37 °C); Toshiba sem fonte e sem disco de teste.

### Temperatura máxima, Seagate: valor "pior" do C2

**O que a tabela diz:** no Seagate, o campo "pior" do item C2 guarda a maior temperatura (64 no Seagate
500 GB, 48 no ST2000).

**Fonte:** não encontrei fonte pública.

**Veredito:** **escolha nossa: observado nos discos de teste**, sem fonte primária. É a linha mais frágil
da tabela, porque usa o campo "pior" de um jeito diferente do normal; e é ela que dá a ressalva de
temperatura do Seagate 500 GB. O registro padrão de temperatura do [ACS3] (página 05h, "Highest
Temperature") resolveria isso nos discos que o têm (proposta P2).

### Temperatura máxima, Seagate sem C2: 100 − "pior" do BE

**Fonte:** não encontrei fonte pública. Nenhum dos discos de teste cai neste caso (os dois Seagate têm C2),
mas nos dois a relação aparece nos dados: ST500VT000, "pior" do BE 36 e "pior" do C2 64; ST2000DM008,
"pior" do BE 52 e "pior" do C2 48 (100 − 36 = 64 e 100 − 52 = 48, nas capturas e relatórios de teste).

**Veredito:** **escolha nossa: observado nos discos de teste**, sem fonte primária. Proposta P9 resolvida
pela observação.

### Temperatura máxima, Hitachi: bytes 4 e 5 do bruto do C2

**O que a tabela diz:** no bruto `0x003200120025`, 0x25 = 37 °C agora, 0x12 = 18 °C mínima, 0x32 = 50 °C
máxima.

**Fonte:** não encontrei fonte pública. Os manuais de especificação da Hitachi (Travelstar 5K160, 5K320)
listam o item 194 como "Device Temperature", mas os trechos que achei não detalham os bytes do bruto.

**Veredito:** **escolha nossa: observado nos discos de teste**. Os três números são temperaturas
plausíveis e a ordem (agora, mínima, máxima) é coerente.

### Western Digital, Toshiba e família desconhecida: sem temperatura máxima; família desconhecida: sem horas, sem temperatura e sem BC

**Fonte:** [ACS3], tabela 130 (formato do fabricante) e [SGKB] (fabricante que não publica).

**Veredito:** **sustentada**. Não interpretar o que não está documentado é exatamente o que o padrão
recomenda, já que o formato é do fabricante.

## Parte 3: desgaste de SSD SATA no padrão ATA (para a etapa 5)

Fonte: [ACS3], anexo A.5.

- O registro é o **Device Statistics log**, endereço de registro **04h** (lido com READ LOG EXT ou
  pelo SMART READ LOG).
- A página é a **07h, "Solid State Device Statistics"** (A.5.7, tabela A.14).
- O campo é o **"Percentage Used Endurance Indicator"**, no QWord dos **bytes 8 a 15** da página:
  - bits 7:0 (o byte 8): o percentual (um byte, 0 a 255);
  - bits 63:56: os sinalizadores da estatística (tabela A.8): bit 63 = estatística suportada;
    bit 62 = valor válido; bit 61 = valor normalizado; bit 60 = suporta notificação; bit 59 =
    condição monitorada atingida.
  - Os bytes 0 a 7 da página são o cabeçalho, que traz o número da página (07h) e a revisão (0001h).
- Significado (A.5.7.3): estimativa do fabricante do percentual de vida usada; 100 = resistência
  prevista consumida, "may not indicate a device failure"; pode passar de 100; acima de 254 vira 255;
  atualizado uma vez por hora ligada; zerado na fábrica.
- Antes de ler, conferir a página 00h do mesmo registro (lista de páginas suportadas, A.5.2) e os
  bits 63 e 62 do campo: se não estiverem ligados, o desgaste não foi informado.

O mesmo registro tem outros campos padrão que servem à etapa 2 (proposta P2). Pela ordem das tabelas
do rascunho (conferir os deslocamentos no padrão final antes de programar):
- página 01h (General Statistics): horas ligadas ("Power-on Hours", A.5.4.4), bytes 16 a 23;
- página 03h (Rotating Media Statistics): "Head Load Events" (equivale ao C1), "Number of Reallocated
  Logical Sectors" (equivale ao 05), "Number of Mechanical Start Failures", "Number of Reallocation
  Candidate Logical Sectors" (equivale ao C5);
- página 04h (General Errors Statistics): "Number of Reported Uncorrectable Errors" (equivale ao BB);
- página 05h (Temperature Statistics): "Highest Temperature" (maior desde a fabricação, bytes 32 a 39)
  e "Specified Maximum Operating Temperature" (limite de operação informado pelo próprio disco).

## Propostas de mudança para o autor decidir

Só as marcadas como aplicadas foram aplicadas; as outras esperam a decisão. Para cada uma, o efeito nos
discos de teste.

**Decisões de 10/12/2026:** P4 aprovada para a etapa 5 (ainda não aplicada); P7 mantida como está (um erro
de mídia reprova); P8 aplicada (regras 2026.12.5); horas ligadas ficam em 30 mil. P2, P3, P5 e P6 continuam
sem decisão.

**P1. `erros-incorrigiveis-registrados` (BB): "não usar" a partir de 1, sem faixa de ressalva. APLICADA em
08/12/2026 (regras 2026.12.3).**
Motivo: a Backblaze troca o disco quando o 187 passa de zero [BB2014]. O próprio desenho chamou a faixa
1 a 99 de branda para venda.
Efeito nos discos de teste: nenhum. O Seagate 500 GB (BB = 4.149) já é "não usar"; os outros têm BB
zerado ou não têm o item. As provas de aceitação continuam passando; só mudaria algum teste unitário
que espere ressalva para BB entre 1 e 99, se existir.

**P2. Ler as estatísticas padrão do disco (registro 04h do ATA) antes da tabela de fabricantes.**
Motivo: o [ACS3] define horas ligadas, ciclos de carga da cabeça, setores realocados, candidatos a
realocação, erros incorrigíveis informados, maior temperatura e temperatura máxima de operação em campos
padrão, com sinalizador de "suportado" e "válido". Isso resolveria as linhas da tabela de fabricantes
sem fonte (horas e temperatura máxima do Seagate e do Hitachi) e permitiria julgar discos de família
desconhecida. A tabela de fabricantes ficaria como reserva para disco que não tem o registro.
Efeito nos discos de teste: não sei dizer sem ler os discos; não sei quais deles têm o registro 04h.
Se os valores padrão baterem com os da tabela, nada muda; se não baterem, isso mostra um erro de
interpretação na tabela. Pede uma rodada de captura nova.

**P3. `estacionamento-3-5`: usar o valor da folha de dados do modelo, e 300 mil só sem ela.**
Motivo: as folhas vão de 50 mil (7K1000 antigo) a 600 mil (ST2000DM008) [HIT-7K1000], [SG-BARRA]. Era o
que o desenho pedia. Começar com uma tabela pequena por modelo: ST2000DM008 = 600 mil;
HDS721050DLE630 = 300 mil.
Efeito nos discos de teste: nenhum no veredito. O Seagate 2 TB está limpo e continua "pode usar"
(com o limite de 600 mil, ainda mais folgado). O Hitachi 500 GB de 3,5" continua "não usar" pelos 616
realocados.

**P4. `temperatura-maxima`: quando o disco informar o próprio limite de operação (página 05h), comparar
com ele; sem isso, manter 55 °C.**
Motivo: as folhas têm limites de 55 °C a 60 °C, e o padrão permite ao disco dizer o seu [ACS3].
Opcional: um motivo mais forte no texto quando passar do limite da folha ("passou do limite de
operação do fabricante").
Efeito nos discos de teste: o Seagate 500 GB (64 °C) continua com ressalva e passa a ter um motivo mais
claro (64 °C contra 60 °C da carcaça na folha [SG-VIDEO]). O Hitachi 160 GB (máxima 50 °C) continua sem
achado. Os outros não mudam.

**P5. `realocados`: considerar "não usar" com menos de 10 para revenda.**
Motivo: o [GOOGLE] dá 1 como limite crítico (14 vezes mais risco em 60 dias). Contra: um ou dois setores
realocados num disco antigo é comum e muitos seguem funcionando anos [GOOGLE: cerca de 85% sobrevivem
8 meses depois da primeira realocação]. Sugestão moderada: manter como está e só endurecer se a
contagem aumentar entre duas leituras (isso o desenho já prevê no "antes e depois").
Efeito nos discos de teste: nenhum. O Hitachi 500 GB (616) é "não usar" em qualquer limite; os outros
têm 05 zerado.

**P6. `nvme-aviso-critico`: tratar também o bit 5 (região de memória persistente somente leitura ou não
confiável) como "não usar".**
Motivo: o bit existe desde o NVMe 1.4 [NVME14] e hoje seria ignorado.
Efeito nos discos de teste: nenhum (os dois NVMe não têm aviso crítico ligado, pelo que o plano dá a
entender; conferir na captura).

**P7. `nvme-erros-de-midia`: manter "não usar" a partir de 1, mas registrar o ponto fraco.**
Motivo: o [FAST16] mostra que muitos SSDs de servidor têm ao menos um erro incorrigível; a regra vai
reprovar uma parte grande dos SSDs usados de datacenter que aparecerem à venda. Alternativa: ressalva
com 1 e "não usar" se crescer entre leituras. Minha sugestão é manter, por ser disco para revenda a
leigo.
Efeito nos discos de teste: nenhum, se os dois NVMe (3% e 17% de vida usada) estão com o contador
zerado, como o plano indica ao esperar "pode usar".

**P8. `vida-usada`: mudar só o texto do motivo em 100%.**
Motivo: o padrão diz que 100 não quer dizer falha [NVME14], [ACS3]. O texto deve dizer que a vida útil
estimada pelo fabricante acabou e que por isso não se recomenda guardar dados nem vender.
Efeito nos discos de teste: nenhum (3% e 17%).

**P9. Temperatura máxima pelo BE no Seagate: deixar de usar até ter disco de teste ou fonte.**
**Resolvida pela observação (08/12/2026):** nos dois Seagate de teste, 100 − "pior" do BE dá o "pior" do C2
(ST500VT000: 36 ↔ 64; ST2000DM008: 52 ↔ 48). A linha fica, como "observado nos discos de teste".
Texto original da proposta: sem fonte e sem observação, a regra nunca tinha sido vista funcionando; um
Seagate sem C2 passaria a mostrar "temperatura máxima não avaliada" em vez de um número.

**P10. `estacionamento-3-5`: "não usar" acima de 1.200.000 ciclos, igual ao disco de 2,5". APLICADA em
08/12/2026 (regras 2026.12.3).**
Motivo: muitos discos antigos de notebook de 2,5" não informam o tamanho e caíam na regra mais branda do
3,5" (só ressalva). O WD2500BEVT usado nos testes é um deles. O mesmo corte vale agora para qualquer tamanho.
Efeito nos discos de teste: nenhum no veredito. O WD2500BEVT tem 115.072 ciclos e continua "pode usar"; o
Hitachi 160 GB, mesmo com o tamanho apagado, dá "não usar" com 2.405.980 ciclos.

**Não proponho** baixar o limite de horas ligadas (30 mil). A folha da BarraCuda (2.400 h/ano) poderia
sugerir um limite menor para disco de mesa, mas um limite de 20 mil horas daria ressalva ao Seagate 2 TB
(26.406 h) e ao Hitachi 500 GB (23.255 h), quebrando a prova de aceitação do Seagate 2 TB como "pode
usar", sem estudo que mostre falha nessa faixa.

## O que não consegui confirmar

- **Documento "SMART Attribute Specification" da Seagate (2011):** existe, mas o único endereço achado
  (grimore.org) bloqueia acesso automático. Por isso nenhuma linha Seagate da tabela de fabricantes tem
  fonte; todas ficam como "observado nos discos de teste". A própria Seagate diz que não publica esses
  dados [SGKB].
- **Formato do bruto de temperatura do Hitachi (mínima e máxima nos bytes de cima):** não achei
  documento da Hitachi que detalhe os bytes.
- **Seagate: "pior" do C2 como maior temperatura, e BE como 100 − temperatura:** sem fonte pública.
- **Toshiba:** não procurei nem achei nada específico; não há disco Toshiba nos testes.
- **Folha de dados do HTS543216A7A384:** só achei uma ficha de distribuidor de um Z5K320 de 160 GB
  [HIT-Z5K320]; não confirmei em documento da Hitachi que o modelo é dessa família nem a sua temperatura
  de operação. O valor de 600 mil ciclos é coerente com os outros discos de 2,5".
- **WD2500BEVT:** a coluna de 250 GB da folha [WD-SCORPIO] ficou na parte do PDF que não consegui ler;
  usei o valor da família (600 mil, 0 a 60 °C).
- **Itens B8, BF e FE:** nenhuma fonte primária.
- **Deslocamentos exatos das páginas 01h, 03h, 04h e 05h das estatísticas do dispositivo:** o texto
  extraído do PDF do rascunho embaralha as colunas das tabelas; os nomes dos campos estão certos, mas
  os bytes (exceto o percentual de vida usada, que está claro) devem ser conferidos no padrão antes de
  programar. Usei o rascunho do ACS-3 de 2013; versões mais novas (ACS-4, ACS-5) não foram abertas.
- **Estudo da Microsoft/Facebook sobre falhas de SSD:** não abri; o [FAST16] cobre o assunto.
