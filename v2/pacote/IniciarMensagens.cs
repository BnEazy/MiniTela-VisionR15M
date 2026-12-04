using System;
using System.Runtime.InteropServices;

internal static class IniciarMensagens
{
    private const string AppId = "MiniTelaR15M.Mensagens_xq48bv569pqyw!Mensagens";

    [STAThread]
    private static int Main(string[] argumentos)
    {
        try
        {
#if BANDEJA_AO_INICIAR
            Abrir(true);
#else
            Abrir(argumentos.Length == 1 && argumentos[0] == "--bandeja");
#endif
            return 0;
        }
        catch (COMException) { return 1; }
    }

    internal static void Abrir(bool bandeja = false)
    {
        var clsid = new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C");
        var ativador = (Ativacao)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid, true));
        try
        {
            uint processo;
            ativador.ActivateApplication(AppId, bandeja ? "--bandeja" : null, 0, out processo);
        }
        finally { Marshal.ReleaseComObject(ativador); }
    }

    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface Ativacao
    {
        void ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string identificador,
            [MarshalAs(UnmanagedType.LPWStr)] string argumentos, uint opcoes, out uint processo);
    }
}
