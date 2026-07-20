# JIT и AOT компиляция: ReadyToRun и NativeAOT

Демо-решение к занятию курса OTUS **«C# Expert»**.

Девять проектов, которые отвечают на три вопроса:

1. **Почему первый вызов метода дороже второго** и из чего складывается холодный старт.
2. **Что даёт ReadyToRun** и почему за него не приходится платить кодом.
3. **Что даёт NativeAOT**, что при этом ломается и как это чинить.

Сопутствующие документы: [LESSON.md](LESSON.md) — план занятия, [TASKS.md](TASKS.md) — задания и вопросы,
[QUICKSTART.md](QUICKSTART.md) — шпаргалка по командам, [CODE_DIFFERENCES.md](CODE_DIFFERENCES.md) —
построчное сравнение JIT → R2R → NativeAOT.

---

## Требования

| Что | Зачем | Проверка |
|---|---|---|
| **.NET 10 SDK** | TFM всех проектов — `net10.0` | `dotnet --version` |
| **C++ toolchain (Windows)** | без него `PublishAot` не слинкует нативный образ | см. ниже |
| PowerShell 5.1+ / pwsh | скрипт `RunComparison.ps1` | `$PSVersionTable` |

TFM задан **один раз** в `Directory.Build.props`:

```xml
<TargetFramework>net10.0</TargetFramework>
```

Раньше проекты жили на `net9.0`, а `WebAppDemo` — вообще на `net7.0` (фреймворк снят с поддержки).
Теперь переезд на следующий .NET — правка одной строки; скрипты сравнения читают TFM из этого же файла,
а не хардкодят его.

### C++ toolchain для NativeAOT

NativeAOT — это настоящая линковка нативного образа, поэтому на Windows нужен
**workload «Desktop development with C++»** в Visual Studio Installer
(достаточно Build Tools, полная IDE не обязательна). На Linux — `clang` и `zlib1g-dev`.

#### Troubleshooting: `error MSB3073: "vswhere.exe" не является внутренней или внешней командой`

Классический симптом на Windows: SDK не может найти установленный toolchain, потому что
каталог с `vswhere.exe` отсутствует в `PATH`. Лечится добавлением каталога в `PATH`
**в той же сессии, из которой запускается публикация**:

```powershell
$env:PATH = "C:\Program Files (x86)\Microsoft Visual Studio\Installer;$env:PATH"
dotnet publish JsonSerializationAOT -c Release -r win-x64
```

Если ошибка не ушла — значит workload действительно не установлен:

```powershell
# из Visual Studio Installer или командой
winget install Microsoft.VisualStudio.2022.BuildTools --override "--quiet --add Microsoft.VisualStudio.Workload.VCTools"
```

Диагностика без публикации: `dotnet publish ... -r win-x64 -v:n` — в логе видно,
на каком таргете (`_ComputeLinkerArgs` / `LinkNative`) всё встало.

---

## Карта решения

| Проект | Что демонстрирует | Как запускать |
|---|---|---|
| **JITDemo** | Налог на первый вызов, переход Tier-0 → Tier-1, OSR, Dynamic PGO | `dotnet run --project JITDemo -c Release` |
| **R2R** | Холодный старт «делового» приложения: много разных методов, каждый вызван один раз | `dotnet publish R2R -c Release -r win-x64` |
| **AotDemo** | «Музей несовместимости»: 7 вещей, которые ломаются под NativeAOT | `dotnet run --project AotDemo -c Release -p:PublishAot=false`, затем `dotnet publish AotDemo -c Release -r win-x64` |
| **ReflectionDemo** | Reflection.Emit и AOT-совместимые замены той же задачи | `dotnet run --project ReflectionDemo -c Release -p:PublishAot=false` |
| **AotPInvokeDemo** | Контрпример: `[LibraryImport]` под AOT работает лучше, чем под JIT | `dotnet publish AotPInvokeDemo -c Release -r win-x64` |
| **JsonSerializationJIT** | Эталон: рефлексивный `System.Text.Json` на чистом JIT | `dotnet publish JsonSerializationJIT -c Release` |
| **JsonSerializationR2R** | Тот же код побуквенно + `PublishReadyToRun` | `dotnet publish JsonSerializationR2R -c Release -r win-x64` |
| **JsonSerializationAOT** | `JsonSerializerContext` вместо рефлексии + `PublishAot` | `dotnet publish JsonSerializationAOT -c Release -r win-x64` |
| **WebAppDemo** | Blazor Server: R2R на «тяжёлом» ASP.NET-старте; NativeAOT здесь принципиально неприменим | `dotnet run --project WebAppDemo -c Release` |

