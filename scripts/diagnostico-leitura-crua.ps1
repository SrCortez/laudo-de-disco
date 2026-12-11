# Le um disco do comeco, somente leitura, SEM usar nada do Laudo de Disco: sem SMART, sem autoteste, sem tempo
# limite e sem cancelamento. Serve para separar "o adaptador USB / o disco cai sozinho" de "o nosso programa derruba".
# Se esta leitura tambem cair, a causa nao e o programa.
#
# Uso (PowerShell como administrador):  .\diagnostico-leitura-crua.ps1 -Disco 3 -GB 20
# Nao grava nada no disco. O resultado vai para a tela e para %TEMP%\leitura-crua-discoN.txt (sem numero de serie).
param(
    [Parameter(Mandatory)] [int] $Disco,
    [int] $GB = 20
)

$ErrorActionPreference = 'Stop'
$registro = Join-Path $env:TEMP "leitura-crua-disco$Disco.txt"
function Anotar([string] $linha) {
    $texto = "{0:HH:mm:ss} {1}" -f (Get-Date), $linha
    Write-Host $texto
    Add-Content -Path $registro -Value $texto -Encoding utf8
}

$info = Get-Disk -Number $Disco
Anotar "Disco $Disco, $($info.FriendlyName), $($info.BusType), $([int]($info.Size / 1GB)) GB. Lendo $GB GB, somente leitura."

$bloco = 1MB
$memoria = New-Object byte[] $bloco
$alvo = [Math]::Min([long]$GB * 1GB, $info.Size - ($info.Size % $bloco))
$fluxo = $null
try {
    $fluxo = New-Object System.IO.FileStream("\\.\PhysicalDrive$Disco", [System.IO.FileMode]::Open,
        [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite, $bloco)
    $relogio = [System.Diagnostics.Stopwatch]::StartNew()
    [long] $lidos = 0
    $proximoRelato = 256MB
    $maisLento = 0.0
    while ($lidos -lt $alvo) {
        $antes = $relogio.Elapsed.TotalSeconds
        $n = $fluxo.Read($memoria, 0, $bloco)
        $demora = $relogio.Elapsed.TotalSeconds - $antes
        if ($n -le 0) { Anotar "O disco devolveu zero bytes em $([int]($lidos / 1MB)) MB."; break }
        if ($demora -gt $maisLento) { $maisLento = $demora }
        if ($demora -ge 1) { Anotar ("Bloco lento em {0} MB: {1:N1} s" -f [int]($lidos / 1MB), $demora) }
        $lidos += $n
        if ($lidos -ge $proximoRelato) {
            Anotar ("{0,6} MB lidos, {1:N0} MB/s em media, bloco mais lento {2:N2} s" -f [int]($lidos / 1MB),
                ($lidos / 1MB / $relogio.Elapsed.TotalSeconds), $maisLento)
            $proximoRelato += 256MB
        }
    }
    Anotar ("FIM SEM ERRO: {0} MB em {1:N0} s." -f [int]($lidos / 1MB), $relogio.Elapsed.TotalSeconds)
}
catch {
    Anotar ("ERRO em {0} MB depois de {1:N0} s: {2}" -f [int]($lidos / 1MB), $relogio.Elapsed.TotalSeconds, $_.Exception.Message)
}
finally {
    if ($fluxo) { $fluxo.Dispose() }
}
Anotar "Registro em $registro"
Read-Host 'Enter para fechar'
