using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace MiniTelaR15M
{
    internal enum Register : ushort
    {
        Page = 2, Brightness = 7, MediaDuration = 1101, MediaPosition = 1102, MediaProgress = 1104, MediaPlaying = 2003,
        WeatherIcon1 = 2051, WeatherIcon2 = 2052, WeatherIcon3 = 2053,
        WeatherIcon4 = 2054, WeatherIcon5 = 2055, WeatherIcon6 = 2056,
        PerformanceVersion = 2119, PhotoVersion = 2140,
        CpuHistory1 = 2120, CpuHistory2 = 2121, CpuHistory3 = 2122, CpuHistory4 = 2123,
        CpuHistory5 = 2124, CpuHistory6 = 2125, CpuHistory7 = 2126, CpuHistory8 = 2127,
        CpuHistory9 = 2128, CpuHistory10 = 2129, CpuHistory11 = 2130, CpuHistory12 = 2131
    }

    internal static class Ahmi
    {
        internal static byte[] Request(Register register, uint? value)
        {
            if (!Enum.IsDefined(typeof(Register), register))
                throw new ArgumentOutOfRangeException("register");
            if (value.HasValue && register == Register.Brightness && value.Value > 100)
                throw new ArgumentOutOfRangeException("value", "O brilho deve estar entre 0 e 100.");

            var frame = new byte[value.HasValue ? 17 : 13];
            frame[0] = 0x41;
            frame[1] = 0x48;
            frame[3] = (byte)(frame.Length - 8);
            frame[5] = 0x90;
            frame[6] = value.HasValue ? (byte)0x80 : (byte)0xC0;
            frame[7] = (byte)((ushort)register >> 8);
            frame[8] = (byte)register;
            if (value.HasValue)
                for (int i = 0; i < 4; i++)
                    frame[9 + i] = (byte)(value.Value >> (24 - 8 * i));
            frame[frame.Length - 2] = 0x4D;
            frame[frame.Length - 1] = 0x49;
            return frame;
        }

        internal static uint ReadUInt32(byte[] bytes, int offset)
        {
            return ((uint)bytes[offset] << 24) | ((uint)bytes[offset + 1] << 16)
                | ((uint)bytes[offset + 2] << 8) | bytes[offset + 3];
        }

        internal static void ValidateTextureStatus(byte[] frame)
        {
            // A resposta registrada neste notebook tem três bytes depois do deslocamento.
            if (frame.Length < 31) throw new IOException("A minitela retornou um estado incompleto.");
            if (frame[6] != 0x10 && frame[6] != 0x20)
                throw new IOException("A minitela não está disponível para atualização. Aguarde e tente de novo.");
            if (ReadUInt32(frame, 23) != 0)
                throw new IOException("A minitela ainda tem uma transferência em andamento. Aguarde e tente de novo.");
        }

        internal static bool IsValue(byte[] frame, Register register)
        {
            return frame.Length == 17 && frame[4] == 0 && frame[5] == 0xD0
                && frame[6] == 0 && frame[7] == (byte)((ushort)register >> 8) && frame[8] == (byte)register;
        }

        internal static bool IsWriteAck(byte[] frame, ushort register)
        {
            return frame.Length == 16 && frame[4] == 0 && frame[5] == 0xD0
                && frame[6] == 0x20 && frame[9] == (byte)(register >> 8) && frame[10] == (byte)register;
        }
    }

    internal sealed class FrameReader
    {
        private readonly List<byte> pending = new List<byte>();
        private readonly int maximumBodyLength;

        internal FrameReader(int maximumBodyLength = 9)
        {
            this.maximumBodyLength = maximumBodyLength;
        }

        internal void Append(byte[] bytes, int count)
        {
            for (int i = 0; i < count; i++)
                pending.Add(bytes[i]);
        }

        internal byte[] Next()
        {
            while (pending.Count >= 2)
            {
                if (pending[0] != 0x41 || pending[1] != 0x48)
                {
                    pending.RemoveAt(0);
                    continue;
                }
                if (pending.Count < 4) return null;
                int length = ((pending[2] & 0x7F) << 8) | pending[3];
                if (length < 2 || length > maximumBodyLength)
                {
                    pending.RemoveAt(0);
                    continue;
                }
                int total = length + 8;
                if (pending.Count < total) return null;
                // Todas as respostas observadas para estas operações têm CRC zerado.
                if (pending[total - 4] != 0 || pending[total - 3] != 0
                    || pending[total - 2] != 0x4D || pending[total - 1] != 0x49)
                {
                    pending.RemoveAt(0);
                    continue;
                }
                byte[] frame = pending.GetRange(0, total).ToArray();
                pending.RemoveRange(0, total);
                return frame;
            }
            return null;
        }
    }

    internal sealed class AhmiClient
    {
        internal const int PageCount = 7;
        private readonly Stream stream;
        // O maior quadro aceito é a resposta de estado da textura.
        private readonly FrameReader frames = new FrameReader(26);
        private readonly byte[] buffer = new byte[256];

        internal AhmiClient(Stream stream) { this.stream = stream; }

        internal uint Read(Register register)
        {
            Send(Ahmi.Request(register, null));
            byte[] reply = Receive(frame => Ahmi.IsValue(frame, register), 1800);
            if (reply == null)
                throw new TimeoutException("A minitela não retornou o valor no prazo.");
            return Ahmi.ReadUInt32(reply, 9);
        }

        internal string ReadTextureIdentifier()
        {
            Send(new byte[] { 0x41, 0x48, 0, 2, 0, 0x85, 0, 0, 0x4D, 0x49 });
            byte[] resposta = Receive(frame => frame.Length >= 31 && frame[4] == 0 && frame[5] == 0xC5, 2800);
            if (resposta == null)
                throw new TimeoutException("A minitela não informou o tema instalado.");
            Ahmi.ValidateTextureStatus(resposta);
            return BitConverter.ToString(resposta, 7, 16).Replace("-", "");
        }

        internal uint AdvancePage()
        {
            uint current = Read(Register.Page);
            uint next = current >= 1 && current < PageCount ? current + 1 : 1u;
            WriteAndConfirm(Register.Page, next);
            return next;
        }

        internal void WriteAndConfirm(Register register, uint value)
        {
            byte[] request = Ahmi.Request(register, value);
            Send(request);
            Receive(frame => Ahmi.IsWriteAck(frame, (ushort)register), 550);
            uint observed = Read(register);
            if (observed != value)
                throw new IOException("A minitela retornou o valor " + observed
                    + " após o ajuste. Era esperado " + value + ".");
        }

        internal void WriteText(TextTag register, string text)
        {
            Send(PanelContent.TextRequest(register, text));
            if (Receive(frame => Ahmi.IsWriteAck(frame, (ushort)register), 1500) == null)
                throw new TimeoutException("A minitela não confirmou a tag de texto " + (ushort)register + ".");
        }

        private void Send(byte[] request)
        {
            stream.Write(request, 0, request.Length);
        }

        private byte[] Receive(Predicate<byte[]> accepts, int timeoutMs)
        {
            var elapsed = Stopwatch.StartNew();
            while (elapsed.ElapsedMilliseconds < timeoutMs)
            {
                byte[] frame;
                while ((frame = frames.Next()) != null)
                    if (accepts(frame)) return frame;

                try
                {
                    int count = stream.Read(buffer, 0, buffer.Length);
                    if (count == 0) break;
                    frames.Append(buffer, count);
                }
                catch (TimeoutException) { }
            }
            return null;
        }
    }
}
