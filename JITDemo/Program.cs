using System.Diagnostics;
using System.Runtime.CompilerServices;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  ДЕМО 1. «Что вообще делает JIT и почему первый вызов дороже»
//
//  Здесь мы своими глазами увидим три вещи, о которых обычно только читают:
//    1) кривую разогрева — метод физически ускоряется по ходу работы;
//    2) момент перехода Tier-0 → Tier-1 (ступенька в таблице);
//    3) OSR — как рантайм подменяет код ПРЯМО ВНУТРИ работающего цикла.
//
//  Запуск:
//      dotnet run --project JITDemo -c Release
//      $env:DOTNET_TieredCompilation=0; dotnet run --project JITDemo -c Release
// ═══════════════════════════════════════════════════════════════════════════

StartupProbe.PrintBanner("JIT: разогрев и многоуровневая компиляция");

Demo1_FirstCallTax();
Demo2_TierTransition();
Demo3_OnStackReplacement();
Demo4_DynamicPgo();

StartupProbe.PrintFooter();
StartupProbe.PauseIfInteractive(args);


// ───────────────────────────────────────────────────────────────────────────
// 1. Цена первого вызова.
//    Это САМОЕ важное демо занятия: именно из этих «первых вызовов»
//    и складывается холодный старт, который мы потом будем лечить R2R и AOT.
//    Первый вызов = JIT-компиляция метода + инициализация статики подсистемы.
// ───────────────────────────────────────────────────────────────────────────
static void Demo1_FirstCallTax()
{
    Console.WriteLine("1. НАЛОГ НА ПЕРВЫЙ ВЫЗОВ");
    Console.WriteLine("   Одна и та же операция: первый раз и второй раз.");
    Console.WriteLine("   Разница — это JIT-компиляция + инициализация подсистемы.");
    Console.WriteLine();
    Console.WriteLine("   подсистема            первый вызов   второй вызов   во сколько раз");
    Console.WriteLine("   " + new string('-', 66));

    Measure("Regex (разбор + JIT)", static () =>
        Bench.Consume(System.Text.RegularExpressions.Regex.IsMatch("otus-2026", @"^\w+-\d+$") ? 1 : 0));

    Measure("System.Text.Json", static () =>
        Bench.Consume(System.Text.Json.JsonSerializer.Serialize(new { a = 1, b = "x" }).Length));

    Measure("DateTime.Parse + культура", static () =>
        Bench.Consume(DateTime.Parse("2026-07-20T10:00:00").Ticks));

    Measure("LINQ + лямбда", static () =>
        Bench.Consume(Enumerable.Range(0, 1000).Where(x => x % 3 == 0).Sum()));

    Measure("HashSet<string>", static () =>
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "a", "b", "c" };
        Bench.Consume(set.Contains("A") ? 1 : 0);
    });

    Console.WriteLine();
    Console.WriteLine("   [i] Заметьте: код подсистемы лежит в System.*.dll и УЖЕ скомпилирован");
    Console.WriteLine("       в R2R-формате самим Microsoft — иначе цифры первого вызова были бы хуже.");
    Console.WriteLine("   [?] Вопрос залу: почему второй вызов быстрее не в 2, а в десятки раз?");
    Console.WriteLine("       Что из этой разницы уберёт R2R, а что — только NativeAOT?");
    Console.WriteLine();

    static void Measure(string name, Action action)
    {
        var sw = Stopwatch.StartNew();
        action();
        sw.Stop();
        double first = sw.Elapsed.TotalMicroseconds;

        // Второй замер — медиана, чтобы не поймать случайный тик планировщика
        double second = Bench.MedianMs(21, action) * 1000.0;

        double ratio = second > 0 ? first / second : 0;
        Console.WriteLine($"   {name,-26}{first,9:N1} мкс {second,10:N1} мкс {ratio,10:N0}x");
    }
}

// ───────────────────────────────────────────────────────────────────────────
// 2. Ступенька Tier-0 → Tier-1
//    Tier-0: компиляция «на скорость компиляции», почти без оптимизаций.
//    После ~30 вызовов метод ставится в очередь на перекомпиляцию в Tier-1.
//    Важно: у метода НЕ должно быть длинного цикла внутри, иначе сработает OSR
//    (демо 3) и метод оптимизируется ещё на первом вызове.
// ───────────────────────────────────────────────────────────────────────────
static void Demo2_TierTransition()
{
    Console.WriteLine("2. ПЕРЕХОД TIER-0 -> TIER-1 — ищем ступеньку глазами");
    Console.WriteLine("   Дёргаем короткий метод в плотном цикле и печатаем стоимость вызова");
    Console.WriteLine("   по мере накопления вызовов. Промоушен: ~30 вызовов + фоновая");
    Console.WriteLine("   перекомпиляция (DOTNET_TC_CallCountingDelayMs, ~100 мс).");
    Console.WriteLine();

    const int Buckets = 10;
    const int CallsPerBucket = 120_000;
    var ns = new double[Buckets];

    for (int b = 0; b < Buckets; b++)
    {
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < CallsPerBucket; i++)
            Bench.Consume(SmallHotMethod(i));
        sw.Stop();
        ns[b] = sw.Elapsed.TotalMilliseconds * 1_000_000.0 / CallsPerBucket;
    }

    double max = ns.Max();
    for (int b = 0; b < Buckets; b++)
    {
        long callsSoFar = (long)(b + 1) * CallsPerBucket;
        Console.WriteLine($"   после {callsSoFar,9:N0} вызовов: {ns[b],6:N0} нс/вызов  {Bench.Bar(ns[b], max, 26)}");
    }

    double drop = (1 - ns[^1] / ns[0]) * 100;
    Console.WriteLine();
    Console.WriteLine($"   Tier-1 быстрее Tier-0 на {drop:N0}% на этом методе");
    Console.WriteLine("   [i] Ступенька размазана? Так и есть: перекомпиляция асинхронная,");
    Console.WriteLine("       часть вызовов успевает уйти в старую версию кода.");
    Console.WriteLine("   [?] Что покажет этот же тест при DOTNET_TieredCompilation=0? Проверьте.");
    Console.WriteLine();
}

