using System.Diagnostics;

namespace Zad5
{
    internal class Zad5
    {
        const int WATKI = 16;

        static string wersja = "A";       // A, A_bez_volatile, B, C, C_if
        static volatile bool pauza = false;
        static bool pauzaZwykla = false;  // to samo, ale BEZ volatile (dla eksperymentu)
        static volatile bool koniec = false;
        static object zamek = new object();

        static Stopwatch odWznowienia = new Stopwatch();
        static double[] opoznienie = new double[WATKI];

        static void Czekaj(int nr)
        {
            bool czekal = false;
            if (wersja == "A")
            {
                while (pauza) { czekal = true; }                 // aktywne czekanie
            }
            else if (wersja == "A_bez_volatile")
            {
                czekal = pauzaZwykla;
                while (pauzaZwykla) { }                          // aktywne czekanie bez volatile - pusta petla
            }
            else if (wersja == "B")
            {
                while (pauza) { czekal = true; Thread.Sleep(1); } // usypianie na 1 ms
            }
            else if (wersja == "C")
            {
                lock (zamek)
                {
                    while (pauza) { czekal = true; Monitor.Wait(zamek); }
                }
            }
            else if (wersja == "C_if")
            {
                lock (zamek)
                {
                    if (pauza) { czekal = true; Monitor.Wait(zamek); }
                }
            }
            if (czekal)
                opoznienie[nr] = odWznowienia.Elapsed.TotalMilliseconds;
        }

        static void Pracownik(object? o)
        {
            int nr = (int)o!;
            long praca = 0;
            while (!koniec)
            {
                Czekaj(nr);
                praca++;  // "praca"
            }
        }

        static void UstawPauze(bool wartosc)
        {
            if (wersja == "C" || wersja == "C_if")
            {
                lock (zamek)
                {
                    pauza = wartosc;
                    if (!wartosc) Monitor.PulseAll(zamek);  // budzimy wszystkich
                }
            }
            else
            {
                pauza = wartosc;
                pauzaZwykla = wartosc;
            }
        }

        static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                wersja = args[0];
            }
            else
            {
                Console.Write("Wersja: (A / A_bez_volatile / B / C / C_if): ");
                wersja = Console.ReadLine()!;
            }
            Console.WriteLine("Zadanie 5, wersja: " + wersja);

            Thread[] watki = new Thread[WATKI];
            for (int i = 0; i < WATKI; i++)
            {
                opoznienie[i] = -1;
                watki[i] = new Thread(Pracownik);
                watki[i].IsBackground = true;
                watki[i].Start(i);
            }

            Thread.Sleep(500);   // chwila pracy
            UstawPauze(true);
            Thread.Sleep(200);   // wszyscy zdazyli wejsc w pauze

            Process proc = Process.GetCurrentProcess();
            TimeSpan cpuPrzed = proc.TotalProcessorTime;
            Thread.Sleep(5000);  // 5 s pauzy
            proc.Refresh();
            TimeSpan cpuPo = proc.TotalProcessorTime;
            Console.WriteLine("CPU zuzyte w czasie 5 s pauzy: " + (cpuPo - cpuPrzed).TotalMilliseconds + " ms");

            odWznowienia.Start();
            UstawPauze(false);
            Thread.Sleep(1000);  // dajemy czas na reakcje

            double max = 0;
            int zauwazylo = 0;
            for (int i = 0; i < WATKI; i++)
            {
                if (opoznienie[i] >= 0)
                {
                    zauwazylo++;
                    if (opoznienie[i] > max) max = opoznienie[i];
                }
            }
            Console.WriteLine("Watkow, ktore zauwazyly wznowienie: " + zauwazylo + " / " + WATKI);
            Console.WriteLine("Najwieksze opoznienie reakcji: " + max.ToString("0.000") + " ms");

            koniec = true;
        }
    }
}
