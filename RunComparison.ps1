# Comparison script for JIT, R2R, and AOT compilation demos
# This script builds and runs all three JSON serialization demos for easy comparison

Write-Host "?????????????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host "?  JIT vs AOT vs Ready-to-Run Compilation Comparison       ?" -ForegroundColor Cyan
Write-Host "?  JSON Serialization Benchmarks                            ?" -ForegroundColor Cyan
Write-Host "?????????????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host ""

$ErrorActionPreference = "Stop"

# Function to measure and display
function Run-Demo {
    param(
        [string]$Name,
        [string]$Path,
        [string]$Color
    )
    
    Write-Host "`n???????????????????????????????????????????????????????" -ForegroundColor $Color
    Write-Host "  $Name" -ForegroundColor $Color
    Write-Host "???????????????????????????????????????????????????????" -ForegroundColor $Color
    
    if (Test-Path $Path) {
        # Capture output to parse internal metrics
        $output = @()
        $processTime = Measure-Command {
            $output = & $Path --no-pause
        }
        
        # Display the output
        $output | ForEach-Object { Write-Host $_ }
        
        Write-Host "`n??  Total Process Time: $($processTime.TotalMilliseconds.ToString('N2')) ms" -ForegroundColor $Color
        
        # Return metrics for summary
        return @{
            ProcessTime = $processTime.TotalMilliseconds
            Output = $output -join "`n"
        }
    } else {
        Write-Host "? Error: Executable not found at $Path" -ForegroundColor Red
        Write-Host "Please build the project first." -ForegroundColor Yellow
        return $null
    }
}

# Build all projects with time measurement
Write-Host "?? Building all projects..." -ForegroundColor Yellow
Write-Host ""

$buildTimes = @{}

try {
    # JIT Build
    Write-Host "  Building JsonSerializationJIT (Release)..." -ForegroundColor Gray
    $jitBuildTime = Measure-Command {
        dotnet publish JsonSerializationJIT -c Release --nologo -v q
    }
    $buildTimes['JIT'] = $jitBuildTime.TotalSeconds
    Write-Host "    ? Built in $($jitBuildTime.TotalSeconds.ToString('N2')) seconds" -ForegroundColor Green
    
    # R2R Build
    Write-Host "`n  Building JsonSerializationR2R (Release with ReadyToRun)..." -ForegroundColor Gray
    $r2rBuildTime = Measure-Command {
        dotnet publish JsonSerializationR2R -c Release -r win-x64 --nologo -v q
    }
    $buildTimes['R2R'] = $r2rBuildTime.TotalSeconds
    Write-Host "    ? Built in $($r2rBuildTime.TotalSeconds.ToString('N2')) seconds" -ForegroundColor Green
    
    # AOT Build (This will be slow)
    Write-Host "`n  Building JsonSerializationAOT (Native AOT)..." -ForegroundColor Gray
    Write-Host "    ? This may take 10-30 seconds (native compilation)..." -ForegroundColor Yellow
    $aotBuildTime = Measure-Command {
        dotnet publish JsonSerializationAOT -c Release -r win-x64 --nologo -v q
    }
    $buildTimes['AOT'] = $aotBuildTime.TotalSeconds
    Write-Host "    ? Built in $($aotBuildTime.TotalSeconds.ToString('N2')) seconds" -ForegroundColor Green
    
    Write-Host "`n? All projects built successfully!" -ForegroundColor Green
} catch {
    Write-Host "`n? Build failed: $_" -ForegroundColor Red
    exit 1
}

# Display build time comparison
Write-Host "`n??  Build Time Comparison:" -ForegroundColor Cyan
Write-Host "???????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host ("  JIT:  {0,10:N2} seconds" -f $buildTimes['JIT']) -ForegroundColor White
Write-Host ("  R2R:  {0,10:N2} seconds" -f $buildTimes['R2R']) -ForegroundColor White
Write-Host ("  AOT:  {0,10:N2} seconds (native compilation)" -f $buildTimes['AOT']) -ForegroundColor White
$speedup = $buildTimes['AOT'] / $buildTimes['JIT']
Write-Host "`n  ??  AOT took $($speedup.ToString('N1'))x longer than JIT" -ForegroundColor Yellow

# Display deployment sizes
Write-Host "`n?? Deployment Sizes:" -ForegroundColor Cyan
Write-Host "???????????????????????????????????????????????????????" -ForegroundColor Cyan

$jitSize = (Get-ChildItem -Path "JsonSerializationJIT\bin\Release\net9.0\publish\JsonSerializationJIT.exe").Length / 1KB
$r2rSize = (Get-ChildItem -Path "JsonSerializationR2R\bin\Release\net9.0\win-x64\publish" -Recurse | Measure-Object -Property Length -Sum).Sum / 1MB
$aotSize = (Get-ChildItem -Path "JsonSerializationAOT\bin\Release\net9.0\win-x64\publish" -Recurse | Measure-Object -Property Length -Sum).Sum / 1MB

Write-Host ("  JIT:  {0,10:N2} KB" -f $jitSize) -ForegroundColor White
Write-Host ("  R2R:  {0,10:N2} MB" -f $r2rSize) -ForegroundColor White
Write-Host ("  AOT:  {0,10:N2} MB" -f $aotSize) -ForegroundColor White

