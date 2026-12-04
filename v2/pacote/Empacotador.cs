using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

internal static class Empacotador
{
    private const uint Leitura = 0x20;
    private const uint CriarParaEscrita = 0x1011;
    private const int CompressaoNormal = 1;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Informe a pasta do projeto e o caminho do MSIX.");
            return 1;
        }

        try
        {
            Criar(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]));
            return 0;
        }
        catch (Exception erro)
        {
            Console.Error.WriteLine(erro);
            return 1;
        }
    }

    private static void Criar(string pasta, string destino)
    {
        var id = new Guid("5842a140-ff9f-4166-8f5c-62f5b7b0c781");
        var fabrica = (Fabrica)Activator.CreateInstance(Type.GetTypeFromCLSID(id, true));
        IStream saida = null;
        Escritor escritor = null;
        IntPtr hash = IntPtr.Zero;

        try
        {
            Marshal.ThrowExceptionForHR(CreateUri("http://www.w3.org/2001/04/xmlenc#sha256", 0, UIntPtr.Zero, out hash));
            saida = Abrir(destino, CriarParaEscrita);
            var opcoes = new OpcoesPacote { Zip32 = true, Algoritmo = hash };
            fabrica.CreatePackageWriter(saida, ref opcoes, out escritor);

            Adicionar(escritor, pasta, "MiniTela-R15M-V2-Mensagens.exe", "application/octet-stream");
            Adicionar(escritor, pasta, "IniciarBandeja.exe", "application/octet-stream");
            Adicionar(escritor, pasta, @"Assets\StoreLogo.png", "image/png");
            Adicionar(escritor, pasta, @"Assets\Square44x44Logo.png", "image/png");
            Adicionar(escritor, pasta, @"Assets\Square150x150Logo.png", "image/png");

            IStream manifesto = Abrir(Path.Combine(pasta, "AppxManifest.xml"), Leitura);
            try { escritor.Close(manifesto); }
            finally { Marshal.ReleaseComObject(manifesto); }
        }
        finally
        {
            if (escritor != null) Marshal.ReleaseComObject(escritor);
            if (saida != null) Marshal.ReleaseComObject(saida);
            if (hash != IntPtr.Zero) Marshal.Release(hash);
            Marshal.ReleaseComObject(fabrica);
        }
    }

    private static void Adicionar(Escritor escritor, string pasta, string arquivo, string tipo)
    {
        IStream dados = Abrir(Path.Combine(pasta, arquivo), Leitura);
        try { escritor.AddPayloadFile(arquivo, tipo, CompressaoNormal, dados); }
        finally { Marshal.ReleaseComObject(dados); }
    }

    private static IStream Abrir(string caminho, uint modo)
    {
        IStream fluxo;
        Marshal.ThrowExceptionForHR(SHCreateStreamOnFileEx(caminho, modo, 0x80, false, null, out fluxo));
        return fluxo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OpcoesPacote
    {
        [MarshalAs(UnmanagedType.Bool)]
        public bool Zip32;
        public IntPtr Algoritmo;
    }

    [ComImport, Guid("beb94909-e451-438b-b5a7-d79e767b75d8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface Fabrica
    {
        void CreatePackageWriter(IStream fluxo, ref OpcoesPacote opcoes, out Escritor escritor);
    }

    [ComImport, Guid("9099e33b-246f-41e4-881a-008eb613f858"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface Escritor
    {
        void AddPayloadFile([MarshalAs(UnmanagedType.LPWStr)] string nome,
            [MarshalAs(UnmanagedType.LPWStr)] string tipo, int compressao, IStream fluxo);
        void Close(IStream manifesto);
    }

    [DllImport("urlmon.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int CreateUri(string endereco, uint opcoes, UIntPtr reservado, out IntPtr uri);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateStreamOnFileEx(string caminho, uint modo, uint atributos,
        [MarshalAs(UnmanagedType.Bool)] bool criar, IStream modelo, out IStream resultado);
}
