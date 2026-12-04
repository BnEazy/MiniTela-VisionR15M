using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace MiniTelaR15M
{
    internal sealed class Aviso
    {
        internal string App;
        internal string Title;
        internal string Body;
        internal DateTimeOffset Time;
        internal uint Id;

        public override string ToString() { return App + " · " + Title; }

        internal bool Matches(int filter)
        {
            if (filter == 0) return true;
            string name = App ?? "";
            if (filter == 1)
                return name.IndexOf("whatsapp", StringComparison.OrdinalIgnoreCase) >= 0;
            return new[] { "outlook", "gmail", "thunderbird", "correio", "mail" }
                .Any(word => name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }

    internal static class WinRtTasks
    {
        internal static Task<T> AsTask<T>(this IAsyncOperation<T> operation)
        {
            var result = new TaskCompletionSource<T>();
            operation.Completed = (source, state) =>
            {
                if (state == AsyncStatus.Canceled)
                {
                    result.TrySetCanceled();
                    return;
                }
                try { result.TrySetResult(source.GetResults()); }
                catch (Exception error) { result.TrySetException(error); }
            };
            return result.Task;
        }
    }

    internal static class WindowsContent
    {
        internal static bool HasPackage
        {
            get
            {
                int length = 0;
                return GetCurrentPackageFullName(ref length, IntPtr.Zero) == 122;
            }
        }

        internal static async Task AllowNotifications()
        {
            if (!HasPackage)
                throw new InvalidOperationException("O acesso automático do Windows precisa de uma versão empacotada com permissão de notificações.");
            var listener = UserNotificationListener.Current;
            if (await listener.RequestAccessAsync().AsTask() != UserNotificationListenerAccessStatus.Allowed)
                throw new UnauthorizedAccessException("O Windows não concedeu acesso às notificações.");
        }

        internal static bool NotificationsAllowed()
        {
            return HasPackage && UserNotificationListener.Current.GetAccessStatus()
                == UserNotificationListenerAccessStatus.Allowed;
        }

        internal static async Task<Aviso[]> Notifications(Func<Aviso, bool> filtro = null)
        {
            if (!HasPackage)
                throw new InvalidOperationException("A captura automática precisa da versão empacotada.");
            var listener = UserNotificationListener.Current;
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
                throw new UnauthorizedAccessException("Conceda acesso às notificações antes de consultar.");
            var recent = await listener.GetNotificationsAsync(NotificationKinds.Toast).AsTask();
            var results = new List<Aviso>();
            foreach (var item in recent.OrderByDescending(entry => entry.CreationTime))
            {
                if (results.Count == 35) break;
                var aviso = new Aviso { App = item.AppInfo.DisplayInfo.DisplayName, Time = item.CreationTime, Id = item.Id };
                if (filtro != null && !filtro(aviso)) continue;
                var binding = item.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
                if (binding == null) continue;
                string[] lines = binding.GetTextElements().Select(element => element.Text)
                    .Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
                if (lines.Length == 0) continue;
                aviso.Title = lines[0];
                aviso.Body = string.Join(" ", lines.Skip(1));
                results.Add(aviso);
            }
            return results.ToArray();
        }

        private static GlobalSystemMediaTransportControlsSessionManager gerenteDeMidia;

        internal static async Task<GlobalSystemMediaTransportControlsSession> CurrentMediaSession()
        {
            if (gerenteDeMidia == null)
                gerenteDeMidia = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask();
            return gerenteDeMidia.GetCurrentSession();
        }

        internal static async Task<GlobalSystemMediaTransportControlsSession> MediaSession()
        {
            var session = await CurrentMediaSession();
            if (session == null)
                throw new InvalidOperationException("Inicie a reprodução no YouTube Music ou em outro player do Windows.");
            return session;
        }

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentPackageFullName(ref int length, IntPtr packageName);
    }
}
