# CrossApp

Наскрізний проєкт з крос-платформного програмування.

**Предметна область:** Бібліотека.   
**Сутності:** Book (Видання), BookCopy (Примірник), Reader (Читач), Loan(Видача).  
**Призначення:** облік видач примірників книг читачам.  

**Структура Solution**
```text
CrossApp/
├── .editorconfig            стиль коду і рівні правил аналізаторів (ЛР13)
├── .gitattributes           LF у репозиторії для всіх текстових файлів
├── .dockerignore, Dockerfile, docker-compose.yml, .env.example   контейнеризація (ЛР14)
├── Directory.Build.props    спільні налаштування всіх csproj (ЛР13)
├── CrossApp.sln
├── README.md
├── data/                    файли для Cli і приклади тіл запитів до Api
├── docs/                    зображення для README
├── src/
│   ├── Core/                домен, інтерфейси сховищ, доменні винятки, сервіси
│   ├── Infrastructure/      EF Core: AppDbContext, міграції, EfAsyncCatalogStore
│   ├── Contracts/           DTO HTTP-контракту (BookDto, SaveBookRequest, PagedResponse)
│   ├── Api/                 Minimal API, валідація, мапінг, ProblemDetails, DI
│   ├── Cli/                 консольний клієнт
│   └── Web/                 Blazor-клієнт (+ Dockerfile для compose)
└── tests/
    ├── Core.Tests/
    ├── Infrastructure.Tests/
    ├── Api.Tests/
    └── Web.Tests/
```

## Архітектура

```text
Core            не посилається на жоден наш проєкт і жоден пакет NuGet
Infrastructure  -> Core (+ EF Core Sqlite)
Contracts       не посилається ні на що
Api             -> Core, Infrastructure, Contracts (склеює інтерфейси з реалізаціями в DI)
Cli             -> Core, Infrastructure (команда db-import пише в ту саму БД)
Web             -> Contracts, з Api спілкується лише через HTTP
Core.Tests      -> Core;  Infrastructure.Tests -> Infrastructure
Api.Tests       -> Api;   Web.Tests -> Web
```

Залежності спрямовані всередину, до `Core`. `Core` оголошує абстракції (`IAsyncCatalogStore`, `IBookStore`, `ICatalogExporter`, `INotificationSink`), а реалізації лежать зовні: `Infrastructure/EfAsyncCatalogStore`, `Cli/Notifications/FileSink`. Хто з ким працює, вирішує composition root: `src/Api/Program.cs` (`AddScoped<IAsyncCatalogStore, EfAsyncCatalogStore>()`) і `src/Cli/Program.cs`. Бізнес-правила живуть у `Core`: інваріанти книги в `Core/Domain/Book.Create`, правило «примірник не видається, якщо вже на руках» у `Core/Domain/BookCopy.Issue`, ліміт активних видач у `Core/Domain/LoanService.IssueBook`. Api лише перекладає `DomainException` у 409, а порушений інваріант (`ArgumentException` з `Core`) у 400. Перевірка: `dotnet list src/Core/Core.csproj package` і `dotnet list src/Core/Core.csproj reference` нічого не показують, а `tests/Core.Tests/ArchitectureTests` падає, якщо `Core` почне посилатися на EF Core, ASP.NET Core або на зовнішні проєкти.

## Запуск
```
dotnet build  
dotnet run --project src/Cli  
dotnet run --project src/Cli -- "data/missing.csv"  
```
**ЛР5: вибір сховища**
```
dotnet run --project src/Cli                         # InMemoryBookStore, дані зникають після виходу
dotnet run --project src/Cli -- --file               # FileBookStore, дані накопичуються в data/library.json
dotnet run --project src/Cli -- --cache              # CachingBookStore поверх InMemoryBookStore
dotnet run --project src/Cli -- --file --cache       # CachingBookStore поверх FileBookStore
dotnet run --project src/Cli -- --factory --file     # той самий вибір, але через StoreFactory
```
Файл `data/library.json` створюється поруч зі зібраним застосунком: `src/Cli/bin/Debug/net10.0/data/library.json`.

**ЛР6: події**
```
dotnet run --project src/Cli                                   # події в консолі та в logs/app.log
dotnet run --project src/Cli -- --file --cache                 # те саме поверх FileBookStore з кешем
dotnet run --project src/Cli -- --import data/sample.csv       # файл для звіту про пропущені рядки (Action<string>)
```
Лог створюється кодом поруч зі зібраним застосунком: `src/Cli/bin/Debug/net10.0/logs/app.log` (і `logs/sink.log` для додаткового завдання 1). Рядки дописуються, кожен запуск починається з `--- запуск ... ---`.
## Публікація застосунку
**Self-contained публікація під Windows**
```
dotnet publish src/Cli -c Release -r win-x64 --self-contained true -o ./publish/self-contained
```
**Framework-dependent публікація під Windows**
```
dotnet publish src/Cli -c Release -r win-x64 --self-contained false -o ./publish/framework-dependent
```
**Self-Contained публікація під лінукс**
```
dotnet publish src/Cli -c Release -r linux-x64 --self-contained true -o ./publish/linux-x64
```

## Порівняння публікацій

| RID | Режим | Розмір |Потрібен встановлений runtime |
| --- | --- | --- | --- |
| win-x64 | self-contained | ~70.50 МБ | Ні |
| win-x64 | framework-dependent | ~0.20 МБ (208 КБ) | Так |
| linux-x64 | self-contained | ~70.51 МБ | Ні |

Framework-dependent містить лише скомпільований код застосунку та залежності, тому потребує встановленого в системі .NET Runtime.

Self-contained містить код застосунку разом із повним середовищем виконання .NET, тому працює автономно на цільовій ОС без попередньо встановленого .NET.

## Середовище
.NET SDK 10.0.11, Windows 11 x64  

### Опис доменної моделі
* **BookCopy** - сутність, що інкапсулює фізичний стан примірника книги (`Id`, `Isbn`, стан видачі `IsIssued`). Зміна стану можлива виключно через методи `Issue()` та `Return()`.  
* **Loan** - сутність, що фіксує процес видачі книги читачеві (`Id`, `BookCopyId`, `ReaderId`, `IssuedOn`, `ReturnedOn`, `Status`).  
* **DTO vs Domain**: типи DTO (`BookCopyDto`, `LoanDto`) використовуються суто для передачі даних, тоді як сутності домену захищають бізнес-правила та забороняють створення чи переведення об'єкта в некоректний стан. Створення реалізовано через приватні конструктори та статичні фабричні методи `Create` / `Open`.  

### Реалізовані інваріанти  

1. **Обов'язковість рядкових ідентифікаторів** (`ArgumentException`):  Поля `Id`, `Isbn` у `BookCopy` та `Id`, `ReaderId` у `Loan` не можуть бути порожніми або складатись лише з пробілів.  
2. **Неможливість повторної видачі** (`InvalidOperationException`): Якщо примірник має статус `IsIssued == true`, повторна спроба викликати `BookCopy.Issue()` або відкрити нову видачу `Loan.Open` заборонена.  
3. **Неможливість повернення не виданого примірника** (`InvalidOperationException`): Не можна викликати `BookCopy.Return()`, якщо примірник уже має статус `IsIssued == false`.  
4. **Хронологічна послідовність дат** (`ArgumentOutOfRangeException`): Дата повернення книги (`ReturnedOn`) не може передувати даті видачі книги (`IssuedOn`).  
5. **Неможливість модифікації завершеної видачі** (`InvalidOperationException`): Повторна спроба викликати `Close()` на вже закритій видачі заборонена. 

### Додаткові інваріанти та правила

1. **Обмеження на кількість активних видач читача** (`InvalidOperationException`): Доменний сервіс `LoanService` забороняє видачу примірника читачеві, якщо в нього вже відкрито 5 активних позик.  
2. **Контроль переходів статусів видачі** (`InvalidOperationException`): Зміна життєвого циклу через `LoanStatus` регулюється `switch expression`: перехід із закритого стану (`Returned` / `Lost`) назад у статус `Active` є неможливим.   

## Сервісний шар і сховища (ЛР5)

**Головна сутність:** `BookCopy` (примірник книги). Сховище тримає видання і примірники в одному списку DTO: кожен `BookCopyDto` містить і дані видання (`Isbn`, `Title`), і стан примірника (`Id`, `IsIssued`).

**Контракт `IBookStore`** (лише те, що потрібно сервісу):
* `List()` — показати всі примірники; повертає `IReadOnlyList`, щоб зовнішній код не змінював сховище в обхід `Add/Update/Remove`.
* `GetById(id)` — знайти примірник; `BookCopy?`, бо запису може не бути.
* `Add(item)` — додати новий примірник; сховище перевіряє лише унікальність id.
* `Update(item)` — зберегти зміну стану після `Issue()` / `Return()`.
* `Remove(id)` — списати примірник; `bool` показує, чи був такий запис.

**Дві реалізації:**
* `InMemoryBookStore` — `Dictionary` в пам'яті, початкові дані (18 примірників із `SampleData`) передаються через конструктор. Після виходу з програми дані зникають.
* `FileBookStore` — той самий контракт, інша механіка: кеш у пам'яті, ліниве завантаження файлу при першому зверненні, запис на диск після кожної зміни. Формат — JSON-масив `BookCopyDto`; мапінг робить `BookCopy.FromDto` / `ToDto`, тому формат файлу не диктує форму домену. Кирилиця у файлі екранується як `\u0410…` — це штатна поведінка `System.Text.Json`.

**Сервіс `LendingService`** приймає `IBookStore` у конструкторі й не знає, де лежать дані. Операції: `AddBook`, `IssueCopy`, `ReturnCopy`, `All`, `Find`, `Search`.

