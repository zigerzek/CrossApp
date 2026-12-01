# Захист лабораторної роботи № 9 — Warehouse (шляхи, JSON, конфігурація, secrets)

> Шпаргалка для захисту. Структура: вступ → **Definition of Done по пунктах** (що означає, де в коді, яку команду запустити, що сказати) → план демонстрації → питання й відповіді.
> Звіт з виводами: [lab09-report.md](lab09-report.md). Повний сценарій: `bash scripts/lab09-demo.sh`.

---

## 0. Вступ: що сказати на початку (≈1 хв)

> «Предметна область — склад (**Warehouse**), сутність `Goods` (`id, sku, name, unit, quantity`). У дев'ятій лабораторній я прибрав із коду жорстко прописані шляхи й налаштування і виніс їх у конфігурацію.
>
> 1. Конфігурація збирається з п'яти джерел: `appsettings.json` → `appsettings.{Development|Production}.json` → **user-secrets** → змінні середовища з префіксом `CROSSAPP_` → аргументи командного рядка. Пізніше джерело перекриває раніше.
> 2. Налаштування типізовані: `config.Get<AppOptions>()` заповнює `AppOptions` (`Logging`, `Storage`, `Warehouse`).
> 3. Шлях до файлу даних будується через `Path.Combine` від `AppContext.BaseDirectory` (або `LocalApplicationData` у Production), тому програма працює з будь-якого робочого каталогу. Окрема змінна `CROSSAPP_DATA_PATH` перекриває шлях.
> 4. Секрет `Integration:ApiKey` зберігається в user-secrets (поза репозиторієм) і ніколи не друкується — лише «присутній, довжина N».
> 5. Уся колекція експортується/імпортується в JSON (`export` / `import`): camelCase, читабельна кирилиця, **атомарний запис** через `.tmp` + `File.Move`.
> 6. `dotnet build` і `dotnet test` зелені — 36 тестів xUnit, з них 20 нових для лаб. 9. Функціонал лаб. 1–8 збережено.»

---

## 1. Definition of Done — пункт за пунктом

Таблиця з README (розділ «Definition of Done — лаб. 9»):

| # | Пункт DoD | Стан | Доказ |
| --- | --- | :---: | --- |
| 1 | Експорт і імпорт колекції в JSON | ✅ | `export`, `import`, `CatalogJson` |
| 2 | Немає абсолютних шляхів і паролів у коді | ✅ | `git grep -nE 'C:\\|/home/' -- src` порожній |
| 3 | `appsettings.json` у репозиторії, без secrets | ✅ | `src/Cli/appsettings*.json` |
| 4 | `CROSSAPP_DATA_PATH` перекриває шлях із файлу | ✅ | `AppConfiguration.Load` |
| 5 | Secret із user-secrets або env; запуск з довільного cwd | ✅ | `config`, `AppContext.BaseDirectory` |
| 6 | `dotnet build` і `dotnet test` зелені; коміт `lab09` | ✅ | коміт `450a3d2` |

Нижче — як захистити **кожен** пункт.

---

### DoD 1. Експорт і імпорт колекції в JSON

**Що означає:** вся колекція товарів записується в один JSON-файл і читається назад без втрат.

**Де в коді:**
- [src/Core/Storage/CatalogJson.cs](../../src/Core/Storage/CatalogJson.cs) — **єдине місце**, де описано формат файлу (`Options`, `Serialize`, `Deserialize`, `WriteAtomic`).
- [src/Cli/Commands/DataCommands.cs](../../src/Cli/Commands/DataCommands.cs) — команди `export`, `list`, `add`, `config`.
- [src/Cli/Commands/ImportCommand.cs](../../src/Cli/Commands/ImportCommand.cs) — асинхронний `import` (з лаб. 8: `--stream`, `--progress`, `--cancel`, `--timeout`).
- [src/Core/Storage/FileCatalogStore.cs](../../src/Core/Storage/FileCatalogStore.cs) — сховище над файлом даних.

