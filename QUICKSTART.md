# Quick Start Guide

## ?? Project Structure

This solution contains two sets of projects:

### Original Projects (Your Existing Code)
- **JITDemo** - Original JIT performance demonstration
- **R2R** - Original Ready-to-Run performance demonstration  
- **AotDemo** - Demonstrates features incompatible with Native AOT
- **ReflectionDemo** - Advanced reflection demonstrations

### JSON Serialization Comparison Projects (New)
- **JsonSerializationJIT** - JIT compilation with JSON serialization
- **JsonSerializationR2R** - Ready-to-Run with JSON serialization
- **JsonSerializationAOT** - Native AOT with JSON serialization

## ?? Fastest Way to See the JSON Serialization Comparison

### Option 1: Using PowerShell Script (Recommended)
```powershell
.\RunComparison.ps1
```

### Option 2: Using Batch File
```cmd
RunComparison.bat
```

### Option 3: Manual Execution

#### 1. Build all projects
```bash
dotnet publish JsonSerializationJIT -c Release
dotnet publish JsonSerializationR2R -c Release -r win-x64
dotnet publish JsonSerializationAOT -c Release -r win-x64
```

#### 2. Run each demo

**Run individually (interactive mode with pause):**
```bash
# JIT Demo
.\JsonSerializationJIT\bin\Release\net9.0\publish\JsonSerializationJIT.exe

# R2R Demo
.\JsonSerializationR2R\bin\Release\net9.0\win-x64\publish\JsonSerializationR2R.exe

# AOT Demo
.\JsonSerializationAOT\bin\Release\net9.0\win-x64\publish\JsonSerializationAOT.exe
```

**Run in automated mode (no pause):**
```bash
# JIT Demo
.\JsonSerializationJIT\bin\Release\net9.0\publish\JsonSerializationJIT.exe --no-pause

# R2R Demo
.\JsonSerializationR2R\bin\Release\net9.0\win-x64\publish\JsonSerializationR2R.exe --no-pause

# AOT Demo
.\JsonSerializationAOT\bin\Release\net9.0\win-x64\publish\JsonSerializationAOT.exe --no-pause
```

## ?? What You'll See

Each demo will show:
- ?? Startup time
- ?? First run performance (with JIT compilation for JIT demo)
- ?? Second run performance (after warm-up)
- ?? Performance metrics for JSON serialization/deserialization

## ?? Expected Results

### Startup Time
1. **AOT** - Fastest (~10-50ms)
2. **R2R** - Medium (~50-150ms)
3. **JIT** - Slowest (~100-300ms)

### First vs Second Run
- **JIT**: Noticeable improvement (JIT compilation happens on first run)
- **R2R**: Minimal difference (mostly pre-compiled)
- **AOT**: No difference (fully native, no compilation)

## ?? Understanding the Output

### JIT Demo Output
```
????????????????????????????????????????????????????
?   JIT COMPILATION - JSON Serialization Demo     ?
????????????????????????????????????????????????????

??  Startup time: 150 ms

?? First run (with JIT compilation):
   Serialization:   250 ms
   Deserialization: 300 ms
   Total:           550 ms

?? Second run (JIT warmed up):
   Serialization:   180 ms
   Deserialization: 220 ms
   Total:           400 ms

?? Performance improvement: 27.27%
```

**Key Point**: Notice the performance improvement between runs.

### R2R Demo Output
```
????????????????????????????????????????????????????
?  Ready-To-Run - JSON Serialization Demo         ?
????????????????????????????????????????????????????

??  Startup time: 80 ms

?? First run (R2R pre-compiled):
   Serialization:   200 ms
   Deserialization: 240 ms
   Total:           440 ms

?? Second run:
   Serialization:   195 ms
   Deserialization: 235 ms
   Total:           430 ms

?? Difference between runs: 10 ms
```

**Key Point**: Consistent performance from the start.

### AOT Demo Output
```
????????????????????????????????????????????????????
?   AOT COMPILATION - JSON Serialization Demo     ?
????????????????????????????????????????????????????

? Startup time: 35 ms

?? First run (AOT pre-compiled, no JIT):
   Serialization:   190 ms
   Deserialization: 230 ms
   Total:           420 ms

?? Second run:
   Serialization:   190 ms
   Deserialization: 230 ms
   Total:           420 ms

?? Difference between runs: 0 ms
```

**Key Point**: Fastest startup, consistent performance.

## ?? Tips

1. **Run multiple times**: First system execution might include OS overhead
2. **Check Task Manager**: Compare memory usage
3. **Compare file sizes**: See deployment size differences
4. **Measure cold starts**: Restart between tests for accurate startup timing

## ?? Troubleshooting

### Build Errors
- Make sure you have .NET 9 SDK installed
- Run `dotnet --version` to verify

### AOT Build Takes Long
- This is normal - AOT compilation is slower
- Typically takes 10-30 seconds depending on your machine

### Missing Executable
- Make sure build completed successfully
- Check the publish folder paths in the error message

## ?? Learn More

See [README.md](README.md) for detailed explanations and technical details.
