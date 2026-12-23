using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerSync.Models;
using PeerSync.Services;

namespace PeerSync.ViewModels;

// Карточка кандидата для отображения в ленте
public sealed class CandidateCardVm
{
    // Получает данные кандидата
    public CandidateCardVm(CandidateCard card) => Card = card;

    // Исходные данные карточки кандидата
    public CandidateCard Card { get; }

    // Никнейм кандидата
    public string Nickname => Card.Nickname;

    // Процент совпадения
    public string PercentText => $"{Card.Percent}%";

    // Информация о курсе и группе
    public string Info => Card.GroupName is null ? $"{Card.Course} курс" : $"{Card.Course} курс · {Card.GroupName}";

    // Общие учебные предметы
    public string Subjects => string.Join(" - ", Card.CommonSubjects);

    // Цели кандидата или прочерк, если целей нет
    public string Goals => Card.Goals.Count == 0 ? "-" : string.Join(" - ", Card.Goals);

    // Общее свободное время.
    public string Slots => string.IsNullOrEmpty(Card.CommonSlots) ? "Общего времени нет" : Card.CommonSlots;

    // Проверяет, можно ли отправить запрос.
    public bool CanSend => Card.State == CardState.None;

    // Проверяет, можно ли отметить совместную работу выполненной.
    public bool CanComplete => Card.State == CardState.Paired && !Card.WorkCompleted;

    // Текст о статусе выполнения работы.
    public string WorkText => Card.State == CardState.Paired && Card.WorkCompleted ? "Работа выполнена ✓" : "";

    // Можно ли принять или отклонить запрос (кандидат сам отправил его нам).
    public bool CanRespond => Card.State == CardState.Received;

    // Можно ли открыть чат (запрос принят).
    public bool CanOpenChat => Card.State == CardState.Paired;

    // Короткий статус для списка на главной странице.
    public string StatusLabel => Card.State switch
    {
        CardState.Sent => "Ожидает ответа",
        CardState.Received => "Входящий запрос",
        CardState.Paired => "Принят",
        _ => "Запрос не отправлен"
    };

    // Текст текущего состояния взаимодействия с кандидатом.
    public string StateText => Card.State switch
    {
        CardState.Sent => "Запрос отправлен, ждём ответа",
        CardState.Received => "Студент отправил вам запрос - ответьте в «Запросах»",
        CardState.Paired => "Вы в паре",
        _ => ""
    };
}

// Лента кандидатов и отправка запроса (F-04, F-06)
public partial class FeedViewModel : ViewModelBase
{
    // Сервис подбора подходящих студентов.
    private readonly IMatchingService _matching;

    // Сервис работы с запросами и чатами.
    private readonly IChatService _chat;

    // Текущая пользовательская сессия.
    private readonly UserSession _session;

    // Получает необходимые сервисы и пользовательскую сессию.
    public FeedViewModel(IMatchingService matching, IChatService chat, UserSession session)
    {
        _matching = matching;
        _chat = chat;
        _session = session;
    }

    // Коллекция карточек кандидатов для отображения в интерфейсе.
    public ObservableCollection<CandidateCardVm> Candidates { get; } = [];

    // Текущая страница; при изменении обновляются текст страницы и состояние пустой ленты.
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PageText), nameof(IsEmpty))] private int _page = 1;

    // Общее количество страниц; при изменении обновляется текст страницы.
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PageText))] private int _totalPages = 1;

    // Общее количество найденных кандидатов.
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsEmpty))] private int _totalCount;

    // Наличие предыдущей страницы.
    [ObservableProperty] private bool _hasPrevious;

    // Наличие следующей страницы.
    [ObservableProperty] private bool _hasNext;

    // Текст с номером страницы и количеством найденных кандидатов.
    public string PageText => $"Страница {Page} из {TotalPages} · найдено: {TotalCount}";

    // Определяет, нужно ли показывать сообщение об отсутствии кандидатов.
    public bool IsEmpty => TotalCount == 0 && !IsBusy;

    // Загружает ленту кандидатов при открытии страницы.
    public override Task LoadAsync() => LoadFeedAsync();

    // Загружает кандидатов с сервера или из хранилища через сервис подбора.
    [RelayCommand]
    private async Task LoadFeedAsync()
    {
        await RunAsync(async () =>
        {
            // Получает список кандидатов для текущего пользователя и страницы.
            var feed = await _matching.GetFeedAsync(_session.User!.Id, Page);

            // Очищает старые карточки и добавляет полученные.
            Candidates.Clear();
            foreach (var c in feed.Items) Candidates.Add(new CandidateCardVm(c));

            // Обновляет информацию о пагинации.
            Page = feed.Page;
            TotalPages = feed.TotalPages;
            TotalCount = feed.TotalCount;
            HasPrevious = feed.HasPrevious;
            HasNext = feed.HasNext;

            // Показывает подсказку, если подходящих студентов нет.
            if (feed.TotalCount == 0)
                InfoMessage = "Пока нет подходящих студентов. Проверьте, что профиль заполнен: нужен хотя бы один общий предмет.";
        });

        // Обновляет состояние пустой ленты.
        OnPropertyChanged(nameof(IsEmpty));
    }

    // Переходит на следующую страницу ленты.
    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (!HasNext) return;
        Page++;
        await LoadFeedAsync();
    }

    // Возвращается на предыдущую страницу ленты.
    [RelayCommand]
    private async Task PreviousPageAsync()
    {
        if (!HasPrevious) return;
        Page--;
        await LoadFeedAsync();
    }

    // Отмечает совместную работу с кандидатом как выполненную.
    [RelayCommand]
    private async Task CompleteWorkAsync(CandidateCardVm? card)
    {
        // Проверяет наличие идентификатора запроса.
        if (card?.Card.RequestId is not int requestId) return;

        bool done = false;
        await RunAsync(async () =>
        {
            // Отправляет запрос на завершение совместной работы.
            var result = await _chat.CompleteWorkAsync(_session.User!.Id, requestId);
            if (result.Success) done = true;
            else ErrorMessage = result.Error;
        });

        // Обновляет ленту и показывает сообщение об успешном выполнении.
        if (done)
        {
            await LoadFeedAsync();
            InfoMessage = $"Работа с «{card.Nickname}» отмечена выполненной.";
        }
    }

    // Отправляет выбранному кандидату запрос на создание пары
    [RelayCommand]
    private async Task SendRequestAsync(CandidateCardVm? card)
    {
        // Проверяет, что карточка кандидата передана
        if (card is null) return;

        bool sent = false;
        await RunAsync(async () =>
        {
            // Отправляет запрос от текущего пользователя выбранному кандидату.
            var result = await _chat.SendRequestAsync(_session.User!.Id, card.Card.UserId);
            if (result.Success) sent = true;
            else ErrorMessage = result.Error;
        });

        // Обновляет ленту и показывает результат отправки
        if (sent)
        {
            await LoadFeedAsync();
            InfoMessage = $"Запрос студенту «{card.Nickname}» отправлен";
        }
    }
}