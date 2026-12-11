# Como contribuir

Obrigado pelo interesse. O Laudo de Disco é um programa para Windows (C# / .NET 10 + WPF) que lê HD, SSD e NVMe, dá um
veredito com os motivos e explica cada item para quem não é da área.

## Antes de escrever código

- **Erro ou ideia:** abra uma issue. Falha de segurança: veja o [SECURITY.md](SECURITY.md).
- **Mudança grande ou mudança de limite de uma regra:** abra uma issue antes, para combinar o caminho. Limite novo
  precisa de fonte pública (padrão ATA ou NVMe, documento do fabricante, estudo com dados) ou vem marcado como escolha
  do projeto, com o motivo. Veja [docs/regras/fontes.md](docs/regras/fontes.md).

## Regras que não se negociam

1. **O programa nunca escreve no disco analisado.** Nenhum comando de escrita, formatação, apagamento ou ajuste de
   configuração do disco. Disparar o autoteste do próprio disco é permitido, porque não altera dados. Há testes que
   reprovam qualquer chamada nova ao Windows fora da lista permitida.
2. **Leitura escrita aqui.** Sem smartmontools e sem copiar código ou base de modelos de outros programas. As fontes
   são a documentação pública do Windows e dos padrões ATA, SCSI/SAT e NVMe.
3. **Número de série não entra no repositório.** Dado de teste entra com a série trocada (`SERIE-TROCADA-000N`) e o
   WWN zerado; um teste confere isso em cada arquivo.
4. **Falta de dado nunca vira "saudável":** vira "não foi possível avaliar".
5. **Valor e limite de um item se casam pelo código do item**, nunca pela posição.
6. **O programa não envia nada para a internet.**
7. **Biblioteca nova** só com motivo forte e licença compatível com a GPL versão 3. Diga na issue qual é e por quê.
8. **Textos na tela sem jargão, em português e inglês, e todo erro diz o que fazer.** Todo conselho de mexer em cabo ou
   placa-mãe diz como fazer com segurança (há teste que reprova).
9. **Nenhum caminho fixo de máquina no código.**
10. **Nenhum teste automático toca em disco físico.** Os testes usam leituras gravadas e dublês.

## Como compilar e testar

```
dotnet build
dotnet test
```

A compilação não pode ter avisos e a suíte inteira tem de passar. Correção de defeito vem com um teste que falhava
antes dela.

## Licença das contribuições

O Laudo de Disco é distribuído sob a [GNU GPL versão 3](LICENSE). Ao mandar uma contribuição, você concorda que ela
seja distribuída sob a mesma licença.
