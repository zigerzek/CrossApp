# CrossApp — Warehouse

Навчальний проєкт з курсу кросплатформної розробки (.NET 10). **Домен:** склад будівельних матеріалів, сутність `Goods` (id, sku, name, unit, quantity) + партії `Batch`.

**Поточний етап — лабораторна робота 10:** друга точка входу `src/Api` — Minimal API з CRUD над тим самим `Core`, DTO-контракт, валідація (400 ValidationProblem), ProblemDetails (RFC 9457), OpenAPI + Scalar у Development, сховище через DI. Виконано всі 4 додаткові завдання (пагінація, FluentValidation, 409 для `DomainException`, інтеграційні тести). `Cli` і функціонал лаб. 1–9 збережено.

---

## Структура репозиторію

```
CrossApp/
├── CrossApp.slnx
├── README.md
├── data/                     вхідні приклади (catalog.json, sample.*, bad_sample.json, *.csv) — у git
├── docs/                     звіти й матеріали до захисту (по папках lab04 … lab09)
├── scripts/
│   ├── lab10-demo.sh         повний curl-сценарій ЛР10 (Api має бути запущений)
│   ├── lab09-demo.sh         повний сценарій перевірки ЛР9 для Git Bash
│   └── tidy-structure.sh     одноразове прибирання зайвих/дублюючих файлів
├── src/
│   ├── Core/                 доменна модель, сервіси, звіти, сховища (без залежності від Cli)
│   │   ├── Abstractions/     ICatalogStore, ICatalogImporter, INotificationSink
│   │   ├── Configuration/    AppOptions, StorageOptions, LoggingOptions, WarehouseOptions   ← лаб. 9
│   │   ├── Domain/ Dto/ Events/ Import/ Reports/ Services/
│   │   ├── Storage/          FileCatalogStore, InMemory…, Caching…, JsonCatalogImporter, CatalogJson ← лаб. 9
│   │   │                     SynchronizedCatalogStore (потокобезпечна обгортка для Singleton)    ← лаб. 10
│   │   └── DomainException.cs
│   ├── Api/                  HTTP-точка входу (Minimal API)                                      ← лаб. 10
│   │   ├── Program.cs        DI, ProblemDetails, OpenAPI/Scalar (Development), маршрути
│   │   ├── Contracts/        ProductDto (вихідний), SaveProductRequest (вхідний), PagedResponse
│   │   ├── Endpoints/        ProductEndpoints — /api/products
│   │   ├── Validation/       SaveProductRequestValidator (FluentValidation), ValidationFilter<T>
│   │   ├── Infrastructure/   DomainExceptionHandler (409), ApiExceptionHandler (400/415/500), реєстрація сховища
│   │   ├── Properties/launchSettings.json   порт 5080
│   │   ├── appsettings.json  Catalog:Provider (Memory|File), Storage
│   │   └── Api.http          готові запити (VS Code REST Client / Visual Studio / Rider)
│   └── Cli/                  консольна точка входу
│       ├── appsettings.json, appsettings.Development.json, appsettings.Production.json         ← лаб. 9
│       ├── Configuration/    AppConfiguration (збирання джерел конфігурації)                   ← лаб. 9
│       ├── Logging/          ConsoleLog (рівень з Logging:MinimumLevel)
│       ├── Commands/         ImportCommand, DataCommands, ReportCommands, HelpText
│       ├── Composition/      StoreFactory, StoreOptions (лаб. 5)
│       ├── Notifications/    ConsoleSink, FileSink (лаб. 6)
│       └── Program.cs        розбір аргументів + диспетчеризація команд
└── tests/
    ├── Api.Tests/            інтеграційні тести WebApplicationFactory<Program>              ← лаб. 10
    ├── Core.Tests/           xUnit (посилається лише на Core)
    └── DomainChecks, ServiceChecks, EventChecks, ReportChecks   консольні перевірки лаб. 4–7
```

Пакети конфігурації (`Microsoft.Extensions.Configuration.*`) підключено лише в `src/Cli`, а ASP.NET Core, OpenAPI, Scalar і FluentValidation — лише в `src/Api`: `Core` не знає ні про HTTP, ні про JSON-файли налаштувань.

