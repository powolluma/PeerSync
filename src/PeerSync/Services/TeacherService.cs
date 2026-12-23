using Microsoft.EntityFrameworkCore;
using PeerSync.Models;
using PeerSync.Data;
using PeerSync.Data.Entities;

namespace PeerSync.Services;

// Интерфейс сервиса преподавателя
public interface ITeacherService
{
    // Возвращает список студентов
    Task<List<StudentRow>> GetStudentsAsync(TeacherFilter filter, CancellationToken ct = default);
}

// Реализация сервиса преподавателя
public sealed class TeacherService : ITeacherService
{
    // Фабрика для создания контекстов базы данных
    private readonly IDbContextFactory<PeerSyncDbContext> _factory;

    // Получаем фабрику контекста базы данных 
    public TeacherService(IDbContextFactory<PeerSyncDbContext> factory) => _factory = factory;

    // Получает студентов, применяет фильтры и формирует строки для отображения в интерфейсе
    public async Task<List<StudentRow>> GetStudentsAsync(TeacherFilter filter, CancellationToken ct = default)
    {
        // Создание контекст базы данных
        await using var db = await _factory.CreateDbContextAsync(ct);

        // Получаем профили только пользователей с ролью Student.
        var query = db.Profiles.AsNoTracking().Where(p => p.User.Role == UserRole.Student);

        // Если указан идентификатор группы, оставляем только студентов этой группы
        if (filter.GroupId is int groupId) query = query.Where(p => p.GroupId == groupId);

        // Если указан предмет, оставляем студентов, изучающих этот предмет
        if (filter.SubjectId is int subjectId) query = query.Where(p => p.Subjects.Any(s => s.SubjectId == subjectId));

        // Удаляем пробелы в начале и конце поисковой строки
        var search = filter.Search?.Trim();

        // Если поисковая строка не пустая, ищем совпадения по никнейму или ФИО
        if (!string.IsNullOrEmpty(search)) query = query.Where(p => p.Nickname.Contains(search) || p.User.FullName.Contains(search));

        // Сортируем студентов по ФИО и выбираем только необходимые данные
        var students = await query.OrderBy(p => p.User.FullName).Select(p => new
        {
            p.UserId,
            p.User.FullName,
            p.Nickname,
            Group = p.Group != null ? p.Group.Name : null,
            p.Course,
            Subjects = p.Subjects.Select(s => s.Subject.Name).ToList()
        }).AsSplitQuery().ToListAsync(ct);

        // Получаем все запросы на создание пары
        var requests = await db.MatchRequests.AsNoTracking()
            .Where(r => r.Status != RequestStatus.Rejected)
            .Select(r => new { r.FromUserId, r.ToUserId, r.Status, r.IsCompleted })
            .ToListAsync(ct);

        // Создаём словарь: ID пользователя -> его никнейм.
        var names = await db.Profiles.AsNoTracking().ToDictionaryAsync(p => p.UserId, p => p.Nickname, ct);

        // Локальная функция возвращает никнейм по ID.
        string NameOf(int id) => names.GetValueOrDefault(id, "?");

        // Список готовых строк для отображения в интерфейсе преподавателя
        var rows = new List<StudentRow>();

        // Обрабатываем каждого найденного студента
        foreach (var s in students)
        {
            // Находим все запросы
            var mine = requests.Where(r => r.FromUserId == s.UserId || r.ToUserId == s.UserId).ToList();

            // Ищем принятый запрос
            var accepted = mine.FirstOrDefault(r => r.Status == RequestStatus.Accepted);

            // Ищем ожидающий запрос
            var pending = mine.FirstOrDefault(r => r.Status == RequestStatus.Pending);

            // Переменные для состояния пары
            PairState state;
            string text;
            string work = "-";

            // Проверка наличия пары у студента
            if (accepted is not null)
            {
                state = PairState.Paired;
                text = "В паре с " + NameOf(accepted.FromUserId == s.UserId ? accepted.ToUserId : accepted.FromUserId);
                work = accepted.IsCompleted ? "Выполнена" : "Не выполнена";
            }
            // Проверка ожидающего запроса
            else if (pending is not null)
            {
                state = PairState.Pending;
                text = "Ожидает ответа";
            }
            // Проверка отсутствия запросов
            else
            {
                state = PairState.None;
                text = "Без пары";
            }
            // Пропуск студентов, фильтр которых не совпадает
            if (filter.State is PairState wanted && wanted != state) continue;
            // Объект с данными о студенте и его паре
            rows.Add(new StudentRow(s.UserId, s.FullName, s.Nickname, s.Group ?? "-", s.Course, string.Join(", ", s.Subjects.OrderBy(x => x)), state, text, work));
        }
        return rows;
    }
}