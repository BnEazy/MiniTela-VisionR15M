using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal static class BrilhoFisico
    {
        internal static uint Executar(uint? novoNivel)
        {
            lock (WindowsSerial.OperationLock)
            {
                if (WindowsPageKey.OfficialAppIsRunning())
                    throw new IOException("Feche o Positivo Minitela para ajustar o brilho.");
                string porta = WindowsSerial.FindPort();
                if (porta == null) throw new IOException("O Windows não encontrou a minitela.");
                using (var serial = WindowsSerial.Open(porta))
                    return Executar(new AhmiClient(serial.BaseStream), novoNivel);
            }
        }

        internal static uint Executar(AhmiClient cliente, uint? novoNivel)
        {
            if (novoNivel.HasValue)
            {
                cliente.WriteAndConfirm(Register.Brightness, novoNivel.Value);
                return novoNivel.Value;
            }

            uint atual = cliente.Read(Register.Brightness);
            if (atual > 100)
                throw new InvalidDataException("A minitela informou um nível de brilho fora de 0 a 100.");
            return atual;
        }
    }

    internal sealed class JanelaBrilho : Form
    {
        private readonly Func<uint?, uint> executar;
        private readonly Label estado = new Label { Name = "estadoBrilho", Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label nivelEscolhido = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly TrackBar nivel = new TrackBar { Name = "nivelBrilho", AccessibleName = "Brilho da minitela entre 0 e 100 por cento",
            Minimum = 0, Maximum = 100, TickFrequency = 10, SmallChange = 1, LargeChange = 10,
            TickStyle = TickStyle.BottomRight, Dock = DockStyle.Fill };
        private readonly Button ler = new Button { Text = "Ler nível atual", AutoSize = true };
        private readonly Button aplicar = new Button { Name = "aplicarBrilho", Text = "Aplicar brilho", AutoSize = true };
        private uint? confirmado;
        private bool ocupado;

        internal JanelaBrilho(Func<uint?, uint> executar)
        {
            this.executar = executar;
            Text = "Brilho da minitela";
            ClientSize = new Size(385, 192);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;

            var grade = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(15),
                ColumnCount = 1, RowCount = 4 };
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 51));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            grade.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var acoes = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            acoes.Controls.Add(ler);
            acoes.Controls.Add(aplicar);
            grade.Controls.Add(estado, 0, 0);
            grade.Controls.Add(nivelEscolhido, 0, 1);
            grade.Controls.Add(nivel, 0, 2);
            grade.Controls.Add(acoes, 0, 3);
            Controls.Add(grade);
            AcceptButton = aplicar;

            Shown += async delegate { await Operar(null); };
            ler.Click += async delegate { await Operar(null); };
            aplicar.Click += async delegate { await Operar((uint)nivel.Value); };
            nivel.ValueChanged += delegate { AtualizarControles(); };
            AtualizarControles();
        }

        private async Task Operar(uint? pedido)
        {
            if (ocupado || (pedido.HasValue && !confirmado.HasValue)) return;
            ocupado = true;
            AtualizarControles();
            estado.Text = pedido.HasValue ? "Aplicando o brilho…" : "Lendo o brilho da minitela…";

            try
            {
                uint lido = await Task.Run(() => executar(pedido));
                if (IsDisposed) return;
                confirmado = lido;
                nivel.Value = (int)lido;
                estado.Text = "Brilho confirmado na minitela · " + lido + "%";
            }
            catch (Exception erro)
            {
                if (IsDisposed) return;
                confirmado = null;
                estado.Text = erro.Message;
            }
            finally
            {
                ocupado = false;
                if (!IsDisposed) AtualizarControles();
            }
        }

        private void AtualizarControles()
        {
            nivel.Enabled = confirmado.HasValue && !ocupado;
            ler.Enabled = !ocupado;
            aplicar.Enabled = nivel.Enabled && (uint)nivel.Value != confirmado;
            nivelEscolhido.Text = confirmado.HasValue
                ? "Nível selecionado · " + nivel.Value + "%" + (nivel.Value == 0 ? " (apaga a iluminação)" : "")
                : "Nível selecionado · —";
        }
    }
}