---

## Швидкий старт (Git Bash)

```bash
cd /c/dev/CrossApp
dotnet build CrossApp.slnx
dotnet test CrossApp.slnx

# Лаб. 10 — API на http://localhost:5080, UI: http://localhost:5080/scalar/v1
dotnet run --project src/Api

# Лаб. 9
dotnet run --project src/Cli -- config            # активна конфігурація
dotnet run --project src/Cli -- export            # записати всю колекцію в JSON (файл даних із конфігурації)
dotnet run --project src/Cli -- list              # показати файл даних
dotnet run --project src/Cli -- import            # асинхронний імпорт у файл даних
dotnet run --project src/Cli -- add SKU-500 "Гвинт" 25     # одиниця — Warehouse:DefaultUnit
```

Повний сценарій перевірки однією командою: `bash scripts/lab09-demo.sh`.

> Одну зібрану програму можна запускати швидше: `dotnet build` один раз, далі `dotnet run --no-build --project src/Cli -- <команда>`.

---

## Лабораторна 10: Minimal API, CRUD, валідація, OpenAPI (Scalar)

### Запуск і порт

Порт зафіксовано в `src/Api/Properties/launchSettings.json` — **http://localhost:5080**, профіль `http` = `Development`.

```bash
dotnet run --project src/Api                                   # профіль http, Development, відкриє Scalar
dotnet run --project src/Api --urls http://localhost:5080      # те саме, порт явно
dotnet run --project src/Api --launch-profile production       # Production: OpenAPI/Scalar вимкнено
```

| Адреса | Що там |
| --- | --- |
| http://localhost:5080/scalar/v1 | Scalar UI — інтерактивна документація, кнопка «Send» (лише Development) |
| http://localhost:5080/openapi/v1.json | OpenAPI-документ (лише Development) |
| http://localhost:5080/health | `{"status":"ok"}` |
| http://localhost:5080/ | перенаправлення на Scalar (лише Development) |

> «Address already in use» — порт 5080 зайнятий попереднім запуском: закрийте його (Ctrl+C) або вкажіть інший `--urls`.

### Маршрути

| Метод | Шлях | Тіло | Відповіді |
| --- | --- | --- | --- |
| GET | `/api/products?page=1&pageSize=20&search=` | — | 200 `{items,total,page,pageSize}`; 400 (page < 1, pageSize ∉ 1..100) |
| GET | `/api/products/low-stock?threshold=5` | — | 200 `[ProductDto]` (quantity < threshold); 400 (threshold < 0) |
| GET | `/api/products/{id}` | — | 200 `ProductDto`; 404 |
| POST | `/api/products` | `SaveProductRequest` | 201 + `Location`; 400 ValidationProblem; 409 дубль SKU; 415 без JSON |
| PUT | `/api/products/{id}` | `SaveProductRequest` | 200 `ProductDto`; 400; 404; 409 SKU іншого товару |
| DELETE | `/api/products/{id}` | — | 204; 404 |

`ProductDto` = `{ id, sku, name, unit, quantity }`, `SaveProductRequest` = `{ sku, name, unit, quantity }` (id генерує сервер / береться з маршруту).

Правила `SaveProductRequest`: `sku` — обов'язковий, ≤ 32; `name` — обов'язкова, ≤ 200; `unit` — обов'язкова, ≤ 20; `quantity` — 0…1 000 000.

### Приклади curl (Git Bash)