**Схема залежностей:**
```text
Cli (Program.cs) → LendingService → IBookStore → InMemoryBookStore | FileBookStore
                                              ↖ CachingBookStore (декоратор над будь-якою реалізацією)
```

**Composition root** (`src/Cli/Program.cs`) — єдине місце з конкретними класами:
```csharp
bool useFile = args.Contains("--file");
string dataPath = Path.Combine(AppContext.BaseDirectory, "data", "library.json");
IBookStore store = useFile
    ? new FileBookStore(dataPath)
    : new InMemoryBookStore(SampleData.BookCopies());
var service = new LendingService(store);
```
`Microsoft.Extensions.DependencyInjection` не підключено: залежності передаються вручну через `new`.

**Сценарій відмови:** видача / повернення неіснуючого id, додавання примірника з уже наявним id, повторна видача — винятки перехоплюються в `Cli` і друкуються зрозумілим текстом.

**Що зміниться з БД (ЛР11):** з'явиться ще одна реалізація, наприклад `EfBookStore : IBookStore` поверх `DbContext`, і в composition root зміниться один рядок `new ...`. `BookCopy`, `IBookStore` і `LendingService` залишаться без змін.

## Доменні події (ЛР6)

**Що вважається подією:** кожна успішна зміна стану фонду бібліотеки.
* `BookAdded` — у фонд додано новий примірник (`LendingService.AddBook`).
* `CopyIssued` — примірник видано читачу (`IssueCopy(id, readerId, loanDays = 14)`); у події є `ReaderId` і `DueDate`.
* `CopyReturned` — примірник повернули (`ReturnCopy`).

Пошук і перегляд (`Find`, `All`, `Search`) стан не змінюють, тому подій не дають.

**Дані події** (`Core/Events/LibraryChangedEventArgs.cs`, нащадок `EventArgs`): `CopyId`, `Kind`, `Title`, `ReaderId?`, `DueDate?`, `At`.

**Оголошення і підняття** (`Core/Services/LendingService.cs`):
```csharp
public event EventHandler<LibraryChangedEventArgs>? Changed;

private void OnChanged(BookCopy copy, LibraryChangeKind kind, string? readerId = null, DateOnly? dueDate = null)
{
    var change = new LibraryChangedEventArgs(copy.Id, kind, copy.Title, readerId, dueDate);
    Changed?.Invoke(this, change);
    foreach (var sink in _sinks)
        sink.Notify(change);
}
```
`OnChanged` викликається останнім рядком кожної змінюючої операції, після `copy.Issue()` / `copy.Return()` і `_store.Update(...)`. Якщо інваріант кинув виняток, до `OnChanged` справа не доходить, і повідомлення немає.

**Підписники в Cli** (`src/Cli/Program.cs`):
1. Локальний метод `OnLibraryChanged` — друкує рядок у консоль і дописує його в `logs/app.log`. Запис у файл обгорнутий у `try/catch`, щоб збій логування не зламав операцію.
2. Лямбда-лічильник `service.Changed += (_, _) => changes++;` — замикання над локальною змінною `changes`.
3. Тимчасовий `orderProbe`, збережений у змінну, показує порядок виклику (1 → 2 → 3) і відписується через ту саму змінну.

**Відписка:** `service.Changed -= OnLibraryChanged;` після цього `ReturnCopy` виконується, стан змінюється, але рядка в консолі та в лозі немає; лічильник збільшується на 1.

**Хто підписується далі:** зараз консоль і файл; на ЛР10 — логер проєкту Api; на ЛР12 — компонент Blazor, який оновлюватиме таблицю; на ЛР8 — тест, що перевіряє, що операція дала подію.

**Перевірки:** у `src/Core` немає `Console` і `logs` (пошук нічого не знаходить); подія оголошена як `event`, а не публічне поле делегата; `Func<BookCopy, bool>` у `LendingService.Search` для випадку, коли потрібно отримати значення.

## Звіти через LINQ (ЛР7)

Уся логіка звітів лежить у `src/Core/Reports/ReportService.cs`. Методи приймають `IEnumerable<T>` (примірники, видачі, читачів), а повертають `IReadOnlyList<DTO>` або один DTO-підсумок. `Product`/`BookCopy` назовні не віддається. У `src/Cli` (`Program.cs` і `Reports/ReportCommands.cs`) немає жодного `Where` чи `GroupBy`, лише виклики `ReportService` і вивід.

| Метод | Питання | Оператори | DTO |
|---|---|---|---|
| `TopReaders(loans, n)` | хто з читачів брав найбільше книжок? | `GroupBy`, `Select`, `TopBy` (`OrderByDescending` + `ThenBy` + `Take`) | `ReaderLoanLine` |
| `Overdue(loans, today)` | які видачі прострочені (`DueOn < today`)? | `Where`, `Select`, `OrderByDescending`, `ThenBy` | `OverdueLine` |
| `ByGenre(copies)` | як фонд розподілений за жанрами? | `GroupBy` (`OrdinalIgnoreCase`), `Select`, `Count`, `Distinct`, `OrderByDescending`, `ThenBy` | `GroupSummary` |
| `Totals(copies)` | скільки примірників і видань, середня і максимальна кількість примірників на видання? | `ToList`, `GroupBy`, `Count`, `Average`, `Max` | `LibraryTotals` |
| `ScarceEditions(copies, threshold)` | яких видань не вистачає (доступних < N)? | `GroupBy`, `Select`, `Where`, `OrderBy`, `ThenBy` | `EditionLine` |
| `TopEditions(copies, n)` | яких видань найбільше примірників? | `GroupBy`, `Select`, `TopBy` | `EditionLine` |

Для «Бібліотеки» у `Loan` з'явився термін повернення `DueOn` (`Loan.Open(..., loanDays = 14)`, у `LoanDto` необов'язкове поле `DueOn`) і метод `IsOverdue(today)`, а у `BookCopy` — необов'язковий `Genre`. `SampleData` має 20 примірників у 5 жанрах, 6 читачів і 17 видач (3 з них прострочені). Дати видач рахуються від сьогоднішнього дня, тому прострочені видачі є в будь-який день запуску.

```
dotnet run --project src/Cli -- report-top            # топ-5 читачів (--n 3 змінює розмір)
dotnet run --project src/Cli -- report-overdue
dotnet run --project src/Cli -- report-genres
dotnet run --project src/Cli -- report-sum
dotnet run --project src/Cli -- report-low            # видання без доступних примірників (--n 2 змінює поріг)
dotnet run --project src/Cli -- report-editions
dotnet run --project src/Cli -- report-deferred       # демо відкладеного виконання
dotnet run --project src/Cli -- report-all            # усі звіти поспіль
dotnet run --project src/Cli -- report-sum --empty    # порожнє джерело: без винятку, нулі
```
Без команди запускається сценарій ЛР5–6, як і раніше. Прапорці `--file`, `--cache`, `--n`, `--import` не сприймаються як назва звіту (`ReportCommands.ParseCommand` пропускає їх разом зі значенням).

**Топ-N стабільний:** після основного ключа завжди йде `ThenBy` за унікальним id (`StringComparer.Ordinal`). У R-002 і R-003 по 4 видачі, і вони завжди виходять саме в порядку R-002, R-003.

**Порожнє джерело:** `Totals` спершу робить `ToList()` і для `Count == 0` повертає `LibraryTotals.Empty`, бо `Average` і `Max` на порожній послідовності кидають `InvalidOperationException`. Решта звітів на порожньому джерелі просто повертають порожній список.

### Коли виконується запит (відкладене виконання)

`DeferredExecutionDemo.Run` (`src/Core/Reports/DeferredExecutionDemo.cs`, команда `report-deferred`) бере локальну копію `service.All().ToList()` і будує `var query = source.Where(c => !c.IsIssued)`. У цей момент предикат не викликався жодного разу (лічильник = 0): `Where` лише створює об'єкт-запит, який пам'ятає джерело й умову. Запит виконується, коли його перебирають, тобто в кожному виклику `Count()` чи `ToList()`, і щоразу заново проходить поточний вміст `source`. Тому перший `Count()` дає **15** доступних примірників, а після `source.Add(...)` другий `Count()` дає **16**: це той самий запит, але джерело вже інше. `ToList()` один раз виконує запит і копіює результат, тож після `source.Clear()` у знімку лишається **16**, а сам запит повертає **0**. Предикат за всю демонстрацію викликався 62 рази (20 + 21 + 21 + 0). Саме тому всі методи `ReportService` закінчуються `ToList()`: Cli отримує готовий список і не перезапускає запит (а з `FileBookStore` — не перечитує файл).

## Асинхронний імпорт, скасування, доменні винятки, тести (ЛР8)

**Що стало асинхронним.** Лише операції з файлом каталогу: `ICatalogImporter.LoadAsync` / `StreamAsync` (`src/Core/Abstractions/ICatalogImporter.cs`) і їх реалізація `JsonCatalogImporter` (`src/Core/Storage/JsonCatalogImporter.cs`): `FileStream(..., useAsync: true)` + `JsonSerializer.DeserializeAsync`, без `Task.Run`. Сервіс отримав `LendingService.ImportAsync(importer, path, ct)` (імпортер приходить параметром, для кожного доданого примірника піднімається `BookAdded`, наявні id пропускаються, тому повторний імпорт дає 0). `IBookStore`, `LendingService.AddBook/IssueCopy/ReturnCopy` і звіти лишились синхронними: це робота в пам'яті без очікування, асинхронне сховище з'явиться разом з EF Core (ЛР11).

