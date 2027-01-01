using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;

namespace GameRoutines.Tests
{
    public partial class SettingsSerializationTests
    {
        private static readonly DateTime DueTime = new DateTime(2099, 2, 12, 12, 0, 0, DateTimeKind.Local);

        [DataTestMethod]
        [DataRow("{")]
        [DataRow("null")]
        [DataRow("{}")]
        [DataRow("{\"Notifications\":null}")]
        [DataRow("{\"Notifications\":[null]}")]
        [DataRow("{\"Notifications\":[{\"Id\":\" \"}]}")]
        public void DamagedLedger_SurvivesResetAndNotificationRecoversAfterRestart(string damaged)
        {
            using (var host = new TestPlaynite())
            {
                File.WriteAllText(host.Ledger, damaged);
                var game = TestSettingsFactory.Game(TestSettingsFactory.Routine(
                    TestSettingsFactory.DailyRoutineId, "Daily", 0));
                game.Routines[0].ResetCadence = ResetCadence.Daily;
                game.Routines[0].Checklist.Add(new ChecklistItemSettings { Text = "Task", IsChecked = true });
                using (var plugin = new GameRoutines(host.Api))
                {
                    plugin.OnApplicationStarted(null);
                    var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                    vm.TrackedGames.Add(game);
                    plugin.ProcessDueEvents(DueTime);
                    Assert.IsFalse(game.Routines[0].Checklist[0].IsChecked);
                    Assert.AreEqual(damaged, File.ReadAllText(host.Ledger));
                    plugin.SetChecklistItemChecked(game.GameId, game.Routines[0].Id, game.Routines[0].Checklist[0].Id, true);
                }
                host.Messages.Clear();
                File.WriteAllText(host.Ledger, "{\"Notifications\":[]}");
                using (var plugin = new GameRoutines(host.Api))
                {
                    plugin.OnApplicationStarted(null);
                    Assert.IsTrue(plugin.LoadPluginSettings<GameRoutinesSettings>()
                        .TrackedGames.Single().Routines.Single().Checklist.Single().IsChecked);
                    Assert.AreEqual(1, host.Messages.Count);
                    StringAssert.StartsWith(host.Messages.Single().Id, "GameRoutines_Reset_");
                }
            }
        }