```bash
# створити → 201 Created, Location: /api/products/<id>
curl -i -X POST http://localhost:5080/api/products -H "Content-Type: application/json" \
  -d '{"sku":"A-100","name":"Цемент М400","unit":"мішок","quantity":40}'

ID=<id з відповіді>
curl -i http://localhost:5080/api/products/$ID                                   # 200
curl -i -X PUT http://localhost:5080/api/products/$ID -H "Content-Type: application/json" \
  -d '{"sku":"A-100","name":"Цемент М500","unit":"мішок","quantity":55}'          # 200
curl -i -X DELETE http://localhost:5080/api/products/$ID                         # 204
curl -i http://localhost:5080/api/products/$ID                                   # 404

# валідація → 400 зі словником errors
curl -i -X POST http://localhost:5080/api/products -H "Content-Type: application/json" \
  -d '{"sku":"","name":"X","unit":"","quantity":-1}'
# не той тип поля → 400, не 500
curl -i -X POST http://localhost:5080/api/products -H "Content-Type: application/json" \
  -d '{"sku":"B-1","name":"Пісок","unit":"кг","quantity":"abc"}'
# дубль SKU → 409 Conflict
curl -i -X POST http://localhost:5080/api/products -H "Content-Type: application/json" \
  -d '{"sku":"SKU-001","name":"Дубль","unit":"шт","quantity":1}'

# список, пошук (кирилицю кодуємо через -G --data-urlencode), low-stock
curl "http://localhost:5080/api/products?page=2&pageSize=5"
curl -G http://localhost:5080/api/products --data-urlencode "search=цем"
curl "http://localhost:5080/api/products/low-stock?threshold=20"
# штучний виняток → 500 без stack trace (лише Development)
curl -i http://localhost:5080/api/diagnostics/error
```

**PowerShell:** `curl` там — це псевдонім `Invoke-WebRequest`. Пишіть `curl.exe` або користуйтеся `Invoke-RestMethod`:

```powershell
$body = @{ sku = "A-100"; name = "Цемент М400"; unit = "мішок"; quantity = 40 } | ConvertTo-Json
$p = Invoke-RestMethod -Method Post http://localhost:5080/api/products -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($body))
Invoke-RestMethod http://localhost:5080/api/products/$($p.id)
Invoke-RestMethod -Method Delete http://localhost:5080/api/products/$($p.id)
```

Повний сценарій: запустити API в одному терміналі, в іншому — `bash scripts/lab10-demo.sh`. Ті самі запити є в `src/Api/Api.http`.

### Як це влаштовано

- **DTO окремо від домену.** `Goods` має приватний стан, фабрику з інваріантами й службове поле `Note`; клієнтам віддається лише `ProductDto`. Зміни всередині сутності не ламають HTTP-контракт, на який з тижня 12 спиратиметься Blazor.
- **Валідація** — `SaveProductRequestValidator` (FluentValidation) через `ValidationFilter<T>` (`AddEndpointFilter`): обробник маршруту при помилках навіть не викликається, клієнт отримує `400` + `errors` по полях.
- **Помилки** — `AddProblemDetails` + `UseExceptionHandler` + `UseStatusCodePages`: усі 4xx/5xx у форматі RFC 9457. `DomainExceptionHandler` → 409, `ApiExceptionHandler` → 400/415 для нерозбірного тіла і 500 з загальним текстом для решти; деталі лише в лозі сервера.
- **DI.** `ICatalogStore` зареєстровано як **Singleton** (дані живуть увесь час роботи процесу) і обгорнуто в `SynchronizedCatalogStore` (lock), бо запити виконуються паралельно. Обробники отримують сховище параметром делегата. Валідатор без стану — теж Singleton. Scoped з'явиться на тижні 11 разом із `DbContext`.
- **Сховище** вибирається в `src/Api/appsettings.json`: `Catalog:Provider` = `Memory` (типово, із 18 демо-товарами) або `File` (JSON-файл лаб. 9, `data/api-items.json`). Перевизначення без зміни файлу: `Catalog__Provider=File dotnet run --project src/Api`.
- `ICatalogStore` лишається синхронним (як домовлено в лаб. 9); асинхронний контракт тижня 8 — це `ICatalogImporter`. На тижні 11 реалізацію сховища буде замінено на EF Core, маршрути й DTO не зміняться.

### Додаткові завдання

1. **Пагінація і пошук** — `GET /api/products?page=&pageSize=&search=` → `{ items, total, page, pageSize }`.
2. **FluentValidation** — `Validation/SaveProductRequestValidator.cs` + `ValidationFilter<T>` через `AddEndpointFilter`.
3. **DomainException → 409** — окремий `Infrastructure/DomainExceptionHandler.cs` (дубль SKU).
4. **Інтеграційні тести** — `tests/Api.Tests` на `WebApplicationFactory<Program>`: POST → 201, GET за `Location` → 200, повний CRUD, 400/404/409/415/500, пагінація, OpenAPI.

