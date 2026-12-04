using System;
using System.ComponentModel;
using System.IO;
using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MiniTelaR15M
{
    internal static class WindowsSerial
    {
        internal static readonly object OperationLock = new object();
        private static readonly Guid InterfaceClass = new Guid("86E0D1E0-8089-11D0-9CE4-08003E301F73");
        private static readonly Guid SerialProperties = new Guid("4C6BF15C-4C03-4AAC-91F5-64C0F852BCF4");
        private const ushort DeviceId = 0x0324;
        private const int ErrorNoMoreItems = 259;
        private const int ErrorNotFound = 1168;
        private const int ErrorInsufficientBuffer = 122;

        internal static string FindPort()
        {
            string ignorada;
            return FindPort(false, out ignorada);
        }

        internal static string FindPort(out string instance)
        {
            return FindPort(true, out instance);
        }

        private static string FindPort(bool readInstance, out string instance)
        {
            instance = null;
            Guid type = InterfaceClass;
            // DIGCF_PRESENT | DIGCF_DEVICEINTERFACE
            IntPtr devices = SetupDiGetClassDevs(ref type, null, IntPtr.Zero, 0x12);
            if (devices == new IntPtr(-1)) throw new Win32Exception();

            try
            {
                string found = null;
                for (uint index = 0; ; index++)
                {
                    var item = new InterfaceData { Size = Marshal.SizeOf(typeof(InterfaceData)) };
                    if (!SetupDiEnumDeviceInterfaces(devices, IntPtr.Zero, ref type, index, ref item))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == ErrorNoMoreItems) return found;
                        throw new Win32Exception(error);
                    }

                    if ((item.Flags & 1) == 0 || UsbId(devices, ref item, 2) != DeviceId
                        || UsbId(devices, ref item, 3) != DeviceId)
                        continue;

                    byte[] rawName = ReadProperty(devices, ref item, 4, 0x12, 128);
                    string name = rawName == null ? "" : Encoding.Unicode.GetString(rawName).TrimEnd('\0');
                    if (!Regex.IsMatch(name, @"\ACOM[1-9][0-9]*\z", RegexOptions.IgnoreCase))
                        throw new IOException("O Windows não informou um nome COM válido para a minitela.");
                    if (found != null)
                        throw new IOException("O Windows encontrou mais de uma minitela 0324:0324.");
                    found = name;
                    if (readInstance) instance = DeviceInstance(devices, ref item);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(devices); }
        }

        private static string DeviceInstance(IntPtr devices, ref InterfaceData item)
        {
            var info = new DeviceInfoData { Size = Marshal.SizeOf(typeof(DeviceInfoData)) };
            uint required;
            if (!SetupDiGetDeviceInterfaceDetail(devices, ref item, IntPtr.Zero, 0, out required, ref info))
            {
                int error = Marshal.GetLastWin32Error();
                if (error != ErrorInsufficientBuffer) throw new Win32Exception(error);
            }

            var instance = new StringBuilder(512);
            if (!SetupDiGetDeviceInstanceId(devices, ref info, instance, (uint)instance.Capacity, out required))
                throw new Win32Exception();
            return instance.ToString();
        }

        internal static SerialPort Open(string name)
        {
            var port = new SerialPort(name, 115200, Parity.None, 8, StopBits.One)
            {
                Handshake = Handshake.None,
                DtrEnable = false,
                RtsEnable = false,
                ReadTimeout = 120,
                WriteTimeout = 750
            };

            try
            {
                port.Open();
                return port;
            }
            catch (UnauthorizedAccessException error)
            {
                port.Dispose();
                throw new IOException("A porta " + name + " está ocupada ou sem acesso. "
                    + "Se o Positivo Minitela estiver aberto, feche-o e tente de novo.", error);
            }
            catch
            {
                port.Dispose();
                throw;
            }
        }

        private static ushort? UsbId(IntPtr devices, ref InterfaceData item, uint id)
        {
            byte[] bytes = ReadProperty(devices, ref item, id, 0x05, sizeof(ushort));
            if (bytes == null) return null;
            if (bytes.Length != sizeof(ushort))
                throw new IOException("O Windows retornou um identificador USB inválido.");
            return BitConverter.ToUInt16(bytes, 0);
        }

        private static byte[] ReadProperty(IntPtr devices, ref InterfaceData item, uint id,
            uint expectedType, int capacity)
        {
            var key = new PropertyKey { Format = SerialProperties, Id = id };
            var value = new byte[capacity];
            uint propertyType, written;
            if (!SetupDiGetDeviceInterfaceProperty(devices, ref item, ref key,
                    out propertyType, value, (uint)value.Length, out written, 0))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ErrorNotFound) return null;
                throw new Win32Exception(error);
            }
            if (propertyType != expectedType || written == 0 || written > value.Length)
                throw new IOException("O Windows retornou uma propriedade serial inválida.");
            Array.Resize(ref value, (int)written);
            return value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct InterfaceData
        {
            internal int Size;
            internal Guid Class;
            internal uint Flags;
            internal IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DeviceInfoData
        {
            internal int Size;
            internal Guid Class;
            internal uint DevInst;
            internal IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            internal Guid Format;
            internal uint Id;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid type, string enumerator,
            IntPtr parent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(IntPtr devices, IntPtr device,
            ref Guid type, uint index, ref InterfaceData data);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceProperty(IntPtr devices,
            ref InterfaceData data, ref PropertyKey key, out uint propertyType, [Out] byte[] value,
            uint size, out uint requiredSize, uint flags);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr devices, ref InterfaceData data,
            IntPtr detail, uint length, out uint required, ref DeviceInfoData info);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInstanceId(IntPtr devices, ref DeviceInfoData info,
            StringBuilder instance, uint length, out uint required);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr devices);
    }
}