### Как устроено решение

* `Directory.Build.props` — единственное место, где живут TFM, `LangVersion`, `Nullable`
  и включение анализаторов.
* `IsAotCompatible=true` включён **везде**, а не только в AOT-проектах. Это осознанно:
  предупреждения `IL2xxx`/`IL3xxx` должны появляться на сборке обычного JIT-проекта,
  задолго до того, как кто-то решит попробовать AOT. Отключается точечно через
  `<SkipAotAnalyzers>true</SkipAotAnalyzers>` там, где демо намеренно нарушает правила
  (`JITDemo`, `R2R`, `WebAppDemo`).
* `Shared/StartupProbe.cs` подключается ко всем консольным демо через `<UseSharedProbe>true</UseSharedProbe>` —
  метрика во всех проектах считается **одинаково**.
* `Shared/JsonWorkload.cs` + `StartupProbe` подключаются через `<UseJsonWorkload>true</UseJsonWorkload>`
  к трём JSON-проектам. Модель данных и сценарий замера у них **общие**.

### Главная метрика — `StartupProbe.TimeToFirstManagedCode`

`DateTime.Now - Process.GetCurrentProcess().StartTime`: время от создания процесса операционной системой
до первой строки нашего управляемого кода. Именно это платит пользователь CLI-утилиты и именно
это превращается в cold start у serverless-функции. `Stopwatch` внутри `Main` этого не измеряет —
к моменту его старта рантайм уже поднялся и самое дорогое уже произошло.

### Пауза только по флагу

Все демо завершаются сами. Пауза — только при явном `--pause`:

```powershell
.\JsonSerializationAOT\bin\Release\net10.0\win-x64\publish\JsonSerializationAOT.exe --pause
```

Раньше демо звали `Console.ReadKey()` безусловно, из-за чего скрипты сравнения зависали навсегда.

---

## Быстрый старт

```powershell
# 1. Всё собирается
dotnet build -c Release

# 2. Увидеть, как работает JIT (разогрев, Tier-0 → Tier-1, OSR, PGO)
dotnet run --project JITDemo -c Release

# 3. Автоматическое сравнение трёх режимов на одинаковой нагрузке
.\RunComparison.ps1            # или RunComparison.bat

# 4. Посмотреть, что ломается под NativeAOT
dotnet run --project AotDemo -c Release -p:PublishAot=false   # честный JIT — всё ОК
dotnet publish AotDemo -c Release -r win-x64                  # читаем warning'и
.\AotDemo\bin\Release\net10.0\win-x64\publish\AotDemo.exe     # смотрим падения
```

`RunComparison.ps1` публикует три JSON-проекта, замеряет время сборки, размер артефакта
и холодный старт (медиана из N запусков, по умолчанию 5) и печатает сводную таблицу.

---

## Две вещи, о которых спотыкаются все

### 1. `dotnet build` и `dotnet run` игнорируют и R2R, и AOT

`PublishReadyToRun` и `PublishAot` работают **только** при `dotnet publish` с явным RID:

```powershell
dotnet publish R2R -c Release -r win-x64      # R2R реально применился
dotnet build   R2R -c Release                 # свойство молча проигнорировано
```

Без `-r win-x64` оба свойства тоже не сработают: и R2R, и NativeAOT компилируют
под конкретную архитектуру, «нейтрального» варианта не существует.

Отсюда же историческая ошибка в этом репозитории: проект назывался `R2R`,
но свойства `PublishReadyToRun` в нём **не было** — то есть «R2R-демо» много занятий подряд
работало как обычный JIT. Имя проекта ничего не включает; включают свойства.

### 2. `PublishAot=true` меняет поведение уже при `dotnet run`

Неочевидный, но важный факт: `PublishAot=true` в `.csproj` включает **feature switches**
ещё до всякой нативной компиляции. При обычном `dotnet run` вы получаете:

* `RuntimeFeature.IsDynamicCodeSupported == false`;
* отключённый рефлексивный `System.Text.Json` (`JsonSerializerIsReflectionEnabledByDefault=false`);
* урезанную глобализацию, если включён `InvariantGlobalization`.

Это фича, а не баг: ошибки ловятся при обычном запуске, а не после долгой публикации.
Но чтобы получить **честный JIT-прогон** `AotDemo` и `ReflectionDemo`, свойство нужно погасить явно:

```powershell
dotnet run --project AotDemo -c Release -p:PublishAot=false
```

Разница между двумя запусками (`-p:PublishAot=false` и без него) — отдельный сюжет занятия.

