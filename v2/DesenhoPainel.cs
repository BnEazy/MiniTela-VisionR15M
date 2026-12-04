using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MiniTelaR15M.V2
{
    internal static class DesenhoPainel
    {
        private sealed class Paleta
        {
            internal readonly Color Fundo;
            internal readonly Color Cartao;
            internal readonly Color Texto;
            internal readonly Color Secundaria;
            internal readonly Color Grade;
            internal readonly Color[] Destaques;

            internal Paleta(int fundo, int cartao, int texto, int secundaria, int grade, params int[] destaques)
            {
                Fundo = Rgb(fundo);
                Cartao = Rgb(cartao);
                Texto = Rgb(texto);
                Secundaria = Rgb(secundaria);
                Grade = Rgb(grade);
                Destaques = Array.ConvertAll(destaques, Rgb);
            }

            private static Color Rgb(int cor)
            {
                return Color.FromArgb(cor >> 16, (cor >> 8) & 255, cor & 255);
            }
        }

        private static readonly Paleta Escura = new Paleta(0x111725, 0x242D3F, 0xF3F6FC, 0xB3C0D7, 0x40516F,
            0x6CEBC0, 0x7ABFFF, 0xFFC18D);
        private static readonly Paleta Clara = new Paleta(0xE9EFF8, 0xFFFFFF, 0x111A2A, 0x4A5B74, 0xCDD9EC,
            0x08734E, 0x095FB7, 0x97510E);

        internal static void Pintar(Graphics g, SessaoSimulada sessao, double segundos)
        {
            bool temCena = sessao.TemCena;
            Paleta paleta = temCena && sessao.Numero(ContratoCena.Tema) == (int)TemaPainel.Claro ? Clara : Escura;
            g.SmoothingMode = SmoothingMode.None;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var fundo = new SolidBrush(paleta.Fundo))
                g.FillRectangle(fundo, 0, 0, ContratoCena.Lado, ContratoCena.Lado);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (!temCena)
            {
                Escrever(g, "Simulação desconectada", 13, FontStyle.Regular, paleta.Texto, 16, 104, 208, 28);
                return;
            }

            Color acento = paleta.Destaques[sessao.Numero(ContratoCena.Cor)];
            Escrever(g, sessao.Texto(ContratoCena.Hora), 13, FontStyle.Bold, paleta.Texto, 16, 6, 52, 17);
            Escrever(g, sessao.Texto(ContratoCena.Bateria), 13, FontStyle.Regular, paleta.Texto, 174, 6, 50, 17,
                StringAlignment.Far);
            Escrever(g, sessao.Texto(ContratoCena.Titulo), 22, FontStyle.Bold, paleta.Texto, 16, 25, 208, 28);
            if (sessao.Numero(ContratoCena.Categoria) == (int)TipoCena.Relogio)
                Relogio(g, sessao, paleta, acento);
            else
                Desempenho(g, sessao, paleta, acento, segundos);
        }

        private static void Relogio(Graphics g, SessaoSimulada sessao, Paleta paleta, Color acento)
        {
            using (var cartao = new SolidBrush(paleta.Cartao))
                g.FillRectangle(cartao, 16, 62, 208, 157);

            Escrever(g, sessao.Texto(ContratoCena.Hora), 57, FontStyle.Bold, acento,
                24, 71, 192, 67, StringAlignment.Center);
            Escrever(g, sessao.Texto(ContratoCena.Dia), 16, FontStyle.Bold, paleta.Texto,
                26, 145, 188, 22, StringAlignment.Center);
            Escrever(g, sessao.Texto(ContratoCena.Data), 16, FontStyle.Regular, paleta.Secundaria,
                26, 168, 188, 24, StringAlignment.Center);

            int segundos = sessao.Numero(ContratoCena.Segundos);
            using (var baseBarra = new SolidBrush(paleta.Grade))
            using (var progresso = new SolidBrush(acento))
            {
                g.FillRectangle(baseBarra, 32, 203, 176, 4);
                g.FillRectangle(progresso, 32, 203, 176f * (segundos + 1) / 60f, 4);
            }
        }

        private static void Desempenho(Graphics g, SessaoSimulada sessao, Paleta paleta, Color acento,
            double segundos)
        {
            using (var pincel = new SolidBrush(paleta.Cartao))
            {
                g.FillRectangle(pincel, 16, 56, 208, 67);
                g.FillRectangle(pincel, 16, 136, 208, 88);
            }
            Escrever(g, "AMOSTRA", 10, FontStyle.Bold, paleta.Secundaria, 26, 63, 98, 14);
            Escrever(g, sessao.Numero(ContratoCena.Valor).ToString() + "%", 32, FontStyle.Bold, acento,
                26, 77, 102, 39);
            Escrever(g, "HISTÓRICO", 10, FontStyle.Bold, paleta.Secundaria, 26, 145, 126, 14);
            Grafico(g, sessao, acento, paleta.Grade);

            float deslocamento = sessao.Numero(ContratoCena.Animacao) == 1
                ? (float)(Math.Sin(segundos * Math.PI * 2 / 1.6) * 4) : 0;
            float x = 134 + sessao.Numero(ContratoCena.Posicao);
            Icone(g, sessao.Numero(ContratoCena.Icone), acento, x, 91 + deslocamento);
        }

        private static void Escrever(Graphics g, string texto, float tamanho, FontStyle estilo, Color cor,
            float x, float y, float largura, float altura, StringAlignment alinhamento = StringAlignment.Near)
        {
            using (var fonte = new Font("Segoe UI", tamanho, estilo, GraphicsUnit.Pixel))
            using (var pincel = new SolidBrush(cor))
            using (var formato = new StringFormat { Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap, Alignment = alinhamento, LineAlignment = StringAlignment.Center })
                g.DrawString(texto, fonte, pincel, new RectangleF(x, y, largura, altura), formato);
        }

        private static void Grafico(Graphics g, SessaoSimulada sessao, Color acento, Color corDaGrade)
        {
            var pontos = new PointF[ContratoCena.QuantidadeAmostras];
            for (int i = 0; i < pontos.Length; i++)
            {
                int valor = sessao.Numero(ContratoCena.Amostras[i]);
                pontos[i] = new PointF(26 + i * 184.0f / (pontos.Length - 1), 212 - valor * 0.43f);
            }
            using (var grade = new Pen(corDaGrade))
            using (var linha = new Pen(acento, 2.4f) { LineJoin = LineJoin.Round })
            using (var marca = new SolidBrush(acento))
            {
                g.DrawLine(grade, 26, 190, 210, 190);
                g.DrawLine(grade, 26, 212, 210, 212);
                g.DrawLines(linha, pontos);
                PointF ultimo = pontos[pontos.Length - 1];
                g.FillEllipse(marca, ultimo.X - 3, ultimo.Y - 3, 6, 6);
            }
        }

        private static void Icone(Graphics g, int icone, Color acento, float x, float y)
        {
            using (var fundo = new SolidBrush(Color.FromArgb(55, acento)))
            using (var cor = new SolidBrush(acento))
            using (var linha = new Pen(acento, 1.7f))
            {
                g.FillEllipse(fundo, x - 2, y - 14, 28, 28);
                switch (icone)
                {
                    case 1:
                        g.FillPolygon(cor, new[] { new PointF(x + 9, y - 7),
                            new PointF(x + 9, y + 7), new PointF(x + 19, y) });
                        break;
                    case 2:
                        g.DrawEllipse(linha, x + 5, y - 7, 14, 14);
                        g.DrawLine(linha, x + 12, y, x + 12, y - 4);
                        g.DrawLine(linha, x + 12, y, x + 16, y + 2);
                        break;
                    default:
                        g.DrawLines(linha, new[] { new PointF(x + 4, y + 1), new PointF(x + 8, y + 1),
                            new PointF(x + 11, y - 5), new PointF(x + 15, y + 5),
                            new PointF(x + 18, y - 1), new PointF(x + 21, y - 1) });
                        break;
                }
            }
        }
    }
}
