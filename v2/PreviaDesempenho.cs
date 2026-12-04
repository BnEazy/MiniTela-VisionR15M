using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace MiniTelaR15M.V2
{
    internal sealed partial class PreviaForm
    {
        private bool temaDesempenho;
        private DesempenhoWindows medidorDesempenho;
        private LeituraDesempenho leituraDesempenho;
        private readonly HistoricoCpu historicoCpu = new HistoricoCpu();
        private bool consultandoDesempenho;
        private int geracaoDesempenho;
        private long consultarDesempenhoDepois;

        private bool ExibeDesempenho()
        {
            return !testeWhatsApp && acessoFisico != null && temaDesempenho
                && paginaConfirmada == TemaFisico.PaginaDesempenho;
        }

        private async void AtualizarDesempenho()
        {
            long instante = relogio.ElapsedMilliseconds;
            if (!ExibeDesempenho() || consultandoDesempenho || instante < consultarDesempenhoDepois) return;
            consultandoDesempenho = true;
            consultarDesempenhoDepois = instante + 2000;
            int geracao = geracaoDesempenho;
            var medidor = medidorDesempenho;
            try
            {
                LeituraDesempenho leitura = await Task.Run(() =>
                {
                    if (medidor == null) medidor = new DesempenhoWindows();
                    return medidor.Amostrar();
                });
                if (!IsDisposed && geracao == geracaoDesempenho && ExibeDesempenho())
                {
                    medidorDesempenho = medidor;
                    leituraDesempenho = leitura;
                    historicoCpu.Registrar(instante, leitura.Cpu);
                }
            }
            catch (Exception)
            {
                if (geracao == geracaoDesempenho) consultarDesempenhoDepois = relogio.ElapsedMilliseconds + 5000;
            }
            finally { consultandoDesempenho = false; }
        }

        private void ReiniciarDesempenho()
        {
            geracaoDesempenho++;
            medidorDesempenho = null;
            leituraDesempenho = null;
            consultarDesempenhoDepois = 0;
            historicoCpu.Limpar();
        }

        private IEnumerable<KeyValuePair<TextTag, string>> TextosDoDesempenho()
        {
            if (!ExibeDesempenho()) yield break;
            var leitura = leituraDesempenho ?? new LeituraDesempenho();
            yield return MetricasDesempenho.Campo(TextTag.CpuUsage, leitura.Cpu);
            yield return MetricasDesempenho.Campo(TextTag.GpuUsage, leitura.Gpu);
            yield return MetricasDesempenho.Campo(TextTag.VramUsage, leitura.Vram);
            yield return MetricasDesempenho.Campo(TextTag.RamUsage, leitura.Ram);
            yield return MetricasDesempenho.Campo(TextTag.Fps, null, "0");
            yield return MetricasDesempenho.Campo(TextTag.CpuFrequency, leitura.FrequenciaGHz, "0.00 GHz");
        }

        private IEnumerable<KeyValuePair<Register, uint>> GraficoPendente(long agoraMs)
        {
            if (!ExibeDesempenho() || agoraMs < tentarValoresDepois)
                return Enumerable.Empty<KeyValuePair<Register, uint>>();
            return historicoCpu.Valores().Where(DeveEnviarValor);
        }
    }

    internal static class MetricasDesempenho
    {
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

        internal static KeyValuePair<TextTag, string> Campo(TextTag tag, double? valor, string formato = "0'%'")
        {
            return new KeyValuePair<TextTag, string>(tag, valor.HasValue ? valor.Value.ToString(formato, Cultura) : "--");
        }
    }

    internal sealed class HistoricoCpu
    {
        private readonly uint[] niveis = new uint[12];
        private long bloco = -1;
        private double soma;
        private int amostras;

        internal void Registrar(long milissegundos, double? percentual)
        {
            long atual = milissegundos / 5000;
            if (atual != bloco)
            {
                int deslocamento = (int)Math.Min(niveis.Length, atual - bloco);
                Array.Copy(niveis, deslocamento, niveis, 0, niveis.Length - deslocamento);
                Array.Clear(niveis, niveis.Length - deslocamento, deslocamento);
                bloco = atual;
                soma = 0;
                amostras = 0;
            }
            if (!percentual.HasValue) return;
            soma += percentual.Value;
            amostras++;
            niveis[niveis.Length - 1] = (uint)Math.Round(soma / (amostras * 10d), MidpointRounding.AwayFromZero);
        }

        internal IEnumerable<KeyValuePair<Register, uint>> Valores()
        {
            for (int i = 0; i < niveis.Length; i++)
                yield return new KeyValuePair<Register, uint>((Register)((int)Register.CpuHistory1 + i), niveis[i]);
        }

        internal void Limpar()
        {
            Array.Clear(niveis, 0, niveis.Length);
            bloco = -1;
            soma = 0;
            amostras = 0;
        }
    }
}