**Скасування.** Токен іде ланцюжком `Cli (cts.Token) → LendingService.ImportAsync → importer.LoadAsync → DeserializeAsync`, а в обох циклах (розбір записів і додавання у сховище) стоїть `ct.ThrowIfCancellationRequested()`. У Cli: `Console.CancelKeyPress` (Ctrl+C) викликає `cts.Cancel()`, `--cancel-after <мс>` викликає `cts.CancelAfter(...)`. `catch (OperationCanceledException)` стоїть першим і друкує «Імпорт скасовано.».

**Помилки.** `Core/DomainException` — порушення бізнес-правила: примірник уже видано, повернення невиданого, примірника немає у сховищі, дубль id, ліміт 5 видач, неприпустимий перехід стану видачі, поганий запис у файлі імпорту («Запис 4: ISBN не може бути порожнім»). `ArgumentException` / `ArgumentOutOfRangeException` лишились для неправильних аргументів методу (порожній читач, `loanDays <= 0`). Технічна помилка формату JSON загортається у `Core/StorageException` з початковим `JsonException` в `InnerException`; `FileNotFoundException` не загортається.

```
dotnet run --project src/Cli -- import                                      # Імпортовано записів: 17
dotnet run --project src/Cli -- import --delay 200 --cancel-after 1500      # Імпорт скасовано.
dotnet run --project src/Cli -- import --delay 200                          # під час імпорту натиснути Ctrl+C
dotnet run --project src/Cli -- import --path data/catalog-broken.json      # Дані відхилено: Запис 4: ...
dotnet run --project src/Cli -- import --path data/catalog-malformed.json   # Технічна помилка: ... InnerException: JsonException
dotnet run --project src/Cli -- import --path data/none.json                # Файл не знайдено
dotnet run --project src/Cli -- --file import                               # у FileBookStore, вдруге 0
```
`--delay <мс>` загортає імпортер у `Cli/Import/SlowCatalogImporter` (затримка `Task.Delay(..., ct)` на кожен запис), щоб імпорт тривав кілька секунд і скасування було видно.

**Тести.** Проєкт `tests/Core.Tests` (xUnit, net10.0) посилається лише на `src/Core`. Сховище в тестах — `InMemoryBookStore`, набір даних — `TestData.Items()` у самому проєкті тестів; диск використовують лише тести з тимчасовим файлом у `Path.GetTempPath()`, який видаляється у `finally`.

```
dotnet test
dotnet test --collect:"XPlat Code Coverage"
```

| Тест | Що перевіряє | Очікуваний результат |
|---|---|---|
| `IssueCopy_WhenAlreadyIssued_ThrowsDomainException_AndKeepsState` | повторна видача | `DomainException` «уже видано», стан і події без змін |
| `ReturnCopy_WhenNotIssued_ThrowsDomainException_AndRaisesNothing` | повернення невиданого примірника | `DomainException`, 0 подій |
| `IssueCopy_WithNonPositiveLoanDays_...` (Theory 0, -3) | неправильний аргумент | `ArgumentOutOfRangeException`, примірник не виданий |
| `IssueCopy_WithUnknownId_ThrowsDomainException` | неіснуючий примірник | `DomainException` |
| `AddBook_RaisesChangedExactlyOnce` | подія ЛР6 | рівно одна подія `BookAdded` з id примірника |
| `IssueThenReturn_RaisesEventsInOrder_WithReaderOnIssue` | порядок і вміст подій | `CopyIssued`, `CopyReturned`, читач і дата повернення |
| `ScarceEditions_CountsOnlyBelowThreshold` (Theory 0/1/2/3) | звіт дефіциту на 4 порогах | 0, 1, 2, 4 видання |
| `TopEditions_IsDeterministic_TieBrokenByIsbn` | детермінований топ-N | `978-BIG`, `978-MID`, `978-ZED` |
| `Totals_CountsCopiesEditionsAndIssued` / `Totals_OfEmptySource_...` | підсумки | 8/4/2.0/3/3 і `LibraryTotals.Empty` без винятку |
| `Overdue_SortsByDaysOverdue_AndSkipsClosedLoans` | прострочені видачі | `L-2` (6 днів), `L-1` (2 дні), закрита не потрапляє |
| `Loan...` (5 тестів) | стан видачі, ліміт 5 видач | `DomainException` і незмінний стан |
| `ImportAsync_WhenAlreadyCancelled_Throws` | скасований заздалегідь токен | `OperationCanceledException` |
| `ImportAsync_AddsOnlyNewCopies_AndRaisesEventPerAddedCopy` | ідемпотентність імпорту | 2 додано, 2 події |
| `LoadAsync_WithInvalidRecord_...` | тимчасовий файл із поганим записом | `DomainException` «Запис 2: ...», inner `ArgumentException` |
| `LoadAsync_WithMalformedJson_...` | тимчасовий файл із битим JSON | `StorageException`, inner `JsonException` |

## Шляхи, JSON, конфігурація, secrets (ЛР9)

**Шляхи.** У `src` немає жодного абсолютного шляху (`git grep -n -F "C:\\" -- src`, `"/home/"`, `"\\"` дають порожньо). Усі шляхи будуються через `Path.Combine`, а базовий каталог задається явно: файл даних рахується від `AppContext.BaseDirectory` (каталог зі зібраним застосунком), тому запуск з кореня рішення і з `src/Cli` дає той самий файл. У профілі Production дані лежать у `Environment.SpecialFolder.LocalApplicationData/CrossApp/data`.

**Конфігурація.** Пакети стоять лише в `src/Cli`, Core знає тільки про класи налаштувань `Core/Configuration/AppOptions` (`StorageOptions`, `LoggingOptions`, `LibraryOptions`) і `AppOptionsValidator`. Порядок джерел у `Cli/Configuration/AppConfiguration`, кожне наступне перекриває попереднє:

```
appsettings.json → appsettings.{Environment}.json → user-secrets → змінні CROSSAPP_* → CROSSAPP_DATA_PATH → командний рядок
```

Профіль обирає змінна `CROSSAPP_ENVIRONMENT` (типово `Development`).

| Профіль | Logging:MinimumLevel | Де лежать дані | Library:LoanDays |
|---|---|---|---|
| Development | Debug, видно рядки `[dbg]` | `src/Cli/bin/Debug/net10.0/data/library.json` | 14 |
| Production | Warning | `LocalApplicationData/CrossApp/data/library.json` | 21 |

| Ключ | Типово | Змінна середовища | Командний рядок |
|---|---|---|---|
| `EnvironmentName` | Development | `CROSSAPP_EnvironmentName` | `--EnvironmentName=...` |
| `Logging:MinimumLevel` | Information (Debug у Development) | `CROSSAPP_Logging__MinimumLevel` | `--Logging:MinimumLevel=Warning` |
| `Storage:DataPath` | data | `CROSSAPP_Storage__DataPath` або `CROSSAPP_DATA_PATH` | `--data-path=...` |
| `Storage:FileName` | library.json | `CROSSAPP_Storage__FileName` | `--file-name=...` |
| `Storage:Format` | json | `CROSSAPP_Storage__Format` | `--format=csv` |
| `Storage:UseLocalAppData` | false (true у Production) | `CROSSAPP_Storage__UseLocalAppData` | `--Storage:UseLocalAppData=true` |
| `Library:LoanDays` | 14 (21 у Production) | `CROSSAPP_Library__LoanDays` | `--Library:LoanDays=30` |
| `Integration:ApiKey` | немає, лише user-secrets або env | `CROSSAPP_Integration__ApiKey` | не використовується |

**Команди.**

```
dotnet run --project src/Cli -- config      # профіль, каталоги, файл даних, таблиця ключів і джерел
dotnet run --project src/Cli -- export      # уся колекція у JSON, атомарний запис .tmp + File.Move
dotnet run --project src/Cli -- load        # імпорт колекції з JSON через FileBookStore
dotnet run --project src/Cli -- load --path data/catalog-malformed.json   # Технічна помилка: ... пошкоджено
dotnet run --project src/Cli -- --file import                             # імпорт каталогу у файл із конфігурації
```

**Перевизначення шляху.**

PowerShell:
```powershell
$env:CROSSAPP_DATA_PATH = "$env:TEMP\crossapp-data"
dotnet run --project src/Cli -- export
Remove-Item Env:CROSSAPP_DATA_PATH
$env:CROSSAPP_ENVIRONMENT = "Production"
$env:CROSSAPP_Storage__DataPath = "D:\crossapp"
```

bash:
```bash
CROSSAPP_DATA_PATH=/tmp/crossapp-data dotnet run --project src/Cli -- export
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -- config
export CROSSAPP_Storage__DataPath=$HOME/crossapp
```

**Secret.** `Cli.csproj` містить лише `UserSecretsId`, саме значення записується поза репозиторієм:

```
dotnet user-secrets set "Integration:ApiKey" "local-dev-key" --project src/Cli
dotnet user-secrets list --project src/Cli
```

Windows: `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`, Linux і macOS: `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`. Програма друкує лише `ApiKey: присутній, довжина 13`. На сервері замість user-secrets використовується змінна `CROSSAPP_Integration__ApiKey`.

**JSON.** `Core/Storage/CatalogJson.Options`: `WriteIndented`, `PropertyNamingPolicy = CamelCase`, `PropertyNameCaseInsensitive`, `Encoder = UnsafeRelaxedJsonEscaping`, тому у файлі `"title": "Кобзар"`, а не `\u041A...`. `FileBookStore` пише через `AtomicFile.WriteAllText` (`library.json.tmp`, потім `File.Move(..., overwrite: true)`), при читанні кожен запис проходить `BookCopy.FromDto`, битий JSON дає `StorageException`, поганий запис дає `DomainException` з номером запису.

