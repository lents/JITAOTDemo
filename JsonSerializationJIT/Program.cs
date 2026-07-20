using System.Text.Json;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  РЕЖИМ 1 из 3: чистый JIT + рефлексивный System.Text.Json.
//
//  Отличия от двух соседних проектов — ровно две строки:
//    * в .csproj нет ни PublishReadyToRun, ни PublishAot;
//    * здесь ниже вызывается перегрузка JsonSerializer, работающая через
//      рефлексию (именно на неё ругаются анализаторы IL2026/IL3050).
//
//  Публикация:
//      dotnet publish JsonSerializationJIT -c Release -r win-x64
// ═══════════════════════════════════════════════════════════════════════════

JsonWorkload.Run(
    mode: "JIT — рефлексивный System.Text.Json",

    // Рефлексия: контракты типов строятся в рантайме при первом обращении.
    // Отсюда огромный «налог на первый вызов» в выводе программы.
    serialize: data => JsonSerializer.Serialize(data),
    deserialize: json => JsonSerializer.Deserialize<List<Person>>(json),

    args: args);
