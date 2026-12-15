using System;
using System.Collections.Generic;
using System.IO;
using HomeDockGlobal;
using HomeDockGlobal.Signals;
using HomeDockServer;

namespace Tab_00_assistant_cs
{
    public class AssistantSession
    {
        public Queue<AssistantNotifySignal> Notifications { get; } = new();
        public AssistantNotifySignal? ActiveNotification { get; set; } = null;
        public DateTime NotificationExpiresUtc { get; set; } = DateTime.MinValue;

        public AssistantPetStatusSignal PetStatus { get; set; } = new()
        {
            Name = "Астра",
            Level = 1,
            Gold = 500,
            Energy = 100,
            LocationName = "🏕️ Лагерь",
            CurrentArt = "default",
            SourceModuleKey = "19_pet_cs"
        };

        public bool StatusCardOpen { get; set; } = false;
        public DateTime StatusCardExpiresUtc { get; set; } = DateTime.MinValue;
        public bool IsVisible { get; set; } = true;
    }

    public partial class AssistantModule : TabModuleBase
    {
        private static bool _subscribed = false;
        private static AssistantSession? _sharedSession;

        private AssistantSession GetSession()
        {
            if (_sharedSession == null)
                _sharedSession = Context.GetOrCreateState<AssistantSession>("assistant_cs_session");

            if (!_subscribed)
            {
                EventBus.Subscribe<AssistantNotifySignal>(OnNotifySignal);
                EventBus.Subscribe<AssistantPetStatusSignal>(OnPetStatusSignal);
                _subscribed = true;
            }

            UpdateTimers(_sharedSession);
            return _sharedSession;
        }

        private static void OnNotifySignal(AssistantNotifySignal sig)
        {
            if (_sharedSession == null) return;
            if (sig.DurationMs <= 0) sig.DurationMs = 6000;
            _sharedSession.Notifications.Enqueue(sig);
        }

        private static void OnPetStatusSignal(AssistantPetStatusSignal status)
        {
            if (_sharedSession == null) return;
            _sharedSession.PetStatus = status;
        }

        private void UpdateTimers(AssistantSession s)
        {
            var now = DateTime.UtcNow;

            if (s.ActiveNotification.HasValue && now >= s.NotificationExpiresUtc)
                s.ActiveNotification = null;

            if (!s.ActiveNotification.HasValue && s.Notifications.Count > 0)
            {
                var next = s.Notifications.Dequeue();
                s.ActiveNotification = next;
                s.NotificationExpiresUtc = now.AddMilliseconds(next.DurationMs);
                s.StatusCardOpen = false;
            }

            if (s.StatusCardOpen && now >= s.StatusCardExpiresUtc)
                s.StatusCardOpen = false;
        }

        public string GetImagesBaseUrl()
        {
            string folderName = !string.IsNullOrEmpty(ModuleKey)
                ? ModuleKey
                : Path.GetFileName(Context.TabDirectory.TrimEnd('\\', '/'));

            return $"tabs/{folderName}/images/";
        }

        public void OnPoll()
        {
            GetSession();
        }

        public void OnToggleStatusCard()
        {
            var s = GetSession();
            if (s.ActiveNotification.HasValue)
            {
                s.ActiveNotification = null;
                return;
            }

            s.StatusCardOpen = !s.StatusCardOpen;
            if (s.StatusCardOpen)
                s.StatusCardExpiresUtc = DateTime.UtcNow.AddSeconds(15);
        }

        public void OnDismissCard()
        {
            var s = GetSession();
            s.ActiveNotification = null;
            s.StatusCardOpen = false;
        }
    }
}
