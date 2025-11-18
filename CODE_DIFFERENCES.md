# Code Differences Between JIT, R2R, and AOT

This document highlights the key code differences between the three compilation approaches.

## Project Configuration Files

### JITDemo.csproj (Standard .NET)
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

**Key Points:**
- No special compilation settings
- Uses standard JIT compilation at runtime
- Smallest project file

---

### R2R.csproj (Ready-to-Run)
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <PublishReadyToRun>true</PublishReadyToRun>
    <PublishSingleFile>false</PublishSingleFile>
  </PropertyGroup>
</Project>
```

**Key Points:**
- `PublishReadyToRun>true` - Enables R2R compilation
- Requires runtime identifier when publishing (`-r win-x64`)
- Generates R2R images alongside IL code

---

### AotDemo.csproj (Native AOT)
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <PublishAot>true</PublishAot>
    <InvariantGlobalization>true</InvariantGlobalization>
  </PropertyGroup>
</Project>
```

**Key Points:**
- `<PublishAot>true</PublishAot>` - Enables Native AOT
- `<InvariantGlobalization>true</InvariantGlobalization>` - Reduces size, removes culture-specific data
- Produces fully native binary

---

## Code Differences

### JSON Serialization: JIT & R2R (Identical Code)

```csharp
// Standard System.Text.Json usage
static (long, long, long) PerformSerializationTest(List<Person> testData, int iterations)
{
    // Serialization
    for (int i = 0; i < iterations; i++)
    {
        // Uses reflection at runtime - no problem for JIT/R2R
        lastJson = JsonSerializer.Serialize(testData);
    }

    // Deserialization
    for (int i = 0; i < iterations; i++)
    {
        // Uses reflection at runtime - no problem for JIT/R2R
        lastResult = JsonSerializer.Deserialize<List<Person>>(lastJson!);
    }
}
```

**Behavior:**
- **JIT**: Compiles serialization code on first use (slower first time)
- **R2R**: Uses pre-compiled code (faster first time)
- Both can use reflection freely

---

### JSON Serialization: AOT (Requires Source Generators)

```csharp
// 1. Define JsonSerializerContext with source generator attributes
[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(List<Person>))]
[JsonSerializable(typeof(Person))]
[JsonSerializable(typeof(Address))]
[JsonSerializable(typeof(List<string>))]
internal partial class AotJsonContext : JsonSerializerContext
{
}

// 2. Use the generated properties in serialization
static (long, long, long) PerformSerializationTest(List<Person> testData, int iterations)
{
    // Serialization with AOT-compatible source-generated context
    for (int i = 0; i < iterations; i++)
    {
        // Use the generated property: AotJsonContext.Default.ListPerson
        lastJson = JsonSerializer.Serialize(testData, AotJsonContext.Default.ListPerson);
    }

    // Deserialization with AOT-compatible source-generated context
    for (int i = 0; i < iterations; i++)
    {
        lastResult = JsonSerializer.Deserialize(lastJson!, AotJsonContext.Default.ListPerson);
    }
}
```

**Key Differences:**
- Must declare all types upfront with `[JsonSerializable]` attributes
- Use `[JsonSourceGenerationOptions]` to configure serialization
- Source generator creates type-specific properties (e.g., `ListPerson`)
- No runtime reflection needed
- Enables AOT compilation to succeed

---

## Feature Support Comparison

### Reflection Support

#### JIT & R2R
```csharp
// ? Full reflection support
var type = Type.GetType("MyNamespace.MyClass");
var instance = Activator.CreateInstance(type);
var method = type.GetMethod("MyMethod");
method.Invoke(instance, null);

// ? Dynamic code generation
var assembly = AssemblyBuilder.DefineDynamicAssembly(...);
var type = moduleBuilder.DefineType("DynamicType");

// ? Late binding
dynamic obj = GetDynamicObject();
obj.DoSomething();
```

#### AOT
```csharp
// ? Limited reflection - types must be known at compile time
// ? No Reflection.Emit
// ? No dynamic keyword (limited support)

// ? Source generators for known types
[JsonSerializable(typeof(MyClass))]
partial class MyContext : JsonSerializerContext { }

// ? Direct type access
var instance = new MyClass();
instance.DoSomething();
```

---

## Performance Characteristics

### Startup Time Code Impact

#### JIT
```csharp
// First call - includes JIT compilation time
var sw = Stopwatch.StartNew();
var result = JsonSerializer.Serialize(data); // JIT compiles here
sw.Stop(); // Slower - includes compilation

// Second call - already compiled
sw.Restart();
var result2 = JsonSerializer.Serialize(data); // Uses compiled code
sw.Stop(); // Faster - no compilation
```

#### R2R
```csharp
// First call - uses pre-compiled code
var sw = Stopwatch.StartNew();
var result = JsonSerializer.Serialize(data); // Pre-compiled
sw.Stop(); // Fast - minimal compilation

// Second call - similar performance
sw.Restart();
var result2 = JsonSerializer.Serialize(data); // Still pre-compiled
sw.Stop(); // Similar speed
```

#### AOT
```csharp
// First call - fully native
var sw = Stopwatch.StartNew();
var result = JsonSerializer.Serialize(data, options); // Native code
sw.Stop(); // Fastest - no compilation

// Second call - identical performance
sw.Restart();
var result2 = JsonSerializer.Serialize(data, options); // Still native
sw.Stop(); // Identical speed
```

---

## When to Use Each Approach

### Use JIT When:
```csharp
// Need maximum flexibility
Type dynamicType = Type.GetType(userInput);
var instance = Activator.CreateInstance(dynamicType);

// Need Reflection.Emit
var method = new DynamicMethod("Dynamic", typeof(int), new[] { typeof(int) });
var il = method.GetILGenerator();
il.Emit(OpCodes.Ldarg_0);
il.Emit(OpCodes.Ret);

// Development and debugging
// Cross-platform without recompilation
```

### Use R2R When:
```csharp
// Need better startup than JIT but keep flexibility
// Large applications with predictable code paths
// Want balance between performance and deployment size

// Same code as JIT, just different build settings
dotnet publish -c Release -r win-x64
```

### Use AOT When:
```csharp
// Need fastest startup (microservices, serverless)
// All types known at compile time
[JsonSerializable(typeof(Request))]
[JsonSerializable(typeof(Response))]
partial class ApiContext : JsonSerializerContext { }

// Minimal deployment footprint
// Predictable performance requirements
```

---

## Build Commands Comparison

```bash
# JIT - Simple build
dotnet publish -c Release
# Output: Small, cross-platform, requires .NET runtime

# R2R - Platform-specific pre-compilation
dotnet publish -c Release -r win-x64
# Output: Larger, optimized for Windows x64, requires .NET runtime

# AOT - Full native compilation
dotnet publish -c Release -r win-x64
# Output: Native executable, self-contained, no runtime needed
```

---

## Summary

| Aspect | JIT | R2R | AOT |
|--------|-----|-----|-----|
| **Code Changes** | None | None | Source generators required |
| **Project File** | Standard | `<PublishReadyToRun>true</PublishReadyToRun>` | `<PublishAot>true</PublishAot>` |
| **Reflection** | Full | Full | Limited |
| **Startup** | Slowest | Medium | Fastest |
| **Build Time** | Fast | Medium | Slow |
| **Deployment** | Smallest | Medium | Self-contained |
| **Flexibility** | Highest | High | Lower |

Choose based on your specific requirements for performance, deployment size, and feature needs.
