using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace MiniTelaR15M.V2
{
    internal sealed class ResultadoTemaFisico
    {
        internal readonly uint Anterior;
        internal readonly uint Atual;
        internal readonly int TextosConfirmados;
        internal readonly int ValoresConfirmados;
        internal readonly bool TemaMusica;
        internal readonly bool TemaClimaSemanal;
        internal readonly bool TemaDesempenho;

        internal ResultadoTemaFisico(uint anterior, uint atual, int textosConfirmados = 0,
            int valoresConfirmados = 0, bool temaMusica = false, bool temaClimaSemanal = false, bool temaDesempenho = false)
        {
            Anterior = anterior;
            Atual = atual;
            TextosConfirmados = textosConfirmados;
            ValoresConfirmados = valoresConfirmados;
            TemaMusica = temaMusica;
            TemaClimaSemanal = temaClimaSemanal;
            TemaDesempenho = temaDesempenho;
        }
    }

    internal static class TemaFisico
    {
        // Identificadores registrados na instalação autorizada e no arquivo ACF correspondente.
        private const string Md5Adaptativo = "A512C166A40C466E57526A69FF0BCDBF";
        private const string EstadoAdaptativo = "000040600000442800006040A1014000";
        private const string Md5AdaptativoMensagens = "19AB4CF5E044742821AECFBCF906F47D";
        private const string EstadoAdaptativoMensagens = "000040600000442800004000A1004000";
        internal const string Md5AdaptativoMusica = "BF1E795E896B1E0BC2D77797E2247A65";
        internal const string EstadoAdaptativoMusica = "000040400000040800004000A0004000";
        internal const string Md5MusicaSuave = "87E8633EB79B7A7ADCAF96AE3D3A9D50";
        internal const string EstadoMusicaSuave = "00004000000000080000000020000000";
        internal const uint PaginasPorTema = 7;
        internal const string Md5ClimaSemanal = "378A72D7CD1BF24A4ACAFC215BD641D2";
        internal const string EstadoClimaSemanal = "00004000000000080000000000000000";
        internal const string Md5ClimaAcentos = "9D9313F380DDADEED991EDE1233EBEAE";
        internal const string EstadoClimaAcentos = "00000000000000080000000000000000";
        internal const uint PaginaMusica = 3;
        internal const uint PaginaClima = 4;
        internal const uint PaginaDesempenho = 7;
        internal const uint PaginaFoto = 5;
        internal const uint PaginaNotas = 6;
        internal const string Md5Desempenho = "B7804F216670DEA82003C361314CEC95";
        internal const uint VersaoDesempenho = 0x4D540007;

        private static bool ConfirmarVersaoDesempenho(AhmiClient cliente)
        {
            try { return cliente.Read(Register.PerformanceVersion) == VersaoDesempenho; }
            catch (TimeoutException) { return false; }
        }

        internal static uint PaginaLogica(uint pagina)
        {
            if (pagina < 1 || pagina > PaginasPorTema * 2)
                throw new InvalidDataException("A página atual está fora do tema Adaptativo.");
            return (pagina - 1) % PaginasPorTema + 1;
        }

        internal static uint PaginaEquivalente(uint atual, TemaPainel tema, int avancos = 0)
        {
            if (avancos < 0 || avancos >= PaginasPorTema)
                throw new ArgumentOutOfRangeException("avancos");
            uint paginaLogica = (PaginaLogica(atual) - 1 + (uint)avancos) % PaginasPorTema + 1;
            return tema == TemaPainel.Escuro ? paginaLogica + PaginasPorTema : paginaLogica;
        }

        internal static ResultadoTemaFisico Sincronizar(TemaPainel tema, CancellationToken cancelar, int avancos = 0,
            uint? paginaSalva = null, KeyValuePair<TextTag, string>[] textos = null,
            KeyValuePair<Register, uint>[] valores = null)
        {
            lock (WindowsSerial.OperationLock)
            {
                cancelar.ThrowIfCancellationRequested();
                string nome = WindowsSerial.FindPort();
                if (nome == null) throw new IOException("A minitela não está disponível.");
                using (var serial = WindowsSerial.Open(nome))
                    return Sincronizar(new AhmiClient(serial.BaseStream), tema, cancelar, avancos, paginaSalva, textos, valores);
            }
        }

        internal static ResultadoTemaFisico Sincronizar(AhmiClient cliente, TemaPainel tema, CancellationToken cancelar, int avancos = 0,
            uint? paginaSalva = null, KeyValuePair<TextTag, string>[] textos = null,
            KeyValuePair<Register, uint>[] valores = null)
        {
            cancelar.ThrowIfCancellationRequested();
            string id = cliente.ReadTextureIdentifier();
            bool desempenho = id == Md5Desempenho || (id == "00000000000000000000000000000000"
                && ConfirmarVersaoDesempenho(cliente));
            if (!desempenho && id == PreferenciasResidentes.CarregarIdTemaFoto())
                desempenho = ConfirmarVersaoDesempenho(cliente);
            bool climaSemanal = desempenho || id == Md5ClimaSemanal || id == EstadoClimaSemanal
                || id == Md5ClimaAcentos || id == EstadoClimaAcentos;
            bool temaMusica = climaSemanal || id == EstadoAdaptativoMusica || id == Md5AdaptativoMusica
                || id == EstadoMusicaSuave || id == Md5MusicaSuave;
            if (!temaMusica && id != EstadoAdaptativo && id != Md5Adaptativo
                && id != EstadoAdaptativoMensagens && id != Md5AdaptativoMensagens)
                throw new InvalidDataException("O tema Adaptativo instalado não pôde ser reconhecido.");

            cancelar.ThrowIfCancellationRequested();
            uint anterior = cliente.Read(Register.Page);
            uint nova = PaginaEquivalente(paginaSalva ?? anterior, tema, avancos);
            if (!desempenho && id == EstadoClimaAcentos && PaginaLogica(nova) == PaginaDesempenho)
                desempenho = ConfirmarVersaoDesempenho(cliente);
            if (nova != anterior)
            {
                cancelar.ThrowIfCancellationRequested();
                cliente.WriteAndConfirm(Register.Page, nova);
            }
            int confirmados = 0;
            if (textos != null)
            {
                foreach (var texto in textos)
                {
                    if (!temaMusica && texto.Key == TextTag.MediaArtist) break;
                    if (!climaSemanal && texto.Key >= TextTag.WeatherDay3 && texto.Key <= TextTag.WeatherLabel6)
                        break;
                    if (!desempenho && texto.Key >= TextTag.CpuUsage && texto.Key <= TextTag.CpuFrequency)
                        break;
                    cancelar.ThrowIfCancellationRequested();
                    try { cliente.WriteText(texto.Key, texto.Value); }
                    catch (TimeoutException) { break; }
                    catch (IOException) { break; }
                    confirmados++;
                }
            }
            int valoresConfirmados = 0;
            if (temaMusica && valores != null)
            {
                foreach (var valor in valores)
                {
                    if (!climaSemanal && valor.Key >= Register.WeatherIcon1 && valor.Key <= Register.WeatherIcon6)
                        break;
                    if (!desempenho && valor.Key >= Register.CpuHistory1 && valor.Key <= Register.CpuHistory12)
                        break;
                    cancelar.ThrowIfCancellationRequested();
                    try { cliente.WriteAndConfirm(valor.Key, valor.Value); }
                    catch (TimeoutException) { break; }
                    catch (IOException) { break; }
                    valoresConfirmados++;
                }
            }
            return new ResultadoTemaFisico(anterior, nova, confirmados, valoresConfirmados, temaMusica, climaSemanal, desempenho);
        }
    }
}
