using System.Diagnostics;

namespace Zad1
{
    internal class Zad1
    {
        static object blokada = new object();

        static void Main(string[] args)
        {
            int n;
            if (args.Length > 0)
            {
                n = int.Parse(args[0]);
            }
            else
            {
                Console.WriteLine("Podaj N = ");
                n = int.Parse(Console.ReadLine()!);
            }

            // drugi argument "tlo" = watki tla i bez Join (eksperyment z zadania)
            bool tlo;
            if (args.Length > 1)
            {
                tlo = args[1] == "tlo";
            }
            else
            {
                Console.Write("Watki tla bez Join? (t/n): ");
                tlo = Console.ReadLine() == "t";
            }

            Thread[] watki = new Thread[n];
            Stopwatch stopWatch = new Stopwatch();
            stopWatch.Start();

            for (int i = 0; i < n; i++)
            {
                watki[i] = new Thread(Praca);
                watki[i].Name = "Auto-" + (i + 1);
                watki[i].IsBackground = tlo;
                watki[i].Start();
            }

            if (!tlo)
            {
                for (int i = 0; i < n; i++)
                {
                    watki[i].Join();
                }
            }
            stopWatch.Stop();
            Console.WriteLine("Main koniec, czas: " + stopWatch.ElapsedMilliseconds + "ms");
        }

        static void Praca()
        {
            Thread me = Thread.CurrentThread;
            Wypisz(me.Name + " id=" + me.ManagedThreadId + " start");
            for (int k = 1; k <= 5; k++)
            {
                Wypisz(me.Name + " id=" + me.ManagedThreadId + " krok " + k);
                Thread.Sleep(10);
            }
            Wypisz(me.Name + " id=" + me.ManagedThreadId + " KONIEC");
        }

        static void Wypisz(string tekst)
        {
            lock (blokada)
            {
                Console.WriteLine(tekst);
            }
        }
    }
}