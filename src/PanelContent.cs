using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace MiniTelaR15M
{
    internal enum TextTag : ushort
    {
        Battery = 1082, Media = 1100, MediaArtist = 1103, NotificationTitle = 1140, NotificationBody = 1141,
        EmailSender = 1142, EmailBody = 1143, NoteTitle = 1144, NoteBody = 1145,
        TodayConditions = 1114, TomorrowConditions = 1119, AfterTomorrowConditions = 1124,
        Clock = 2006, City = 2027, Today = 2030, Tomorrow = 2031, AfterTomorrow = 2032,
        WeatherDay3 = 2033, WeatherDay4 = 2034, WeatherDay5 = 2035, WeatherDay6 = 2036,
        CurrentTemperature = 2040, WeatherLabel1 = 2041, WeatherLabel2 = 2042, WeatherLabel3 = 2043,
        WeatherLabel4 = 2044, WeatherLabel5 = 2045, WeatherLabel6 = 2046,
        CpuUsage = 2101, GpuUsage = 2102, VramUsage = 2103, RamUsage = 2104, Fps = 2105, CpuFrequency = 2106
    }

    internal static class PanelContent
    {
        internal static byte[] TextRequest(TextTag tag, string text)
        {
            if (!Enum.IsDefined(typeof(TextTag), tag))
                throw new ArgumentOutOfRangeException("tag");
            byte[] payload = Encoding.UTF8.GetBytes(ForScreen(text, 96, tag == TextTag.NoteBody));
            var frame = new byte[15 + payload.Length];
            frame[0] = 0x41;
            frame[1] = 0x48;
            frame[3] = (byte)(frame.Length - 8);
            frame[5] = 0x90;
            frame[6] = 0xD0;
            frame[7] = (byte)((ushort)tag >> 8);
            frame[8] = (byte)tag;
            frame[10] = (byte)payload.Length;
            Buffer.BlockCopy(payload, 0, frame, 11, payload.Length);
            frame[frame.Length - 2] = 0x4D;
            frame[frame.Length - 1] = 0x49;
            return frame;
        }

        internal static string ForScreen(string text, int limite = 96, bool manterLinhas = false)
        {
            string aparado = (text ?? "").Trim();
            if (manterLinhas) aparado = aparado.Replace("\r\n", "\n").Replace('\r', '\n');
            var clean = new StringBuilder();
            foreach (char ch in aparado)
                if (!char.IsControl(ch) || char.IsWhiteSpace(ch))
                    clean.Append(char.IsWhiteSpace(ch) && !(manterLinhas && ch == '\n') ? ' ' : ch);

            var limited = new StringBuilder();
            TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(clean.ToString());
            int bytes = 0;
            while (elements.MoveNext())
            {
                string element = elements.GetTextElement();
                int size = Encoding.UTF8.GetByteCount(element);
                if (bytes + size > limite) break;
                bytes += size;
                limited.Append(element);
            }
            return limited.Length == 0 ? " " : limited.ToString();
        }

        internal static void Send(Action<AhmiClient> action)
        {
            string name = WindowsSerial.FindPort();
            if (name == null) throw new IOException("Minitela USB 0324:0324 não encontrada.");
            lock (WindowsSerial.OperationLock)
            using (var port = WindowsSerial.Open(name))
                action(new AhmiClient(port.BaseStream));
        }

        internal static string ClockText(DateTime now)
        {
            return now.ToString("dd/MM HH:mm", CultureInfo.GetCultureInfo("pt-BR"));
        }
    }
}
