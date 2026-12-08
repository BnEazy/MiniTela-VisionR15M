using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Timer = System.Windows.Forms.Timer;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool fundo = args.Contains("--bandeja");
            string instanciaLocal = WindowsContent.HasPackage
                ? @"Local\MiniTela-R15M-V2-Mensagens" : @"Local\MiniTela-R15M-V2-Bandeja";
            string eventoAbrir = WindowsContent.HasPackage
                ? @"Local\MiniTela-R15M-V2-Mensagens-Abrir" : @"Local\MiniTela-R15M-V2-Abrir";
            using (var instancia = new Mutex(false, instanciaLocal))
            using (var abrir = new EventWaitHandle(false, EventResetMode.AutoReset, eventoAbrir))
            {
                bool possui;
                try { possui = instancia.WaitOne(0); }
                catch (AbandonedMutexException) { possui = true; }
                if (!possui)
                {
                    if (!fundo) abrir.Set();
                    return;
                }

                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var contexto = new ApplicationContext())
                    using (var icone = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                    using (var janela = new PreviaForm(testeWhatsApp: WindowsContent.HasPackage && args.Contains("--teste-whatsapp")) { Icon = icone })
                    {
                        janela.FormClosed += delegate { contexto.ExitThread(); };
                        janela.IniciarBandeja(abrir, fundo);
                        Application.Run(contexto);
                    }
                }
                finally { instancia.ReleaseMutex(); }
            }
        }
    }

    internal sealed partial class PreviaForm : Form
    {
        private static readonly Color CorFundo = Color.FromArgb(238, 243, 250);
        private static readonly Color CorTexto = Color.FromArgb(23, 32, 51);
        private static readonly Color CorSecundaria = Color.FromArgb(71, 85, 108);
        private readonly Button botaoFisico = new Button { Name = "botaoFisico", Text = "Conectar minitela" };
        private readonly Label estadoFisico = Rotulo("Minitela desconectada");
        private readonly Button paginaFisica = new Button { Name = "paginaFisica", Text = "Próxima página", Enabled = false };
        private readonly Label paletaAtiva = Rotulo("Prévia da minitela");
        private readonly Timer movimento = new Timer { Interval = 80 };
        private readonly Timer horaWindows = new Timer { Interval = 1000 };
        private readonly Func<DateTime> agora;
        private readonly Func<TemaPainel> temaDoWindows;
        private readonly Func<TemaPainel, int, uint?, KeyValuePair<TextTag, string>[], KeyValuePair<Register, uint>[], CancellationToken, ResultadoTemaFisico> enviarFisico;
        private readonly Stopwatch relogio = Stopwatch.StartNew();
        private readonly PainelAoVivo tela;
        private CancellationTokenSource acessoFisico;
        private CancellationTokenSource operacaoFisica;
        private TemaPainel? temaConfirmado;
        private uint? paginaConfirmada;
        private bool verificarAoRetomar;
        private long verificarFisicoDepois;
        private long tentarFisicoDepois;
        private int avancosPendentes;

        internal PreviaForm(Func<DateTime> agora = null, Func<TemaPainel> temaDoWindows = null,
            Func<TemaPainel, int, uint?, KeyValuePair<TextTag, string>[], KeyValuePair<Register, uint>[], CancellationToken, ResultadoTemaFisico> enviarFisico = null,
            Action<IntPtr, bool, bool> registrarTeclado = null, bool testeWhatsApp = false)
        {
            this.testeWhatsApp = testeWhatsApp;
            this.agora = agora ?? (() => DateTime.Now);
            this.temaDoWindows = temaDoWindows ?? (() => TemaWindows.Ler());
            this.registrarTeclado = registrarTeclado ?? WindowsPageKey.Register;
            this.enviarFisico = enviarFisico ?? ((paletaFisica, avancos, salva, textos, valores, cancelar) =>
                TemaFisico.Sincronizar(paletaFisica, cancelar, avancos, salva, textos, valores));
            Text = "MiniTela-R15M V2 — Bandeja";
            Font = new Font("Segoe UI", 10);
            BackColor = CorFundo;
            ForeColor = CorTexto;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(792, 565);
            MinimumSize = new Size(670, 580);
            StartPosition = FormStartPosition.CenterScreen;

            tela = new PainelAoVivo(confirmados, valoresConfirmados, relogio);
            paletaAtiva.Name = "paletaAtiva";
            estadoFisico.Name = "estadoFisico";
            Controls.Add(MontarJanela());
            AtualizarVisualizacao(null);
            botaoFisico.Click += delegate { AlternarMinitela(); };
            paginaFisica.Click += delegate { PedirProximaPagina(); };
            movimento.Tick += delegate { tela.Invalidate(); };
            VisibleChanged += delegate
            {
                if (!Disposing && !IsDisposed) movimento.Enabled = Visible && tela.Animando;
            };
            horaWindows.Tick += delegate
            {
                VerificarPedidoParaAbrir();
                AtualizarNotificacoes();
                AtualizarFaixa();
                AtualizarClima();
                AtualizarDesempenho();
                Enviar();
            };
            Shown += delegate { horaWindows.Start(); };
        }

        private Control MontarJanela()
        {
            var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
                Padding = new Padding(22, 15, 22, 20) };
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 263));
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            raiz.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var titulo = Rotulo("Painel da minitela");
            titulo.Font = new Font("Segoe UI", 20, FontStyle.Bold);
            titulo.Margin = Padding.Empty;
            raiz.Controls.Add(titulo, 0, 0);
            raiz.SetColumnSpan(titulo, 2);
            raiz.Controls.Add(MontarAcoes(), 0, 1);

            var painel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White,
                ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, Padding = new Padding(13) };
            painel.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            painel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            paletaAtiva.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            paletaAtiva.TextAlign = ContentAlignment.MiddleCenter;
            painel.Controls.Add(paletaAtiva, 0, 0);
            painel.Controls.Add(tela, 0, 1);
            raiz.Controls.Add(painel, 1, 1);
            return raiz;
        }

        private Control MontarAcoes()
        {
            var painel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
                Margin = new Padding(0, 0, 16, 0) };
            painel.RowStyles.Add(new RowStyle(SizeType.Absolute, 187));
            painel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var conexao = Cartao("Minitela", 4);
            conexao.Margin = new Padding(0, 0, 0, 10);
            conexao.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
            conexao.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            conexao.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            conexao.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            estadoFisico.ForeColor = estadoTecla.ForeColor = CorSecundaria;
            estadoFisico.Font = estadoTecla.Font = new Font("Segoe UI", 9);
            conexao.Controls.Add(estadoFisico, 0, 1);
            conexao.Controls.Add(estadoTecla, 0, 2);
            EstilizarBotao(paginaFisica, true);
            EstilizarBotao(botaoFisico);
            var navegacao = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty,
                ColumnCount = 2, RowCount = 1 };
            navegacao.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            navegacao.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            paginaFisica.Margin = new Padding(0, 2, 6, 3);
            var brilho = new Button { Name = "botaoBrilho", Text = "Brilho…", AccessibleName = "Brilho da minitela" };
            EstilizarBotao(brilho);
            brilho.Click += delegate
            {
                if (aplicandoFoto) return;
                using (var janela = new JanelaBrilho(BrilhoFisico.Executar) { Font = Font })
                    janela.ShowDialog(this);
            };
            navegacao.Controls.Add(paginaFisica, 0, 0);
            navegacao.Controls.Add(brilho, 1, 0);
            conexao.Controls.Add(navegacao, 0, 3);
            conexao.Controls.Add(botaoFisico, 0, 4);
            painel.Controls.Add(conexao, 0, 0);

            var ajustes = Cartao("Ajustes", WindowsContent.HasPackage ? 5 : 4);
            AdicionarAcao(ajustes, "Página Foto…", 1, delegate { MostrarFoto(); });
            AdicionarAcao(ajustes, "Bloco de notas…", 2, delegate { AbrirBlocoDeNotas(); });
            AdicionarAcao(ajustes, "Cidade do clima", 3, delegate { DefinirCidadeDoClima(); });
            if (WindowsContent.HasPackage)
                AdicionarAcao(ajustes, "Permitir acesso a mensagens", 4,
                    async delegate { await SolicitarAcessoMensagens(); });
            AdicionarAcao(ajustes, "Instalar ou atualizar tema…", WindowsContent.HasPackage ? 5 : 4,
                delegate { MostrarInstalacaoTema(); });
            ajustes.RowCount++;
            ajustes.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            painel.Controls.Add(ajustes, 0, 1);
            return painel;
        }

        private static TableLayoutPanel Cartao(string nome, int linhas)
        {
            var cartao = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White,
                ColumnCount = 1, RowCount = linhas + 1, Margin = Padding.Empty, Padding = new Padding(12) };
            cartao.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            var cabecalho = Rotulo(nome);
            cabecalho.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            cartao.Controls.Add(cabecalho, 0, 0);
            return cartao;
        }

        private static void AdicionarAcao(TableLayoutPanel painel, string texto, int linha, EventHandler aoClicar)
        {
            var botao = new Button { Text = texto };
            EstilizarBotao(botao);
            botao.Click += aoClicar;
            painel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            painel.Controls.Add(botao, 0, linha);
        }

        private static void EstilizarBotao(Button botao, bool principal = false)
        {
            botao.Dock = DockStyle.Fill;
            botao.Margin = new Padding(0, 2, 0, 3);
            botao.FlatStyle = FlatStyle.Flat;
            botao.FlatAppearance.BorderColor = Color.FromArgb(207, 218, 234);
            botao.UseVisualStyleBackColor = false;
            botao.BackColor = principal ? Color.FromArgb(29, 89, 182) : Color.FromArgb(245, 248, 253);
            botao.ForeColor = principal ? Color.White : CorTexto;
            if (principal) botao.FlatAppearance.BorderSize = 0;
        }

        private void Enviar()
        {
            AtualizarMinitela(temaDoWindows(), NivelBateria(), agora());
        }

        private void AlternarMinitela()
        {
            if (aplicandoFoto) return;
            if (acessoFisico != null)
            {
                SalvarEscolhaDaConexao(false);
                DesconectarMinitela("Minitela desconectada");
                return;
            }

            SalvarEscolhaDaConexao(true);
            LigarMinitela();
        }

        private void LigarMinitela()
        {
            acessoFisico = new CancellationTokenSource();
            temaConfirmado = null;
            temaMusicaConfirmado = false;
            temaClimaSemanal = temaDesempenho = false;
            ReiniciarFaixa();
            ReiniciarDesempenho();
            confirmados.Clear();
            tentarTextosDepois = 0;
            verificarAoRetomar = false;
            verificarFisicoDepois = tentarFisicoDepois = 0;
            botaoFisico.Text = "Desconectar minitela";
            AtualizarMenuDaBandeja();
            estadoFisico.Text = "Conectando à minitela…";
            Enviar();
        }

        private void DesconectarMinitela(string mensagem)
        {
            CancellationTokenSource acesso = acessoFisico;
            acessoFisico = null;
            avancosPendentes = 0;
            notaParaAbrir = null;
            if (acesso != null)
            {
                acesso.Cancel();
                if (acesso != operacaoFisica) acesso.Dispose();
            }
            botaoFisico.Text = "Conectar minitela";
            AtualizarMenuDaBandeja();
            paginaFisica.Enabled = false;
            estadoFisico.Text = mensagem;
            if (!Disposing) AtualizarVisualizacao(null);
            AtualizarRegistroTecla();
        }

        private void PedirProximaPagina()
        {
            if (aplicandoFoto || acessoFisico == null || !temaConfirmado.HasValue) return;
            avancosPendentes = (avancosPendentes + 1) % (int)TemaFisico.PaginasPorTema;
            Enviar();
        }

        private async void AtualizarMinitela(TemaPainel desejado, string bateria, DateTime instante)
        {
            if (aplicandoFoto || acessoFisico == null || operacaoFisica != null) return;
            if (verificarAoRetomar)
            {
                verificarAoRetomar = false;
                consultarClimaDepois = 0;
                ReiniciarFaixa();
                ReiniciarDesempenho();
                confirmados.Clear();
                tentarTextosDepois = 0;
                verificarFisicoDepois = tentarFisicoDepois = 0;
            }
            long agoraMs = relogio.ElapsedMilliseconds;
            if (agoraMs < tentarFisicoDepois) return;
            var textos = TextosPendentes(bateria, instante, agoraMs);
            var valores = ValoresDaFaixa(agoraMs).Concat(IconesPendentesDoClima(agoraMs))
                .Concat(GraficoPendente(agoraMs)).ToArray();
            if (textos.Length == 0 && valores.Length == 0
                && notaParaAbrir == null && avancosPendentes == 0 && temaConfirmado == desejado && agoraMs < verificarFisicoDepois)
                return;

            CancellationTokenSource acesso = acessoFisico;
            CancellationToken cancelar = acesso.Token;
            operacaoFisica = acesso;
            NotaPainel notaPedida = notaParaAbrir;
            int avancos = notaPedida == null ? avancosPendentes : 0;
            uint? paginaSalva = notaPedida == null ? paginaConfirmada : TemaFisico.PaginaNotas;
            avancosPendentes = 0;
            try
            {
                ResultadoTemaFisico resultado = await Task.Run(() => enviarFisico(desejado, avancos, paginaSalva, textos, valores, cancelar), cancelar);
                if (acesso != acessoFisico || IsDisposed) return;
                uint paginaLogica = TemaFisico.PaginaLogica(resultado.Atual);
                if (paginaConfirmada != paginaLogica)
                {
                    if (paginaConfirmada == TemaFisico.PaginaDesempenho) ReiniciarDesempenho();
                    paginaConfirmada = paginaLogica;
                    if (bandeja != null && !testeWhatsApp) PreferenciasResidentes.SalvarPagina(paginaLogica);
                }
                if (notaPedida != null && notaPedida == notaParaAbrir && paginaLogica == TemaFisico.PaginaNotas)
                    notaParaAbrir = null;
                for (int i = 0; i < resultado.TextosConfirmados; i++)
                    confirmados[textos[i].Key] = textos[i].Value;
                if (resultado.TextosConfirmados < textos.Length)
                    tentarTextosDepois = relogio.ElapsedMilliseconds + 5000;
                for (int i = 0; i < resultado.ValoresConfirmados; i++)
                    valoresConfirmados[valores[i].Key] = valores[i].Value;
                if (resultado.ValoresConfirmados < valores.Length)
                    tentarValoresDepois = relogio.ElapsedMilliseconds + 5000;
                temaMusicaConfirmado = resultado.TemaMusica;
                temaClimaSemanal = resultado.TemaClimaSemanal;
                temaDesempenho = resultado.TemaDesempenho;
                temaConfirmado = desejado;
                paginaFisica.Enabled = true;
                AtualizarRegistroTecla();
                verificarFisicoDepois = relogio.ElapsedMilliseconds + 10000;
                estadoFisico.Text = "Minitela em " + desejado.ToString().ToLowerInvariant()
                    + " · página " + resultado.Atual;
                if (testeWhatsApp && mensagens.Length != 0 && mensagens.All(texto => !DeveEnviar(texto)))
                    estadoFisico.Text += " · WhatsApp confirmado";
                if (paginaLogica == TemaFisico.PaginaNotas && notaSalva != null && !TextosDaNota().Any(DeveEnviar))
                    estadoFisico.Text += " · nota enviada";
                string hora;
                if (paginaLogica == TemaFisico.PaginaClima && confirmados.TryGetValue(TextTag.Clock, out hora))
                {
                    estadoFisico.Text += " · " + hora;
                    string temperatura;
                    if (confirmados.TryGetValue(TextTag.CurrentTemperature, out temperatura))
                        estadoFisico.Text += " · " + temperatura;
                    else if (climaIndisponivel)
                        estadoFisico.Text += " · previsão indisponível";
                }
                if (ExibeMusica() && faixaAtual != null)
                {
                    uint play;
                    uint progresso;
                    if (valoresConfirmados.TryGetValue(Register.MediaPlaying, out play)
                        && valoresConfirmados.TryGetValue(Register.MediaProgress, out progresso))
                        estadoFisico.Text += " · " + (play == 1 ? "tocando" : "parado")
                            + " · " + (progresso * 5) + "%";
                }
                AtualizarVisualizacao(resultado.Atual);
                estadoFisico.AccessibleDescription = estadoFisico.Text;
            }
            catch (OperationCanceledException) { }
            catch (InvalidDataException erro)
            {
                if (acesso == acessoFisico && !IsDisposed)
                {
                    SalvarEscolhaDaConexao(false);
                    DesconectarMinitela(erro.Message);
                }
            }
            catch (Exception erro)
            {
                if (acesso != acessoFisico || IsDisposed) return;
                confirmados.Clear();
                ReiniciarFaixa();
                ReiniciarDesempenho();
                avancosPendentes = (avancosPendentes + avancos) % (int)TemaFisico.PaginasPorTema;
                tentarFisicoDepois = relogio.ElapsedMilliseconds + 5000;
                AtualizarVisualizacao(null);
                estadoFisico.Text = erro.Message;
                estadoFisico.AccessibleDescription = erro.Message;
            }
            finally
            {
                operacaoFisica = null;
                if (acesso != acessoFisico) acesso.Dispose();
            }
        }

        private void AtualizarVisualizacao(uint? pagina)
        {
            string nome = tela.Exibir(pagina);
            int separador = nome.IndexOf(" / ", StringComparison.Ordinal);
            paletaAtiva.Text = separador >= 0 ? nome.Substring(separador + 3) + " · " + nome.Substring(0, separador)
                : pagina.HasValue ? nome : "Prévia da minitela";
            movimento.Enabled = Visible && tela.Animando;
        }

        private static string NivelBateria()
        {
            PowerStatus energia = SystemInformation.PowerStatus;
            BatteryChargeStatus status = energia.BatteryChargeStatus;
            float nivel = energia.BatteryLifePercent;
            if (status == BatteryChargeStatus.Unknown || (status & BatteryChargeStatus.NoSystemBattery) != 0
                || float.IsNaN(nivel) || nivel < 0 || nivel > 1)
                return "—";
            return Math.Round(nivel * 100) + "%";
        }

        private static Label Rotulo(string texto)
        {
            return new Label { Text = texto, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                movimento.Dispose();
                horaWindows.Dispose();
                LiberarBandeja();
                DesconectarMinitela("Minitela desconectada");
            }
            base.Dispose(disposing);
        }
    }
}
