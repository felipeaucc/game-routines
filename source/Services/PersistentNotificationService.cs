using Playnite.SDK;
using Playnite.SDK.Data;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;

namespace GameRoutines
{
    public sealed class PendingGameRoutinesNotification
    {
        public string Id { get; set; }
        public Guid GameId { get; set; }
        public Guid? RoutineId { get; set; }
        public string Source { get; set; }
        public DateTime OccurrenceLocal { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public DateTime CreatedLocal { get; set; }
        public NotificationType Type { get; set; } = NotificationType.Info;

        [DontSerialize]
        public string DisplayText => string.IsNullOrWhiteSpace(Message)
            ? Title ?? string.Empty
            : $"{Title}\r\n{Message}";
    }

    internal sealed class PendingNotificationLedger
    {
        public List<PendingGameRoutinesNotification> Notifications { get; set; }
    }

    internal sealed class PersistentNotificationService : IDisposable
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private readonly INotificationsAPI notifications;
        private readonly string ledgerPath;
        private readonly Dictionary<string, NotificationMessage> activeMessages =
            new Dictionary<string, NotificationMessage>(StringComparer.Ordinal);
        private PendingNotificationLedger ledger;
        private bool needsSave;
        private bool reportedFailure;
        private bool isStarted;
        private bool isShuttingDown;

        public PersistentNotificationService(GameRoutines plugin)
        {
            if (plugin == null)
            {
                throw new ArgumentNullException(nameof(plugin));
            }

            notifications = plugin.PlayniteApi.Notifications;
            ledgerPath = Path.Combine(plugin.GetPluginUserDataPath(), "pending-notifications.json");
        }

        public void Start()
        {
            if (isStarted)
            {
                return;
            }

            isStarted = true;
            isShuttingDown = false;
            notifications.Messages.CollectionChanged += Messages_CollectionChanged;
        }

        public bool TryStore(IEnumerable<PendingGameRoutinesNotification> pending)
        {
            if (ledger == null && !TryLoadLedger())
            {
                return false;
            }

            if (pending == null)
            {
                return !needsSave || TrySaveLedger();
            }

            var originalCount = ledger.Notifications.Count;
            var ids = new HashSet<string>(ledger.Notifications.Select(item => item.Id), StringComparer.Ordinal);
            foreach (var item in pending)
            {
                if (ids.Add(item.Id))
                {
                    ledger.Notifications.Add(item);
                }
            }

            var added = ledger.Notifications.Count - originalCount;
            if ((!needsSave && added == 0) || TrySaveLedger())
            {
                return true;
            }

            // Uncommitted additions belong only to the fallback in settings, never to active messages.
            ledger.Notifications.RemoveRange(originalCount, added);
            return false;
        }

        public void Dispose()
        {
            Stop();
        }

        public void Stop()
        {
            if (!isStarted)
            {
                return;
            }

            if (needsSave)
            {
                TrySaveLedger();
            }

            isShuttingDown = true;
            notifications.Messages.CollectionChanged -= Messages_CollectionChanged;
            foreach (var message in activeMessages.Values.ToList())
            {
                message.Closed -= Message_Closed;
            }

            activeMessages.Clear();
            isStarted = false;
        }

        private bool TryLoadLedger()
        {
            try
            {
                var json = File.ReadAllText(ledgerPath);
                if (!Serialization.TryFromJson<PendingNotificationLedger>(json, out var loaded) ||
                    loaded?.Notifications == null ||
                    loaded.Notifications.Any(item => item == null || string.IsNullOrWhiteSpace(item.Id)))
                {
                    return ReportFailure();
                }

                loaded.Notifications = loaded.Notifications
                    .GroupBy(item => item.Id, StringComparer.Ordinal)
                    .Select(group => group.First())
                    .ToList();
                ledger = loaded;
            }
            catch (FileNotFoundException)
            {
                ledger = new PendingNotificationLedger { Notifications = new List<PendingGameRoutinesNotification>() };
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return ReportFailure();
            }

            reportedFailure = false;
            return true;
        }

