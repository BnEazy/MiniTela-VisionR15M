using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MiniTelaR15M
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private enum Operation { Find, Read, Page, Brightness, NextPage }

        private sealed class Result
        {
            internal string Port;
            internal uint? Page;
            internal uint? Brightness;
        }

        private readonly Label device = new Label();
        private readonly Label status = new Label();
        private readonly Label pageLabel = new Label();
        private readonly Label brightnessLabel = new Label();
        private readonly NumericUpDown page = new NumericUpDown { Minimum = 1, Maximum = AhmiClient.PageCount, Value = 1 };
        private readonly NumericUpDown brightness = new NumericUpDown { Minimum = 0, Maximum = 100 };
        private readonly Button read = new Button { Text = "Ler minitela" };
        private readonly Button setPage = new Button { Text = "Trocar página" };
        private readonly Button setBrightness = new Button { Text = "Aplicar brilho" };
        private readonly Button content = new Button { Text = "Conteúdo…" };
        private readonly CheckBox usePageKey = new CheckBox { Text = "Usar botão do teclado", AutoSize = true };
        private readonly Button identifyPageKey = new Button { Text = "Identificar tecla…" };
        private readonly Timer keyTimer = new Timer { Interval = 12000 };
        private readonly Stopwatch keyClock = Stopwatch.StartNew();
        private readonly PageKeyTap keyTap = new PageKeyTap();
        private PageKey? keyBinding;
        private bool learningKey;
        private bool keyRegistered;
        private bool busy;
        private bool hasReading;
        private uint? lastPage;
        private uint? lastBrightness;

        internal MainForm()
        {
            Text = "MiniTela-R15M";
            Font = new Font("Segoe UI", 10F);
            ForeColor = Color.FromArgb(22, 37, 32);
            BackColor = Color.FromArgb(247, 250, 248);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(520, 337);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 16),
                ColumnCount = 3, RowCount = 7,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31));
            foreach (float height in new float[] { 44, 36, 42, 42, 42, 42 })
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = new Label { Text = "MiniTela", Font = new Font("Segoe UI", 20F, FontStyle.Bold) };
            AddLabel(grid, title, 0, 0, 3);
            AddLabel(grid, device, 0, 1, 2);
            AddLabel(grid, pageLabel, 0, 2, 1);
            AddLabel(grid, brightnessLabel, 0, 3, 1);
            AddLabel(grid, status, 0, 6, 3);

            page.AccessibleName = "Número da página";
            brightness.AccessibleName = "Nível de brilho entre 0 e 100";
            page.Anchor = brightness.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            page.Margin = brightness.Margin = new Padding(8, 0, 8, 0);
            grid.Controls.Add(page, 1, 2);
            grid.Controls.Add(brightness, 1, 3);
            AddButton(grid, read, 1);
            AddButton(grid, setPage, 2);
            AddButton(grid, setBrightness, 3);
            AddButton(grid, content, 4);
            grid.Controls.Add(usePageKey, 0, 5);
            grid.SetColumnSpan(usePageKey, 2);
            usePageKey.Anchor = AnchorStyles.Left;
            AddButton(grid, identifyPageKey, 5);
            read.FlatStyle = FlatStyle.Flat;
            read.FlatAppearance.BorderSize = 0;
            read.BackColor = Color.FromArgb(20, 93, 71);
            read.ForeColor = Color.White;

            Controls.Add(grid);
            device.Text = "Procurando a minitela…";
            UpdateLabels(null, null);
            SetBusy(false);

            Shown += async delegate { await Run(Operation.Find, 0); };
            read.Click += async delegate { await Run(Operation.Read, 0); };
            setPage.Click += async delegate { await Run(Operation.Page, (uint)page.Value); };
            setBrightness.Click += async delegate { await Run(Operation.Brightness, (uint)brightness.Value); };
            content.Click += delegate { using (var form = new ContentForm()) form.ShowDialog(this); };
            usePageKey.CheckedChanged += delegate { UpdateKeyOption(); };
            identifyPageKey.Click += delegate { IdentifyPageKey(); };
            keyTimer.Tick += delegate { EndKeyIdentification("Botão não identificado. Tente um toque curto."); };
            FormClosed += delegate { keyTimer.Stop(); keyTimer.Dispose(); };
            FormClosing += delegate(object sender, FormClosingEventArgs args)
            {
                if (busy && args.CloseReason == CloseReason.UserClosing) args.Cancel = true;
            };
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WindowsPageKey.InputMessage && keyRegistered)
            {
                PageKey key;
                if (WindowsPageKey.TryRead(message.LParam, out key)
                    && keyTap.Observe(key, keyClock.ElapsedMilliseconds, learningKey, keyBinding))
                    OnPageKey(key);
            }
            base.WndProc(ref message);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (keyRegistered)
            {
                try { WindowsPageKey.Register(IntPtr.Zero, false); }
                catch (Win32Exception) { }
                keyRegistered = false;
                keyTap.Reset();
            }
            base.OnHandleDestroyed(e);
        }

        private void UpdateKeyOption()
        {
            if (usePageKey.Checked && WindowsPageKey.OfficialAppIsRunning())
            {
                usePageKey.Checked = false;
                status.Text = "Feche o Positivo Minitela para usar o botão neste aplicativo.";
                return;
            }

            RefreshKeyRegistration();
            if (usePageKey.Checked)
                status.Text = "Botão ativo. Um toque curto avança a página.";
        }

        private void RefreshKeyRegistration()
        {
            bool listen = learningKey || usePageKey.Checked;
            if (listen == keyRegistered) return;
            try
            {
                WindowsPageKey.Register(listen ? Handle : IntPtr.Zero, listen);
                keyRegistered = listen;
                keyTap.Reset();
            }
            catch (Win32Exception error)
            {
                keyRegistered = false;
                learningKey = false;
                keyTimer.Stop();
                usePageKey.Checked = false;
                status.Text = "Falha ao registrar o botão. " + error.Message;
            }
        }

        private void IdentifyPageKey()
        {
            learningKey = true;
            keyTap.Reset();
            RefreshKeyRegistration();
            if (!keyRegistered) return;
            keyTimer.Stop();
            keyTimer.Start();
            status.Text = "Dê um toque curto no botão físico da minitela agora.";
        }

        private void EndKeyIdentification(string text)
        {
            keyTimer.Stop();
            learningKey = false;
            keyTap.Reset();
            RefreshKeyRegistration();
            status.Text = text;
        }

        private async void OnPageKey(PageKey key)
        {
            if (learningKey)
            {
                keyBinding = key;
                EndKeyIdentification("Botão identificado como " + key.Name
                    + (usePageKey.Checked ? "." : ". Marque Usar botão do teclado."));
                return;
            }
            if (!usePageKey.Checked || busy) return;
            if (WindowsPageKey.OfficialAppIsRunning())
            {
                usePageKey.Checked = false;
                status.Text = "O Positivo Minitela está ativo. O botão foi desativado aqui.";
                return;
            }

            await Run(Operation.NextPage, 0);
        }

        private static void AddLabel(TableLayoutPanel grid, Label label, int col, int row, int span)
        {
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.UseMnemonic = false;
            grid.Controls.Add(label, col, row);
            if (span > 1) grid.SetColumnSpan(label, span);
        }

        private static void AddButton(TableLayoutPanel grid, Button button, int row)
        {
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(4, 4, 0, 4);
            grid.Controls.Add(button, 2, row);
        }

        private void UpdateLabels(uint? currentPage, uint? currentBrightness)
        {
            pageLabel.Text = "Página atual  " + (currentPage.HasValue ? currentPage.Value.ToString() : "—");
            brightnessLabel.Text = "Brilho atual  " + (currentBrightness.HasValue ? currentBrightness.Value.ToString() : "—");
        }

        private void SetBusy(bool value)
        {
            busy = value;
            read.Enabled = content.Enabled = identifyPageKey.Enabled = !busy;
            page.Enabled = brightness.Enabled = setPage.Enabled = setBrightness.Enabled = !busy && hasReading;
        }

        private static Result Execute(Operation operation, uint value)
        {
            var result = new Result { Port = WindowsSerial.FindPort() };
            if (operation == Operation.Find || result.Port == null) return result;
            lock (WindowsSerial.OperationLock)
            using (var port = WindowsSerial.Open(result.Port))
            {
                var client = new AhmiClient(port.BaseStream);
                if (operation == Operation.NextPage)
                    result.Page = client.AdvancePage();
                else if (operation == Operation.Page || operation == Operation.Brightness)
                {
                    Register register = operation == Operation.Page ? Register.Page : Register.Brightness;
                    try { client.WriteAndConfirm(register, value); }
                    catch (IOException error)
                    {
                        throw new IOException("A alteração ficou sem confirmação. Use Ler minitela. "
                            + error.Message, error);
                    }
                    catch (TimeoutException error)
                    {
                        throw new IOException("A alteração ficou sem confirmação. Use Ler minitela. "
                            + error.Message, error);
                    }
                    if (register == Register.Page) result.Page = value;
                    else result.Brightness = value;
                }
                else
                {
                    result.Page = client.Read(Register.Page);
                    result.Brightness = client.Read(Register.Brightness);
                }
            }
            return result;
        }

        private async Task Run(Operation operation, uint value)
        {
            if (busy) return;
            SetBusy(true);
            status.Text = operation == Operation.Find ? "" : "Comunicando com a minitela…";
            try
            {
                Result result = await Task.Run(() => Execute(operation, value));
                if (IsDisposed) return;
                if (result.Port == null)
                {
                    device.Text = "Minitela USB 0324:0324 não encontrada";
                    status.Text = "Use Ler minitela para detectar novamente.";
                    hasReading = false;
                    lastPage = lastBrightness = null;
                }
                else
                {
                    device.Text = "Minitela detectada em " + result.Port;
                    if (result.Page.HasValue)
                    {
                        lastPage = result.Page;
                        if (result.Page >= page.Minimum && result.Page <= page.Maximum)
                            page.Value = result.Page.Value;
                    }
                    if (result.Brightness.HasValue) lastBrightness = result.Brightness;
                    if (operation == Operation.Read)
                    {
                        if (result.Brightness <= brightness.Maximum)
                            brightness.Value = result.Brightness.Value;
                        hasReading = true;
                    }
                    status.Text = operation == Operation.Find ? "Selecione Ler minitela para consultar os valores."
                        : operation == Operation.Read ? "Valores lidos da minitela."
                        : operation == Operation.Page || operation == Operation.NextPage ? "Troca de página confirmada."
                        : "Ajuste de brilho confirmado.";
                }
            }
            catch (Exception error)
            {
                if (IsDisposed) return;
                device.Text = "Comunicação indisponível";
                status.Text = error.Message;
                hasReading = false;
                lastPage = lastBrightness = null;
            }
            finally
            {
                if (!IsDisposed)
                {
                    UpdateLabels(lastPage, lastBrightness);
                    SetBusy(false);
                }
            }
        }

    }
}
