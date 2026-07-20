using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace JitAot.Shared;

/// <summary>
/// Общий «зонд» для всех демо занятия.
///
/// Главная метрика курса — <see cref="TimeToFirstManagedCode"/>: сколько прошло
/// от момента, когда ОС создала процесс, до момента, когда выполнилась первая
/// строка нашего управляемого кода. Именно это время платит пользователь
/// CLI-утилиты и именно оно превращается в cold start у serverless-функции.
///
/// Stopwatch внутри Main этого НЕ измеряет: к моменту старта Stopwatch
/// рантайм уже поднялся, а самое дорогое уже произошло.
/// </summary>
public static class StartupProbe
{
    /// <summary>Время от создания процесса ОС до вызова этого свойства.</summary>
    public static TimeSpan TimeToFirstManagedCode
    {
        get
        {
            try
            {
                return DateTime.Now - Process.GetCurrentProcess().StartTime;
            }
            catch
            {
                // На некоторых платформах/в контейнерах StartTime недоступен
                return TimeSpan.Zero;
            }
        }
    }

    /// <summary>
    /// Печатает «паспорт» текущего процесса. Вызывать ПЕРВОЙ строкой Main.
    /// </summary>
    public static void PrintBanner(string mode)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var ttfmc = TimeToFirstManagedCode;

        Console.WriteLine();
        Console.WriteLine($"┌─ {mode} ".PadRight(63, '─') + "┐");
        Console.WriteLine($"│ Время до первой строки C#  : {ttfmc.TotalMilliseconds,8:N1} мс".PadRight(63) + " │");
        Console.WriteLine($"│ Рантайм                    : {RuntimeInformation.FrameworkDescription,-30}".PadRight(63) + " │");
        Console.WriteLine($"│ Платформа                  : {RuntimeInformation.RuntimeIdentifier,-30}".PadRight(63) + " │");
        Console.WriteLine($"│ Код компилируется в рантайме: {(RuntimeFeature.IsDynamicCodeCompiled ? "ДА  (JIT работает)" : "НЕТ (NativeAOT)"),-30}".PadRight(63) + " │");
        Console.WriteLine($"│ Динамический код поддержан : {(RuntimeFeature.IsDynamicCodeSupported ? "ДА" : "НЕТ"),-30}".PadRight(63) + " │");
        Console.WriteLine($"│ Tiered compilation (env)   : {(Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") ?? "по умолчанию (вкл)"),-30}".PadRight(63) + " │");
        Console.WriteLine($"│ Tiered PGO (env)           : {(Environment.GetEnvironmentVariable("DOTNET_TieredPGO") ?? "по умолчанию (вкл)"),-30}".PadRight(63) + " │");
        Console.WriteLine($"│ Server GC                  : {(System.Runtime.GCSettings.IsServerGC ? "ДА" : "НЕТ"),-30}".PadRight(63) + " │");
        Console.WriteLine("└".PadRight(63, '─') + "┘");
        Console.WriteLine();
    }

    /// <summary>Итоговая строка: полное время жизни процесса + пик памяти.</summary>
    public static void PrintFooter()
    {
        var totalMb = GC.GetTotalAllocatedBytes() / 1024.0 / 1024.0;
        long workingSetMb = 0;
        try { workingSetMb = Process.GetCurrentProcess().PeakWorkingSet64 / 1024 / 1024; } catch { }

        Console.WriteLine();
        Console.WriteLine("─".PadRight(64, '─'));
        Console.WriteLine($"Всего с момента старта процесса : {TimeToFirstManagedCode.TotalMilliseconds,8:N1} мс");
        Console.WriteLine($"Аллоцировано за всё время       : {totalMb,8:N1} МБ");
        Console.WriteLine($"Пик рабочего набора (RAM)       : {workingSetMb,8:N0} МБ");
        Console.WriteLine($"Сборок мусора (gen0/gen1/gen2)  : {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}");
        Console.WriteLine("─".PadRight(64, '─'));
    }

    /// <summary>
    /// Пауза только если явно попросили. Раньше все демо звали Console.ReadKey()
    /// безусловно — из-за этого скрипты сравнения зависали навсегда.
    /// </summary>
    public static void PauseIfInteractive(string[] args)
    {
        if (args.Contains("--pause", StringComparer.OrdinalIgnoreCase) && !Console.IsInputRedirected)
        {
            Console.WriteLine("\nНажмите любую клавишу...");
            Console.ReadKey(intercept: true);
        }
    }
}

/// <summary>Минималистичный бенчмарк без внешних зависимостей (нужен в AOT-проектах).</summary>
public static class Bench
{
    /// <summary>Медиана из <paramref name="runs"/> прогонов — устойчивее среднего к выбросам ОС.</summary>
    public static double MedianMs(int runs, Action action)
    {
        var samples = new double[runs];
        for (int i = 0; i < runs; i++)
        {
            var sw = Stopwatch.StartNew();
            action();
            sw.Stop();
            samples[i] = sw.Elapsed.TotalMilliseconds;
        }
        Array.Sort(samples);
        return samples[runs / 2];
    }

    /// <summary>Псевдографическая полоска для наглядного сравнения в консоли.</summary>
    public static string Bar(double value, double max, int width = 30)
    {
        if (max <= 0) return string.Empty;
        int filled = (int)Math.Round(value / max * width);
        return new string('█', Math.Clamp(filled, 0, width)).PadRight(width, '·');
    }

    /// <summary>
    /// Чтобы JIT не выкинул «мёртвый» расчёт целиком.
    /// Без этого половина замеров на занятии показывает 0 мс — и это не магия AOT,
    /// а dead code elimination.
    /// </summary>
    public static double Sink;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Consume(double value) => Sink += value;
}
