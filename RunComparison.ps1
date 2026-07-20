<#
.SYNOPSIS
    Сравнение JIT / ReadyToRun / NativeAOT на одинаковой нагрузке (JSON-сериализация).

.DESCRIPTION
    Скрипт публикует три проекта, замеряет время сборки, размер артефакта
    и — главное — ХОЛОДНЫЙ СТАРТ по нескольким запускам, и печатает сводную таблицу.

    Что было исправлено по сравнению со старой версией:
      * файл был сохранён в неверной кодировке (весь русский текст = «?») — переписан в UTF-8;
      * пути были захардкожены как net9.0 — теперь TFM определяется автоматически;
      * холодный старт мерился ОДНИМ запуском — теперь берётся медиана из N запусков;
      * скрипт зависал, потому что демо звали Console.ReadKey() — исправлено в самих демо;
      * добавлена проверка окружения для NativeAOT (C++ toolchain / vswhere).

.PARAMETER Runs
    Сколько раз запускать каждый артефакт для замера старта. По умолчанию 5.

.PARAMETER SkipBuild
    Не публиковать заново, использовать уже собранные артефакты.

.PARAMETER Rid
    Runtime identifier. По умолчанию win-x64.

.EXAMPLE
    .\RunComparison.ps1
    .\RunComparison.ps1 -Runs 10
    .\RunComparison.ps1 -SkipBuild
#>

