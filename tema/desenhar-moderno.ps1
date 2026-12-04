function Desenhar-CabecalhoMensagem([Drawing.Graphics]$G,$Paleta,[string]$Tipo) {
    if ($Tipo -eq 'WhatsApp') {
        Cartao $G @(14,13,40,40) 15 '#25D874' '#098A4E' '#139C57'
        $contorno = [Drawing.Pen]::new((Color '#FFFFFF'),1.7)
        try {
            $G.DrawArc($contorno,23,21,21,21,143,315)
            $G.DrawLines($contorno,[Drawing.Point[]]@(
                [Drawing.Point]::new(24,39),[Drawing.Point]::new(22,44),[Drawing.Point]::new(29,41)
            ))
        } finally { $contorno.Dispose() }
        Label $G ([string][char]0xE717) @(28,26,18,18) 12 '#FFFFFF' $false 'Segoe MDL2 Assets'
    } else {
        Cartao $G @(14,13,40,40) 15 '#439AFE' '#1769DD' '#2477E1'
        $contorno = [Drawing.Pen]::new((Color '#FFFFFF'),1.7)
        try {
            $G.DrawRectangle($contorno,23,26,22,15)
            $G.DrawLines($contorno,[Drawing.Point[]]@(
                [Drawing.Point]::new(23,27),[Drawing.Point]::new(34,34),[Drawing.Point]::new(45,27)
            ))
        } finally { $contorno.Dispose() }
    }
    Desenhar-SeloBateria $G $Paleta
}

function Desenhar-SeloBateria([Drawing.Graphics]$G,$Paleta) {
    Cartao $G @(150,17,75,29) 11 $Paleta.Cartao $Paleta.CartaoFinal $Paleta.Contorno
    $bateria = [Drawing.Pen]::new((Color $Paleta.Legenda),1.25)
    try {
        $G.DrawRectangle($bateria,159,26,14,9)
        $G.DrawLine($bateria,175,29,175,32)
    } finally { $bateria.Dispose() }
}


function Desenhar-PaginaModerna([Drawing.Graphics]$G, $Pagina, $Paleta, [int]$Indice, [string]$Foto) {
    $G.Clear((Color $Paleta.Fundo))
    if ($Indice -eq 4 -and $Foto) {
        Cover $G $Foto
        Rect $G $Paleta.Fundo @(0,0,240,66)
        Rect $G $Paleta.Fundo @(0,221,240,19)
    }
    if ($Pagina.cd) {
        Cartao $G @(14,13,36,36) 13 '#806DEA' '#5641B5' '#6450C8'
        Label $G '♪' @(14,16,36,28) 21 '#FFFFFF' $true 'Segoe UI Symbol' 'Center'
        $barra = $Pagina.progresso
        Cartao $G @($barra.x,$barra.y,$barra.largura,$barra.altura) 4 $Paleta.Contorno $Paleta.Contorno $Paleta.Contorno
        Desenhar-SeloBateria $G $Paleta
    } elseif ($Pagina.iconeMensagem) {
        Desenhar-CabecalhoMensagem $G $Paleta $Pagina.iconeMensagem
    } elseif ($Pagina.notas) {
        $borda = if ($Paleta.Fundo -eq '#E9EFF8') { '#D8E4F2' } else { $Paleta.Contorno }
        $selo = if ($Paleta.Fundo -eq '#E9EFF8') { '#E0ECFF' } else { '#253653' }
        Cartao $G @(13,13,34,34) 10 $selo $selo $selo
        Label $G ([string][char]0xE70B) @(13,18,34,24) 17 $Paleta.Marca $false 'Segoe MDL2 Assets' 'Center' $true
        Cartao $G @(12,58,216,155) 16 $Paleta.Cartao $Paleta.CartaoFinal $borda
    } elseif ($Pagina.histograma) {
        Desenhar-FundoDesempenho $G $Paleta
    } elseif ($Pagina.semana) {
        Desenhar-FundoClima $G $Paleta
    } else {
        Label $G $Pagina.nome @(16,30,170,34) 26 $Paleta.Titulo $true
        $simbolos = @('…','✉','♪','☀','▧','!','◷')
        Cartao $G @(188,29,35,32) 14 $Paleta.Cartao $Paleta.CartaoFinal $Paleta.Contorno
        Label $G $simbolos[$Indice] @(196,33,22,25) 16 $Paleta.Marca $true 'Segoe UI Symbol'
    }

    foreach ($cartao in $Pagina.cards) {
        $box = $cartao[0..3]
        if ($cartao.Count -gt 4 -and $cartao[4] -eq 'Destaque') {
            Cartao $G $box 17 $Paleta.Clima $Paleta.ClimaFinal $Paleta.Clima
        } else {
            Cartao $G $box 17 $Paleta.Cartao $Paleta.CartaoFinal $Paleta.Contorno
        }
    }
    foreach ($item in $Pagina.labels) {
        $cor = if ($item.Count -gt 3 -and $item[3] -eq 'ClimaTexto') { $Paleta.ClimaTexto } else { $Paleta.Legenda }
        Label $G $item[2] @($item[0],$item[1],140,18) 11 $cor $true
    }
    if ($Indice -eq 4 -and -not $Foto) {
        Cartao $G @(12,71,216,144) 20 $Paleta.Cartao $Paleta.CartaoFinal $Paleta.Contorno
        Label $G '▧' @(94,91,62,65) 38 $Paleta.Marca $true 'Segoe UI Symbol'
        Label $G 'Sua foto' @(90,165,93,28) 15 $Paleta.Legenda $true
    }
}

function Desenhar-PaginacaoModerna([Drawing.Graphics]$G, $Paleta, [int]$Ativo, [int]$Total) {
    $x = [int]((240 - (14 + 6 * ($Total - 1) + 6 * ($Total - 1))) / 2)
    for ($i=0; $i -lt $Total; $i++) {
        if ($i -eq $Ativo) {
            Cartao $G @($x,226,14,5) 2 $Paleta.Marca $Paleta.Marca $Paleta.Marca
            $x += 14
        } else {
            Dot $G $Paleta.Ponto $x 226 5
            $x += 6
        }
        $x += 6
    }
}
