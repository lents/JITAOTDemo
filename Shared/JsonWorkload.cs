using System.Diagnostics;

namespace JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  Общая «полезная нагрузка» для трёх проектов сравнения:
//  JsonSerializationJIT / JsonSerializationR2R / JsonSerializationAOT.
//
//  Раньше эти три проекта содержали три копии одного и того же кода — и любая
//  правка в одном ломала сравнение. Теперь модель и сценарий замера ЕДИНЫЕ,
//  а проекты отличаются ровно двумя вещами:
//     1) свойством в .csproj (PublishReadyToRun / PublishAot);
//     2) способом сериализации (рефлексия vs сорс-генератор).
//  Именно это и надо показать студентам через `git diff` между проектами.
// ═══════════════════════════════════════════════════════════════════════════

public sealed class Person
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public int Age { get; set; }
    public Address? Address { get; set; }
    public List<string>? Hobbies { get; set; }
}

public sealed class Address
{
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? PostalCode { get; set; }
}

public static class JsonWorkload
{
    /// <summary>Детерминированные данные: seed фиксирован, чтобы сравнение было честным.</summary>
    public static List<Person> GenerateTestData(int count)
    {
        var random = new Random(42);
        var hobbies = new[] { "Чтение", "Игры", "Спорт", "Музыка", "Путешествия" };
        var people = new List<Person>(count);

        for (int i = 0; i < count; i++)
        {
            people.Add(new Person
            {
                Id = i,
                Name = $"Person {i}",
                Email = $"person{i}@example.com",
                Age = random.Next(18, 80),
                Address = new Address
                {
                    Street = $"{random.Next(1, 999)} Main Street",
                    City = $"City {random.Next(1, 50)}",
                    Country = "Country",
                    PostalCode = $"{random.Next(10000, 99999)}"
                },
                Hobbies = hobbies.Take(random.Next(1, 5)).ToList()
            });
        }

        return people;
    }

    /// <summary>
    /// Единый сценарий замера для всех трёх режимов компиляции.
    /// Меряем ОТДЕЛЬНО то, что важно для холодного старта (первая операция),
    /// и то, что важно для пропускной способности (установившийся режим).
    /// </summary>
    public static void Run(
        string mode,
        Func<List<Person>, string> serialize,
        Func<string, List<Person>?> deserialize,
        string[] args)
    {
        StartupProbe.PrintBanner(mode);

        var data = GenerateTestData(100);

        // ── 1. Самая дорогая операция в жизни приложения: ПЕРВАЯ ──────────
        var sw = Stopwatch.StartNew();
        string firstJson = serialize(data);
        sw.Stop();
        double firstSerialize = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        _ = deserialize(firstJson);
        sw.Stop();
        double firstDeserialize = sw.Elapsed.TotalMilliseconds;

        Console.WriteLine("ПЕРВАЯ операция (то, что видит первый пользователь):");
        Console.WriteLine($"   сериализация   : {firstSerialize,8:N2} мс");
        Console.WriteLine($"   десериализация : {firstDeserialize,8:N2} мс");
        Console.WriteLine();

        // ── 2. Разогретый режим ───────────────────────────────────────────
        const int Iterations = 1_000;

        // прогрев, чтобы замерять именно установившуюся скорость
        for (int i = 0; i < 200; i++) { var j = serialize(data); _ = deserialize(j); }

        sw.Restart();
        string? json = null;
        for (int i = 0; i < Iterations; i++) json = serialize(data);
        sw.Stop();
        double warmSerialize = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        List<Person>? result = null;
        for (int i = 0; i < Iterations; i++) result = deserialize(json!);
        sw.Stop();
        double warmDeserialize = sw.Elapsed.TotalMilliseconds;

        Console.WriteLine($"РАЗОГРЕТЫЙ режим ({Iterations} итераций):");
        Console.WriteLine($"   сериализация   : {warmSerialize,8:N2} мс  ({warmSerialize / Iterations * 1000,7:N1} мкс/операция)");
        Console.WriteLine($"   десериализация : {warmDeserialize,8:N2} мс  ({warmDeserialize / Iterations * 1000,7:N1} мкс/операция)");
        Console.WriteLine();

        Console.WriteLine("НАЛОГ НА ПЕРВЫЙ ВЫЗОВ:");
        double warmFirstS = warmSerialize / Iterations;
        double warmFirstD = warmDeserialize / Iterations;
        Console.WriteLine($"   сериализация   : первая дороже разогретой в {firstSerialize / Math.Max(warmFirstS, 1e-6),8:N0} раз");
        Console.WriteLine($"   десериализация : первая дороже разогретой в {firstDeserialize / Math.Max(warmFirstD, 1e-6),8:N0} раз");
        Console.WriteLine();

        // ── 3. Контроль корректности ──────────────────────────────────────
        if (result?.Count != data.Count)
            Console.WriteLine($"ВНИМАНИЕ: результат не совпал ({result?.Count} вместо {data.Count})");
        else
            Console.WriteLine($"Проверка: {result.Count} объектов, {firstJson.Length:N0} символов JSON — OK");

        StartupProbe.PrintFooter();
        StartupProbe.PauseIfInteractive(args);
    }
}