**Налаштування серіалізатора (показати і пояснити кожен рядок):**
```csharp
WriteIndented = true,                                  // читабельні відступи
PropertyNamingPolicy = JsonNamingPolicy.CamelCase,     // Sku → "sku"
PropertyNameCaseInsensitive = true,                    // старі PascalCase-файли теж читаються
Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // "Цемент", а не "\u0426\u0435..."
DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
```

**Атомарний запис:**
```csharp
File.WriteAllText(temporary, Serialize(items));   // 1. пишемо у .tmp у тому самому каталозі
File.Move(temporary, target, overwrite: true);    // 2. атомарно підміняємо
// finally: якщо .tmp лишився — видаляємо
```
Що сказати: «Якщо програма впаде посеред запису, основний файл лишиться старим і цілим. `.tmp` створюється в тому самому каталозі, бо `Move` в межах одного тому — це перейменування, а не копіювання. А в `FileCatalogStore` кеш оновлюється тільки після успішного запису».

**Демонстрація:**
```bash
dotnet run --project src/Cli -- export          # "Експортовано 18 записів." + превʼю файлу
dotnet run --project src/Cli -- list
dotnet run --project src/Cli -- import          # другий запуск — 0 нових (ідемпотентність)
dotnet run --project src/Cli -- add SKU-500 "Гвинт" 25   # одиниця з Warehouse:DefaultUnit = "шт"
```

**Обробка помилок (обовʼязково показати — це частина «готовності»):**
```bash
printf '[ { "id": ' > broken.json
dotnet run --project src/Cli -- import --path broken.json   # повідомлення без stack trace
dotnet run --project src/Cli -- import --path missing.json  # файл не знайдено — зрозуміле повідомлення
```
Зіпсований файл даних → `InvalidDataException("Некоректний каталог '…': …")`, кеш не змінюється, бо публікується лише після перевірки **всього** файлу.

**Тести:** `FileCatalogStoreTests` (camelCase, кирилиця без `\uXXXX`, відсутність `.tmp`, зіпсований JSON, сумісність з PascalCase), `CollectionRoundTripTests` (експорт → імпорт власного файлу).

---

### DoD 2. Немає абсолютних шляхів і паролів у коді

**Доказ:**
```bash
git grep -nE 'C:\\|/home/' -- src     # порожньо
git grep -n "local-dev-key" -- src     # порожньо (значення секрету не в коді)
```

**Як будується шлях** — [src/Core/Configuration/AppOptions.cs](../../src/Core/Configuration/AppOptions.cs), `StorageOptions`:
```csharp
if (Path.IsPathRooted(DataPath)) return Path.GetFullPath(DataPath);   // абсолютний з конфігурації — як є
string anchor = baseDir;                                               // AppContext.BaseDirectory
if (Location == StorageLocation.LocalApplicationData)
    anchor = Path.Combine(Environment.GetFolderPath(SpecialFolder.LocalApplicationData), "CrossApp");
return Path.GetFullPath(Path.Combine(anchor, DataPath));
```
`ResolveFullPath` додатково викликає `Directory.CreateDirectory(root)` і перевіряє, що `FileName` — це саме імʼя файлу без каталогів.

**Що сказати:** «Абсолютний шлях може прийти тільки ззовні — з конфігурації чи змінної середовища, але не з коду. `Path.Combine` підставляє правильний роздільник для ОС, `GetFullPath` нормалізує `..`».

**Пастка, про яку можуть спитати:** `Path.Combine("C:\\app", "C:\\other")` поверне `C:\other` — другий абсолютний аргумент «перемагає». Тому `FileName` перевіряється: `Path.GetFileName(FileName) == FileName`.

---

### DoD 3. `appsettings.json` у репозиторії, без secrets

