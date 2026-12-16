using System.Threading;

namespace Przejazd
{
    // ZADANIE: F2, F12, T1 (watek generatora pojazdow i zakonczenie po 50 samochodach)
    // WYJASNIENIE: generator tworzy samochody na obu wjazdach w losowych odstepach, ale tylko gdy
    //              wjazd jest wolny. Liczbe aut na mapie ogranicza nasz Semafor. Po wyjezdzie
    //              CEL samochodow przestaje tworzyc nowe i czeka, az wszystkie zjada z mapy
    public class Generator
    {
        int MAKS_AUT;                        // ile aut naraz na mapie (R14 wymaga >= 10), z config.json
        int CEL;                             // po tylu wyjazdach koniec (R15), z config.json

        public Dictionary<string, Pas> Pasy = new Dictionary<string, Pas>();
        Dictionary<string, List<Bramka>> bramki = new Dictionary<string, List<Bramka>>();
        ISemafor miejsca;                    // sprawiedliwy (FIFO) albo niesprawiedliwy - z config.json
        ZdarzeniePauzy pauza;
        object zamek = new object();         // chroni liczniki i flage koniec
        bool koniec = false;
        int utworzone = 0, wyjechaly = 0, naMapie = 0;
        List<Samochod> wszystkie = new List<Samochod>();

        ZegarSymulacji zegar;
        Logger logger;
        Random rnd;
        Random rndAwarie;                    // osobne ziarno: awarie nie zmieniaja ciagu losowan aut (F11)
        Thread watek;
        Action poKoncu;                      // co zrobic, gdy wszystkie auta zjada (zakonczenie symulacji)

