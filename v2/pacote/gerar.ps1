$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$v2 = Join-Path $raiz 'v2'
$trabalho = Join-Path $raiz 'build\pacote-mensagens'
$arquivos = Join-Path $trabalho 'Arquivos'
$assets = Join-Path $arquivos 'Assets'
$saida = Join-Path $raiz 'dist'
$nomeExe = 'MiniTela-R15M-V2-Mensagens.exe'
$iconeApp = Join-Path $v2 'icones\Aplicativo.ico'
[xml]$manifesto = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw
$versao = [version]$manifesto.Package.Identity.Version
$pacote = Join-Path $saida 'MiniTela-R15M-V2-Mensagens.msix'
$temporario = Join-Path $trabalho 'MiniTela-R15M-V2-Mensagens.msix'
$compilador = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

& (Join-Path $v2 'build.ps1') -Mensagens
New-Item -ItemType Directory -Force -Path $assets | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AppxManifest.xml') -Destination $arquivos -Force
Copy-Item -LiteralPath (Join-Path $saida $nomeExe) -Destination $arquivos -Force

Add-Type -AssemblyName System.Drawing
$codigoIniciador = Join-Path $PSScriptRoot 'IniciarMensagens.cs'
$iniciarBandeja = Join-Path $arquivos 'IniciarBandeja.exe'
& $compilador /nologo /target:winexe /platform:x64 /codepage:65001 /warnaserror+ /define:BANDEJA_AO_INICIAR "/out:$iniciarBandeja" $codigoIniciador
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar a inicialização pela bandeja.' }

$pngs = @{StoreLogo=50; Square44x44Logo=44; Square150x150Logo=150}
foreach ($recurso in $pngs.GetEnumerator()) {
    $icone = [Drawing.Icon]::new((Join-Path $v2 'icones\Aplicativo.ico'), $recurso.Value, $recurso.Value)
    try {
        $imagem = [Drawing.Bitmap]::new($recurso.Value, $recurso.Value)
        $tela = [Drawing.Graphics]::FromImage($imagem)
        try {
            $tela.DrawIcon($icone, [Drawing.Rectangle]::new(0, 0, $recurso.Value, $recurso.Value))
            $imagem.Save((Join-Path $assets ($recurso.Key + '.png')), [Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $tela.Dispose()
            $imagem.Dispose()
        }
    } finally { $icone.Dispose() }
}

$empacotador = Join-Path $trabalho 'Empacotador.exe'
& $compilador /nologo /target:exe /platform:x64 /codepage:65001 /warnaserror+ "/out:$empacotador" (Join-Path $PSScriptRoot 'Empacotador.cs')
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o auxiliar de empacotamento.' }
& $empacotador $arquivos $temporario
if ($LASTEXITCODE -ne 0) { throw 'O Windows não conseguiu montar o pacote MSIX.' }
Copy-Item -LiteralPath $temporario -Destination $pacote -Force
$iniciador = Join-Path $saida 'IniciarMiniTelaMensagens.exe'
& $compilador /nologo /target:winexe /platform:x64 /codepage:65001 /warnaserror+ "/win32icon:$iconeApp" "/out:$iniciador" $codigoIniciador
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o iniciador de Mensagens.' }

$publicacao = Join-Path $saida ('beta-' + $versao.ToString(3))
New-Item -ItemType Directory -Force -Path $publicacao | Out-Null
$instalador = Join-Path $publicacao ('MiniTela-R15M-Instalar-' + $versao.ToString(3) + '-beta-x64.exe')
$codigoInstalador = Join-Path $PSScriptRoot 'InstalarMiniTela.cs'
$opcoes = '/nologo','/target:winexe','/platform:x64','/codepage:65001','/langversion:5','/warnaserror+','/optimize+',
    '/main:InstalarMiniTela','/reference:System.Windows.Forms.dll','/reference:System.Xml.Linq.dll','/reference:System.IO.Compression.dll',
    "/win32icon:$iconeApp","/out:$instalador","/resource:$temporario,MiniTelaR15M.Instalacao.msix"
& $compilador @opcoes $codigoInstalador $codigoIniciador
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o instalador beta.' }
$verificacao = Start-Process -FilePath $instalador -ArgumentList '--verificar' -Wait -PassThru -WindowStyle Hidden
if ($verificacao.ExitCode -ne 0) { throw 'O instalador não passou na conferência do pacote interno.' }

$hash = Get-FileHash -LiteralPath $instalador -Algorithm SHA256
('{0}  {1}' -f $hash.Hash.ToLowerInvariant(), (Split-Path -Leaf $instalador)) |
    Set-Content -LiteralPath (Join-Path $publicacao 'SHA256.txt') -Encoding ascii
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LEIA-ME-INSTALACAO.txt'),(Join-Path $PSScriptRoot 'AdaptativoNotas.mitl') -Destination $publicacao -Force
Get-Item -LiteralPath $instalador,$pacote,$iniciador | Select-Object FullName,Length
