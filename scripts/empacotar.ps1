# Monta a pasta do programa: a janela (LaudoDisco.exe) e a sonda (sonda.exe) juntas, sem precisar instalar o .NET.
# Uso: .\scripts\empacotar.ps1   -> publish\LaudoDisco
# So compila e copia arquivos: nao le disco, nao pede administrador e nao envia nada a lugar nenhum.
# A pasta publish\LaudoDisco e apagada e refeita a cada vez; as outras pastas de publish\ nao sao mexidas.
# Texto sem acento de proposito: o PowerShell 5.1 le .ps1 sem BOM como ANSI.
$ErrorActionPreference = 'Stop'

$raiz = Split-Path $PSScriptRoot -Parent
$saida = Join-Path $raiz 'publish\LaudoDisco'
$app = Join-Path $raiz 'src\LaudoDisco.App\LaudoDisco.App.csproj'
$sonda = Join-Path $raiz 'src\LaudoDisco.Sonda\LaudoDisco.Sonda.csproj'
$leiaMe = Join-Path $raiz 'docs\portatil\LEIA-ME.txt'
$readMe = Join-Path $raiz 'docs\portatil\README.txt'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Nao achei o dotnet. Instale o SDK do .NET 10 (ou abra um terminal que o tenha) e rode de novo.'
}
foreach ($arquivo in @($app, $sonda, $leiaMe, $readMe)) {
    if (-not (Test-Path -LiteralPath $arquivo)) { throw "Nao achei $arquivo. Rode o roteiro de dentro de uma copia completa do repositorio." }
}

# Limpa so a pasta do pacote (confere que ela esta mesmo dentro de publish\ antes de apagar).
$pastaPublish = Join-Path $raiz 'publish'
if ((Split-Path $saida -Parent) -ne $pastaPublish) { throw 'Caminho de saida inesperado; nada foi apagado.' }
if (Test-Path -LiteralPath $saida) { Remove-Item -LiteralPath $saida -Recurse -Force }
New-Item -ItemType Directory -Force $saida | Out-Null

# Autocontido (roda sem o .NET instalado), 64 bits. Sem arquivo unico e sem corte de codigo: o WPF e o JSON por reflexao precisam do que esta la.
# Depuracao embutida na dll (sem .pdb no pacote; a pilha no registro de erros continua com arquivo e linha) e o caminho
# do repositorio trocado por um nome neutro (PathMap), para nenhum caminho desta maquina ir dentro dos binarios. Sem o
# mapa de fontes (Source Link) que o SDK poe sozinho: ele guarda o caminho da maquina e o endereco do repositorio.
# Compila do zero (--no-incremental): uma compilacao anterior, feita sem estas opcoes, seria reaproveitada como esta.
$opcoes = @('-c', 'Release', '-r', 'win-x64', '--self-contained', '--nologo', '-p:DebugType=embedded', "-p:PathMap=$raiz=LaudoDisco", '-p:EnableSourceLink=false')
foreach ($projeto in @($app, $sonda)) {
    Write-Output "Publicando $(Split-Path $projeto -Leaf) ..."
    & dotnet build $projeto @opcoes --no-incremental
    if ($LASTEXITCODE -eq 0) { & dotnet publish $projeto @opcoes --no-build -o $saida }
    if ($LASTEXITCODE -ne 0) {
        throw "A publicacao de $(Split-Path $projeto -Leaf) falhou (codigo $LASTEXITCODE). Leia as mensagens acima, corrija e rode de novo. Se o erro falar de arquivo em uso, feche o LaudoDisco e a sonda e tente outra vez."
    }
}

foreach ($exe in @('LaudoDisco.exe', 'sonda.exe')) {
    if (-not (Test-Path -LiteralPath (Join-Path $saida $exe))) { throw "O pacote ficou sem $exe. Rode de novo e leia as mensagens da publicacao." }
}

