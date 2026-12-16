using System;

namespace GameRoutines
{
    internal static class ScheduleService
    {
        private static bool TimesEqual(string first, string second)
        {
            return ScheduleCalculator.TryParseLocalTime(first, out var firstTime) &&
                   ScheduleCalculator.TryParseLocalTime(second, out var secondTime) &&
                   firstTime == secondTime;
        }

        internal static bool HasResetScheduleChanged(RoutineSettings previous, RoutineSettings current)
        {
            return previous.ResetCadence != current.ResetCadence ||
                   (current.ResetCadence == ResetCadence.Weekly &&
                    previous.ResetDay != current.ResetDay) ||
                   (current.ResetCadence == ResetCadence.Monthly &&
                    previous.ResetCalendar.MonthlyDay != current.ResetCalendar.MonthlyDay) ||
                   (current.ResetCadence == ResetCadence.Yearly &&
                    (previous.ResetCalendar.Month != current.ResetCalendar.Month ||
                     previous.ResetCalendar.Day != current.ResetCalendar.Day)) ||
                   !TimesEqual(previous.ResetTime, current.ResetTime) ||
                   (current.ResetCadence == ResetCadence.BiWeekly &&
                    previous.BiWeeklyResetAnchorLocal != current.BiWeeklyResetAnchorLocal);
        }

        internal static bool HasReminderScheduleChanged(
            TrackedGameSettings previous,
            TrackedGameSettings current)
        {
            return !previous.CustomReminderEnabled ||
                   previous.ReminderCadence != current.ReminderCadence ||
                   (current.ReminderCadence == ReminderCadence.Weekly &&
                    previous.ReminderDay != current.ReminderDay) ||
                   (current.ReminderCadence == ReminderCadence.Monthly &&
                    previous.ReminderCalendar.MonthlyDay != current.ReminderCalendar.MonthlyDay) ||
                   (current.ReminderCadence == ReminderCadence.Yearly &&
                    (previous.ReminderCalendar.Month != current.ReminderCalendar.Month ||
                     previous.ReminderCalendar.Day != current.ReminderCalendar.Day ||
                     previous.YearlyReminderDays != current.YearlyReminderDays)) ||
                   !TimesEqual(previous.ReminderTime, current.ReminderTime) ||
                   (current.ReminderCadence == ReminderCadence.BiWeekly &&
                    previous.BiWeeklyReminderAnchorLocal != current.BiWeeklyReminderAnchorLocal);
        }

        internal static void PrepareResetScheduleAfterChange(RoutineSettings routine, DateTime now)
        {
            if (!ScheduleCalculator.TryParseLocalTime(routine.ResetTime, out var time) ||
                routine.ResetCadence == ResetCadence.Never)
            {
                return;
            }

            if (routine.ResetCadence == ResetCadence.BiWeekly)
            {
                routine.BiWeeklyResetAnchorLocal = PrepareAnchor(
                    now, routine.BiWeeklyResetAnchorLocal, routine.ResetDay, time);
            }

            routine.LastResetProcessedLocal = TryGetReset(now, routine, time, out var occurrence)
                ? occurrence
                : (DateTime?)null;
        }

        internal static void PrepareReminderScheduleAfterChange(TrackedGameSettings game, DateTime now)
        {
            if (!game.CustomReminderEnabled || !ScheduleCalculator.TryParseLocalTime(game.ReminderTime, out var time))
            {
                return;
            }

            if (game.ReminderCadence == ReminderCadence.BiWeekly)
            {
                game.BiWeeklyReminderAnchorLocal = PrepareAnchor(
                    now, game.BiWeeklyReminderAnchorLocal, game.ReminderDay, time);
            }

            game.LastReminderProcessedLocal = TryGetReminder(now, game, time, out var occurrence)
                ? occurrence
                : (DateTime?)null;
        }

        private static DateTime PrepareAnchor(DateTime now, DateTime? anchor, DayOfWeek day, TimeSpan time)
        {
            return anchor.HasValue
                ? DateTime.SpecifyKind(anchor.Value.Date.Add(time), DateTimeKind.Local)
                : ScheduleCalculator.GetFirstFutureWeeklyOccurrence(now, day, time);
        }

        internal static bool TryGetDueReset(DateTime now, RoutineSettings routine, out DateTime occurrence)
        {
            occurrence = default(DateTime);
            return ScheduleCalculator.TryParseLocalTime(routine.ResetTime, out var time) &&
                   TryGetReset(now, routine, time, out occurrence) &&
                   ScheduleCalculator.IsOccurrenceDue(routine.LastResetProcessedLocal, occurrence);
        }

        internal static bool TryGetDueReminder(DateTime now, TrackedGameSettings game, out DateTime occurrence)
        {
            occurrence = default(DateTime);
            return game.CustomReminderEnabled &&
                   ScheduleCalculator.TryParseLocalTime(game.ReminderTime, out var time) &&
                   TryGetReminder(now, game, time, out occurrence) &&
                   ScheduleCalculator.IsOccurrenceDue(game.LastReminderProcessedLocal, occurrence);
        }

        private static bool TryGetReset(DateTime now, RoutineSettings routine, TimeSpan time, out DateTime occurrence)
        {
            switch (routine.ResetCadence)
            {
                case ResetCadence.Monthly:
                    return ScheduleCalculator.TryGetMonthlyOccurrence(now, routine.ResetCalendar, time, out occurrence);
                case ResetCadence.Yearly:
                    return ScheduleCalculator.TryGetYearlyOccurrence(now, routine.ResetCalendar, time, 1, out occurrence);
                default:
                    return ScheduleCalculator.TryGetMostRecentOccurrence(
                        now, routine.ResetCadence, routine.ResetDay, time, routine.BiWeeklyResetAnchorLocal, out occurrence);
            }
        }

        private static bool TryGetReminder(DateTime now, TrackedGameSettings game, TimeSpan time, out DateTime occurrence)
        {
            switch (game.ReminderCadence)
            {
                case ReminderCadence.Monthly:
                    return ScheduleCalculator.TryGetMonthlyOccurrence(now, game.ReminderCalendar, time, out occurrence);
                case ReminderCadence.Yearly:
                    return ScheduleCalculator.TryGetYearlyOccurrence(
                        now, game.ReminderCalendar, time, game.YearlyReminderDays, out occurrence);
                default:
                    return ScheduleCalculator.TryGetMostRecentOccurrence(
                        now, game.ReminderCadence, game.ReminderDay, time, game.BiWeeklyReminderAnchorLocal, out occurrence);
            }
        }
    }
}