[CmdletBinding()]
param(
    [int]$Runs = 5,
    [switch]$SkipBuild,
    [string]$Rid = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$OutputEncoding = [Console]::OutputEncoding = [System.Text.Encoding]::UTF8

# ─────────────────────────────────────────────────────────────────────────────
# Вспомогательные функции
# ─────────────────────────────────────────────────────────────────────────────

function Write-Header {
    param([string]$Text, [string]$Color = "Cyan")
    Write-Host ""
    Write-Host ("═" * 72) -ForegroundColor $Color
    Write-Host "  $Text" -ForegroundColor $Color
    Write-Host ("═" * 72) -ForegroundColor $Color
}

# TFM берём из Directory.Build.props, а не из головы —
# чтобы при переезде на следующий .NET скрипт не сломался.
function Get-TargetFramework {
    $props = Join-Path $root "Directory.Build.props"
    if (Test-Path $props) {
        $m = Select-String -Path $props -Pattern '<TargetFramework>([^<]+)</TargetFramework>' | Select-Object -First 1
        if ($m) { return $m.Matches[0].Groups[1].Value }
    }
    throw "Не удалось определить TargetFramework из Directory.Build.props"
}

# NativeAOT на Windows требует линковщика MSVC. Если его нет — publish упадёт
# с невнятным MSB3073, поэтому проверяем заранее и подсказываем, что делать.
function Initialize-NativeToolchain {
    $installer = "C:\Program Files (x86)\Microsoft Visual Studio\Installer"
    if ((Test-Path (Join-Path $installer "vswhere.exe")) -and ($env:PATH -notlike "*$installer*")) {
        $env:PATH = "$installer;$env:PATH"
        Write-Host "  [i] vswhere.exe добавлен в PATH для этой сессии" -ForegroundColor DarkGray
        return $true
    }
    if (Get-Command vswhere.exe -ErrorAction SilentlyContinue) { return $true }

    Write-Host @"
  [!] Не найден vswhere.exe — публикация NativeAOT, скорее всего, упадёт.
      Установите в Visual Studio Installer рабочую нагрузку
      "Разработка классических приложений на C++" (Desktop development with C++).
"@ -ForegroundColor Yellow
    return $false
}

function Get-DirectorySize {
    param([string]$Path)
    if (-not (Test-Path $Path)) { return 0 }
    $sum = (Get-ChildItem -Path $Path -Recurse -File |
            Where-Object { $_.Extension -ne ".pdb" } |     # pdb в поставку не идёт
            Measure-Object -Property Length -Sum).Sum
    return [double]$sum / 1MB
}

# Холодный старт: медиана из N запусков. Один замер ничего не значит —
# первый запуск греет файловый кэш ОС, а планировщик добавляет случайный шум.
function Measure-ColdStart {
    param([string]$Exe, [int]$Times)

    $samples = @()
    $lastOutput = ""

    for ($i = 0; $i -lt $Times; $i++) {
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $lastOutput = & $Exe 2>&1 | Out-String
        $sw.Stop()
        $samples += $sw.Elapsed.TotalMilliseconds
    }

    $sorted = $samples | Sort-Object
    return [pscustomobject]@{
        Median = $sorted[[int]($sorted.Count / 2)]
        Min    = $sorted[0]
        Max    = $sorted[-1]
        Output = $lastOutput
    }
}

# Достаём метрику, которую печатает сам StartupProbe внутри приложения.
function Get-InternalMetric {
    param([string]$Output, [string]$Pattern)
    $m = [regex]::Match($Output, $Pattern)
    if ($m.Success) { return [double]($m.Groups[1].Value -replace '\s', '' -replace ',', '.') }
    return $null
}

# ─────────────────────────────────────────────────────────────────────────────
# Конфигурация сравнения
# ─────────────────────────────────────────────────────────────────────────────

$tfm = Get-TargetFramework

$scenarios = @(
    [pscustomobject]@{
        Key      = "JIT"
        Title    = "JIT — код компилируется в рантайме"
        Project  = "JsonSerializationJIT"
        Color    = "Yellow"
        # Framework-dependent: рантайм на машине должен быть установлен
        PublishArgs = @("-c", "Release", "-r", $Rid, "--self-contained", "false")
        PublishDir  = "JsonSerializationJIT\bin\Release\$tfm\$Rid\publish"
        Exe         = "JsonSerializationJIT.exe"
    },
    [pscustomobject]@{
        Key      = "R2R"
        Title    = "ReadyToRun — IL + предкомпилированный машинный код"
        Project  = "JsonSerializationR2R"
        Color    = "Magenta"
        PublishArgs = @("-c", "Release", "-r", $Rid, "--self-contained", "false", "-p:PublishReadyToRun=true")
        PublishDir  = "JsonSerializationR2R\bin\Release\$tfm\$Rid\publish"
        Exe         = "JsonSerializationR2R.exe"
    },
    [pscustomobject]@{
        Key      = "AOT"
        Title    = "NativeAOT — один нативный самодостаточный файл"
        Project  = "JsonSerializationAOT"
        Color    = "Green"
        PublishArgs = @("-c", "Release", "-r", $Rid)
        PublishDir  = "JsonSerializationAOT\bin\Release\$tfm\$Rid\publish"
        Exe         = "JsonSerializationAOT.exe"
    }
)

# ─────────────────────────────────────────────────────────────────────────────
# Поехали
# ─────────────────────────────────────────────────────────────────────────────

Write-Header "JIT vs ReadyToRun vs NativeAOT — одинаковый код, три режима компиляции"
Write-Host "  Целевая платформа : $tfm / $Rid"
Write-Host "  Запусков на замер : $Runs"
Write-Host "  SDK               : $(dotnet --version)"
Write-Host ""

if (-not $SkipBuild) {
    Initialize-NativeToolchain | Out-Null

    Write-Header "Шаг 1 из 3. Публикация" "White"
    foreach ($s in $scenarios) {
        Write-Host ("  {0,-4} {1}" -f $s.Key, $s.Project) -NoNewline
        if ($s.Key -eq "AOT") { Write-Host "  (нативная компиляция, это долго)" -NoNewline -ForegroundColor DarkGray }

        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $log = dotnet publish (Join-Path $root $s.Project) @($s.PublishArgs) --nologo -v q 2>&1 | Out-String
        $sw.Stop()

        if ($LASTEXITCODE -ne 0) {
            Write-Host "  ОШИБКА" -ForegroundColor Red
            Write-Host $log -ForegroundColor DarkRed
            if ($s.Key -eq "AOT") {
                Write-Host "  Подсказка: для NativeAOT нужен C++ toolchain. См. README.md, раздел 'Требования'." -ForegroundColor Yellow
            }
            exit 1
        }

        $s | Add-Member -NotePropertyName BuildSeconds -NotePropertyValue $sw.Elapsed.TotalSeconds -Force
        Write-Host ("  {0,6:N1} с" -f $sw.Elapsed.TotalSeconds) -ForegroundColor $s.Color
    }
} else {
    Write-Host "  Публикация пропущена (-SkipBuild)" -ForegroundColor DarkGray
    foreach ($s in $scenarios) { $s | Add-Member -NotePropertyName BuildSeconds -NotePropertyValue 0 -Force }
}

# ── Размеры ──────────────────────────────────────────────────────────────────
Write-Header "Шаг 2 из 3. Размер поставки (без .pdb)" "White"
foreach ($s in $scenarios) {
    $dir = Join-Path $root $s.PublishDir
    $size = Get-DirectorySize $dir
    $files = if (Test-Path $dir) { (Get-ChildItem $dir -Recurse -File | Where-Object Extension -ne ".pdb").Count } else { 0 }
    $s | Add-Member -NotePropertyName SizeMb -NotePropertyValue $size -Force
    $s | Add-Member -NotePropertyName FileCount -NotePropertyValue $files -Force
    Write-Host ("  {0,-4} {1,8:N2} МБ   файлов: {2,3}" -f $s.Key, $size, $files) -ForegroundColor $s.Color
}
Write-Host ""
Write-Host "  [i] JIT и R2R — framework-dependent: на машине ДОЛЖЕН быть установлен .NET." -ForegroundColor DarkGray
Write-Host "      NativeAOT самодостаточен: этот .exe запустится на голой системе." -ForegroundColor DarkGray

# ── Запуски ──────────────────────────────────────────────────────────────────
Write-Header "Шаг 3 из 3. Запуск и замеры" "White"
foreach ($s in $scenarios) {
    $exe = Join-Path $root (Join-Path $s.PublishDir $s.Exe)
    if (-not (Test-Path $exe)) {
        Write-Host "  [!] Не найден: $exe" -ForegroundColor Red
        continue
    }

    Write-Host ""
    Write-Host "  ── $($s.Title)" -ForegroundColor $s.Color

    $r = Measure-ColdStart -Exe $exe -Times $Runs
    $s | Add-Member -NotePropertyName ProcessMs -NotePropertyValue $r.Median -Force
    $s | Add-Member -NotePropertyName ProcessMin -NotePropertyValue $r.Min -Force

    # Метрики, которые приложение измерило само (см. Shared/StartupProbe.cs)
    $s | Add-Member -Force -NotePropertyName TtfmcMs `
        -NotePropertyValue (Get-InternalMetric $r.Output 'Время до первой строки C#\s*:\s*([\d\s,\.]+)\s*мс')
    $s | Add-Member -Force -NotePropertyName FirstOpMs `
        -NotePropertyValue (Get-InternalMetric $r.Output 'сериализация\s*:\s*([\d\s,\.]+)\s*мс')

    Write-Host ("     полное время процесса : медиана {0,7:N1} мс  (лучшая {1,6:N1})" -f $r.Median, $r.Min)
    if ($null -ne $s.TtfmcMs)   { Write-Host ("     до первой строки C#   : {0,15:N1} мс" -f $s.TtfmcMs) }
    if ($null -ne $s.FirstOpMs) { Write-Host ("     первая сериализация   : {0,15:N2} мс" -f $s.FirstOpMs) }
}

# ── Сводка ───────────────────────────────────────────────────────────────────
Write-Header "СВОДНАЯ ТАБЛИЦА"

$fmt = "  {0,-22} {1,12} {2,12} {3,12}"
Write-Host ($fmt -f "Метрика", "JIT", "R2R", "NativeAOT") -ForegroundColor White
Write-Host ("  " + ("─" * 62)) -ForegroundColor DarkGray

function Row {
    param([string]$Name, [string]$Prop, [string]$Format, [switch]$LowerIsBetter)
    $values = $scenarios | ForEach-Object { $_.$Prop }
    $cells = $values | ForEach-Object { if ($null -eq $_) { "н/д" } else { $Format -f $_ } }
    Write-Host ($fmt -f $Name, $cells[0], $cells[1], $cells[2])
}

Row "Время публикации, с"    "BuildSeconds" "{0:N1}"
Row "Размер поставки, МБ"    "SizeMb"       "{0:N2}"
Row "Файлов в поставке"      "FileCount"    "{0:N0}"
Row "Процесс целиком, мс"    "ProcessMs"    "{0:N0}"
Row "До первой строки C#, мс" "TtfmcMs"     "{0:N0}"
Row "Первая операция, мс"    "FirstOpMs"    "{0:N2}"

Write-Host ("  " + ("─" * 62)) -ForegroundColor DarkGray

$jit = $scenarios | Where-Object Key -eq "JIT"
$aot = $scenarios | Where-Object Key -eq "AOT"
$r2r = $scenarios | Where-Object Key -eq "R2R"

if ($jit.TtfmcMs -and $aot.TtfmcMs) {
    $gain = (1 - $aot.TtfmcMs / $jit.TtfmcMs) * 100
    Write-Host ""
    Write-Host ("  NativeAOT стартует на {0:N0}% быстрее JIT" -f $gain) -ForegroundColor Green
}
if ($jit.TtfmcMs -and $r2r.TtfmcMs) {
    $gain = (1 - $r2r.TtfmcMs / $jit.TtfmcMs) * 100
    Write-Host ("  ReadyToRun стартует на {0:N0}% быстрее JIT — БЕЗ единой правки в коде" -f $gain) -ForegroundColor Magenta
}

Write-Host @"

  Что обсудить по этой таблице:
    1. Почему выигрыш AOT в «полном времени процесса» меньше, чем в «до первой строки C#»?
    2. Размер поставки JIT считается без рантайма. Честно ли это сравнение?
       Посчитайте заново с --self-contained true.
    3. Публикация AOT дороже по времени. Как это влияет на CI и на цикл разработки?
    4. В каком из трёх режимов «первая операция» ближе всего к установившейся скорости?

  Задания к занятию — в TASKS.md, план занятия — в LESSON.md
"@ -ForegroundColor DarkGray

Write-Host ""
