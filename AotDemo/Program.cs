// Program.cs
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;
using System.Text.Json;

Console.WriteLine("?? Демонстрация функций, несовместимых с NativeAOT");
Console.WriteLine("===================================================");

try
{
    // 1. Reflection.Emit - динамическая генерация кода
    Console.WriteLine("\n1. ?? Тест Reflection.Emit...");
    TestReflectionEmit();
    Console.WriteLine("   ? Reflection.Emit работает!");

    // 2. Динамическая загрузка сборок
    Console.WriteLine("\n2. ?? Тест динамической загрузки сборок...");
    TestDynamicAssemblyLoading();
    Console.WriteLine("   ? Динамическая загрузка работает!");

    // 3. Позднее связывание (Late Binding)
    Console.WriteLine("\n3. ?? Тест позднего связывания...");
    TestLateBinding();
    Console.WriteLine("   ? Позднее связывание работает!");

    // 4. Сложная рефлексия с созданием делегатов
    Console.WriteLine("\n4. ?? Тест сложной рефлексии...");
    TestComplexReflection();
    Console.WriteLine("   ? Сложная рефлексия работает!");

    // 5. Dynamic keyword
    Console.WriteLine("\n5. ?? Тест dynamic keyword...");
    TestDynamicKeyword();
    Console.WriteLine("   ? Dynamic keyword работает!");

    Console.WriteLine("\n?? Все тесты пройдены! Это приложение НЕ будет работать с NativeAOT.");
}
catch (Exception ex)
{
    Console.WriteLine($"\n? Ошибка: {ex.Message}");
    Console.WriteLine($"Тип ошибки: {ex.GetType().Name}");
}

// ==================== МЕТОДЫ С НЕСОВМЕСТИМЫМИ ФУНКЦИЯМИ ====================

// 1. Reflection.Emit - САМАЯ ПРОБЛЕМНАЯ ФУНКЦИЯ ДЛЯ NATIVEAOT
static void TestReflectionEmit()
{
    // Создаем динамическую сборку
    var assemblyName = new AssemblyName("DynamicAssembly");
    var assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
    var moduleBuilder = assemblyBuilder.DefineDynamicModule("DynamicModule");

    // Создаем динамический тип
    var typeBuilder = moduleBuilder.DefineType("DynamicType", TypeAttributes.Public);

    // Создаем динамическое поле
    var fieldBuilder = typeBuilder.DefineField("dynamicField", typeof(string), FieldAttributes.Public);

    // Создаем динамический метод
    var methodBuilder = typeBuilder.DefineMethod(
        "DynamicMethod",
        MethodAttributes.Public,
        typeof(string),
        null);

    // Генерируем IL код для метода
    var ilGenerator = methodBuilder.GetILGenerator();
    ilGenerator.Emit(OpCodes.Ldstr, "Hello from dynamic method!");
    ilGenerator.Emit(OpCodes.Ret);

    // Создаем тип
    var dynamicType = typeBuilder.CreateType();

    // Создаем экземпляр и вызываем метод
    var instance = Activator.CreateInstance(dynamicType);
    var result = dynamicType.GetMethod("DynamicMethod")?.Invoke(instance, null);

    Console.WriteLine($"   Результат: {result}");
}

// 2. Динамическая загрузка сборок
static void TestDynamicAssemblyLoading()
{
    // Создаем временную сборку в памяти
    var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(
        typeof(object).Assembly.Location
    );

    // Получаем тип через рефлексию
    var stringType = assembly.GetType("System.String");
    var emptyMethod = stringType?.GetMethod("Empty", BindingFlags.Public | BindingFlags.Static);

    var result = emptyMethod?.Invoke(null, null);
    Console.WriteLine($"   String.Empty: {result}");
}

// 3. Позднее связывание
static void TestLateBinding()
{
    // Используем активацию через Type.GetType
    var listType = Type.GetType("System.Collections.Generic.List`1[System.String]");
    var instance = Activator.CreateInstance(listType!);

    var addMethod = listType!.GetMethod("Add");
    addMethod?.Invoke(instance, new object[] { "Hello from late binding!" });

    var countProperty = listType.GetProperty("Count");
    var count = countProperty?.GetValue(instance);

    Console.WriteLine($"   Count после добавления: {count}");
}

// 4. Сложная рефлексия с созданием делегатов
static void TestComplexReflection()
{
    var mathType = typeof(Math);
    var maxMethod = mathType.GetMethod("Max", new[] { typeof(int), typeof(int) });

    // Создаем делегат через рефлексию - это проблематично для NativeAOT
    var delegateType = typeof(Func<int, int, int>);
    var delegateInstance = Delegate.CreateDelegate(delegateType, maxMethod!);

    var func = (Func<int, int, int>)delegateInstance;
    var result = func(10, 20);

    Console.WriteLine($"   Math.Max(10, 20) = {result}");
}

// 5. Dynamic keyword (менее проблематично, но все равно требует рантайм-биндинга)
static void TestDynamicKeyword()
{
    dynamic dynamicObject = new System.Dynamic.ExpandoObject();
    dynamicObject.Name = "Dynamic Property";
    dynamicObject.Value = 42;
    dynamicObject.GetInfo = new Func<string>(() => $"{dynamicObject.Name}: {dynamicObject.Value}");

    Console.WriteLine($"   Dynamic object: {dynamicObject.GetInfo()}");
}

// 6. Дополнительный тест: сериализация через рефлексию
static void TestReflectionSerialization()
{
    var data = new { Name = "Test", Value = 123, Timestamp = DateTime.Now };
    var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });

    // Десериализация с использованием рефлексии для создания анонимного типа
    var deserialized = JsonSerializer.Deserialize(json, data.GetType());

    Console.WriteLine($"   Сериализация: {json}");
}
