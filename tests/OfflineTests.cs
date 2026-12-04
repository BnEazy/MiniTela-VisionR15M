using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MiniTelaR15M
{
    internal static class OfflineTests
    {
        private static readonly byte[] PageFive = Hex("41 48 80 09 00 D0 00 00 02 00 00 00 05 00 00 4D 49");
        private static readonly byte[] BrightnessZero = Hex("41 48 80 09 00 D0 00 00 07 00 00 00 00 00 00 4D 49");
        private static readonly byte[] BrightnessAck = Hex("41 48 80 08 00 D0 20 00 00 00 07 00 00 00 4D 49");

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 1 && args[0] == "--detectar")
                {
                    string port = WindowsSerial.FindPort();
                    Console.WriteLine(port == null ? "Minitela não encontrada." : "Minitela em " + port);
                    return port == null ? 2 : 0;
                }

                TestRequests();
                TestFrames();
                TestClient();
                TestPageKey();
                TestPageCycle();
                TestUnconfirmedWrite();
                TestMissingReply();
                TestContent();
                using (var form = new MainForm())
                {
                    form.PerformLayout();
                    Check(form.Text == "MiniTela-R15M", "Construção da janela");
                }
                using (var content = new ContentForm()) content.PerformLayout();
                Console.WriteLine("OK: quadros, ajustes simulados, botão de teclado, ciclo de páginas, ausência de resposta, divergência de valores, conteúdo, prévia de imagem e construção das janelas.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        private static void TestRequests()
        {
            Equal(Hex("41 48 00 05 00 90 C0 00 02 00 00 4D 49"), Ahmi.Request(Register.Page, null), "Consulta de página");
            Equal(Hex("41 48 00 09 00 90 80 00 02 00 00 00 05 00 00 4D 49"), Ahmi.Request(Register.Page, 5), "Troca de página");
            Equal(Hex("41 48 00 09 00 90 80 00 07 00 00 00 00 00 00 4D 49"), Ahmi.Request(Register.Brightness, 0), "Brilho zero");
            try { Ahmi.Request(Register.Brightness, 101); }
            catch (ArgumentOutOfRangeException) { return; }
            throw new Exception("O limite de brilho não foi aplicado.");
        }

        private static void TestFrames()
        {
            var parser = new FrameReader();
            byte[] garbage = Hex("00 41 48 7F FF 41");
            parser.Append(garbage, garbage.Length);
            Check(parser.Next() == null, "Prefixo dividido no início do quadro");
            byte[] pair = PageFive.Skip(1).Concat(BrightnessZero).ToArray();
            parser.Append(pair, pair.Length);
            Equal(PageFive, parser.Next(), "Primeiro quadro com bit de controle");
            Equal(BrightnessZero, parser.Next(), "Segundo quadro concatenado");
            Check(parser.Next() == null, "Consumo dos dois quadros");

            for (int split = 1; split < PageFive.Length; split++)
            {
                parser.Append(PageFive, split);
                Check(parser.Next() == null, "Fragmento em " + split);
                byte[] rest = PageFive.Skip(split).ToArray();
                parser.Append(rest, rest.Length);
                Equal(PageFive, parser.Next(), "Recomposição em " + split);
            }
            var malformed = (byte[])PageFive.Clone();
            malformed[malformed.Length - 1] = 0;
            byte[] mixed = malformed.Concat(PageFive).ToArray();
            parser.Append(mixed, mixed.Length);
            Equal(PageFive, parser.Next(), "Ressincronização após terminador inválido");
        }

        private static void TestClient()
        {
            byte[] pageAck = (byte[])BrightnessAck.Clone();
            pageAck[10] = 2;
            Check(Ahmi.IsWriteAck(pageAck, 2), "Confirmação real da página");
            Check(Ahmi.IsWriteAck(BrightnessAck, 7), "Confirmação real do brilho");
            Check(!Ahmi.IsWriteAck(BrightnessAck, 0), "Confirmação de outro registrador");
            using (var port = new FakePort(pageAck, PageFive, BrightnessAck, BrightnessZero))
            {
                var client = new AhmiClient(port);
                client.WriteAndConfirm(Register.Page, 5);
                client.WriteAndConfirm(Register.Brightness, 0);
                Equal(Ahmi.Request(Register.Page, 5), port.Sent[0], "Escrita da página");
                Equal(Ahmi.Request(Register.Page, null), port.Sent[1], "Confirmação da página");
                Equal(Ahmi.Request(Register.Brightness, 0), port.Sent[2], "Escrita do brilho");
                Equal(Ahmi.Request(Register.Brightness, null), port.Sent[3], "Confirmação do brilho");
            }
        }

        private static void TestPageKey()
        {
            var tap = new PageKeyTap();
            var f16 = new PageKey { Code = PageKey.F16, Scan = 0x67, Device = new IntPtr(1) };
            var release = f16;
            release.Released = true;
            Check(!tap.Observe(f16, 0, false, null), "Só dispara na liberação");
            Check(!tap.Observe(f16, 50, false, null), "Repetição ignorada");
            Check(tap.Observe(release, 90, false, null), "Toque curto F16");
            tap.Observe(f16, 1000, false, null);
            Check(!tap.Observe(release, 1500, false, null), "Pressão longa ignorada");

            var ctrl = new PageKey { Code = PageKey.RightCtrl, Scan = 0x1d,
                Device = new IntPtr(2), Extended = true };
            var ctrlRelease = ctrl;
            ctrlRelease.Released = true;
            tap.Observe(ctrl, 2000, false, null);
            Check(!tap.Observe(ctrlRelease, 2100, false, null), "Ctrl direito exige identificação");
            tap.Observe(ctrl, 2200, true, null);
            Check(tap.Observe(ctrlRelease, 2280, true, null), "Identificação do Ctrl direito");
            tap.Observe(ctrl, 2300, false, ctrl);
            tap.Observe(new PageKey { Code = 0x43, Device = ctrl.Device }, 2340, false, ctrl);
            Check(!tap.Observe(ctrlRelease, 2370, false, ctrl), "Ctrl+C preservado");
            tap.Observe(ctrl, 2400, false, ctrl);
            var otherRelease = ctrlRelease;
            otherRelease.Device = new IntPtr(3);
            Check(!tap.Observe(otherRelease, 2430, false, ctrl), "Outro teclado não dispara");
            Check(tap.Observe(ctrlRelease, 2460, false, ctrl), "Toque isolado após aprender");
        }

        private static void TestPageCycle()
        {
            byte[] ack = (byte[])BrightnessAck.Clone();
            ack[10] = 2;
            foreach (byte start in new byte[] { 1, 6, 7, 9 })
            {
                byte expected = (byte)(start < 7 ? start + 1 : 1);
                var before = (byte[])PageFive.Clone();
                var after = (byte[])PageFive.Clone();
                before[12] = start;
                after[12] = expected;
                using (var port = new FakePort(before, ack, after))
                {
                    Check(new AhmiClient(port).AdvancePage() == expected, "Avanço da página " + start);
                    Equal(Ahmi.Request(Register.Page, null), port.Sent[0], "Lê a página do dispositivo");
                    Equal(Ahmi.Request(Register.Page, expected), port.Sent[1], "Envia só a próxima página");
                    Equal(Ahmi.Request(Register.Page, null), port.Sent[2], "Confirma o avanço");
                }
            }
        }

        private static void TestUnconfirmedWrite()
        {
            using (var port = new FakePort(BrightnessAck, BrightnessZero))
            {
                var client = new AhmiClient(port);
                try { client.WriteAndConfirm(Register.Brightness, 85); }
                catch (IOException)
                {
                    Check(port.Sent.Count == 2, "A escrita não é repetida após resposta divergente");
                    return;
                }
            }
            throw new Exception("Uma leitura divergente foi aceita como confirmação.");
        }

        private static void TestMissingReply()
        {
            using (var port = new FakePort(new byte[0]))
            {
                var client = new AhmiClient(port);
                try { client.Read(Register.Page); }
                catch (TimeoutException)
                {
                    Check(port.Sent.Count == 1, "A consulta não é repetida sem resposta");
                    return;
                }
            }
            throw new Exception("Uma consulta sem resposta passou como concluída.");
        }

        private static void TestContent()
        {
            Equal(Hex("41 48 00 09 00 90 D0 07 D6 00 02 C3 A9 00 00 4D 49"),
                PanelContent.TextRequest(TextTag.Clock, "é"), "Tag de texto UTF-8");
            Equal(Hex("41 48 00 09 00 90 80 04 4D 00 00 00 63 00 00 4D 49"),
                Ahmi.Request(Register.MediaDuration, 99), "Tag numérica de mídia de 16 bits");
            Check(PanelContent.ForScreen(new string('x', 95) + "é").Length == 95, "Truncamento UTF-8");
            Check(PanelContent.ClockText(new DateTime(2026, 11, 24, 8, 5, 0)) == "24/11 08:05", "Relógio");
            var notice = new Aviso { App = "WhatsApp" };
            Check(notice.Matches(0) && notice.Matches(1) && !notice.Matches(2), "Filtro de WhatsApp");
            notice.App = "Microsoft Outlook";
            Check(notice.Matches(2) && !notice.Matches(1), "Filtro de e-mail");
            var fixture = new Clima.Daily { temperature_2m_min = new double?[] { 12, 13, 14 },
                temperature_2m_max = new double?[] { 21, 22, 23 }, weather_code = new int?[] { 0, 61, null } };
            Previsao forecast = Clima.Format("Cidade", fixture);
            Check(forecast.Temperatures[2] == "14°/23°" && forecast.Conditions[1] == "Chuva",
                "Formatação da previsão");
            using (var image = new Bitmap(80, 40))
            {
                using (Graphics g = Graphics.FromImage(image)) g.Clear(Color.Red);
                using (Bitmap crop = ContentForm.CropPreview(image))
                    Check(crop.Width == 240 && crop.Height == 240 && crop.GetPixel(120, 120).R == 255,
                        "Prévia central de imagem");
            }
            using (var port = new FakePort(Hex("41 48 80 08 00 D0 20 00 00 07 D6 00 00 00 4D 49")))
            {
                new AhmiClient(port).WriteText(TextTag.Clock, "é");
                Check(port.Sent.Count == 1, "Confirmação de tag de texto");
            }
        }

        private sealed class FakePort : MemoryStream
        {
            private readonly Queue<byte[]> replies;
            private byte[] available;
            private int position;
            internal readonly List<byte[]> Sent = new List<byte[]>();

            internal FakePort(params byte[][] replies) { this.replies = new Queue<byte[]>(replies); }

            public override void Write(byte[] buffer, int offset, int count)
            {
                Sent.Add(buffer.Skip(offset).Take(count).ToArray());
                available = replies.Dequeue();
                position = 0;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int received = Math.Min(Math.Min(3, count), available.Length - position);
                Array.Copy(available, position, buffer, offset, received);
                position += received;
                return received;
            }
        }

        private static byte[] Hex(string value)
        {
            return value.Split(' ').Select(part => Convert.ToByte(part, 16)).ToArray();
        }

        private static void Equal(byte[] expected, byte[] actual, string message)
        {
            Check(actual != null && expected.SequenceEqual(actual), message);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("Falha offline. " + message);
        }
    }
}
