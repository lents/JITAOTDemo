# Project Organization Summary

## ?? Workspace Structure

Your workspace now contains **7 projects** organized into two categories:

### ?? Original Projects (Unchanged)

These are your original projects, restored to their initial state:

1. **JITDemo** (`JITDemo\JITDemo.csproj`)
   - Mathematical and string performance tests
   - Demonstrates JIT warm-up effects
   - Shows factorial calculations, string processing, and heavy computations

2. **R2R** (`R2R\R2R.csproj`)
   - Performance benchmarks with math, strings, and collections
   - Measures startup and execution times
   - Standard .NET project (R2R needs to be enabled at publish time)

3. **AotDemo** (`AotDemo\AotDemo.csproj`)
   - Demonstrates features **incompatible** with Native AOT
   - Tests: Reflection.Emit, dynamic assembly loading, late binding
   - Shows dynamic keyword and complex reflection
   - Has `<PublishAot>true</PublishAot>` but will fail to compile with AOT due to incompatible features

4. **ReflectionDemo** (`ReflectionDemo\ReflectionDemo.csproj`)
   - Advanced reflection demonstrations
   - Conditional code generation
   - Dynamic generic types
   - Complex IL emit with loops

---

### ?? New JSON Serialization Projects

These three new projects provide a focused comparison of compilation strategies:

5. **JsonSerializationJIT** (`JsonSerializationJIT\JsonSerializationJIT.csproj`)
   - Standard .NET console app
   - Uses regular `JsonSerializer.Serialize/Deserialize`
   - Measures JIT compilation overhead on first run
   - Shows performance improvement after warm-up
   - **Config**: No special settings

6. **JsonSerializationR2R** (`JsonSerializationR2R\JsonSerializationR2R.csproj`)
   - Ready-to-Run enabled console app
   - Uses regular `JsonSerializer.Serialize/Deserialize`
   - Shows consistent performance from the start
   - **Config**: 
     ```xml
     <PublishReadyToRun>true</PublishReadyToRun>
     ```

7. **JsonSerializationAOT** (`JsonSerializationAOT\JsonSerializationAOT.csproj`)
   - Native AOT enabled console app
   - Uses source-generated JSON serialization
   - Requires `[JsonSerializable]` attributes
   - Fastest startup, no JIT overhead
   - **Config**: 
     ```xml
     <PublishAot>true</PublishAot>
     <InvariantGlobalization>true</InvariantGlobalization>
     ```

---

## ?? Key Differences

### Code Comparison

#### Original Projects (Your Code)
```csharp
// JITDemo - Your original performance tests
CalculateFactorial(15);
ProcessString("hello_world_performance_test");
PerformHeavyWork(5000000);

// AotDemo - Your AOT-incompatible features demo
TestReflectionEmit();
TestDynamicAssemblyLoading();
TestLateBinding();
```

#### New JSON Serialization Projects
```csharp
// JsonSerializationJIT & JsonSerializationR2R - Standard approach
var json = JsonSerializer.Serialize(testData);
var result = JsonSerializer.Deserialize<List<Person>>(json);

// JsonSerializationAOT - Source generator approach
var json = JsonSerializer.Serialize(testData, AotJsonContext.Default.ListPerson);
var result = JsonSerializer.Deserialize(json, AotJsonContext.Default.ListPerson);
```

---

## ?? Running the Demos

### Compare All JSON Serialization Strategies
```bash
# Automated comparison
.\RunComparison.bat

# Or with PowerShell
.\RunComparison.ps1
```

### Run Original Projects Individually
```bash
dotnet run --project JITDemo
dotnet run --project R2R
dotnet run --project AotDemo
dotnet run --project ReflectionDemo
```

### Run New JSON Serialization Projects
```bash
dotnet run --project JsonSerializationJIT
dotnet run --project JsonSerializationR2R
dotnet run --project JsonSerializationAOT
```

---

## ?? What Each Set Demonstrates

| Category | Projects | Purpose |
|----------|----------|---------|
| **Original** | JITDemo, R2R, AotDemo, ReflectionDemo | Your existing performance tests and reflection demos |
| **New** | JsonSerialization{JIT,R2R,AOT} | Focused JSON serialization comparison for compilation strategies |

---

## ?? Learning Paths

### Want to understand JIT warm-up?
? Run **JITDemo** (original) or **JsonSerializationJIT** (new)

### Want to see AOT limitations?
? Run **AotDemo** (original - shows what breaks)

### Want to compare compilation strategies?
? Run **RunComparison.bat** (compares new JSON projects)

### Want to learn reflection?
? Run **ReflectionDemo** (original - advanced IL emit)

---

## ?? Files and Documentation

- **RunComparison.bat** / **RunComparison.ps1** - Run JSON serialization comparison
- **README.md** - Main documentation
- **QUICKSTART.md** - Quick start guide
- **CODE_DIFFERENCES.md** - Detailed code comparisons

---

## ? Summary

? **Your original projects are untouched and preserved**  
? **Three new projects added for JSON serialization comparison**  
? **Automated scripts to compare the three compilation strategies**  
? **All projects build successfully**  

You now have:
- Your original demos: `JITDemo`, `R2R`, `AotDemo`, `ReflectionDemo`
- New comparison demos: `JsonSerializationJIT`, `JsonSerializationR2R`, `JsonSerializationAOT`
- Easy comparison with `RunComparison.bat` or `RunComparison.ps1`

Enjoy exploring the differences! ??
