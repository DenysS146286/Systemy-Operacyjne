using System.Threading;

namespace Przejazd
{
    // ZADANIE: R16 (SNAP regularnie, co najwyzej co 250 ms; robimy co 50 ms - zapas, gdy watek sie spozni)
    // WYJASNIENIE: osobny watek co 50 ms czasu symulacji zapisuje pozycje wszystkich pojazdow
    public class Migawki
    {
        ZegarSymulacji zegar;
        Logger logger;
        Dyspozytor dyspozytor;
        volatile Generator? generator;   // volatile: ustawiany z watku UI, czytany z watku migawek
        Thread watek;
        object zamek = new object();
        bool koniec = false;

        public Migawki(ZegarSymulacji zegar, Logger logger, Dyspozytor dyspozytor)
        {
            this.dyspozytor = dyspozytor;
            this.zegar = zegar;
            this.logger = logger;
            watek = new Thread(Pracuj);
            watek.Name = "Migawki";
            // WYJASNIENIE: wyzszy priorytet - system budzi ten watek szybciej niz pozostale (R16 przy x20)
            watek.Priority = ThreadPriority.Highest;
            logger.UstawMigawki(PolaSnap);   // logger dopisze migawke sam, gdy ten watek sie spozni
            watek.Start();
        }

        // ZADANIE: R16, T4 (regularnie, ale bez aktywnego czekania)
        // WYJASNIENIE: gdy przyszla pora - zapisuje SNAP; potem spi przez Monitor.Wait z limitem czasu.
        // Spie najwyzej 20 ms prawdziwego czasu i dziele przez mnoznik,
        // bo przy x20 100 ms symulacji to tylko 5 ms prawdziwego czasu
        void Pracuj()
        {
            long nastepny = 0;
            while (true)
            {
                long t = zegar.Teraz;
                if (t >= nastepny)
                {
                    long ostatnia = logger.ZapiszMigawke(PolaSnap);
                    nastepny = ostatnia + 50;
                }

                int ms = (int)((nastepny - t) / zegar.Mnoznik);
                if (ms < 1) ms = 1;
                if (ms > 20) ms = 20;

                lock (zamek)
                {
                    if (koniec) return;
                    Monitor.Wait(zamek, ms);
                }
            }
        }

        // WYJASNIENIE: generator powstaje po migawkach, wiec podaje go pozniej
        public void UstawGenerator(Generator g)
        {
            generator = g;
        }

        // ZADANIE: T8, R11 (spojna migawka pociagow dla czasu t)
        // WYJASNIENIE: pod Zamek dyspozytora czytam liste pociagow; pozycja kazdego to wzor z czasu t,
        //              wiec wszystkie sa dokladnie z tej samej chwili. s = przod pociagu na torze
        string PolaSnap(long t)
        {
            var pociagi = new List<string>();
            lock (dyspozytor.Zamek)
            {
                foreach (Pociag p in dyspozytor.Pociagi)
                    pociagi.Add("[\"" + p.Id + "\",\"" + p.Tor.Nazwa + "\"," + Pociag.L(p.Przod(t)) + "]");
            }
            // ZADANIE: T8, R01, R02 (samochody: kazdy pas czytam pod jego blokada, pozycje dla tego samego t)
            var auta = new List<string>();
            if (generator != null)
            {
                foreach (Pas pas in generator.Pasy.Values)
                {
                    lock (pas.Zamek)
                    {
                        foreach (Samochod s in pas.Auta)
                            auta.Add("[\"" + s.Id + "\",\"" + s.Kierunek + "\"," + Pociag.L(s.Pozycja(t)) + "]");
                    }
                }
            }
            return ",\"cars\":[" + string.Join(",", auta) + "],\"trains\":[" + string.Join(",", pociagi) + "]";
        }

        // ZADANIE: F12 (zakonczenie watkow przez Join)
        // WYJASNIENIE: ustawiam koniec, budze watek (PulseAll), czekam az wyjdzie
        public void Zakoncz()
        {
            lock (zamek)
            {
                koniec = true;
                logger.UstawMigawki(null);
                Monitor.PulseAll(zamek);
            }
            watek.Join();
        }
    }
}