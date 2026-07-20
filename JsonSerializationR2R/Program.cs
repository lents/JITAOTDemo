using System.Text.Json;
using JitAot.Shared;

// ═══════════════════════════════════════════════════════════════════════════
//  РЕЖИМ 2 из 3: ReadyToRun + тот же самый рефлексивный System.Text.Json.
//
//  Код здесь ПОБУКВЕННО совпадает с JsonSerializationJIT — сравните файлы.
//  Разница живёт только в .csproj: <PublishReadyToRun>true</PublishReadyToRun>.
//
//  Это ключевое свойство R2R: НИ ОДНОЙ строки кода менять не нужно.
//  Ни ограничений, ни рефакторинга — только время сборки и размер артефакта.
//
//  Публикация (без -r win-x64 свойство молча проигнорируется!):
//      dotnet publish JsonSerializationR2R -c Release -r win-x64
// ═══════════════════════════════════════════════════════════════════════════

JsonWorkload.Run(
    mode: "ReadyToRun — тот же код, предкомпилированный IL",

    serialize: data => JsonSerializer.Serialize(data),
    deserialize: json => JsonSerializer.Deserialize<List<Person>>(json),

    args: args);