# Os textos em ingles ficam na pasta en\ (um arquivo de recursos por projeto); sem ela o programa mostra tudo em portugues.
foreach ($recurso in @('en\LaudoDisco.resources.dll', 'en\LaudoDisco.Core.resources.dll', 'en\sonda.resources.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $saida $recurso))) { throw "O pacote ficou sem $recurso (os textos em ingles). Rode de novo e leia as mensagens da publicacao." }
}

# Confere o pacote: nenhum .pdb, e nenhum caminho desta maquina (o do repositorio e o da pasta do usuario, tambem na forma
# escrita em JSON) dentro dos binarios do programa, contando a depuracao embutida, que vem comprimida e e aberta antes.
$pdbs = @(Get-ChildItem -LiteralPath $saida -Recurse -File -Filter '*.pdb')
if ($pdbs.Count -gt 0) { throw "O pacote ficou com $($pdbs.Count) arquivo(s) .pdb ($($pdbs[0].Name)). Confira o -p:DebugType=embedded acima." }
$proibidos = @($raiz, $env:USERPROFILE) | Where-Object { $_ }
$proibidos = @($proibidos) + @($proibidos | ForEach-Object { $_.Replace('\', '\\') })
$latin1 = [System.Text.Encoding]::GetEncoding(28591)
$binarios = @('LaudoDisco.exe', 'LaudoDisco.dll', 'LaudoDisco.Core.dll', 'LaudoDisco.Leitura.dll', 'sonda.exe', 'sonda.dll',
    'en\LaudoDisco.resources.dll', 'en\LaudoDisco.Core.resources.dll', 'en\sonda.resources.dll')
foreach ($binario in $binarios) {
    $bytes = [System.IO.File]::ReadAllBytes((Join-Path $saida $binario))
    $texto = $latin1.GetString($bytes) + [System.Text.Encoding]::Unicode.GetString($bytes)
    $embutida = $latin1.GetString($bytes).IndexOf('MPDB', [System.StringComparison]::Ordinal)
    if ($embutida -ge 0) {
        $fluxo = New-Object System.IO.MemoryStream(, $bytes)
        $fluxo.Position = $embutida + 8
        $aberta = New-Object System.IO.MemoryStream
        $deflate = New-Object System.IO.Compression.DeflateStream($fluxo, [System.IO.Compression.CompressionMode]::Decompress)
        $deflate.CopyTo($aberta)
        $deflate.Dispose()
        $texto += $latin1.GetString($aberta.ToArray())
    }
    foreach ($caminho in $proibidos) {
        if ($texto.IndexOf($caminho, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
            throw "O arquivo $binario guarda um caminho desta maquina. Confira o -p:PathMap e o -p:EnableSourceLink acima."
        }
    }
}

# As instrucoes nos dois idiomas: LEIA-ME.txt (portugues) e README.txt (ingles).
foreach ($instrucoes in @($leiaMe, $readMe)) {
    Copy-Item -LiteralPath $instrucoes -Destination $saida -Force
    if (-not (Test-Path -LiteralPath (Join-Path $saida (Split-Path $instrucoes -Leaf)))) { throw "O pacote ficou sem $(Split-Path $instrucoes -Leaf). Rode de novo." }
}

# As licencas acompanham o programa: a GPL do proprio programa e os avisos do que e de terceiros (docs\licencas-de-terceiros.md).
$licencas = @{ 'LICENSE' = 'LICENCA-GPL-3.0.txt'; 'docs\portatil\LICENCAS.txt' = 'LICENCAS.txt' }
foreach ($origem in $licencas.Keys) {
    $de = Join-Path $raiz $origem
    if (-not (Test-Path -LiteralPath $de)) { throw "Nao achei $de. Rode o roteiro de dentro de uma copia completa do repositorio." }
    Copy-Item -LiteralPath $de -Destination (Join-Path $saida $licencas[$origem]) -Force
}

# A pasta log (registro de erros) e criada pelo programa ao rodar, ao lado do exe; nao vai no pacote.
$arquivos = @(Get-ChildItem -LiteralPath $saida -Recurse -File)
$tamanho = ($arquivos | Measure-Object -Property Length -Sum).Sum
Write-Output ''
Write-Output "Pronto: $saida"
Write-Output ("  {0} arquivos, {1:N1} MB" -f $arquivos.Count, ($tamanho / 1MB))
Write-Output '  Abra LaudoDisco.exe (o Windows pede permissao de administrador).'
