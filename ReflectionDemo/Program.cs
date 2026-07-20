using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  ДЕМО 4. Reflection.Emit — и чем его заменить, если нужен NativeAOT
//
//  Первая половина: генерация кода в рантайме (работает только под JIT).
//  Вторая половина: как решить ТУ ЖЕ задачу способом, совместимым с AOT.
//
//  Именно вторая половина — то, ради чего это демо существует. Показать
//  «вот это не работает» легко; ценно показать «вот так надо переписать».
//
//      dotnet run --project ReflectionDemo -c Release -p:PublishAot=false
//      dotnet publish ReflectionDemo -c Release -r win-x64
// ═══════════════════════════════════════════════════════════════════════════

StartupProbe.PrintBanner("Reflection.Emit и AOT-совместимые альтернативы");

bool jit = RuntimeFeature.IsDynamicCodeSupported;
Console.WriteLine(jit
    ? "Динамический код доступен: части A и B отработают обе.\n"
    : "Динамического кода нет: часть A упадёт, часть B — нет. В этом вся мысль.\n");

Console.WriteLine("═══ ЧАСТЬ A. Генерация кода в рантайме (только JIT) ═══\n");
Try("A1. Emit: метод с ветвлением (if/else на IL)", EmitConditionalMethod);
Try("A2. Emit: метод с циклом (сумма 0..n-1)", EmitLoopMethod);
Try("A3. Дженерик, собранный из открытого типа", MakeGenericAtRuntime);

Console.WriteLine("\n═══ ЧАСТЬ B. Те же задачи, но AOT-совместимо ═══\n");
Try("B1. Ветвление: обычный делегат вместо Emit", DelegateInsteadOfEmit);
Try("B2. Цикл: Expression.Compile — тоже JIT, но честнее", ExpressionTreeVersion);
Try("B3. Дженерик: инстанциации перечислены статически", StaticGenericRegistry);

Console.WriteLine("""

   [i] Правило перевода на AOT:
       «сгенерировать код в рантайме» -> «сгенерировать код в компайл-тайме».
       Инструменты: сорс-генераторы (Roslyn), делегаты, дженерики,
       switch-таблицы вместо словаря Type -> Func.

   [?] Вопросы:
       1) B2 использует Expression.Compile(). Почему это НЕ решение для AOT?
          Что вернёт Expression.Compile() в NativeAOT-приложении?
       2) Где в вашем текущем проекте живёт Reflection.Emit, о котором вы
          не догадываетесь? (подсказка: AutoMapper, Moq, EF Core proxies,
          Castle DynamicProxy, старые версии Newtonsoft.Json)
   """);

StartupProbe.PrintFooter();
StartupProbe.PauseIfInteractive(args);

void Try(string name, Action action)
{
    Console.Write($"  {name,-52}");
    try
    {
        action();
        Console.WriteLine(" OK");
    }
    catch (Exception ex)
    {
        Console.WriteLine($" ПАДАЕТ -> {ex.GetType().Name}");
    }
}


// ═══════════════════ ЧАСТЬ A: генерация кода в рантайме ════════════════════

// Собираем на IL эквивалент: int Calculate(int a, int b, string op)
//                            => op == "add" ? a + b : a - b;
static void EmitConditionalMethod()
{
    var asm = AssemblyBuilder.DefineDynamicAssembly(
        new AssemblyName("ConditionalAssembly"), AssemblyBuilderAccess.Run);
    var type = asm.DefineDynamicModule("M").DefineType("Calculator", TypeAttributes.Public);

    var method = type.DefineMethod("Calculate", MethodAttributes.Public,
        typeof(int), [typeof(int), typeof(int), typeof(string)]);

    var il = method.GetILGenerator();
    var elseLabel = il.DefineLabel();
    var endLabel = il.DefineLabel();

    il.Emit(OpCodes.Ldarg_3);                       // op
    il.Emit(OpCodes.Ldstr, "add");
    il.Emit(OpCodes.Call, typeof(string).GetMethod("op_Equality", [typeof(string), typeof(string)])!);
    il.Emit(OpCodes.Brfalse, elseLabel);

    il.Emit(OpCodes.Ldarg_1);                       // a + b
    il.Emit(OpCodes.Ldarg_2);
    il.Emit(OpCodes.Add);
    il.Emit(OpCodes.Br, endLabel);

    il.MarkLabel(elseLabel);                        // a - b
    il.Emit(OpCodes.Ldarg_1);
    il.Emit(OpCodes.Ldarg_2);
    il.Emit(OpCodes.Sub);

    il.MarkLabel(endLabel);
    il.Emit(OpCodes.Ret);

    var created = type.CreateType();
    var instance = Activator.CreateInstance(created);
    var m = created.GetMethod("Calculate")!;

    Assert((int)m.Invoke(instance, [10, 5, "add"])! == 15);
    Assert((int)m.Invoke(instance, [10, 5, "sub"])! == 5);
}

