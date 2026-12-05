# Учёт заявок на ремонт оборудования

WPF-приложение на .NET 8 с PostgreSQL и Entity Framework Core (Npgsql).

## Открытие в Visual Studio

Откройте HelpDesk.Wpf.sln из этой папки. Стартовый проект — HelpDesk.Wpf.
Для запуска нажмите F5. На этом компьютере global.json и Properties/launchSettings.json указывают на локальный .NET SDK 8.0.428 в папке Codex/work/dotnet8. При переносе проекта на другой компьютер установите .NET SDK 8 и измените эти пути.

## Окна XAML

В HelpDesk.Wpf находятся пары файлов интерфейса и обработчиков.

- MainWindow.xaml и MainWindow.xaml.cs — журнал, фильтры, справочники и отчёты.
- TicketEditor.xaml и TicketEditor.xaml.cs — создание и редактирование заявки.
- TicketWindow.xaml и TicketWindow.xaml.cs — карточка, назначение исполнителя, смена статуса, история и комментарии.
- CatalogEditor.xaml и CatalogEditor.xaml.cs — добавление сотрудника или оборудования.
- ConnectionWindow.xaml и ConnectionWindow.xaml.cs — настройка подключения PostgreSQL.

Разметка, таблицы и шаблоны находятся в XAML. Общие стили объявлены в App.xaml. Для просмотра формы в конструкторе откройте нужный XAML-файл.

## PostgreSQL

Создайте пустую базу helpdesk в pgAdmin и выполните database/schema.sql, затем database/seed.sql.

При первом запуске откроется «Подключение PostgreSQL». Укажите сервер, порт, имя базы, пользователя и пароль. Кнопка «Проверить и подключить» проверяет доступ через EF Core и наличие таблицы заявок. Параметры сохраняются в appsettings.Development.json рядом с собранным приложением. Этот файл исключён из Git.

Чтобы изменить подключение, нажмите «Подключение БД» в главном окне. Также поддерживаются переменная окружения ConnectionStrings__HelpDesk и собственный HelpDesk.Wpf/appsettings.Development.json, который копируется в каталог сборки.

Контекст EF Core находится в HelpDesk.Data/Models/HelpDeskDb.cs. Привязка таблиц задаётся в OnModelCreating, подключение через UseNpgsql — в HelpDesk.Wpf/Session.cs. Доменные модели находятся в HelpDesk.Core/Models/Models.cs. Репозитории сохраняют изменения в PostgreSQL, а смену статуса с историей — в одной транзакции.

В HelpDesk.Data установлены Microsoft.EntityFrameworkCore.Design и Microsoft.EntityFrameworkCore.Tools версии 8.0.11. Для сравнения схемы с автоматически сгенерированными моделями можно выполнить команду из презентации в Консоли диспетчера пакетов Visual Studio.

```powershell
Scaffold-DbContext "Host=localhost;Port=5432;Database=helpdesk;Username=postgres;Password=ВАШ_ПАРОЛЬ" Npgsql.EntityFrameworkCore.PostgreSQL -Project HelpDesk.Data -StartupProject HelpDesk.Data -OutputDir DatabaseModels -Context ScaffoldedHelpDeskContext -NoOnConfiguring
```

Команда создаёт отдельную папку DatabaseModels. Действующее приложение использует контекст HelpDeskDb и доменные модели из HelpDesk.Core.

## Проверка

```powershell
$env:DOTNET_ROOT = (Get-Content global.json | ConvertFrom-Json).sdk.paths[0]
$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
dotnet build HelpDesk.Wpf.sln
dotnet test HelpDesk.Wpf.sln
```

В HelpDesk.Tests.Unit находятся 44 проверки SLA, матрицы переходов и сервиса заявок. Тесты работают без базы данных. Правила переходов и сроки SLA соответствуют заданию. Текущая просрочка учитывает New и InProgress, среднее время решения считается до перехода в Resolved. Время в интерфейсе показано в часовом поясе Windows.