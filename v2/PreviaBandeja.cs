using System;
using System.Drawing;
using System.IO;
using System.Security;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Web.Script.Serialization;

namespace MiniTelaR15M.V2
{
    internal sealed partial class PreviaForm
    {
        private const int MostrarJanela = 5;
        private NotifyIcon bandeja;
        private Icon iconeBandeja;
        private ContextMenuStrip menuBandeja;
        private ToolStripMenuItem itemConexao;
        private EventWaitHandle pedidoParaAbrir;
        private bool saindo;
        private bool retomarAoIniciar;

        internal void IniciarBandeja(EventWaitHandle abrir, bool emSegundoPlano)
        {
            pedidoParaAbrir = abrir;
            if (WindowsContent.HasPackage) Text = testeWhatsApp ? "MiniTela-R15M — Teste de WhatsApp" : "MiniTela-R15M V2 — Mensagens";
            menuBandeja = new ContextMenuStrip();
            menuBandeja.Items.Add("Abrir MiniTela", null, delegate { MostrarPainel(); });
            itemConexao = new ToolStripMenuItem(botaoFisico.Text);
            itemConexao.Click += delegate { AlternarMinitela(); };
            menuBandeja.Items.Add(itemConexao);
            AdicionarAcessoMensagens();
            AdicionarCidadeDoClima();
            if (!testeWhatsApp)
            {
                menuBandeja.Items.Add("Página Foto…", null, delegate { MostrarFoto(); });
                menuBandeja.Items.Add("Bloco de notas…", null, delegate { AbrirBlocoDeNotas(); });
                notaSalva = PreferenciasResidentes.CarregarNota();
            }
            menuBandeja.Items.Add("Sair", null, delegate { saindo = true; Close(); });
            using (var recurso = typeof(PreviaForm).Assembly.GetManifestResourceStream("MiniTelaR15M.V2.Bandeja.ico"))
            using (var original = new Icon(recurso, SystemInformation.SmallIconSize))
                iconeBandeja = (Icon)original.Clone();
            bandeja = new NotifyIcon { Icon = iconeBandeja, Text = WindowsContent.HasPackage ? "MiniTela-R15M · Mensagens" : "MiniTela-R15M V2",
                ContextMenuStrip = menuBandeja, Visible = true };
            bandeja.DoubleClick += delegate { MostrarPainel(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (aplicandoFoto && e.CloseReason == CloseReason.UserClosing)
                {
                    saindo = false;
                    e.Cancel = true;
                }
                else if (!saindo && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                }
            };

            if (Handle == IntPtr.Zero) throw new InvalidOperationException("Não foi possível abrir a bandeja.");
            if (!emSegundoPlano) MostrarPainel();
            horaWindows.Start();
            paginaConfirmada = testeWhatsApp ? 1u : PreferenciasResidentes.CarregarPagina();
            retomarAoIniciar = testeWhatsApp || PreferenciasResidentes.RetomarConexao();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (bandeja != null && WindowState == FormWindowState.Minimized && Visible) Hide();
        }

        private void MostrarPainel()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            // O primeiro Show pode herdar o modo oculto do inicializador.
            if (!IsWindowVisible(Handle)) ShowWindow(Handle, MostrarJanela);
            Activate();
        }

        private void VerificarPedidoParaAbrir()
        {
            if (pedidoParaAbrir != null && pedidoParaAbrir.WaitOne(0)) MostrarPainel();
            if (retomarAoIniciar)
            {
                retomarAoIniciar = false;
                if (acessoFisico == null) LigarMinitela();
            }
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr janela);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr janela, int comando);

        private void AtualizarMenuDaBandeja()
        {
            if (itemConexao != null) itemConexao.Text = botaoFisico.Text;
        }

        private void SalvarEscolhaDaConexao(bool conectar)
        {
            retomarAoIniciar = false;
            if (bandeja != null && !testeWhatsApp) PreferenciasResidentes.SalvarConexao(conectar);
        }

        private void LiberarBandeja()
        {
            if (bandeja == null) return;
            bandeja.Visible = false;
            bandeja.Dispose();
            iconeBandeja.Dispose();
            bandeja = null;
            itemConexao = null;
            menuBandeja.Dispose();
        }
    }

    internal static class PreferenciasResidentes
    {
        private const string CaminhoPortatil = @"Software\MiniTela-R15M\V2";
        private static readonly string Caminho = WindowsContent.HasPackage ? CaminhoPortatil + @"\Mensagens" : CaminhoPortatil;
        private const string Conexao = "RetomarConexao";
        private const string Pagina = "PaginaLogica";

        internal static bool RetomarConexao()
        {
            return Ler(Conexao) == 1;
        }

        internal static uint? CarregarPagina()
        {
            int valor = Ler(Pagina);
            if (valor == 0 && Caminho != CaminhoPortatil) valor = Ler(Pagina, CaminhoPortatil);
            if (valor < 1 || valor > (int)TemaFisico.PaginasPorTema) return null;
            return (uint)valor;
        }

        private static int Ler(string nome, string caminho = null)
        {
            return LerValor(nome, caminho) as int? ?? 0;
        }

        private static object LerValor(string nome, string caminho = null)
        {
            try
            {
                using (RegistryKey chave = Registry.CurrentUser.OpenSubKey(caminho ?? Caminho))
                    return chave == null ? null : chave.GetValue(nome);
            }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            catch (IOException) { }
            return null;
        }

        internal static void SalvarConexao(bool conectar)
        {
            Salvar(Conexao, conectar ? 1 : 0);
        }

        internal static void SalvarPagina(uint pagina)
        {
            Salvar(Pagina, (int)pagina);
        }

        internal static string CarregarIdTemaFoto()
        {
            return LerValor("IdTemaFoto") as string;
        }

        internal static void SalvarIdTemaFoto(string id)
        {
            Salvar("IdTemaFoto", id, RegistryValueKind.String);
        }

        internal static NotaPainel CarregarNota()
        {
            string json = LerValor("NotaPagina6") as string;
            if (string.IsNullOrEmpty(json)) return null;
            try { return new JavaScriptSerializer().Deserialize<NotaPainel>(json); }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        internal static void SalvarNota(NotaPainel nota)
        {
            string json = new JavaScriptSerializer().Serialize(nota);
            try
            {
                using (RegistryKey chave = Registry.CurrentUser.CreateSubKey(Caminho))
                {
                    if (chave == null) throw new IOException("A pasta de preferências está indisponível.");
                    chave.SetValue("NotaPagina6", json, RegistryValueKind.String);
                }
            }
            catch (UnauthorizedAccessException erro) { throw new IOException("O Windows não permitiu salvar a nota.", erro); }
            catch (SecurityException erro) { throw new IOException("O Windows não permitiu salvar a nota.", erro); }
        }

        internal static Cidade CarregarCidadeClima()
        {
            string json = LerValor("CidadeClima") as string;
            if (string.IsNullOrEmpty(json)) return null;
            try { return new JavaScriptSerializer().Deserialize<Cidade>(json); }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        internal static void SalvarCidadeClima(Cidade cidade)
        {
            Salvar("CidadeClima", new JavaScriptSerializer().Serialize(cidade), RegistryValueKind.String);
        }

        private static void Salvar(string nome, object valor, RegistryValueKind tipo = RegistryValueKind.DWord)
        {
            try
            {
                using (RegistryKey chave = Registry.CurrentUser.CreateSubKey(Caminho))
                    if (chave != null) chave.SetValue(nome, valor, tipo);
            }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            catch (IOException) { }
        }
    }
}
