using System.Diagnostics;

namespace Zad2
{
    internal class Zad2
    {
        const int WATKI = 8;
        const int ILE = 1000000;

        static int licznik = 0;
        static object blokada = new object();

        // wersja 1: bez synchronizacji
        static void BezNiczego()
        {
            for (int i = 0; i < ILE; i++)
                licznik++;
        }

        // wersja 2: lock
        static void ZLock()
        {
            for (int i = 0; i < ILE; i++)
            {
                lock (blokada)
                {
                    licznik++;
                }
            }
        }

        // wersja 3: Interlocked
        static void ZInterlocked()
        {
            for (int i = 0; i < ILE; i++)
                Interlocked.Increment(ref licznik);
        }

        // uruchamia 8 watkow z dana metoda, zwraca czas w ms
        static long Uruchom(ThreadStart metoda)
        {
            licznik = 0;
            Thread[] watki = new Thread[WATKI];
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < WATKI; i++)
            {
                watki[i] = new Thread(metoda);
                watki[i].Start();
            }
            for (int i = 0; i < WATKI; i++)
                watki[i].Join();
            sw.Stop();
            return sw.ElapsedMilliseconds;
        }

        static void Test(string nazwa, ThreadStart metoda)
        {
            long sumaCzas = 0;
            long sumaWynik = 0;
            for (int p = 1; p <= 5; p++)
            {
                long czas = Uruchom(metoda);
                Console.WriteLine(nazwa + " proba " + p + ": wynik = " + licznik + ", czas = " + czas + " ms");
                sumaCzas += czas;
                sumaWynik += licznik;
            }
            Console.WriteLine(nazwa + " SREDNIO: wynik = " + sumaWynik / 5 + ", czas = " + sumaCzas / 5.0 + " ms");
            Console.WriteLine();
        }

        static void Main(string[] args)
        {
            Console.WriteLine("Oczekiwany wynik: " + WATKI * ILE);
            Test("bez synchronizacji", BezNiczego);
            Test("lock", ZLock);
            Test("Interlocked", ZInterlocked);
        }
    }
}
