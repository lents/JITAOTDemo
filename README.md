# JIT vs AOT vs Ready-to-Run Compilation Comparison

This solution demonstrates the differences between three compilation strategies in .NET 9 using **JSON Serialization** as a benchmark example.

## ?? Project Structure

### Original Performance Demos
- **JITDemo** - Original JIT performance tests with mathematical operations
- **R2R** - Original Ready-to-Run performance benchmarks
- **AotDemo** - Demonstrates features incompatible with Native AOT (Reflection.Emit, dynamic loading, etc.)
- **ReflectionDemo** - Advanced reflection and IL generation demonstrations

### JSON Serialization Comparison Projects

These three projects provide a focused comparison of compilation strategies using JSON serialization:

#### 1. **JsonSerializationJIT** - Just-In-Time Compilation
- **What it is**: Traditional .NET runtime behavior where code is compiled at runtime
- **Characteristics**:
  - Slower first execution (compilation overhead)
  - Faster subsequent executions (code is already compiled)
  - Larger memory footprint
  - Flexible - supports all .NET features

#### 2. **JsonSerializationR2R** - Ready-to-Run
- **What it is**: Hybrid approach with pre-compiled code + JIT fallback
- **Characteristics**:
  - Faster startup than pure JIT
  - Can still use JIT for optimizations
  - Larger deployment size than JIT
  - Compatible with all .NET features

#### 3. **JsonSerializationAOT** - Ahead-of-Time Compilation
- **What it is**: Full native compilation at build time
- **Characteristics**:
  - Fastest startup time
  - Smallest deployment size
  - No JIT overhead
  - Limited reflection support (requires source generators)

## ?? Running the JSON Serialization Demos

### Run in Debug Mode (All use JIT)
```bash
dotnet run --project JsonSerializationJIT
dotnet run --project JsonSerializationR2R
dotnet run --project JsonSerializationAOT
```

### Publish and Run with Optimizations

#### JIT (Release build)
```bash
cd JsonSerializationJIT
dotnet publish -c Release
.\bin\Release\net9.0\publish\JsonSerializationJIT.exe
```

#### Ready-to-Run
```bash
cd JsonSerializationR2R
dotnet publish -c Release -r win-x64
.\bin\Release\net9.0\win-x64\publish\JsonSerializationR2R.exe
```

#### AOT (Native)
```bash
cd JsonSerializationAOT
dotnet publish -c Release -r win-x64
.\bin\Release\net9.0\win-x64\publish\JsonSerializationAOT.exe
```

## ?? What to Expect

### Startup Time
- **AOT**: ~10-50ms ? (Fastest)
- **R2R**: ~50-150ms ?? (Medium)
- **JIT**: ~100-300ms ?? (Slowest)

### First Execution Performance
- **AOT**: Consistent from start ?
- **R2R**: Near-optimal from start ?
- **JIT**: Slower due to compilation ??

### Subsequent Execution Performance
- **All three**: Similar performance once warmed up

### Deployment Size
- **JIT**: Smallest (~200KB)
- **R2R**: Medium (~2-5MB with R2R images)
- **AOT**: Largest initially, but smallest final (~3-8MB, self-contained)

## ?? JSON Serialization Specifics

### JIT Version
```csharp
// Uses standard System.Text.Json
var json = JsonSerializer.Serialize(data);
var result = JsonSerializer.Deserialize<List<Person>>(json);
```

### R2R Version
```csharp
// Same as JIT, but with pre-compiled IL
var json = JsonSerializer.Serialize(data);
var result = JsonSerializer.Deserialize<List<Person>>(json);
```

### AOT Version
```csharp
// Requires source generators for reflection
[JsonSerializable(typeof(List<Person>))]
internal partial class AotJsonContext : JsonSerializerContext { }

var options = new JsonSerializerOptions
{
    TypeInfoResolver = AotJsonContext.Default
};
var json = JsonSerializer.Serialize(data, options);
```

## ?? Key Differences

| Feature | JIT | R2R | AOT |
|---------|-----|-----|-----|
| **Reflection** | Full support ? | Full support ? | Limited ?? |
| **Dynamic code** | Supported ? | Supported ? | Not supported ? |
| **Startup time** | Slow ?? | Medium ?? | Fast ? |
| **Steady-state performance** | Fast ? | Fast ? | Fast ? |
| **Deployment size** | Small ?? | Medium ???? | Medium ???? |
| **Build time** | Fast ? | Medium ?? | Slow ?? |
| **Cross-platform** | Yes ? | Partial ?? | Platform-specific ? |

## ?? When to Use Each

### Use **JIT** when:
- Development and debugging
- Maximum flexibility needed
- Deployment size is critical
- Dynamic code generation required

### Use **R2R** when:
- Startup performance matters
- Still need full .NET features
- Can afford larger deployments
- Hybrid approach preferred

### Use **AOT** when:
- Startup time is critical (microservices, serverless)
- Minimal deployment size needed
- Predictable performance required
- Limited reflection is acceptable

## ??? Technical Notes

### AOT Limitations
AOT doesn't support:
- `Reflection.Emit`
- Dynamic assembly loading
- Late binding without source generators
- `dynamic` keyword (limited support)

### Source Generators for AOT
To make JSON serialization work with AOT, we use source generators:

```csharp
[JsonSerializable(typeof(MyType))]
partial class MyJsonContext : JsonSerializerContext { }
```

This generates serialization code at compile time, eliminating the need for runtime reflection.

## ?? Additional Resources

- [.NET Native AOT Documentation](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)
- [ReadyToRun Compilation](https://learn.microsoft.com/en-us/dotnet/core/deploying/ready-to-run)
- [System.Text.Json Source Generators](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation)

## ?? Benchmarking Tips

For accurate comparisons:
1. Always use Release builds
2. Publish with appropriate runtime identifier
3. Run multiple iterations to warm up
4. Measure both startup and steady-state performance
5. Consider deployment size and build time

## ?? Comparison Script

Run all three demos and compare:

```powershell
# PowerShell script to compare all three
Write-Host "Building all projects..."

dotnet publish JITDemo -c Release
dotnet publish R2R -c Release -r win-x64
dotnet publish AotDemo -c Release -r win-x64

Write-Host "`n=== JIT Demo ==="
Measure-Command { .\JITDemo\bin\Release\net9.0\publish\JITDemo.exe }

Write-Host "`n=== R2R Demo ==="
Measure-Command { .\R2R\bin\Release\net9.0\win-x64\publish\R2R.exe }

Write-Host "`n=== AOT Demo ==="
Measure-Command { .\AotDemo\bin\Release\net9.0\win-x64\publish\AotDemo.exe }
```

## ?? License

This is a demonstration project for educational purposes.
