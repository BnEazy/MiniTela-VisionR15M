using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal sealed partial class PreviaForm
    {
        private readonly Dictionary<TextTag, string> confirmados = new Dictionary<TextTag, string>();
        private KeyValuePair<TextTag, string>[] mensagens = new KeyValuePair<TextTag, string>[0];
        private readonly bool testeWhatsApp;
        private readonly DateTimeOffset inicioTeste = DateTimeOffset.UtcNow;
        private ToolStripMenuItem permitirMensagens;
        private bool consultandoMensagens;
        private long proximaConsulta;
        private long tentarTextosDepois;

        private void AdicionarAcessoMensagens()
        {
            if (!WindowsContent.HasPackage) return;
            permitirMensagens = new ToolStripMenuItem("Permitir acesso a mensagens");
            permitirMensagens.Click += async delegate { await SolicitarAcessoMensagens(); };
            menuBandeja.Items.Add(permitirMensagens);
        }

        private async Task SolicitarAcessoMensagens()
        {
            MostrarPainel();
            try
            {
                await WindowsContent.AllowNotifications();
                proximaConsulta = 0;
                permitirMensagens.Text = "Acesso a mensagens permitido";
                AtualizarNotificacoes();
            }
            catch (Exception erro)
            {
                MessageBox.Show(this, erro.Message, "MiniTela-R15M V2", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }


        private async void AtualizarNotificacoes()
        {
            if (permitirMensagens == null || acessoFisico == null || consultandoMensagens
                || (testeWhatsApp && mensagens.Length != 0)
                || relogio.ElapsedMilliseconds < proximaConsulta)
                return;

            var acesso = acessoFisico;
            consultandoMensagens = true;
            proximaConsulta = relogio.ElapsedMilliseconds + 2000;
            try
            {
                if (!WindowsContent.NotificationsAllowed())
                {
                    if (!testeWhatsApp && mensagens.Length != 0) mensagens = MensagensVivas.Textos(new Aviso[0]);
                    return;
                }

                Func<Aviso, bool> filtro = testeWhatsApp
                    ? (Func<Aviso, bool>)(aviso => aviso.Time >= inicioTeste && aviso.Matches(1)) : null;
                Aviso[] avisos = await WindowsContent.Notifications(filtro);
                if (acesso != acessoFisico || IsDisposed) return;
                mensagens = testeWhatsApp ? MensagensVivas.PrimeiroWhatsApp(avisos, inicioTeste)
                    : MensagensVivas.Textos(avisos);
            }
            catch (UnauthorizedAccessException)
            {
                if (!testeWhatsApp && mensagens.Length != 0) mensagens = MensagensVivas.Textos(new Aviso[0]);
            }
            catch (Exception)
            {
                proximaConsulta = relogio.ElapsedMilliseconds + 10000;
            }
            finally { consultandoMensagens = false; }
        }

        private KeyValuePair<TextTag, string>[] TextosPendentes(string bateria, DateTime instante, long agoraMs)
        {
            if (agoraMs < tentarTextosDepois) return new KeyValuePair<TextTag, string>[0];
            var pendentes = TextosDaNota();
            if (permitirMensagens != null)
            {
                var nivel = new KeyValuePair<TextTag, string>(TextTag.Battery, bateria == "—" ? "--%" : bateria);
                pendentes = new[] { nivel }.Concat(mensagens).Concat(pendentes).Concat(TextosDaFaixa())
                    .Concat(TextosDoClima(instante)).Concat(TextosDoDesempenho());
            }
            return pendentes.Where(DeveEnviar).ToArray();
        }

        private bool DeveEnviar(KeyValuePair<TextTag, string> texto)
        {
            string confirmado;
            return !confirmados.TryGetValue(texto.Key, out confirmado) || confirmado != texto.Value;
        }
    }

    internal static class MensagensVivas
    {
        internal static KeyValuePair<TextTag, string>[] Textos(Aviso[] avisos)
        {
            Aviso whatsapp = avisos.FirstOrDefault(item => item.Matches(1));
            Aviso email = avisos.FirstOrDefault(item => !item.Matches(1) && item.Matches(2));
            return new[]
            {
                Campo(TextTag.NotificationTitle, whatsapp == null ? null : whatsapp.Title, 36),
                Campo(TextTag.NotificationBody, whatsapp == null ? null : whatsapp.Body, 96),
                Campo(TextTag.EmailSender, email == null ? null : email.Title, 36),
                Campo(TextTag.EmailBody, email == null ? null : email.Body, 96),
            };
        }

        internal static KeyValuePair<TextTag, string>[] PrimeiroWhatsApp(Aviso[] avisos, DateTimeOffset inicio)
        {
            Aviso aviso = avisos.Where(item => item.Time >= inicio && item.Matches(1))
                .OrderBy(item => item.Time).FirstOrDefault();
            if (aviso == null) return new KeyValuePair<TextTag, string>[0];
            return new[]
            {
                Campo(TextTag.NotificationTitle, aviso.Title, 36),
                Campo(TextTag.NotificationBody, aviso.Body, 96),
            };
        }

        private static KeyValuePair<TextTag, string> Campo(TextTag campo, string valor, int limite)
        {
            return new KeyValuePair<TextTag, string>(campo, PanelContent.ForScreen(valor, limite));
        }
    }
}
