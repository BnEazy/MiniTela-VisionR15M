using System;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;

namespace MiniTelaR15M
{
    internal sealed class LeituraDesempenho
    {
        internal double? Cpu;
        internal double? FrequenciaGHz;
        internal double? Gpu;
        internal double? Vram;
        internal double? Ram;
    }

    internal sealed class DesempenhoWindows
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out ulong ocioso, out ulong kernel, out ulong usuario);

        [StructLayout(LayoutKind.Sequential)]
        private struct EstadoMemoria
        {
            internal uint Tamanho;
            internal uint Uso;
            internal ulong TotalFisica, DisponivelFisica, TotalPaginacao, DisponivelPaginacao;
            internal ulong TotalVirtual, DisponivelVirtual, DisponivelVirtualEstendida;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref EstadoMemoria memoria);

        private ulong? ociosoAnterior;
        private ulong totalAnterior;
        private readonly ulong capacidadeDedicada;

        internal DesempenhoWindows()
        {
            ulong[] capacidades = Ler(
                "SELECT AdapterRAM FROM Win32_VideoController",
                item => Numero(item, "AdapterRAM")).Where(bytes => bytes > 0).ToArray();
            if (capacidades.Length == 1) capacidadeDedicada = capacidades[0];
        }

        internal LeituraDesempenho Amostrar()
        {
            var leitura = new LeituraDesempenho { Cpu = LerCpu() };
            var memoria = new EstadoMemoria { Tamanho = (uint)Marshal.SizeOf(typeof(EstadoMemoria)) };
            if (GlobalMemoryStatusEx(ref memoria)) leitura.Ram = memoria.Uso;

            ulong frequenciaMHz = Ler(
                "SELECT ProcessorFrequency FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'",
                item => Numero(item, "ProcessorFrequency")).FirstOrDefault();
            if (frequenciaMHz > 0) leitura.FrequenciaGHz = frequenciaMHz / 1000d;

            var adaptador = Ler(
                "SELECT Name,DedicatedUsage,SharedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory",
                item => new { Nome = (string)item["Name"], Dedicada = Numero(item, "DedicatedUsage"),
                    Compartilhada = Numero(item, "SharedUsage") })
                .Where(item => !String.IsNullOrEmpty(item.Nome))
                .OrderByDescending(item => item.Dedicada + item.Compartilhada)
                .FirstOrDefault();

            var motores = Ler(
                "SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine",
                item => new { Nome = (string)item["Name"], Uso = Numero(item, "UtilizationPercentage") })
                .Where(item => item.Nome != null && item.Nome.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(item => new { Motor = item.Nome.Substring(item.Nome.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase) + 1), item.Uso })
                .Where(item => adaptador == null || item.Motor.StartsWith(adaptador.Nome + "_eng_", StringComparison.OrdinalIgnoreCase))
                .GroupBy(item => item.Motor, StringComparer.OrdinalIgnoreCase)
                .Select(grupo => grupo.Sum(item => (double)item.Uso)).ToArray();
            if (motores.Length > 0) leitura.Gpu = Percentual(motores.Max());
            if (adaptador != null && capacidadeDedicada > 0)
                leitura.Vram = Percentual(100d * adaptador.Dedicada / capacidadeDedicada);
            return leitura;
        }

        private double? LerCpu()
        {
            ulong ocioso, kernel, usuario;
            if (!GetSystemTimes(out ocioso, out kernel, out usuario)) return null;

            ulong total = kernel + usuario;
            double? uso = null;
            if (ociosoAnterior.HasValue && ocioso >= ociosoAnterior.Value && total > totalAnterior)
                uso = Percentual(100d * (1d - (ocioso - ociosoAnterior.Value) / (double)(total - totalAnterior)));
            ociosoAnterior = ocioso;
            totalAnterior = total;
            return uso;
        }

        private static double Percentual(double valor)
        {
            return Math.Min(100, Math.Max(0, valor));
        }

        private static ulong Numero(ManagementBaseObject item, string nome)
        {
            return Convert.ToUInt64(item[nome], CultureInfo.InvariantCulture);
        }

        private static T[] Ler<T>(string consulta, Func<ManagementBaseObject, T> extrair)
        {
            try
            {
                var opcoes = new EnumerationOptions { Rewindable = false, Timeout = TimeSpan.FromSeconds(2) };
                using (var busca = new ManagementObjectSearcher(new ManagementScope(@"root\cimv2"),
                    new ObjectQuery(consulta), opcoes))
                using (var resultado = busca.Get())
                    return resultado.Cast<ManagementObject>().Select(item =>
                    {
                        using (item) return extrair(item);
                    }).ToArray();
            }
            catch (ManagementException) { return new T[0]; }
            catch (COMException) { return new T[0]; }
            catch (UnauthorizedAccessException) { return new T[0]; }
        }
    }
}
