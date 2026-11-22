using System.Diagnostics;

namespace Zad6
{
    public sealed class ZegarSymulacji
    {
        object zamek = new object();
        Stopwatch prawdziwy = Stopwatch.StartNew();
        double zebrane = 0;     // czas symulacji zebrany do ostatniej zmiany
        double odKiedy = 0;     // prawdziwy czas ostatniej zmiany
        double mnoznik = 1;
        bool pauza = false;

        // dolicza czas od ostatniej zmiany do "zebrane" i zaczyna liczyc od nowa
        void Zbierz()
        {
            double teraz = prawdziwy.Elapsed.TotalMilliseconds;
            if (!pauza)
                zebrane += (teraz - odKiedy) * mnoznik;
            odKiedy = teraz;
        }

        public long Teraz
        {
            get
            {
                lock (zamek)
                {
                    double t = zebrane;
                    if (!pauza)
                        t += (prawdziwy.Elapsed.TotalMilliseconds - odKiedy) * mnoznik;
                    return (long)t;
                }
            }
        }

        public double Mnoznik
        {
            get { lock (zamek) { return mnoznik; } }
            set
            {
                if (value < 1) value = 1;
                if (value > 20) value = 20;
                lock (zamek)
                {
                    Zbierz();          // stary czas liczony starym mnoznikiem
                    mnoznik = value;   // od teraz nowy mnoznik
                }
            }
        }

        public void Pauza()
        {
            lock (zamek) { Zbierz(); pauza = true; }
        }

        public void Wznow()
        {
            lock (zamek) { Zbierz(); pauza = false; }
        }
    }

    internal class Zad6
    {
        static ZegarSymulacji zegar = new ZegarSymulacji();
        static volatile bool koniec = false;
        static int naruszenia = 0;

        static void Czytelnik()
        {
            long poprzedni = 0;
            while (!koniec)
            {
                long t = zegar.Teraz;
                if (t < poprzedni)
                    Interlocked.Increment(ref naruszenia);  // czas cofnal sie!
                poprzedni = t;
            }
        }

        static void Main(string[] args)
        {
            Thread[] watki = new Thread[8];
            for (int i = 0; i < 8; i++)
            {
                watki[i] = new Thread(Czytelnik);
                watki[i].Start();
            }

            Random rnd = new Random();
            Stopwatch sw = Stopwatch.StartNew();
            bool wPauzie = false;
            while (sw.ElapsedMilliseconds < 10000)
            {
                Thread.Sleep(300);
                zegar.Mnoznik = rnd.Next(1, 21);
                if (rnd.Next(4) == 0)  // co jakis czas pauza / wznowienie
                {
                    if (wPauzie) zegar.Wznow(); else zegar.Pauza();
                    wPauzie = !wPauzie;
                }
            }
            koniec = true;
            for (int i = 0; i < 8; i++) watki[i].Join();

            Console.WriteLine("Czas symulacji na koniec: " + zegar.Teraz + " ms");
            Console.WriteLine("Naruszenia monotonicznosci: " + naruszenia);
        }
    }
}
