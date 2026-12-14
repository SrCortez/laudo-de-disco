# Changelog do Laudo de Disco

Todas as mudanças de cada versão, a mais nova primeiro.

O número da versão fica num lugar só: `Directory.Build.props`.

## [0.5.0] — versão de testes (14/12/2026)

- Histórico de avaliações: o programa anota cada avaliação completa enquanto ela roda. Se o computador desligar ou
  reiniciar no meio, ao abrir de novo ele avisa onde ela parou, e o botão Histórico de avaliações mostra todas.
- A linha de comando `sonda julgar` passa a considerar a avaliação completa gravada no arquivo (autoteste e
  superfície), como a janela.
- O resultado da superfície mostra a hora, além da data, em que a avaliação terminou.
- Quando a leitura fica guardada no próprio disco avaliado, a janela sugere copiar para outro lugar.
- Modelos para relatar erro, veredito que parece errado e ideia.

## [0.4.0] — versão de testes

Primeira versão pública.

- Lista os discos do computador e dá um veredito para cada um: pode usar, usar com ressalvas, não usar ou sem dados
  suficientes, com os motivos e um "?" que explica cada item.
- Lê HD e SSD SATA, discos em adaptador USB e NVMe, sem programa de terceiros.
- Avaliação completa: autoteste curto do próprio disco, leitura da superfície inteira com mapa, e comparação do disco
  antes e depois. Pode ser pausada e cancelada.
- Salvar leitura, com a opção de esconder os números de série, e abrir leitura salva ou relatório de texto do
  CrystalDiskInfo.
- Linha de comando (`sonda.exe`) para ler, julgar e avaliar.
- Português e inglês.
- Regras do veredito na versão 2026.12.5 (37 regras), com as fontes em `docs/regras/fontes.md`.

Limites desta versão: o desgaste de SSD SATA ainda não é medido; horas e temperatura de discos Toshiba não são
avaliadas; a avaliação completa ainda não foi conferida até o fim num disco ligado direto na placa-mãe.