---

## Сравнение трёх режимов

| Ось | JIT | ReadyToRun | NativeAOT |
|---|---|---|---|
| **Холодный старт** | худший: каждый метод компилируется при первом вызове | заметно лучше JIT: машинный код уже в сборке | лучший: рантайм не поднимается, компилировать нечего |
| **Пиковая производительность** | лучшая: Tier-1 + Dynamic PGO по реальным данным | как у JIT: горячие методы рантайм перекомпилирует в Tier-1 поверх R2R | чуть ниже JIT на долгой нагрузке — профиля исполнения у компилятора не было |
| **Размер артефакта** | наименьший, но требует установленного .NET | больше JIT (в сборке лежат и IL, и машинный код) | один самодостаточный файл; `JsonSerializationAOT` — **2,31 МБ** (измерено; `.pdb` ещё 10 МБ, но в поставку не идёт) |
| **Время сборки** | быстрое | среднее (ориентировочно единицы-десятки секунд) | самое медленное: полноценная линковка нативного образа |
| **Рефлексия / `dynamic`** | полная поддержка | полная поддержка | `Reflection.Emit`, `Expression.Compile()`, загрузка сборок — не работают; `dynamic` и `MakeGenericType` — «серая зона», работают не всегда; обычная рефлексия — только по типам, пережившим обрезку |
| **Кроссплатформенность** | одна сборка на все RID | публикация под конкретный RID | публикация под конкретный RID, кросс-компиляция ограничена |
| **Требования к коду** | нет | **нет** | есть: сорс-генераторы, `[LibraryImport]`, отказ от позднего связывания |
| **Требования к окружению** | .NET runtime на машине | .NET runtime на машине (если не self-contained) | C++ toolchain на машине **сборки**; на машине запуска — ничего |

Числа времени старта на занятии меряются вживую (`RunComparison.ps1`) — они сильно зависят
от машины, диска и антивируса, поэтому здесь не приводятся. Измеренное и воспроизводимое
число ровно одно: **2,31 МБ** для NativeAOT-публикации `JsonSerializationAOT`.

---

## R2R не требует изменений кода. NativeAOT — требует

Это главный водораздел занятия.

**ReadyToRun** — это компромисс на уровне *сборки*, а не языка. Формат сборки остаётся тем же:
внутри лежит и машинный код, и IL. Если R2R-код оказался неподходящим (другая версия рантайма,
горячий метод достоин Tier-1), рантайм просто игнорирует его и джитит заново. Отсюда следствия:

* ни одной строки кода менять не нужно;
* рефлексия, `dynamic`, плагины, DI на рефлексии — всё продолжает работать;
* включается и выключается одним свойством, откат бесплатный;
* платим только временем сборки и размером артефакта.

Сравните `JsonSerializationJIT/Program.cs` и `JsonSerializationR2R/Program.cs` — они совпадают
побуквенно, кроме комментария в шапке. Вся разница живёт в `.csproj`.

**NativeAOT** — это компромисс на уровне *языка и рантайма*. JIT-компилятора в процессе нет вообще,
поэтому всё, что генерирует код в рантайме, перестаёт существовать. Плюс агрессивная обрезка:
всё, до чего не дотянулся статический анализ, физически вырезается из бинаря. Отсюда:

**Ломается всегда:**

* `Reflection.Emit`, `AssemblyBuilder`, `DynamicMethod` → `PlatformNotSupportedException`;
* `Expression.Compile()` — не спасение, он тоже требует JIT (интерпретируемый режим медленный и ограниченный);
* загрузка сборок в рантайме, плагины, `Assembly.Location` (файлов сборок в нативном образе нет);
* рефлексивный `System.Text.Json` → `JsonSerializerContext`;
* `[DllImport]` со сложным маршалингом → `[LibraryImport]` (обёртка генерируется сорс-генератором).

**Серая зона — и она опаснее явных поломок:**

* `dynamic` (DLR), `Type.GetType("строка")`, `MakeGenericType` — на современном ILC
  часто **работают**. Проверено на .NET 10: в демо `AotDemo` все три теста проходят
  под настоящим NativeAOT, хотя большинство статей в интернете (написанных под .NET 7)
  утверждают обратное.

  Опасность не в том, что рефлексия не работает, а в том, что она работает
  **непредсказуемо**: пройдёт на вашем наборе типов и упадёт в проде на другом.
  Особенно хрупок `MakeGenericType` с value-типами: для ссылочных типов рантайм
  переиспользует общий код (`__Canon`), а под каждую комбинацию value-типов нужна
  отдельная специализация, которую компилятор обязан был предвидеть.

  Единственный надёжный вывод: **не гадайте по статьям** — читайте предупреждения
  на сборке и гоняйте интеграционные тесты на *опубликованном нативном бинаре*.