---

## Лабораторна 9: конфігурація, шляхи, JSON, secrets

### Профілі

Профіль вибирається змінною `CROSSAPP_ENVIRONMENT` (за замовчуванням `Development`) і підключає `appsettings.{профіль}.json` поверх `appsettings.json`.

| Профіль | Файл | Логування (`Logging:MinimumLevel`) | Де лежать дані |
| --- | --- | --- | --- |
| *(база)* | `appsettings.json` | `Information` | `data/items.json` поруч із програмою (`AppContext.BaseDirectory`) |
| `Development` | `appsettings.Development.json` | `Debug` — детальний журнал | як у базі: `src/Cli/bin/Debug/net10.0/data/items.json` |
| `Production` | `appsettings.Production.json` | `Warning` | `Storage:Location = LocalApplicationData` → `%LOCALAPPDATA%\CrossApp\data\items.json` |

### Таблиця ключів

| Ключ | Значення за замовчуванням | Призначення |
| --- | --- | --- |
| `EnvironmentName` | `Development` | назва середовища (також видно в `config`) |
| `Logging:MinimumLevel` | `Information` | `Trace` / `Debug` / `Information` / `Warning` / `Error` |
| `Storage:DataPath` | `data` | каталог даних: відносний (від бази, див. `Location`) або абсолютний |
| `Storage:FileName` | `items.json` | ім'я файлу даних (без каталогів) |
| `Storage:Location` | `BaseDirectory` | `BaseDirectory` або `LocalApplicationData` — від чого відраховується відносний `DataPath` |
| `Warehouse:DefaultUnit` | `шт` | одиниця виміру для `add`, якщо її не вказано |
| `Integration:ApiKey` | — | **секрет**: лише user-secrets або змінна середовища; друкується тільки «присутній, довжина N» |

### Порядок джерел (пізніше перекриває раніше)

```
appsettings.json → appsettings.{профіль}.json → user-secrets → змінні CROSSAPP_* → аргументи командного рядка
```

Додатково проста змінна `CROSSAPP_DATA_PATH` перекриває `Storage:DataPath` (застосовується після збирання конфігурації).

### Перевизначення значень

Вкладений ключ у змінній середовища записується з подвійним підкресленням: `Storage:DataPath` → `CROSSAPP_Storage__DataPath`.

**bash (Git Bash)** — змінна діє на одну команду:

```bash
CROSSAPP_DATA_PATH=C:/temp/crossapp-data dotnet run --project src/Cli -- export
CROSSAPP_Storage__FileName=my.json dotnet run --project src/Cli -- config
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -- config
dotnet run --project src/Cli -- config --Storage:DataPath=C:/temp/cli-data     # аргумент командного рядка
```

**PowerShell** — змінна діє в поточному сеансі:

```powershell
$env:CROSSAPP_DATA_PATH = "C:\temp\crossapp-data"
dotnet run --project src/Cli -- export
$env:CROSSAPP_ENVIRONMENT = "Production"
Remove-Item Env:CROSSAPP_DATA_PATH, Env:CROSSAPP_ENVIRONMENT      # скинути
```

### Secret (`Integration:ApiKey`)

У репозиторії є лише `UserSecretsId` у `src/Cli/Cli.csproj`; значення зберігається поза репозиторієм.

```bash
dotnet user-secrets set "Integration:ApiKey" "local-dev-key" --project src/Cli
dotnet user-secrets list --project src/Cli
dotnet run --project src/Cli -- config            # ApiKey: присутній, довжина 13
git status --short                                # після set — без змін

# або змінною середовища (наприклад, на CI), вона перекриває user-secrets:
CROSSAPP_Integration__ApiKey=from-env dotnet run --project src/Cli -- config
```

| ОС | Де лежить `secrets.json` |
| --- | --- |
| Windows | `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json` |
| Linux / macOS | `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json` |

