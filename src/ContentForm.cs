using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Media.Control;

namespace MiniTelaR15M
{
    internal sealed class ContentForm : Form
    {
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly Label status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Timer timer = new Timer { Interval = 15000 };
        private readonly CheckBox liveClock = new CheckBox { Text = "Atualizar relógio automaticamente", AutoSize = true };
        private readonly CheckBox liveNotices = new CheckBox { Text = "Enviar novas notificações do filtro", AutoSize = true };
        private readonly ComboBox filter = Choices("Todas", "WhatsApp", "E-mail");
        private readonly ListBox notices = new ListBox { Width = 560, Height = 105 };
        private readonly TextBox noticeTitle = new TextBox { Width = 560, MaxLength = 120 };
        private readonly TextBox noticeBody = new TextBox { Width = 560, MaxLength = 350 };
        private readonly Label media = Caption("Inicie a música no YouTube Music ou em um player compatível.");
        private readonly Label clock = Caption("");
        private readonly TextBox search = new TextBox { Width = 300, MaxLength = 120 };
        private readonly ComboBox cities = Choices();
        private readonly Label weather = Caption("");
        private readonly PictureBox preview = new PictureBox { Size = new Size(240, 240), BackColor = Color.FromArgb(23, 40, 34) };
        private DateTimeOffset noticeSince;
        private string lastClock;
        private Previsao forecast;
        private bool busy;

        internal ContentForm()
        {
            Text = "MiniTela · Conteúdo";
            Font = new Font("Segoe UI", 10F);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(630, 465);
            MinimumSize = new Size(630, 465);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.Controls.Add(tabs, 0, 0);
            layout.Controls.Add(status, 0, 1);
            Controls.Add(layout);

            BuildNotifications();
            BuildMedia();
            BuildWeather();
            BuildImages();
            noticeSince = DateTimeOffset.Now;
            liveNotices.CheckedChanged += delegate { noticeSince = DateTimeOffset.Now; };
            timer.Tick += async delegate { await Tick(); };
            FormClosing += delegate(object sender, FormClosingEventArgs args)
            {
                if (busy && args.CloseReason == CloseReason.UserClosing) args.Cancel = true;
            };
            UpdateClock();
            timer.Start();
        }

        private void BuildNotifications()
        {
            FlowLayoutPanel p = Tab("Notificações");
            bool packaged = WindowsContent.HasPackage;
            p.Controls.Add(Caption(packaged ? "Selecione quais notificações do Windows exibir."
                : "A captura automática requer a versão empacotada do aplicativo."));
            filter.Width = 140;
            filter.SelectedIndex = 0;
            var allow = ActionButton("Permitir acesso", WindowsContent.AllowNotifications);
            var load = ActionButton("Consultar Windows", LoadNotices);
            allow.Enabled = load.Enabled = liveNotices.Enabled = packaged;
            p.Controls.Add(Row(filter, allow, load));
            if (packaged)
            {
                p.Controls.Add(liveNotices);
                p.Controls.Add(notices);
            }
            p.Controls.Add(Caption("Remetente ou título"));
            p.Controls.Add(noticeTitle);
            p.Controls.Add(Caption("Mensagem"));
            p.Controls.Add(noticeBody);
            p.Controls.Add(ActionButton("Exibir aviso na minitela", async delegate
            {
                string title = noticeTitle.Text.Trim(), body = noticeBody.Text.Trim();
                if (title.Length == 0 && body.Length == 0)
                    throw new InvalidOperationException("Informe um título ou uma mensagem.");
                await SendNotice(title, body);
            }));
            notices.SelectedIndexChanged += delegate
            {
                var item = notices.SelectedItem as Aviso;
                if (item == null) return;
                noticeTitle.Text = item.Title;
                noticeBody.Text = item.Body;
            };
            noticeTitle.AccessibleName = "Remetente ou título";
            noticeBody.AccessibleName = "Mensagem";
        }

        private async Task LoadNotices()
        {
            Aviso[] recent = await WindowsContent.Notifications();
            notices.Items.Clear();
            notices.Items.AddRange(recent.Where(item => item.Matches(filter.SelectedIndex)).ToArray());
            status.Text = notices.Items.Count == 0 ? "Nenhum aviso para o filtro selecionado." : "Selecione um aviso para preencher os campos.";
        }

