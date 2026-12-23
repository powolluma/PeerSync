using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PeerSync.ViewModels;

namespace PeerSync.Views;

public partial class ScheduleView : UserControl
{
    public ScheduleView()
    {
        InitializeComponent();

        // Когда календарь нарисован, меняем подписи дней недели (по умолчанию там одни буквы)
        Cal.Loaded += (_, _) => Dispatcher.BeginInvoke(FixDayTitles, DispatcherPriority.Loaded);
    }

    // Названия дней недели, начиная с воскресенья (как в DayOfWeek)
    private static readonly string[] DayNames = ["Вс", "Пн", "Вт", "Ср", "Чт", "Пт", "Сб"];

    // Заменяет однобуквенные подписи над календарём на "Пн Вт Ср Чт Пт Сб Вс"
    private void FixDayTitles()
    {
        var month = FindByName<System.Windows.Controls.Grid>(Cal, "PART_MonthView");
        if (month is null) return;

        int first = (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;   // для ru-RU это понедельник
        foreach (UIElement child in month.Children)
        {
            // подписи дней лежат в самой верхней строке сетки
            if (System.Windows.Controls.Grid.GetRow(child) != 0) continue;

            int column = System.Windows.Controls.Grid.GetColumn(child);
            if (column is < 0 or > 6) continue;

            if (child is TextBlock tb) tb.Text = DayNames[(column + first) % 7];
        }
    }

    // Ищет элемент по имени в визуальном дереве
    private static T? FindByName<T>(DependencyObject root, string name) where T : FrameworkElement
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T fe && fe.Name == name) return fe;

            var found = FindByName<T>(child, name);
            if (found is not null) return found;
        }
        return null;
    }

    // выбранные даты календаря во ViewModel 
    private void OnDatesChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is ScheduleViewModel vm) vm.SetSelectedDates(Cal.SelectedDates);
    }

    // Клик по дате, уже при выбранной дате
    private void OnCalendarMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (Mouse.Captured is CalendarItem) Mouse.Capture(null);
    }
}
