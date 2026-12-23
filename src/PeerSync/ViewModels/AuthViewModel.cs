using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerSync.Models;
using PeerSync.Services;
namespace PeerSync.ViewModels;

// ViewModel авторизации: вход и регистрация (F-01).
public partial class AuthViewModel : ViewModelBase
{
    // Сервис для выполнения входа и регистрации.
    private readonly IAuthService _auth;

    // Получает сервис авторизации.
    public AuthViewModel(IAuthService auth) => _auth = auth;

    // Событие успешного входа в аккаунт.
    public event Action<UserInfo>? LoggedIn;

    // Событие очистки полей паролей в представлении 
    public event Action? PasswordsCleared;

    // Определяет режим работы: регистрация или вход.
    // При изменении обновляются заголовки и тексты кнопок.
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title), nameof(Subtitle), nameof(SubmitText), nameof(SwitchText))]
    private bool _isRegisterMode;

    // Электронная почта пользователя.
    [ObservableProperty] private string _email = "";

    // ФИО при регистрации вводится тремя полями.
    [ObservableProperty] private string _lastName = "";
    [ObservableProperty] private string _firstName = "";
    [ObservableProperty] private string _middleName = "";

    // Склеивает фамилию, имя и отчество в одну строку (в БД хранится одним полем FullName).
    public static string JoinFullName(string last, string first, string middle) =>
        string.Join(" ", new[] { last, first, middle }.Select(x => (x ?? "").Trim()).Where(x => x.Length > 0));

    // Пароль
    public string Password { get; set; } = "";

    // Подтверждение пароля при регистрации.
    public string ConfirmPassword { get; set; } = "";

    // Заголовок формы в зависимости от выбранного режима.
    public string Title => IsRegisterMode ? "✨ Создать аккаунт" : "👋 С возвращением!";

    // Подзаголовок формы в зависимости от режима.
    public string Subtitle => IsRegisterMode ? "Заполните данные для нового аккаунта" : "Войдите в свой аккаунт PeerSync";

    // Текст основной кнопки формы.
    public string SubmitText => IsRegisterMode ? "Создать аккаунт" : "Войти";

    // Текст кнопки переключения между входом и регистрацией.
    public string SwitchText => IsRegisterMode ? "Уже есть аккаунт? Войти" : "Нет аккаунта? Зарегистрироваться";

    // Переключает режим между входом и регистрацией.
    [RelayCommand]
    private void ToggleMode()
    {
        IsRegisterMode = !IsRegisterMode;
        ErrorMessage = null;

        // Очищает пароли при переключении режима.
        Password = "";
        ConfirmPassword = "";
        PasswordsCleared?.Invoke();
    }

    // Выполняет регистрацию или вход в аккаунт.
    [RelayCommand]
    private async Task SubmitAsync()
    {
        await RunAsync(async () =>
        {
            // Переменная для хранения результата авторизации.
            Result<UserInfo> result;

            if (IsRegisterMode)
            {
                // Проверяет совпадение пароля и его подтверждения.
                if (Password != ConfirmPassword)
                {
                    ErrorMessage = "Пароли не совпадают.";
                    return;
                }

                // Фамилия и имя обязательны, отчество нет.
                if (string.IsNullOrWhiteSpace(LastName)) { ErrorMessage = "Введите фамилию."; return; }
                if (string.IsNullOrWhiteSpace(FirstName)) { ErrorMessage = "Введите имя."; return; }

                // Создаёт новый аккаунт через сервис авторизации.
                result = await _auth.RegisterAsync(Email, JoinFullName(LastName, FirstName, MiddleName), Password);
            }
            else
            {
                // Выполняет вход по электронной почте и паролю.
                result = await _auth.LoginAsync(Email, Password);
            }

            // Показывает ошибку, если авторизация не удалась.
            if (!result.Success)
            {
                ErrorMessage = result.Error;
                return;
            }

            // Очищает пароли после успешной авторизации.
            Password = "";
            ConfirmPassword = "";
            PasswordsCleared?.Invoke();

            // Передаёт данные пользователя через событие успешного входа.
            LoggedIn?.Invoke(result.Value!);
        });
    }
}