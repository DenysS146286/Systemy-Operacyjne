using System.Threading;

namespace Przejazd
{
    // ZADANIE: F2, F12, T1 (watek generatora pojazdow i zakonczenie po 50 samochodach)
    // WYJASNIENIE: generator tworzy samochody na obu wjazdach w losowych odstepach, ale tylko gdy
    //              wjazd jest wolny. Liczbe aut na mapie ogranicza nasz Semafor. Po wyjezdzie
    //              CEL samochodow przestaje tworzyc nowe i czeka, az wszystkie zjada z mapy
    public class Generator
    {
        public const int MAKS_AUT = 15;      // ile aut naraz na mapie (R14 wymaga >= 10)
        public const int CEL = 50;           // po tylu wyjazdach koniec (R15)

        public Dictionary<string, Pas> Pasy = new Dictionary<string, Pas>();
        Semafor miejsca = new Semafor(MAKS_AUT);
        object zamek = new object();         // chroni liczniki i flage koniec
        bool koniec = false;
        int utworzone = 0, wyjechaly = 0, naMapie = 0;
        List<Samochod> wszystkie = new List<Samochod>();

        ZegarSymulacji zegar;
        Logger logger;
        Random rnd;
        Thread watek;
        Action poKoncu;                      // co zrobic, gdy wszystkie auta zjada (zakonczenie symulacji)

        public Generator(ZegarSymulacji zegar, Logger logger, Dictionary<string, Sciezka> sciezki,
                         int ziarno, Action poKoncu)
        {
            this.zegar = zegar; this.logger = logger; this.poKoncu = poKoncu;
            rnd = new Random(ziarno);
            Pasy["A"] = new Pas(sciezki["A"]);
            Pasy["B"] = new Pas(sciezki["B"]);
            watek = new Thread(Pracuj);
            watek.Name = "Generator";
            watek.Start();
        }

        public bool Koniec
        {
            get { lock (zamek) { return koniec; } }
        }

        public int Wyjechalo
        {
            get { lock (zamek) { return wyjechaly; } }
        }

        public int NaMapie
        {
            get { lock (zamek) { return naMapie; } }
        }

        void Pracuj()
        {
            while (Wyjechalo < CEL)
            {
                // ZADANIE: T2 (wlasny semafor) - czekam na wolne miejsce na mapie
                if (!miejsca.Czekaj()) return;
                if (Wyjechalo >= CEL) { miejsca.Zwolnij(); break; }

                // ZADANIE: F2 (losowe odstepy, losowy wjazd i predkosc k = 1..5)
                if (!CzekajDo(zegar.Teraz + rnd.Next(200, 1201))) return;
                Pas pas = rnd.Next(2) == 0 ? Pasy["A"] : Pasy["B"];
                int poziom = rnd.Next(1, 6);

                // ZADANIE: F2 (nowe auto tylko gdy obszar wjazdu jest wolny)
                // WYJASNIENIE: ostatnie auto na pasie musi odjechac co najmniej dlugosc + odstep od wjazdu
                lock (pas.Zamek)
                {
                    while (true)
                    {
                        if (Koniec) return;
                        Samochod? ostatni = pas.Ostatni();
                        if (ostatni == null || ostatni.S - ostatni.Dlugosc - Samochod.ODSTEP >= 0) break;
                        Monitor.Wait(pas.Zamek);
                    }
                }

                string id;
                lock (zamek) { utworzone++; naMapie++; id = "C" + utworzone; }
                var auto = new Samochod(id, pas, poziom, zegar, logger, this);

                // WYJASNIENIE: najpierw log (bez zadnej blokady pasa - hierarchia: logger -> pas),
                //              potem dopisuje auto do pasa. Wjazd dalej wolny, bo tylko generator dodaje auta
                logger.Zapisz("CAR_SPAWN", ",\"id\":\"" + id + "\",\"dir\":\"" + pas.Sciezka.Nazwa +
                              "\",\"vmax\":" + poziom + ",\"len\":" + (int)auto.Dlugosc);
                lock (pas.Zamek)
                {
                    Samochod? ostatni = pas.Ostatni();
                    auto.S = 0;
                    auto.TS = zegar.Teraz;
                    auto.Granica = ostatni == null ? double.MaxValue : ostatni.S - ostatni.Dlugosc - Samochod.ODSTEP;
                    auto.S0 = auto.S; auto.TS0 = auto.TS; auto.G0 = auto.Granica;
                    pas.Auta.Add(auto);
                }
                lock (zamek) { wszystkie.Add(auto); }
                auto.Uruchom();
            }

            // ZADANIE: F12 (po osiagnieciu limitu: koniec generowania, czekamy az wszyscy zjada)
            logger.Zapisz("STOP_SPAWN", "");
            lock (zamek)
            {
                while (!koniec && naMapie > 0)
                    Monitor.Wait(zamek);
                if (koniec) return;
            }
            poKoncu();
        }

        // WYJASNIENIE: wola to samochod, ktory zjechal z mapy
        public void Wyjechal()
        {
            lock (zamek)
            {
                wyjechaly++;
                naMapie--;
                Monitor.PulseAll(zamek);
            }
            miejsca.Zwolnij();
        }

        bool CzekajDo(long czas)
        {
            lock (zamek)
            {
                while (!koniec && zegar.Teraz < czas)
                    Monitor.Wait(zamek, 20);
                return !koniec;
            }
        }

        // ZADANIE: F12 (zamkniecie okna w trakcie: wszystkie watki konczymy przez Join)
        // WYJASNIENIE: ustawiam koniec, budze wszystkich czekajacych (pasy, semafor), czekam na watki
        public void Zakoncz()
        {
            List<Samochod> kopia;
            lock (zamek)
            {
                koniec = true;
                Monitor.PulseAll(zamek);
                kopia = new List<Samochod>(wszystkie);
            }
            miejsca.Zamknij();
            foreach (Pas p in Pasy.Values)
                lock (p.Zamek) { Monitor.PulseAll(p.Zamek); }
            if (Thread.CurrentThread != watek) watek.Join();
            foreach (Samochod s in kopia) s.Czekaj();
        }
    }
}
