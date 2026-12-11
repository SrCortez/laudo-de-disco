# Licenças de terceiros

Os avisos que acompanham o Laudo de Disco estão em [portatil/LICENCAS.txt](portatil/LICENCAS.txt). O
`scripts/empacotar.ps1` copia esse arquivo para a pasta do programa, ao lado do `LEIA-ME.txt`, junto com o texto da GPL
(`LICENCA-GPL-3.0.txt`).

## O que é distribuído e de onde veio cada texto

Os textos são cópias dos arquivos dos próprios pacotes, sem alteração. **Ao mudar a versão do .NET ou de um pacote,
copie de novo.**

| O que | Versão | Arquivo de origem |
|---|---|---|
| CommunityToolkit.Mvvm | 8.4.2 | pacote NuGet: `License.md` e `ThirdPartyNotices.txt` |
| .NET (runtime) | 10.0.15 | pacote `microsoft.netcore.app.runtime.win-x64`: `LICENSE.TXT` e `THIRD-PARTY-NOTICES.TXT` |
| WPF / Windows Desktop | 10.0.15 | pacote `microsoft.windowsdesktop.app.runtime.win-x64`: `LICENSE`; avisos de terceiros do SDK 10.0.404 (`Microsoft.NET.Sdk.WindowsDesktop`) |
| Termos da biblioteca .NET | - | `LICENSE.txt` da instalação do .NET |

**Não achado** (conferir antes de distribuir):

- licença própria de `D3DCompiler_47_cor3.dll` e `vcruntime140_cor3.dll`, que vêm com o WPF;
- avisos de terceiros dentro do pacote do Windows Desktop (por isso foram usados os do SDK).

## O que não é de terceiros

A leitura dos discos, as regras e os textos de ajuda foram escritos neste projeto. O tema da janela e a janela de erro
vieram do PS2 Kit, do mesmo autor, também sob a GPL versão 3.