**Файли:**
| Файл | Що в ньому |
| --- | --- |
| `appsettings.json` | базові значення: `Logging:MinimumLevel=Information`, `Storage` (`data`, `items.json`, `BaseDirectory`), `Warehouse:DefaultUnit=шт` |
| `appsettings.Development.json` | `MinimumLevel=Debug` |
| `appsettings.Production.json` | `MinimumLevel=Warning`, `Storage:Location=LocalApplicationData` |

- У `Cli.csproj`: `<None Update="appsettings*.json" CopyToOutputDirectory="PreserveNewest" />` — файли копіюються в `bin/`, звідки їх читає `SetBasePath(AppContext.BaseDirectory)`.
- Ключа `Integration:ApiKey` **немає** в жодному appsettings — він приходить тільки з user-secrets або env.
- `.gitignore` виключає `secrets.json`, `appsettings.Local.json`, `.env`, `**/data/items.json`, `*.tmp`.

**Демонстрація профілів:**
```bash
dotnet run --project src/Cli -- config                          # Development: видно [debug]-рядки
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -- config   # Warning, дані в %LOCALAPPDATA%\CrossApp\data
```
PowerShell-варіант: `$env:CROSSAPP_ENVIRONMENT="Production"; dotnet run --project src/Cli -- config; Remove-Item Env:CROSSAPP_ENVIRONMENT`

**Чому так розділено:** у розробці дані поруч зі збіркою (чистяться разом з `bin/`); у розгорнутій програмі каталог програми (наприклад, `Program Files`) може бути недоступний для запису.

---

### DoD 4. `CROSSAPP_DATA_PATH` перекриває шлях із файлу

**Де:** [src/Cli/Configuration/AppConfiguration.cs](../../src/Cli/Configuration/AppConfiguration.cs), метод `Load`:
```csharp
IConfiguration config = new ConfigurationBuilder()
    .SetBasePath(baseDir)
    .AddJsonFile("appsettings.json", optional: false)
    .AddJsonFile($"appsettings.{profile}.json", optional: true)
    .AddUserSecrets(typeof(AppConfiguration).Assembly, optional: true)
    .AddEnvironmentVariables("CROSSAPP_")
    .AddCommandLine(commandLineArgs)
    .Build();
...
string? simpleOverride = Environment.GetEnvironmentVariable("CROSSAPP_DATA_PATH");
DataPath = dataPathOverride ?? options.Storage.DataPath
```

**Демонстрація «до/після»:**
```bash
dotnet run --project src/Cli -- config | grep "Файл даних"
CROSSAPP_DATA_PATH=C:/temp/crossapp-data dotnet run --project src/Cli -- export
```
PowerShell:
```powershell
$env:CROSSAPP_DATA_PATH="C:\temp\crossapp-data"; dotnet run --project src/Cli -- export; Remove-Item Env:CROSSAPP_DATA_PATH
```

**Ще два способи перевизначення (бонус, показати якщо є час):**
```bash
CROSSAPP_Storage__FileName=custom.json dotnet run --project src/Cli -- config   # вкладений ключ через "__"
dotnet run --project src/Cli -- config --Storage:DataPath=tmp-data             # командний рядок — найвищий пріоритет
```

**Що сказати:** «`CROSSAPP_DATA_PATH` — проста змінна, яку вимагає завдання; паралельно працює стандартна схема `CROSSAPP_Storage__DataPath`, бо `:` не можна використовувати в іменах змінних середовища на всіх ОС, тому замість нього `__`. Префікс `CROSSAPP_` при читанні обрізається».

**Тести:** `ConfigurationLayeringTests` (пізніше джерело перекриває раніше, незачеплені ключі зберігаються, `__` у змінних середовища), `StorageOptionsTests`.

---

### DoD 5. Secret із user-secrets або env; запуск з довільного cwd

