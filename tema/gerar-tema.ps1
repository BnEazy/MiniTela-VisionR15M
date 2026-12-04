param(
    [string]$Foto,
    [string]$BaseAhmi = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Packages\PositivoInformticaS.A.PositivoMinitela_6yhrh9dmgepzj\LocalState\Minitela\assets\minipanel\resources\IDE_utils_pt'),
    [ValidateSet('Original','Claro','Escuro','ClaroModerno','EscuroModerno','Adaptativo','AdaptativoMensagens','AdaptativoMusica','AdaptativoClima','AdaptativoDesempenho','AdaptativoNotas')]
    [string]$Estilo = 'Original'
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression.FileSystem

$layoutPath = Join-Path $PSScriptRoot 'tema.json'
$notas = $Estilo -eq 'AdaptativoNotas'
$desempenho = $notas -or $Estilo -eq 'AdaptativoDesempenho'
$climaSemanal = $desempenho -or $Estilo -eq 'AdaptativoClima'
$musica = $climaSemanal -or $Estilo -eq 'AdaptativoMusica'
$mensagens = $musica -or $Estilo -eq 'AdaptativoMensagens'
$adaptativo = $mensagens -or $Estilo -eq 'Adaptativo'
$paleta = $null
if ($Estilo -ne 'Original') {
    $estilos = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'estilos.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $nomePaleta = if ($adaptativo) { 'ClaroModerno' } else { $Estilo }
    $paleta = $estilos.$nomePaleta
}
$moderno = $paleta -and $paleta.Moderno
if ($moderno) { $layoutPath = Join-Path $PSScriptRoot 'tema-moderno.json' }
$textoLayout = Get-Content -LiteralPath $layoutPath -Raw -Encoding UTF8
$layout = $textoLayout | ConvertFrom-Json
if ($mensagens) {
    $paginasMensagem = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'tema-mensagens.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    for ($indice=0; $indice -lt $paginasMensagem.Count; $indice++) {
        if ($paginasMensagem[$indice].nome -ne $layout.paginas[$indice].nome) {
            throw 'A página de mensagem não corresponde à ordem do tema Adaptativo.'
        }
        $layout.paginas[$indice] = $paginasMensagem[$indice]
    }
    if ($musica) {
        $layout.paginas[2] = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'tema-musica.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    if ($climaSemanal) {
        $layout.paginas[3] = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'tema-clima.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    if ($desempenho) {
        $layout.paginas[6] = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'tema-desempenho.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    if ($notas) {
        $layout.paginas[5] = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'tema-notas.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    $textoLayout = $layout | ConvertTo-Json -Depth 16
}
$paginasPorEstilo = $layout.paginas.Count
if ($adaptativo) {
    $layoutEscuro = $textoLayout | ConvertFrom-Json
    foreach ($pagina in $layout.paginas) {
        $pagina | Add-Member -NotePropertyName nomeNoProjeto -NotePropertyValue ("Claro / " + $pagina.nome)
    }
    foreach ($pagina in $layoutEscuro.paginas) {
        $pagina | Add-Member -NotePropertyName nomeNoProjeto -NotePropertyValue ("Escuro / " + $pagina.nome)
    }
    $layout.paginas = @($layout.paginas) + @($layoutEscuro.paginas)
}
$baseProject = Join-Path $BaseAhmi 'Zip\file'
if (-not (Test-Path -LiteralPath (Join-Path $baseProject 'data.json'))) {
    throw 'Projeto de referência AHMI não encontrado. Informe -BaseAhmi.'
}
if ($Foto) { $Foto = (Get-Item -LiteralPath $Foto).FullName }
$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path $root ('build\tema-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$project = Join-Path $work 'Projeto'
$compileOutput = Join-Path $work 'Saida'
$release = Join-Path $PSScriptRoot 'saida'
if ($paleta) { $release = Join-Path $release $Estilo }
New-Item -ItemType Directory -Path $project,$compileOutput,$release -Force | Out-Null

function Color([string]$Hex) { [Drawing.ColorTranslator]::FromHtml($Hex) }
function Rect([Drawing.Graphics]$G, [string]$Hex, [int[]]$Box) {
    $brush = [Drawing.SolidBrush]::new((Color $Hex))
    try { $G.FillRectangle($brush,$Box[0],$Box[1],$Box[2],$Box[3]) }
    finally { $brush.Dispose() }
}
function Dot([Drawing.Graphics]$G, [string]$Hex, [int]$X, [int]$Y, [int]$D) {
    $brush = [Drawing.SolidBrush]::new((Color $Hex))
    try { $G.FillEllipse($brush,$X,$Y,$D,$D) } finally { $brush.Dispose() }
}
function Cartao([Drawing.Graphics]$G, [int[]]$Box, [int]$Raio, [string]$Inicio,
    [string]$Fim, [string]$Borda) {
    $x,$y,$w,$h = $Box
    $d = 2 * $Raio
    $area = [Drawing.Rectangle]::new($x,$y,$w,$h)
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $brush = [Drawing.Drawing2D.LinearGradientBrush]::new($area,(Color $Inicio),(Color $Fim),90.0)
    $pen = [Drawing.Pen]::new((Color $Borda),1)
    try {
        $path.AddArc($x,$y,$d,$d,180,90)
        $path.AddArc(($x+$w-$d),$y,$d,$d,270,90)
        $path.AddArc(($x+$w-$d),($y+$h-$d),$d,$d,0,90)
        $path.AddArc($x,($y+$h-$d),$d,$d,90,90)
        $path.CloseFigure()
        $G.FillPath($brush,$path)
        $G.DrawPath($pen,$path)
    } finally { $pen.Dispose(); $brush.Dispose(); $path.Dispose() }
}
function Label([Drawing.Graphics]$G,[string]$Value,[int[]]$Box,[int]$Size,[string]$Hex,[bool]$Bold,[string]$Family='Segoe UI', [Drawing.StringAlignment]$Alinhamento='Near', [bool]$LinhaUnica=$false) {
    $fontStyle = if ($Bold) { [Drawing.FontStyle]::Bold } else { [Drawing.FontStyle]::Regular }
    $font = [Drawing.Font]::new($Family,$Size,$fontStyle,[Drawing.GraphicsUnit]::Pixel)
    $brush = [Drawing.SolidBrush]::new((Color $Hex))
    $format = [Drawing.StringFormat]::new()
    $format.Trimming = [Drawing.StringTrimming]::EllipsisWord
    $format.Alignment = $Alinhamento
    if ($LinhaUnica) {
        $format.FormatFlags = $format.FormatFlags -bor [Drawing.StringFormatFlags]::NoWrap
        $format.Trimming = [Drawing.StringTrimming]::EllipsisCharacter
    }
    try {
        $area = [Drawing.RectangleF]::new($Box[0],$Box[1],$Box[2],$Box[3])
        $G.DrawString($Value,$font,$brush,$area,$format)
    } finally { $font.Dispose(); $brush.Dispose(); $format.Dispose() }
}
function Cover([Drawing.Graphics]$G,[string]$Path) {
    $source = [Drawing.Image]::FromFile($Path)
    try {
        $edge = [math]::Min($source.Width,$source.Height)
        $frame = [Drawing.Rectangle]::new([int](($source.Width-$edge)/2),[int](($source.Height-$edge)/2),$edge,$edge)
        $G.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $G.DrawImage($source,[Drawing.Rectangle]::new(0,0,240,240),$frame,[Drawing.GraphicsUnit]::Pixel)
    } finally { $source.Dispose() }
}

if ($moderno) { . (Join-Path $PSScriptRoot 'desenhar-moderno.ps1') }
if ($climaSemanal) { . (Join-Path $PSScriptRoot 'desenhar-clima.ps1') }
if ($desempenho) { . (Join-Path $PSScriptRoot 'desenhar-desempenho.ps1') }
if ($musica) {
    . (Join-Path $PSScriptRoot 'desenhar-musica.ps1')
    $ffmpegOriginal = [IO.Path]::GetFullPath((Join-Path $BaseAhmi '..\..\..\ffmpeg.exe'))
    $ffmpeg = Join-Path $work 'ffmpeg.exe'
    Copy-Item -LiteralPath $ffmpegOriginal -Destination $ffmpeg -Force
}

$larguraPrevia = if ($adaptativo) { 520 } else { 760 }
$alturaPrevia = if ($adaptativo) { 44 + 248 * $paginasPorEstilo } else { 788 }
$preview = [Drawing.Bitmap]::new($larguraPrevia,$alturaPrevia)
$previewGraphics = [Drawing.Graphics]::FromImage($preview)
$previewGraphics.Clear((Color '#101923'))
$tituloPrevia = if ($adaptativo) {
    'Claro'
} elseif ($moderno) {
    $nomeEstilo = $Estilo.Replace('Moderno','').ToLowerInvariant()
    "MiniTela-R15M · Tema $nomeEstilo"
} elseif ($paleta) {
    "Painel $Estilo · MiniTela-R15M"
} else { 'Painel · MiniTela-R15M' }
$larguraTitulo = if ($adaptativo) { 230 } else { 620 }
Label $previewGraphics $tituloPrevia @(14,7,$larguraTitulo,30) 22 '#F1F7FA' $true
if ($adaptativo) { Label $previewGraphics 'Escuro' @(262,7,230,30) 22 '#F1F7FA' $true }
$simbolos = @('▲','✉','♪','☀','▧','●','◴')
try {
    for ($i=0; $i -lt $layout.paginas.Count; $i++) {
        $page = $layout.paginas[$i]
        $paginaDoEstilo = $i % $paginasPorEstilo
        $paletaDaPagina = if ($adaptativo -and $i -ge $paginasPorEstilo) { $estilos.EscuroModerno } else { $paleta }
        $bitmap = [Drawing.Bitmap]::new(240,240,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($bitmap)
        $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        try {
            if ($moderno) {
                Desenhar-PaginaModerna $g $page $paletaDaPagina $paginaDoEstilo $Foto
                Desenhar-PaginacaoModerna $g $paletaDaPagina $paginaDoEstilo $paginasPorEstilo
                if ($page.cd) {
                    Gravar-CD $paletaDaPagina $page.cd $i $project $work
                    Gravar-QuadrosProgresso $paletaDaPagina $page.progresso $i $project
                }
            } else {
                $g.Clear((Color '#142531'))
                if ($paleta -and $i -ne 4) {
                    $g.Clear((Color $paleta.Fora))
                    Cartao $g @(2,2,235,235) 19 $paleta.Fundo $paleta.FundoFinal $paleta.Borda
                }
                if ($i -eq 4) {
                    if ($Foto) { Cover $g $Foto }
                    else {
                        Dot $g '#FFD696' 148 38 45
                        Rect $g '#234755' @(0,95,240,145)
                        $p1 = [Drawing.Point[]]@([Drawing.Point]::new(0,187),[Drawing.Point]::new(73,86),[Drawing.Point]::new(168,187))
                        $p2 = [Drawing.Point[]]@([Drawing.Point]::new(71,184),[Drawing.Point]::new(162,101),[Drawing.Point]::new(240,184))
                        foreach ($shape in @(@{points=$p1;color='#397A7F'},@{points=$p2;color='#2B626D'})) {
                            $brush = [Drawing.SolidBrush]::new((Color $shape.color))
                            try { $g.FillPolygon($brush,$shape.points) } finally { $brush.Dispose() }
                        }
                        Label $g 'Sua foto aqui' @(19,198,202,23) 16 '#E5F1F3' $false
                    }
                    $fundoFoto = if ($paleta) { $paleta.Fundo } else { '#142531' }
                    $tituloFoto = if ($paleta) { $paleta.Titulo } else { '#EAF4F5' }
                    Rect $g $fundoFoto @(0,0,240,36)
                    Label $g $page.nome @(16,3,210,30) 23 $tituloFoto $true
                } elseif ($paleta) {
                    Cartao $g @(14,20,25,25) 8 $paleta.Marca $paleta.ClimaFinal $paleta.Marca
                    Label $g $simbolos[$i] @(18,23,19,20) 13 '#FFFFFF' $true 'Segoe UI Symbol'
                    Label $g $page.nome @(46,17,177,34) 24 $paleta.Titulo $true
                    foreach ($box in $page.cards) {
                        if ($i -eq 3 -and $box[1] -eq 99) {
                            Cartao $g $box 10 $paleta.Clima $paleta.ClimaFinal $paleta.Marca
                        } else {
                            Cartao $g $box 10 $paleta.Cartao $paleta.CartaoFinal $paleta.Contorno
                        }
                    }
                    foreach ($item in $page.labels) {
                        Label $g $item[2] @($item[0],$item[1],185,25) 12 $paleta.Legenda $true
                    }
                } else {
                    Rect $g $page.acento @(14,16,32,4)
                    Label $g $page.nome @(13,24,220,31) 25 '#F4FAFD' $true
                    foreach ($box in $page.cards) { Rect $g '#F1F5F3' $box }
                    foreach ($item in $page.labels) {
                        $color = if ($item.Count -gt 3) { '#C2D7DC' } else { '#344F58' }
                        Label $g $item[2] @($item[0],$item[1],185,25) 12 $color $true
                    }
                }
                for ($dot=0; $dot -lt $layout.paginas.Count; $dot++) {
                    $color = if ($paleta) {
                        if ($dot -eq $i) { $paleta.Marca } else { $paleta.Ponto }
                    } elseif ($dot -eq $i) { $page.acento } else { '#59747F' }
                    Dot $g $color (81+12*$dot) 226 6
                }
            }
            $bitmap.Save((Join-Path $project "r-$i-0.png"),[Drawing.Imaging.ImageFormat]::Png)
            for ($j=0; $j -lt $page.campos.Count; $j++) {
                $field = $page.campos[$j]
                $surface = [Drawing.Bitmap]::new([int]$field[5],[int]$field[6],[Drawing.Imaging.PixelFormat]::Format32bppArgb)
                try { $surface.Save((Join-Path $project "r-$i-0-0-$j-0.png"),[Drawing.Imaging.ImageFormat]::Png) }
                finally { $surface.Dispose() }
                $size = if ($field[1] -eq 'bateria') { 33 } else { 19 }
                $corTexto = '#142531'
                if ($moderno) {
                    $corTexto = $paletaDaPagina.($field[10])
                    $field[8] = $corTexto
                    $size = switch ($field[9]) {
                        'compacto' { 14 }
                        'hora' { 17 }
                        'cidade' { 22 }
                        'temperatura' { if ($page.semana) { 36 } else { 28 } }
                        default { $size }
                    }
                } elseif ($paleta) {
                    $corTexto = if ($i -eq 3 -and $field[4] -ge 99 -and $field[4] -lt 155) {
                        $paleta.ClimaTexto
                    } else { $paleta.Texto }
                    $page.campos[$j] = @($field) + $corTexto
                }
                $alinhamento = if ($field.Count -gt 11 -and $field[11] -eq 'center') { 'Center' } else { 'Near' }
                Label $g $field[7] @($field[3],$field[4],$field[5],$field[6]) $size $corTexto $true 'Consolas' $alinhamento (($page.cd -or $page.semana -or $page.histograma) -and $alinhamento -eq 'Center')
            }
            if ($page.cd) {
                $barra = $page.progresso
                Desenhar-AvancoMusica $g $paletaDaPagina $barra $barra.x $barra.y $barra.exemplo
            }
            if ($page.semana) {
                Gravar-IconesClima $paletaDaPagina $i $project
                foreach ($icone in $page.iconesClima) {
                    $tipo = $icone[6]
                    $imagem = [Drawing.Image]::FromFile((Join-Path $project "clima-$i-$tipo.png"))
                    try { $g.DrawImageUnscaled($imagem,[int]$icone[2],[int]$icone[3]) }
                    finally { $imagem.Dispose() }
                }
            }
            if ($page.histograma) { Gravar-GraficoDesempenho $g $paletaDaPagina $page.histograma $i $project }
            if ($adaptativo) {
                $col = [int][Math]::Floor($i / $paginasPorEstilo)
                $row = $paginaDoEstilo
            } else {
                $col = $i % 3
                $row = [int][Math]::Floor($i / 3)
            }
            $previewGraphics.DrawImageUnscaled($bitmap,14+248*$col,36+248*$row)
        } finally { $g.Dispose(); $bitmap.Dispose() }
    }
    if ($musica) { Exportar-PreviaMusica $preview $layout.paginas[2].cd $paginasPorEstilo $project $work }
    $paginasPrevia = @()
    if ($climaSemanal) { $paginasPrevia += @{Linha=3; Arquivo='Previa-Clima.png'} }
    if ($desempenho) { $paginasPrevia += @{Linha=6; Arquivo='Previa-Desempenho.png'} }
    if ($notas) { $paginasPrevia += @{Linha=5; Arquivo='Previa-Notas.png'} }
    foreach ($recortePagina in $paginasPrevia) {
        $amostra = [Drawing.Bitmap]::new($larguraPrevia,284)
        $figura = [Drawing.Graphics]::FromImage($amostra)
        try {
            $figura.Clear((Color '#101923'))
            Label $figura 'Claro' @(14,7,230,30) 21 '#F1F7FA' $true
            Label $figura 'Escuro' @(262,7,230,30) 21 '#F1F7FA' $true
            $origem = [Drawing.Rectangle]::new(0,36+$recortePagina.Linha*248,$larguraPrevia,240)
            $alvo = [Drawing.Rectangle]::new(0,36,$larguraPrevia,240)
            $figura.DrawImage($preview,$alvo,$origem,[Drawing.GraphicsUnit]::Pixel)
            $amostra.Save((Join-Path $work $recortePagina.Arquivo),[Drawing.Imaging.ImageFormat]::Png)
        } finally { $figura.Dispose(); $amostra.Dispose() }
    }
    $preview.Save((Join-Path $work 'Previa-Painel.png'),[Drawing.Imaging.ImageFormat]::Png)
    if ($mensagens) {
        $area = [Drawing.Rectangle]::new(0,0,$larguraPrevia,36+248*$paginasMensagem.Count)
        $recorte = $preview.Clone($area,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try { $recorte.Save((Join-Path $work 'Previa-Mensagens.png'),[Drawing.Imaging.ImageFormat]::Png) }
        finally { $recorte.Dispose() }
    }
} finally { $previewGraphics.Dispose(); $preview.Dispose() }

if ($paleta) {
    $layoutPath = Join-Path $work 'layout-do-estilo.json'
    $layout | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath $layoutPath -Encoding UTF8
}
& node (Join-Path $PSScriptRoot 'montar-projeto.js') $baseProject $layoutPath $project
if ($LASTEXITCODE -ne 0) { throw 'Não foi possível montar o projeto AHMI.' }
$archive = Join-Path $work 'Painel.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($project,$archive)


$gen = Join-Path $BaseAhmi 'Gen'
Copy-Item -LiteralPath $gen -Destination $work -Recurse
$copy = Join-Path $work 'Gen'
$tool = Join-Path $copy 'AHMISimGenDemo_og.exe'
if (-not (Test-Path -LiteralPath $tool)) { throw 'Compilador AHMI não encontrado.' }
$start = [Diagnostics.ProcessStartInfo]::new()
$start.FileName = $tool
$start.WorkingDirectory = $copy
$start.Arguments = '-f ..\Painel.zip -m 2 -c 0 -e 0 -d 1 -o ..\Saida\'
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$compiler = [Diagnostics.Process]::Start($start)
try {
    $out = $compiler.StandardOutput.ReadToEndAsync()
    $err = $compiler.StandardError.ReadToEndAsync()
    try { $compiler.StandardInput.Write('13'); $compiler.StandardInput.Close() }
    catch [IO.IOException] { }
    if (-not $compiler.WaitForExit(90000)) {
        $compiler.Kill()
        throw 'O compilador AHMI excedeu 90 segundos.'
    }
    $log = $out.GetAwaiter().GetResult() + [Environment]::NewLine + $err.GetAwaiter().GetResult()
    [IO.File]::WriteAllText((Join-Path $work 'compilacao.log'),$log)
    $log -split "\r?\n" | Select-Object -Last 22
    if ($compiler.ExitCode -ne 0) { throw ('O compilador AHMI retornou ' + $compiler.ExitCode + '. Veja o log em ' + $work) }
} finally { $compiler.Dispose() }

for ($i=0; $i -lt $layout.paginas.Count; $i++) {
    if ($layout.paginas[$i].campos.Count -gt 0 -and $log -notmatch "(?m)^$i page read done\s*$") {
        throw ("O compilador não confirmou a leitura dos campos da página " + ($i + 1) + ".")
    }
}

$acf = Join-Path $compileOutput 'Texture.acf'
if (-not (Test-Path -LiteralPath $acf)) { throw ('Texture.acf não foi gerado. Veja o log em ' + $work) }
$data = [IO.File]::ReadAllBytes($acf)
if ($data.Length -lt 16392) { throw 'Arquivo ACF curto demais.' }
$length = [BitConverter]::ToUInt32($data,0)
if ($length -lt 16384 -or $length % 16384 -ne 0 -or $length -gt $data.Length - 8) {
    throw 'O payload ACF tem tamanho inválido.'
}
[uint32]$check = 0
for ($i=0; $i -lt $length+8; $i+=4) { $check = $check -bxor [BitConverter]::ToUInt32($data,$i) }
if ('{0:X8}' -f $check -ne 'A55A5AA5') { throw 'O checksum do ACF diverge do formato observado.' }
Copy-Item -LiteralPath $archive -Destination (Join-Path $release 'Painel-projeto.zip') -Force
Copy-Item -LiteralPath (Join-Path $work 'Previa-Painel.png') -Destination $release -Force
Copy-Item -LiteralPath $acf -Destination (Join-Path $release 'Painel.acf') -Force
if ($mensagens) { Copy-Item -LiteralPath (Join-Path $work 'Previa-Mensagens.png') -Destination $release -Force }
if ($musica) {
    foreach ($nome in 'Previa-Musica.png','Previa-Musica.gif') {
        Copy-Item -LiteralPath (Join-Path $work $nome) -Destination $release -Force
    }
}
foreach ($recortePagina in $paginasPrevia) {
    Copy-Item -LiteralPath (Join-Path $work $recortePagina.Arquivo) -Destination $release -Force
}
Get-Item -LiteralPath (Join-Path $release 'Painel.acf'),(Join-Path $release 'Painel-projeto.zip'),(Join-Path $release 'Previa-Painel.png') |
    Select-Object Name,Length