        private Task SendNotice(string title, string body)
        {
            return Send(client => { client.WriteText(TextTag.NotificationTitle, title); client.WriteText(TextTag.NotificationBody, body); });
        }

        private void BuildMedia()
        {
            FlowLayoutPanel p = Tab("Música");
            p.Controls.Add(media);
            var open = new Button { AutoSize = true, Text = "Abrir YouTube Music" };
            open.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo("https://music.youtube.com/") { UseShellExecute = true }); }
                catch (Exception error) { status.Text = error.Message; }
            };
            p.Controls.Add(Row(open, ActionButton("Identificar reprodução", async delegate { await RefreshMedia(false); })));
            p.Controls.Add(Row(
                ActionButton("Anterior", () => MediaAction(s => s.TrySkipPreviousAsync().AsTask())),
                ActionButton("Play / pausa", () => MediaAction(s => s.TryTogglePlayPauseAsync().AsTask())),
                ActionButton("Próxima", () => MediaAction(s => s.TrySkipNextAsync().AsTask()))));
            p.Controls.Add(ActionButton("Exibir música na minitela", () => RefreshMedia(true)));
        }

        private async Task MediaAction(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> action)
        {
            var session = await WindowsContent.MediaSession();
            if (!await action(session))
                throw new InvalidOperationException("O player recusou este controle.");
            status.Text = "Comando aceito pelo player.";
        }

        private async Task RefreshMedia(bool show)
        {
            var session = await WindowsContent.MediaSession();
            var song = await session.TryGetMediaPropertiesAsync().AsTask();
            string title = string.IsNullOrWhiteSpace(song.Title) ? "Sem título" : song.Title;
            media.Text = string.IsNullOrWhiteSpace(song.Artist) ? title : title + " · " + song.Artist;
            if (show)
            {
                var state = session.GetPlaybackInfo().PlaybackStatus;
                var timeline = session.GetTimelineProperties();
                uint total = Seconds(timeline.EndTime - timeline.StartTime);
                uint position = Math.Min(total, Seconds(timeline.Position - timeline.StartTime));
                await Send(client =>
                {
                    client.WriteText(TextTag.Media, title);
                    client.WriteAndConfirm(Register.MediaDuration, total);
                    client.WriteAndConfirm(Register.MediaPosition, position);
                    client.WriteAndConfirm(Register.MediaPlaying, state == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? 1u : 0u);
                });
            }
        }

        private static uint Seconds(TimeSpan time)
        {
            return (uint)Math.Max(0, Math.Min(uint.MaxValue, time.TotalSeconds));
        }

        private void BuildWeather()
        {
            FlowLayoutPanel p = Tab("Relógio e clima");
            p.Controls.Add(clock);
            p.Controls.Add(Row(ActionButton("Exibir hora e data", () => SendClock()), liveClock));
            p.Controls.Add(Caption("Cidade para consultar na Open-Meteo"));
            search.AccessibleName = "Cidade";
            p.Controls.Add(Row(search, ActionButton("Buscar cidades", async delegate
            {
                Cidade[] options = await Clima.Search(search.Text);
                forecast = null;
                weather.Text = "";
                cities.Items.Clear();
                cities.Items.AddRange(options);
                if (options.Length > 0) cities.SelectedIndex = 0;
                status.Text = options.Length == 0 ? "Cidade não encontrada." : "Selecione a cidade na lista.";
            })));
            cities.Width = 300;
            cities.AccessibleName = "Cidade encontrada";
            cities.SelectedIndexChanged += delegate { forecast = null; weather.Text = ""; };
            p.Controls.Add(Row(cities, ActionButton("Consultar previsão", async delegate
            {
                var city = cities.SelectedItem as Cidade;
                if (city == null) throw new InvalidOperationException("Selecione uma cidade.");
                forecast = await Clima.Forecast(city);
                weather.Text = "Hoje " + forecast.Temperatures[0] + " · " + forecast.Conditions[0]
                    + "\nAmanhã " + forecast.Temperatures[1] + " · " + forecast.Conditions[1]
                    + "\nDepois " + forecast.Temperatures[2] + " · " + forecast.Conditions[2];
            })));
            p.Controls.Add(weather);
            p.Controls.Add(ActionButton("Exibir previsão na minitela", async delegate
            {
                Previsao current = forecast;
                if (current == null) throw new InvalidOperationException("Consulte a previsão primeiro.");
                await Send(current.Show);
            }));
        }

        private async Task SendClock()
        {
            string value = PanelContent.ClockText(DateTime.Now);
            await Send(client => client.WriteText(TextTag.Clock, value));
            lastClock = value;
        }

        private void UpdateClock() { clock.Text = DateTime.Now.ToString("dd/MM/yyyy   HH:mm"); }

        private async Task Tick()
        {
            if (busy || IsDisposed) return;
            UpdateClock();
            if (!liveClock.Checked && !liveNotices.Checked) return;
            await Run(async delegate
            {
                try
                {
                    if (liveClock.Checked && lastClock != PanelContent.ClockText(DateTime.Now))
                        await SendClock();
                    if (liveNotices.Checked)
                    {
                        Aviso[] incoming = await WindowsContent.Notifications();
                        Aviso next = incoming.FirstOrDefault(item => item.Time > noticeSince && item.Matches(filter.SelectedIndex));
                        if (next == null) return;
                        await SendNotice(next.Title, next.Body);
                        noticeSince = next.Time;
                    }
                }
                catch
                {
                    liveClock.Checked = liveNotices.Checked = false;
                    throw;
                }
            });
        }

        private void BuildImages()
        {
            FlowLayoutPanel p = Tab("Imagem");
            var choose = new Button { Text = "Escolher imagem…", AutoSize = true };
            p.Controls.Add(Row(choose));
            p.Controls.Add(preview);
            p.Controls.Add(Caption("Prévia de 240 × 240. O tema atual recebe imagens próprias via flash."));
            choose.Click += delegate
            {
                using (var dialog = new OpenFileDialog { Filter = FotoPainel.Filtro, CheckFileExists = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        Bitmap newPreview = CropPreview(dialog.FileName);
                        if (preview.Image != null) preview.Image.Dispose();
                        preview.Image = newPreview;
                        status.Text = Path.GetFileName(dialog.FileName) + " · prévia local";
                    }
                    catch (Exception error) { status.Text = "A imagem não pôde ser aberta. " + error.Message; }
                }
            };
        }

        internal static Bitmap CropPreview(string path)
        {
            return FotoPainel.Abrir(path);
        }

        internal static Bitmap CropPreview(Image source)
        {
            return FotoPainel.Recortar(source);
        }

        private async Task Send(Action<AhmiClient> action)
        {
            status.Text = "Enviando à minitela…";
            await Task.Run(() => PanelContent.Send(action));
            status.Text = "Envio confirmado pela minitela.";
        }

        private async Task Run(Func<Task> action)
        {
            if (busy) return;
            busy = true;
            tabs.Enabled = false;
            status.Text = "";
            try { await action(); }
            catch (Exception error) { status.Text = error.Message; }
            finally { busy = false; if (!IsDisposed) tabs.Enabled = true; }
        }

        private Button ActionButton(string label, Func<Task> action)
        {
            var button = new Button { Text = label, AutoSize = true };
            button.Click += async delegate { await Run(action); };
            return button;
        }

        private FlowLayoutPanel Tab(string name)
        {
            var page = new TabPage(name);
            var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, AutoScroll = true, Padding = new Padding(12) };
            page.Controls.Add(layout);
            tabs.TabPages.Add(page);
            return layout;
        }

        private static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, MaximumSize = new Size(550, 0), Margin = new Padding(3, 8, 3, 3) };
        }

        private static FlowLayoutPanel Row(params Control[] controls)
        {
            var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            panel.Controls.AddRange(controls);
            return panel;
        }

        private static ComboBox Choices(params string[] entries)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(entries);
            return box;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                if (preview.Image != null) preview.Image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
