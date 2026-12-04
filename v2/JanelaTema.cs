using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal static class TemaInstalavel
    {
        internal const string Nome = "AdaptativoNotas";
        internal const string Extensao = ".mitl";

        internal static void ValidarArquivo(string caminho)
        {
            if (!Path.GetExtension(caminho).Equals(Extensao, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Escolha um arquivo de tema .mitl do MiniTela-R15M.");

            using (Stream arquivo = File.OpenRead(caminho))
            {
                if (arquivo.Length == 0 || arquivo.Length > 4096)
                    throw new InvalidDataException("O arquivo .mitl tem um tamanho inválido.");

                Dictionary<string, object> dados;
                try
                {
                    using (var leitor = new StreamReader(arquivo, new UTF8Encoding(false, true)))
                        dados = new JavaScriptSerializer { MaxJsonLength = 4096, RecursionLimit = 4 }
                            .Deserialize<Dictionary<string, object>>(leitor.ReadToEnd());
                }
                catch (ArgumentException erro)
                {
                    throw new InvalidDataException("O arquivo .mitl está corrompido.", erro);
                }
                catch (InvalidOperationException erro)
                {
                    throw new InvalidDataException("O arquivo .mitl está corrompido.", erro);
                }

                object formato, nome;
                if (dados == null || dados.Count != 2 || !dados.TryGetValue("formato", out formato)
                    || !Equals(formato, 1) || !dados.TryGetValue("tema", out nome) || !Equals(nome, Nome))
                    throw new InvalidDataException("O arquivo .mitl usa um formato ou tema incompatível com esta versão.");
            }
        }

        internal static Bitmap PapelDeParede()
        {
            var imagem = new Bitmap(240, 240);
            var quadro = new Rectangle(0, 0, imagem.Width, imagem.Height);
            using (var tela = Graphics.FromImage(imagem))
            using (var fundo = new LinearGradientBrush(quadro, Color.FromArgb(13, 22, 40),
                Color.FromArgb(25, 86, 153), LinearGradientMode.ForwardDiagonal))
            {
                tela.FillRectangle(fundo, quadro);
                tela.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brilho = new SolidBrush(Color.FromArgb(37, 114, 189, 255)))
                    tela.FillEllipse(brilho, 35, 43, 246, 246);
                using (var sombra = new SolidBrush(Color.FromArgb(95, 11, 33, 68)))
                    tela.FillEllipse(sombra, -84, 102, 293, 272);
            }
            return imagem;
        }
    }

    internal sealed class JanelaTema : Form
    {
        private static readonly Dictionary<TextTag, string> Amostra = new Dictionary<TextTag, string>
        {
            { TextTag.Battery, "76%" }, { TextTag.NotificationTitle, "Ana" },
            { TextTag.NotificationBody, "Oi! Podemos conversar mais tarde?" }, { TextTag.EmailSender, "Equipe" },
            { TextTag.EmailBody, "A reunião foi confirmada." }, { TextTag.Media, "Faixa de exemplo" },
            { TextTag.MediaArtist, "Artista" }, { TextTag.NoteBody, "Lista do dia\nRevisar arquivos\nOrganizar as notas" },
            { TextTag.Clock, "03/12 14:30" }, { TextTag.City, "Maracanaú" },
            { TextTag.TodayConditions, "Parcialmente nublado" }, { TextTag.CurrentTemperature, "28°C" },
            { TextTag.CpuUsage, "24%" }, { TextTag.GpuUsage, "31%" }, { TextTag.VramUsage, "20%" },
            { TextTag.RamUsage, "54%" }, { TextTag.Fps, "--" }, { TextTag.CpuFrequency, "2.40 GHz" }
        };
        private readonly Dictionary<Register, uint> numeros = new Dictionary<Register, uint> { { Register.MediaProgress, 8 } };
        private readonly TemaPainel paleta;
        private readonly Func<byte[], IProgress<int>, Task> aplicar;
        private readonly ModeloPrevia modelo = new ModeloPrevia();
        private readonly Panel quadro = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(238, 243, 250) };
        private readonly ComboBox paginas = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
            Enabled = false, AccessibleName = "Página da prévia" };
        private readonly Button escolher = new Button { Text = "Escolher arquivo .mitl…", AutoSize = true };
        private readonly Button enviar = new Button { Text = "Enviar para minitela", AutoSize = true, Enabled = false };
        private readonly Label estado = new Label { Text = "Selecione o arquivo do tema para ver a prévia.", Dock = DockStyle.Fill };
        private Bitmap papelDeParede;
        private bool ocupado;

        internal JanelaTema(TemaPainel paleta, Func<byte[], IProgress<int>, Task> aplicar)
        {
            this.paleta = paleta;
            this.aplicar = aplicar;
            Text = "Instalar ou atualizar tema";
            ClientSize = new Size(420, 410);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;

            var grade = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(13), RowCount = 4, ColumnCount = 1 };
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            grade.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            var acoes = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            acoes.Controls.Add(escolher);
            acoes.Controls.Add(enviar);
            grade.Controls.Add(paginas, 0, 0);
            grade.Controls.Add(quadro, 0, 1);
            grade.Controls.Add(estado, 0, 2);
            grade.Controls.Add(acoes, 0, 3);
            Controls.Add(grade);

            for (uint pagina = 1; pagina <= TemaFisico.PaginasPorTema; pagina++)
                paginas.Items.Add(modelo.Nome(TemaFisico.PaginaEquivalente(pagina, paleta)).Split('/')[1].Trim());
            paginas.SelectedIndex = 0;
            paginas.SelectedIndexChanged += delegate { quadro.Invalidate(); };
            quadro.Paint += Desenhar;
            escolher.Click += delegate { EscolherArquivo(); };
            enviar.Click += async delegate { await Enviar(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (ocupado && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            };
        }

        private void EscolherArquivo()
        {
            using (var arquivos = new OpenFileDialog { Filter = "Temas MiniTela-R15M (*.mitl)|*.mitl",
                CheckFileExists = true, Multiselect = false })
            {
                if (arquivos.ShowDialog(this) != DialogResult.OK) return;
                Carregar(arquivos.FileName);
            }
        }

        internal void Carregar(string caminho)
        {
            if (papelDeParede != null) papelDeParede.Dispose();
            papelDeParede = null;
            try
            {
                TemaInstalavel.ValidarArquivo(caminho);
                papelDeParede = TemaInstalavel.PapelDeParede();
                estado.Text = TemaInstalavel.Nome + " · prévia com dados de exemplo.";
            }
            catch (Exception erro) { estado.Text = erro.Message; }
            paginas.Enabled = enviar.Enabled = papelDeParede != null;
            quadro.Invalidate();
        }

        private void Desenhar(object sender, PaintEventArgs e)
        {
            if (papelDeParede == null) return;
            int tamanho = Math.Min(quadro.Width, quadro.Height);
            if (tamanho < 1) return;
            e.Graphics.TranslateTransform((quadro.Width - tamanho) / 2, (quadro.Height - tamanho) / 2);
            e.Graphics.ScaleTransform(tamanho / 240f, tamanho / 240f);
            e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            uint pagina = (uint)paginas.SelectedIndex + 1;
            if (pagina == TemaFisico.PaginaFoto) e.Graphics.DrawImage(papelDeParede, 0, 0, 240, 240);
            else modelo.Desenhar(e.Graphics, TemaFisico.PaginaEquivalente(pagina, paleta), Amostra, numeros, 0);
        }

        private async Task Enviar()
        {
            if (papelDeParede == null || ocupado) return;
            if (MessageBox.Show(this, "Enviar o tema selecionado? Ele atualiza a área de texturas da minitela "
                + "e inclui o papel de parede da prévia. Se for a primeira instalação, o app guarda a textura "
                + "original em Documentos > MiniTela-R15M. Mantenha o notebook ligado até terminar.",
                "Enviar para minitela", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            ocupado = true;
            escolher.Enabled = enviar.Enabled = false;
            estado.Text = "Preparando o tema no Windows…";
            try
            {
                var progresso = new Progress<int>(percentual =>
                {
                    if (ocupado && !IsDisposed)
                        estado.Text = percentual == 100 ? "Conferindo o tema na minitela…" : "Enviando tema · " + percentual + "%";
                });
                await aplicar(FotoPainel.Png(papelDeParede), progresso);
                if (!IsDisposed) estado.Text = "A minitela confirmou o tema.";
            }
            catch (Exception erro) { if (!IsDisposed) estado.Text = erro.Message; }
            finally
            {
                ocupado = false;
                if (!IsDisposed) escolher.Enabled = enviar.Enabled = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (papelDeParede != null) papelDeParede.Dispose();
                modelo.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
