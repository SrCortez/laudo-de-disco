# Segurança

O Laudo de Disco roda com permissão de administrador e fala direto com os discos do computador. A promessa central do
programa é que ele **nunca escreve no disco analisado**. Uma falha nessa parte é coisa séria, e queremos saber dela
antes de todo mundo.

## O que conta como falha de segurança

- O programa enviar ao disco qualquer comando que não seja de leitura ou o autoteste curto do próprio disco.
- O programa gravar, apagar ou mudar qualquer coisa no disco analisado.
- Outro programa conseguir fazer o Laudo de Disco enviar um comando ao disco sem a pessoa pedir.
- "Salvar leitura" gravar fora do arquivo que a pessoa escolheu.
- Um arquivo salvo com "esconder os números de série" ainda trazer o número de série ou outro dado que identifique o
  disco.
- O programa enviar qualquer dado para a internet.

## Como avisar

**Não abra uma issue pública.** Use o aviso particular do GitHub: na página do repositório, aba **Security**, botão
**Report a vulnerability**. Conte a versão do programa, o Windows, o que você fez e o que aconteceu. Se tiver, junte o
texto de "Copiar detalhes" da janela de erro. Antes de mandar uma leitura salva, use a opção de esconder os números de
série.

## O que esperar

- Só a versão mais nova recebe correção.
- O projeto é mantido por uma pessoa, no tempo livre: a resposta pode levar alguns dias.
- Quem avisou é citado nas novidades da versão que corrige, se quiser.
