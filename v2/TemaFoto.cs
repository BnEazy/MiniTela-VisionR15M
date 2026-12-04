using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace MiniTelaR15M.V2
{
    internal static class TemaFoto
    {
        private const string Modelo = "MiniTelaR15M.V2.TemaFoto.zip";
        private const string Compilador = "AHMISimGenDemo_og.exe";
        private static readonly int[] PaginasFoto = { 4, 11 };

        internal static byte[] Preparar(byte[] png)
        {
            string ferramentas = FerramentasLocais();
            string origem = Path.Combine(ferramentas, "Gen");
            if (!File.Exists(Path.Combine(origem, Compilador)))
                throw new FileNotFoundException("O compilador de temas instalado neste notebook não foi encontrado.");
            string temporarios = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
            string pasta = Path.GetFullPath(Path.Combine(temporarios, "MiniTela-R15M-foto-" + Guid.NewGuid().ToString("N")));
            if (!String.Equals(Path.GetDirectoryName(pasta), temporarios, StringComparison.OrdinalIgnoreCase))
                throw new IOException("A pasta temporária do tema não pôde ser validada.");
            Directory.CreateDirectory(pasta);
            try
            {
                string projeto = Path.Combine(pasta, "Painel.zip");
                using (var saida = File.Create(projeto)) MontarProjeto(png, saida, Path.Combine(ferramentas, @"Zip\file"));
                string gerador = Path.Combine(pasta, "Gen");
                string saidaAcf = Path.Combine(pasta, "Saida");
                Directory.CreateDirectory(saidaAcf);
                CopiarDiretorio(origem, gerador);
                ExecutarGerador(gerador);

                string acf = Path.Combine(saidaAcf, "Texture.acf");
                if (!File.Exists(acf)) throw new IOException("O compilador não gerou o arquivo de tema.");
                byte[] dados = File.ReadAllBytes(acf);
                ValidarAcf(dados);
                if (!ContemAssinatura(dados, Assinatura(png)))
                    throw new InvalidDataException("O compilador não incluiu a identificação da foto.");
                return dados;
            }
            finally
            {
                try { Directory.Delete(pasta, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static string FerramentasLocais()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Packages\PositivoInformticaS.A.PositivoMinitela_6yhrh9dmgepzj\LocalState\Minitela\assets\minipanel\resources\IDE_utils_pt");
        }

        internal static string CopiarTemaDeFabrica()
        {
            const string shaOriginal = "9D2B3969D7BB2EB529822AFAD1145C04F2D80F3C2A4E031CCBB5FF162C235049";
            string origem = Path.Combine(FerramentasLocais(), @"Zip\Texture6.acf");
            if (!File.Exists(origem))
                throw new FileNotFoundException("O tema original Texture6 não foi encontrado. Abra o Positivo Minitela uma vez e feche-o.");
            byte[] dados = File.ReadAllBytes(origem);
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(dados)).Replace("-", "") != shaOriginal)
                    throw new InvalidDataException("O arquivo original é diferente da revisão de fábrica validada.");
            ValidarAcf(dados);

            string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MiniTela-R15M");
            Directory.CreateDirectory(pasta);
            string recuperacao = Path.Combine(pasta, "Recuperacao-Texture6.acf");
            if (!File.Exists(recuperacao))
            {
                using (var arquivo = new FileStream(recuperacao, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    arquivo.Write(dados, 0, dados.Length);
            }
            if (!File.ReadAllBytes(recuperacao).SequenceEqual(dados))
                throw new IOException("A cópia da textura original já existente diverge. Guarde esse arquivo em outro local antes de continuar.");
            return recuperacao;
        }

        internal static uint Assinatura(byte[] png)
        {
            using (var sha = SHA256.Create())
                // Distingue a mesma imagem empacotada com o novo visual da página Notas.
                return 0x20000000u | (BitConverter.ToUInt32(sha.ComputeHash(png), 0) & 0x1FFFFFFFu);
        }

        private static bool ContemAssinatura(byte[] tema, uint assinatura)
        {
            byte[] marca = BitConverter.GetBytes(assinatura);
            for (int i = Array.IndexOf(tema, marca[0]); i >= 0 && i <= tema.Length - marca.Length;
                i = Array.IndexOf(tema, marca[0], i + 1))
                if (tema[i + 1] == marca[1] && tema[i + 2] == marca[2] && tema[i + 3] == marca[3])
                    return true;
            return false;
        }

        internal static void MontarProjeto(byte[] png, Stream saida, string fontesLocais = null)
        {
            using (var modelo = typeof(TemaFoto).Assembly.GetManifestResourceStream(Modelo))
            {
                if (modelo == null) throw new InvalidDataException("O modelo de tema não está incluído no app.");
                using (var origem = new ZipArchive(modelo, ZipArchiveMode.Read))
                using (var destino = new ZipArchive(saida, ZipArchiveMode.Create, true))
                {
                    var json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024, RecursionLimit = 100 };
                    var entrada = origem.GetEntry("data.json");
                    if (entrada == null) throw new InvalidDataException("O modelo de tema está incompleto.");
                    Dictionary<string, object> projeto;
                    using (var leitor = new StreamReader(entrada.Open(), Encoding.UTF8))
                        projeto = Objeto(json.DeserializeObject(leitor.ReadToEnd()));
                    var paginas = (object[])projeto["pageList"];
                    var recursos = (object[])projeto["resourceList"];
                    var fundos = new HashSet<string>(StringComparer.Ordinal);
                    foreach (int indice in PaginasFoto)
                    {
                        var pagina = Objeto(paginas[indice]);
                        string fundo = "r-" + indice + "-0.png";
                        if (!((string)pagina["name"]).EndsWith(" / Foto", StringComparison.Ordinal)
                            || !((string)pagina["backgroundImage"]).EndsWith("/" + fundo, StringComparison.Ordinal)
                            || origem.GetEntry(fundo) == null)
                            throw new InvalidDataException("A página Foto não corresponde ao modelo de tema.");
                        fundos.Add(fundo);
                        foreach (object canvas in (object[])pagina["canvasList"])
                        foreach (object camada in (object[])Objeto(canvas)["subCanvasList"])
                            Objeto(camada)["widgetList"] = new object[0];

                        var recurso = recursos.Select(Objeto).Single(item => (string)item["id"] == fundo);
                        recurso["size"] = png.Length;
                    }

                    var tags = (object[])projeto["tagList"];
                    var versao = tags.Select(Objeto).Single(tag => Convert.ToInt32(tag["indexOfRegister"]) == 2119);
                    var marcaFoto = new Dictionary<string, object>(versao);
                    marcaFoto["name"] = "versaoFoto";
                    marcaFoto["showName"] = new Dictionary<string, string> { { "zh", "versaoFoto" }, { "en", "versaoFoto" } };
                    marcaFoto["indexOfRegister"] = (int)Register.PhotoVersion;
                    marcaFoto["initValue"] = Assinatura(png);
                    projeto["tagList"] = tags.Concat(new object[] { marcaFoto }).ToArray();
                    if (fontesLocais != null) AdicionarFontesLocais(destino, paginas, fontesLocais);
                    foreach (ZipArchiveEntry item in origem.Entries)
                    {
                        using (Stream gravar = destino.CreateEntry(item.FullName).Open())
                        {
                            if (fundos.Contains(item.FullName)) gravar.Write(png, 0, png.Length);
                            else if (item.FullName == "data.json")
                            {
                                using (var escritor = new StreamWriter(gravar, new UTF8Encoding(false), 1024, true))
                                    escritor.Write(json.Serialize(projeto));
                            }
                            else using (Stream ler = item.Open()) ler.CopyTo(gravar);
                        }
                    }
                }
            }
        }

        private static void AdicionarFontesLocais(ZipArchive destino, object[] paginas, string pasta)
        {
            var fontes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object pagina in paginas)
            foreach (object canvas in (object[])Objeto(pagina)["canvasList"])
            foreach (object camada in (object[])Objeto(canvas)["subCanvasList"])
            foreach (object widget in (object[])Objeto(camada)["widgetList"])
            {
                object fonte;
                if (!Objeto(widget).TryGetValue("originFont", out fonte) || fonte == null) continue;
                string nome = Path.GetFileName((string)Objeto(fonte)["src"]);
                if (String.IsNullOrEmpty(nome) || !Path.GetExtension(nome).Equals(".png", StringComparison.OrdinalIgnoreCase)
                    || !fontes.Add(nome)) continue;
                string arquivo = Path.Combine(pasta, nome);
                if (!File.Exists(arquivo))
                    throw new FileNotFoundException("A instalação local da Positivo não tem a fonte de tema " + nome + ".");
                using (Stream ler = File.OpenRead(arquivo))
                using (Stream gravar = destino.CreateEntry(nome).Open())
                    ler.CopyTo(gravar);
            }
        }

        private static Dictionary<string, object> Objeto(object dado)
        {
            return (Dictionary<string, object>)dado;
        }

        private static void CopiarDiretorio(string origem, string destino)
        {
            Directory.CreateDirectory(destino);
            foreach (string arquivo in Directory.GetFiles(origem))
                if (!Path.GetFileName(arquivo).Equals("AHMISimGenDemo_gif.exe", StringComparison.OrdinalIgnoreCase))
                    File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)));
            foreach (string sub in Directory.GetDirectories(origem))
                CopiarDiretorio(sub, Path.Combine(destino, Path.GetFileName(sub)));
        }

        private static void ExecutarGerador(string pasta)
        {
            var inicio = new ProcessStartInfo(Path.Combine(pasta, Compilador))
            {
                WorkingDirectory = pasta, Arguments = @"-f ..\Painel.zip -m 2 -c 0 -e 0 -d 1 -o ..\Saida\",
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (Process processo = Process.Start(inicio))
            {
                var saida = processo.StandardOutput.ReadToEndAsync();
                var erros = processo.StandardError.ReadToEndAsync();
                try { processo.StandardInput.Write("13"); processo.StandardInput.Close(); }
                catch (IOException) { }
                if (!processo.WaitForExit(90000))
                {
                    processo.Kill();
                    processo.WaitForExit();
                    throw new TimeoutException("A preparação do tema excedeu 90 segundos.");
                }
                string log = saida.GetAwaiter().GetResult() + erros.GetAwaiter().GetResult();
                if (processo.ExitCode != 0 || !log.Contains("generating configuration file successfully!"))
                    throw new IOException("O compilador não confirmou o tema. Código " + processo.ExitCode + ".");
            }
        }

        internal static void ValidarAcf(byte[] acf)
        {
            if (acf.Length < 16392 || acf.Length > 0x00300000)
                throw new InvalidDataException("O tema está fora do tamanho aceito pela minitela.");
            uint tamanho = BitConverter.ToUInt32(acf, 0);
            if (tamanho < 16384 || tamanho % 16384 != 0 || tamanho > acf.Length - 8)
                throw new InvalidDataException("O tamanho interno do tema é inválido.");
            uint confere = 0;
            for (int i = 0; i < tamanho + 8; i += 4) confere ^= BitConverter.ToUInt32(acf, i);
            if (confere != 0xA55A5AA5) throw new InvalidDataException("A verificação do tema falhou.");
        }
    }
}
