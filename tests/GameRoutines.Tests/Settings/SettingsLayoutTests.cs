using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace GameRoutines.Tests
{
    [TestClass]
    public class SettingsLayoutTests
    {
        private sealed class SettingsContext
        {
            public TrackedGameSettings[] TrackedGames { get; set; }
            public TrackedGameSettings SelectedTrackedGame { get; set; }
        }

        [STATestMethod]
        public void ReminderFieldsFitWhenSettingsWindowNarrows()
        {
            var game = new TrackedGameSettings
            {
                CustomReminderEnabled = true,
                ReminderCadence = ReminderCadence.Yearly,
                CustomReminderTitle = "Event",
                YearlyReminderDays = 60
            };
            game.ReminderCalendar.SelectedMonth = 2;
            game.ReminderCalendar.Day = 29;
            var view = new GameRoutinesSettingsView
            {
                DataContext = new SettingsContext { TrackedGames = new[] { game }, SelectedTrackedGame = game }
            };
            var scroll = (ScrollViewer)view.FindName("DetailsScroll");

            foreach (var width in new[] { 1000, 560, 500, 475, 400, 340, 1000 })
            {
                view.Measure(new Size(width, 560));
                view.Arrange(new Rect(0, 0, width, 560));
                view.UpdateLayout();
                view.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new System.Action(() => { }));

                Assert.AreEqual(0d, scroll.ScrollableWidth, 1d, $"Window width {width}");
                var editor = Descendants<CustomReminderEditor>(scroll).Single();
                var fields = Descendants<TextBox>(editor).Where(field =>
                {
                    var path = field.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path;
                    return path == nameof(TrackedGameSettings.CustomReminderTitle) ||
                           path == nameof(TrackedGameSettings.CustomReminderMessage);
                }).ToList();
                Assert.AreEqual(2, fields.Count);
                var date = Descendants<ComboBox>(editor).Where(box =>
                    AutomationProperties.GetName(box) == "Month" ||
                    AutomationProperties.GetName(box) == "Day of month").ToList();
                Assert.AreEqual(2, date.Count);
                foreach (var field in fields.Cast<FrameworkElement>().Concat(date))
                {
                    var right = field.TranslatePoint(new Point(field.ActualWidth, 0), (UIElement)scroll.Content);
                    Assert.IsTrue(field.ActualWidth > 0 && right.X <= scroll.ViewportWidth + 1,
                        $"{field.GetType().Name} extends beyond the viewport at width {width}.");
                }
            }
        }

        private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T field)
                {
                    yield return field;
                }
                else
                {
                    foreach (var nested in Descendants<T>(child))
                    {
                        yield return nested;
                    }
                }
            }
        }
    }
}
