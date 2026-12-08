# MiniTela-R15M V2

A edição **Mensagens** reúne o painel WinForms, a integração com o Windows e o controle da minitela. O app descobre a porta USB serial compatível e confirma a página e os dados antes de atualizar a prévia.

## Uso

- **Conectar minitela** inicia a sincronização. A escolha fica no perfil do Windows. O atalho da bandeja abre o painel.
- **Brilho…** lê o nível da minitela, permite escolher de 0 a 100% e só confirma o ajuste após ler o valor de volta.
- **Próxima página** e o botão físico reconhecido percorrem as sete páginas mantendo a paleta do Windows. O aplicativo tenta restaurar a última página confirmada ao reconectar.
- **Instalar ou atualizar tema…** valida o arquivo .mitl e mostra a prévia antes de pedir confirmação de envio.
- **Página Foto…** usa um recorte central de 240 × 240 e pede confirmação da alteração de textura.
- **Bloco de notas…** guarda a nota no perfil local. O cartão da página 6 usa o texto que cabe no campo da minitela.
- **Cidade do clima** consulta a Open-Meteo para a cidade escolhida. O relógio usa o horário local do Windows.
- **Permitir acesso a mensagens** abre a permissão de notificações do Windows. WhatsApp e e-mail usam o conteúdo entregue pelo aplicativo de origem. O player de música fornece faixa, artista e progresso quando disponíveis.

## Implementação

`Previa.cs` e as classes parciais `Previa*.cs` implementam o painel, a bandeja e a sincronização. `TemaFisico.cs` controla o mapeamento entre páginas claras e escuras. `TemaFoto.cs` prepara um tema com os recursos locais, e `EnviarTemaFoto.cs` confirma a aplicação. Os testes ficam em `PreviaTests.cs`.

[Guia de instalação](pacote/LEIA-ME-INSTALACAO.txt) · [Diagnóstico](../DIAGNOSTICO.md) · [Layout do tema](../tema/README.md)
