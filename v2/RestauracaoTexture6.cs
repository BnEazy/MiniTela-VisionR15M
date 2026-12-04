using System;
using System.IO;

namespace MiniTelaR15M.V2
{
    internal static class RestauracaoTexture6
    {
        private const string Arquivo = "texture6-restaurado.instancia";

        internal static Action PrepararUso(string instancia)
        {
            if (String.IsNullOrEmpty(instancia)) return null;
            string pasta = WindowsContent.HasPackage ? Windows.Storage.ApplicationData.Current.LocalFolder.Path
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiniTela-R15M", "V2");
            string caminho = Path.Combine(pasta, Arquivo);
            if (!RegistroCorresponde(caminho, instancia)) return null;

            // O registro local só vale para uma tentativa de gravação neste dispositivo.
            return () =>
            {
                if (!RegistroCorresponde(caminho, instancia))
                    throw new IOException("A confirmação local da restauração do Texture6 não está mais disponível.");
                File.Delete(caminho);
            };
        }

        internal static bool RegistroCorresponde(string caminho, string instancia)
        {
            var arquivo = new FileInfo(caminho);
            return !String.IsNullOrEmpty(instancia) && arquivo.Exists && arquivo.Length <= 512
                && String.Equals(File.ReadAllText(caminho).Trim(), instancia, StringComparison.OrdinalIgnoreCase);
        }
    }
}