Правило перевода на AOT формулируется одной фразой:
**«сгенерировать код в рантайме» → «сгенерировать код в компайл-тайме»**.
Инструменты: сорс-генераторы Roslyn, делегаты, дженерики, `switch`-таблицы вместо словаря `Type → Func`.
Подробности и все коды предупреждений — в [CODE_DIFFERENCES.md](CODE_DIFFERENCES.md).

---

## Когда что применять

### CLI-утилиты
**NativeAOT.** Пользователь запускает утилиту сотни раз в день, и каждый запуск оплачивает
холодный старт заново. Здесь разница между «мгновенно» и «полсекунды подумал» видна невооружённым глазом.
Бонус: один файл, никаких требований к машине пользователя. Ограничения AOT для утилиты обычно
не проблема — набор типов известен статически.

### Serverless: AWS Lambda, Azure Functions
**NativeAOT**, если рантайм это позволяет (для Lambda есть кастомный рантайм `provided.al2023`,
Azure Functions поддерживает isolated worker). Cold start здесь — это деньги и SLA:
функция может простаивать часами и подниматься на каждый запрос. Если AOT недоступен —
как минимум **ReadyToRun**, он не требует ничего менять в коде.

### Контейнеры и размер образа
**NativeAOT.** Самодостаточный бинарь позволяет уехать на `mcr.microsoft.com/dotnet/runtime-deps`
или вообще на distroless/scratch: в образе не нужен ни SDK, ни рантайм. Плюс меньше поверхность
атаки и быстрее pull при масштабировании. Если приложение зависит от рефлексивных библиотек —
**R2R + `PublishTrimmed`** как промежуточный шаг.

### Десктоп (WPF/WinForms)
**ReadyToRun.** NativeAOT для WPF/WinForms не поддерживается: XAML-инфраструктура и биндинги
построены на рефлексии. R2R при этом даёт ровно то, что нужно десктопу — быстрое появление
первого окна, без единого изменения в коде.

### Долгоживущие веб-сервисы
**JIT или R2R.** Сервис поднимается один раз и работает неделями — холодный старт амортизируется
до нуля, зато важна пиковая пропускная способность. Здесь JIT со своими Tier-1 и Dynamic PGO
вполне может **обогнать** NativeAOT: AOT-компилятор не видел ваших данных и не знает,
что тип за интерфейсом всегда один и тот же (демо 4 в `JITDemo`).
Практичный компромисс: **R2R** — быстрее поднимается при деплое и рестартах, а горячие методы
рантайм всё равно перекомпилирует в Tier-1.
Blazor Server (`WebAppDemo`) с NativeAOT несовместим в принципе. Minimal API — совместим,
но требует source-generated JSON и аккуратного DI.

### Отдельно: библиотеки
Если вы пишете NuGet-пакет — поставьте `<IsAotCompatible>true</IsAotCompatible>` и почините
предупреждения **до** того, как это сделают за вас ваши пользователи. Атрибуты
`[RequiresDynamicCode]` / `[RequiresUnreferencedCode]` на API, которые честно не совместимы,
переносят предупреждение на место вызова — это правильный способ быть честным с потребителем.

---

## Документация

* [Native AOT deployment](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)
* [ReadyToRun compilation](https://learn.microsoft.com/dotnet/core/deploying/ready-to-run)
* [Prepare .NET libraries for trimming](https://learn.microsoft.com/dotnet/core/deploying/trimming/prepare-libraries-for-trimming)
* [Trimming/AOT warnings (IL2026, IL2072, IL3050, IL3056 …)](https://learn.microsoft.com/dotnet/core/deploying/trimming/trim-warnings/)
* [System.Text.Json source generation](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/source-generation)
* [Source generation for P/Invoke (`LibraryImport`)](https://learn.microsoft.com/dotnet/standard/native-interop/pinvoke-source-generation)
* [Tiered compilation](https://learn.microsoft.com/dotnet/core/runtime-config/compilation)
* [Dynamic PGO](https://learn.microsoft.com/dotnet/core/runtime-config/compilation#profile-guided-optimization)
* [AOT-совместимость в ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/native-aot)

---

Материалы занятия: [LESSON.md](LESSON.md) · [TASKS.md](TASKS.md) · [QUICKSTART.md](QUICKSTART.md) · [CODE_DIFFERENCES.md](CODE_DIFFERENCES.md)
