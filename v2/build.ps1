param([switch]$Captura, [switch]$Mensagens)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$compilador = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compilador)) {
    throw 'Compilador C# do .NET Framework não encontrado.'
}

$saida = Join-Path $raiz 'dist'
$temporarios = Join-Path $raiz 'build'
New-Item -ItemType Directory -Force -Path $saida,$temporarios | Out-Null
$nomeApp = if ($Mensagens) { 'MiniTela-R15M-V2-Mensagens.exe' } else { 'MiniTela-R15M-V2-Bandeja.exe' }
$app = Join-Path $saida $nomeApp
$teste = Join-Path $temporarios 'PreviaV2Tests.exe'
$codigo = 'ContratoCena.cs','DesenhoPainel.cs','TemaWindows.cs','TemaFisico.cs','Previa.cs','PreviaTeclado.cs','PreviaBandeja.cs','PreviaMensagens.cs','PreviaMusica.cs','PreviaClima.cs','PreviaDesempenho.cs','PreviaNotas.cs','PreviaFoto.cs','TemaFoto.cs','EnviarTemaFoto.cs','PainelAoVivo.cs','JanelaTema.cs','RestauracaoTexture6.cs','JanelaBrilho.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
$codigo += 'Ahmi.cs','WindowsSerial.cs','PanelContent.cs','WindowsPageKey.cs','WindowsContent.cs','Clima.cs','DesempenhoWindows.cs','FotoPainel.cs' | ForEach-Object { Join-Path (Join-Path $raiz 'src') $_ }
$arquivoTeste = Join-Path $PSScriptRoot 'PreviaTests.cs'
$opcoes = '/nologo','/optimize+','/platform:x64','/codepage:65001','/langversion:5','/warnaserror+',
    '/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll'

$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$opcoes += "/reference:$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll"
foreach ($nome in 'Foundation','Media','UI','ApplicationModel','Storage') {
    $opcoes += "/reference:$metadata\Windows.$nome.winmd"
}

$opcoes += '/reference:System.Net.Http.dll','/reference:System.Web.Extensions.dll','/reference:System.Management.dll','/reference:System.IO.Compression.dll'
$iconeApp =  Join-Path $PSScriptRoot 'icones\Aplicativo.ico'
$iconeBandeja = Join-Path $PSScriptRoot 'icones\Bandeja.ico'
$modeloFoto = Join-Path $raiz 'tema\saida\AdaptativoNotas\Painel-projeto.zip'
if (-not (Test-Path -LiteralPath $modeloFoto)) {
    & (Join-Path $raiz 'tema\gerar-tema.ps1') -Estilo AdaptativoNotas
}
# As imagens de fonte são lidas da instalação local da Positivo quando se prepara uma foto.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$modeloPublicavel = Join-Path $temporarios 'Painel-projeto-sem-fontes.zip'
$origem = [IO.Compression.ZipFile]::OpenRead($modeloFoto)
try {
    $fluxo = [IO.File]::Create($modeloPublicavel)
    try {
        $destino = [IO.Compression.ZipArchive]::new($fluxo, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($entrada in $origem.Entries) {
                if ($entrada.FullName -notmatch '^(data\.json|(?:r|cd|clima|progresso|desempenho)-\d+(?:-\d+)*(?:-transparente)?\.(?:png|gif))$') { continue }
                $ler = $entrada.Open()
                try {
                    $gravar = $destino.CreateEntry($entrada.FullName).Open()
                    try { $ler.CopyTo($gravar) } finally { $gravar.Dispose() }
                } finally { $ler.Dispose() }
            }
        } finally { $destino.Dispose() }
    } finally { $fluxo.Dispose() }
} finally { $origem.Dispose() }
$opcoes += "/win32icon:$iconeApp", "/resource:$iconeBandeja,MiniTelaR15M.V2.Bandeja.ico",
    "/resource:$modeloPublicavel,MiniTelaR15M.V2.TemaFoto.zip"

& $compilador @opcoes /target:exe /main:MiniTelaR15M.V2.PreviaTests "/out:$teste" @codigo $arquivoTeste
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes da prévia.' }

$argumentos = @()
if ($Captura) {
    $argumentos += (Join-Path $temporarios 'PainelV2-Bandeja-Escuro.png')
    $argumentos += (Join-Path $temporarios 'PainelV2-Bandeja-Claro.png')
}
& $teste @argumentos
if ($LASTEXITCODE -ne 0) { throw 'A validação offline da prévia falhou.' }

& $compilador @opcoes /target:winexe /main:MiniTelaR15M.V2.Program "/out:$app" @codigo
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar a prévia.' }
Get-Item -LiteralPath $app | Select-Object FullName,Length
