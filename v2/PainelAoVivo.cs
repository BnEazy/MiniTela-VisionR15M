using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal sealed class PainelAoVivo : Control
    {
        private readonly ModeloPrevia modelo = new ModeloPrevia();
        private readonly Dictionary<TextTag, string> textos;
        private readonly Dictionary<Register, uint> numeros;
        private readonly Stopwatch relogio;
        private uint? pagina;
        private Bitmap foto;

        internal PainelAoVivo(Dictionary<TextTag, string> textos, Dictionary<Register, uint> numeros, Stopwatch relogio)
        {
            this.textos = textos;
            this.numeros = numeros;
            this.relogio = relogio;
            Name = "tela";
            AccessibleName = "Prévia da minitela";
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Margin = Padding.Empty;
            foto = FotoNaPrevia.Carregar();
        }

        internal string Exibir(uint? paginaConfirmada)
        {
            pagina = paginaConfirmada;
            string nome = pagina.HasValue ? modelo.Nome(pagina.Value) : "";
            AccessibleDescription = pagina.HasValue ? nome : "Aguardando conexão";
            Invalidate();
            return nome;
        }

        internal bool Animando
        {
            get
            {
                uint valor;
                return pagina.HasValue && TemaFisico.PaginaLogica(pagina.Value) == TemaFisico.PaginaMusica
                    && numeros.TryGetValue(Register.MediaPlaying, out valor) && valor != 0;
            }
        }

        internal void TrocarFoto(byte[] png)
        {
            Bitmap nova;
            using (var bytes = new MemoryStream(png))
            using (var origem = Image.FromStream(bytes)) nova = new Bitmap(origem);
            if (foto != null) foto.Dispose();
            foto = nova;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int lado = Math.Min(400, Math.Min(ClientSize.Width, ClientSize.Height) - 28);
            if (lado < 1) return;
            var alvo = new Rectangle((ClientSize.Width - lado) / 2, (ClientSize.Height - lado) / 2, lado, lado);
            using (var fundo = new SolidBrush(Color.FromArgb(17, 23, 37)))
                e.Graphics.FillRectangle(fundo, alvo);
            bool paginaFoto = pagina.HasValue && TemaFisico.PaginaLogica(pagina.Value) == TemaFisico.PaginaFoto;
            if (!pagina.HasValue || (paginaFoto && foto == null))
            {
                string mensagem = pagina.HasValue ? "Prévia da foto indisponível" : "Aguardando conexão";
                TextRenderer.DrawText(e.Graphics, mensagem, Font, alvo, Color.FromArgb(179, 192, 215),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }

            var estado = e.Graphics.Save();
            e.Graphics.TranslateTransform(alvo.X, alvo.Y);
            e.Graphics.ScaleTransform(lado / 240f, lado / 240f);
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (paginaFoto) e.Graphics.DrawImage(foto, 0, 0, 240, 240);
            else modelo.Desenhar(e.Graphics, pagina.Value, textos, numeros, relogio.ElapsedMilliseconds);
            e.Graphics.Restore(estado);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (foto != null) foto.Dispose();
                modelo.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class ModeloPrevia : IDisposable
    {
        private readonly ZipArchive projeto;
        private readonly Dictionary<string, object>[] paginas;
        private readonly Dictionary<string, int> tags;
        private readonly Dictionary<string, Bitmap> imagens = new Dictionary<string, Bitmap>(StringComparer.Ordinal);

        internal ModeloPrevia()
        {
            projeto = new ZipArchive(typeof(TemaFoto).Assembly.GetManifestResourceStream("MiniTelaR15M.V2.TemaFoto.zip"),
                ZipArchiveMode.Read);
            using (var leitor = new StreamReader(projeto.GetEntry("data.json").Open()))
            {
                var json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024, RecursionLimit = 100 };
                var raiz = (Dictionary<string, object>)json.DeserializeObject(leitor.ReadToEnd());
                paginas = Objetos(raiz, "pageList").Take(14).ToArray();
                tags = Objetos(raiz, "tagList").GroupBy(tag => (string)tag["name"])
                    .ToDictionary(grupo => grupo.Key, grupo => Convert.ToInt32(grupo.First()["indexOfRegister"]));
            }
        }

        private static IEnumerable<Dictionary<string, object>> Objetos(Dictionary<string, object> pai, string nome)
        {
            return ((object[])pai[nome]).Cast<Dictionary<string, object>>();
        }

        internal string Nome(uint pagina) { return (string)paginas[pagina - 1]["name"]; }

        internal void Desenhar(Graphics tela, uint pagina, Dictionary<TextTag, string> textos,
            Dictionary<Register, uint> numeros, long ms)
        {
            var atual = paginas[pagina - 1];
            PintarImagem(tela, (string)atual["backgroundImage"], new RectangleF(0, 0, 240, 240));
            foreach (var canvas in Objetos(atual, "canvasList"))
            foreach (var camada in Objetos(canvas, "subCanvasList"))
            foreach (var widget in Objetos(camada, "widgetList"))
            {
                var info = (Dictionary<string, object>)widget["info"];
                var area = new RectangleF(Convert.ToSingle(info["absoluteLeft"]), Convert.ToSingle(info["absoluteTop"]),
                    Convert.ToSingle(info["width"]), Convert.ToSingle(info["height"]));
                string tipo = (string)widget["subType"];
                object nome;
                int endereco = 0;
                if (widget.TryGetValue("tag", out nome) && nome is string) tags.TryGetValue((string)nome, out endereco);
                if (tipo == "MyTextInput")
                {
                    string valor;
                    if (textos.TryGetValue((TextTag)endereco, out valor)) PintarTexto(tela, info, area, valor);
                    continue;
                }
                if (tipo != "MySlide" && tipo != "MyGIF") continue;

                var fatias = Objetos(Objetos(widget, "texList").First(), "slices").ToArray();
                if (fatias.Length == 0) continue;
                uint indice;
                if (tipo == "MyGIF")
                {
                    uint tocando;
                    if (!numeros.TryGetValue(Register.MediaPlaying, out tocando) || tocando == 0) continue;
                    indice = (uint)(ms / Convert.ToInt32(info["delay"]) % fatias.Length);
                }
                else numeros.TryGetValue((Register)endereco, out indice);
                PintarImagem(tela, (string)fatias[Math.Min(indice, (uint)fatias.Length - 1)]["imgSrc"], area);
            }
        }

        private static void PintarTexto(Graphics tela, Dictionary<string, object> info, RectangleF area, string valor)
        {
            string[] rgb = ((string)info["fontColor"]).TrimEnd(')').Substring(5).Split(',');
            var cor = Color.FromArgb(int.Parse(rgb[0]), int.Parse(rgb[1]), int.Parse(rgb[2]));
            using (var fonte = new Font("Consolas", Convert.ToSingle(info["fontSize"]), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var pincel = new SolidBrush(cor))
            using (var formato = new StringFormat { Trimming = StringTrimming.EllipsisCharacter })
            {
                if ((string)info["align"] == "center") formato.Alignment = StringAlignment.Center;
                if (Convert.ToString(info["mode"]) == "0") formato.FormatFlags |= StringFormatFlags.NoWrap;
                tela.DrawString(valor, fonte, pincel, area, formato);
            }
        }

        private void PintarImagem(Graphics tela, string caminho, RectangleF area)
        {
            if (string.IsNullOrEmpty(caminho)) return;
            string nome = Path.GetFileName(caminho);
            Bitmap imagem;
            if (!imagens.TryGetValue(nome, out imagem))
            {
                var entrada = projeto.GetEntry(nome);
                if (entrada == null) return;
                using (var bytes = entrada.Open())
                using (var recurso = Image.FromStream(bytes)) imagem = new Bitmap(recurso);
                imagens.Add(nome, imagem);
            }
            tela.DrawImage(imagem, area);
        }

        public void Dispose()
        {
            foreach (Bitmap imagem in imagens.Values) imagem.Dispose();
            projeto.Dispose();
        }
    }

    internal static class FotoNaPrevia
    {
        private static string Caminho()
        {
            string pasta = WindowsContent.HasPackage ? Windows.Storage.ApplicationData.Current.LocalFolder.Path
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiniTela-R15M", "V2");
            return Path.Combine(pasta, "foto-da-minitela.png");
        }

        internal static Bitmap Carregar()
        {
            try
            {
                string caminho = Caminho();
                if (!File.Exists(caminho)) return null;
                using (Image imagem = Image.FromFile(caminho)) return new Bitmap(imagem);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        internal static void Salvar(byte[] png)
        {
            try
            {
                string caminho = Caminho();
                Directory.CreateDirectory(Path.GetDirectoryName(caminho));
                File.WriteAllBytes(caminho, png);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
