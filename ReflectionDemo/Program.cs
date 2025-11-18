// AdvancedReflectionDemo.cs
using System.Dynamic;
using System.Reflection;
using System.Reflection.Emit;

public class AdvancedReflectionDemo
{
    public static void Main()
    {
        Console.WriteLine("\n🔥 РАСШИРЕННЫЕ ТЕСТЫ НЕСОВМЕСТИМЫХ ФУНКЦИЙ");
        Console.WriteLine("===========================================");

        // 1. Генерация кода с условиями
        TestConditionalCodeGeneration();

        // 2. Динамические generic-типы
        TestDynamicGenerics();

        // 3. Reflection.Emit с циклами
        TestComplexEmit();
    }

    static void TestConditionalCodeGeneration()
    {
        Console.WriteLine("\n1. 🔥 Условная генерация кода...");

        var assemblyName = new AssemblyName("ConditionalAssembly");
        var assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("ConditionalModule");

        var typeBuilder = moduleBuilder.DefineType("Calculator", TypeAttributes.Public);

        // Создаем метод с условной логикой
        var methodBuilder = typeBuilder.DefineMethod(
            "Calculate",
            MethodAttributes.Public,
            typeof(int),
            new[] { typeof(int), typeof(int), typeof(string) });

        var il = methodBuilder.GetILGenerator();

        // Генерируем условную логику на IL
        var elseLabel = il.DefineLabel();
        var endLabel = il.DefineLabel();

        // Загружаем третий аргумент (operation)
        il.Emit(OpCodes.Ldarg_3);
        il.Emit(OpCodes.Ldstr, "add");
        il.Emit(OpCodes.Call, typeof(string).GetMethod("op_Equality", new[] { typeof(string), typeof(string) }));
        il.Emit(OpCodes.Brfalse, elseLabel);

        // Код для сложения
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldarg_2);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Br, endLabel);

        // Метка для else
        il.MarkLabel(elseLabel);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldarg_2);
        il.Emit(OpCodes.Sub);

        // Конец метода
        il.MarkLabel(endLabel);
        il.Emit(OpCodes.Ret);

        var calculatorType = typeBuilder.CreateType();
        var calculator = Activator.CreateInstance(calculatorType);
        var method = calculatorType.GetMethod("Calculate");

        var result1 = method?.Invoke(calculator, new object[] { 10, 5, "add" });
        var result2 = method?.Invoke(calculator, new object[] { 10, 5, "subtract" });

        Console.WriteLine($"   10 + 5 = {result1}");
        Console.WriteLine($"   10 - 5 = {result2}");
    }

    static void TestDynamicGenerics()
    {
        Console.WriteLine("\n2. 🔥 Динамические generic-типы...");

        // Создаем generic-тип через рефлексию
        var listType = typeof(List<>);
        var stringListType = listType.MakeGenericType(typeof(string));
        var stringList = Activator.CreateInstance(stringListType);

        var addMethod = stringListType.GetMethod("Add");
        addMethod?.Invoke(stringList, new object[] { "Dynamic" });
        addMethod?.Invoke(stringList, new object[] { "Generic" });
        addMethod?.Invoke(stringList, new object[] { "Types" });

        var countProperty = stringListType.GetProperty("Count");
        var count = countProperty?.GetValue(stringList);

        Console.WriteLine($"   Динамический List<string> содержит {count} элементов");
    }

    static void TestComplexEmit()
    {
        Console.WriteLine("\n3. 🔥 Сложная генерация IL с циклами...");

        var assemblyName = new AssemblyName("LoopAssembly");
        var assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("LoopModule");

        var typeBuilder = moduleBuilder.DefineType("LoopDemo", TypeAttributes.Public);

        var methodBuilder = typeBuilder.DefineMethod(
            "SumNumbers",
            MethodAttributes.Public,
            typeof(int),
            new[] { typeof(int) });

        var il = methodBuilder.GetILGenerator();

        // Локальные переменные: int sum = 0, int i = 0
        var sumLocal = il.DeclareLocal(typeof(int));
        var iLocal = il.DeclareLocal(typeof(int));

        // sum = 0
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Stloc, sumLocal);

        // i = 0
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Stloc, iLocal);

        var loopStart = il.DefineLabel();
        var loopCheck = il.DefineLabel();

        // Переход к проверке условия
        il.Emit(OpCodes.Br, loopCheck);

        // Начало цикла
        il.MarkLabel(loopStart);

        // sum += i
        il.Emit(OpCodes.Ldloc, sumLocal);
        il.Emit(OpCodes.Ldloc, iLocal);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Stloc, sumLocal);

        // i++
        il.Emit(OpCodes.Ldloc, iLocal);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Stloc, iLocal);

        // Проверка условия: i < n
        il.MarkLabel(loopCheck);
        il.Emit(OpCodes.Ldloc, iLocal);
        il.Emit(OpCodes.Ldarg_1); // Загружаем аргумент n
        il.Emit(OpCodes.Blt, loopStart); // Если i < n, переходим к loopStart

        // Возвращаем sum
        il.Emit(OpCodes.Ldloc, sumLocal);
        il.Emit(OpCodes.Ret);

        var loopType = typeBuilder.CreateType();
        var loopInstance = Activator.CreateInstance(loopType);
        var sumMethod = loopType.GetMethod("SumNumbers");

        var result = sumMethod?.Invoke(loopInstance, new object[] { 5 }); // Sum 0+1+2+3+4
        Console.WriteLine($"   Сумма чисел от 0 до 4: {result}");
    }
}