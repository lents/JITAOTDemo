using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  ДЕМО 2. ReadyToRun — лечим холодный старт, не отказываясь от JIT
//
//  Программа имитирует типичный запуск делового приложения: поднять
//  конфигурацию, инициализировать подсистемы, показать первый экран.
//  Здесь нет «горячего цикла» — есть много РАЗНЫХ методов, каждый из
//  которых вызывается один раз. Это худший сценарий для JIT и лучший
//  для R2R.
//
//  Как увидеть эффект (build НЕ включает R2R, только publish!):
//      dotnet publish R2R -c Release -r win-x64 -p:PublishReadyToRun=false -o out-jit
//      dotnet publish R2R -c Release -r win-x64 -p:PublishReadyToRun=true  -o out-r2r
//      .\out-jit\R2R.exe
//      .\out-r2r\R2R.exe
//  Сравниваем строку «Время до первой строки C#» и «Итого холодный старт».
// ═══════════════════════════════════════════════════════════════════════════

StartupProbe.PrintBanner("ReadyToRun: холодный старт приложения");

Console.WriteLine("Имитация запуска приложения. Каждый шаг вызывается ОДИН раз —");
Console.WriteLine("значит каждый шаг оплачивает JIT-компиляцию из своего кармана.");
Console.WriteLine();
Console.WriteLine("   шаг                          время     доля");
Console.WriteLine("   " + new string('-', 60));

var steps = new (string Name, Action Run)[]
{
    ("Чтение конфигурации",      LoadConfiguration),
    ("Инициализация логирования", InitializeLogging),
    ("Разбор аргументов",         ParseArguments),
    ("Валидация правил (Regex)",  ValidateWithRegex),
    ("Построение модели",         BuildDomainModel),
    ("Форматирование первого экрана", RenderFirstScreen),
};

var elapsed = new double[steps.Length];
var total = Stopwatch.StartNew();

for (int i = 0; i < steps.Length; i++)
{
    var sw = Stopwatch.StartNew();
    steps[i].Run();
    sw.Stop();
    elapsed[i] = sw.Elapsed.TotalMilliseconds;
}

total.Stop();

double max = elapsed.Max();
for (int i = 0; i < steps.Length; i++)
{
    double share = elapsed[i] / total.Elapsed.TotalMilliseconds * 100;
    Console.WriteLine($"   {steps[i].Name,-30}{elapsed[i],7:N1} мс {share,5:N0}%  {Bench.Bar(elapsed[i], max, 20)}");
}

Console.WriteLine("   " + new string('-', 60));
Console.WriteLine($"   {"ИТОГО холодный старт",-30}{total.Elapsed.TotalMilliseconds,7:N1} мс");
Console.WriteLine();

// А теперь — тот же самый код второй раз. Всё уже скомпилировано.
var second = Stopwatch.StartNew();
foreach (var (_, run) in steps) run();
second.Stop();

Console.WriteLine($"   Повторный прогон того же кода : {second.Elapsed.TotalMilliseconds,7:N1} мс");
Console.WriteLine($"   Налог на компиляцию           : {total.Elapsed.TotalMilliseconds - second.Elapsed.TotalMilliseconds,7:N1} мс");
Console.WriteLine();
Console.WriteLine("""
   [i] Вот этот «налог» R2R и убирает: машинный код уже лежит в сборке.
       Но R2R-код консервативнее JIT-кода (компилировался без знания
       точной версии рантайма и без профиля), поэтому рантайм со временем
       перекомпилирует горячие методы в Tier-1 поверх R2R.

   [?] Вопросы:
       1) Почему `dotnet build` не даёт R2R, а `dotnet publish` — даёт?
       2) Почему для R2R обязателен -r win-x64, а для обычной публикации нет?
       3) R2R-сборка содержит и машинный код, И IL. Зачем ей IL?
   """);

StartupProbe.PrintFooter();
StartupProbe.PauseIfInteractive(args);


// ═══════════════════ шаги «запуска приложения» ═════════════════════════════
// Важно: каждый метод трогает СВОЮ подсистему BCL, чтобы разогрев одного
// не оплачивал разогрев другого.

static void LoadConfiguration()
{
    // Разбор «конфига» — строки, словари, преобразования типов
    var raw = """
        timeout=30
        retries=5
        endpoint=https://api.example.com/v1
        features=cache,metrics,tracing
        """;

    var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries))
    {
        var parts = line.Split('=', 2);
        if (parts.Length == 2) config[parts[0].Trim()] = parts[1].Trim();
    }

    Bench.Consume(int.Parse(config["timeout"]) + config.Count);
}

static void InitializeLogging()
{
    // Форматирование с культурой — тянет за собой глобализацию
    var sb = new StringBuilder(1024);
    for (int i = 0; i < 200; i++)
        sb.AppendLine($"[{DateTime.UtcNow:O}] INFO  Запись #{i,-4} значение={i * 3.14159:F4}");

    Bench.Consume(sb.Length);
}

static void ParseArguments()
{
    string[] argv = ["--verbose", "--out=./result.json", "--threads=8", "--dry-run"];
    var parsed = argv
        .Where(a => a.StartsWith("--", StringComparison.Ordinal))
        .Select(a => a[2..].Split('=', 2))
        .ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "true");

    Bench.Consume(parsed.Count);
}

static void ValidateWithRegex()
{
    // Regex — чемпион по стоимости первого вызова:
    // разбор шаблона + построение автомата + (в интерпретируемом режиме) его обход
    string[] emails = ["a@b.ru", "плохой", "student@otus.ru", "x@y", "no-reply@example.com"];
    int valid = 0;
    foreach (var e in emails)
        if (Regex.IsMatch(e, @"^[\w.+-]+@[\w-]+\.[\w.-]+$")) valid++;

    Bench.Consume(valid);
}

static void BuildDomainModel()
{
    // Дженерики: для каждой комбинации ссылочных типов JIT переиспользует код,
    // а для value-типов генерирует отдельную специализацию.
    var byId = new Dictionary<int, (string Name, decimal Price)>();
    for (int i = 0; i < 500; i++)
        byId[i] = ($"Товар {i}", i * 19.99m);

    var expensive = byId.Values.Where(v => v.Price > 5000m).OrderBy(v => v.Name).ToList();
    Bench.Consume(expensive.Count + byId.Count);
}

static void RenderFirstScreen()
{
    var rows = Enumerable.Range(1, 100)
        .Select(i => new { Id = i, Title = $"Строка {i}", Done = i % 3 == 0 })
        .ToList();

    var sb = new StringBuilder();
    foreach (var r in rows)
        sb.Append(r.Id.ToString().PadLeft(4)).Append(" | ")
          .Append(r.Title.PadRight(20)).Append(" | ")
          .AppendLine(r.Done ? "готово" : "в работе");

    Bench.Consume(sb.Length);
}
