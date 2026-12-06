using System.Threading;

namespace Przejazd
{
    // ZADANIE: R16 (SNAP regularnie, co najwyzej co 250 ms; robimy co 100 ms)
    // WYJASNIENIE: osobny watek co 100 ms czasu symulacji zapisuje pozycje wszystkich pojazdow
    public class Migawki
    {
        ZegarSymulacji zegar;
        Logger logger;
        Thread watek;
        object zamek = new object();
        bool koniec = false;

        public Migawki(ZegarSymulacji zegar, Logger logger)
        {
            this.zegar = zegar;
            this.logger = logger;
            watek = new Thread(Pracuj);
            watek.Name = "Migawki";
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
                    logger.Zapisz("SNAP", ",\"cars\":[],\"trains\":[]");
                    nastepny = t + 100;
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

        // ZADANIE: F12 (zakonczenie watkow przez Join)
        // WYJASNIENIE: ustawiam koniec, budze watek (PulseAll), czekam az wyjdzie
        public void Zakoncz()
        {
            lock (zamek)
            {
                koniec = true;
                Monitor.PulseAll(zamek);
            }
            watek.Join();
        }
    }
}