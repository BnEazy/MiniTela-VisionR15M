using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace MiniTelaR15M.V2
{
    internal enum ModoTema { SeguirWindows, Escuro, Claro }

    internal static class TemaWindows
    {
        private const string Personalizar = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        internal static TemaPainel Resolver(ModoTema modo, Func<TemaPainel> preferenciaDoWindows)
        {
            if (modo == ModoTema.Claro) return TemaPainel.Claro;
            if (modo == ModoTema.Escuro) return TemaPainel.Escuro;
            return preferenciaDoWindows();
        }

        internal static TemaPainel Ler()
        {
            try
            {
                using (RegistryKey chave = Registry.CurrentUser.OpenSubKey(Personalizar))
                {
                    if (chave != null)
                        return Escolher(chave.GetValue("AppsUseLightTheme"), chave.GetValue("SystemUsesLightTheme"));
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            catch (IOException) { }
            return TemaPainel.Claro;
        }

        internal static TemaPainel Escolher(object apps, object sistema)
        {
            if (apps is int && ((int)apps == 0 || (int)apps == 1))
                return (int)apps == 0 ? TemaPainel.Escuro : TemaPainel.Claro;
            return sistema is int && (int)sistema == 0 ? TemaPainel.Escuro : TemaPainel.Claro;
        }
    }
}
