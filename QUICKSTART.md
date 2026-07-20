# Шпаргалка: команды

TFM — `net10.0` (задан в `Directory.Build.props`). RID в примерах — `win-x64`.

## Проверка окружения

```powershell
dotnet --version                       # нужен .NET 10 SDK
# для NativeAOT на Windows — C++ toolchain; если publish падает на vswhere.exe:
$env:PATH = "C:\Program Files (x86)\Microsoft Visual Studio\Installer;$env:PATH"
```

## Сборка и запуск (JIT, без публикации)

```powershell
dotnet build -c Release
dotnet run --project JITDemo         -c Release
dotnet run --project R2R             -c Release
dotnet run --project ReflectionDemo  -c Release -p:PublishAot=false   # честный JIT
dotnet run --project AotDemo         -c Release -p:PublishAot=false   # честный JIT
dotnet run --project WebAppDemo      -c Release
```

`-p:PublishAot=false` обязателен для `AotDemo`/`ReflectionDemo`: `PublishAot=true` в `.csproj`
включает feature switches (нет `IsDynamicCodeSupported`, отключён рефлексивный `System.Text.Json`)
уже при обычном `dotnet run`.

## JIT — публикация

```powershell
dotnet publish JsonSerializationJIT -c Release
.\JsonSerializationJIT\bin\Release\net10.0\publish\JsonSerializationJIT.exe
```

## ReadyToRun — публикация

`-r win-x64` обязателен, иначе `PublishReadyToRun` молча игнорируется.

```powershell
dotnet publish JsonSerializationR2R -c Release -r win-x64
.\JsonSerializationR2R\bin\Release\net10.0\win-x64\publish\JsonSerializationR2R.exe

dotnet publish R2R        -c Release -r win-x64
dotnet publish WebAppDemo -c Release -r win-x64
```

Сравнить R2R с JIT на одном и том же проекте:

```powershell
dotnet publish R2R -c Release -r win-x64 -p:PublishReadyToRun=false -o out-jit
dotnet publish R2R -c Release -r win-x64 -p:PublishReadyToRun=true  -o out-r2r
.\out-jit\R2R.exe
.\out-r2r\R2R.exe
```

## NativeAOT — публикация

```powershell
dotnet publish JsonSerializationAOT -c Release -r win-x64
.\JsonSerializationAOT\bin\Release\net10.0\win-x64\publish\JsonSerializationAOT.exe

dotnet publish AotDemo        -c Release -r win-x64
dotnet publish ReflectionDemo -c Release -r win-x64
dotnet publish AotPInvokeDemo -c Release -r win-x64
```

Размер поставки (`.pdb` в поставку не идёт):

```powershell
Get-ChildItem .\JsonSerializationAOT\bin\Release\net10.0\win-x64\publish\ |
    Select-Object Name, @{n='МБ';e={[math]::Round($_.Length/1MB,2)}}
# JsonSerializationAOT.exe = 2,31 МБ  (измерено)
```

## Автоматическое сравнение трёх режимов

```powershell
.\RunComparison.ps1              # публикует, меряет старт (медиана из 5 запусков), печатает таблицу
.\RunComparison.ps1 -Runs 10
.\RunComparison.ps1 -SkipBuild
.\RunComparison.bat
```

## Полезные переключатели

```powershell
# JIT: выключить многоуровневую компиляцию / OSR / PGO
$env:DOTNET_TieredCompilation = 0
$env:DOTNET_TC_OnStackReplacement = 0
$env:DOTNET_TieredPGO = 0
Remove-Item Env:DOTNET_TieredCompilation, Env:DOTNET_TC_OnStackReplacement, Env:DOTNET_TieredPGO

# R2R: composite-образ (требует self-contained)
dotnet publish R2R -c Release -r win-x64 --self-contained -p:PublishReadyToRunComposite=true

# NativeAOT: рычаги размера
dotnet publish JsonSerializationAOT -c Release -r win-x64 `
    -p:InvariantGlobalization=true -p:UseSystemResourceKeys=true `
    -p:StackTraceSupport=false -p:OptimizationPreference=Size

# Пауза перед выходом (для ручного запуска)
.\JsonSerializationAOT\bin\Release\net10.0\win-x64\publish\JsonSerializationAOT.exe --pause
```

## Пути публикации

| Режим | Путь |
|---|---|
| JIT (без RID) | `<Проект>\bin\Release\net10.0\publish\` |
| R2R / AOT (с RID) | `<Проект>\bin\Release\net10.0\win-x64\publish\` |

Подробности — в [README.md](README.md) и [CODE_DIFFERENCES.md](CODE_DIFFERENCES.md).
