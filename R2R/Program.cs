using System.Diagnostics;
using System.Text;

Console.WriteLine("🚀 Запуск теста производительности...");
Console.WriteLine($"Время запуска: {DateTime.Now:HH:mm:ss.fff}");

// Замеряем общее время выполнения
var totalStopwatch = Stopwatch.StartNew();

// Тест 1: Математические вычисления
Console.WriteLine("\n🧮 Тест математических вычислений...");
var mathTime = TestMathOperations(1_000_000);

// Тест 2: Работа со строками
Console.WriteLine("\n📝 Тест работы со строками...");
var stringTime = TestStringOperations(100_000);

// Тест 3: Работа с коллекциями
//Console.WriteLine("\n🗂️ Тест работы с коллекциями...");
//var collectionTime = TestCollectionOperations(50_000);
InitializeFramework();
LoadConfiguration();
CreateMainWindow();
ShowUI();
totalStopwatch.Stop();

// Выводим результаты
Console.WriteLine("\n📊 РЕЗУЛЬТАТЫ:");
Console.WriteLine($"• Математические операции: {mathTime} мс");
Console.WriteLine($"• Операции со строками: {stringTime} мс");
//Console.WriteLine($"• Операции с коллекциями: {collectionTime} мс");
Console.WriteLine($"• ОБЩЕЕ ВРЕМЯ: {totalStopwatch.ElapsedMilliseconds} мс");
Console.WriteLine($"• Время завершения: {DateTime.Now:HH:mm:ss.fff}");

void InitializeFramework() => LogTime("InitializeFramework");
void LoadConfiguration() => LogTime("LoadConfiguration");
void CreateMainWindow() => LogTime("CreateMainWindow");
void ShowUI() => LogTime("ShowUI");

void LogTime(string methodName)
{
    Console.WriteLine($"{methodName}");
}

// Методы для тестирования
static long TestMathOperations(int iterations)
{
    var sw = Stopwatch.StartNew();
    double result = 0;

    for (int i = 0; i < iterations; i++)
    {
        // Разнообразные математические операции
        result += Math.Sqrt(i) * Math.Sin(i) + Math.Cos(i) / Math.Log(i + 1);
        result -= Math.Pow(i % 100, 2) + Math.Tan(i % 50);
    }

    sw.Stop();
    Console.WriteLine($"   Результат: {result}"); // Чтобы компилятор не оптимизировал цикл
    return sw.ElapsedMilliseconds;
}

static long TestStringOperations(int iterations)
{
    var sw = Stopwatch.StartNew();
    var sb = new StringBuilder();

    for (int i = 0; i < iterations; i++)
    {
        sb.Clear();
        sb.Append("Item_");
        sb.Append(i);
        sb.Append("_Value_");
        sb.Append(i * 2);
        sb.Append("_Timestamp_");
        sb.Append(DateTime.Now.Ticks);

        var result = sb.ToString();
        if (result.Length % 1000 == 0) // Периодическая проверка
        {
            Console.Write(".");
        }
    }

    sw.Stop();
    return sw.ElapsedMilliseconds;
}

static long TestCollectionOperations(int iterations)
{
    var sw = Stopwatch.StartNew();
    var list = new List<int>();
    var dictionary = new Dictionary<int, string>();

    for (int i = 0; i < iterations; i++)
    {
        // Операции с List
        list.Add(i);
        list.RemoveAll(x => x % 7 == 0);
        list.Sort();

        // Операции с Dictionary
        dictionary[i] = $"Value_{i}";
        if (dictionary.ContainsKey(i / 2))
        {
            dictionary.Remove(i / 2);
        }

        if (i % 1000 == 0)
        {
            Console.Write(".");
        }
    }

    sw.Stop();
    return sw.ElapsedMilliseconds;
}