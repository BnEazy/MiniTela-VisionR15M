using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal sealed partial class PreviaForm
    {
        private const int MensagemEnergia = 0x0218;
        private const int RetomadaAutomatica = 0x0012;

        private readonly PageKeyTap toque = new PageKeyTap();
        private readonly Label estadoTecla = Rotulo("Botão físico · aguardando conexão");
        private readonly Action<IntPtr, bool, bool> registrarTeclado;
        private bool escutandoTeclas;
        private bool teclaConfirmada;

        protected override void WndProc(ref Message mensagem)
        {
            if (mensagem.Msg == MensagemEnergia && mensagem.WParam.ToInt32() == RetomadaAutomatica)
                verificarAoRetomar = acessoFisico != null;

            if (mensagem.Msg == WindowsPageKey.DeviceChangeMessage && escutandoTeclas)
            {
                toque.Reset();
                teclaConfirmada = false;
            }

            PageKey tecla;
            if (mensagem.Msg == WindowsPageKey.InputMessage && escutandoTeclas
                && WindowsPageKey.TryRead(mensagem.LParam, out tecla)
                && toque.Observe(tecla, relogio.ElapsedMilliseconds, false, null,
                    WindowsPageKey.EhCtrlDireitoInterno(tecla)))
            {
                teclaConfirmada = true;
                if (WindowsPageKey.OfficialAppIsRunning())
                    estadoTecla.Text = "Botão em uso pelo Positivo Minitela";
                else
                {
                    estadoTecla.Text = "Botão ativo · " + tecla.Name;
                    PedirProximaPagina();
                }
            }
            base.WndProc(ref mensagem);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            AtualizarRegistroTecla();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            RemoverRegistroTecla();
            base.OnHandleDestroyed(e);
        }

        private void AtualizarRegistroTecla()
        {
            if (!IsHandleCreated || Disposing || acessoFisico == null || !temaConfirmado.HasValue)
            {
                RemoverRegistroTecla();
                estadoTecla.Text = "Botão físico · aguardando conexão";
                return;
            }
            if (escutandoTeclas && teclaConfirmada) return;
            try
            {
                registrarTeclado(Handle, true, true);
                escutandoTeclas = true;
                toque.Reset();
                estadoTecla.Text = WindowsPageKey.OfficialAppIsRunning()
                    ? "Botão em uso pelo Positivo Minitela" : "Botão físico pronto";
            }
            catch (Win32Exception)
            {
                estadoTecla.Text = "Preparando o botão físico…";
            }
        }

        private void RemoverRegistroTecla()
        {
            if (!escutandoTeclas) return;
            try { registrarTeclado(IntPtr.Zero, false, false); }
            catch (Win32Exception) { }
            escutandoTeclas = false;
            teclaConfirmada = false;
            toque.Reset();
        }
    }
}
