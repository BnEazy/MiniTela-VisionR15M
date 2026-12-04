using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MiniTelaR15M
{
    internal struct PageKey
    {
        internal const int F16 = 0x7f;
        internal const int RightCtrl = 0xa3;

        internal IntPtr Device;
        internal int Code;
        internal int Scan;
        internal bool Extended;
        internal bool Released;

        internal bool Candidate { get { return Code == F16 || Code == RightCtrl; } }
        internal string Name { get { return Code == F16 ? "F16" : "Ctrl direito"; } }

        internal bool SameKey(PageKey other)
        {
            return Device == other.Device && Code == other.Code && Scan == other.Scan
                && Extended == other.Extended;
        }
    }

    internal sealed class PageKeyTap
    {
        private PageKey? held;
        private long started;
        private bool chord;
        private readonly HashSet<PageKey> pressionadas = new HashSet<PageKey>();

        internal bool Observe(PageKey key, long milliseconds, bool learning, PageKey? binding, bool automatico = false)
        {
            var assinatura = key;
            assinatura.Released = false;
            bool outrasPressionadas = pressionadas.Count != 0;
            if (!key.Released)
            {
                pressionadas.Add(assinatura);
                if (held.HasValue)
                {
                    if (!held.Value.SameKey(key)) chord = true;
                }
                else if (key.Candidate && (learning || (binding.HasValue
                    ? binding.Value.SameKey(key) : key.Code == PageKey.F16 || (automatico && !outrasPressionadas))))
                {
                    held = key;
                    started = milliseconds;
                }
                return false;
            }
            pressionadas.Remove(assinatura);
            if (!held.HasValue || !held.Value.SameKey(key)) return false;

            bool tap = !chord && milliseconds >= started && milliseconds - started < 300;
            held = null;
            chord = false;
            return tap;
        }

        internal void Reset()
        {
            held = null;
            chord = false;
            pressionadas.Clear();
        }
    }

    internal static class WindowsPageKey
    {
        internal const int DeviceChangeMessage = 0x00fe;
        internal const int InputMessage = 0x00ff;
        private const uint RawInput = 0x10000003;
        private const uint RawKeyboardType = 1;
        private const uint InputSink = 0x100;
        private const uint DeviceNotify = 0x2000;
        private const uint Remove = 1;
        private static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(Header));
        private static readonly uint DeviceSize = (uint)Marshal.SizeOf(typeof(Device));
        private static readonly uint KeySize = HeaderSize + (uint)Marshal.SizeOf(typeof(Keyboard));

        internal static bool OfficialAppIsRunning()
        {
            Process[] processes = Process.GetProcessesByName("MiniTelaApp");
            foreach (Process process in processes) process.Dispose();
            return processes.Length != 0;
        }

        internal static bool EhCtrlDireitoInterno(PageKey tecla)
        {
            if (tecla.Released || tecla.Code != PageKey.RightCtrl || tecla.Scan != 0x1d
                || !tecla.Extended || tecla.Device == IntPtr.Zero) return false;

            const uint nomeDoDispositivo = 0x20000007;
            uint caracteres = 0;
            if (GetRawInputDeviceInfo(tecla.Device, nomeDoDispositivo, null, ref caracteres) == uint.MaxValue
                || caracteres == 0 || caracteres > 4096) return false;
            var nome = new StringBuilder((int)caracteres);
            if (GetRawInputDeviceInfo(tecla.Device, nomeDoDispositivo, nome, ref caracteres) == uint.MaxValue)
                return false;
            return EhTecladoInterno(nome.ToString());
        }

        internal static bool EhTecladoInterno(string dispositivo)
        {
            return dispositivo != null
                && dispositivo.StartsWith(@"\\?\ACPI#MSFT0001#", StringComparison.OrdinalIgnoreCase);
        }

        internal static void Register(IntPtr window, bool receive, bool notify = false)
        {
            var device = new Device
            {
                UsagePage = 1,
                Usage = 6,
                Flags = receive ? InputSink | (notify ? DeviceNotify : 0u) : Remove,
                Window = receive ? window : IntPtr.Zero,
            };
            if (!RegisterRawInputDevices(new[] { device }, 1, DeviceSize))
                throw new Win32Exception();
        }

        internal static bool TryRead(IntPtr handle, out PageKey key)
        {
            key = default(PageKey);
            uint size = (uint)Marshal.SizeOf(typeof(Input));
            Input input;
            uint transferred = GetRawInputData(handle, RawInput, out input, ref size, HeaderSize);
            if (transferred == uint.MaxValue || transferred < KeySize || input.Header.Type != RawKeyboardType
                || input.Keyboard.VirtualKey >= 255 || input.Keyboard.MakeCode == 255)
                return false;

            bool extended = (input.Keyboard.Flags & 2) != 0;
            int code = input.Keyboard.VirtualKey;
            if (code == 0x11 && extended) code = PageKey.RightCtrl;
            key = new PageKey
            {
                Device = input.Header.Device,
                Code = code,
                Scan = input.Keyboard.MakeCode,
                Extended = extended,
                Released = (input.Keyboard.Flags & 1) != 0,
            };
            return true;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Device
        {
            internal ushort UsagePage;
            internal ushort Usage;
            internal uint Flags;
            internal IntPtr Window;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            internal uint Type;
            internal uint Size;
            internal IntPtr Device;
            internal IntPtr Parameter;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Keyboard
        {
            internal ushort MakeCode;
            internal ushort Flags;
            internal ushort Reserved;
            internal ushort VirtualKey;
            internal uint Message;
            internal uint ExtraInformation;
        }

        // A união nativa reserva também o espaço de RAWMOUSE.
        [StructLayout(LayoutKind.Sequential, Size = 48)]
        private struct Input
        {
            internal Header Header;
            internal Keyboard Keyboard;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);

        [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder data, ref uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr input, uint command, out Input data,
            ref uint size, uint headerSize);
    }
}