## Minimal API: CRUD над Core, валідація, OpenAPI (ЛР10)

Поряд із `src/Cli` з'явилась друга точка входу `src/Api` (ASP.NET Core Minimal API, `net10.0`). Обидві використовують той самий `Core`, а `Core` не має жодного посилання на ASP.NET. Варіант домену: бібліотека, ресурс `/api/v1/books` з полями `isbn, title, author, year, copies`.

**Що додано.**

* `Core/Domain/Book` з фабрикою `Book.Create` (інваріанти: непорожні рядки, назва до 200, автор до 100, рік від 1450 до поточного, примірників від 1 до 1000).
* `Core/Abstractions/ICatalogStore` і `Core/Storage/InMemoryCatalogStore` (потокобезпечне, `lock`, унікальний ISBN, порушення дає `DomainException`).
* `Core/Services/CatalogService` (`Find` з фільтром за автором, пошуком і пагінацією, `Create`, `Replace`, `Delete`).
* `Api/Contracts`: `BookDto` (вихідний), `SaveBookRequest` (вхідний), `PagedResponse<T>`, `BookListQuery`, мапінг `BookMapping.ToDto()`.
* `Api/Endpoints/BookEndpoints`: п'ять маршрутів через `MapGroup("/api/v1/books")` і `TypedResults`.
* `Api/Validation`: валідатори FluentValidation і `ValidationFilter<T>` через `AddEndpointFilter`.
* `Api/Errors`: `DomainExceptionHandler` (409) і `BadRequestExceptionHandler` (400 на нерозібране тіло).
* `Api/Api.http`, `Api/Properties/launchSettings.json`, `data/api/*.json` з тілами запитів, `tests/Api.Tests`.

**Запуск.** Порт зафіксовано в `src/Api/Properties/launchSettings.json`: `http://localhost:5080`, профіль `Development`.

```
dotnet run --project src/Api
dotnet run --project src/Api --urls http://localhost:5080
```

У Development доступні `http://localhost:5080/openapi/v1.json` і `http://localhost:5080/scalar/v1`. У Production обидва дають 404:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Production"; dotnet run --project src/Api --no-launch-profile --urls http://localhost:5080
```

**Маршрути.**

| Метод | Шлях | Тіло | Коди відповідей |
|---|---|---|---|
| GET | `/api/v1/books?author=&search=&page=1&pageSize=20` | немає | 200 `{ items, total, page, pageSize }`, 400 |
| GET | `/api/v1/books/{id}` | немає | 200 `BookDto`, 404 |
| POST | `/api/v1/books` | `SaveBookRequest` | 201 `BookDto` + `Location`, 400, 409, 415 |
| PUT | `/api/v1/books/{id}` | `SaveBookRequest` | 200 `BookDto`, 400, 404, 409 |
| DELETE | `/api/v1/books/{id}` | немає | 204, 404 |
| GET | `/health` | немає | 200 `{ status: "ok" }` |

Помилки повертаються як `application/problem+json` (RFC 9457). 400 від валідації містить словник `errors` з полями. Невідомий виняток дає 500 без тексту винятку і stack trace.

**curl.** bash:

```bash
curl -i -X POST http://localhost:5080/api/v1/books -H "Content-Type: application/json" \
  -d '{"isbn":"978-966-03-9999-1","title":"Земля","author":"Ольга Кобилянська","year":2021,"copies":3}'
curl -i http://localhost:5080/api/v1/books/<id>
curl -i -X PUT http://localhost:5080/api/v1/books/<id> -H "Content-Type: application/json" --data-binary @data/api/book-update.json
curl -i -X DELETE http://localhost:5080/api/v1/books/<id>
curl -i "http://localhost:5080/api/v1/books?author=martin&page=1&pageSize=1"
curl -i -X POST http://localhost:5080/api/v1/books -H "Content-Type: application/json" -d '{"isbn":"","title":"X","author":"","year":3000,"copies":-1}'
```

PowerShell (`curl.exe`, бо `curl` у Windows PowerShell 5.1 це `Invoke-WebRequest`):

```powershell
curl.exe -i -X POST http://localhost:5080/api/v1/books -H 'Content-Type: application/json' --data-binary '@data/api/book-new.json'
curl.exe -i -X POST http://localhost:5080/api/v1/books -H 'Content-Type: application/json' --data-binary '@data/api/book-invalid.json'
```

Очікувано:

```
HTTP/1.1 201 Created
Location: /api/v1/books/937f7d82
{"id":"937f7d82","isbn":"978-966-03-9999-1","title":"Земля","author":"Ольга Кобилянська","year":2021,"copies":3}

HTTP/1.1 400 Bad Request
Content-Type: application/problem+json
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,
 "errors":{"Isbn":["ISBN обов'язковий."],"Author":["Автор обов'язковий, до 100 символів."],"Year":["Рік видання має бути від 1450 до 2026."],"Copies":["Кількість примірників має бути від 1 до 1000."]}}
```

У VS Code є задачі `ЛР10: ...` (Terminal → Run Task): спочатку `ЛР10: api`, потім `ЛР10: CRUD цикл`, `ЛР10: curl POST`, `ЛР10: curl 400`, `ЛР10: 400 на тілі`, `ЛР10: 409 і 500`, `ЛР10: пошук і пагінація`, `ЛР10: Scalar`.

**DI.** `ICatalogStore` зареєстровано як Singleton (один каталог у пам'яті на весь процес, тому всередині `lock`), `CatalogService` як Scoped (новий на кожен HTTP-запит, легкий і без стану), валідатори FluentValidation як Scoped. Обробники отримують `ICatalogStore` або `CatalogService` параметром делегата. На ЛР11 зміниться лише реєстрація `ICatalogStore` (EF Core і SQLite, Scoped разом з `DbContext`), маршрути і JSON лишаться тими самими.

**DTO.** Назовні віддається лише `BookDto`, доменний `Book` у JSON не потрапляє. Поля JSON у camelCase, кирилиця без `\u` екранування (`UnsafeRelaxedJsonEscaping`).

## EF Core + SQLite: міграції, зв'язок 1:N (ЛР11)

Сховище каталогу `/api/v1/books` перенесено з пам'яті в SQLite. Маршрути, `BookDto` і формат JSON не змінились, змінились лише реєстрація в DI і новий проєкт `src/Infrastructure`. Сервер БД ставити не треба: SQLite це один файл, рушій приходить пакетом `Microsoft.EntityFrameworkCore.Sqlite`.

**Напрямок залежностей.**

```
Core            (домен і інтерфейси, без EF Core)
  ^
Infrastructure  (EF Core, SQLite, реалізує інтерфейси Core)
  ^
