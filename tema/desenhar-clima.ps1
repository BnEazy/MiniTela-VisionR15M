function Desenhar-FundoClima([Drawing.Graphics]$G, $Paleta) {
    $claro = $Paleta.Fundo -eq '#E9EFF8'
    $borda = if ($claro) { '#D8E4F2' } else { $Paleta.Contorno }
    $fundoDaSemana = if ($claro) { '#F2F7FD' } else { $Paleta.Cartao }
    Cartao $G @(7,6,226,215) 24 $Paleta.Cartao $Paleta.CartaoFinal $borda
    Cartao $G @(10,149,219,69) 14 $Paleta.CartaoFinal $fundoDaSemana $borda
    $linha = [Drawing.Pen]::new((Color $borda),1)
    try {
        for ($coluna=1; $coluna -le 5; $coluna++) {
            $x = 11 + 36 * $coluna
            $G.DrawLine($linha,$x,169,$x,207)
        }
    } finally { $linha.Dispose() }
}

function Desenhar-SolClima([Drawing.Graphics]$G, [Drawing.Pen]$Traco, [int]$X, [int]$Y, [int]$Raio) {
    $G.DrawEllipse($Traco,$X-$Raio,$Y-$Raio,2*$Raio,2*$Raio)
    for ($i=0; $i -lt 8; $i++) {
        $angulo = $i * [Math]::PI / 4
        $dx = [Math]::Cos($angulo)
        $dy = [Math]::Sin($angulo)
        $G.DrawLine($Traco,[single]($X+($Raio+2)*$dx),[single]($Y+($Raio+2)*$dy),
            [single]($X+($Raio+4)*$dx),[single]($Y+($Raio+4)*$dy))
    }
}

function Gravar-IconesClima($Paleta, [int]$Indice, [string]$Projeto) {
    for ($tipo=0; $tipo -lt 6; $tipo++) {
        $bitmap = [Drawing.Bitmap]::new(22,22,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($bitmap)
        $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $caneta = [Drawing.Pen]::new((Color $Paleta.Marca),1.65)
        $caneta.StartCap = $caneta.EndCap = [Drawing.Drawing2D.LineCap]::Round
        $nuvem = [Drawing.Drawing2D.GraphicsPath]::new()
        try {
            if ($tipo -eq 0) {
                Desenhar-SolClima $g $caneta 11 11 5
            } elseif ($tipo -eq 5) {
                for ($i=0; $i -lt 3; $i++) {
                    $dx = 8 * [Math]::Cos($i * [Math]::PI / 3)
                    $dy = 8 * [Math]::Sin($i * [Math]::PI / 3)
                    $g.DrawLine($caneta,[single](11-$dx),[single](11-$dy),[single](11+$dx),[single](11+$dy))
                }
            } else {
                $y = if ($tipo -eq 1) { 7 } else { 2 }
                if ($tipo -eq 1) { Desenhar-SolClima $g $caneta 7 7 3 }
                $nuvem.StartFigure()
                $nuvem.AddBezier(5,11+$y,0,11+$y,0,4+$y,6,4+$y)
                $nuvem.AddBezier(6,4+$y,7,-1+$y,14,-1+$y,16,4+$y)
                $nuvem.AddBezier(16,4+$y,22,3+$y,23,11+$y,17,11+$y)
                $nuvem.CloseFigure()
                if ($tipo -eq 1) {
                    $g.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
                    $g.FillPath([Drawing.Brushes]::Transparent,$nuvem)
                    $g.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceOver
                }
                $g.DrawPath($caneta,$nuvem)
                if ($tipo -eq 3) {
                    foreach ($x in @(6,11,16)) { $g.DrawLine($caneta,$x,16,$x-1,19) }
                } elseif ($tipo -eq 4) {
                    $g.DrawLines($caneta,[Drawing.Point[]]@([Drawing.Point]::new(12,13),
                        [Drawing.Point]::new(9,17),[Drawing.Point]::new(13,17),[Drawing.Point]::new(10,21)))
                }
            }
            $bitmap.Save((Join-Path $Projeto "clima-$Indice-$tipo.png"),[Drawing.Imaging.ImageFormat]::Png)
        } finally { $nuvem.Dispose(); $caneta.Dispose(); $g.Dispose(); $bitmap.Dispose() }
    }
}
