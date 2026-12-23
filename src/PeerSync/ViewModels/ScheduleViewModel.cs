using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerSync.Models;
using PeerSync.Services;

namespace PeerSync.ViewModels;

// Слот для отображения в расписании
public sealed class SlotItem
{
    public SlotItem(int day, int start, int end) { Day = day; Start = start; End = end; }
    public int Day { get; }
    public int Start { get; }
    public int End { get; }

    // Текстовое представление дня недели и временного интервала
    public string Text => $"{SlotHelper.DayName(Day)}  {Start:00}:00-{End:00}:00";
}

// Расписание студента
public partial class ScheduleViewModel : ViewModelBase
{
    // Сервисы профиля и текущей сессии
    private readonly IProfileService _profiles;
    private readonly UserSession _session;

    // Данные профиля, выбранные часы и даты календаря
    private ProfileData? _profile;
    private HashSet<int> _cells = [];
    private List<DateTime> _dates = [];

    // Отображение профиля с сессией
    public ScheduleViewModel(IProfileService profiles, UserSession session)
    {
        _profiles = profiles;
        _session = session;
    }

    // Коллекция временных слотов для отображения
    public ObservableCollection<SlotItem> Slots { get; } = [];

    // Начало и окончание временного интервала
    [ObservableProperty] private string _fromTime = "18:00";
    [ObservableProperty] private string _toTime = "20:00";

    // Текст выбранных дат и сводная информация о расписании
    [ObservableProperty] private string _selectedDatesText = "Выберите дни в календаре";
    [ObservableProperty] private string _summary = "";

    // Обновление выбранных дат из календаря
    public void SetSelectedDates(IEnumerable<DateTime> dates)
    {
        // Удаление повторов и сортировка дат
        _dates = dates.Distinct().OrderBy(d => d).ToList();

        // Получение уникальных дней недели в порядке от понедельника до воскресенья
        var days = _dates.Select(d => (int)d.DayOfWeek).Distinct()
            .OrderBy(d => (d + 6) % 7).Select(SlotHelper.DayName);

        // Обновление текста с информацией о выбранных датах
        SelectedDatesText = _dates.Count == 0
            ? "Выберите дни в календаре"
            : $"Выбрано дат: {_dates.Count} (дни недели: {string.Join(", ", days)})";
    }

    // Загрузка сохранённого расписания из профиля
    public override async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            _profile = await _profiles.GetAsync(_session.User!.Id);

            // Восстановление выбранных временных ячеек
            _cells = _profile?.LocalCells.ToHashSet() ?? new HashSet<int>();
            Rebuild();

            // Предупреждение, если профиль ещё не заполнен
            InfoMessage = _profile is null
                ? "Сначала заполните и сохраните профиль в разделе «Профиль», затем вернитесь сюда."
                : null;
        });
    }

    // Перестроение списка слотов и обновление сводной информации
    private void Rebuild()
    {
        Slots.Clear();

        // Преобразование выбранных ячеек в интервалы и сортировка по дням и времени
        foreach (var i in SlotHelper.ToIntervals(_cells).OrderBy(i => (i.Day + 6) % 7).ThenBy(i => i.Start))
            Slots.Add(new SlotItem(i.Day, i.Start, i.End));

        Summary = $"Выбрано часов в неделю: {_cells.Count}";
    }

    // Регулярное выражение для проверки формата времени ЧЧ:ММ
    private static readonly Regex TimeRegex = new(@"^\s*(\d{1,2}):(\d{2})\s*$");

    // Проверка и преобразование введенного времени в часы
    private static bool TryParseHour(string text, out int hour, out string? error)
    {
        hour = 0;
        var m = TimeRegex.Match(text ?? "");

        // Проверка формата времени
        if (!m.Success) { error = "Введите время в формате ЧЧ:ММ, например 18:00."; return false; }

        hour = int.Parse(m.Groups[1].Value);
        int minutes = int.Parse(m.Groups[2].Value);

        // Проверка допустимых значений часов и минут
        if (hour > 24 || (hour == 24 && minutes != 0) || minutes > 59)
        { error = "Время должно быть от 00:00 до 24:00."; return false; }

        // Разрешён только шаг в один час
        if (minutes != 0)
        { error = "Время вводится с шагом 1 час, например 18:00."; return false; }

        error = null;
        return true;
    }

    // Команда добавления временного слота в расписание
    [RelayCommand] private void AddSlot()
    {
        // Очистка предыдущих сообщений
        ErrorMessage = null;
        InfoMessage = null;

        // Проверка наличия выбранных дат
        if (_dates.Count == 0) { ErrorMessage = "Выберите хотя бы один день в календаре."; return; }

        // Проверка времени начала и окончания
        if (!TryParseHour(FromTime, out int from, out var e1)) { ErrorMessage = e1; return; }
        if (!TryParseHour(ToTime, out int to, out var e2)) { ErrorMessage = e2; return; }

        // Проверка допустимого диапазона и последовательности времени
        if (from > 23) { ErrorMessage = "Начало должно быть от 00:00 до 23:00."; return; }
        if (to <= from) { ErrorMessage = "Время окончания должно быть позже начала."; return; }

        // Добавление выбранных часов для каждого уникального дня недели
        foreach (var day in _dates.Select(d => (int)d.DayOfWeek).Distinct())
            for (int h = from; h < to; h++)
                _cells.Add(SlotHelper.Cell(day, h));
        Rebuild();
    }

    // Команда удаления временного слота
    [RelayCommand]
    private void RemoveSlot(SlotItem? slot)
    {
        // Проверка наличия слота
        if (slot is null) return;

        // Удаление всех часов выбранного интервала
        for (int h = slot.Start; h < slot.End; h++)
            _cells.Remove(SlotHelper.Cell(slot.Day, h));

        Rebuild();
    }

    // Команда сохранения расписания в профиле
    [RelayCommand]
    private async Task SaveAsync()
    {
        // Проверка наличия загруженного профиля
        if (_profile is null)
        {
            ErrorMessage = "Сначала заполните и сохраните профиль в разделе «Профиль».";
            return;
        }

        await RunAsync(async () =>
        {
            // Создание обновлённых данных профиля с выбранными временными ячейками
            var data = _profile with { LocalCells = _cells.ToList() };

            // Сохранение расписания
            var result = await _profiles.SaveAsync(_session.User!.Id, data);

            if (result.Success)
            {
                // Обновление локальных данных и вывод сообщения об успехе
                _profile = data;
                InfoMessage = "Расписание сохранено.";
            }
            else ErrorMessage = result.Error;
        });
    }
}