# PeerSync — сервис подбора учебных напарников

# Участники
- Product Owner: Снегирев Даниил
- Scrum Master: Снегирев Даниил, Качкин Максим
- Tech Lead: Качкин Максим, Снегирев Даниил, Некрасов Евгений
- UI/UX: Некрасов Евгений

Настольное приложение на C# / .NET 10 (WPF + MVVM, EF Core, SQL Server).
Учебная практика, группа 9/3-РПО-24/1, 14.12.2026 – 25.12.2026.

## Документация
- ТЗ: `docs/gost/34.602-89_TZ.md`
- Комплект ГОСТ: `docs/gost/README.md`
- Roadmap: `docs/roadmap.md`
- Команда и правила: `docs/team.md`

## Ссылки
Trello: https://trello.com/b/uwEh9KEm/peersync
Slack: https://app.slack.com/t/peersync-workspace/join/k6CqBGTQCW8
Figma: https://www.figma.com/design/KWwxU0dH9d9LQTPFDBBwe4/Untitled?node-id=1-132&t=QYurUD9UlO3U0Ma4-1


## Запуск (Windows 10/11, .NET 10 SDK, SQL Server LocalDB или Express)
1. Клонировать репозиторий и открыть `PeerSync.sln` в Visual Studio.
2. Создать базу миграцией EF Core: `Сервис - Диспетчер пакетов NuGet - Консоль диспетчера пакетов`, выбрать проект по умолчанию `PeerSync` и выполнить `Update-Database`. Миграция лежит в `src/PeerSync/Migrations`
3. В SSMS по очереди выполнить `db/seed.sql` (предметы и цели), `db/seed_users.sql` (группы, администратор, преподаватель) и для демонстрации `db/seed_demo.sql` (тестовые студенты).
4. Если сервер не `(localdb)\MSSQLLocalDB`, скопировать `src/PeerSync/appsettings.example.json` в `appsettings.local.json` и указать свою строку подключения
5. Запустить проект `PeerSync` (F5 или `dotnet run --project src/PeerSync`).
6. Войти: студента создать регистрацией; готовые учётные записи из `db/seed_users.sql`:
   - администратор `admin` / `Admin12345`
   - преподаватель `teacher` / `Teacher12345`
   - студент_1 `student1` / `Student12345`
   - студент_2 `student2` / `Student12345`
   - студент_3 `student3` / `Student12345`

## TCP-чат и тесты

**Чат.** Сообщения сохраняются в БД (история), а доставляются по TCP: первое запущенное окно приложения становится чат-сервером (порт 5050), остальные подключаются к нему. Настройка в `appsettings.json`, секция `Chat`. Для второго компьютера в `Host` укажите IP первого. При первом запуске Windows может спросить разрешение брандмауэра, нужно разрешить. Если TCP недоступен, чат сам переходит на запасной опрос БД раз в 3 секунды.

**Тесты (xUnit).** Папка `tests/PeerSync.Tests`: модульные (`UnitTests`), пользовательский сценарий (`UserScenarioTests`) и интеграционные (`IntegrationTests`). Интеграционные работают с отдельной БД `PeerSync_Tests` в LocalDB, она создаётся миграциями и удаляется после тестов. Запуск: `dotnet test` в папке репозитория или Test Explorer в Visual Studio.