        public Generator(ZegarSymulacji zegar, Logger logger, Dictionary<string, Sciezka> sciezki,
                         Konfiguracja konf, Dictionary<string, PrzejazdKolejowy> przejazdy,
                         Zwezenie zwezenie, ZdarzeniePauzy pauza, Action poKoncu)
        {
            this.zegar = zegar; this.logger = logger; this.poKoncu = poKoncu; this.pauza = pauza;
            MAKS_AUT = konf.maksAut; CEL = konf.cel;
            // ZADANIE: T2 (wybor semafora w konfiguracji)
            if (konf.semafor == "niesprawiedliwy") miejsca = new SemaforNiesprawiedliwy(MAKS_AUT);
            else miejsca = new Semafor(MAKS_AUT);
            rnd = new Random(konf.ziarno);
            rndAwarie = new Random(konf.ziarno + 1);
            foreach (string k in new[] { "A", "B" })
            {
                Pasy[k] = new Pas(sciezki[k]);
                // WYJASNIENIE: strefy na drodze tego pasa, posortowane po kolei (po linii zatrzymania)
                var lista = new List<Bramka>();
                foreach (var strefa in sciezki[k].Strefy)
                {
                    var b = new Bramka { Nazwa = strefa.Key, Stop = sciezki[k].Stop[strefa.Key], Koniec = strefa.Value[1] };
                    if (strefa.Key == "W") b.Zwezenie = zwezenie;
                    else b.Przejazd = przejazdy[strefa.Key];
                    lista.Add(b);
                }
                lista.Sort((x, y) => x.Stop.CompareTo(y.Stop));
                bramki[k] = lista;
            }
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

                // ZADANIE: F2, R14 (nowe auto tylko gdy obszar wjazdu jest wolny)
                // WYJASNIENIE: jesli wylosowany wjazd jest zajety (np. kolejka przed zamknietym V1 tuz przy
                //              wjezdzie A), probuje drugi wjazd. Czekam (Monitor.Wait z limitem) dopiero,
                //              gdy oba sa zajete - inaczej przy zamknietym przejezdzie aut na mapie robi sie
                //              za malo (R14)
                Pas inny = pas == Pasy["A"] ? Pasy["B"] : Pasy["A"];
                while (true)
                {
                    if (Koniec) return;
                    if (WjazdWolny(pas)) break;
                    if (WjazdWolny(inny)) { pas = inny; break; }
                    lock (zamek)
                    {
                        if (!koniec) Monitor.Wait(zamek, 50);
                    }
                }

                string id;
                lock (zamek) { utworzone++; naMapie++; id = "C" + utworzone; }
                var auto = new Samochod(id, pas, poziom, bramki[pas.Sciezka.Nazwa], zegar, logger, this, pauza);
                lock (zamek)
                {
                    if (awaryjneDoDodania > 0)
                    {
                        awaryjneDoDodania--;
                        auto.Awaryjne = true;
                        lock (rndAwarie)
                        {
                            // punkt awarii: gdzies w srodku drogi, czas 5-15 s
                            auto.PunktAwarii = rndAwarie.Next(1000, (int)pas.Sciezka.Dlugosc - 1000);
                            auto.CzasAwarii = rndAwarie.Next(5000, 15001);
                        }
                    }
                }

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
                    auto.Zapamietaj();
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

        int awaryjneDoDodania = 0;           // ile aut awaryjnych zamowiono przyciskiem

        // ZADANIE: F9 (prowadzacy wybiera myszka auto, ktore sie zepsuje)
        // WYJASNIENIE: szukam auta o tym id na obu pasach; pod blokada jego pasa oznaczam je jako szkodliwe.
        //              Samo auto w swoim watku zepsuje sie, gdy bedzie poza strefami (F3 dalej dziala)
        public void UczynSzkodliwym(string id)
        {
            long czas;
            lock (rndAwarie) { czas = rndAwarie.Next(5000, 15001); }
            foreach (Pas p in Pasy.Values)
            {
                lock (p.Zamek)
                {
                    foreach (Samochod s in p.Auta)
                    {
                        if (s.Id == id)
                        {
                            s.OznaczSzkodliwe(czas);
                            return;
                        }
                    }
                }
            }
        }

        // ZADANIE: F9 (przycisk "Auto awaryjne": nowe auto, ktore samo zepsuje sie na drodze)
        // WYJASNIENIE: tylko zapamietuje zamowienie; generator wpusci takie auto jako nastepne
        //              (dalej przez Semafor i tylko na wolny wjazd - zadna regula nie jest lamana)
        public void DodajAwaryjne()
        {
            lock (zamek)
            {
                awaryjneDoDodania++;
                Monitor.PulseAll(zamek);
            }
        }

        // ZADANIE: F9 (awaria: losowe auto poza strefami staje na 5-15 s)
        // WYJASNIENIE: wybieram losowe auto, ktore nie jest w zadnej strefie i nie stoi juz zepsute.
        //              Auta za nim po prostu stana w kolejce; na przejazd i tak nikt nie wjedzie
        //              bez miejsca za strefa (F3), wiec awaria nie zablokuje nikogo na torach
        public void Awaria()
        {
            Samochod? wybrany = null;
            long ile = 0;
            lock (rndAwarie)
            {
                var kandydaci = new List<(Pas, Samochod)>();
                foreach (Pas p in Pasy.Values)
                    lock (p.Zamek)
                        foreach (Samochod s in p.Auta)
                            if (s.BezpieczneNaAwarie() && s.AwariaDo == 0) kandydaci.Add((p, s));
                if (kandydaci.Count == 0) return;
                var (pas, auto) = kandydaci[rndAwarie.Next(kandydaci.Count)];
                ile = rndAwarie.Next(5000, 15001);
                lock (pas.Zamek)
                {
                    if (!auto.BezpieczneNaAwarie() || auto.AwariaDo != 0) return;
                    auto.AwariaDo = zegar.Teraz + ile;
                }
                wybrany = auto;
            }
            logger.Zapisz("BREAKDOWN", ",\"id\":\"" + wybrany.Id + "\"");
        }

        // WYJASNIENIE: wjazd wolny = ostatnie auto na pasie odjechalo co najmniej dlugosc + odstep od wjazdu
        bool WjazdWolny(Pas p)
        {
            lock (p.Zamek)
            {
                Samochod? ostatni = p.Ostatni();
                return ostatni == null || ostatni.S - ostatni.Dlugosc - Samochod.ODSTEP >= 0;
            }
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
