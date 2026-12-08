# MiniTela-R15M

![Banner do MiniTela-R15M com as páginas do tema AdaptativoNotas](divulgacao/Banner-MiniTela-R15M.png)

Aplicativo independente e gratuito para **Windows 11 x64** que personaliza a minitela de notebooks compatíveis. O projeto nasceu a partir do Positivo Vision R15M. O tema **AdaptativoNotas** acompanha o modo claro ou escuro do Windows, e o painel do aplicativo mostra a página e os dados confirmados pela minitela.

## Histórico de versões

- **[2.0.18 beta](https://github.com/BnEazy/MiniTela-VisionR15M/releases/tag/v2.0.18-beta)** · Adiciona ajuste do brilho de 0 a 100% com leitura e confirmação na minitela.
- **[2.0.17 beta](https://github.com/BnEazy/MiniTela-VisionR15M/releases/tag/v2.0.17-beta)** · Primeira versão pública, com instalador para Windows 11 e o tema AdaptativoNotas.

[Ver o histórico completo](CHANGELOG.md)

## O que aparece na minitela

| Página | Conteúdo |
| --- | --- |
| **1. WhatsApp** | Remetente, mensagem da notificação e bateria do notebook. |
| **2. E-mails** | Remetente e trecho do aviso recebido no Windows, com a bateria do notebook. |
| **3. Música** | Título, artista, CD animado e progresso da faixa quando o player fornece essa informação ao Windows. |
| **4. Hora e clima** | Hora, data, temperatura, condição atual e previsão de sete dias para a cidade configurada. |
| **5. Foto** | Imagem escolhida no aplicativo, recortada para preencher a minitela. |
| **6. Notas** | Texto editável no aplicativo, exibido em um cartão com ícone e espaço para cinco linhas. |
| **7. Desempenho** | CPU, GPU, VRAM, RAM e histórico de uso da CPU. |

O botão físico do teclado, quando reconhecido, avança para a próxima página. O aplicativo também oferece **Próxima página** e pode retornar à última página confirmada depois de reconectar.

## Compatibilidade

- Windows 11 x64 e uma conta administradora para instalar a beta.
- Minitela USB `0324:0324`, interface CDC-ACM e driver serial do Windows.
- Para aplicar o tema pela primeira vez, a beta reconhece a revisão original **Texture6**. Atualizações de tema também aceitam um Adaptativo compatível.
- Para preparar temas e fotos, o app usa o compilador e as fontes da instalação local do **Positivo Minitela**. Abra o app oficial uma vez para que seus arquivos sejam preparados e feche-o antes de usar o MiniTela-R15M.

A validação em hardware foi feita em um notebook Positivo/VAIO com Ryzen 7 5700U. O Vision R15M com Ryzen 7 5825U foi a referência inicial. Confira a interface e a revisão do tema da sua unidade. [Diagnóstico de compatibilidade](DIAGNOSTICO.md)

## Como instalar

Baixe o instalador `.exe`, o arquivo `AdaptativoNotas.mitl` e o `SHA256.txt` na [página da beta 2.0.18](https://github.com/BnEazy/MiniTela-VisionR15M/releases/tag/v2.0.18-beta).

1. Execute o instalador e confirme a solicitação de administrador. A beta ainda está sem assinatura pública, então o Windows pode avisar ou bloquear conforme a política do computador.
2. Abra **MiniTela-R15M Mensagens** no menu Iniciar e feche o **Positivo Minitela**.
3. No painel, clique em **Instalar ou atualizar tema…** e escolha `AdaptativoNotas.mitl`.
4. Confira as páginas na prévia e clique em **Enviar para minitela**. A aplicação atualiza a área de texturas e preserva o firmware. Na primeira aplicação reconhecida, o app guarda uma cópia do Texture6 em **Documentos > MiniTela-R15M**.
5. Depois da confirmação do tema, clique em **Conectar minitela** para iniciar as atualizações.

O arquivo `.mitl` identifica o tema preparado pelo aplicativo. O `SHA256.txt` serve para conferir a integridade do instalador. [Guia de instalação](v2/pacote/LEIA-ME-INSTALACAO.txt)

## Opções do aplicativo

- **Permitir acesso a mensagens** pede autorização do Windows para usar as notificações de WhatsApp e e-mail já entregues ao computador.
- **Brilho…** lê o nível atual da minitela e aplica um valor de 0 a 100% com confirmação.
- **Cidade do clima** permite escolher a cidade. A previsão usa a Open-Meteo.
- **Página Foto…** mostra o recorte de 240 × 240 e permite enviar a foto após confirmação.
- **Bloco de notas…** permite editar a nota e mostrá-la na página 6.

Para iniciar na bandeja ao entrar no Windows, ative **MiniTela-R15M** em **Configurações > Aplicativos > Inicialização**. O menu do ícone perto do relógio permite reabrir o painel ou sair.

## Compilar e testar

Execute na raiz do projeto, no PowerShell do Windows.

```powershell
.\v2\pacote\gerar.ps1
```

O script compila a versão WinForms com o .NET Framework, roda os testes offline e gera o instalador, o arquivo `.mitl`, o guia e o SHA-256 em `dist/beta-<versão>/`. Os testes usam transporte simulado.

- [Documentação da V2](v2/README.md)
- [Projeto visual do tema](tema/README.md)
- [Investigação de hardware e protocolo](DIAGNOSTICO.md)
- [Arquitetura V2](ARQUITETURA_V2.md)

## Créditos

O [projeto minitela-r15 para Linux](https://github.com/caio-imperial/minitela-r15) serviu como referência na investigação. O MiniTela-R15M é um projeto independente da Positivo.
