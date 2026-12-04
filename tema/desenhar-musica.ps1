function Desenhar-CD([Drawing.Graphics]$G, $Paleta, [int]$X, [int]$Y, [double]$Angulo) {
    Dot $G $Paleta.Contorno ($X+1) ($Y+3) 102
    Dot $G '#334156' ($X+1) ($Y+1) 102
    Dot $G '#AABAD0' ($X+4) ($Y+4) 96
    Dot $G '#788CA7' ($X+6) ($Y+6) 92
    Dot $G '#8599B2' ($X+12) ($Y+12) 80
    $reflexo = [Drawing.Pen]::new((Color '#C2DCEC'),5)
    $brilho = [Drawing.Pen]::new((Color '#EBF8FF'),2)
    $contraluz = [Drawing.Pen]::new((Color '#99C2D1'),2)
    try {
        $G.DrawArc($reflexo,$X+15,$Y+15,74,74,[single]$Angulo,34)
        $G.DrawArc($brilho,$X+15,$Y+15,74,74,[single]($Angulo+6),22)
        $G.DrawArc($contraluz,$X+24,$Y+24,56,56,[single]($Angulo+180),20)
    } finally {
        $reflexo.Dispose()
        $brilho.Dispose()
        $contraluz.Dispose()
    }
    $aneis = [Drawing.Pen]::new([Drawing.Color]::FromArgb(70,19,32,49),1)
    try {
        for ($m=10; $m -le 40; $m+=4) {
            $d=104-2*$m
            $G.DrawEllipse($aneis,$X+$m,$Y+$m,$d,$d)
        }
    } finally { $aneis.Dispose() }
    Dot $G '#DBE5F1' ($X+37) ($Y+37) 30
    Dot $G '#697C98' ($X+42) ($Y+42) 20
    Dot $G $Paleta.Fundo ($X+46) ($Y+46) 12
}

function Criar-GifLocal([string]$Padrao, [string]$Saida, [int]$Intervalo) {
    $taxa = "1000/$Intervalo"
    $paletaFixa = 'split[original][cores];[cores]palettegen=stats_mode=full[paleta];[original][paleta]paletteuse=dither=none'
    & $ffmpeg -hide_banner -loglevel error -y -framerate $taxa -i $Padrao -vf $paletaFixa -gifflags 0 -loop 0 $Saida
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $Saida)) { throw 'Falha ao montar a animação.' }
}

function Gravar-CD($Paleta, $Animacao, [int]$Indice, [string]$Projeto, [string]$Trabalho) {
    $pasta = Join-Path $Trabalho "disco-$Indice"
    New-Item -Path $pasta -ItemType Directory -Force | Out-Null
    for ($i=0; $i -lt $Animacao.quadros; $i++) {
        $quadro = [Drawing.Bitmap]::new(104,104,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($quadro)
        try {
            $g.Clear((Color $Paleta.Fundo))
            $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
            Desenhar-CD $g $Paleta 0 0 ($i * 360.0 / $Animacao.quadros)
            $quadro.Save((Join-Path $pasta ("{0:D2}.png" -f $i)),[Drawing.Imaging.ImageFormat]::Png)
            $quadro.Save((Join-Path $Projeto "cd-$Indice-$i.png"),[Drawing.Imaging.ImageFormat]::Png)
        } finally { $g.Dispose(); $quadro.Dispose() }
    }
    $transparente = [Drawing.Bitmap]::new(104,104,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try { $transparente.Save((Join-Path $Projeto "cd-$Indice-transparente.png"),[Drawing.Imaging.ImageFormat]::Png) }
    finally { $transparente.Dispose() }
    Criar-GifLocal (Join-Path $pasta '%02d.png') (Join-Path $Projeto "cd-$Indice.gif") $Animacao.intervalo
}

function Desenhar-AvancoMusica([Drawing.Graphics]$G,$Paleta,$Barra,[int]$X,[int]$Y,[int]$Etapa) {
    if ($Etapa -eq 0) { return }
    $largura = [int][Math]::Round($Barra.largura * $Etapa / $Barra.etapas)
    $raio = [int][Math]::Floor([Math]::Min($largura,$Barra.altura) / 2)
    Cartao $G @($X,$Y,$largura,$Barra.altura) $raio $Paleta.Marca $Paleta.Marca $Paleta.Marca
}

function Gravar-QuadrosProgresso($Paleta,$Barra,[int]$Indice,[string]$Projeto) {
    for ($i=0; $i -le $Barra.etapas; $i++) {
        $quadro = [Drawing.Bitmap]::new($Barra.largura,$Barra.altura,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($quadro)
        try {
            $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
            Desenhar-AvancoMusica $g $Paleta $Barra 0 0 $i
            $quadro.Save((Join-Path $Projeto "progresso-$Indice-$i.png"),[Drawing.Imaging.ImageFormat]::Png)
        } finally { $g.Dispose(); $quadro.Dispose() }
    }
}

function Exportar-PreviaMusica([Drawing.Bitmap]$Previa,$Animacao,[int]$Paginas,[string]$Projeto,[string]$Trabalho) {
    $pasta = Join-Path $Trabalho 'previa-musica'
    New-Item -Path $pasta -ItemType Directory -Force | Out-Null
    for ($i=0; $i -lt $Animacao.quadros; $i++) {
        $quadro = [Drawing.Bitmap]::new(520,290,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($quadro)
        try {
            $g.Clear((Color '#101923'))
            Label $g 'Claro' @(14,7,230,30) 21 '#F1F7FA' $true
            Label $g 'Escuro' @(262,7,230,30) 21 '#F1F7FA' $true
            $fonte = [Drawing.Rectangle]::new(0,36+2*248,520,240)
            $alvo = [Drawing.Rectangle]::new(0,36,520,240)
            $g.DrawImage($Previa,$alvo,$fonte,[Drawing.GraphicsUnit]::Pixel)
            foreach ($painel in @(@(14,2),@(262,($Paginas+2)))) {
                $disco = [Drawing.Image]::FromFile((Join-Path $Projeto "cd-$($painel[1])-$i.png"))
                try { $g.DrawImageUnscaled($disco,$painel[0]+68,82) } finally { $disco.Dispose() }
            }
            $quadro.Save((Join-Path $pasta ("{0:D2}.png" -f $i)),[Drawing.Imaging.ImageFormat]::Png)
            if ($i -eq 0) { $quadro.Save((Join-Path $Trabalho 'Previa-Musica.png'),[Drawing.Imaging.ImageFormat]::Png) }
        } finally { $g.Dispose(); $quadro.Dispose() }
    }
    Criar-GifLocal (Join-Path $pasta '%02d.png') (Join-Path $Trabalho 'Previa-Musica.gif') $Animacao.intervalo
}
