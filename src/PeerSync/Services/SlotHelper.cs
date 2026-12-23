namespace PeerSync.Services;

// Вспомогательный класс для работы с часовыми слотами недели
public static class SlotHelper
{
    // Всего часов в неделе
    public const int CellsPerWeek = 168;

    // Названия дней недели
    private static readonly string[] DayNames = ["Вс", "Пн", "Вт", "Ср", "Чт", "Пт", "Сб"];

    // Возвращает название дня по его номеру
    public static string DayName(int day) => DayNames[day];

    // Преобразует день и час
    public static int Cell(int day, int hour) => day * 24 + hour;

    // Ограничивает номер ячейки диапазоном от 0 до 167 
    private static int Wrap(int cell) => ((cell % CellsPerWeek) + CellsPerWeek) % CellsPerWeek;

    // Переводит локальные ячейки в UTC с учетом часового смещения
    public static HashSet<int> ToUtc(IEnumerable<int> localCells, int offsetMinutes)
    {
        int shift = offsetMinutes / 60;
        return localCells.Select(c => Wrap(c - shift)).ToHashSet();
    }

    // Переводит ячейки из UTC в локальное время
    public static HashSet<int> ToLocal(IEnumerable<int> utcCells, int offsetMinutes)
    {
        int shift = offsetMinutes / 60;
        return utcCells.Select(c => Wrap(c + shift)).ToHashSet();
    }

    // Разбивает временные интервалы на отдельные часовые ячейки
    public static HashSet<int> Expand(IEnumerable<(int Day, int Start, int End)> slots)
    {
        var cells = new HashSet<int>();
        foreach (var (day, start, end) in slots)
            for (int h = start; h < end; h++)
                cells.Add(Cell(day, h));
        return cells;
    }

    // Объединяет соседние ячейки в интервалы внутри одного дня
    public static List<(int Day, int Start, int End)> ToIntervals(IEnumerable<int> cells)
    {
        var sorted = cells.Distinct().OrderBy(c => c).ToList();
        var result = new List<(int, int, int)>();
        if (sorted.Count == 0) return result;

        int first = sorted[0], prev = sorted[0];
        for (int i = 1; i <= sorted.Count; i++)
        {
            bool end = i == sorted.Count;

            // Если ячейки не соседние или начался другой день завершаем интервал
            if (end || sorted[i] != prev + 1 || sorted[i] / 24 != prev / 24)
            {
                result.Add((first / 24, first % 24, prev % 24 + 1));
                if (!end) first = sorted[i];
            }
            if (!end) prev = sorted[i];
        }
        return result;
    }

    // Формирует текстовое представление интервалов
    public static string Format(IEnumerable<int> cells)
    {
        var parts = ToIntervals(cells)
            .OrderBy(i => (i.Day + 6) % 7) // Сортировка с понедельника
            .ThenBy(i => i.Start)
            .Select(i => $"{DayName(i.Day)} {i.Start:00}:00-{i.End:00}:00");
        return string.Join(", ", parts);
    }
}