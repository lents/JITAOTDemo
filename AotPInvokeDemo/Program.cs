using System;
using System.Runtime.InteropServices;

namespace AotPInvokeDemo
{
    internal partial class Program
    {
        // 1. Define the structure that the P/Invoke call will fill.
        // The layout must match the unmanaged structure.
        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEMTIME
        {
            public ushort wYear;
            public ushort wMonth;
            public ushort wDayOfWeek;
            public ushort wDay;
            public ushort wHour;
            public ushort wMinute;
            public ushort wSecond;
            public ushort wMilliseconds;
        }

        // 2. Use DllImport to import the unmanaged function from kernel32.dll.
        // This is the core of P/Invoke.
        [LibraryImport("kernel32.dll")]
        private static partial void GetSystemTime(out SYSTEMTIME lpSystemTime);

        [LibraryImport("kernel32.dll")]
        private static partial ulong GetTickCount64();

        static void Main(string[] args)
        {
            Console.WriteLine("╔══════════════════════════════════════════════════╗");
            Console.WriteLine("║   Native AOT P/Invoke (DllImport) Demo          ║");
            Console.WriteLine("╚══════════════════════════════════════════════════╝");
            Console.WriteLine();
            Console.WriteLine("✅ Yes, P/Invoke with DllImport/LibraryImport works perfectly with Native AOT!");
            Console.WriteLine("   AOT is designed for interoperability with native code.");
            Console.WriteLine();

            // --- Demo 1: Calling GetSystemTime ---
            Console.WriteLine("1. Calling 'GetSystemTime' from kernel32.dll...");
            
            // Call the imported function.
            GetSystemTime(out SYSTEMTIME systemTime);

            // Display the results.
            Console.WriteLine($"   Year: {systemTime.wYear}");
            Console.WriteLine($"   Month: {systemTime.wMonth}");
            Console.WriteLine($"   Day: {systemTime.wDay}");
            Console.WriteLine($"   Time: {systemTime.wHour:D2}:{systemTime.wMinute:D2}:{systemTime.wSecond:D2}");
            Console.WriteLine();

            // --- Demo 2: Calling GetTickCount64 ---
            Console.WriteLine("2. Calling 'GetTickCount64' from kernel32.dll...");

            // Call the imported function.
            ulong ticks = GetTickCount64();
            TimeSpan uptime = TimeSpan.FromMilliseconds(ticks);

            // Display the results.
            Console.WriteLine($"   System Uptime: {uptime.Days} days, {uptime.Hours} hours, {uptime.Minutes} minutes");
            Console.WriteLine();

            Console.WriteLine("🎉 P/Invoke calls successful in an AOT-compiled application!");
            Console.WriteLine();
            Console.WriteLine("🔧 To build and run this demo:");
            Console.WriteLine("   dotnet publish -c Release -r win-x64");
            Console.WriteLine(@"   .\bin\Release\net9.0\win-x64\publish\AotPInvokeDemo.exe");
            Console.ReadKey();
        }
    }
}