`user-secrets` — лише для локальної розробки (відкритий JSON у профілі користувача, без шифрування); для розгорнутого застосунку — змінні середовища або сховище секретів.

### Шляхи без жорстких літералів

- Усі шляхи будуються через `Path.Combine` / `Path.GetFullPath`, а не конкатенацією рядків із `\` чи `/` — роздільник підставляє платформа.
- Базовий каталог — `AppContext.BaseDirectory`, а не поточний робочий каталог. Тому запуск із кореня solution й із `src/Cli` дає **той самий** файл даних.
- Перевірка: `git grep -nE 'C:\\|/home/' -- src` має бути порожнім.

### JSON-формат і атомарний запис

- `CatalogJson` (Core/Storage) — єдиний опис формату: camelCase, відступи, кирилиця читабельна (`UnsafeRelaxedJsonEscaping`, не `\u0426`), `null`-поля не записуються, читання нечутливе до регістру (старі PascalCase-файли читаються).
- Запис усієї колекції атомарний: тимчасовий файл `.{ім'я}.{guid}.tmp` у тому самому каталозі + `File.Move(..., overwrite: true)`. Читач бачить або старий, або новий файл повністю.
- Зіпсований JSON → `InvalidDataException` із назвою файлу (без stack trace у консолі).

### Команди CLI

| Команда | Що робить |
| --- | --- |
| `export [--out <файл>]` | записує всю колекцію в JSON; якщо файл даних порожній — експортує демонстраційний `SampleData` |
| `import [--path <файл>]` | асинхронно читає JSON і додає записи у файл даних (ідемпотентно); `--stream`, `--progress`, `--cancel`, `--timeout <ms/s>` |
| `list` | виводить вміст файлу даних |
| `add <sku> <назва> <к-сть> [одиниця]` | додає товар у файл даних |
| `config` | друкує активну конфігурацію (секрет — лише факт наявності) |

Без `--path` команда `import` читає файл даних (якщо він є), інакше вбудований `data/catalog.json`. Файл, створений `export`, можна імпортувати назад: у лаб. 9 нульовий залишок (наприклад, G-018) допустимий, тоді як `--file` (лаб. 8) і далі відхиляє записи з кількістю 0 через `DomainException`.

### Перевірка переносимості

```bash
cd /c/dev/CrossApp && dotnet run --project src/Cli -- config | grep "Файл даних"
cd /c/dev/CrossApp/src/Cli && dotnet run -- config | grep "Файл даних"      # той самий шлях
```

---

## Лабораторна 8: async/await, скасування, DomainException, тести (збережено)

```bash
dotnet run --project src/Cli -- --file                      # асинхронний імпорт у пам'ять: 17 записів
dotnet run --project src/Cli -- --file --cancel             # «Імпорт скасовано.»
dotnet run --project src/Cli -- --file --timeout 1ms        # скасування за таймаутом
dotnet run --project src/Cli -- --file --path data/bad_sample.json   # «Дані відхилено: Запис 1: кількість не може бути 0.»
dotnet run --project src/Cli -- --file --path missing.json  # «Файл не знайдено: …»
dotnet run --project src/Cli -- --file --stream             # додаткове 1: IAsyncEnumerable + [EnumeratorCancellation]
dotnet run --project src/Cli -- --file --progress           # додаткове 3: IProgress<int>
dotnet test tests/Core.Tests                                # unit-тести
dotnet test tests/Core.Tests --collect:"XPlat Code Coverage"  # додаткове 4: покриття
```

Додаткові завдання лаб. 8: **1)** потоковий імпорт (`JsonCatalogImporter.ReadStreamAsync`, `CatalogService.ImportStreamAsync`); **2)** зв'язані токени (`CreateLinkedTokenSource`, тест `Import_WithLinkedTokenSource_ProvesTimeoutTriggered`); **3)** `IProgress<int>`; **4)** покриття через `coverlet.collector`.
`DomainException` — порушення бізнес-правил (наприклад, кількість 0, пошкоджений запис), `ArgumentException` — некоректні аргументи, `IOException`/`JsonException` — технічні помилки, які не маскуються.