        private bool TrySaveLedger()
        {
            try
            {
                PluginDataFile.Write(ledgerPath, ledger);
                needsSave = false;
                reportedFailure = false;
                return true;
            }
            catch (Exception)
            {
                return ReportFailure();
            }
        }

        private bool ReportFailure()
        {
            if (!reportedFailure)
            {
                logger.Error("Game Routines could not read or save pending-notifications.json. Check the file and its permissions. Retrying automatically.");
                reportedFailure = true;
            }
            return false;
        }

        public void RestorePendingNotifications(IEnumerable<PendingGameRoutinesNotification> deferred = null)
        {
            if (!isStarted || ledger == null)
            {
                return;
            }

            var waiting = deferred == null ? null : new HashSet<string>(deferred.Select(item => item.Id), StringComparer.Ordinal);
            foreach (var pending in ledger.Notifications.ToList())
            {
                if (waiting?.Contains(pending.Id) == true)
                {
                    continue;
                }
                try
                {
                    EnsureActive(pending);
                }
                catch (Exception error)
                {
                    logger.Error($"Could not display a Game Routines notification ({error.GetType().Name}). Retrying automatically.");
                }
            }
        }

        private void EnsureActive(PendingGameRoutinesNotification pending)
        {
            if (activeMessages.ContainsKey(pending.Id))
            {
                return;
            }

            var existing = notifications.Messages.FirstOrDefault(a =>
                string.Equals(a?.Id, pending.Id, StringComparison.Ordinal));
            if (existing != null)
            {
                Attach(existing);
                return;
            }

            var message = new NotificationMessage(pending.Id, pending.DisplayText, pending.Type);
            notifications.Add(message);
            Attach(message);
        }

        private void Attach(NotificationMessage message)
        {
            if (message == null || string.IsNullOrWhiteSpace(message.Id))
            {
                return;
            }

            if (activeMessages.TryGetValue(message.Id, out var current))
            {
                if (ReferenceEquals(current, message))
                {
                    return;
                }

                current.Closed -= Message_Closed;
            }

            activeMessages[message.Id] = message;
            message.Closed += Message_Closed;
        }

        private void Message_Closed(object sender, EventArgs args)
        {
            if (isShuttingDown || !(sender is NotificationMessage message))
            {
                return;
            }

            RemovePending(message.Id);
        }

        private void Messages_CollectionChanged(object sender, NotifyCollectionChangedEventArgs args)
        {
            if (ledger == null)
            {
                return;
            }

            if (args.OldItems != null)
            {
                foreach (NotificationMessage message in args.OldItems)
                {
                    if (message == null || !activeMessages.TryGetValue(message.Id, out var active) ||
                        !ReferenceEquals(active, message))
                    {
                        continue;
                    }

                    message.Closed -= Message_Closed;
                    activeMessages.Remove(message.Id);
                    if (!isShuttingDown)
                    {
                        RemovePending(message.Id);
                    }
                }
            }

            if (args.NewItems != null)
            {
                foreach (NotificationMessage message in args.NewItems)
                {
                    if (message != null && ledger.Notifications.Any(a =>
                        string.Equals(a.Id, message.Id, StringComparison.Ordinal)))
                    {
                        Attach(message);
                    }
                }
            }

            if (args.Action == NotifyCollectionChangedAction.Reset && !isShuttingDown)
            {
                var removed = activeMessages.Values.Where(message => !notifications.Messages.Contains(message)).ToList();
                foreach (var message in removed)
                {
                    message.Closed -= Message_Closed;
                    activeMessages.Remove(message.Id);
                }

                var ids = new HashSet<string>(removed.Select(message => message.Id), StringComparer.Ordinal);
                if (ledger.Notifications.RemoveAll(item => ids.Contains(item.Id)) > 0)
                {
                    needsSave = true;
                    TrySaveLedger();
                }
            }
        }

        private void RemovePending(string id)
        {
            var removed = ledger.Notifications.RemoveAll(a =>
                string.Equals(a.Id, id, StringComparison.Ordinal)) > 0;
            if (removed)
            {
                needsSave = true;
                TrySaveLedger();
            }
        }
    }
}
