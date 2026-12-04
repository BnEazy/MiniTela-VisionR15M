function Desenhar-FundoDesempenho([Drawing.Graphics]$G, $Paleta) {
    $linha = if ($Paleta.Fundo -eq '#E9EFF8') { '#D8E4F2' } else { $Paleta.Contorno }
    Cartao $G @(12,44,216,86) 13 $Paleta.Cartao $Paleta.CartaoFinal $linha
    Label $G 'Desempenho' @(14,9,210,32) 24 $Paleta.Titulo $true
    Label $G 'CPU' @(22,51,74,18) 14 $Paleta.Legenda $true
    Label $G '60 s' @(175,109,40,17) 11 $Paleta.Legenda $true 'Segoe UI' 'Far'
    foreach ($y in @(64,84,105)) { Rect $G $linha @(107,$y,108,1) }
    foreach ($item in @(@(12,138,'GPU'),@(122,138,'VRAM'),@(12,176,'RAM'),@(122,176,'FPS'))) {
        $x,$y,$nome = $item
        Cartao $G @($x,$y,106,34) 10 $Paleta.Cartao $Paleta.CartaoFinal $linha
        Label $G $nome @(($x+9),($y+9),49,19) 12 $Paleta.Legenda $true
    }
}

function Gravar-GraficoDesempenho([Drawing.Graphics]$G, $Paleta, $Grafico, [int]$Indice, [string]$Projeto) {
    for ($nivel=0; $nivel -le 10; $nivel++) {
        $barra = [Drawing.Bitmap]::new($Grafico.largura,$Grafico.altura,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $area = [Drawing.Graphics]::FromImage($barra)
        $area.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        try {
            if ($nivel -gt 0) {
                $altura = [int][Math]::Round($Grafico.altura * $nivel / 10)
                Cartao $area @(0,($Grafico.altura-$altura),($Grafico.largura-1),($altura-1)) 1 $Paleta.Marca $Paleta.Marca $Paleta.Marca
            }
            $barra.Save((Join-Path $Projeto "desempenho-$Indice-$nivel.png"),[Drawing.Imaging.ImageFormat]::Png)
            for ($posicao=0; $posicao -lt $Grafico.amostras.Count; $posicao++) {
                if ($Grafico.amostras[$posicao] -eq $nivel) {
                    $G.DrawImageUnscaled($barra,($Grafico.x+$Grafico.passo*$posicao),$Grafico.y)
                }
            }
        } finally { $area.Dispose(); $barra.Dispose() }
    }
}
