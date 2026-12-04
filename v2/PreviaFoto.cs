using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal sealed partial class PreviaForm
    {
        private bool aplicandoFoto;

        private void MostrarFoto()
        {
            MostrarPainel();
            using (var janela = new JanelaFoto(EnviarFoto) { Font = Font })
                janela.ShowDialog(this);
        }

        private void MostrarInstalacaoTema()
        {
            if (aplicandoFoto) return;
            using (var janela = new JanelaTema(temaDoWindows(), (foto, progresso) => AplicarTemaComFoto(foto, progresso, true)) { Font = Font })
                janela.ShowDialog(this);
        }

        private Task EnviarFoto(byte[] foto, IProgress<int> progresso)
        {
            return AplicarTemaComFoto(foto, progresso, false);
        }

        private async Task AplicarTemaComFoto(byte[] foto, IProgress<int> progresso, bool temaCompleto)
        {
            byte[] temaFoto = await Task.Run(() => TemaFoto.Preparar(foto));
            TemaPainel paleta = temaDoWindows();
            bool iniciou = false;
            aplicandoFoto = true;
            avancosPendentes = 0;
            paginaFisica.Enabled = false;
            try
            {
                Action preservarOriginal = temaCompleto ? (Action)(() => TemaFoto.CopiarTemaDeFabrica()) : null;
                string identificador = await Task.Run(() => EnviarTemaFoto.Aplicar(temaFoto,
                    TemaFoto.Assinatura(foto), paleta, () => iniciou = true, progresso, preservarOriginal));
                uint pagina = temaCompleto ? 1u : TemaFisico.PaginaFoto;
                PreferenciasResidentes.SalvarIdTemaFoto(identificador);
                FotoNaPrevia.Salvar(foto);
                tela.TrocarFoto(foto);
                paginaConfirmada = pagina;
                AtualizarVisualizacao(TemaFisico.PaginaEquivalente(pagina, paleta));
                PreferenciasResidentes.SalvarPagina(pagina);
                verificarAoRetomar = true;
                estadoFisico.Text = temaCompleto ? "Tema confirmado na minitela" : "Foto aplicada à página 5";
            }
            catch
            {
                if (iniciou)
                {
                    SalvarEscolhaDaConexao(false);
                    DesconectarMinitela("Atualização das texturas não confirmada. Confira a minitela antes de reconectar.");
                }
                throw;
            }
            finally
            {
                aplicandoFoto = false;
                paginaFisica.Enabled = acessoFisico != null && temaConfirmado.HasValue;
                if (acessoFisico != null) Enviar();
            }
        }
    }

    internal sealed class JanelaFoto : Form
    {
        private readonly PictureBox previa = new PictureBox
        {
            AccessibleName = "Prévia da foto na minitela", BackColor = Color.FromArgb(22, 31, 47),
            Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom
        };
        private readonly Button escolher = new Button { Text = "Escolher foto…", AutoSize = true };
        private readonly Button enviar = new Button { Text = "Enviar para minitela", AutoSize = true, Enabled = false };
        private readonly Label estado = new Label { Text = "Escolha uma foto para pré-visualizar o recorte.", Dock = DockStyle.Fill };
        private readonly Func<byte[], IProgress<int>, Task> enviarFoto;
        private bool ocupado;

        internal JanelaFoto(Func<byte[], IProgress<int>, Task> enviarFoto)
        {
            this.enviarFoto = enviarFoto;
            Text = "Página Foto";
            ClientSize = new Size(404, 362);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            var grade = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12),
                ColumnCount = 1, RowCount = 3 };
            grade.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            var acoes = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            acoes.Controls.Add(escolher);
            acoes.Controls.Add(enviar);
            grade.Controls.Add(previa, 0, 0);
            grade.Controls.Add(estado, 0, 1);
            grade.Controls.Add(acoes, 0, 2);
            Controls.Add(grade);
            escolher.Click += async delegate { await EscolherFoto(); };
            enviar.Click += async delegate { await EnviarFoto(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (ocupado && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            };
        }

        private async Task EscolherFoto()
        {
            using (var dialogo = new OpenFileDialog { Filter = FotoPainel.Filtro, CheckFileExists = true, Multiselect = false })
            {
                if (dialogo.ShowDialog(this) != DialogResult.OK) return;
                AlterarOcupacao(true);
                estado.Text = "Abrindo a imagem…";
                try
                {
                    Bitmap recorte = await Task.Run(() => FotoPainel.Abrir(dialogo.FileName));
                    if (IsDisposed) { recorte.Dispose(); return; }
                    if (previa.Image != null) previa.Image.Dispose();
                    previa.Image = recorte;
                    estado.Text = "Confira o recorte antes de enviar.";
                }
                catch (Exception erro) { if (!IsDisposed) estado.Text = "A imagem não pôde ser aberta. " + erro.Message; }
                finally { if (!IsDisposed) AlterarOcupacao(false); }
            }
        }

        private async Task EnviarFoto()
        {
            if (MessageBox.Show(this, "Aplicar esta foto à página 5? A minitela pode apagar por alguns segundos "
                + "enquanto a área de texturas é atualizada.", "Enviar para minitela",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            AlterarOcupacao(true);
            estado.Text = "Preparando a foto…";
            try
            {
                var progresso = new Progress<int>(percentual =>
                {
                    if (!IsDisposed && ocupado)
                        estado.Text = percentual == 100 ? "Conferindo a foto na minitela…" : "Enviando foto · " + percentual + "%";
                });
                await enviarFoto(FotoPainel.Png(previa.Image), progresso);
                if (!IsDisposed) estado.Text = "Foto confirmada na página 5 da minitela.";
            }
            catch (Exception erro) { if (!IsDisposed) estado.Text = erro.Message; }
            finally { if (!IsDisposed) AlterarOcupacao(false); }
        }

        private void AlterarOcupacao(bool ativa)
        {
            ocupado = ativa;
            escolher.Enabled = !ativa;
            enviar.Enabled = !ativa && previa.Image != null;
            UseWaitCursor = ativa;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && previa.Image != null) previa.Image.Dispose();
            base.Dispose(disposing);
        }
    }
}