Api, Cli        (реєструють конкретні реалізації)
```

`src/Core/Core.csproj` не має жодного пакета EntityFrameworkCore. `Microsoft.EntityFrameworkCore.Design` доданий і в Infrastructure, і в Api (у пакета `PrivateAssets`, транзитивно він не передається).

**Що додано.**

* `Infrastructure/Persistence/BookRow` і `CopyRow`: моделі зберігання з публічними сетерами. Варіант «Бібліотека»: `Book 1:N Copy`, де `CopyRow` це фізичний примірник (інвентарний номер, стан `CopyCondition`, чи виданий). Доменний `Book` не змінено і навігації до нього не додано.
* `Infrastructure/Persistence/AppDbContext`: Fluent API (string-ключ до 32 символів, обов'язкові поля і довжини з констант `Book`, унікальний `Isbn`, унікальний `InventoryNumber`, зовнішній ключ `Copies.BookId`, `DeleteBehavior.Cascade`, `Condition` зберігається рядком).
* `Infrastructure/Persistence/BookRowMapper`: `BookRow → Book` лише через `Book.Create`, `Book → BookRow`, синхронізація кількості примірників (нові `CopyRow` з номерами `<id>-001...`, зменшення видаляє лише невидані, інакше `DomainException`).
* `Infrastructure/EfCatalogStore : ICatalogStore` (синхронний контракт ЛР5/ЛР10 без змін): читання `AsNoTracking`, запис `SaveChanges`.
* `Infrastructure/EfAsyncCatalogStore : IAsyncCatalogStore` і `Core/Services/AsyncCatalogService` (додаткове завдання 5).
* `Infrastructure/DatabasePath`: відносний `Data Source` перетворюється на абсолютний від `ContentRootPath` через `Path.Combine`, каталог створюється.
* `Infrastructure/Migrations`: `InitialCreate`, `AddAuthorIndex` і знімок моделі (у git).
* `Infrastructure/Seeding/CatalogSeeder`, `Infrastructure/Import/CopyJsonDbImporter`, команди Cli `db-import` і `db-info`.
* `tests/Infrastructure.Tests`: тести сховищ на SQLite в пам'яті.

**Схема.**

| Таблиця | Поле | Тип SQLite | Обмеження |
|---|---|---|---|
| Books | Id | TEXT(32) | PK |
| Books | Isbn | TEXT(20) | NOT NULL, UNIQUE |
| Books | Title | TEXT(200) | NOT NULL |
| Books | Author | TEXT(100) | NOT NULL, індекс |
| Books | Year, Copies | INTEGER | NOT NULL |
| Copies | Id | INTEGER | PK, AUTOINCREMENT |
| Copies | BookId | TEXT(32) | NOT NULL, FK → Books.Id, ON DELETE CASCADE |
| Copies | InventoryNumber | TEXT(40) | NOT NULL, UNIQUE |
| Copies | Condition | TEXT(16) | NOT NULL (New, Good, Worn, Damaged) |
| Copies | IsIssued | INTEGER | NOT NULL |

**Конфігурація.** Ключ `ConnectionStrings:AppDb` у `src/Api/appsettings.json`: `Data Source=data/app.db`, тобто файл `src/Api/data/app.db` незалежно від поточного каталогу. Перевизначення через змінну оточення: `ConnectionStrings__AppDb="Data Source=D:/db/app.db"`. У Development Api на старті виконує `Database.Migrate()` і, якщо `Database:Seed = true` (`appsettings.Development.json`), заповнює порожню таблицю. У Production схема оновлюється лише командою `dotnet ef database update`.

**Команди міграцій.** `dotnet-ef` встановлено локальним інструментом (`dotnet-tools.json` у корені), тому досить `dotnet tool restore`. Глобальний варіант: `dotnet tool install --global dotnet-ef --version "10.*"`.

```
dotnet tool restore
dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api
dotnet ef database update --project src/Infrastructure --startup-project src/Api
dotnet ef migrations list --project src/Infrastructure --startup-project src/Api
dotnet ef migrations script --project src/Infrastructure --startup-project src/Api
```

**Як скинути БД.** Зупинити Api, потім `dotnet ef database drop --force --project src/Infrastructure --startup-project src/Api` (або видалити `src/Api/data/app.db`, `app.db-shm`, `app.db-wal`) і виконати `dotnet ef database update`. Схема відтворюється з міграцій без правок коду. Файли `*.db`, `*.db-shm`, `*.db-wal` у `.gitignore`.

**Перегляд БД.** DB Browser for SQLite, розширення VS Code «SQLite Viewer», `sqlite3 src/Api/data/app.db ".tables"` або без сторонніх програм: `dotnet run --project src/Cli -- db-info` (таблиці, застосовані міграції, кількість рядків і список книг з кількістю виданих примірників).

**Збереження між запусками.** POST через Scalar або `curl.exe`, Ctrl+C, повторний `dotnet run --project src/Api`, `GET /api/v1/books/{id}` повертає той самий запис. Повторний POST з тим самим ISBN дає 409 (перевірка перед вставкою, а `DbUpdateException` з `UNIQUE constraint failed` перетворюється на `DomainException`), а не 500.

**Чому міграції, а не `EnsureCreated`.** `EnsureCreated` створює схему один раз і не вміє її змінювати: після зміни моделі базу довелося б видаляти разом з даними. Міграції зберігають кожну зміну схеми як клас з `Up` і `Down` у git, `__EFMigrationsHistory` показує, які з них уже застосовані, тому будь-яка копія бази оновлюється до потрібної версії командою `database update` без втрати даних, а SQL можна переглянути заздалегідь (`migrations script`).

**DI.** `AddDbContext<AppDbContext>` реєструє контекст як Scoped: на кожен HTTP-запит свій екземпляр, бо `DbContext` не потокобезпечний. Сховище і сервіс теж Scoped. У VS Code є задачі `ЛР11: ...` (Terminal → Run Task).

## Blazor-клієнт до власного Api (ЛР12)

`src/Web` це другий клієнт того самого Api (перший `src/Cli`). Web бачить лише базову адресу Api, маршрути `/api/v1/books` і JSON. Посилань на `Core` і `Infrastructure` у Web немає, рядка підключення теж, бізнес-правила виконує лише Api.

**Режим Blazor.** Створено шаблоном `dotnet new blazor -n Web -o src/Web -f net10.0 --interactivity Server --all-interactive`, режим Interactive Server задано глобально: `<Routes @rendermode="InteractiveServer" />` і `<HeadOutlet @rendermode="InteractiveServer" />` у `Components/App.razor`. C#-код компонентів виконується на сервері Web (процес на порту 5090), браузер отримує лише HTML і різницю DOM через SignalR (`_blazor`), а події кліків і введення йдуть назад тим самим з'єднанням. `HttpClient` до Api викликається з сервера Web, тобто це запит сервер-сервер, і браузерний CORS до нього не застосовується.

**CORS.** У `src/Api/Program.cs` додано політику `web` з origin з ключа `Cors:WebOrigin` (за замовчуванням `http://localhost:5090`) і `app.UseCors("web")` перед `MapBooks()`. Для режиму Interactive Server вона не потрібна, але потрібна, якщо той самий Api викликатиме Blazor WebAssembly або інший код у браузері з іншого origin: без заголовка `Access-Control-Allow-Origin` браузер заблокує читання відповіді (а для POST з JSON ще на етапі preflight `OPTIONS`). Scalar працює без CORS, бо відкривається з того самого origin `http://localhost:5080`.

**Що додано.**

* `src/Contracts`: спільні DTO `BookDto`, `SaveBookRequest`, `PagedResponse<T>`, ключі сортування `BookSort` (додаткове завдання 3). На нього посилаються Api і Web.
* `src/Web/appsettings.json`: `"Api": { "BaseUrl": "http://localhost:5080" }`. У `.razor` і `.cs` файлах немає жодної адреси.
* `src/Web/Program.cs`: `AddHttpClient<BooksApiClient>` з `BaseAddress` з конфігурації і таймаутом 10 с.
* `src/Web/Services/BooksApiClient`: `ListAsync` (author, search, sort, page, pageSize), `FindAsync` (404 → `null`), `CreateAsync`, `UpdateAsync` (PUT), `DeleteAsync` → `ApiResult` з повідомленням і словником помилок полів.
* `src/Web/Models`: `BookFormModel` з DataAnnotations для форми, `BookQuery`, `ApiResult`, `ProblemResponse`.
* `Components/Pages/Books.razor` (`/books`): таблиця, «Завантаження…», «Записів ще немає.», фільтр за автором, пошук, сортування, сторінки, редагування і видалення з підтвердженням.
* `Components/Pages/BookEdit.razor` (`/books/new` створення POST, `/books/{id}` редагування PUT): `EditForm`, `DataAnnotationsValidator`, помилки 400 від сервера біля полів і загальним списком, 409 окремим повідомленням, 404 для неіснуючого id.
* Api: параметр `sort` у `GET /api/v1/books` (валідація FluentValidation), CORS, журнал запитів `UseHttpLogging` (метод, шлях, код, час).
* `tests/Web.Tests` (клієнт Api на заглушці `HttpMessageHandler`), `tests/Api.Tests/SortAndCorsTests`.

**Запуск (два термінали).**

```
dotnet run --project src/Api --urls http://localhost:5080
dotnet run --project src/Web --urls http://localhost:5090
```

Спочатку Api, потім Web, далі відкрити `http://localhost:5090/books`. Перевірка контракту до UI: `curl.exe -s http://localhost:5080/api/v1/books`. У VS Code: задача `ЛР12: запуск api і web` запускає обидва процеси поруч у двох терміналах.

**Ключі конфігурації.**

| Проєкт | Ключ | Значення | Призначення |
|---|---|---|---|
| Web | `Api:BaseUrl` | `http://localhost:5080` | базова адреса типізованого `HttpClient` |
| Api | `Cors:WebOrigin` | `http://localhost:5090` | origin, якому дозволено браузерні запити |
| Api | `ConnectionStrings:AppDb` | `Data Source=data/app.db` | файл SQLite (ЛР11) |

Перевизначення змінними оточення: `Api__BaseUrl`, `Cors__WebOrigin`.

**Сторінки і виклики Api.**

| Сторінка | Маршрут UI | Виклик Api | Код відповіді |
|---|---|---|---|
| Каталог | `/books` | `GET /api/v1/books?page=1&pageSize=5&sort=author&author=&search=` | 200, 400 |
| Нова книга | `/books/new` | `POST /api/v1/books` | 201, 400, 409 |
| Редагування | `/books/{id}` | `GET /api/v1/books/{id}`, потім `PUT /api/v1/books/{id}` | 200, 404, 400, 409 |
| Видалення | `/books` | `DELETE /api/v1/books/{id}` | 204, 404 |

**Обробка збоїв.** Api зупинено: «Api недоступний. Перевірте, чи запущено src/Api.» і кнопка «Повторити». Неіснуючий id: «Книгу з id ... не знайдено». 400: «Дані не пройшли перевірку.» і перелік полів, повідомлення також під відповідними полями форми. 409: текст бізнес-правила з `detail`. Клієнтська валідація (обов'язкові поля, довжини, діапазони) лише для зручності, остаточні правила (формат ISBN, рік не пізніше поточного, унікальний ISBN) перевіряє Api.

![Список книг](docs/lab12-books.png)

## Рефакторинг за шарами, ProblemDetails, .editorconfig (ЛР13)

Нової функціональності немає, змінено структуру, контракт помилок і стиль коду. Схема шарів у розділі «Архітектура» вище.

**Шари.** `Core` без пакетів і без посилань на проєкти (`dotnet list src/Core/Core.csproj package` → «No packages were found»). EF Core (`AppDbContext`, міграції, `EfAsyncCatalogStore`) уже з ЛР11 лежить у `src/Infrastructure`, Api лише реєструє його в DI. Команди міграцій:

```
dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Api
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

**Контракт Api.**

* Маршрути версіоновані: `/api/v1/books` (`MapGroup("/api/v1/books")`). Старий шлях `/api/books` більше не обслуговується і дає 404 у форматі ProblemDetails.
* JSON явно в camelCase: `ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase)`.
* Усі помилки в одному форматі `application/problem+json` (RFC 9457): `AddProblemDetails` з `CustomizeProblemDetails` (додає `instance` і `traceId`), `UseExceptionHandler`, `UseStatusCodePages`.
* 400: `TypedResults.ValidationProblem(errors, title: "Дані не пройшли перевірку.")` з полем `errors`; битий JSON обробляє `BadRequestExceptionHandler`.
* 404: `TypedResults.Problem(statusCode: 404, title: "Книгу не знайдено.", detail: $"Id {id}")` у GET, PUT і DELETE.
* `DomainExceptionHandler`: `DomainException` → 409, `ArgumentException`, кинутий кодом `Core` (порушений інваріант `Book.Create`), → 400 `ValidationProblemDetails`. Інші винятки → 500 без тексту винятку і stack trace в обох середовищах.
* Web читає ті самі поля: `errors` для 400, `detail` для 409, `title` для 404 (`BooksApiClient`).

Приклад 400 (`POST /api/v1/books` з `data/api/book-invalid.json`):

```json
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"Дані не пройшли перевірку.","status":400,"instance":"/api/v1/books","errors":{"Isbn":["ISBN обов'язковий."],"Author":["Автор обов'язковий, до 100 символів."],"Year":["Рік видання має бути від 1450 до 2026."],"Copies":["Кількість примірників має бути від 1 до 1000."]},"traceId":"00-..."}
```

Приклад 404 (`GET /api/v1/books/ffffffff`):

```json
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Книгу не знайдено.","status":404,"detail":"Id ffffffff","instance":"/api/v1/books/ffffffff","traceId":"00-..."}
```

**Стиль коду.** `.editorconfig` у корені (UTF-8, LF, 4 пробіли, 2 для json/csproj, фігурна дужка з нового рядка, file-scoped namespace, `System` першими, `IDE0005` і `CA1001` як warning). `.gitattributes` з `* text=auto eol=lf`, тому і на Windows файли в робочій копії мають LF і `dotnet format` не бачить різниці. `Directory.Build.props` задає всім проєктам `LangVersion`, `Nullable`, `ImplicitUsings`, `EnableNETAnalyzers`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild` і `TreatWarningsAsErrors`.

