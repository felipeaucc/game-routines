using Playnite.SDK;
using Playnite.SDK.Data;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GameRoutines
{
    public sealed class CalendarSchedule : ObservableObject
    {
        private int monthlyDay = 1;
        private int month = 1;
        private int day = 1;

        public int MonthlyDay
        {
            get => monthlyDay;
            set => SetValue(ref monthlyDay, value);
        }

        public int Month
        {
            get => month;
            set => SetValue(ref month, value);
        }

        public int Day
        {
            get => day;
            set => SetValue(ref day, value);
        }

        internal bool IsValidMonthly => MonthlyDay >= 1 && MonthlyDay <= 31;
        internal bool IsValidYearly => Day >= 1 && Day <= MaximumDay;

        // Use a leap year so February 29 is always selectable.
        private int MaximumDay => Month >= 1 && Month <= 12 ? DateTime.DaysInMonth(2000, Month) : 0;

        public static IReadOnlyList<int> MonthlyDays { get; } = Enumerable.Range(1, 31).ToArray();

        public static IReadOnlyList<KeyValuePair<int, string>> Months { get; } =
            Enumerable.Range(1, 12)
                .Select(i => new KeyValuePair<int, string>(i, DateTimeFormatInfo.InvariantInfo.GetMonthName(i)))
                .ToArray();

        [DontSerialize]
        public IEnumerable<int> YearlyDays => Enumerable.Range(1, MaximumDay);

        // Limit the day only on an explicit edit, independent of JSON property order.
        [DontSerialize]
        public int SelectedMonth
        {
            get => Month;
            set
            {
                if (value < 1 || value > 12 || value == Month)
                {
                    return;
                }

                Month = value;
                Day = Math.Min(Day, MaximumDay);
                OnPropertyChanged(nameof(SelectedMonth));
                OnPropertyChanged(nameof(YearlyDays));
                OnPropertyChanged(nameof(Day));
            }
        }

        internal CalendarSchedule Copy()
        {
            return new CalendarSchedule { MonthlyDay = MonthlyDay, Month = Month, Day = Day };
        }
    }
}
