using System.Diagnostics;
using System.Text.Json;

namespace JsonSerializationR2R
{
    // Sample data models
    public class Person
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Email { get; set; }
        public int Age { get; set; }
        public Address? Address { get; set; }
        public List<string>? Hobbies { get; set; }
    }

    public class Address
    {
        public string? Street { get; set; }
        public string? City { get; set; }
        public string? Country { get; set; }
        public string? PostalCode { get; set; }
    }

    internal class Program
    {
        public static void Main(string[] args)
        {
            Console.WriteLine("╔══════════════════════════════════════════════════╗");
            Console.WriteLine("║  Ready-To-Run - JSON Serialization Demo         ║");
            Console.WriteLine("╚══════════════════════════════════════════════════╝");
            Console.WriteLine();

            var totalStopwatch = Stopwatch.StartNew();

            // Measure startup time
            var startupStopwatch = Stopwatch.StartNew();
            var testData = GenerateTestData(100);
            startupStopwatch.Stop();

            Console.WriteLine($"⏱️  Startup time: {startupStopwatch.ElapsedMilliseconds} ms");
            Console.WriteLine();

            // First run - should be faster than JIT due to pre-compilation
            Console.WriteLine("🔥 First run (R2R pre-compiled):");
            var firstRun = PerformSerializationTest(testData, iterations: 1000);
            Console.WriteLine($"   Serialization:   {firstRun.serializationTime} ms");
            Console.WriteLine($"   Deserialization: {firstRun.deserializationTime} ms");
            Console.WriteLine($"   Total:           {firstRun.totalTime} ms");
            Console.WriteLine();

            // Second run - for comparison
            Console.WriteLine("🚀 Second run:");
            var secondRun = PerformSerializationTest(testData, iterations: 1000);
            Console.WriteLine($"   Serialization:   {secondRun.serializationTime} ms");
            Console.WriteLine($"   Deserialization: {secondRun.deserializationTime} ms");
            Console.WriteLine($"   Total:           {secondRun.totalTime} ms");
            Console.WriteLine();

            // Performance difference (should be minimal with R2R)
            var difference = Math.Abs(firstRun.totalTime - secondRun.totalTime);
            Console.WriteLine($"📊 Difference between runs: {difference} ms");
            Console.WriteLine("   (R2R provides consistent performance from the start)");
            Console.WriteLine();

            totalStopwatch.Stop();
            Console.WriteLine($"✅ Total execution time: {totalStopwatch.ElapsedMilliseconds} ms");
            Console.WriteLine();
            Console.WriteLine("💡 Note: To see R2R benefits, publish with:");
            Console.WriteLine("   dotnet publish -c Release -r win-x64");
            Console.WriteLine();
            
            // Only pause if not running in automated mode
            if (args.Length == 0 || args[0] != "--no-pause")
            {
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
            }
        }

        static List<Person> GenerateTestData(int count)
        {
            var random = new Random(42); // Fixed seed for consistency
            var people = new List<Person>();

            for (int i = 0; i < count; i++)
            {
                people.Add(new Person
                {
                    Id = i,
                    Name = $"Person {i}",
                    Email = $"person{i}@example.com",
                    Age = random.Next(18, 80),
                    Address = new Address
                    {
                        Street = $"{random.Next(1, 999)} Main Street",
                        City = $"City {random.Next(1, 50)}",
                        Country = "Country",
                        PostalCode = $"{random.Next(10000, 99999)}"
                    },
                    Hobbies = new List<string>
                    {
                        "Reading", "Gaming", "Sports", "Music", "Travel"
                    }.Take(random.Next(1, 5)).ToList()
                });
            }

            return people;
        }

        static (long serializationTime, long deserializationTime, long totalTime) 
            PerformSerializationTest(List<Person> testData, int iterations)
        {
            var totalStopwatch = Stopwatch.StartNew();
            
            // Serialization test
            var serializationStopwatch = Stopwatch.StartNew();
            string? lastJson = null;
            for (int i = 0; i < iterations; i++)
            {
                lastJson = JsonSerializer.Serialize(testData);
            }
            serializationStopwatch.Stop();

            // Deserialization test
            var deserializationStopwatch = Stopwatch.StartNew();
            List<Person>? lastResult = null;
            for (int i = 0; i < iterations; i++)
            {
                lastResult = JsonSerializer.Deserialize<List<Person>>(lastJson!);
            }
            deserializationStopwatch.Stop();

            totalStopwatch.Stop();

            // Verify result
            if (lastResult?.Count != testData.Count)
            {
                Console.WriteLine("⚠️  Warning: Deserialization result count mismatch!");
            }

            return (
                serializationStopwatch.ElapsedMilliseconds,
                deserializationStopwatch.ElapsedMilliseconds,
                totalStopwatch.ElapsedMilliseconds
            );
        }
    }
}
