using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerSync.Data.Entities;
using PeerSync.Models;
using PeerSync.Services;
namespace PeerSync.ViewModels;

// Главная страница студента
public partial class HomeViewModel : ViewModelBase
{
    // Сервисы для работы с профилем, подбором напарников и чатами
    private readonly IProfileService _profiles;
    private readonly IMatchingService _matching;
    private readonly IChatService _chat;
    private readonly UserSession _session;

    public HomeViewModel(IProfileService profiles, IMatchingService matching, IChatService chat, UserSession session)
    {
        _profiles = profiles;
        _matching = matching;
        _chat = chat;
        _session = session;
    }

    // Событие перехода в выбранный раздел приложения
    public event Action<string>? NavigateRequested;

    // Событие открытия чата с принятым напарником
    public event Action<RequestItem>? OpenChatRequested;

    // Список вероятных напарников для блока внизу страницы
    public ObservableCollection<CandidateCardVm> Partners { get; } = [];

    // Показывать ли подсказку, что список пуст
    [ObservableProperty] private bool _partnersEmpty;

    // Свойства для отображения приветствия, даты и сводной информации
    [ObservableProperty] private string _greeting = "";
    [ObservableProperty] private string _dateText = "";
    [ObservableProperty] private string _requestsTitle = "";
    [ObservableProperty] private string _requestsText = "";
    [ObservableProperty] private string _matchesTitle = "";
    [ObservableProperty] private string _matchesText = "";
    [ObservableProperty] private string _profileTitle = "";
    [ObservableProperty] private string _profileText = "";
    [ObservableProperty] private string _chatsTitle = "";
    [ObservableProperty] private string _chatsText = "";

    // Загрузка и обновление данных главной страницы
    public override async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            // Получение текущего пользователя и подготовка русской культуры для даты
            var user = _session.User!;
            var ru = new CultureInfo("ru-RU");

            // Формирование приветствия и текущей даты
            Greeting = $"Здравствуйте, {user.FullName} 👋";
            DateText = DateTime.Now.ToString("dddd, d MMMM", ru);

            // Получение профиля и подсчёт заполненных разделов
            var profile = await _profiles.GetAsync(user.Id);
            int filled = 0;

            if (profile is not null)
            {
                if (!string.IsNullOrWhiteSpace(profile.Nickname)) filled++;
                if (profile.Course > 0) filled++;
                if (profile.SubjectIds.Count > 0) filled++;
                if (profile.GoalIds.Count > 0) filled++;
                if (profile.LocalCells.Count > 0) filled++;
            }

            // Расчёт процента заполнения профиля
            int percent = filled * 20;
            ProfileTitle = $"👤 Профиль заполнен на {percent}%";
            ProfileText = percent == 100 ? "Всё готово для подбора напарников" : "Заполните профиль и расписание, чтобы совпадения были точнее";

            // Получение входящих и исходящих запросов
            var incoming = await _chat.GetIncomingAsync(user.Id);
            var outgoing = await _chat.GetOutgoingAsync(user.Id);

            // Подсчёт запросов, ожидающих ответа
            int pending = incoming.Count(r => r.Status == RequestStatus.Pending);
            RequestsTitle = pending == 0 ? "📨 Новых запросов нет" : $"📨 Новых запросов: {pending}";
            RequestsText = "Входящие и исходящие заявки";

            // Подсчёт принятых запросов и отображение количества чатов
            int pairs = incoming.Concat(outgoing).Count(r => r.Status == RequestStatus.Accepted);
            ChatsTitle = pairs == 0 ? "💬 Чатов пока нет" : $"💬 Чатов: {pairs}";
            ChatsText = "Переписка с принявшими запрос напарниками";

            // Получение первого результата подбора напарников
            var feed = await _matching.GetFeedAsync(user.Id, 1);

            // Заполнение блока «Напарники» (первая страница ленты, до 20 студентов)
            Partners.Clear();
            foreach (var c in feed.Items) Partners.Add(new CandidateCardVm(c));
            PartnersEmpty = Partners.Count == 0;

            if (feed.TotalCount == 0)
            {
                // Отображение сообщения, если подходящие напарники не найдены
                MatchesTitle = "🤝 Подходящих напарников пока нет";
                MatchesText = "Нужен профиль хотя бы с одним общим предметом";
            }
            else
            {
                // Отображение количества совпадений и процента лучшего результата
                MatchesTitle = $"🤝 Подходящих напарников: {feed.TotalCount}";
                MatchesText = $"Лучшее совпадение - {feed.Items[0].Percent}%";
            }
        });
    }

    // Отправить запрос выбранному студенту
    [RelayCommand]
    private Task SendRequestAsync(CandidateCardVm? card) =>
        ActAsync(card, () => _chat.SendRequestAsync(_session.User!.Id, card!.Card.UserId), $"Запрос студенту «{card?.Nickname}» отправлен");

    // Принять входящий запрос
    [RelayCommand]
    private Task AcceptAsync(CandidateCardVm? card) =>
        ActAsync(card, () => _chat.RespondAsync(_session.User!.Id, card!.Card.RequestId!.Value, true), $"Вы в паре со студентом «{card?.Nickname}»");

    // Отклонить входящий запрос
    [RelayCommand]
    private Task DeclineAsync(CandidateCardVm? card) =>
        ActAsync(card, () => _chat.RespondAsync(_session.User!.Id, card!.Card.RequestId!.Value, false), $"Запрос студента «{card?.Nickname}» отклонён");

    // Открыть чат с принятым напарником
    [RelayCommand]
    private void OpenChat(CandidateCardVm? card)
    {
        if (card?.Card.RequestId is not int requestId || !card.CanOpenChat) return;
        OpenChatRequested?.Invoke(new RequestItem(requestId, card.Card.UserId, card.Nickname, card.Card.Percent,
            RequestStatus.Accepted, DateTime.UtcNow));
    }

    // Общий порядок для кнопок списка: выполнить действие, показать результат, обновить страницу
    private async Task ActAsync(CandidateCardVm? card, Func<Task<Result>> action, string okText)
    {
        if (card is null) return;

        string? error = null;
        await RunAsync(async () =>
        {
            var result = await action();
            if (!result.Success) error = result.Error;
        });

        await LoadAsync();
        if (error is not null) ErrorMessage = error;
        else InfoMessage = okText;
    }

    // Команда перехода в выбранный раздел приложения
    [RelayCommand]
    private void Go(string? key)
    {
        // Проверка ключа и вызов события навигации
        if (!string.IsNullOrEmpty(key)) NavigateRequested?.Invoke(key);
    }
}