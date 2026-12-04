$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Compilador C# do .NET Framework não encontrado.'
}
$destination = Join-Path $PSScriptRoot 'dist'
$testOutput = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force -Path $destination,$testOutput | Out-Null
$app = Join-Path $destination 'MiniTela-R15M-0.3.exe'
$offline = Join-Path $testOutput 'OfflineTests.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File |
    ForEach-Object FullName)
$test = Join-Path $PSScriptRoot 'tests\OfflineTests.cs'
$options = '/nologo','/optimize+','/platform:x64','/codepage:65001','/langversion:5','/warnaserror+',
    '/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll'

$runtime = Split-Path -Parent $compiler
$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$options += '/reference:System.Net.Http.dll','/reference:System.Web.Extensions.dll','/reference:System.Management.dll',
    "/reference:$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll"
foreach ($name in 'Foundation','Media','UI','ApplicationModel','Storage') {
    $options += "/reference:$metadata\Windows.$name.winmd"
}
& $compiler @options /target:exe /main:MiniTelaR15M.OfflineTests "/out:$offline" @sources $test
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }
& $offline
if ($LASTEXITCODE -ne 0) { throw 'Os testes offline falharam.' }

& $compiler @options /target:winexe "/out:$app" @sources
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o aplicativo.' }
Get-Item -LiteralPath $app | Select-Object FullName, Length
