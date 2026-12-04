using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace MiniTelaR15M
{
    internal static class FotoPainel
    {
        internal const int Lado = 240;
        internal const string Filtro = "Imagens|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff";

        internal static Bitmap Abrir(string caminho)
        {
            using (Image origem = Image.FromFile(caminho))
            {
                const int propriedadeOrientacao = 0x112;
                if (origem.PropertyIdList.Contains(propriedadeOrientacao))
                {
                    byte[] valor = origem.GetPropertyItem(propriedadeOrientacao).Value;
                    if (valor.Length > 0 && valor[0] >= 2 && valor[0] <= 8)
                    {
                        var orientacoes = new[] { RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone,
                            RotateFlipType.Rotate180FlipX, RotateFlipType.Rotate90FlipX, RotateFlipType.Rotate90FlipNone,
                            RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone };
                        origem.RotateFlip(orientacoes[valor[0] - 2]);
                    }
                }
                return Recortar(origem);
            }
        }

        internal static Bitmap Recortar(Image origem)
        {
            int lado = Math.Min(origem.Width, origem.Height);
            var alvo = new Bitmap(Lado, Lado, PixelFormat.Format24bppRgb);
            try
            {
                using (Graphics tela = Graphics.FromImage(alvo))
                using (var atributos = new ImageAttributes())
                {
                    tela.Clear(Color.Black);
                    tela.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    tela.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    atributos.SetWrapMode(WrapMode.TileFlipXY);
                    var destino = new Rectangle(0, 0, Lado, Lado);
                    tela.DrawImage(origem, destino, (origem.Width - lado) / 2, (origem.Height - lado) / 2,
                        lado, lado, GraphicsUnit.Pixel, atributos);
                }
                return alvo;
            }
            catch { alvo.Dispose(); throw; }
        }

        internal static byte[] Png(Image imagem)
        {
            using (var bytes = new MemoryStream())
            {
                imagem.Save(bytes, ImageFormat.Png);
                return bytes.ToArray();
            }
        }
    }
}