**user-secrets:**
```bash
dotnet user-secrets set "Integration:ApiKey" "local-dev-key" --project src/Cli
dotnet user-secrets list --project src/Cli
dotnet run --project src/Cli -- config | grep ApiKey      # ApiKey: присутній, довжина 13
git status                                                 # чисто — секрет не в репозиторії
```
- `UserSecretsId` = `78e79000-18df-407f-ad51-0c2efa4a8b9d` у `Cli.csproj` — комітиться (це лише ідентифікатор).
- Значення лежить у `%APPDATA%\Microsoft\UserSecrets\78e79000-…\secrets.json` (Linux/macOS: `~/.microsoft/usersecrets/<id>/secrets.json`).
- Секрет ніколи не друкується: `ApiKeyStatus => $"ApiKey: присутній, довжина {ApiKey.Length}"`.
- Секрет свідомо **не** в `AppOptions` — читається напряму `config["Integration:ApiKey"]`, щоб випадково не вивести його разом з налаштуваннями.

**Через env (перекриває user-secrets):**
```bash
CROSSAPP_Integration__ApiKey=from-env dotnet run --project src/Cli -- config | grep ApiKey   # довжина 8
```

**Довільний cwd:**
```bash
dotnet run --project src/Cli -- config | grep "Файл даних"
cd src/Cli && dotnet run -- config | grep "Файл даних"      # той самий шлях
```
**Що сказати:** «База — `AppContext.BaseDirectory` (каталог зібраних dll), а не `Environment.CurrentDirectory`, який залежить від того, звідки запустили процес».

---

### DoD 6. `dotnet build` і `dotnet test` зелені; коміт `lab09`

```bash
dotnet build CrossApp.slnx
dotnet test tests/Core.Tests        # Passed: 36 (лаб. 8 — 16, лаб. 9 — 20), Failed: 0
git log --oneline -1                # 450a3d2 lab09: appsettings, user-secrets, CROSSAPP_* env, JSON import/export, atomic write
```

Нові тестові класи лаб. 9:
| Клас | Тестів | Що перевіряє |
| --- | :---: | --- |
| `StorageOptionsTests` | 8 (4 `[Fact]` + `[Theory]` з 4 випадками) | відносний/абсолютний шлях, `LocalApplicationData`, заборона `FileName` з каталогами |
| `ConfigurationLayeringTests` | 4 | порядок джерел, біндинг enum і вкладених ключів, `__`, секрет за ключем |
| `FileCatalogStoreTests` | 6 | camelCase, кирилиця, немає `.tmp`, зіпсований JSON, PascalCase-сумісність |
| `CollectionRoundTripTests` | 2 | експорт → імпорт власного файлу; `--file` лаб. 8 лишається суворим |

Разом 8 + 4 + 6 + 2 = **20** нових тестів (перевірено: `Passed: 36, Failed: 0`).

Тести не залежать від реального `%APPDATA%` чи cwd: конфігурація збирається з `AddInMemoryCollection`, файли — у тимчасовому каталозі, який прибирається.

---

## 2. План демонстрації (5–7 хвилин)

1. `dotnet build` + `dotnet test` → зелено (DoD 6).
2. `config` → профіль, рівень логів, шлях, `ApiKey: не заданий` (DoD 3).
3. `dotnet user-secrets set …` → `config` → `ApiKey: присутній, довжина 13`; `git status` чистий (DoD 5).
4. `export` → відкрити `items.json` у редакторі: camelCase, кирилиця читабельна (DoD 1).
5. `CROSSAPP_DATA_PATH=…` → новий файл в іншому каталозі (DoD 4).
6. Запуск із `src/Cli` → той самий файл (DoD 5).
7. `CROSSAPP_ENVIRONMENT=Production config` → `LocalApplicationData`, `Warning` (DoD 3).
8. Зіпсований JSON → зрозуміле повідомлення без stack trace (DoD 1).
9. `git grep -nE 'C:\\|/home/' -- src` → порожньо (DoD 2).

Або все одразу: `bash scripts/lab09-demo.sh` (Git Bash) — 15 кроків з підписами.

