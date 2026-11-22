using System.Diagnostics;

namespace Zad7
{
    internal class Zad7
    {
        const int SEGMENTY = 5;
        const int AUTA = 10;
        const int CZAS_TESTU = 3000;  // ms

        static object[] segment = new object[SEGMENTY];
        static string strategia = "kolejnosc";  // "kolejnosc" albo "tryenter"
        static volatile bool koniec = false;
        static int przejazdy = 0;
        static int wycofania = 0;

        // ktore segmenty zajmuje auto: od "start", "ile" kolejnych (po 4 wraca do 0)
        static int[] Trasa(int start, int ile)
        {
            int[] t = new int[ile];
            for (int i = 0; i < ile; i++)
                t[i] = (start + i) % SEGMENTY;
            return t;
        }

        // strategia 1: zawsze biore segmenty od najmniejszego numeru
        static void JedzKolejnosc(int[] trasa)
        {
            int[] posortowane = (int[])trasa.Clone();
            Array.Sort(posortowane);
            for (int i = 0; i < posortowane.Length; i++)
                Monitor.Enter(segment[posortowane[i]]);

            Thread.Sleep(10);  // przejazd

            for (int i = posortowane.Length - 1; i >= 0; i--)
                Monitor.Exit(segment[posortowane[i]]);
        }

        // strategia 2: biore po kolei, jak sie nie uda w 10 ms - oddaje wszystko i probuje od nowa
        static void JedzTryEnter(int[] trasa, Random rnd)
        {
            while (true)
            {
                int wziete = 0;
                while (wziete < trasa.Length && Monitor.TryEnter(segment[trasa[wziete]], 10))
                    wziete++;

                if (wziete == trasa.Length)
                    break;  // mam wszystkie

                for (int i = wziete - 1; i >= 0; i--)
                    Monitor.Exit(segment[trasa[i]]);
                Interlocked.Increment(ref wycofania);
                Thread.Sleep(rnd.Next(1, 10));  // losowa przerwa przeciw livelockowi
            }

            Thread.Sleep(10);  // przejazd

            for (int i = trasa.Length - 1; i >= 0; i--)
                Monitor.Exit(segment[trasa[i]]);
        }

        static void Samochod(object? o)
        {
            int nr = (int)o!;
            Random rnd = new Random(nr);
            while (!koniec)
            {
                int[] trasa = Trasa(rnd.Next(SEGMENTY), rnd.Next(1, 5));  // 1..4 segmenty
                if (strategia == "kolejnosc")
                    JedzKolejnosc(trasa);
                else
                    JedzTryEnter(trasa, rnd);
                Interlocked.Increment(ref przejazdy);
            }
        }

        static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                strategia = args[0];
            }
            else
            {
                Console.Write("Strategia (kolejnosc / tryenter): ");
                strategia = Console.ReadLine()!;
            }
            for (int i = 0; i < SEGMENTY; i++) segment[i] = new object();

            Thread[] auta = new Thread[AUTA];
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < AUTA; i++)
            {
                auta[i] = new Thread(Samochod);
                auta[i].Start(i);
            }
            Thread.Sleep(CZAS_TESTU);
            koniec = true;
            for (int i = 0; i < AUTA; i++) auta[i].Join();
            sw.Stop();

            Console.WriteLine("Strategia: " + strategia);
            Console.WriteLine("Przejazdy: " + przejazdy + " w " + sw.ElapsedMilliseconds + " ms");
            Console.WriteLine("Przepustowosc: " + (przejazdy * 1000.0 / sw.ElapsedMilliseconds).ToString("0.0") + " przejazdow/s");
            Console.WriteLine("Wycofania: " + wycofania);
        }
    }
}
