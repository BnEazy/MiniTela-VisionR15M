# Diagnóstico técnico do MiniTela-R15M

## Dispositivo avaliado

O protótipo foi validado em um notebook Positivo/VAIO com Ryzen 7 5700U. O Vision R15M com Ryzen 7 5825U foi a referência inicial do projeto. A compatibilidade depende da interface e da revisão de tema presentes em cada unidade.

| Item | Evidência |
| --- | --- |
| USB | VID e PID 0324:0324. |
| Interface | CDC-ACM MI_00, exposta como porta serial pelo driver usbser do Windows. |
| Protocolo | AHMI, confirmado em consultas de estado, página e brilho e transferências de texturas. |
| Controlador | Família GC9002 é a hipótese de trabalho. A identificação física da variante permanece pendente. |
| Textura inicial | A revisão Texture6 foi identificada no notebook usado para o diagnóstico e conferida com a cópia da instalação local. |

## Validação da beta 2.0.17

- Os testes offline cobrem quadros fragmentados e concatenados, navegação, troca de tema, retomada, envio de texto e transferência simulada de texturas.
- No notebook avaliado, foram confirmados a troca de tema, o avanço pelo botão físico, o WhatsApp, a música, o clima, a foto, as notas e o painel de desempenho. A integração de e-mail depende de notificações do Windows. FPS depende de uma fonte compatível.
- A restauração do visual Texture6 foi confirmada no mesmo notebook. A interface continuou informando o identificador zerado. A beta mantém as verificações de compatibilidade e usa um registro local específico quando uma restauração desse tipo foi confirmada no notebook avaliado.
- A aplicação do tema usa a área de texturas. O firmware, bootloader, BIOS e drivers foram preservados nos ensaios. A escrita direta de imagens na RAM e a restauração integral do firmware permanecem sem validação no módulo.

## Ajuste de brilho na beta 2.0.18

O botão **Brilho…** lê o nível atual, permite selecionar de 0 a 100% e confirma o valor aplicado por nova leitura. O controle usa somente o registrador AHMI de brilho.

A suíte simulada cobriu o nível inicial, zero, 100%, uma resposta divergente e o acionamento pelo painel. No teste anterior no notebook Positivo/VAIO com Ryzen 7 5700U, foram confirmadas as mudanças de 75 para 85 e de 75 para 0, com restauração do nível original. A redução a zero teve confirmação visual.

## Gravação autorizada do Painel

No ensaio inicial, o dispositivo retornou o identificador correspondente ao Texture6. O módulo recebeu os 671.752 bytes do tema de demonstração na área de texturas, confirmou o encerramento e voltou a responder na página 1. O identificador posterior coincidiu com um AND entre o identificador anterior e o MD5 do arquivo enviado. A observação não demonstra leitura integral da memória.

[Arquitetura V2](ARQUITETURA_V2.md) · [Documentação do driver USB serial](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/usb-driver-installation-based-on-compatible-ids)
