using System.Text.Json;
using System.Text.Json.Serialization;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  РЕЖИМ 3 из 3: NativeAOT + сорс-генератор System.Text.Json.
//
//  А вот здесь код УЖЕ отличается — и это главный урок про NativeAOT:
//  за мгновенный старт платят не деньгами, а изменениями в коде.
//
//  Рефлексивный JsonSerializer.Serialize(data) под AOT либо не скомпилируется
//  без warning'ов, либо упадёт в рантайме. Вместо него — контекст, который
//  сорс-генератор превращает в обычный C#-код на этапе компиляции.
//
//  Публикация:
//      dotnet publish JsonSerializationAOT -c Release -r win-x64
//  Результат: один самодостаточный .exe (~2-3 МБ), .NET на машине не нужен.
// ═══════════════════════════════════════════════════════════════════════════

JsonWorkload.Run(
    mode: "NativeAOT — сорс-генератор вместо рефлексии",

    // Обратите внимание: перегрузка с JsonTypeInfo. Никакой рефлексии —
    // весь код чтения/записи полей сгенерирован на этапе компиляции
    // и его видно глазами в obj/.../generated/.
    serialize: data => JsonSerializer.Serialize(data, AotJsonContext.Default.ListPerson),
    deserialize: json => JsonSerializer.Deserialize(json, AotJsonContext.Default.ListPerson),

    args: args);


/// <summary>
/// Контекст сорс-генератора. Каждый [JsonSerializable] — это заявка
/// «сгенерируй мне сериализатор для этого типа на этапе компиляции».
///
/// Задание: закомментируйте строку с List&lt;Person&gt; и посмотрите,
/// что скажет компилятор, а что — рантайм.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(List<Person>))]
[JsonSerializable(typeof(Person))]
[JsonSerializable(typeof(Address))]
internal partial class AotJsonContext : JsonSerializerContext;
