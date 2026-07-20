using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  ДЕМО 3. «Музей несовместимости»: что ломается под NativeAOT
//
//  ВНИМАНИЕ: файл был сохранён в неверной кодировке — весь русский текст
//  и эмодзи превратились в «?». Переписан в UTF-8.
//
//  Сценарий занятия — ТРИ запуска, три разных результата:
//
//    (1) честный JIT (PublishAot принудительно выключен) — почти всё зелёное:
//        dotnet run --project AotDemo -c Release -p:PublishAot=false
//
//    (2) JIT, но с включённым в csproj PublishAot=true:
//        dotnet run --project AotDemo -c Release
//        СЮРПРИЗ: часть тестов уже падает! PublishAot=true включает
//        feature switches (например, отключает рефлексивный System.Text.Json)
//        ещё до всякой нативной компиляции. Это фича: ошибки ловятся при
//        обычном запуске, а не только после долгой публикации.
//
//    (3) настоящий NativeAOT — сначала читаем warning'и сборки, потом падения:
//        dotnet publish AotDemo -c Release -r win-x64
//        .\AotDemo\bin\Release\net10.0\win-x64\publish\AotDemo.exe
//
//  Главная мысль: компилятор ПРЕДУПРЕЖДАЕТ (IL2026/IL3050) ещё на сборке.
//  Падение в рантайме — всегда следствие проигнорированного warning'а.
// ═══════════════════════════════════════════════════════════════════════════

StartupProbe.PrintBanner("Ограничения NativeAOT");

Console.WriteLine(RuntimeFeature.IsDynamicCodeSupported
    ? "Режим: JIT. Ожидаем, что пройдут ВСЕ тесты.\n"
    : "Режим: NativeAOT. Ожидаем падения на всём, что генерирует код в рантайме.\n");

int passed = 0, failed = 0, surprises = 0;

// Третий параметр — «ожидаем ли мы падения под NativeAOT» по расхожему мнению.
// Специально сверяем ожидание с фактом: половина «общеизвестных» ограничений
// на современном ILC уже неверна, и это самый ценный вывод демо.
Run("Reflection.Emit — генерация типа и метода на лету", TestReflectionEmit, expectFail: true);
Run("Динамическая загрузка сборки", TestDynamicAssemblyLoading, expectFail: true);
Run("Позднее связывание через Type.GetType(строка)", TestLateBinding, expectFail: true);
Run("Delegate.CreateDelegate по MethodInfo", TestDelegateFromReflection, expectFail: false);
Run("Ключевое слово dynamic (DLR)", TestDynamicKeyword, expectFail: true);
Run("Рефлексивная сериализация JSON", TestReflectionSerialization, expectFail: true);
Run("Дженерик, инстанцированный в рантайме", TestRuntimeGenericInstantiation, expectFail: true);

Console.WriteLine();
Console.WriteLine(new string('=', 64));
Console.WriteLine($"  Прошло: {passed}   Упало: {failed}   Не совпало с ожиданием: {surprises}");
Console.WriteLine(new string('=', 64));

if (surprises > 0 && !RuntimeFeature.IsDynamicCodeSupported)
{
    Console.WriteLine("""

      [!] СЮРПРИЗЫ — главный вывод этого демо.

          Списки «что не работает в NativeAOT», которые вы найдёте в интернете,
          в основном написаны для .NET 7 и с тех пор устарели. ILC умнеет
          от релиза к релизу: он статически раскрывает часть случаев
          MakeGenericType, вытаскивает типы по строковым литералам,
          обрабатывает простые сценарии DLR.

          Опасность не в том, что «рефлексия не работает». Опасность в том,
          что она работает НЕПРЕДСКАЗУЕМО: пройдёт на вашем тесте и упадёт
          в проде на другом наборе типов.

          Отсюда единственное надёжное правило:
          НЕ ГАДАЙТЕ — читайте warning'и на сборке и гоняйте интеграционные
          тесты на ОПУБЛИКОВАННОМ нативном бинаре, а не на IL-сборке.

      [?] Найдите в выводе выше тест, который прошёл вопреки ожиданию,
          и подберите входные данные, на которых он всё-таки упадёт.
      """);
}

if (failed > 0)
{
    Console.WriteLine("""

      [i] Что делать с каждым из падений:

          Reflection.Emit          -> сорс-генератор либо System.Linq.Expressions.Compile()
                                      заменить на скомпилированное дерево/делегат
          Загрузка сборок          -> плагины линкуются статически, либо остаётесь на JIT
          Type.GetType(строка)     -> [DynamicDependency] / реестр типов на switch
          dynamic                  -> интерфейсы, generic-констрейнты, pattern matching
          JsonSerializer(object)   -> JsonSerializerContext (см. проект JsonSerializationAOT)
          Дженерик из рантайма     -> перечислить нужные инстанциации явно в коде

      [?] Вопрос: для ССЫЛОЧНЫХ типов рантайм переиспользует один общий код
          (__Canon), а для VALUE-типов нужна отдельная специализация под каждую
          комбинацию. Как это объясняет, почему MakeGenericType со свежей
          парой value-типов — самое хрупкое место под AOT?
      """);
}

StartupProbe.PrintFooter();
StartupProbe.PauseIfInteractive(args);