// На IL: int SumNumbers(int n) { int s = 0; for (int i = 0; i < n; i++) s += i; return s; }
static void EmitLoopMethod()
{
    var asm = AssemblyBuilder.DefineDynamicAssembly(
        new AssemblyName("LoopAssembly"), AssemblyBuilderAccess.Run);
    var type = asm.DefineDynamicModule("M").DefineType("LoopDemo", TypeAttributes.Public);

    var method = type.DefineMethod("SumNumbers", MethodAttributes.Public, typeof(int), [typeof(int)]);
    var il = method.GetILGenerator();

    var sum = il.DeclareLocal(typeof(int));
    var i = il.DeclareLocal(typeof(int));
    var loopStart = il.DefineLabel();
    var loopCheck = il.DefineLabel();

    il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stloc, sum);   // sum = 0
    il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stloc, i);     // i = 0
    il.Emit(OpCodes.Br, loopCheck);

    il.MarkLabel(loopStart);
    il.Emit(OpCodes.Ldloc, sum); il.Emit(OpCodes.Ldloc, i);
    il.Emit(OpCodes.Add); il.Emit(OpCodes.Stloc, sum);        // sum += i
    il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldc_I4_1);
    il.Emit(OpCodes.Add); il.Emit(OpCodes.Stloc, i);          // i++

    il.MarkLabel(loopCheck);
    il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldarg_1);
    il.Emit(OpCodes.Blt, loopStart);                          // while (i < n)

    il.Emit(OpCodes.Ldloc, sum);
    il.Emit(OpCodes.Ret);

    var created = type.CreateType();
    var instance = Activator.CreateInstance(created);
    var result = (int)created.GetMethod("SumNumbers")!.Invoke(instance, [5])!;

    Assert(result == 10);   // 0+1+2+3+4
}

static void MakeGenericAtRuntime()
{
    var closed = typeof(List<>).MakeGenericType(typeof(DateTimeOffset));
    var list = Activator.CreateInstance(closed)!;
    closed.GetMethod("Add")!.Invoke(list, [DateTimeOffset.UnixEpoch]);
    Assert((int)closed.GetProperty("Count")!.GetValue(list)! == 1);
}


// ═══════════════════ ЧАСТЬ B: то же самое без генерации кода ═══════════════

// Вместо генерации метода — обычная таблица делегатов.
// Работает везде, читается лучше, отлаживается вообще.
static void DelegateInsteadOfEmit()
{
    var operations = new Dictionary<string, Func<int, int, int>>(StringComparer.OrdinalIgnoreCase)
    {
        ["add"] = static (a, b) => a + b,
        ["sub"] = static (a, b) => a - b,
        ["mul"] = static (a, b) => a * b,
    };

    Assert(operations["add"](10, 5) == 15);
    Assert(operations["sub"](10, 5) == 5);
}

// Expression Tree — «полумера»: код читаемый, но Compile() всё равно
// требует JIT. Под NativeAOT падает так же, как Reflection.Emit.
// Показываем именно чтобы студенты не думали, что это спасение.
static void ExpressionTreeVersion()
{
    var n = Expression.Parameter(typeof(int), "n");
    var body = Expression.Multiply(
        Expression.Divide(Expression.Multiply(n, Expression.Subtract(n, Expression.Constant(1))),
                          Expression.Constant(2)),
        Expression.Constant(1));

    var sum = Expression.Lambda<Func<int, int>>(body, n).Compile();
    Assert(sum(5) == 10);
}

// Дженерики без рантайм-инстанцирования: все нужные комбинации
// упомянуты в коде -> компилятор (любой) обязан их сгенерировать.
static void StaticGenericRegistry()
{
    var registry = new Dictionary<Type, Func<object>>
    {
        [typeof(int)] = static () => new List<int>(),
        [typeof(string)] = static () => new List<string>(),
        [typeof(DateTimeOffset)] = static () => new List<DateTimeOffset>(),
    };

    var list = (List<DateTimeOffset>)registry[typeof(DateTimeOffset)]();
    list.Add(DateTimeOffset.UnixEpoch);
    Assert(list.Count == 1);
}

static void Assert(bool condition)
{
    if (!condition) throw new InvalidOperationException("Результат не совпал с ожидаемым");
}
