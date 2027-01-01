using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameRoutines.Tests
{
    public partial class SettingsSerializationTests
    {
        [DataTestMethod]
        [DataRow("")]
        [DataRow("null")]
        [DataRow("{}")]
        [DataRow("{\"SchemaVersion\":3,\"Future\":1,\"TrackedGames\":[]}")]
        [DataRow("{\"SchemaVersion\":-1,\"TrackedGames\":[]}")]
        [DataRow("{\"SchemaVersion\":2,\"TrackedGames\":null}")]
        [DataRow("{\"SchemaVersion\":2,\"TrackedGames\":[null]}")]
        [DataRow("{\"SchemaVersion\":1,\"TrackedGames\":[null]}")]
        [DataRow("{\"TrackedGames\":[{\"Routines\":[]}]}")]
        [DataRow("{\"SchemaVersion\":2,")]
        [DataRow("{\"SchemaVersion\":2,\"TrackedGames\":[],\"DeferredNotifications\":[null]}")]
        [DataRow("{\"SchemaVersion\":2,\"TrackedGames\":[],\"DeferredNotifications\":[{\"Id\":\" \"}]}")]
        [DataRow("{\"SchemaVersion\":2,\"TrackedGames\":[{\"GameId\":\"11111111-1111-1111-1111-111111111111\",\"Routines\":[null]}]}")]
        public void ExistingInvalidOrUnknownSettings_AreNeverReplaced(string json)
        {
            using (var host = new TestPlaynite())
            {
                File.WriteAllText(host.Config, json);
                Assert.ThrowsExactly<InvalidDataException>(() => new GameRoutines(host.Api));
                Assert.AreEqual(json, File.ReadAllText(host.Config));
            }
        }

        [DataTestMethod]
        [DataRow("LegacySettingsV0.json", "Weeklies")]
        [DataRow("LegacySettingsV1.json", "Weeklies")]
        [DataRow("StableSettingsV2.json", "Monday")]
        public void PluginStartup_LoadsAndReopensSupportedSettings(string fixture, string routineName)
        {
            using (var host = new TestPlaynite())
            {
                var json = ReadFixture(fixture);
                File.WriteAllText(host.Config, json);
                Guid id;
                using (var plugin = new GameRoutines(host.Api))
                {
                    var game = ((GameRoutinesSettingsViewModel)plugin.GetSettings(false)).TrackedGames.Single();
                    Assert.AreEqual(routineName, game.Routines[0].Name);
                    id = game.Routines[0].Id;
                }

                if (fixture == "StableSettingsV2.json")
                {
                    Assert.AreEqual(json, File.ReadAllText(host.Config));
                }
                using (var plugin = new GameRoutines(host.Api))
                {
                    var settings = plugin.LoadPluginSettings<GameRoutinesSettings>();
                    Assert.AreEqual(2, settings.SchemaVersion);
                    Assert.AreEqual(id, settings.TrackedGames.Single().Routines[0].Id);
                }
            }
        }

        [STATestMethod]
        public void CancelTracking_PreservesExistingTagsAndDiscardsChanges()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                host.Tags.Add(new Playnite.SDK.Models.Tag("Tasks Available!"));
                host.Tags.Add(new Playnite.SDK.Models.Tag("WEEKLY READY"));
                host.Tags.Add(new Playnite.SDK.Models.Tag("Personal"));
                var originals = host.Tags.Select(tag => tag.Id).ToList();
                host.Game.TagIds = originals.ToList();
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                vm.BeginEdit();
                vm.Settings.UseTasksAvailableTag = true;
                var game = plugin.TrackGames(new[] { host.Game }, false).Single();
                plugin.AddRoutine(game, false);
                vm.CancelEdit();

                Assert.AreEqual(0, host.Updates);
                CollectionAssert.AreEqual(originals, host.Game.TagIds);
                Assert.AreEqual(0, vm.TrackedGames.Count);
                Assert.AreEqual(0, plugin.LoadPluginSettings<GameRoutinesSettings>().TrackedGames.Count);
            }
        }

        [STATestMethod]
        public void RemovingTrackedGame_OnlyRemovesItsManagedTagOnCommit()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                var tasks = new Playnite.SDK.Models.Tag("Tasks Available!");
                var personal = new Playnite.SDK.Models.Tag("Personal");
                host.Tags.Add(tasks);
                host.Tags.Add(personal);
                host.Game.TagIds = new List<Guid> { personal.Id, tasks.Id };
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                vm.Settings.UseTasksAvailableTag = true;
                vm.TrackedGames.Add(TestSettingsFactory.Game(TestSettingsFactory.Routine(
                    TestSettingsFactory.DailyRoutineId, "Tasks", 0, TaskState.INCOMPLETE)));
                vm.BeginEdit();
                vm.SelectedTrackedGame = vm.TrackedGames.Single();
                vm.RemoveGameCommand.Execute(null);
                vm.CancelEdit();
                Assert.AreEqual(0, host.Updates);
                Assert.AreEqual(1, vm.TrackedGames.Count);
                CollectionAssert.Contains(host.Game.TagIds, tasks.Id);

                vm.BeginEdit();
                vm.SelectedTrackedGame = vm.TrackedGames.Single();
                vm.RemoveGameCommand.Execute(null);
                vm.EndEdit();
                Assert.AreEqual(1, host.Updates);
                CollectionAssert.AreEqual(new[] { personal.Id }, host.Game.TagIds);
            }
        }

        [STATestMethod]
        public void ConfirmedTracking_UpdatesOnlyManagedTagsOnCommit()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                var tasks = new Playnite.SDK.Models.Tag("Tasks Available!");
                var personal = new Playnite.SDK.Models.Tag("Personal");
                host.Tags.Add(tasks);
                host.Tags.Add(personal);
                host.Game.TagIds = new List<Guid> { personal.Id };
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                vm.BeginEdit();
                vm.Settings.UseTasksAvailableTag = true;
                var game = plugin.TrackGames(new[] { host.Game }, false).Single();
                game.Routines[0].CountTowardOverallTaskStatus = true;
                plugin.SetRoutineState(game, game.Routines[0], TaskState.INCOMPLETE, false);
                Assert.AreEqual(0, host.Updates);
                vm.EndEdit();
                CollectionAssert.AreEquivalent(new[] { personal.Id, tasks.Id }, host.Game.TagIds);

                vm.BeginEdit();
                vm.Settings.UseTasksAvailableTag = false;
                vm.EndEdit();
                CollectionAssert.AreEqual(new[] { personal.Id }, host.Game.TagIds);
                host.Game.TagIds.Add(tasks.Id);
                plugin.MarkTrackedGameComplete(host.Game.Id);
                CollectionAssert.Contains(host.Game.TagIds, tasks.Id);
            }
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void WarningPreference_FollowsSettingsTransaction(bool commit)
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                plugin.TrackGames(new[] { host.Game }, true);
                var original = File.ReadAllText(host.Config);
                vm.BeginEdit();
                vm.TrackedGames.Single().Routines[0].Name = "Draft";
                plugin.SuppressBlockedManualStateWarning();
                Assert.AreEqual(original, File.ReadAllText(host.Config));

                if (commit)
                {
                    vm.EndEdit();
                }
                else
                {
                    vm.CancelEdit();
                }

                var saved = plugin.LoadPluginSettings<GameRoutinesSettings>();
                Assert.AreEqual(commit ? "Draft" : "Tasks", saved.TrackedGames.Single().Routines[0].Name);
                Assert.AreEqual(!commit, saved.ShowBlockedManualStateWarning);
                Assert.AreEqual(!commit, vm.Settings.ShowBlockedManualStateWarning);
                if (!commit)
                {
                    plugin.SuppressBlockedManualStateWarning();
                    Assert.IsFalse(plugin.LoadPluginSettings<GameRoutinesSettings>().ShowBlockedManualStateWarning);
                }
            }
        }

        [TestMethod]
        public void FailedBackgroundReplacement_PreservesPreviousBytesAndRemovesTemporaryFile()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                var previous = File.ReadAllBytes(host.Config);
                vm.TrackedGames.Add(DailyGameWithReminder());
                // A writer can open the file but cannot replace it until the other reader releases it.
                using (File.Open(host.Config, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    plugin.ProcessDueEvents(DueTime);
                    CollectionAssert.AreEqual(previous, File.ReadAllBytes(host.Config));
                    Assert.AreEqual(1, Directory.GetFiles(host.DirectoryPath).Length);
                }
                plugin.ProcessDueEvents(DueTime.AddMinutes(1));
                var saved = plugin.LoadPluginSettings<GameRoutinesSettings>().TrackedGames.Single();
                Assert.AreEqual(DueTime.Date, saved.LastReminderProcessedLocal);
            }
        }

        [TestMethod]
        public void InaccessibleConfig_IsNotTreatedAsMissing()
        {
            using (var host = new TestPlaynite())
            {
                var original = ReadFixture("StableSettingsV2.json");
                File.WriteAllText(host.Config, original);
                using (File.Open(host.Config, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Assert.ThrowsExactly<InvalidDataException>(() => new GameRoutines(host.Api));
                }
                Assert.AreEqual(original, File.ReadAllText(host.Config));
            }
        }

        [STATestMethod]
        public void ReminderWindow_RejectsStaleChangesButKeepsSchedulerProgress()
        {
            var warnings = 0;
            var dialogs = TestPlaynite.Stub<Playnite.SDK.IDialogsFactory>((method, args) =>
            {
                if (method != "ShowMessage") throw new NotSupportedException(method);
                warnings++;
                return System.Windows.MessageBoxResult.OK;
            });
            using (var host = new TestPlaynite(dialogs: dialogs))
            using (var plugin = new GameRoutines(host.Api))
            {
                var vm = (GameRoutinesSettingsViewModel)plugin.GetSettings(false);
                var game = plugin.TrackGames(new[] { host.Game }, true).Single();
                game.CustomReminderEnabled = true;
                game.ReminderCadence = ReminderCadence.Daily;
                var editor = new CustomReminderViewModel(plugin, game.GameId);
                editor.EditableReminder.CustomReminderTitle = "Draft";
                vm.BeginEdit();
                Assert.IsFalse(editor.TrySave());
                game.ReminderCalendar.MonthlyDay = 5;
                vm.EndEdit();
                Assert.IsFalse(editor.TrySave());
                Assert.AreEqual(2, warnings);
                var saved = plugin.LoadPluginSettings<GameRoutinesSettings>().TrackedGames.Single();
                Assert.AreEqual(5, saved.ReminderCalendar.MonthlyDay);
                Assert.AreNotEqual("Draft", saved.CustomReminderTitle);

                var fresh = new CustomReminderViewModel(plugin, game.GameId);
                fresh.EditableReminder.CustomReminderTitle = "Updated";
                game.LastReminderProcessedLocal = DueTime;
                Assert.IsTrue(fresh.TrySave());
                saved = plugin.LoadPluginSettings<GameRoutinesSettings>().TrackedGames.Single();
                Assert.AreEqual("Updated", saved.CustomReminderTitle);
                Assert.AreEqual(DueTime, saved.LastReminderProcessedLocal);
            }
        }

        [TestMethod]
        public void GameMenu_OnlyOffersActionsThatHaveTargetsAcrossSelection()
        {
            using (var host = new TestPlaynite())
            using (var plugin = new GameRoutines(host.Api))
            {
                var game = plugin.TrackGames(new[] { host.Game }, true).Single();
                var args = new Playnite.SDK.Plugins.GetGameMenuItemsArgs
                {
                    Games = new List<Playnite.SDK.Models.Game> { host.Game }
                };
                var actions = plugin.GetGameMenuItems(args).Select(item => item.Description).ToList();
                CollectionAssert.Contains(actions, "Open Checklist");
                CollectionAssert.Contains(actions, "Reset All Routine Checklists");
                CollectionAssert.DoesNotContain(actions, "Mark Tasks as Complete");
                CollectionAssert.DoesNotContain(actions, "Mark Tasks as Incomplete");

                game.Routines.Clear();
                actions = plugin.GetGameMenuItems(args).Select(item => item.Description).ToList();
                CollectionAssert.DoesNotContain(actions, "Reset All Routine Checklists");
                CollectionAssert.Contains(actions, "Edit Game Routines Settings");

                game.Routines.Add(TestSettingsFactory.Routine(TestSettingsFactory.DailyRoutineId, "Counted", 0));
                args.Games = new List<Playnite.SDK.Models.Game> { new Playnite.SDK.Models.Game("Other"), host.Game };
                actions = plugin.GetGameMenuItems(args).Select(item => item.Description).ToList();
                CollectionAssert.Contains(actions, "Start Tracking Selected Games");
                CollectionAssert.Contains(actions, "Mark Tasks as Complete");
                CollectionAssert.Contains(actions, "Mark Tasks as Incomplete");
            }
        }

        [DataTestMethod]
        [DataRow("manual")]
        [DataRow("menu")]
        [DataRow("scheduled")]
        public void ResetPaths_PreserveChecklistOwnershipAndOnlyAdvanceScheduledResets(string action)
        {
            var dialogs = TestPlaynite.Stub<Playnite.SDK.IDialogsFactory>((method, args) =>
                method == "ShowMessage" ? System.Windows.MessageBoxResult.Yes : throw new NotSupportedException(method));
            using (var host = new TestPlaynite(dialogs: dialogs))
            using (var plugin = new GameRoutines(host.Api))
            {
                var game = DailyGameWithReminder();
                game.CustomReminderEnabled = false;
                var populated = game.Routines[0];
                populated.AutomaticallyCompleteFromChecklist = true;
                populated.CompletedAutomaticallyByChecklist = true;
                var empty = TestSettingsFactory.Routine(TestSettingsFactory.WeeklyRoutineId, "Empty", 1);
                empty.AutomaticallyCompleteFromChecklist = true;
                empty.ResetCadence = ResetCadence.Daily;
                game.Routines.Add(empty);
                ((GameRoutinesSettingsViewModel)plugin.GetSettings(false)).TrackedGames.Add(game);

                if (action == "manual")
                {
                    Assert.IsTrue(plugin.ResetChecklist(game, populated, false, true));
                    Assert.IsTrue(plugin.ResetChecklist(game, empty, false, true));
                }
                else if (action == "menu")
                {
                    var games = new List<Playnite.SDK.Models.Game> { host.Game };
                    var item = plugin.GetGameMenuItems(new Playnite.SDK.Plugins.GetGameMenuItemsArgs { Games = games })
                        .Single(entry => entry.Description == "Reset All Routine Checklists");
                    item.Action(new Playnite.SDK.Plugins.GameMenuItemActionArgs { Games = games });
                }
                else
                {
                    plugin.ProcessDueEvents(DueTime);
                }

                var saved = plugin.LoadPluginSettings<GameRoutinesSettings>().TrackedGames.Single().Routines;
                Assert.IsFalse(saved[0].Checklist[0].IsChecked);
                Assert.AreEqual(TaskState.INCOMPLETE, saved[0].CurrentState);
                Assert.IsFalse(saved[0].CompletedAutomaticallyByChecklist);
                Assert.AreEqual(TaskState.COMPLETE, saved[1].CurrentState);
                Assert.IsTrue(saved[1].CompletedAutomaticallyByChecklist);
                foreach (var routine in saved)
                {
                    Assert.AreEqual(action == "scheduled" ? DueTime.Date : (DateTime?)null, routine.LastResetProcessedLocal);
                }
            }
        }
    }
}