        [STATestMethod]
        public void LockedLedger_RetriesReminderAndClearAllDetachesOldMessages()
        {
            using (var host = new TestPlaynite())
            {
                const string empty = "{\"Notifications\":[]}";
                File.WriteAllText(host.Ledger, empty);
                using (var plugin = new GameRoutines(host.Api))
                using (File.Open(host.Ledger, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var game = TestSettingsFactory.Game();
                    game.CustomReminderEnabled = true;
                    game.ReminderCadence = ReminderCadence.Daily;
                    plugin.OnApplicationStarted(null);
                    ((GameRoutinesSettingsViewModel)plugin.GetSettings(false)).TrackedGames.Add(game);
                    plugin.ProcessDueEvents(DueTime);
                    Assert.AreEqual(empty, File.ReadAllText(host.Ledger));
                    var queued = plugin.LoadPluginSettings<GameRoutinesSettings>().DeferredNotifications.Single();
                    Assert.AreEqual($"GameRoutines_Reminder_Daily_{game.GameId:N}_{DueTime.Date.Ticks}", queued.Id);
                    Assert.AreEqual(0, host.Messages.Count);
                }
                host.Messages.Clear();

                using (var plugin = new GameRoutines(host.Api))
                using (var service = new PersistentNotificationService(plugin))
                {
                    plugin.OnApplicationStarted(null);
                    var restored = host.Messages.Single();
                    StringAssert.StartsWith(restored.Id, "GameRoutines_Reminder_");
                    StringAssert.Contains(File.ReadAllText(host.Ledger), restored.Id);
                    plugin.OnApplicationStopped(null);
                    service.Start();
                    Assert.IsTrue(service.TryStore(null));
                    service.RestorePendingNotifications();
                    host.Messages.Clear();
                    Assert.IsTrue(service.TryStore(new[]
                    {
                        new PendingGameRoutinesNotification { Id = restored.Id, GameId = host.Game.Id, Title = "New" }
                    }));
                    service.RestorePendingNotifications();
                    Assert.AreEqual(1, host.Messages.Count);
                    restored.CloseCommand.Execute(null);
                    StringAssert.Contains(File.ReadAllText(host.Ledger), restored.Id);
                    host.Messages.Clear();
                    Assert.IsFalse(File.ReadAllText(host.Ledger).Contains(restored.Id));
                }
            }
        }

        [STATestMethod]
        public void NotificationDisplayFailure_DoesNotBlockResetAndRetriesWithoutRepeatingIt()
        {
            var messages = new System.Collections.ObjectModel.ObservableCollection<Playnite.SDK.NotificationMessage>();
            var reject = true;
            var notifications = TestPlaynite.Stub<Playnite.SDK.INotificationsAPI>((method, args) =>
            {
                if (method == "get_Messages") return messages;
                if (method != "Add") throw new NotSupportedException(method);
                if (reject) throw new InvalidOperationException("Test notification failure");
                messages.Add((Playnite.SDK.NotificationMessage)args[0]);
                return null;
            });

            using (var host = new TestPlaynite(notifications))
            using (var plugin = new GameRoutines(host.Api))
            {
                File.WriteAllText(host.Ledger, "{\"Notifications\":[{\"Id\":\"previous\",\"Title\":\"Previous\"}]}");
                plugin.OnApplicationStarted(null);
                var game = DailyGameWithReminder();
                ((GameRoutinesSettingsViewModel)plugin.GetSettings(false)).TrackedGames.Add(game);
                plugin.ProcessDueEvents(DueTime);
                Assert.IsFalse(game.Routines[0].Checklist[0].IsChecked);
                Assert.AreEqual(DueTime.Date, game.LastReminderProcessedLocal);
                Assert.AreEqual(0, messages.Count);

                game.Routines[0].Checklist[0].IsChecked = true;
                reject = false;
                plugin.ProcessDueEvents(DueTime.AddMinutes(1));
                Assert.IsTrue(game.Routines[0].Checklist[0].IsChecked);
                Assert.AreEqual(3, messages.Select(item => item.Id).Distinct().Count());
                Assert.AreEqual(3, messages.Count);
            }
        }

        [STATestMethod]
        public void LockedConfigDuringRecovery_RetainsFallbackAndDoesNotStarveSchedules()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                File.WriteAllText(host.Ledger, "{");
                plugin.OnApplicationStarted(null);
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                var game = DailyGameWithReminder();
                vm.TrackedGames.Add(game);
                plugin.ProcessDueEvents(DueTime);
                Assert.AreEqual(2, vm.Settings.DeferredNotifications.Count);
                var ids = vm.Settings.DeferredNotifications.Select(item => item.Id).ToArray();
                File.WriteAllText(host.Ledger, "{\"Notifications\":[]}");
                using (File.Open(host.Config, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    plugin.ProcessDueEvents(DueTime.AddMinutes(1));
                    Assert.AreEqual(2, vm.Settings.DeferredNotifications.Count);
                    Assert.AreEqual(0, host.Messages.Count);
                    foreach (var id in ids)
                    {
                        StringAssert.Contains(File.ReadAllText(host.Ledger), id);
                    }
                }

                game.Routines[0].Checklist[0].IsChecked = true;
                plugin.ProcessDueEvents(DueTime.AddDays(1));
                Assert.IsFalse(game.Routines[0].Checklist[0].IsChecked);
                Assert.AreEqual(4, host.Messages.Count);
                Assert.AreEqual(4, host.Messages.Select(item => item.Id).Distinct().Count());
                Assert.IsNull(plugin.LoadPluginSettings<GameRoutinesSettings>().DeferredNotifications);
                Assert.AreEqual(DueTime.Date.AddDays(1), game.LastReminderProcessedLocal);
                using (File.Open(host.Ledger, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    host.Messages.Clear();
                    StringAssert.Contains(File.ReadAllText(host.Ledger), ids[0]);
                }
                plugin.ProcessDueEvents(DueTime.AddDays(1).AddMinutes(1));
                Assert.AreEqual(0, host.Messages.Count);
                Assert.IsFalse(File.ReadAllText(host.Ledger).Contains(ids[0]));
            }
        }

        [STATestMethod]
        public void LockedConfigAtFirstSave_RetriesOccurrenceBeforeDeliveryAndNeverReplaysDismissedEvents()
        {
            using (var host = new TestPlaynite())
            {
                using (var plugin = new GameRoutines(host.Api))
                {
                    plugin.OnApplicationStarted(null);
                    var game = DailyGameWithReminder();
                    game.CachedGameName = host.Game.Name;
                    var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                    vm.TrackedGames.Add(game);
                    plugin.SavePluginSettings(vm.Settings);
                    var original = File.ReadAllText(host.Config);
                    using (File.Open(host.Config, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        plugin.ProcessDueEvents(DueTime);
                        Assert.AreEqual(original, File.ReadAllText(host.Config));
                        Assert.AreEqual(0, host.Messages.Count);
                        Assert.IsFalse(game.Routines[0].Checklist[0].IsChecked);
                        Assert.AreEqual(DueTime.Date, game.LastReminderProcessedLocal);
                    }

                    game.Routines[0].Checklist[0].IsChecked = true;
                    plugin.ProcessDueEvents(DueTime.AddMinutes(1));
                    Assert.AreEqual(2, host.Messages.Count);
                    var saved = plugin.LoadPluginSettings<GameRoutinesSettings>().TrackedGames.Single();
                    Assert.AreEqual(DueTime.Date, saved.LastReminderProcessedLocal);
                    Assert.AreEqual(DueTime.Date, saved.Routines[0].LastResetProcessedLocal);
                    Assert.IsTrue(saved.Routines[0].Checklist[0].IsChecked);
                    host.Messages.Clear();
                }

                using (var plugin = new GameRoutines(host.Api))
                {
                    plugin.OnApplicationStarted(null);
                    plugin.ProcessDueEvents(DueTime.AddMinutes(2));
                    Assert.AreEqual(0, host.Messages.Count);
                }
            }
        }

        [STATestMethod]
        public void LockedConfigAtStartup_StillRestoresPreviousMessagesAndRetriesReconciliation()
        {
            using (var host = new TestPlaynite())
            {
                var routine = TestSettingsFactory.Routine(TestSettingsFactory.DailyRoutineId, "Auto", 0, TaskState.INCOMPLETE);
                routine.AutomaticallyCompleteFromChecklist = true;
                var saved = SettingsMigrationService.CreateEmpty();
                saved.TrackedGames.Add(TestSettingsFactory.Game(routine));
                File.WriteAllText(host.Config, Playnite.SDK.Data.Serialization.ToJson(saved, true));
                File.WriteAllText(host.Ledger, "{\"Notifications\":[{\"Id\":\"old\",\"Title\":\"Old\"}]}");
                using (var plugin = new GameRoutines(host.Api))
                {
                    using (File.Open(host.Config, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        plugin.OnApplicationStarted(null);
                        Assert.AreEqual("old", host.Messages.Single().Id);
                    }

                    plugin.ProcessDueEvents(DueTime);
                    var stored = plugin.LoadPluginSettings<GameRoutinesSettings>().TrackedGames.Single().Routines.Single();
                    Assert.AreEqual(TaskState.COMPLETE, stored.CurrentState);
                    Assert.IsTrue(stored.CompletedAutomaticallyByChecklist);
                }
            }
        }

        [STATestMethod]
        public void ReadOnlyLedger_ExistingMessageRemainsAvailableWhileNewOnesWait()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                File.WriteAllText(host.Ledger, "{\"Notifications\":[{\"Id\":\"old\",\"Title\":\"Old\"}]}");
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                vm.TrackedGames.Add(DailyGameWithReminder());
                using (File.Open(host.Ledger, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    plugin.ProcessDueEvents(DueTime);
                    plugin.OnApplicationStarted(null);
                    Assert.AreEqual("old", host.Messages.Single().Id);
                    Assert.AreEqual(2, vm.Settings.DeferredNotifications.Count);
                }
                plugin.OnApplicationStopped(null);
                plugin.OnApplicationStarted(null);
                Assert.AreEqual(3, host.Messages.Count);
                Assert.AreEqual(3, host.Messages.Select(item => item.Id).Distinct().Count());
                Assert.IsNull(vm.Settings.DeferredNotifications);
            }
        }

        [STATestMethod]
        public void TagWriteFailure_RetriesLibraryUpdateWithoutBlockingDeliveryOrRepeatingReset()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                plugin.OnApplicationStarted(null);
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                var tasks = new Playnite.SDK.Models.Tag("Tasks Available!");
                host.Tags.Add(tasks);
                vm.Settings.UseTasksAvailableTag = true;
                var game = DailyGameWithReminder();
                vm.TrackedGames.Add(game);
                var other = DailyGameWithReminder();
                other.GameId = TestSettingsFactory.MissingId;
                host.Games.Add(other.GameId, new Playnite.SDK.Models.Game("Other") { Id = other.GameId });
                vm.TrackedGames.Add(other);
                host.RejectUpdatesFor = game.GameId;
                plugin.ProcessDueEvents(DueTime);
                Assert.AreEqual(4, host.Messages.Count);
                Assert.AreEqual(1, host.Updates);
                CollectionAssert.Contains(host.Games[other.GameId].TagIds, tasks.Id);
                Assert.IsFalse(game.Routines[0].Checklist[0].IsChecked);
                host.RejectUpdatesFor = null;
                game.Routines[0].Checklist[0].IsChecked = true;
                plugin.ProcessDueEvents(DueTime.AddMinutes(1));
                Assert.AreEqual(2, host.Updates);
                CollectionAssert.Contains(host.Game.TagIds, tasks.Id);
                Assert.IsTrue(game.Routines[0].Checklist[0].IsChecked);
                Assert.AreEqual(4, host.Messages.Count);
            }
        }

        private static TrackedGameSettings DailyGameWithReminder()
        {
            var routine = TestSettingsFactory.Routine(TestSettingsFactory.DailyRoutineId, "Daily", 0);
            routine.ResetCadence = ResetCadence.Daily;
            routine.Checklist.Add(TestSettingsFactory.Item(TestSettingsFactory.ChecklistItemOneId, "Task", true, 0));
            var game = TestSettingsFactory.Game(routine);
            game.CustomReminderEnabled = true;
            game.ReminderCadence = ReminderCadence.Daily;
            return game;
        }
    }
}