# Run demos with measurements
Write-Host "`n?? Running Demos..." -ForegroundColor Cyan

$runMetrics = @{}

$runMetrics['JIT'] = Run-Demo -Name "JIT DEMO (Just-In-Time Compilation)" `
         -Path "JsonSerializationJIT\bin\Release\net9.0\publish\JsonSerializationJIT.exe" `
         -Color "Yellow"

$runMetrics['R2R'] = Run-Demo -Name "R2R DEMO (Ready-to-Run)" `
         -Path "JsonSerializationR2R\bin\Release\net9.0\win-x64\publish\JsonSerializationR2R.exe" `
         -Color "Magenta"

$runMetrics['AOT'] = Run-Demo -Name "AOT DEMO (Ahead-of-Time Native)" `
         -Path "JsonSerializationAOT\bin\Release\net9.0\win-x64\publish\JsonSerializationAOT.exe" `
         -Color "Green"

# Parse startup times from output
function Get-StartupTime {
    param([string]$Output)
    
    if ($Output -match "Startup time:\s+(\d+)\s+ms") {
        return [int]$Matches[1]
    }
    return $null
}

# Extract and compare startup times
Write-Host "`n? Startup Time Comparison:" -ForegroundColor Cyan
Write-Host "???????????????????????????????????????????????????????" -ForegroundColor Cyan

$jitStartup = Get-StartupTime -Output $runMetrics['JIT'].Output
$r2rStartup = Get-StartupTime -Output $runMetrics['R2R'].Output
$aotStartup = Get-StartupTime -Output $runMetrics['AOT'].Output

if ($jitStartup) { Write-Host ("  JIT:  {0,10} ms (includes JIT compilation)" -f $jitStartup) -ForegroundColor White }
if ($r2rStartup) { Write-Host ("  R2R:  {0,10} ms (pre-compiled)" -f $r2rStartup) -ForegroundColor White }
if ($aotStartup) { Write-Host ("  AOT:  {0,10} ms (native, fastest)" -f $aotStartup) -ForegroundColor White }

if ($aotStartup -and $jitStartup) {
    $improvement = (($jitStartup - $aotStartup) / $jitStartup) * 100
    Write-Host "`n  ? AOT startup is $($improvement.ToString('N1'))% faster than JIT" -ForegroundColor Green
}

# Process time comparison
Write-Host "`n??  Total Process Time (including OS overhead):" -ForegroundColor Cyan
Write-Host "???????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host ("  JIT:  {0,10:N2} ms" -f $runMetrics['JIT'].ProcessTime) -ForegroundColor White
Write-Host ("  R2R:  {0,10:N2} ms" -f $runMetrics['R2R'].ProcessTime) -ForegroundColor White
Write-Host ("  AOT:  {0,10:N2} ms" -f $runMetrics['AOT'].ProcessTime) -ForegroundColor White

# Summary
Write-Host "`n?????????????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host "?  Comparison Complete!                                     ?" -ForegroundColor Cyan
Write-Host "?????????????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host ""
Write-Host "?? Summary Table:" -ForegroundColor White
Write-Host "???????????????????????????????????????????????????????" -ForegroundColor Gray
Write-Host ("  Metric          ?  JIT       ?  R2R       ?  AOT      ") -ForegroundColor Gray
Write-Host "???????????????????????????????????????????????????????" -ForegroundColor Gray
Write-Host ("  Build Time      ? {0,7:N1}s  ? {1,7:N1}s  ? {2,7:N1}s " -f $buildTimes['JIT'], $buildTimes['R2R'], $buildTimes['AOT']) -ForegroundColor White
if ($jitStartup -and $r2rStartup -and $aotStartup) {
    Write-Host ("  Startup Time    ? {0,7}ms  ? {1,7}ms  ? {2,7}ms " -f $jitStartup, $r2rStartup, $aotStartup) -ForegroundColor White
}
Write-Host ("  Process Time    ? {0,7:N0}ms  ? {1,7:N0}ms  ? {2,7:N0}ms " -f $runMetrics['JIT'].ProcessTime, $runMetrics['R2R'].ProcessTime, $runMetrics['AOT'].ProcessTime) -ForegroundColor White
Write-Host "???????????????????????????????????????????????????????" -ForegroundColor Gray
Write-Host ""
Write-Host "?? Key Observations:" -ForegroundColor White
Write-Host "  • AOT has the fastest startup time but slowest build" -ForegroundColor Gray
Write-Host "  • JIT shows improvement between first and second run" -ForegroundColor Gray
Write-Host "  • R2R provides a balance between build time and startup" -ForegroundColor Gray
Write-Host "  • Process time includes OS overhead (similar for all)" -ForegroundColor Gray
Write-Host ""
Write-Host "? Trade-offs:" -ForegroundColor White
Write-Host "  • JIT: Fast build, slow startup, flexible" -ForegroundColor Gray
Write-Host "  • R2R: Medium build, fast startup, flexible" -ForegroundColor Gray
Write-Host "  • AOT: Slow build, fastest startup, limited features" -ForegroundColor Gray
Write-Host ""
Write-Host "?? Tip: Run the script multiple times to see consistency" -ForegroundColor Yellow
Write-Host ""