---

## 3. Питання для захисту — короткі відповіді

1. **`Environment.CurrentDirectory` vs `AppContext.BaseDirectory`?** Перший — звідки запущено процес (змінюється від способу запуску); другий — де лежать зібрані файли програми (стабільний).
2. **Чому `Path.Combine`, а не `+ "\\" +`?** Правильний роздільник для ОС, немає подвійних/відсутніх слешів, разом з `GetFullPath` нормалізує `..`.
3. **Коли `SpecialFolder.LocalApplicationData`?** Для даних розгорнутої програми, які належать користувачу і мають пережити оновлення/перевстановлення програми. Windows: `C:\Users\<user>\AppData\Local`, Linux: `~/.local/share`.
4. **Порядок джерел конфігурації?** `appsettings.json` → `appsettings.{Env}.json` → user-secrets → env → command line. Пізніше перекриває раніше, незачеплені ключі лишаються.
5. **Як записати `Storage:DataPath` у змінну середовища?** `Storage__DataPath`, з префіксом — `CROSSAPP_Storage__DataPath`.
6. **Де лежать user-secrets і чому не для продакшену?** У профілі користувача поза репозиторієм; це звичайний **нешифрований** JSON, призначений лише для локальної розробки. У продакшені — змінні середовища / Azure Key Vault / інше сховище секретів.
7. **Що робить `PropertyNamingPolicy = CamelCase`?** `Sku` → `sku` при записі; при читанні імена зіставляються за тією ж політикою (у нас ще `PropertyNameCaseInsensitive`).
8. **Чому кирилиця виходить як `\u0426`?** Серіалізатор за замовчуванням екранує не-ASCII для безпеки в HTML. `UnsafeRelaxedJsonEscaping` це вимикає; безпечно, бо наш JSON не вбудовується в HTML.
9. **Навіщо `.tmp` + `File.Move`?** Атомарність: читач бачить або старий, або новий файл повністю; збій посеред запису не псує дані.

### Можливі додаткові («каверзні») питання

- **Що буде, якщо видалити `appsettings.json`?** Виняток при старті — він `optional: false`, без нього немає базових значень. Профільний файл `optional: true`.
- **Що буде, якщо задати неіснуючий профіль `CROSSAPP_ENVIRONMENT=Staging`?** Працює на базових значеннях з `appsettings.json` — профільний файл необовʼязковий.
- **Чому user-secrets підключено і в Production?** `optional: true` — якщо файлу немає (на сервері), джерело просто порожнє. На сервері секрет дає env, який стоїть пізніше й перекриває.
- **`reloadOnChange: false` — чому?** CLI-програма короткоживуча, читає конфігурацію один раз при старті; відстежувати зміни файлу немає сенсу.
- **Чим відрізняється `config["Key"]` від `config.Get<AppOptions>()`?** Перше — рядок за ключем; друге — біндинг усього дерева в типізований обʼєкт (з перетворенням типів, у т.ч. рядок → enum `StorageLocation`).
- **Що буде, якщо `Storage:FileName = "../evil.json"`?** `ArgumentException` — імʼя файлу не може містити каталогів.
- **Чому `Directory.CreateDirectory` без перевірки `Exists`?** Він ідемпотентний — якщо каталог є, нічого не робить.
- **Чому не `File.Replace`?** `File.Replace` вимагає, щоб цільовий файл уже існував; `File.Move(..., overwrite: true)` працює і для першого запису.
- **Чим нульовий залишок у `import` відрізняється від `--file` лаб. 8?** `import` має читати назад власний експорт (там може бути G-018 з кількістю 0); `--file` лаб. 8 лишився суворим і кидає `DomainException`.
- **Як переконатися, що секрет не потрапив у git?** `git status` чистий, `git grep "<значення>"` порожній; `secrets.json` у `.gitignore` і фізично лежить поза репозиторієм.