```
dotnet format --verify-no-changes     # код 0
dotnet build -warnaserror             # 0 Warning(s), 0 Error(s)
dotnet test                           # 109 тестів
```

**Що змінив аналізатор.** Типи Cli отримали `namespace Cli;` (CA1050), логування в Api через `[LoggerMessage]` у `Api/Logging/ApiLog` (CA1848, CA1873), `StartsWith("--", StringComparison.Ordinal)` (CA1310), `LoanService` став статичним (CA1822), прибрано зайві `using` (IDE0005). У тестах вимкнено лише CA1707 (підкреслення в іменах тестів), а в `Core.Tests` і `Infrastructure.Tests` CS0618, бо вони свідомо перевіряють застарілі типи.

**Видалено і позначено.**

| Тип | Було | Що зроблено | Чому безпечно |
|---|---|---|---|
| `MixedCsvImporter`, `LibraryBatchResult`, `data/mixed.csv` | Core/Import, ЛР3 | видалено | ніхто не викликав |
| `BookJsonImporter`, `data/sample.json` | Core/Import, ЛР3 | видалено | замінено `JsonCatalogImporter` (System.Text.Json) |
| `DomainBatchConverter` | Core/Domain, ЛР4 | видалено | ніхто не викликав |
| `EnvironmentInfo` | Core, ЛР1 | видалено | ніхто не викликав |
| `Core.Dto.BookDto` | Core/Dto | перейменовано в `Core.Import.CsvBookRow` | дубль імені з `Contracts.BookDto`, використовується лише CSV-імпортом |
| `ICatalogStore`, `CatalogService`, `InMemoryCatalogStore`, `EfCatalogStore` | Core, Infrastructure, ЛР10-11 | `[Obsolete]` з причиною | Api використовує `IAsyncCatalogStore`, тести лишились |

**Технічний борг.** `IBookStore` з реалізаціями ЛР5 і `IAsyncCatalogStore` описують два різні сховища (примірники для Cli і книги для Api), їх варто звести до одного. Cli досі містить демонстраційні сценарії ЛР5-6 у `Program.cs`. Видачі (`Loan`) не мають ендпоінтів Api.

## Запуск у Docker (ЛР14)

Потрібен Docker Engine з Compose: Docker у WSL2 або Docker Desktop. Усе запускається з кореня репозиторію однією командою. У WSL Windows-диск змонтовано в `/mnt/c`, тому каталог проєкту той самий:

```
cd "/mnt/c/Users/<user>/.../CrossApp"   # у терміналі WSL
sudo systemctl start docker           # або sudo dockerd &, якщо демон не запущений
cp .env.example .env                  # необов'язково: порти і назва файлу БД
docker compose up --build             # з -d у фоні
```

З PowerShell у корені репозиторію те саме через `wsl docker compose up --build -d`, задачі VS Code «ЛР14: ...» викликають `wsl -e docker`. WSL2 прокидає порти на `localhost` Windows, тому Api і Web відкриваються в браузері Windows за `http://localhost:8080` і `http://localhost:5090`.

| Команда | Що робить |
|---|---|
| `docker compose up --build -d` | збирає образи `crossapp-api:lab14`, `crossapp-web:lab14` і запускає обидва сервіси |
| `docker compose ps` | стан: `api` running (healthy), `web` running |
| `docker compose logs -f api` | логи Api: застосовані міграції, seeder, `Now listening on: http://0.0.0.0:8080` |
| `docker compose restart api` | перезапуск контейнера, дані лишаються |
| `docker compose down` | зупинка і видалення контейнерів, файл `./data/app.db` лишається |
| `docker compose down -v` | те саме плюс видалення томів (у нас bind mount `./data`, його `-v` не чіпає, але анонімний том `VOLUME /app/data` видаляється) |

**Адреси з хоста.** Api: `http://localhost:8080/health`, `http://localhost:8080/api/v1/books`, Scalar `http://localhost:8080/scalar/v1` (увімкнено змінною `OpenApi__Enabled=true`). Web: `http://localhost:5090/books`. Порт зайнятий: змінити ліву частину `ports` через `.env` (`API_PORT=8081`) або прямо в compose (`"8081:8080"`), код і образ не змінюються.

**Dockerfile (корінь, multi-stage).** Етап `build` на `mcr.microsoft.com/dotnet/sdk:10.0`: спочатку копіюються лише `Directory.Build.props`, `.editorconfig` і чотири `csproj` (Core, Contracts, Infrastructure, Api), `dotnet restore`, потім `COPY src/ src/` і `dotnet publish -c Release`. Зміна `.cs` не скидає кеш шару restore. Етап `final` на `mcr.microsoft.com/dotnet/aspnet:10.0`: лише результат publish, без SDK, компілятора і вихідного коду. `ASPNETCORE_URLS=http://+:8080`, `ASPNETCORE_ENVIRONMENT=Production`, рядок підключення за замовчуванням `Data Source=/app/data/app.db`, `EXPOSE 8080`, `HEALTHCHECK` через bash `/dev/tcp` (у образі aspnet немає curl і wget). Web має власний `src/Web/Dockerfile` з тим самим контекстом `.`.