// ───────────────────────────────────────────────────────────────────────────
// 3. OSR (On-Stack Replacement)
//    Проблема: метод вызван ОДИН раз, но крутит цикл на десятки миллионов итераций.
//    Счётчик вызовов никогда не дойдёт до 30 -> метод навсегда остался бы в Tier-0.
//    Решение .NET: подменить код прямо на стеке, не дожидаясь выхода из метода.
// ───────────────────────────────────────────────────────────────────────────
static void Demo3_OnStackReplacement()
{
    Console.WriteLine("3. OSR — оптимизация цикла, из которого мы ещё не вышли");
    Console.WriteLine("   Один-единственный вызов метода с длинным циклом,");
    Console.WriteLine("   замеряем время каждой десятой доли:");
    Console.WriteLine();

    LongRunningLoopWithProgress(60_000_000);

    Console.WriteLine();
    Console.WriteLine("   [i] Первые доли медленнее: код ещё Tier-0. Затем рантайм подменяет");
    Console.WriteLine("       кадр стека на оптимизированную версию — цикл ускоряется на лету.");
    Console.WriteLine("       Проверить: $env:DOTNET_TC_OnStackReplacement=0 — ускорение исчезнет.");
    Console.WriteLine();
}

// ───────────────────────────────────────────────────────────────────────────
// 4. Dynamic PGO — то, чего AOT-компилятор не может знать в принципе
// ───────────────────────────────────────────────────────────────────────────
static void Demo4_DynamicPgo()
{
    Console.WriteLine("4. DYNAMIC PGO — почему JIT иногда БЫСТРЕЕ, чем NativeAOT");
    Console.WriteLine();

    var shapes = new IShape[200_000];
    for (int i = 0; i < shapes.Length; i++)
        shapes[i] = new Circle(i % 10 + 1);   // на практике тип всегда один

    // Холодно: профиля нет, вызов через интерфейс идёт честно, без встраивания.
    double cold = Bench.MedianMs(1, () => Bench.Consume(SumAreas(shapes)));

    // Разогрев: JIT замечает, что тип ВСЕГДА Circle, и встраивает вызов
    // под проверкой типа — guarded devirtualization.
    for (int i = 0; i < 60; i++) Bench.Consume(SumAreas(shapes));
    Thread.Sleep(150);

    double warm = Bench.MedianMs(11, () => Bench.Consume(SumAreas(shapes)));

    double scale = Math.Max(cold, warm);
    Console.WriteLine($"   Вызовы через интерфейс, холодно : {cold,7:N2} мс  {Bench.Bar(cold, scale)}");
    Console.WriteLine($"   Вызовы через интерфейс, горячо  : {warm,7:N2} мс  {Bench.Bar(warm, scale)}");
    Console.WriteLine();
    Console.WriteLine("   [i] AOT-компилятор такой информации не имеет: он не видел ваших данных.");
    Console.WriteLine("       Поэтому в долгоживущем сервисе JIT вполне может обогнать NativeAOT.");
    Console.WriteLine("   [?] Вопрос: как AOT всё-таки может получить профиль? (подсказка: PGO бывает не только dynamic)");
    Console.WriteLine();
}


// ═══════════════════════════ рабочие методы ════════════════════════════════

// Короткий метод БЕЗ длинного цикла: единственный способ попасть в него —
// набрать счётчик вызовов. Ровно то, что нам нужно для демо про Tier-0/Tier-1.
[MethodImpl(MethodImplOptions.NoInlining)]
static double SmallHotMethod(int seed)
{
    double acc = 0;
    for (int i = 0; i < 200; i++)
        acc += Math.Sqrt(i + seed) / (i + 1);
    return acc;
}

[MethodImpl(MethodImplOptions.NoInlining)]
static void LongRunningLoopWithProgress(int iterations)
{
    int chunk = iterations / 10;
    var chunkTimes = new double[10];
    double sum = 0;
    var sw = Stopwatch.StartNew();

    for (int i = 0; i < iterations; i++)
    {
        sum += Math.Sqrt(i) * 1.000001;

        if ((i + 1) % chunk == 0)
        {
            int idx = (i + 1) / chunk - 1;
            if (idx < chunkTimes.Length)
            {
                chunkTimes[idx] = sw.Elapsed.TotalMilliseconds;
                sw.Restart();
            }
        }
    }
    Bench.Consume(sum);

    double max = chunkTimes.Max();
    for (int i = 0; i < chunkTimes.Length; i++)
        Console.WriteLine($"   {(i + 1) * 10,3}% цикла: {chunkTimes[i],7:N2} мс  {Bench.Bar(chunkTimes[i], max, 24)}");
}

static double SumAreas(IShape[] shapes)
{
    double sum = 0;
    foreach (var s in shapes) sum += s.Area();
    return sum;
}


// ═══════════════════════════ типы для демо 4 ═══════════════════════════════

interface IShape
{
    double Area();
}

sealed class Circle(double radius) : IShape
{
    public double Area() => Math.PI * radius * radius;
}

// Второй тип нужен, чтобы вызов был честно виртуальным и его нельзя было
// девиртуализовать статически. Экземпляры мы просто не создаём.
sealed class Square(double side) : IShape
{
    public double Area() => side * side;
}
