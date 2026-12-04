using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal sealed class NotaPainel
    {
        public string Titulo { get; set; }
        public string Texto { get; set; }

        internal KeyValuePair<TextTag, string>[] Campos()
        {
            return new[]
            {
                new KeyValuePair<TextTag, string>(TextTag.NoteTitle, " "),
                new KeyValuePair<TextTag, string>(TextTag.NoteBody, PanelContent.ForScreen(Texto, 96, true))
            };
        }
    }

    internal sealed partial class PreviaForm
    {
        private NotaPainel notaSalva;
        private NotaPainel notaParaAbrir;

        private void AbrirBlocoDeNotas()
        {
            MostrarPainel();
            TemaPainel paleta = temaDoWindows();
            using (var janela = new JanelaBlocoDeNotas(notaSalva, paleta, PreferenciasResidentes.SalvarNota))
            {
                if (janela.ShowDialog(this) != DialogResult.OK) return;
                notaSalva = notaParaAbrir = janela.Nota;
                tentarTextosDepois = 0;
                if (acessoFisico == null) LigarMinitela();
                else Enviar();
            }
        }

        private IEnumerable<KeyValuePair<TextTag, string>> TextosDaNota()
        {
            return notaSalva == null || testeWhatsApp ? Enumerable.Empty<KeyValuePair<TextTag, string>>() : notaSalva.Campos();
        }
    }

    internal sealed class JanelaBlocoDeNotas : Form
    {
        internal NotaPainel Nota { get; private set; }

        internal JanelaBlocoDeNotas(NotaPainel inicial, TemaPainel tema, Action<NotaPainel> salvar)
        {
            bool escuro = tema == TemaPainel.Escuro;
            Color fundo = Cor(escuro ? "#111725" : "#E9EFF8");
            Color cartao = Cor(escuro ? "#242D3F" : "#FFFFFF");
            Color contorno = Cor(escuro ? "#2E3B51" : "#D8E4F2");
            Color texto = Cor(escuro ? "#F2F6FF" : "#172033");
            Color legenda = Cor(escuro ? "#B3C0D7" : "#4A5B74");
            Color marca = Cor(escuro ? "#86B8FF" : "#1668DB");

            Text = "Bloco de notas";
            Font = new Font("Segoe UI", 10);
            ClientSize = new Size(533, 390);
            MinimumSize = new Size(436, 335);
            BackColor = fundo;
            ForeColor = texto;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;

            var grade = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(18) };
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
            grade.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 41));

            var topo = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            var icone = new Label { Text = "\uE70B", TextAlign = ContentAlignment.MiddleCenter, Width = 37, Height = 37,
                Font = new Font("Segoe MDL2 Assets", 15), ForeColor = marca, Margin = new Padding(0, 1, 8, 0),
                BackColor = Cor(escuro ? "#253653" : "#E0ECFF") };
            var cabecalho = new Label { Text = "Bloco de notas", AutoSize = true,
                Font = new Font("Segoe UI", 19, FontStyle.Bold), Margin = new Padding(0, 1, 0, 0) };
            topo.Controls.Add(icone);
            topo.Controls.Add(cabecalho);
            grade.Controls.Add(topo, 0, 0);

            var painel = new CartaoDeNota(cartao, contorno);
            var campos = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15), BackColor = cartao };
            var corpo = new TextBox { AccessibleName = "Texto da nota", Multiline = true, AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical, MaxLength = 8000, Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None, BackColor = cartao, ForeColor = texto,
                Text = inicial == null ? "" : inicial.Texto };
            campos.Controls.Add(corpo);
            painel.Controls.Add(campos);
            grade.Controls.Add(painel, 0, 1);

            var recado = RotuloCampo("A minitela mostra um trecho da nota.", legenda);
            grade.Controls.Add(recado, 0, 2);

            var acoes = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            var aplicar = Botao("Salvar e mostrar", marca, escuro ? Cor("#111725") : Color.White, marca);
            var limpar = Botao("Limpar", cartao, texto, contorno);
            acoes.Controls.Add(aplicar);
            acoes.Controls.Add(limpar);
            grade.Controls.Add(acoes, 0, 3);
            Controls.Add(grade);

            limpar.Click += delegate
            {
                corpo.Clear();
                corpo.Focus();
            };
            aplicar.Click += delegate
            {
                var escolha = new NotaPainel { Titulo = inicial == null ? null : inicial.Titulo, Texto = corpo.Text };
                try { salvar(escolha); }
                catch (Exception erro)
                {
                    recado.Text = erro.Message;
                    return;
                }
                Nota = escolha;
                DialogResult = DialogResult.OK;
                Close();
            };
        }

        private static Color Cor(string hex) { return ColorTranslator.FromHtml(hex); }

        private static Label RotuloCampo(string nome, Color cor)
        {
            return new Label { Text = nome, ForeColor = cor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true };
        }

        private static Button Botao(string texto, Color fundo, Color cor, Color contorno)
        {
            var botao = new Button { Text = texto, AutoSize = true, Height = 32, Padding = new Padding(7, 0, 7, 0),
                BackColor = fundo, ForeColor = cor, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false };
            botao.FlatAppearance.BorderColor = contorno;
            return botao;
        }

        private sealed class CartaoDeNota : Panel
        {
            private readonly Color cor;
            private readonly Color contorno;

            internal CartaoDeNota(Color cor, Color contorno)
            {
                this.cor = cor;
                this.contorno = contorno;
                Dock = DockStyle.Fill;
                Padding = new Padding(7);
                DoubleBuffered = true;
                ResizeRedraw = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                const int d = 25;
                int w = ClientSize.Width - 2, h = ClientSize.Height - 2;
                if (w <= d || h <= d) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var borda = new GraphicsPath())
                using (var fundo = new SolidBrush(cor))
                using (var linha = new Pen(contorno))
                {
                    borda.AddArc(0, 0, d, d, 180, 90);
                    borda.AddArc(w - d, 0, d, d, 270, 90);
                    borda.AddArc(w - d, h - d, d, d, 0, 90);
                    borda.AddArc(0, h - d, d, d, 90, 90);
                    borda.CloseFigure();
                    e.Graphics.FillPath(fundo, borda);
                    e.Graphics.DrawPath(linha, borda);
                }
            }
        }
    }
}
