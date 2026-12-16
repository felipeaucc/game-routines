using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GameRoutines.Tests
{
    [TestClass]
    public class CalendarScheduleTests
    {
        [DataTestMethod]
        [DataRow(31, "2027-01-31 08:59", "2026-12-31 09:00")]
        [DataRow(31, "2027-02-28 09:00", "2027-02-28 09:00")]
        [DataRow(31, "2028-02-28 09:00", "2028-01-31 09:00")]
        [DataRow(30, "2028-03-01 00:00", "2028-02-29 09:00")]
        [DataRow(31, "2027-04-30 09:01", "2027-04-30 09:00")]
        [DataRow(1, "2027-01-01 09:00", "2027-01-01 09:00")]
        public void Monthly_ResetsAndRemindersUseSameLocalBoundary(int day, string now, string expected)
        {
            var routine = new RoutineSettings { ResetCadence = ResetCadence.Monthly, ResetTime = "09:00" };
            var game = Reminder(6, 1, 60);
            game.ReminderCadence = ReminderCadence.Monthly;
            routine.ResetCalendar.MonthlyDay = game.ReminderCalendar.MonthlyDay = day;

            Assert.IsTrue(ScheduleService.TryGetDueReset(Local(now), routine, out var reset));
            Assert.IsTrue(ScheduleService.TryGetDueReminder(Local(now), game, out var reminder));
            Assert.AreEqual(Local(expected), reset);
            Assert.AreEqual(DateTimeKind.Local, reset.Kind);
            Assert.AreEqual(reset, reminder);
        }

        [DataTestMethod]
        [DataRow(2, 29, "2027-02-28 08:59", "2026-02-28 09:00")]
        [DataRow(2, 29, "2027-02-28 09:00", "2027-02-28 09:00")]
        [DataRow(2, 29, "2028-02-28 10:00", "2027-02-28 09:00")]
        [DataRow(2, 29, "2028-02-29 09:00", "2028-02-29 09:00")]
        [DataRow(12, 31, "2029-01-01 00:00", "2028-12-31 09:00")]
        [DataRow(1, 1, "2030-01-01 08:59", "2029-01-01 09:00")]
        public void Yearly_AfterLongAbsenceOnlyLatestOccurrenceIsDue(
            int month, int day, string now, string expected)
        {
            var game = Reminder(month, day);
            var routine = new RoutineSettings
            {
                ResetCadence = ResetCadence.Yearly,
                ResetTime = game.ReminderTime,
                ResetCalendar = game.ReminderCalendar.Copy()
            };
            var startup = Local(now);
            ScheduleService.PrepareResetScheduleAfterChange(routine, Local("2020-01-01 10:00"));
            ScheduleService.PrepareReminderScheduleAfterChange(game, Local("2020-01-01 10:00"));

            Assert.IsTrue(ScheduleService.TryGetDueReset(startup, routine, out var reset));
            Assert.IsTrue(ScheduleService.TryGetDueReminder(startup, game, out var reminder));
            Assert.AreEqual(Local(expected), reset);
            Assert.AreEqual(reset, reminder);
            routine.LastResetProcessedLocal = reset;
            game.LastReminderProcessedLocal = reminder;
            Assert.IsFalse(ScheduleService.TryGetDueReset(startup, routine, out _));
            Assert.IsFalse(ScheduleService.TryGetDueReminder(startup, game, out _));
        }

        [TestMethod]
        public void Monthly_AfterFebruaryReturnsToOriginalDayAndReconcilesChecklistState()
        {
            var routine = new RoutineSettings
            {
                ResetCadence = ResetCadence.Monthly,
                ResetCalendar = new CalendarSchedule { MonthlyDay = 31 },
                AutomaticallyCompleteFromChecklist = true,
                CountTowardOverallTaskStatus = true
            };
            routine.Checklist.Add(new ChecklistItemSettings { Text = "Claim", IsChecked = true });
            var game = TestSettingsFactory.Game(routine);
            ScheduleService.PrepareResetScheduleAfterChange(routine, Local("2027-02-28 00:00"));

            Assert.IsFalse(ScheduleService.TryGetDueReset(Local("2027-03-30 23:59"), routine, out _));
            Assert.AreEqual(TaskState.COMPLETE, game.CurrentState);
            Assert.IsTrue(ScheduleService.TryGetDueReset(Local("2027-03-31 00:00"), routine, out _));
            Assert.IsTrue(ChecklistService.Reset(routine));
            routine.CurrentState = RoutineStatePolicy.GetChecklistDerivedState(routine);
            Assert.AreEqual(TaskState.INCOMPLETE, game.CurrentState);
        }

        [DataTestMethod]
        [DataRow("2027-06-01 08:59", null)]
        [DataRow("2027-06-01 09:00", "2027-06-01 09:00")]
        [DataRow("2027-06-27 08:59", "2027-06-26 09:00")]
        [DataRow("2027-07-30 23:59", "2027-07-30 09:00")]
        [DataRow("2027-07-31 00:00", null)]
        [DataRow("2028-06-01 09:00", "2028-06-01 09:00")]
        public void SummerEvent_IncludesStartAndExpiresAfterSixtyDates(string now, string expected)
        {
            var game = Reminder(6, 1, 60);
            var startup = Local(now);

            Assert.AreEqual(expected != null, ScheduleService.TryGetDueReminder(startup, game, out var occurrence));
            if (expected != null)
            {
                Assert.AreEqual(Local(expected), occurrence);
                game.LastReminderProcessedLocal = occurrence;
                Assert.IsFalse(ScheduleService.TryGetDueReminder(startup, game, out _));
            }
        }

        [DataTestMethod]
        [DataRow(12, 31, 3, "2027-01-02 09:00", true)]
        [DataRow(12, 31, 3, "2027-01-03 09:00", false)]
        [DataRow(2, 29, 2, "2027-03-01 09:00", true)]
        [DataRow(2, 28, 2, "2028-03-01 09:00", false)]
        [DataRow(2, 29, 365, "2028-02-28 09:00", false)]
        [DataRow(2, 29, 365, "2029-02-28 09:00", true)]
        public void YearlyEvent_CountsCalendarDatesAcrossYearsAndLeapDays(
            int month, int day, int days, string now, bool due)
        {
            var time = Local(now);
            Assert.AreEqual(due, ScheduleService.TryGetDueReminder(time, Reminder(month, day, days), out var result));
            if (due)
            {
                Assert.AreEqual(time, result);
            }
        }

        [TestMethod]
        public void ChangedSchedule_UsesOnlyActiveFieldsAndStartsAfterSave()
        {
            var old = new RoutineSettings { ResetCadence = ResetCadence.Monthly };
            var edited = new RoutineSettings { ResetCadence = ResetCadence.Monthly };
            edited.ResetCalendar.Month = 6;
            Assert.IsFalse(ScheduleService.HasResetScheduleChanged(old, edited));
            edited.ResetCalendar.MonthlyDay = 15;
            Assert.IsTrue(ScheduleService.HasResetScheduleChanged(old, edited));
            var now = Local("2027-06-15 00:00");
            ScheduleService.PrepareResetScheduleAfterChange(edited, now);
            Assert.IsFalse(ScheduleService.TryGetDueReset(now, edited, out _));

            old.ResetCadence = ResetCadence.Yearly;
            edited.ResetCadence = ResetCadence.Yearly;
            Assert.IsTrue(ScheduleService.HasResetScheduleChanged(old, edited));
            ScheduleService.PrepareResetScheduleAfterChange(edited, now);
            Assert.IsFalse(ScheduleService.TryGetDueReset(now, edited, out _));
            edited.ResetCadence = ResetCadence.Daily;
            Assert.IsTrue(ScheduleService.HasResetScheduleChanged(old, edited));
            ScheduleService.PrepareResetScheduleAfterChange(edited, now);
            Assert.IsTrue(ScheduleService.TryGetDueReset(now.AddDays(1), edited, out _));
        }

        [TestMethod]
        public void ReminderEdit_CancelIsIsolatedAndTextChangesCannotReplayLiveNotification()
        {
            var game = Reminder(6, 1, 60);
            var discarded = CustomReminderService.CreateEditableCopy(game);
            discarded.ReminderCalendar.Day = 10;
            Assert.AreEqual(1, game.ReminderCalendar.Day);
            Assert.IsTrue(ScheduleService.HasReminderScheduleChanged(game, discarded));

            var edit = CustomReminderService.CreateEditableCopy(game);
            var now = Local("2027-06-04 09:00");
            game.LastReminderProcessedLocal = now;
            edit.CustomReminderTitle = "Updated";
            Assert.IsFalse(ScheduleService.HasReminderScheduleChanged(game, edit));
            CustomReminderService.Apply(edit, game);
            Assert.AreEqual("Updated", game.CustomReminderTitle);
            Assert.AreNotSame(edit.ReminderCalendar, game.ReminderCalendar);
            Assert.IsFalse(ScheduleService.TryGetDueReminder(now, game, out _));
            Assert.IsTrue(ScheduleService.TryGetDueReminder(now.AddDays(1), game, out _));
        }

        [TestMethod]
        public void EventEdit_ChangingDurationAndReenablingSkipPastOccurrences()
        {
            var game = Reminder(6, 1);
            var edit = CustomReminderService.CreateEditableCopy(game);
            edit.YearlyReminderDays = 60;
            Assert.IsTrue(ScheduleService.HasReminderScheduleChanged(game, edit));
            CustomReminderService.Apply(edit, game);
            var now = Local("2027-06-05 09:00");
            ScheduleService.PrepareReminderScheduleAfterChange(game, now);
            Assert.IsFalse(ScheduleService.TryGetDueReminder(now, game, out _));
            game.CustomReminderEnabled = false;
            Assert.IsFalse(ScheduleService.TryGetDueReminder(now.AddDays(2), game, out _));
            Assert.IsTrue(ScheduleService.HasReminderScheduleChanged(game, edit));
            CustomReminderService.Apply(edit, game);
            ScheduleService.PrepareReminderScheduleAfterChange(game, now.AddDays(2));
            Assert.IsFalse(ScheduleService.TryGetDueReminder(now.AddDays(2), game, out _));
            Assert.IsTrue(ScheduleService.TryGetDueReminder(now.AddDays(3), game, out _));
        }

        [TestMethod]
        public void LocalClock_SkippedHourCatchesUpAndRepeatedHourDoesNotReplay()
        {
            var game = Reminder(3, 14, 2);
            game.ReminderTime = "02:30";
            Assert.IsTrue(ScheduleService.TryGetDueReminder(Local("2027-03-14 03:00"), game, out var missed));
            Assert.AreEqual(Local("2027-03-14 02:30"), missed);
            game.LastReminderProcessedLocal = missed;
            Assert.IsFalse(ScheduleService.TryGetDueReminder(Local("2027-03-14 02:20"), game, out _));
            Assert.IsFalse(ScheduleService.TryGetDueReminder(Local("2027-03-14 02:30"), game, out _));
        }

        [DataTestMethod]
        [DataRow(0, 1, 1)]
        [DataRow(13, 1, 1)]
        [DataRow(4, 31, 1)]
        [DataRow(2, 30, 1)]
        [DataRow(1, 0, 1)]
        [DataRow(1, 1, 0)]
        [DataRow(1, 1, 366)]
        public void InvalidEvent_DoesNotFireAndCannotBeSaved(int month, int day, int days)
        {
            var game = Reminder(month, day, days);
            var errors = new List<string>();
            CustomReminderService.Validate(game, "Test", errors);
            Assert.AreEqual(1, errors.Count);
            Assert.IsFalse(ScheduleService.TryGetDueReminder(Local("2028-01-01 09:00"), game, out _));
        }

        [TestMethod]
        public void DateEditor_LimitsDayToSelectedMonthButAllowsLeapDay()
        {
            var calendar = new CalendarSchedule { Day = 31, MonthlyDay = 31 };
            calendar.SelectedMonth = 2;
            Assert.AreEqual(29, calendar.YearlyDays.Last());
            Assert.AreEqual(29, calendar.Day);
            Assert.AreEqual(31, calendar.MonthlyDay);
            calendar.MonthlyDay = 32;
            Assert.IsFalse(calendar.IsValidMonthly);
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(32)]
        public void InvalidMonthlyDay_SkipsResetAndReminder(int day)
        {
            var routine = new RoutineSettings { ResetCadence = ResetCadence.Monthly };
            var game = Reminder(1, 1);
            game.ReminderCadence = ReminderCadence.Monthly;
            routine.ResetCalendar.MonthlyDay = game.ReminderCalendar.MonthlyDay = day;
            var now = Local("2028-02-29 10:00");

            Assert.IsFalse(ScheduleService.TryGetDueReset(now, routine, out _));
            Assert.IsFalse(ScheduleService.TryGetDueReminder(now, game, out _));
        }

        [TestMethod]
        public void MissingCalendarFields_LeaveExistingDailySchedulesUnchanged()
        {
            var routine = new RoutineSettings { ResetCadence = ResetCadence.Daily, ResetCalendar = null };
            var game = new TrackedGameSettings
            {
                CustomReminderEnabled = true,
                ReminderCadence = ReminderCadence.Daily,
                ReminderCalendar = null
            };
            var now = Local("2027-01-01 00:00");

            Assert.IsTrue(ScheduleService.TryGetDueReset(now, routine, out var reset));
            Assert.IsTrue(ScheduleService.TryGetDueReminder(now, game, out var reminder));
            Assert.AreEqual(now, reset);
            Assert.AreEqual(now, reminder);
            Assert.IsTrue(routine.ResetCalendar.IsValidMonthly);
            Assert.IsTrue(game.ReminderCalendar.IsValidYearly);
        }

        private static TrackedGameSettings Reminder(int month, int day, int days = 1)
        {
            return new TrackedGameSettings
            {
                CustomReminderEnabled = true,
                ReminderCadence = ReminderCadence.Yearly,
                ReminderCalendar = new CalendarSchedule { Month = month, Day = day },
                ReminderTime = "09:00",
                YearlyReminderDays = days
            };
        }

        private static DateTime Local(string value)
        {
            return DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal);
        }
    }
}
