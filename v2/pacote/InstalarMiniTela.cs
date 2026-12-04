using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;
using System.Xml.Linq;
using Microsoft.Win32;

internal static class InstalarMiniTela
{
    private const string Aplicativo = "MiniTela-R15M";
    private const string Pacote = "MiniTelaR15M.Mensagens";
    private const string Familia = Pacote + "_xq48bv569pqyw";
    private const string Recurso = "MiniTelaR15M.Instalacao.msix";

    [STAThread]
    private static int Main(string[] argumentos)
    {
        bool conferir = argumentos.Length == 1 && argumentos[0] == "--verificar";
        try
        {
            Version versao;
            using (var dados = AbrirPacote()) versao = ConferirPacote(dados);
            if (conferir) return 0;
            VerificarWindows();
            Application.EnableVisualStyles();
            string explicacao = "Instalar o MiniTela-R15M " + versao.ToString(3) + "?\n\n"
                + "Esta edição beta é para Windows 11 de 64 bits. Depois de instalar, abra Instalar ou atualizar tema "
                + "no painel e escolha AdaptativoNotas.mitl. O envio à minitela pede confirmação separada.\n\n"
                + "Se estiver atualizando, aguarde o envio de qualquer foto e feche o MiniTela-R15M pela bandeja.\n\n"
                + "O Windows vai pedir autorização de administrador porque o pacote ainda não tem assinatura pública. "
                + "O acesso às notificações é escolhido depois, dentro do app.";
            if (MessageBox.Show(explicacao, Aplicativo, MessageBoxButtons.OKCancel, MessageBoxIcon.Information)
                != DialogResult.OK) return 2;

            int resultado = Instalar(versao);
            if (resultado != 0) return resultado;
            if (MessageBox.Show("O MiniTela-R15M foi instalado. Quer abrir o painel agora?", Aplicativo,
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                IniciarMensagens.Abrir();
            return 0;
        }
        catch (Win32Exception erro)
        {
            if (erro.NativeErrorCode == 1223) return 2;
            if (!conferir) MostrarErro(erro.Message);
            return 1;
        }
        catch (Exception erro)
        {
            if (!conferir) MostrarErro(erro.Message);
            return 1;
        }
    }

    private static void VerificarWindows()
    {
        int compilacao;
        using (var chave = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
        {
            if (chave == null || !int.TryParse(Convert.ToString(chave.GetValue("CurrentBuildNumber")), out compilacao)
                || compilacao < 22000)
                throw new InvalidOperationException("Esta versão requer Windows 11 de 64 bits.");
        }
    }

    private static Stream AbrirPacote()
    {
        Stream dados = Assembly.GetExecutingAssembly().GetManifestResourceStream(Recurso);
        if (dados == null)
            throw new InvalidDataException("O instalador está sem o pacote do MiniTela-R15M. Baixe o arquivo novamente.");
        return dados;
    }

    private static Version ConferirPacote(Stream dados)
    {
        using (var pacote = new ZipArchive(dados, ZipArchiveMode.Read, true))
        {
            XDocument manifesto;
            using (var entrada = pacote.GetEntry("AppxManifest.xml").Open())
                manifesto = XDocument.Load(entrada);
            XNamespace ns = manifesto.Root.Name.Namespace;
            var identidade = manifesto.Root.Element(ns + "Identity");
            var app = manifesto.Root.Element(ns + "Applications").Element(ns + "Application");
            var permissoes = manifesto.Root.Element(ns + "Capabilities").Elements()
                .Select(elemento => (string)elemento.Attribute("Name")).ToArray();
            if ((string)identidade.Attribute("Name") != Pacote || (string)identidade.Attribute("ProcessorArchitecture") != "x64"
                || (string)app.Attribute("Id") != "Mensagens" || pacote.GetEntry((string)app.Attribute("Executable")) == null
                || pacote.GetEntry("IniciarBandeja.exe") == null
                || new[] { "internetClient", "userNotificationListener", "globalMediaControl", "runFullTrust" }
                    .Except(permissoes).Any())
                throw new InvalidDataException("O pacote do instalador está incompleto.");
            return Version.Parse((string)identidade.Attribute("Version"));
        }
    }

    private static int Instalar(Version versao)
    {
        string pasta = Path.Combine(Path.GetTempPath(), "MiniTela-R15M-" + Guid.NewGuid().ToString("N"));
        string caminho = Path.Combine(pasta, "MiniTela-R15M.msix");
        Directory.CreateDirectory(pasta);
        try
        {
            using (var dados = AbrirPacote())
            using (var gravar = new FileStream(caminho, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                dados.CopyTo(gravar);
            using (var bloqueio = File.OpenRead(caminho))
            using (var original = AbrirPacote())
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                if (!sha.ComputeHash(bloqueio).SequenceEqual(sha.ComputeHash(original)))
                    throw new IOException("O pacote extraído diverge do instalador.");
                string sid;
                using (var usuario = WindowsIdentity.GetCurrent()) sid = usuario.User.Value;
                return InstalarComElevacao(caminho, sid, versao);
            }
        }
        finally
        {
            try { File.Delete(caminho); Directory.Delete(pasta); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static int InstalarComElevacao(string caminho, string sid, Version versao)
    {
        string comando = "$ErrorActionPreference = 'Stop'\n"
            + "try {\n"
            + "  if ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value -ne " + Literal(sid) + ") {\n"
            + "    throw 'Use uma conta administradora do próprio usuário que vai utilizar o MiniTela-R15M.'\n"
            + "  }\n"
            + "  Import-Module (Join-Path $PSHOME 'Modules\\Appx\\Appx.psd1')\n"
            + "  $anterior = Get-AppxPackage -Name " + Literal(Pacote) + " | Where-Object PackageFamilyName -EQ " + Literal(Familia) + "\n"
            + "  if (!$anterior -or [version]$anterior.Version -lt [version]" + Literal(versao.ToString()) + ") {\n"
            + "    Add-AppxPackage -Path " + Literal(caminho) + " -AllowUnsigned\n"
            + "  }\n"
            + "  $app = Get-AppxPackage -Name " + Literal(Pacote) + " | Where-Object PackageFamilyName -EQ " + Literal(Familia) + "\n"
            + "  if (!$app -or [version]$app.Version -lt [version]" + Literal(versao.ToString()) + ") {\n"
            + "    throw 'O Windows não confirmou a instalação para esta conta.'\n"
            + "  }\n"
            + "  exit 0\n"
            + "} catch {\n"
            + "  Add-Type -AssemblyName System.Windows.Forms\n"
            + "  [void][Windows.Forms.MessageBox]::Show($_.Exception.Message, 'Instalação do MiniTela-R15M', 'OK', 'Error')\n"
            + "  exit 1\n"
            + "}\n";
        var inicio = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            Arguments = "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(comando)),
            WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };
        using (var processo = Process.Start(inicio))
        {
            processo.WaitForExit();
            return processo.ExitCode;
        }
    }

    private static string Literal(string valor) { return "'" + valor.Replace("'", "''") + "'"; }

    private static void MostrarErro(string mensagem)
    {
        MessageBox.Show(mensagem, "Instalação do " + Aplicativo, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
