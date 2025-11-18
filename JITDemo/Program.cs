using System.Diagnostics;

namespace JITDemo
{
    internal class Program
    {
        public static void Main(string[] args)
        {
            Console.WriteLine("Приложение запускается...");
            Stopwatch sw = Stopwatch.StartNew();

            // Вызовем несколько методов, чтобы JIT-компилятору было что делать
           // CalculateFactorial(15);
           // ProcessString("hello_world_performance_test");
            PerformHeavyWork(5000000); // Тяжелая работа

            sw.Stop();
            Console.WriteLine($"Время работы до первого 'разогрева': {sw.ElapsedMilliseconds} мс");
            //Thread.Sleep(500); // Небольшая задержка

            sw.Restart();
            PerformHeavyWork(5000000); // Повторный вызов
            sw.Stop();
            Console.WriteLine($"Время работы после 'разогрева': {sw.ElapsedMilliseconds} мс");

            Console.WriteLine("Приложение завершено. Нажмите любую клавишу...");
            //Console.ReadKey();
        }

        static long CalculateFactorial(int n)
        {
            long result = 1;
            for (int i = 1; i <= n; i++) result *= i;
            return result;
        }

        static string ProcessString(string input)
        {
            // Имитация работы со строкой
            return new string(input.ToCharArray().Reverse().ToArray());
        }

        static void PerformHeavyWork(int iterations)
        {
            double sum = 0;
            for (int i = 0; i < iterations; i++)
            {
                sum += Math.Sqrt(i) * Math.Sin(i);
            }
            // Console.WriteLine($"Heavy work completed: {sum}");
        }
    }
}