**docker-compose.yml.** Сервіс `api`: `ports "${API_PORT:-8080}:8080"`, змінні `ConnectionStrings__AppDb=Data Source=/app/data/${DB_FILE:-app.db}` (подвійне підкреслення = `ConnectionStrings:AppDb`), `Database__Migrate`, `Database__Seed`, `OpenApi__Enabled`, `Cors__WebOrigin`, том `./data:/app/data`, `restart: unless-stopped`. Сервіс `web`: `"${WEB_PORT:-5090}:8080"`, `Api__BaseUrl=http://api:8080` (усередині мережі compose хост Api це ім'я сервісу, а не localhost), `depends_on: api: condition: service_healthy`. Паролів і секретів немає, файл `.env` у `.gitignore`, у git лише `.env.example`.

**.dockerignore.** `bin/`, `obj/`, `.git/`, `.vs/`, `.vscode/`, `tests/`, `data/`, `*.db*`, `.env`, `Dockerfile`, `docker-compose.yml`: у build context не потрапляють Windows-артефакти і локальна БД.

**Міграції.** Спосіб «а»: Api при старті виконує `Database.Migrate()` (ключ `Database:Migrate`, за замовчуванням `true`) і пише в лог, скільки міграцій застосовано. EF-інструменти в образі не потрібні. `DatabasePath.Resolve` створює каталог і для абсолютного шляху, тому `unable to open database file` не буде навіть без тому.

**Health.** `AddHealthChecks().AddDbContextCheck<AppDbContext>("database")` і `MapHealthChecks("/health")`: `{"status":"Healthy","checks":{"database":"Healthy"},...}`. Запити до `/health` не пишуться в журнал `UseHttpLogging`, щоб healthcheck кожні 10 с не засмічував логи.

**Інша ОС.** У Dockerfile і compose немає Windows-шляхів і зворотних слешів, шляхи в `COPY` з правильним регістром, `.gitattributes` тримає LF. Збирання не залежить від локального NuGet-кешу: `docker builder prune -f`, потім `docker compose build --no-cache`.

<details>
<summary><b>Додаткові завдання</b></summary>

**Лабораторна робота 1**  
Розмір win-x64:  70.5  MB  
Розмір linux-x64:  70.51  MB  
**Лабораторна робота 2**  
**PublishSingleFile**: Виконано
```
dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o ./publish/single-file
```  
**PublishTrimmed**: Виконано  
```
dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishTrimmed=true -o ./publish/trimmed
```
**Multi-Targeting та умовна компіляці**: Виконано  
**Крос-компіляція під RID іншої ОС**: Виконано (В таблиці додано порівняння)
**Лабораторна робота 3**  
JSON-імпортер (BookJsonImporter): Виконано. У ЛР13 видалено, його замінив `JsonCatalogImporter` на System.Text.Json (ЛР8).  
Різнорідні рядки (MixedCsvImporter): Виконано. У ЛР13 видалено разом з `LibraryBatchResult` і `data/mixed.csv`, ніхто його не викликав.  
Статистика в один рядок: Виконано  
**Лабораторна робота 4**  
Пакетна валідація з тижня 3: Виконано  
Інваріант на дві сутності: Виконано  
Керування станами: Виконано    
**Лабораторна робота 5**  
Декоратор `CachingBookStore`: Виконано. Приймає будь-який `IBookStore` у конструкторі, кешує `List()` і `GetById()`, скидає кеш після `Add/Update/Remove`, рахує влучання і промахи (`--cache`).  
Пошук з `Func<BookCopy, bool>`: Виконано. `LendingService.Search(predicate)`, наприклад `service.Search(c => !c.IsIssued)`.  
Фабрика `StoreFactory.Create(args)`: Виконано (`--factory`). Порівняння: варіант «усе в Program.cs» наочніший, бо весь вибір видно в точці входу; фабрика зручніша, коли комбінацій більше (файл, кеш, згодом БД), і її можна перевикористати в Api. Обидва варіанти лежать у проєкті Cli, тобто залишаються частиною composition root.  
**Лабораторна робота 6**  
`INotificationSink` з `ConsoleSink` і `FileSink`: Виконано. Інтерфейс у `Core/Abstractions`, реалізації у `Cli/Notifications`; Cli передає їх у конструктор `new LendingService(store, [new ConsoleSink(), new FileSink(path)])`. Порівняння: sink — обов'язкова залежність, яку видно в конструкторі, і сервіс сам її викликає; подія — необов'язкова, підписників може бути скільки завгодно або жодного, їх можна додавати й прибирати під час роботи (`+=` / `-=`).  
`Action<string>` у методі імпорту: Виконано. `BookCsvImporter.Load(path, onSkipped)` і `MixedCsvImporter.Load(path, onSkipped)` викликають `onSkipped` для кожного пропущеного рядка; Cli друкує їх і рахує.  
Пояснення `async void` в обробнику події: робиться письмово від руки.  
**Лабораторна робота 7**  
Join / GroupJoin: Виконано. `ReportService.ReaderActivity` — `GroupJoin` читачі × видачі у `ReaderActivity` (читач без видач теж у звіті, `report-readers`); `ReportService.OverdueDetails` — `Join` видачі × примірники × читачі у `OverdueDetail` з назвою книжки та ім'ям читача (`report-overdue-details`).  
Метод-розширення `TopBy<T>(this IEnumerable<T>, Func<T,int> key, int n, Func<T,string> tieBreaker)`: Виконано (`src/Core/Reports/EnumerableExtensions.cs`). Використаний у `TopReaders` і `TopEditions`. Другий ключ зроблено обов'язковим параметром, щоб топ-N без нього просто не можна було написати.  
Синтаксис запитів: Виконано. `ReportService.ByGenreQuery` — той самий звіт, що `ByGenre`, через `from c in copies group c by c.Genre into g let summary = ... orderby summary.Copies descending, summary.Key select summary`. Команда `report-query` друкує результат і перевіряє `SequenceEqual` з `ByGenre` (records порівнюються за значенням) — `True`. Порівняння: у синтаксисі запитів `group ... into`, `let` і `orderby ... descending, ...` читаються як SQL, і проміжне значення (`summary`) не треба повторювати; методний синтаксис коротший для простих ланцюжків і дає те, чого немає в query-синтаксисі: компаратор для `GroupBy`/`ThenBy` (`StringComparer.OrdinalIgnoreCase`), `Take`, `Distinct`, `ToList`. Тому query-варіант все одно взято в дужки і закінчено `.ToList()`, а в проєкті основним лишається методний синтаксис.  
Stopwatch на 100 000 записів: Виконано (`ReportBenchmark.Run`, `SampleData.Generate`, команда `report-bench`). Звіт «доступні примірники за жанром», 3 прогріви, середнє з 20 запусків. Зразок виміру в контейнері Linux (числа між запусками коливаються на 1–3 мс):

| Варіант | мс |
|---|---|
| один ланцюжок, `ToList` у кінці | 6.4 |
| `ToList` після `Where` | 7.1 |
| `ToList` після кожного кроку | 7.4 |
| запит без `ToList`, використано 3 рази | 22.3 |
| `ToList` один раз, використано 3 рази | 8.7 |

Висновок: `ToList` у середині ланцюжка не пришвидшує, а додає проміжний список і виділення пам'яті (у кращому разі не змінює час, бо `GroupBy` усе одно буферизує все). Дорого коштує інше — повторне перебирання не матеріалізованого запиту: три використання = три повні проходи, приблизно втричі довше, ніж один `ToList` і робота зі списком.  


**Лабораторна робота 8**  
`IAsyncEnumerable<BookCopy>` + `await foreach`: Виконано. `JsonCatalogImporter.StreamAsync(path, [EnumeratorCancellation] ct)` читає записи по одному через `JsonSerializer.DeserializeAsyncEnumerable`; `LendingService.ImportStreamAsync` додає кожен одразу (`import --stream`). При скасуванні вже отримані записи лишаються у сховищі (`import --stream --delay 300 --cancel-after 1000` → 3 додано). Тести `StreamAsync_ReadsRecordsOneByOne_AndStopsWhenCancelled`, `ImportStreamAsync_AddsEveryRecord`.  
Зв'язані токени: Виконано. `Core/Services/TimeoutRunner.RunAsync(operation, timeout, ct)` створює `CreateLinkedTokenSource(ct, timeoutCts.Token)`; якщо скасування прийшло від таймауту, а не від користувача, кидає `TimeoutException` з `OperationCanceledException` в `InnerException` (`import --delay 200 --timeout 1500`). Тест `RunAsync_WhenTimeoutFires_ThrowsTimeoutException_AndStoreIsUnchanged` доводить, що спрацював саме таймаут (токен користувача не скасований), а `RunAsync_WhenUserCancels_ThrowsOperationCanceled_NotTimeout` — протилежний випадок.  
`IProgress<int>`: Виконано. `LendingService.ImportAsync(importer, path, progress, ct)` повідомляє відсоток після кожного запису (лише коли він змінився); у Cli `Cli/Import/ConsoleProgress` друкує «Прогрес: 5% 11% ... 100%». Тест `ImportAsync_ReportsProgressUpTo100` (4 записи → 25, 50, 75, 100).  
Покриття: Виконано (`dotnet test --collect:"XPlat Code Coverage"`, coverlet). Рядків Core покрито 35.2% (294 з 835), гілок 28.9%. Логіка ЛР8 і сервіс покриті добре: `LendingService` 89%, `TimeoutRunner` 91%, `BookCopy` 88%, `JsonCatalogImporter` 84%, `Loan` 60%. Не покриті `SampleData`, `EnvironmentInfo`, `ReportBenchmark`, `DeferredExecutionDemo` (демонстраційний код без бізнес-правил), CSV-імпортери ЛР3, `FileBookStore` і `CachingBookStore` (робота з диском, за правилами ЛР8 модульні тести диск не читають). Це прийнятно: усі бізнес-правила, події, скасування й обробка поганих даних перевірені.  

**Лабораторна робота 9**  
Валідація налаштувань на старті: Виконано. `AppOptionsValidator.Validate` перевіряє порожні `DataPath` і `FileName`, `FileName` без `.json`, невідомий `Format` і `LoanDays` поза 1..365. Program друкує всі помилки і завершується з кодом 2 без винятку (`config --data-path=` → код 2). Нечитабельне значення, наприклад `--Logging:MinimumLevel=Loud`, теж дає код 2.  
Ключ `--data-path=...` через `AddCommandLine`: Виконано. `AddCommandLine(args, switchMappings)` стоїть останнім, тому аргумент перекриває і файл, і `CROSSAPP_Storage__DataPath`, і `CROSSAPP_DATA_PATH`. Також є `--file-name=` і `--format=`.  
Формат експорту через `Storage:Format`: Виконано. Інтерфейс `Core/Abstractions/ICatalogExporter`, реалізації `JsonCatalogExporter` і `CsvCatalogExporter`, вибір у `CatalogExporters.Create(format)`. Для csv файл має те саме ім'я з розширенням `.csv` (`export --format=csv`).  
Тест `FileBookStore` у `Path.GetTempPath`: Виконано. `FileBookStoreTests` створює `TempDirectory` (власний каталог у `Path.GetTempPath()`), додає примірник, відкриває новий екземпляр store і перевіряє, що `List` повертає той самий примірник; каталог видаляється у `Dispose`. Разом з тестами конфігурації і експортерів тестів стало 50.  
**Лабораторна робота 10**  
Пагінація `GET /api/v1/books?page=1&pageSize=20&search=...`: Виконано. Відповідь `{ items, total, page, pageSize }`, `search` шукає в назві, авторі й ISBN, `author` фільтрує за автором. `page < 1` або `pageSize` поза 1..100 дає 400 з полями `Page` і `PageSize`.  
FluentValidation через `AddEndpointFilter`: Виконано. `SaveBookRequestValidator` і `BookListQueryValidator` реєструються `AddValidatorsFromAssemblyContaining`, `ValidationFilter<T>` викликає валідатор до обробника і повертає `TypedResults.ValidationProblem(result.ToDictionary())`. Метод-розширення `.Validate<T>()` також додає 400 в OpenAPI.  
`DomainException` → 409 окремим обробником: Виконано. `DomainExceptionHandler : IExceptionHandler` (`AddExceptionHandler`) повертає ProblemDetails зі статусом 409 і повідомленням бізнес-правила, наприклад POST з ISBN, який уже є в каталозі. Решта винятків іде у стандартний обробник і дає 500 без деталей.  
Інтеграційні тести на `WebApplicationFactory<Program>`: Виконано. `tests/Api.Tests/BookApiTests`: POST дає 201, GET за `Location` дає 200 з тим самим DTO; повний цикл CRUD з 404 після DELETE; 400 з полями; 400 на порожнє тіло, `"copies":"abc"` і битий JSON; 409; 500 без слова Exception; фільтр і пагінація; OpenAPI описує всі 5 маршрутів. Разом тестів 71 (Core.Tests 58, Api.Tests 13).  

**Лабораторна робота 11**  
Друга міграція з Up/Down і `migrations script`: Виконано. `AddAuthorIndex` додає індекс `IX_Books_Author` (у `Up` `CreateIndex`, у `Down` `DropIndex`). SQL перед застосуванням: `dotnet ef migrations script InitialCreate AddAuthorIndex --project src/Infrastructure --startup-project src/Api`. Відкат на попередню версію: `dotnet ef database update InitialCreate ...` (виконується `Down`), повернення: `dotnet ef database update`.  
Початкові дані: Виконано. `Infrastructure/Seeding/CatalogSeeder.SeedIfEmpty` додає 8 книг з `SampleData.Catalog()` лише коли таблиця `Books` порожня, вмикається ключем `Database:Seed` (у Development). Тести `Seeder_AddsBooksOnlyToEmptyTable` і `Seeder_FillsOnlyEmptyDatabase` (видалена книга не повертається після перезапуску).  
Одноразовий імпорт JSON тижня 9: Виконано. `dotnet run --project src/Cli -- db-import [--path data/catalog.json] [--db <файл>]` читає масив примірників (`id, isbn, isIssued, title, genre`) через `FileBookStore`, групує за ISBN у книги, примірники стають рядками `Copies` з тим самим інвентарним номером і прапорцем `isIssued`. Автора і року у форматі тижня 9 немає, тому записується «Невідомий автор» і поточний рік. ISBN, що вже є в базі, пропускаються, тому повторний запуск нічого не дублює; усе виконується в одній транзакції.  
Тест сховища на SQLite в пам'яті: Виконано. `tests/Infrastructure.Tests/SqliteMemoryDatabase` відкриває `SqliteConnection("Data Source=:memory:")`, тримає його відкритим і застосовує міграції. Тести перевіряють таблиці й історію міграцій, відновлення через `Book.Create`, унікальний ISBN, зміну кількості примірників, каскадне видалення, асинхронне сховище і скасування.  
Повна еволюція до `IAsyncCatalogStore`: Виконано. `Core/Abstractions/IAsyncCatalogStore` (усі методи async з `CancellationToken`), `Core/Services/AsyncCatalogService`, `Infrastructure/EfAsyncCatalogStore` (`ToListAsync`, `SingleOrDefaultAsync`, `SaveChangesAsync`). Усі п'ять endpoint-ів Api асинхронні і приймають `CancellationToken` запиту, Api реєструє лише `IAsyncCatalogStore`. Синхронний `EfCatalogStore` лишився для контракту `ICatalogStore` і перевіряється окремими тестами, у сценарії Api два контракти не змішуються. Тестів разом 85 (Core.Tests 58, Infrastructure.Tests 12, Api.Tests 15).  

**Лабораторна робота 12**  
Видалення з підтвердженням і оновленням списку без повного перезавантаження: Виконано. Кнопка «Видалити» в рядку замінюється питанням «Видалити «назва»?» з кнопками «Так» і «Ні». Після `DELETE` (204) компонент повторно запитує поточну сторінку через `BooksApiClient` і показує «Книгу «...» видалено.», сторінка браузера не перезавантажується (InteractiveServer оновлює лише змінений DOM).  
Пошук і сортування на боці Api: Виконано. `GET /api/v1/books?author=&search=&sort=&page=&pageSize=`, допустимі `sort`: `author`, `-author`, `title`, `-title`, `year`, `-year`, `copies`, `-copies` (`Contracts.BookSort`), невідоме значення дає 400 з полем `Sort`. Сортування і фільтрацію виконує `AsyncCatalogService.FindAsync`, UI лише передає параметри в query string. Тести `SortAndCorsTests`.  
Спільний проєкт `src/Contracts`: Виконано. `BookDto`, `SaveBookRequest`, `PagedResponse<T>`, `BookSort` використовують і Api, і Web. Плюси: одна структура JSON для сервера і клієнта, розбіжність імен полів знаходить компілятор, ключі сортування не дублюються. Мінуси: Api і Web зв'язані версією збірки, зміна контракту вимагає одночасного оновлення обох, у спільний проєкт легко затягнути щось зайве (DataAnnotations UI або доменні типи), а сторонній клієнт іншою мовою все одно мусить покладатися на OpenAPI. Тому в Contracts лише прості record-и без залежностей, а модель форми з атрибутами (`BookFormModel`) лишилась у Web.  
Скасування запиту через `CancellationTokenSource`: Виконано. `Books.razor` перед кожним новим запитом (введення в полі автора або пошуку з затримкою 300 мс, зміна сортування, сторінки) скасовує попередній `CancellationTokenSource`, тому застаріла відповідь не перезапише нову; лічильник «Скасовано застарілих запитів до Api» показує це на сторінці. `BookEdit.razor` скасовує завантаження книги при зміні `Id`, обидві сторінки реалізують `IDisposable` і скасовують запит при швидкому переході на іншу сторінку. Тест `CancelledToken_StopsRequest`. Тестів разом 98 (Core.Tests 58, Infrastructure.Tests 12, Api.Tests 19, Web.Tests 9).  

**Лабораторна робота 13**  
`Directory.Build.props` у корені: Виконано. Спільні `LangVersion=latest`, `Nullable`, `ImplicitUsings`, `EnableNETAnalyzers`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`, `GenerateDocumentationFile` (потрібен, щоб IDE0005 перевірявся під час збірки) і `TreatWarningsAsErrors`. З усіх csproj прибрано повтори `Nullable` і `ImplicitUsings`.  
Тест-вартовий архітектури: Виконано. `tests/Core.Tests/ArchitectureTests` рефлексією перевіряє, що збірка `Core` не посилається на `Microsoft.EntityFrameworkCore*`, `Microsoft.AspNetCore*`, `Microsoft.Data.Sqlite`, `Infrastructure`, `Api`, `Web`, `Cli`, що публічні члени типів Core не використовують типи з цих просторів імен, і що в `Core.csproj` немає `PackageReference` і `ProjectReference`. Якщо додати в Core пакет EF, тест падає.  
Версіонування маршрутів: Виконано. Усі маршрути книг під `/api/v1/books`, Web бере шлях з `BooksApiClient.Route`. Політика: контракт v1 заморожений, у ньому можна лише додавати необов'язкові поля у відповідь. Перейменування або видалення поля, зміна типу, нове обов'язкове поле в запиті чи інший формат помилок йдуть у `/api/v2/...` окремою групою `MapGroup("/api/v2/books")` з власними DTO, а v1 працює паралельно до переходу всіх клієнтів (Web, Cli, сторонніх) і потім видаляється з оголошенням у README. Тести `ProblemDetailsTests`. Тестів разом 109 (Core.Tests 61, Infrastructure.Tests 12, Api.Tests 27, Web.Tests 9).  

**Лабораторна робота 14**  
Другий сервіс `web` у compose: Виконано. `src/Web/Dockerfile`, сервіс `web` чекає `service_healthy` від `api` і звертається до нього за `http://api:8080`. Уся система (Api + SQLite у томі + Blazor) запускається однією командою `docker compose up --build`, UI на `http://localhost:5090/books`.  
Багатоплатформна збірка: Виконано. `docker buildx build --platform linux/amd64,linux/arm64 -t crossapp-api:multi .` Етап build має `FROM --platform=$BUILDPLATFORM` і `dotnet publish -a $TARGETARCH`, тобто компіляція завжди йде на рідній архітектурі машини без емуляції QEMU, а для arm64 лише береться базовий aspnet-образ arm64. Навіщо: той самий тег запускається на звичайному x64-сервері і на ARM (Apple Silicon, Raspberry Pi, AWS Graviton), Docker сам вибирає потрібний варіант з manifest list. `docker image ls --tree` показує `linux/amd64` і `linux/arm64` під одним тегом.  
Файл `.env`: Виконано. `.env.example` у git (`API_PORT`, `WEB_PORT`, `DB_FILE`, `DB_SEED`, `OPENAPI_ENABLED`), compose підставляє `${API_PORT:-8080}`, `${DB_FILE:-app.db}` тощо, без `.env` працюють значення за замовчуванням. `.env` у `.gitignore` і `.dockerignore`.  
Публікація в GitHub Container Registry вручну: Виконано. Потрібен Personal Access Token (classic) з правом `write:packages`:

```
docker login ghcr.io -u Trugss                      # пароль = токен
docker tag crossapp-api:lab14 ghcr.io/trugss/crossapp-api:lab14
docker push ghcr.io/trugss/crossapp-api:lab14
docker pull ghcr.io/trugss/crossapp-api:lab14       # перевірка з іншої машини
```

Ім'я образу в ghcr.io лише малими літерами. Після push пакет з'являється у профілі GitHub (Packages), за замовчуванням приватний. На тижні 16 ці самі кроки виконуватиме CI з `GITHUB_TOKEN` замість особистого токена. Нові тести ЛР14: `HealthAndStartupTests` (200 і перевірка бази на `/health`, міграції на старті в Production), `DatabasePathTests`. Тестів разом 113 (Core.Tests 61, Infrastructure.Tests 12, Api.Tests 31, Web.Tests 9).  

</details>