## Лабораторні 5–7 (збережено)

```bash
dotnet run --project src/Cli -- report-top                  # топ-5 за залишком
dotnet run --project src/Cli -- report-low | report-groups | report-sum
dotnet run --project src/Cli -- report-batches | report-top-batches | report-benchmark
dotnet run --project src/Cli -- report-top --cache --factory --list-only   # параметри сховища лаб. 5 (див. --help)
```

> Прапорець `--file` у будь-якій команді запускає асинхронний імпорт лаб. 8 (так було й раніше); файл даних лаб. 9 доступний командами `export`, `import`, `list`, `add`.

---

## Тести

```bash
dotnet test CrossApp.slnx                                     # усі xUnit-тести: Core.Tests + Api.Tests
dotnet test tests/Core.Tests                                  # 39 тестів xUnit (лаб. 8 — 16, лаб. 9 — 20, лаб. 10 — 3)
dotnet test tests/Api.Tests                                   # 24 інтеграційні тести API (лаб. 10)
dotnet run --project tests/DomainChecks                       # 56 перевірок (лаб. 4)
dotnet run --project tests/ServiceChecks                      # 44 перевірки (лаб. 5)
dotnet run --project tests/EventChecks                        # 34 перевірки (лаб. 6)
dotnet run --project tests/ReportChecks                       # 9 перевірок (лаб. 7)
```

Нові тести лаб. 9: `StorageOptionsTests` (відносний/абсолютний шлях, `LocalApplicationData`, захист від `FileName` з каталогами), `ConfigurationLayeringTests` (пізніше джерело перекриває раніше, `__` у змінних середовища, секрет за ключем), `FileCatalogStoreTests` (camelCase, кирилиця без `\uXXXX`, відсутність `.tmp`, зіпсований JSON, сумісність зі старим PascalCase-форматом), `CollectionRoundTripTests` (експорт → імпорт власного файлу з нульовим залишком; `--file` лаб. 8 лишається суворим).

---

## Definition of Done — лаб. 10

| Пункт | Стан | Як показати |
| --- | :---: | --- |
| CRUD відповідає через HTTP; OpenAPI/Scalar у Development описує всі маршрути | ✅ | `dotnet run --project src/Api` → http://localhost:5080/scalar/v1 |
| Валідація дає 400 з переліком полів, відсутність сутності — 404 | ✅ | POST з порожніми полями; GET неіснуючого id |
| Виняток не показує клієнтові деталей; сховище отримується через DI | ✅ | `/api/diagnostics/error` → 500 без stack trace; `AddCatalogStore` у `Program.cs` |
| Порт і команди запуску в README з прикладами curl | ✅ | розділ «Лабораторна 10» вище |
| Cli і тести працюють; build і test зелені; коміт `lab10` | ✅ | `dotnet build CrossApp.slnx`, `dotnet test CrossApp.slnx` |

## Definition of Done — лаб. 9

| Пункт | Стан | Де |
| --- | :---: | --- |
| Експорт і імпорт колекції в JSON | ✅ | `export`, `import`, `CatalogJson` |
| Немає абсолютних шляхів і паролів у коді | ✅ | `git grep -nE 'C:\\|/home/' -- src` порожній |
| `appsettings.json` у репозиторії, без secrets | ✅ | `src/Cli/appsettings*.json` |
| `CROSSAPP_DATA_PATH` перекриває шлях із файлу | ✅ | `AppConfiguration.Load` |
| Secret із user-secrets або env; запуск з довільного cwd | ✅ | `config`, `AppContext.BaseDirectory` |
| `dotnet build` і `dotnet test` зелені; коміт `lab09` | ✅ | див. «Коміт» нижче |

## Коміт

```bash
bash scripts/tidy-structure.sh      # один раз: прибрати дублікати, розкласти docs по папках
git add -A
git status --short                  # переконатися, що secrets.json / items.json не потрапили
git commit -m "lab10: Minimal API CRUD, DTO, FluentValidation, ProblemDetails, OpenAPI/Scalar, Api.Tests"
```

Звіт і відповіді на питання для захисту: `docs/lab09/lab09-report.md`.
