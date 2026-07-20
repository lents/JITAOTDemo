using System.Runtime.InteropServices;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  ДЕМО 5. Контрпример: что под NativeAOT работает ЛУЧШЕ, чем под JIT
//
//  После трёх демо «вот это сломается» важно показать обратную сторону.
//  Interop с нативным кодом — родная стихия AOT: нативный код вызывает
//  нативный код без прослоек.
//
//      dotnet publish AotPInvokeDemo -c Release -r win-x64
//      .\AotPInvokeDemo\bin\Release\net10.0\win-x64\publish\AotPInvokeDemo.exe
//
//  Демо использует kernel32.dll -> работает только на Windows.
// ═══════════════════════════════════════════════════════════════════════════

StartupProbe.PrintBanner("P/Invoke под NativeAOT");

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("Демо использует kernel32.dll и работает только на Windows.");
    return;
}

Console.WriteLine("""
    P/Invoke и NativeAOT — друзья, а не враги.

    Ключевая деталь — АТРИБУТ:
      [DllImport]     — маршалинг-обёртка генерируется в РАНТАЙМЕ (Reflection.Emit!)
      [LibraryImport] — обёртка генерируется сорс-генератором в КОМПАЙЛ-ТАЙМЕ

    Поэтому современный код пишут через LibraryImport: он и быстрее,
    и AOT-совместим, и его сгенерированный код можно прочитать глазами
    в obj/…/generated/. Ровно тот же приём, что у JsonSerializerContext.

    """);

Console.WriteLine("1. GetSystemTime из kernel32.dll");
Native.GetSystemTime(out SystemTime now);
Console.WriteLine($"   Дата : {now.Day:D2}.{now.Month:D2}.{now.Year}");
Console.WriteLine($"   Время: {now.Hour:D2}:{now.Minute:D2}:{now.Second:D2} (UTC)");
Console.WriteLine();

Console.WriteLine("2. GetTickCount64 из kernel32.dll");
var uptime = TimeSpan.FromMilliseconds(Native.GetTickCount64());
Console.WriteLine($"   Аптайм системы: {uptime.Days} д {uptime.Hours} ч {uptime.Minutes} мин");
Console.WriteLine();

Console.WriteLine("3. Стоимость одного P/Invoke-перехода");
double perCall = Bench.MedianMs(11, static () =>
{
    for (int i = 0; i < 100_000; i++) Bench.Consume(Native.GetTickCount64());
}) / 100_000.0 * 1_000_000.0;
Console.WriteLine($"   {perCall:N1} нс на вызов (под AOT обычно заметно меньше, чем под JIT)");
Console.WriteLine();

Console.WriteLine("""
   [?] Вопросы:
       1) Почему метод с [LibraryImport] обязан быть partial и static?
       2) Что произойдёт, если заменить LibraryImport на DllImport
          и опубликовать с PublishAot=true? Проверьте — ответ неочевиден.
       3) Обратное направление ([UnmanagedCallersOnly]) — зачем оно нужно
          и какой сценарий открывает для NativeAOT-библиотек?
   """);

StartupProbe.PrintFooter();
StartupProbe.PauseIfInteractive(args);


// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Раскладка должна побайтово совпадать с SYSTEMTIME из Windows API.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SystemTime
{
    public ushort Year;
    public ushort Month;
    public ushort DayOfWeek;
    public ushort Day;
    public ushort Hour;
    public ushort Minute;
    public ushort Second;
    public ushort Milliseconds;
}

internal static partial class Native
{
    [LibraryImport("kernel32.dll")]
    internal static partial void GetSystemTime(out SystemTime lpSystemTime);

    [LibraryImport("kernel32.dll")]
    internal static partial ulong GetTickCount64();
}
