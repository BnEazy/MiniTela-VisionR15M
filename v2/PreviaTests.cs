using System;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Web.Script.Serialization;
using System.Linq;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal static class PreviaTests
    {
        private static readonly EstadoPainel Ambiente = new EstadoPainel(TemaPainel.Escuro,
            new DateTime(2026, 11, 26, 14, 27, 8), "74%");

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 1 && args[0] == "--identificar-usb")
                {
                    string instancia;
                    string porta = WindowsSerial.FindPort(out instancia);
                    if (porta == null) return 1;
                    Console.WriteLine(instancia);
                    return 0;
                }
                if (args.Length == 3 && args[0] == "--preparar-tema")
                {
                    TemaInstalavel.ValidarArquivo(args[1]);
                    using (var imagem = TemaInstalavel.PapelDeParede())
                        File.WriteAllBytes(args[2], TemaFoto.Preparar(FotoPainel.Png(imagem)));
                    Console.WriteLine("Tema .mitl preparado e verificado offline.");
                    return 0;
                }
                if (args.Length == 3 && args[0] == "--capturar-tema")
                {
                    Application.EnableVisualStyles();
                    using (var janela = new JanelaTema(TemaPainel.Escuro, (foto, progresso) =>
                        { throw new InvalidOperationException("A captura é exclusivamente offline."); })
                        { ShowInTaskbar = false, Opacity = 0 })
                    {
                        janela.Carregar(args[1]);
                        janela.Show();
                        Capturar(janela, args[2]);
                    }
                    return 0;
                }
                if (args.Length == 3 && args[0] == "--preparar-foto")
                {
                    using (var recorte = FotoPainel.Abrir(args[1]))
                        File.WriteAllBytes(args[2], TemaFoto.Preparar(FotoPainel.Png(recorte)));
                    Console.WriteLine("Tema de foto compilado e verificado no Windows.");
                    return 0;
                }
                if (args.Length == 1 && args[0] == "--janela-foto")
                {
                    Application.EnableVisualStyles();
                    using (var janela = new JanelaFoto((foto, progresso) => System.Threading.Tasks.Task.FromResult(0))) janela.ShowDialog();
                    return 0;
                }
                if (args.Length == 1 && args[0] == "--validar-fisico")
                {
                    TemaPainel alvo = TemaWindows.Ler();
                    ResultadoTemaFisico resultado = TemaFisico.Sincronizar(alvo, CancellationToken.None);
                    Console.WriteLine("Windows {0}, página física {1} -> {2}. Porta fechada.",
                        alvo, resultado.Anterior, resultado.Atual);
                    return 0;
                }
                if (args.Length == 1 && args[0] == "--amostrar-desempenho")
                {
                    var medidor = new DesempenhoWindows();
                    medidor.Amostrar();
                    Thread.Sleep(1200);
                    var leitura = medidor.Amostrar();
                    Console.WriteLine("CPU {0} | frequência {1} | GPU {2} | VRAM {3} | RAM {4}",
                        MetricasDesempenho.Campo(TextTag.CpuUsage, leitura.Cpu).Value,
                        MetricasDesempenho.Campo(TextTag.CpuFrequency, leitura.FrequenciaGHz, "0.00 GHz").Value,
                        MetricasDesempenho.Campo(TextTag.GpuUsage, leitura.Gpu).Value,
                        MetricasDesempenho.Campo(TextTag.VramUsage, leitura.Vram).Value,
                        MetricasDesempenho.Campo(TextTag.RamUsage, leitura.Ram).Value);
                    return leitura.Cpu.HasValue && leitura.Ram.HasValue ? 0 : 1;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                ValidarSessao();
                ValidarRelogio();
                ValidarTemaWindows();
                ValidarTemaFisico();
                ValidarBrilho();
                ValidarMensagens();
                ValidarProgressoFaixa();
                ValidarClimaSemanal();
                ValidarDesempenho();
                ValidarFoto();
                ValidarEnvioFoto();
                ValidarTemaInstalavel();
                ValidarRegistroTexture6();
                ValidarNota();
                ValidarCtrlAutomatico();
                ValidarDesenho();
                ValidarPreviaConfirmada();
                ValidarJanela(args);
                Console.WriteLine("OK: relógio, temas do Windows, páginas físicas simuladas, brilho, proteção do Adaptativo, reconexão e desenho.");
                Console.WriteLine("Tema de aplicativos lido no Windows: " + TemaWindows.Ler());
                return 0;
            }
            catch (Exception erro)
            {
                Console.Error.WriteLine(erro);
                return 1;
            }
        }

        private static void ValidarSessao()
        {
            var cena = new CenaPainel("Música");
            var sessao = new SessaoSimulada();
            Verificar(sessao.Atualizar(cena, Ambiente).Count == 0 && !sessao.TemCena, "Sessão desconectada");
            sessao.DefinirConexao(true);
            int tamanho = 13 + ContratoCena.QuantidadeAmostras;
            Verificar(sessao.Atualizar(cena, Ambiente).Count == tamanho, "Envio inicial completo");
            Verificar(sessao.Atualizar(cena, Ambiente).Count == 0, "Estado idêntico não repete tags");
            cena.Cor = 1;
            var alteradas = sessao.Atualizar(cena, Ambiente);
            Verificar(alteradas.Count == 1 && alteradas[0] == ContratoCena.Cor, "Isolamento da mudança de cor");

            cena.Valor = 80;
            int anterior = cena.Grafico[1];
            cena.RegistrarAmostra();
            sessao.Atualizar(cena, Ambiente);
            Verificar(sessao.Numero(ContratoCena.Valor) == 80 && sessao.Numero(ContratoCena.Amostras[0]) == anterior,
                "Valor e deslocamento do histórico");
            Verificar(sessao.Numero(ContratoCena.Amostras[ContratoCena.QuantidadeAmostras - 1]) == 80, "Última amostra do gráfico");

            cena.Titulo = new string('a', ContratoCena.LimiteTitulo - 2) + "é";
            Verificar(sessao.Atualizar(cena, Ambiente).Count == 1, "Texto UTF-8 no limite");
            string tituloConfirmado = sessao.Texto(ContratoCena.Titulo);
            cena.Titulo += "a";
            cena.Cor = 2;
            bool rejeitou = false;
            try { sessao.Atualizar(cena, Ambiente); }
            catch (ArgumentOutOfRangeException) { rejeitou = true; }
            Verificar(rejeitou, "Texto UTF-8 acima do limite");
            Verificar(sessao.Texto(ContratoCena.Titulo) == tituloConfirmado && sessao.Numero(ContratoCena.Cor) == 1,
                "Uma atualização inválida não aplica parte da cena");

            sessao.DefinirConexao(false);
            cena.Titulo = "Clima";
            cena.Valor = 17;
            sessao.Atualizar(cena, Ambiente);
            cena.Valor = 24;
            sessao.Atualizar(cena, Ambiente);
            long total = sessao.TotalTags;
            sessao.DefinirConexao(true);
            Verificar(sessao.Atualizar(cena, Ambiente).Count == tamanho && sessao.TotalTags == total + tamanho,
                "Reconexão envia somente um estado completo");
            Verificar(sessao.Texto(ContratoCena.Titulo) == "Clima" && sessao.Numero(ContratoCena.Valor) == 24,
                "Reconexão aplica o estado mais recente");
        }

        private static void ValidarRelogio()
        {
            var sessao = new SessaoSimulada();
            var cena = new CenaPainel("Hora e data", TipoCena.Relogio);
            DateTime antes = new DateTime(2026, 11, 26, 23, 59, 59);
            sessao.DefinirConexao(true);
            sessao.Atualizar(cena, new EstadoPainel(TemaPainel.Escuro, antes, "74%"));
            Verificar(sessao.Texto(ContratoCena.Hora) == "23:59" && sessao.Numero(ContratoCena.Segundos) == 59,
                "Leitura da hora local");
            var diaSeguinte = new EstadoPainel(TemaPainel.Escuro, antes.AddSeconds(1), "74%");
            Verificar(sessao.Atualizar(cena, diaSeguinte).Count == 4, "Virada atualiza hora, data, dia e segundos");
            Verificar(sessao.Texto(ContratoCena.Data) == "27/11/2026" && sessao.Texto(ContratoCena.Hora) == "00:00",
                "Virada de data");
            var claro = new EstadoPainel(TemaPainel.Claro, diaSeguinte.Agora, "74%");
            var alteradas = sessao.Atualizar(cena, claro);
            Verificar(alteradas.Count == 1 && alteradas[0] == ContratoCena.Tema, "Tema troca sem reescrever o relógio");
            sessao.DefinirConexao(false);
            var aposPausa = new EstadoPainel(TemaPainel.Claro, antes.AddMinutes(7), "73%");
            sessao.Atualizar(cena, aposPausa);
            sessao.DefinirConexao(true);
            sessao.Atualizar(cena, aposPausa);
            Verificar(sessao.Texto(ContratoCena.Hora) == "00:06" && sessao.Texto(ContratoCena.Bateria) == "73%",
                "Reconexão atualiza a hora e a bateria");
        }

        private static void ValidarTemaWindows()
        {
            Verificar(TemaWindows.Escolher(0, 1) == TemaPainel.Escuro, "Tema de aplicativos tem prioridade");
            Verificar(TemaWindows.Escolher(1, 0) == TemaPainel.Claro, "Modo misto segue o modo dos aplicativos");
            Verificar(TemaWindows.Escolher(null, 0) == TemaPainel.Escuro, "Fallback ao tema do sistema");
            Verificar(TemaWindows.Escolher("inválido", null) == TemaPainel.Claro, "Fallback claro sem configuração");
            Func<TemaPainel> semLeitura = () => { throw new InvalidOperationException("Tema manual consultou o Windows."); };
            Verificar(TemaWindows.Resolver(ModoTema.Claro, semLeitura) == TemaPainel.Claro, "Claro fixo");
            Verificar(TemaWindows.Resolver(ModoTema.Escuro, semLeitura) == TemaPainel.Escuro, "Escuro fixo");
        }

        private static void ValidarTemaFisico()
        {
            for (uint pagina = 1; pagina <= 7; pagina++)
            {
                Verificar(TemaFisico.PaginaEquivalente(pagina, TemaPainel.Escuro) == pagina + 7,
                    "Mapeamento claro para escuro");
                Verificar(TemaFisico.PaginaEquivalente(pagina + 7, TemaPainel.Claro) == pagina,
                    "Mapeamento escuro para claro");
            }
            Verificar(TemaFisico.PaginaEquivalente(7, TemaPainel.Claro, 1) == 1, "Claro volta à primeira página");
            Verificar(TemaFisico.PaginaEquivalente(14, TemaPainel.Escuro, 1) == 8, "Escuro volta à primeira página");
            Verificar(TemaFisico.PaginaEquivalente(4, TemaPainel.Escuro, 2) == 13, "Mudança de tema e dois avanços");

            var estado = new byte[24];
            estado[0] = 0x10;
            byte[] id = { 0,0,0x40,0x60,0,0,0x44,0x28,0,0,0x60,0x40,0xA1,0x01,0x40,0 };
            Buffer.BlockCopy(id, 0, estado, 1, id.Length);
            byte[] basePagina = { 0, 0, 2, 0, 0, 0, 4 };
            byte[] escura = { 0, 0, 2, 0, 0, 0, 11 };
            byte[] ack = { 0x20, 0, 0, 0, 2, 0 };
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, basePagina),
                Quadro(0xD0, ack), Quadro(0xD0, escura)))
            {
                ResultadoTemaFisico resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro,
                    CancellationToken.None);
                Verificar(resultado.Anterior == 4 && resultado.Atual == 11 && serial.Enviados.Count == 4,
                    "A página 4 permanece em Hora e clima ao mudar para Escuro");
                Verificar(serial.Enviados[2].SequenceEqual(Ahmi.Request(Register.Page, 11)), "Só a página recebe escrita");
            }
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, escura)))
            {
                TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro, CancellationToken.None);
                Verificar(serial.Enviados.Count == 2, "Página no tema desejado não recebe escrita");
            }
            byte[] primeira = { 0, 0, 2, 0, 0, 0, 1 };
            byte[] terceiraEscura = { 0, 0, 2, 0, 0, 0, 10 };
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, primeira),
                Quadro(0xD0, ack), Quadro(0xD0, terceiraEscura)))
            {
                ResultadoTemaFisico resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro,
                    CancellationToken.None, paginaSalva: 3);
                Verificar(resultado.Anterior == 1 && TemaFisico.PaginaLogica(resultado.Atual) == 3
                    && serial.Enviados[2].SequenceEqual(Ahmi.Request(Register.Page, 10)),
                    "Reinício restaura a página lógica 3 no banco Escuro");
            }
            var bateria = new KeyValuePair<TextTag, string>(TextTag.Battery, "75%");
            var titulo = new KeyValuePair<TextTag, string>(TextTag.EmailSender, "Equipe");
            byte[] ackBateria = { 0x20, 0, 0, 0x04, 0x3A, 0 };
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, escura),
                Quadro(0xD0, ackBateria), new byte[0]))
            {
                ResultadoTemaFisico resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro,
                    CancellationToken.None, textos: new[] { bateria, titulo });
                Verificar(resultado.Atual == 11 && resultado.TextosConfirmados == 1
                    && serial.Enviados[2].SequenceEqual(PanelContent.TextRequest(TextTag.Battery, "75%"))
                    && serial.Enviados[3].SequenceEqual(PanelContent.TextRequest(TextTag.EmailSender, "Equipe")),
                    "Confirma bateria e preserva a página ao faltar confirmação de um texto");
            }
            byte[] idMensagens = { 0,0,0x40,0x60,0,0,0x44,0x28,0,0,0x40,0,0xA1,0,0x40,0 };
            Buffer.BlockCopy(idMensagens, 0, estado, 1, idMensagens.Length);
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, escura)))
            {
                ResultadoTemaFisico resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro,
                    CancellationToken.None);
                Verificar(resultado.Atual == 11 && serial.Enviados.Count == 2,
                    "Aceita o identificador de Mensagens confirmado no dispositivo");
            }
            var play = new KeyValuePair<Register, uint>(Register.MediaPlaying, 1);
            var progresso = new KeyValuePair<Register, uint>(Register.MediaProgress, 10);
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, escura)))
            {
                ResultadoTemaFisico resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro,
                    CancellationToken.None, valores: new[] { play, progresso });
                Verificar(!resultado.TemaMusica && serial.Enviados.Count == 2,
                    "O tema anterior não recebe os registradores de música");
            }

            string idMusica = TemaFisico.EstadoAdaptativoMusica;
            for (int i = 0; i < 16; i++) estado[i + 1] = Convert.ToByte(idMusica.Substring(i * 2, 2), 16);
            byte[] ackPlay = { 0x20, 0, 0, 0x07, 0xD3, 0 };
            byte[] leituraPlay = { 0, 0x07, 0xD3, 0, 0, 0, 1 };
            byte[] ackAndamento = { 0x20, 0, 0, 0x04, 0x50, 0 };
            byte[] leituraAndamento = { 0, 0x04, 0x50, 0, 0, 0, 10 };
            byte[] musica = { 0, 0, 2, 0, 0, 0, 10 };
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, musica),
                Quadro(0xD0, ackPlay), Quadro(0xD0, leituraPlay), Quadro(0xD0, ackAndamento),
                Quadro(0xD0, leituraAndamento)))
            {
                ResultadoTemaFisico resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro,
                    CancellationToken.None, valores: new[] { play, progresso });
                Verificar(resultado.TemaMusica && resultado.ValoresConfirmados == 2
                    && serial.Enviados[2].SequenceEqual(Ahmi.Request(Register.MediaPlaying, 1))
                    && serial.Enviados[4].SequenceEqual(Ahmi.Request(Register.MediaProgress, 10)),
                    "O tema Música recebe e confirma estado e andamento");
            }
            string idSuave = TemaFisico.EstadoMusicaSuave;
            for (int i = 0; i < 16; i++) estado[i + 1] = Convert.ToByte(idSuave.Substring(i * 2, 2), 16);
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, musica)))
            {
                ResultadoTemaFisico resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro,
                    CancellationToken.None);
                Verificar(resultado.TemaMusica && resultado.Atual == 10,
                    "O aplicativo reconhece a revisão do CD");
            }
            estado[1] = 0xFF;
            using (var serial = new PortaSimulada(Quadro(0xC5, estado)))
            {
                bool recusou = false;
                try { TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro, CancellationToken.None); }
                catch (InvalidDataException) { recusou = true; }
                Verificar(recusou && serial.Enviados.Count == 1, "Com tema desconhecido só consulta o estado");
            }
        }

        private static void ValidarDesempenho()
        {
            var historico = new HistoricoCpu();
            historico.Registrar(0, 19);
            historico.Registrar(2000, 61);
            Verificar(historico.Valores().Last().Value == 4, "Média de CPU no bloco de 5 segundos");
            historico.Registrar(5000, 76);
            var niveis = historico.Valores().Select(valor => valor.Value).ToArray();
            Verificar(niveis.Length == 12 && niveis[10] == 4 && niveis[11] == 8, "Histórico de CPU por ordem de tempo");
            historico.Registrar(65000, null);
            Verificar(historico.Valores().All(valor => valor.Value == 0), "Amostras de CPU expiram em um minuto");
            Verificar(MetricasDesempenho.Campo(TextTag.RamUsage, 52.4).Value == "52%"
                && MetricasDesempenho.Campo(TextTag.Fps, null).Value == "--", "Métrica ausente usa o traço");

            var estado = new byte[21];
            estado[0] = 0x10;
            var pagina = new byte[] { 0, 0, 2, 0, 0, 0, 14 };
            uint versao = TemaFisico.VersaoDesempenho;
            var assinatura = new byte[] { 0, 8, 71, (byte)(versao >> 24), (byte)(versao >> 16),
                (byte)(versao >> 8), (byte)versao };
            var texto = MetricasDesempenho.Campo(TextTag.CpuUsage, 32);
            var barra = new KeyValuePair<Register, uint>(Register.CpuHistory1, 3);
            var ackTexto = new byte[] { 0x20, 0, 0, 8, 53, 0 };
            var ackBarra = new byte[] { 0x20, 0, 0, 8, 72, 0 };
            var leituraBarra = new byte[] { 0, 8, 72, 0, 0, 0, 3 };
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, assinatura), Quadro(0xD0, pagina),
                Quadro(0xD0, ackTexto), Quadro(0xD0, ackBarra), Quadro(0xD0, leituraBarra)))
            {
                var resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro, CancellationToken.None,
                    textos: new[] { texto }, valores: new[] { barra });
                Verificar(resultado.TemaDesempenho && resultado.TemaClimaSemanal && resultado.Atual == 14
                    && resultado.TextosConfirmados == 1 && resultado.ValoresConfirmados == 1
                    && serial.Enviados[3].SequenceEqual(PanelContent.TextRequest(TextTag.CpuUsage, "32%"))
                    && serial.Enviados[4].SequenceEqual(Ahmi.Request(Register.CpuHistory1, 3)),
                    "O tema Desempenho é identificado pela assinatura e confirma textos e barras");
            }
            byte[] estadoCompartilhado = (byte[])estado.Clone();
            for (int i = 0; i < 16; i++)
                estadoCompartilhado[i + 1] = Convert.ToByte(TemaFisico.EstadoClimaAcentos.Substring(i * 2, 2), 16);
            using (var serial = new PortaSimulada(Quadro(0xC5, estadoCompartilhado), Quadro(0xD0, pagina),
                Quadro(0xD0, assinatura)))
            {
                var resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro, CancellationToken.None);
                Verificar(resultado.TemaDesempenho && resultado.Atual == 14,
                    "A assinatura distingue Desempenho do Clima com o mesmo identificador");
            }
            assinatura[6] = 0;
            using (var serial = new PortaSimulada(Quadro(0xC5, estadoCompartilhado), Quadro(0xD0, pagina),
                Quadro(0xD0, assinatura)))
            {
                var resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro, CancellationToken.None,
                    textos: new[] { texto }, valores: new[] { barra });
                Verificar(!resultado.TemaDesempenho && resultado.TemaClimaSemanal && serial.Enviados.Count == 3,
                    "O tema Clima instalado continua compatível e não recebe os novos registros");
            }
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, assinatura)))
            {
                bool recusou = false;
                try { TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro, CancellationToken.None); }
                catch (InvalidDataException) { recusou = true; }
                Verificar(recusou && serial.Enviados.Count == 2, "Identificador zerado sem a assinatura é recusado");
            }
        }

        private static void ValidarFoto()
        {
            byte[] png;
            using (var paisagem = new Bitmap(480, 240))
            {
                using (var tela = Graphics.FromImage(paisagem))
                {
                    tela.Clear(Color.RoyalBlue);
                    tela.FillRectangle(Brushes.Red, 0, 0, 119, 240);
                    tela.FillRectangle(Brushes.Green, 361, 0, 119, 240);
                }
                using (var recorte = FotoPainel.Recortar(paisagem))
                {
                    Verificar(recorte.Size == new Size(240, 240)
                        && recorte.GetPixel(0, 0).ToArgb() == Color.RoyalBlue.ToArgb()
                        && recorte.GetPixel(239, 239).ToArgb() == Color.RoyalBlue.ToArgb(), "Foto ocupa os quatro cantos");
                    png = FotoPainel.Png(recorte);
                }
            }
            using (var arquivo = new MemoryStream())
            {
                TemaFoto.MontarProjeto(png, arquivo);
                arquivo.Position = 0;
                using (var zip = new ZipArchive(arquivo, ZipArchiveMode.Read))
                {
                    var json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
                    Dictionary<string, object> projeto;
                    using (var leitor = new StreamReader(zip.GetEntry("data.json").Open()))
                        projeto = (Dictionary<string, object>)json.DeserializeObject(leitor.ReadToEnd());

                    var tags = (object[])projeto["tagList"];
                    var foto = tags.Cast<Dictionary<string, object>>().Single(tag => Convert.ToInt32(tag["indexOfRegister"]) == 2140);
                    Verificar(Convert.ToUInt32(foto["initValue"]) == TemaFoto.Assinatura(png) && !(bool)foto["store"],
                        "O tema contém a assinatura volátil da foto");
                    var paginas = (object[])projeto["pageList"];
                    Verificar(paginas.Length == 17, "Tema Foto preserva as páginas de uso e reservadas");
                    foreach (int indice in new[] { 5, 12 })
                        Verificar(((string)((Dictionary<string, object>)paginas[indice])["name"]).EndsWith(" / Notas"),
                            "O tema gerado com a foto inclui o novo visual de Notas");
                    foreach (int indice in new[] { 4, 11 })
                    {
                        var pagina = (Dictionary<string, object>)paginas[indice];
                        var ambiente = (Dictionary<string, object>)((object[])pagina["canvasList"])[0];
                        var camada = (Dictionary<string, object>)((object[])ambiente["subCanvasList"])[0];
                        Verificar(((object[])camada["widgetList"]).Length == 0, "A foto não tem sobreposição");
                        using (Stream fundo = zip.GetEntry("r-" + indice + "-0.png").Open())
                        using (var copia = new MemoryStream())
                        {
                            fundo.CopyTo(copia);
                            Verificar(copia.ToArray().SequenceEqual(png), "Claro e Escuro mostram a mesma imagem");
                        }
                    }
                }
            }
        }

        private static void ValidarEnvioFoto()
        {
            var acf = new byte[] { 3, 1, 4, 1, 5 };
            var md5 = new byte[16];
            var estado = new byte[] { 0x10, 0x9a, 0x9b, 0x5c, 0x78, 0x41, 0x91, 0xfc, 0xf8, 0x09,
                0xe1, 0xf4, 0xca, 0xf5, 0x21, 0x72, 0x58, 0, 0, 0, 0, 0, 0, 0 };
            var desempenho = new byte[] { 0, 8, 0x47, 0x4d, 0x54, 0, 7 };
            var pagina = new byte[] { 0, 0, 2, 0, 0, 0, 12 };
            var outraFoto = new byte[] { 0, 8, 0x5c, 0x40, 0, 0, 1 };
            var foto = new byte[] { 0, 8, 0x5c, 0x40, 0, 0, 2 };
            var pronto = new byte[] { 0, 0, 0, 0 };
            var processamento = new byte[] { 0, 0, 0, 3, 255, 255, 255, 255 };
            var bloco = new byte[] { 0, 0, 0, 3, 0, 0, 0, 0 };
            byte[] anterior;
            int iniciadas = 0;
            using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, estado),
                Quadro(0xd0, desempenho), Quadro(0xd0, pagina), Quadro(0xd0, outraFoto),
                Quadro(0xc1, processamento).Concat(Quadro(0xc1, bloco)).ToArray(), Quadro(0xc2, pronto), Quadro(0xc2, pronto), Quadro(0xcf, pronto)))
            {
                Verificar(EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002, () => iniciadas++, null, out anterior),
                    "Foto só termina após a confirmação da transferência");
                byte[][] gravacao = porta.Enviados.Where(m => m[5] == 0x81 || m[5] == 0x82 || m[5] == 0x8f).ToArray();
                Verificar(anterior.SequenceEqual(estado.Skip(1).Take(16))
                    && iniciadas == 1 && gravacao.Select(m => m[5]).SequenceEqual(new byte[] { 0x81, 0x82, 0x82, 0x8f })
                    && Ahmi.ReadUInt32(gravacao[0], 6) == 0x08100000 && Ahmi.ReadUInt32(gravacao[0], 10) == acf.Length
                    && Ahmi.ReadUInt32(gravacao[2], 6) == 3, "Foto escreve uma vez na área fixa em blocos contíguos");
            }
            using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, estado),
                Quadro(0xd0, desempenho), Quadro(0xd0, pagina), Quadro(0xd0, foto)))
            {
                Verificar(EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002, () => iniciadas++, null, out anterior)
                    && iniciadas == 1 && porta.Enviados.Count == 5, "A mesma foto não é gravada novamente");
            }
            int copias = 0;
            int escritas = 0;
            using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, estado),
                Quadro(0xc1, bloco), Quadro(0xc2, pronto), Quadro(0xc2, pronto), Quadro(0xcf, pronto)))
            {
                bool terminou = EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002, () =>
                {
                    Verificar(copias == 1, "Cópia de recuperação ocorre antes da transferência inicial");
                    escritas++;
                }, null, out anterior, () => copias++);
                Verificar(terminou && escritas == 1 && copias == 1
                    && porta.Enviados.Select(m => m[5]).SequenceEqual(new byte[] { 0x80, 0x85, 0x81, 0x82, 0x82, 0x8f })
                    && Ahmi.ReadUInt32(porta.Enviados[2], 6) == 0x08100000,
                    "Instalação de fábrica segue até a confirmação na área de texturas");
            }

            using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, estado)))
            {
                bool recusou = false;
                try
                {
                    EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002, () => escritas++, null, out anterior,
                        () => { throw new IOException("Falha de cópia simulada"); });
                }
                catch (IOException) { recusou = true; }
                Verificar(recusou && porta.Enviados.Count == 2 && escritas == 1,
                    "Falha ao preservar a textura original impede a gravação");
            }

            var desconhecido = (byte[])estado.Clone();
            desconhecido[1] = 0x12;
            var semAssinatura = new byte[] { 0, 8, 0x47, 0, 0, 0, 0 };
            using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, desconhecido),
                Quadro(0xd0, semAssinatura)))
            {
                bool recusou = false;
                try
                {
                    EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002, () => escritas++, null, out anterior, () => copias++);
                }
                catch (IOException) { recusou = true; }
                Verificar(recusou && porta.Enviados.Count == 3 && escritas == 1 && copias == 1,
                    "Textura desconhecida e sem assinatura Adaptativo é recusada");
            }

            byte[] zerado = (byte[])estado.Clone();
            Array.Clear(zerado, 1, 16);
            using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, zerado),
                Quadro(0xd0, semAssinatura)))
            {
                bool recusou = false;
                try { EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002, () => escritas++, null, out anterior, () => copias++); }
                catch (IOException) { recusou = true; }
                Verificar(recusou && porta.Enviados.Count == 3 && escritas == 1 && copias == 1,
                    "Identificador zerado sem registro e sem assinatura continua bloqueado");
            }

            int registrosConsumidos = 0;
            using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, zerado),
                Quadro(0xc1, bloco), Quadro(0xc2, pronto), Quadro(0xc2, pronto), Quadro(0xcf, pronto)))
            {
                Verificar(EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002,
                    () => Verificar(copias == 2 && registrosConsumidos == 1, "Cópia e registro conferidos antes da escrita"),
                    null, out anterior, () => copias++, () => registrosConsumidos++),
                    "Texture6 restaurado com registro da instância conclui o envio");
                Verificar(porta.Enviados.Select(m => m[5]).SequenceEqual(new byte[] { 0x80, 0x85, 0x81, 0x82, 0x82, 0x8f })
                    && Ahmi.ReadUInt32(porta.Enviados[2], 6) == 0x08100000,
                    "A recuperação também escreve somente a área de texturas");
            }

            byte[] modoOcupado = (byte[])estado.Clone();
            modoOcupado[0] = 0x11;
            byte[] comDeslocamento = (byte[])estado.Clone();
            comDeslocamento[20] = 1;
            foreach (byte[] indisponivel in new[] { estado.Take(20).ToArray(), modoOcupado, comDeslocamento })
            {
                using (var porta = new PortaSimulada(Quadro(0xc0, new byte[] { 0, 0, 4, 0 }), Quadro(0xc5, indisponivel)))
                {
                    bool recusou = false;
                    try { EnviarTemaFoto.Transferir(porta, acf, md5, 0x40000002, () => iniciadas++, null, out anterior); }
                    catch (IOException) { recusou = true; }
                    Verificar(recusou && iniciadas == 1 && porta.Enviados.Count == 2,
                        "Um estado incompleto ou uma transferência em andamento impede a gravação");
                }
            }
        }

        private static void ValidarRegistroTexture6()
        {
            string caminho = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".instancia");
            const string instancia = @"USB\VID_0324&PID_0324&MI_00\InstanciaDeTeste";
            try
            {
                Verificar(!RestauracaoTexture6.RegistroCorresponde(caminho, instancia), "Registro ausente não autoriza");
                File.WriteAllText(caminho, instancia.ToUpperInvariant() + "\r\n");
                Verificar(RestauracaoTexture6.RegistroCorresponde(caminho, instancia), "Só a instância registrada é reconhecida");
                Verificar(!RestauracaoTexture6.RegistroCorresponde(caminho, instancia + "X"), "Outra instância é recusada");
                File.WriteAllText(caminho, new string('a', 513));
                Verificar(!RestauracaoTexture6.RegistroCorresponde(caminho, instancia), "Registro fora do formato é recusado");
            }
            finally { File.Delete(caminho); }
        }

        private static void ValidarTemaInstalavel()
        {
            string caminho = Path.Combine(Path.GetTempPath(), "MiniTela-" + Guid.NewGuid().ToString("N") + TemaInstalavel.Extensao);
            try
            {
                File.WriteAllText(caminho, "{\"formato\":1,\"tema\":\"AdaptativoNotas\"}");
                TemaInstalavel.ValidarArquivo(caminho);
                foreach (string conteudo in new[] { "{}", "{\"formato\":3,\"tema\":\"AdaptativoNotas\"}",
                    "{\"formato\":1,\"tema\":\"Firmware.bin\"}", "{", new string('x', 4097) })
                {
                    bool recusou = false;
                    File.WriteAllText(caminho, conteudo);
                    try { TemaInstalavel.ValidarArquivo(caminho); }
                    catch (InvalidDataException) { recusou = true; }
                    Verificar(recusou, "O seletor recusa descritores incompatíveis ou inválidos");
                }
            }
            finally { File.Delete(caminho); }

            bool recusouFirmware = false;
            try { TemaInstalavel.ValidarArquivo(Path.ChangeExtension(caminho, ".bin")); }
            catch (InvalidDataException) { recusouFirmware = true; }
            Verificar(recusouFirmware, "Arquivo de firmware binário recusado pelo seletor de temas");
        }

        private static void ValidarNota()
        {
            var nota = new NotaPainel { Titulo = "Compras", Texto = "Café\r\nPão" };
            var campos = nota.Campos();
            Verificar(campos[0].Key == TextTag.NoteTitle && campos[0].Value == " "
                && campos[1].Key == TextTag.NoteBody && campos[1].Value == "Café\nPão",
                "Notas mantêm acentos e quebras de linha na página 6");
            nota.Texto = new string('á', 100);
            Verificar(Encoding.UTF8.GetByteCount(nota.Campos()[1].Value) == 96 && nota.Texto.Length == 100,
                "A nota completa fica salva e a minitela recebe um trecho em UTF-8");

            string cincoLinhas = "Café\r\nPão\r\nLeite\r\nFrutas\r\nQueijo";
            byte[] quadroNota = PanelContent.TextRequest(TextTag.NoteBody, cincoLinhas);
            Verificar(Encoding.UTF8.GetString(quadroNota, 11, quadroNota[10]).Split('\n').Length == 5,
                "O quadro AHMI mantém as cinco linhas");
            var estado = new byte[24];
            estado[0] = 0x10;
            estado[8] = 0x08;
            var paginaAnterior = new byte[] { 0, 0, 2, 0, 0, 0, 12 };
            var confirmarPagina = new byte[] { 0x20, 0, 0, 0, 2, 0 };
            var paginaNotas = new byte[] { 0, 0, 2, 0, 0, 0, 13 };
            var confirmarTitulo = new byte[] { 0x20, 0, 0, 4, 0x78, 0 };
            var confirmarTexto = new byte[] { 0x20, 0, 0, 4, 0x79, 0 };
            using (var serial = new PortaSimulada(Quadro(0xC5, estado), Quadro(0xD0, paginaAnterior),
                Quadro(0xD0, confirmarPagina), Quadro(0xD0, paginaNotas), Quadro(0xD0, confirmarTitulo), Quadro(0xD0, confirmarTexto)))
            {
                var resultado = TemaFisico.Sincronizar(new AhmiClient(serial), TemaPainel.Escuro, CancellationToken.None,
                    paginaSalva: TemaFisico.PaginaNotas, textos: campos);
                Verificar(resultado.Atual == 13 && resultado.TextosConfirmados == 2
                    && serial.Enviados[4].SequenceEqual(PanelContent.TextRequest(TextTag.NoteTitle, " "))
                    && serial.Enviados[5].SequenceEqual(PanelContent.TextRequest(TextTag.NoteBody, "Café\nPão")),
                    "O tema Escuro abre a página 6 e confirma o título e o texto da nota");
            }
        }

        private static void ValidarClimaSemanal()
        {
            var dados = new Clima.Daily
            {
                time = new[] { "2026-11-29", "2026-11-30", "2026-12-01", "2026-12-02",
                    "2026-12-03", "2026-12-04", "2026-12-05" },
                temperature_2m_min = new double?[] { 24, 25, 24, 24, 26, 25, 24 },
                temperature_2m_max = new double?[] { 30, 31, 30, 32, 33, 32, 31 },
                weather_code = new int?[] { 0, 0, 2, 51, 95, 71, 3 }
            };
            var previsao = Clima.Format("Maracanaú", dados, 7,
                new Clima.CondicoesAtuais { temperature_2m = 28.7, weather_code = 3 });
            var semana = PrevisaoFisica.Textos(previsao, true).ToDictionary(campo => campo.Key, campo => campo.Value);
            var antigo = PrevisaoFisica.Textos(previsao, false).ToDictionary(campo => campo.Key, campo => campo.Value);
            Verificar(semana.Count == 16 && semana[TextTag.WeatherLabel1] == "Seg"
                && semana[TextTag.WeatherLabel6] == "Sáb" && semana[TextTag.WeatherDay6] == "31°" && semana[TextTag.Today] == "Máx 30°  Mín 24°",
                "A semana registra hoje e mais seis dias, incluindo virada do mês");
            Verificar(semana[TextTag.CurrentTemperature] == "29°C" && semana[TextTag.TodayConditions] == "Nublado",
                "Exibe temperatura e condição atuais");
            Verificar(antigo.Count == 5 && antigo[TextTag.Tomorrow] == "25°/31°",
                "Temas anteriores recebem apenas os campos disponíveis");
            var icones = PrevisaoFisica.Icones(previsao).ToArray();
            Verificar(icones.Select(icone => icone.Value).SequenceEqual(new uint[] { 0, 1, 3, 4, 5, 2 })
                && icones.First().Key == Register.WeatherIcon1 && icones.Last().Key == Register.WeatherIcon6,
                "Cada dia usa o ícone correspondente à sua previsão");
        }

        private static void ValidarProgressoFaixa()
        {
            var inicio = new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);
            var tocando = new FaixaFisica("Etiqueta", "Kako", true, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(110), TimeSpan.FromSeconds(35), inicio, 1.0);
            var pausada = new FaixaFisica("Etiqueta", "Kako", false, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(110), TimeSpan.FromSeconds(35), inicio, 1.0);
            Verificar(tocando.Progresso(inicio.AddSeconds(25)) == 10, "Andamento avança no ritmo da música");
            Verificar(pausada.Progresso(inicio.AddSeconds(25)) == 5, "Barra permanece parada ao pausar");
            Verificar(tocando.Progresso(inicio.AddMinutes(5)) == 20, "Barra tem limite de 100%");
            Verificar(FaixaFisica.SemReproducao.Progresso(inicio) == 0, "Sem duração, barra fica vazia");
        }

        private static void ValidarMensagens()
        {
            var textos = MensagensVivas.Textos(new[]
            {
                new Aviso { App = "Calendário", Title = "Compromisso", Body = "Agora" },
                new Aviso { App = "WhatsApp", Title = new string('á', 22), Body = "Pode confirmar?" },
                new Aviso { App = "Outlook", Title = "Equipe", Body = "Enviei a revisão." },
                new Aviso { App = "WhatsApp", Title = "Contato antigo", Body = "Texto anterior" }
            }).ToDictionary(campo => campo.Key, campo => campo.Value);
            Verificar(Encoding.UTF8.GetByteCount(textos[TextTag.NotificationTitle]) == 36
                && textos[TextTag.NotificationBody] == "Pode confirmar?",
                "WhatsApp usa o aviso recente e respeita o limite UTF-8 do remetente");
            Verificar(textos[TextTag.EmailSender] == "Equipe" && textos[TextTag.EmailBody] == "Enviei a revisão.",
                "E-mail usa campos separados do WhatsApp");
            Verificar(MensagensVivas.Textos(new Aviso[0]).All(campo => campo.Value == " "),
                "Ausência de aviso limpa os cartões");
            var inicio = new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);
            var recebidos = MensagensVivas.PrimeiroWhatsApp(new[]
            {
                new Aviso { App = "Outlook", Body = "E-mail", Time = inicio.AddMinutes(1) },
                new Aviso { App = "WhatsApp", Body = "Antiga", Time = inicio.AddMinutes(-1) },
                new Aviso { App = "WhatsApp", Body = "Segunda", Time = inicio.AddMinutes(2) },
                new Aviso { App = "WhatsApp", Body = "Primeira", Time = inicio.AddMinutes(1) }
            }, inicio);
            Verificar(recebidos.Length == 2 && recebidos[1].Key == TextTag.NotificationBody
                && recebidos[1].Value == "Primeira", "Teste envia somente o primeiro WhatsApp novo");
        }

        private static byte[] Quadro(byte resposta, byte[] dados)
        {
            var quadro = new byte[10 + dados.Length];
            quadro[0] = 0x41;
            quadro[1] = 0x48;
            quadro[2] = 0x80;
            quadro[3] = (byte)(2 + dados.Length);
            quadro[5] = resposta;
            Buffer.BlockCopy(dados, 0, quadro, 6, dados.Length);
            quadro[quadro.Length - 2] = 0x4D;
            quadro[quadro.Length - 1] = 0x49;
            return quadro;
        }

        private sealed class PortaSimulada : MemoryStream
        {
            private readonly Queue<byte[]> respostas;
            private byte[] atual;
            private int jaLido;
            internal readonly List<byte[]> Enviados = new List<byte[]>();

            internal PortaSimulada(params byte[][] respostas)
            {
                this.respostas = new Queue<byte[]>(respostas);
            }

            public override void Write(byte[] dados, int inicio, int tamanho)
            {
                Enviados.Add(dados.Skip(inicio).Take(tamanho).ToArray());
                atual = respostas.Dequeue();
                jaLido = 0;
            }

            public override int Read(byte[] dados, int inicio, int tamanho)
            {
                int n = Math.Min(Math.Min(tamanho, 4), atual.Length - jaLido);
                Buffer.BlockCopy(atual, jaLido, dados, inicio, n);
                jaLido += n;
                return n;
            }
        }

        private static void ValidarCtrlAutomatico()
        {
            Verificar(WindowsPageKey.EhTecladoInterno(@"\\?\ACPI#MSFT0001#4&34ff65f&0#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}"),
                "Teclado integrado reconhecido pelo identificador observado");
            Verificar(!WindowsPageKey.EhTecladoInterno(@"\\?\HID#VID_0001&PID_0002#teclado"),
                "Teclado externo não recebe Ctrl direito automático");

            var detector = new PageKeyTap();
            var ctrl = new PageKey { Code = PageKey.RightCtrl, Scan = 0x1D, Device = new IntPtr(1), Extended = true };
            var soltouCtrl = ctrl;
            soltouCtrl.Released = true;
            var outra = new PageKey { Code = 0x43, Device = ctrl.Device };
            var soltouOutra = outra;
            soltouOutra.Released = true;

            detector.Observe(outra, 5, false, null);
            detector.Observe(ctrl, 10, false, null, true);
            Verificar(!detector.Observe(soltouCtrl, 30, false, null), "Ctrl após outra tecla fica normal");
            detector.Observe(soltouOutra, 40, false, null);
            detector.Observe(ctrl, 50, false, null, true);
            Verificar(detector.Observe(soltouCtrl, 90, false, null), "Toque isolado funciona sem identificação");

            detector.Observe(ctrl, 100, false, null, true);
            detector.Observe(outra, 110, false, null);
            detector.Observe(soltouOutra, 120, false, null);
            Verificar(!detector.Observe(soltouCtrl, 130, false, null), "Ctrl+C não avança a página");
            detector.Observe(ctrl, 140, false, null, true);
            Verificar(!detector.Observe(soltouCtrl, 501, false, null), "Pressão longa não avança a página");
        }

        private static void ValidarDesenho()
        {
            var cena = new CenaPainel("Desempenho");
            var sessao = new SessaoSimulada();
            sessao.DefinirConexao(true);
            sessao.Atualizar(cena, Ambiente);
            using (var imagem = new Bitmap(ContratoCena.Lado, ContratoCena.Lado))
            using (var desenho = Graphics.FromImage(imagem))
            {
                DesenhoPainel.Pintar(desenho, sessao, 0);
                Verificar(imagem.Size == new Size(240, 240), "Resolução lógica da minitela");
                Verificar(imagem.GetPixel(0, 0) != imagem.GetPixel(17, 57), "Cartão é desenhado");
                Color pontoInicial = imagem.GetPixel(210, 192);
                cena.Cor = 2;
                sessao.Atualizar(cena, Ambiente);
                DesenhoPainel.Pintar(desenho, sessao, 0);
                Verificar(pontoInicial != imagem.GetPixel(210, 192), "Cor da tag afeta o gráfico");

                cena.Animar = true;
                sessao.Atualizar(cena, Ambiente);
                DesenhoPainel.Pintar(desenho, sessao, 0);
                Color margemIcone = imagem.GetPixel(180, 107);
                DesenhoPainel.Pintar(desenho, sessao, 0.4);
                Verificar(imagem.GetPixel(180, 107) != margemIcone, "Tag de animação move o ícone");

                var relogio = new CenaPainel("Hora e data", TipoCena.Relogio);
                sessao.Atualizar(relogio, Ambiente);
                DesenhoPainel.Pintar(desenho, sessao, 0);
                Color fundoEscuro = imagem.GetPixel(0, 0);
                sessao.Atualizar(relogio, new EstadoPainel(TemaPainel.Claro, Ambiente.Agora, Ambiente.Bateria));
                DesenhoPainel.Pintar(desenho, sessao, 0);
                Verificar(imagem.GetPixel(0, 0).GetBrightness() > fundoEscuro.GetBrightness(),
                    "A paleta clara muda o fundo do relógio");

                sessao.DefinirConexao(false);
                DesenhoPainel.Pintar(desenho, sessao, 0);
                Verificar(imagem.GetPixel(0, 0) == imagem.GetPixel(17, 57), "A cena some ao desconectar");
            }
        }

        private static void ValidarJanela(string[] capturas)
        {
            DateTime agora = Ambiente.Agora;
            TemaPainel temaDoWindows = TemaPainel.Escuro;
            Func<TemaPainel> preferenciaDoWindows = () => temaDoWindows;
            int tentativasTeclado = 0;
            int enviosFisicos = 0;
            Action<IntPtr, bool, bool> registrar = (janela, receber, notificar) =>
            {
                if (!receber) return;
                Verificar(janela != IntPtr.Zero && notificar, "Escuta física com aviso de troca de dispositivo");
                tentativasTeclado++;
                Verificar(enviosFisicos >= tentativasTeclado, "Escuta ativada após a resposta da minitela");
                if (tentativasTeclado == 1) throw new Win32Exception(87);
            };
            uint paginaNaMinitela = 1;
            Func<TemaPainel, int, uint?, KeyValuePair<TextTag, string>[], KeyValuePair<Register, uint>[], CancellationToken, ResultadoTemaFisico> enviar =
                (alvo, avancos, salva, textos, valores, cancelar) =>
            {
                Interlocked.Increment(ref enviosFisicos);
                uint anterior = paginaNaMinitela;
                paginaNaMinitela = TemaFisico.PaginaEquivalente(salva ?? anterior, alvo, avancos);
                return new ResultadoTemaFisico(anterior, paginaNaMinitela, textos.Length);
            };
            using (var janela = new PreviaForm(() => agora, preferenciaDoWindows, enviar, registrar) { ShowInTaskbar = false, Opacity = 0 })
            {
                janela.Show();
                janela.PerformLayout();
                var paleta = (Label)janela.Controls.Find("paletaAtiva", true)[0];
                var fisico = (Button)janela.Controls.Find("botaoFisico", true)[0];
                var statusFisico = (Label)janela.Controls.Find("estadoFisico", true)[0];
                var proxima = (Button)janela.Controls.Find("paginaFisica", true)[0];
                Verificar(janela.Controls.Find("botaoBrilho", true).Length == 1, "O painel oferece o ajuste de brilho");
                Control tela = janela.Controls.Find("tela", true)[0];
                foreach (string removido in new[] { "tema", "titulo", "paginas", "novaPagina", "conexao", "valor", "posicao" })
                    Verificar(janela.Controls.Find(removido, true).Length == 0, "Editor de teste removido: " + removido);
                Verificar(tela.AccessibleDescription == "Aguardando conexão" && !proxima.Enabled,
                    "A prévia espera confirmação da minitela");
                fisico.PerformClick();
                AguardarInterface(() => paleta.Text == "WhatsApp · Escuro" && tela.AccessibleDescription == "Escuro / WhatsApp",
                    "A prévia abre na página confirmada em Escuro");
                Verificar(tentativasTeclado == 1, "Falha inicial do teclado conserva a conexão");
                if (capturas.Length == 2) Capturar(janela, capturas[0]);
                temaDoWindows = TemaPainel.Claro;
                AguardarInterface(() => paleta.Text == "WhatsApp · Claro" && statusFisico.Text.EndsWith("1"),
                    "O tema segue o Windows e mantém a página");
                Verificar(tentativasTeclado == 2, "O app recupera o teclado sozinho após uma falha inicial");
                if (capturas.Length == 2) Capturar(janela, capturas[1]);
                proxima.PerformClick();
                AguardarInterface(() => tela.AccessibleDescription == "Claro / E-mails" && paginaNaMinitela == 2,
                    "A prévia acompanha a próxima página confirmada");
                janela.Hide();
                int antesDaSuspensao = enviosFisicos;
                paginaNaMinitela = 1;
                EnviarMensagem(janela.Handle, 0x0218, new IntPtr(0x12), IntPtr.Zero);
                AguardarInterface(() => enviosFisicos > antesDaSuspensao && paginaNaMinitela == 2
                    && tela.AccessibleDescription == "Claro / E-mails", "A mesma página volta após suspensão");
                janela.Show();
                fisico.PerformClick();
                Verificar(statusFisico.Text == "Minitela desconectada" && !proxima.Enabled
                    && tela.AccessibleDescription == "Aguardando conexão", "Desconexão atualiza controles e prévia");
            }
        }

        private static void ValidarBrilho()
        {
            var leitura75 = Quadro(0xD0, new byte[] { 0, 0, 7, 0, 0, 0, 75 });
            var leitura0 = Quadro(0xD0, new byte[] { 0, 0, 7, 0, 0, 0, 0 });
            var leitura100 = Quadro(0xD0, new byte[] { 0, 0, 7, 0, 0, 0, 100 });
            var ack = Quadro(0xD0, new byte[] { 0x20, 0, 0, 0, 7, 0 });
            using (var serial = new PortaSimulada(leitura75, ack, leitura0, ack, leitura100))
            {
                var cliente = new AhmiClient(serial);
                Verificar(BrilhoFisico.Executar(cliente, null) == 75, "Brilho inicial vem da minitela");
                Verificar(BrilhoFisico.Executar(cliente, 0) == 0, "Brilho zero é confirmado");
                Verificar(BrilhoFisico.Executar(cliente, 100) == 100, "Brilho máximo é confirmado");
                Verificar(serial.Enviados.Count == 5
                    && serial.Enviados[0].SequenceEqual(Ahmi.Request(Register.Brightness, null))
                    && serial.Enviados[1].SequenceEqual(Ahmi.Request(Register.Brightness, 0))
                    && serial.Enviados[2].SequenceEqual(Ahmi.Request(Register.Brightness, null))
                    && serial.Enviados[3].SequenceEqual(Ahmi.Request(Register.Brightness, 100))
                    && serial.Enviados[4].SequenceEqual(Ahmi.Request(Register.Brightness, null)),
                    "O ajuste opera somente no registrador de brilho");
            }

            using (var serial = new PortaSimulada(ack, leitura75))
            {
                bool recusou = false;
                try { BrilhoFisico.Executar(new AhmiClient(serial), 85); }
                catch (IOException) { recusou = true; }
                Verificar(recusou, "Valor divergente não é anunciado como confirmado");
            }

            int ajustes = 0;
            using (var janela = new JanelaBrilho(pedido =>
            {
                if (pedido.HasValue) Interlocked.Increment(ref ajustes);
                return pedido ?? 75;
            }) { ShowInTaskbar = false, Opacity = 0 })
            {
                janela.Show();
                var nivel = (TrackBar)janela.Controls.Find("nivelBrilho", true)[0];
                var aplicar = (Button)janela.Controls.Find("aplicarBrilho", true)[0];
                var rotulo = (Label)janela.Controls.Find("estadoBrilho", true)[0];
                AguardarInterface(() => nivel.Enabled && nivel.Value == 75, "O controle abre no nível lido");
                nivel.Value = 40;
                Verificar(aplicar.Enabled && ajustes == 0, "Mover o controle ainda não escreve na minitela");
                aplicar.PerformClick();
                AguardarInterface(() => rotulo.Text.EndsWith("40%") && ajustes == 1 && !aplicar.Enabled,
                    "Aplicar atualiza a confirmação do nível");
            }
        }

        private static void ValidarPreviaConfirmada()
        {
            var textos = Enum.GetValues(typeof(TextTag)).Cast<TextTag>().ToDictionary(tag => tag, tag => "Teste");
            var numeros = Enum.GetValues(typeof(Register)).Cast<Register>().ToDictionary(tag => tag, tag => 2u);
            using (var modelo = new ModeloPrevia())
            using (var quadro = new Bitmap(240, 240))
            using (var desenho = Graphics.FromImage(quadro))
            {
                for (uint pagina = 1; pagina <= 14; pagina++)
                {
                    desenho.Clear(Color.Transparent);
                    modelo.Desenhar(desenho, pagina, textos, numeros, 240);
                    Verificar(quadro.GetPixel(120, 120).A == 255, "O fundo da página " + pagina + " foi renderizado");
                }

                modelo.Desenhar(desenho, 6, new Dictionary<TextTag, string>(), numeros, 0);
                using (var semNota = new Bitmap(quadro))
                {
                    modelo.Desenhar(desenho, 6, textos, numeros, 0);
                    bool notaVisivel = Enumerable.Range(64, 60).Any(y =>
                        Enumerable.Range(24, 170).Any(x => semNota.GetPixel(x, y) != quadro.GetPixel(x, y)));
                    Verificar(notaVisivel, "O texto confirmado aparece no cartão da nota");
                }
            }
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr EnviarMensagem(IntPtr janela, int mensagem, IntPtr wParam, IntPtr lParam);

        private static void AguardarInterface(Func<bool> condicao, string descricao)
        {
            var espera = Stopwatch.StartNew();
            while (!condicao() && espera.ElapsedMilliseconds < 4000)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
            Verificar(condicao(), descricao);
        }

        private static void Capturar(Form janela, string caminho)
        {
            using (var imagem = new Bitmap(janela.Width, janela.Height))
            {
                janela.DrawToBitmap(imagem, new Rectangle(Point.Empty, imagem.Size));
                imagem.Save(caminho, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        private static void Verificar(bool condicao, string descricao)
        {
            if (!condicao) throw new InvalidOperationException(descricao);
        }
    }
}