void Run(string name, Action test, bool expectFail)
{
    Console.Write($"  {name,-52}");

    Exception? error = null;
    try { test(); }
    catch (Exception ex) { error = ex; }

    bool aot = !RuntimeFeature.IsDynamicCodeSupported;
    bool mismatch = aot && expectFail && error is null;

    if (error is null)
    {
        Console.WriteLine(mismatch ? "OK  <- а мы ждали падения!" : "OK");
        passed++;
        if (mismatch) surprises++;
    }
    else
    {
        Console.WriteLine("ПАДАЕТ");
        Console.WriteLine($"      {error.GetType().Name}: {Shorten(error.Message)}");
        failed++;
    }

    static string Shorten(string s) => s.Length > 110 ? s[..110] + "..." : s;
}


// ═══════════════════════ сами тесты ════════════════════════════════════════

// 1. Reflection.Emit. Под AOT — PlatformNotSupportedException.
//    JIT-компилятора в процессе просто нет, превращать IL в машинный код некому.
static void TestReflectionEmit()
{
    var asm = AssemblyBuilder.DefineDynamicAssembly(
        new AssemblyName("DynamicAssembly"), AssemblyBuilderAccess.Run);
    var module = asm.DefineDynamicModule("DynamicModule");
    var type = module.DefineType("DynamicType", TypeAttributes.Public);

    var method = type.DefineMethod("Greet", MethodAttributes.Public, typeof(string), null);
    var il = method.GetILGenerator();
    il.Emit(OpCodes.Ldstr, "Привет из метода, которого не было при компиляции!");
    il.Emit(OpCodes.Ret);

    var created = type.CreateType();
    var instance = Activator.CreateInstance(created);
    var result = created.GetMethod("Greet")?.Invoke(instance, null);

    if (result is not string) throw new InvalidOperationException("Метод не вернул строку");
}

// 2. Загрузка сборки по пути. В NativeAOT «сборок» на диске уже нет —
//    всё слинковано в один нативный образ.
static void TestDynamicAssemblyLoading()
{
    // Под JIT: сборка лежит файлом на диске, Location его вернёт, загрузка пройдёт.
    // Под AOT: Location — пустая строка, файла нет, грузить нечего.
    var location = Assembly.GetExecutingAssembly().Location;
    if (string.IsNullOrEmpty(location))
        throw new PlatformNotSupportedException(
            "Assembly.Location пуст: в нативном образе отдельных файлов сборок не существует");

    var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(location);
    Bench.Consume(assembly.GetTypes().Length);
}

// 3. Позднее связывание по строковому имени. Под AOT тип мог быть вырезан
//    тримминогом: статический анализ не видит строку "System.Collections...".
static void TestLateBinding()
{
    var listType = Type.GetType("System.Collections.Generic.List`1[System.String]")
        ?? throw new TypeLoadException("Тип не найден: он не пережил обрезку кода");

    var instance = Activator.CreateInstance(listType);
    listType.GetMethod("Add")?.Invoke(instance, ["строка через позднее связывание"]);
    var count = listType.GetProperty("Count")?.GetValue(instance);

    if (count is not int c || c != 1) throw new InvalidOperationException("Add не сработал");
}

// 4. Создание делегата из MethodInfo. Часто работает и под AOT — но только если
//    целевой метод не был вырезан. Хороший пример «серой зоны».
static void TestDelegateFromReflection()
{
    var maxMethod = typeof(Math).GetMethod("Max", [typeof(int), typeof(int)])
        ?? throw new MissingMethodException("Math.Max не найден");

    var func = (Func<int, int, int>)Delegate.CreateDelegate(typeof(Func<int, int, int>), maxMethod);
    if (func(10, 20) != 20) throw new InvalidOperationException("Неверный результат");
}

// 5. dynamic — это DLR, а DLR строит и компилирует деревья выражений в рантайме.
static void TestDynamicKeyword()
{
    dynamic obj = new System.Dynamic.ExpandoObject();
    obj.Name = "Динамическое свойство";
    obj.Value = 42;

    string info = $"{obj.Name}: {obj.Value}";
    if (!info.Contains("42")) throw new InvalidOperationException("DLR вернул не то");
}

// 6. Рефлексивный JSON. Классика: работает у всех на машине, падает в проде на AOT.
static void TestReflectionSerialization()
{
    var data = new { Name = "Тест", Value = 123, Tags = new[] { "a", "b" } };
    var json = System.Text.Json.JsonSerializer.Serialize(data);

    var back = System.Text.Json.JsonSerializer.Deserialize(json, data.GetType());
    if (back is null) throw new InvalidOperationException("Десериализация вернула null");
}

// 7. Инстанцирование дженерика в рантайме.
//    Под AOT компилятор обязан СТАТИЧЕСКИ знать все нужные комбинации
//    типов-аргументов. MakeGenericType со value-типом, которого нет в коде,
//    ломается: специализацию под него никто не сгенерировал.
static void TestRuntimeGenericInstantiation()
{
    var openType = typeof(Dictionary<,>);
    var closed = openType.MakeGenericType(typeof(Guid), typeof(DateTimeOffset));
    var instance = Activator.CreateInstance(closed)
        ?? throw new InvalidOperationException("Не удалось создать экземпляр");

    Bench.Consume(instance.GetType().Name.Length);
}
