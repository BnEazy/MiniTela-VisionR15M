using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace MiniTelaR15M.V2
{
    internal static class EnviarTemaFoto
    {
        private const uint AreaTexturas = 0x08100000;
        private const string IdTemaDeFabrica = "9A9B5C784191FCF809E1F4CAF5217258";
        private const string IdZerado = "00000000000000000000000000000000";
        private static readonly byte[] Vazio = new byte[0];

        internal static string Aplicar(byte[] tema, uint assinatura, TemaPainel paleta,
            Action iniciou, IProgress<int> progresso, Action preservarTemaDeFabrica = null)
        {
            TemaFoto.ValidarAcf(tema);
            lock (WindowsSerial.OperationLock)
            {
                if (WindowsPageKey.OfficialAppIsRunning())
                    throw new IOException("Feche o Positivo Minitela antes de enviar.");
                byte[] md5;
                using (var hash = MD5.Create()) md5 = hash.ComputeHash(tema);
                byte[] anterior;
                bool finalizado;
                string instancia = null;
                string nome = preservarTemaDeFabrica == null ? Porta() : WindowsSerial.FindPort(out instancia);
                if (nome == null) throw new IOException("O Windows não encontrou a minitela.");
                Action consumirRestauracao = RestauracaoTexture6.PrepararUso(instancia);
                using (var porta = WindowsSerial.Open(nome))
                    finalizado = Transferir(porta.BaseStream, tema, md5, assinatura, iniciou, progresso, out anterior,
                        preservarTemaDeFabrica, consumirRestauracao);
                uint paginaInicial = preservarTemaDeFabrica == null ? TemaFisico.PaginaFoto : 1u;
                return ConfirmarDepois(md5, anterior, assinatura, finalizado, paleta, paginaInicial);
            }
        }

        internal static bool Transferir(Stream porta, byte[] tema, byte[] md5, uint assinatura,
            Action iniciou, IProgress<int> progresso, out byte[] anterior, Action preservarTemaDeFabrica = null,
            Action consumirRestauracao = null)
        {
            var link = new Conexao(porta);
            uint bloco = Ahmi.ReadUInt32(link.Trocar(0x80, Vazio, 0xC0), 6);
            if (bloco == 0 || bloco > 32767) throw new IOException("A minitela informou um tamanho de bloco inválido.");

            byte modo;
            anterior = Estado(link, out modo);
            string id = Hex(anterior);
            bool temTexture6Restaurado = preservarTemaDeFabrica != null && id == IdZerado && consumirRestauracao != null;
            if (preservarTemaDeFabrica != null && (id == IdTemaDeFabrica || temTexture6Restaurado))
            {
                preservarTemaDeFabrica();
                if (temTexture6Restaurado) consumirRestauracao();
            }
            else
            {
                var cliente = new AhmiClient(porta);
                if (cliente.Read(Register.PerformanceVersion) != TemaFisico.VersaoDesempenho)
                    throw new IOException("A minitela precisa ter a revisão de fábrica Texture6 ou um tema Adaptativo compatível.");
                TemaFisico.PaginaLogica(cliente.Read(Register.Page));
                if (JaExibeFoto(cliente, assinatura)) return true;
            }

            if (modo == 0x20)
            {
                link.Enviar(0x71, new byte[] { 0x10 });
                link.Aceitar(0xB1, 6, 5000);
            }
            var pedido = new byte[24];
            GravarNumero(pedido, 0, AreaTexturas);
            GravarNumero(pedido, 4, (uint)tema.Length);
            Buffer.BlockCopy(md5, 0, pedido, 8, md5.Length);
            iniciou();
            link.Enviar(0x81, pedido);
            uint tamanho = Ahmi.ReadUInt32(link.Aceitar(0xC1, 10, 62000), 6);
            if (tamanho == 0 || tamanho > 32761) throw new IOException("A minitela recusou o tamanho do bloco.");

            int relatarApos = 0;
            for (int posicao = 0; posicao < tema.Length; )
            {
                int quantidade = Math.Min((int)tamanho, tema.Length - posicao);
                var pacote = new byte[quantidade + 4];
                GravarNumero(pacote, 0, (uint)posicao);
                Buffer.BlockCopy(tema, posicao, pacote, 4, quantidade);
                link.Enviar(0x82, pacote);
                link.Aceitar(0xC2, 6, 60000);
                posicao += quantidade;
                int percentagem = (int)(100L * posicao / tema.Length);
                if (progresso != null && (percentagem >= relatarApos || posicao == tema.Length))
                {
                    progresso.Report(percentagem);
                    relatarApos = percentagem + 5;
                }
            }

            link.Enviar(0x8F, Vazio);
            try { link.Aceitar(0xCF, 6, 6500); return true; }
            catch (TimeoutException) { return false; }
        }

        internal static bool JaExibeFoto(AhmiClient cliente, uint assinatura)
        {
            try { return cliente.Read(Register.PhotoVersion) == assinatura; }
            catch (TimeoutException) { return false; }
        }

        private static string ConfirmarDepois(byte[] md5, byte[] anterior, uint assinatura, bool finalizado,
            TemaPainel paleta, uint paginaInicial)
        {
            Exception ultimo = null;
            var prazo = Stopwatch.StartNew();
            byte[] mascara = anterior.Zip(md5, (antigo, novo) => (byte)(antigo & novo)).ToArray();
            while (prazo.Elapsed.TotalSeconds < 45)
            {
                try
                {
                    using (var porta = WindowsSerial.Open(Porta()))
                    {
                        var link = new Conexao(porta.BaseStream);
                        byte modo;
                        byte[] id = Estado(link, out modo);
                        var cliente = new AhmiClient(porta.BaseStream);
                        bool possuiFoto = JaExibeFoto(cliente, assinatura);
                        // A assinatura individual também distingue um tema novo quando o ID mascarado é compartilhado.
                        if (!possuiFoto || (!id.SequenceEqual(md5) && !id.SequenceEqual(mascara)
                            && !(finalizado && id.SequenceEqual(anterior))))
                            throw new IOException("A minitela ainda não confirmou a foto enviada.");
                        if (cliente.Read(Register.PerformanceVersion) != TemaFisico.VersaoDesempenho)
                            throw new IOException("A minitela ainda não confirmou o tema.");
                        uint atual = cliente.Read(Register.Page);
                        TemaFisico.PaginaLogica(atual);
                        uint pagina = TemaFisico.PaginaEquivalente(paginaInicial, paleta);
                        if (atual != pagina) cliente.WriteAndConfirm(Register.Page, pagina);
                        return Hex(id);
                    }
                }
                catch (IOException erro) { ultimo = erro; }
                catch (TimeoutException erro) { ultimo = erro; }
                Thread.Sleep(750);
            }
            throw new IOException("Não foi possível confirmar a foto após a atualização.", ultimo);
        }

        private static string Hex(byte[] bytes) { return BitConverter.ToString(bytes).Replace("-", ""); }

        private static string Porta()
        {
            string porta = WindowsSerial.FindPort();
            if (porta == null) throw new IOException("O Windows não encontrou a minitela.");
            return porta;
        }

        private static byte[] Estado(Conexao link, out byte modo)
        {
            byte[] resposta = link.Trocar(0x85, Vazio, 0xC5);
            Ahmi.ValidateTextureStatus(resposta);
            modo = resposta[6];
            return resposta.Skip(7).Take(16).ToArray();
        }

        private static void GravarNumero(byte[] pacote, int offset, uint valor)
        {
            for (int i = 0; i < 4; i++) pacote[offset + i] = (byte)(valor >> (24 - 8 * i));
        }

        private sealed class Conexao
        {
            private readonly Stream porta;
            private readonly FrameReader quadros = new FrameReader(26);
            private readonly byte[] buffer = new byte[256];

            internal Conexao(Stream porta) { this.porta = porta; }

            internal void Enviar(ushort comando, byte[] dados)
            {
                int tamanho = dados.Length + 2;
                var quadro = new byte[tamanho + 8];
                quadro[0] = 0x41;
                quadro[1] = 0x48;
                quadro[2] = (byte)(tamanho >> 8);
                quadro[3] = (byte)tamanho;
                quadro[4] = (byte)(comando >> 8);
                quadro[5] = (byte)comando;
                Buffer.BlockCopy(dados, 0, quadro, 6, dados.Length);
                quadro[quadro.Length - 2] = 0x4D;
                quadro[quadro.Length - 1] = 0x49;
                porta.Write(quadro, 0, quadro.Length);
            }

            internal byte[] Trocar(ushort pedido, byte[] dados, ushort resposta)
            {
                Enviar(pedido, dados);
                return Receber(resposta, 2800);
            }

            internal byte[] Aceitar(ushort comando, int offsetCodigo, int limite)
            {
                var prazo = Stopwatch.StartNew();
                while (prazo.ElapsedMilliseconds < limite)
                {
                    byte[] resposta = Receber(comando, limite - (int)prazo.ElapsedMilliseconds);
                    if (resposta.Length < offsetCodigo + 8) throw new IOException("Resposta da minitela incompleta.");
                    uint codigo = Ahmi.ReadUInt32(resposta, offsetCodigo);
                    if (codigo == 0) return resposta;
                    if (codigo != uint.MaxValue) throw new IOException("A minitela recusou a atualização.");
                }
                throw new TimeoutException("A minitela levou tempo demais para responder.");
            }

            private byte[] Receber(ushort comando, int limite)
            {
                var prazo = Stopwatch.StartNew();
                while (prazo.ElapsedMilliseconds < limite)
                {
                    byte[] quadro;
                    while ((quadro = quadros.Next()) != null)
                        if ((quadro[4] << 8 | quadro[5]) == comando) return quadro;
                    try
                    {
                        int tamanho = porta.Read(buffer, 0, buffer.Length);
                        if (tamanho == 0) break;
                        quadros.Append(buffer, tamanho);
                    }
                    catch (TimeoutException) { }
                }
                throw new TimeoutException("A minitela não respondeu à operação 0x" + comando.ToString("X4") + ".");
            }
        }
    }
}
