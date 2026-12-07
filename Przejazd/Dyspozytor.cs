using System.Threading;

namespace Przejazd
{
    // ZADANIE: F4, F6, F7, T1 (watek dyspozytora pociagow)
    // WYJASNIENIE: dyspozytor tworzy pociagi w losowych odstepach i decyduje, kiedy wolno im wjechac.
    //              Pociag nie moze zwolnic na mapie, wiec wszystko trzeba sprawdzic PRZED wjazdem
    public class Dyspozytor
    {
        public object Zamek = new object();          // chroni liste Pociagi i flage koniec
        public List<Pociag> Pociagi = new List<Pociag>();

        ZegarSymulacji zegar;
        Logger logger;
        Dictionary<string, Sciezka> sciezki;
        Random rnd;
        Thread watek;
        bool koniec = false;          // zamkniecie okna: wszystko konczy sie od razu
        bool stopNowych = false;      // koniec symulacji: nie tworzymy nowych, czekamy az zjada
        int licznik = 0;
        List<Pociag> wszystkie = new List<Pociag>();
        const long ZAPAS_D = 1000;                   // ms odstepu miedzy pociagami w D

        public Dyspozytor(ZegarSymulacji zegar, Logger logger, Dictionary<string, Sciezka> sciezki, int ziarno)
        {
            this.zegar = zegar; this.logger = logger; this.sciezki = sciezki;
            rnd = new Random(ziarno);
            watek = new Thread(Pracuj);
            watek.Name = "Dyspozytor";
            watek.Start();
        }

        public bool Koniec
        {
            get { lock (Zamek) { return koniec; } }
        }

        void Pracuj()
        {
            while (true)
            {
                // ZADANIE: F4 (pociagi w losowych odstepach, na obu liniach, z obu koncow)
                // WYJASNIENIE: losuje przerwe, linie, kierunek, predkosc 250-450 i dlugosc 600-900
                if (!CzekajDo(zegar.Teraz + rnd.Next(3000, 10001))) return;
                string linia = rnd.Next(2) == 0 ? "LH" : "LV";
                int kierunek = rnd.Next(2) == 0 ? 1 : -1;
                double v = rnd.Next(250, 451);
                double dlugosc = rnd.Next(600, 901);
                licznik++;
                var p = new Pociag("T" + licznik, sciezki[linia], kierunek, v, dlugosc, zegar, logger, this);

                // ZADANIE: F4, F6, F7 (pociag czeka tylko przed semaforem, poza mapa)
                // WYJASNIENIE: czekam, az linia bedzie wolna (F7) i przejazd przez D nie zderzy sie
                //              z pociagiem na drugiej linii (F6). Monitor.Wait - bez aktywnego czekania (T4)
                lock (Zamek)
                {
                    while (true)
                    {
                        if (koniec || stopNowych) return;
                        long t = zegar.Teraz;
                        if (!LiniaZajeta(linia) && !KolizjaWD(p, t))
                        {
                            p.Ustaw(t);
                            Pociagi.Add(p);
                            wszystkie.Add(p);
                            break;
                        }
                        Monitor.Wait(Zamek, 20);
                    }
                }

                // WYJASNIENIE: logger wolam juz POZA Zamek (hierarchia blokad: logger -> Zamek, nigdy odwrotnie)
                logger.Zapisz("TRAIN_SPAWN", ",\"id\":\"" + p.Id + "\",\"line\":\"" + linia + "\",\"dir\":\"" + p.Kier +
                              "\",\"v\":" + Pociag.L(v) + ",\"len\":" + Pociag.L(dlugosc));
                p.Uruchom();
            }
        }

        // ZADANIE: F7, R10 (linia jednotorowa)
        // WYJASNIENIE: najprosciej - na jednej linii jest najwyzej jeden pociag, wiec nigdy nie ma
        //              przeciwnych kierunkow ani nachodzenia na siebie
        bool LiniaZajeta(string linia)
        {
            foreach (Pociag p in Pociagi)
                if (p.Tor.Nazwa == linia) return true;
            return false;
        }

        // ZADANIE: F6, R09 (w D najwyzej jeden pociag)
        // WYJASNIENIE: predkosc jest stala, wiec od razu wiem, kiedy pociag bedzie w D.
        //              Jesli jego okno czasu w D nachodzi na okno pociagu z drugiej linii - czeka
        bool KolizjaWD(Pociag nowy, long t)
        {
            var (od1, do1) = OknoD(nowy.Tor, nowy.Kierunek, nowy.V, nowy.Dlugosc, t);
            foreach (Pociag p in Pociagi)
            {
                if (p.Tor.Nazwa == nowy.Tor.Nazwa) continue;
                var (od2, do2) = OknoD(p.Tor, p.Kierunek, p.V, p.Dlugosc, p.T0);
                if (od1 < do2 + ZAPAS_D && od2 < do1 + ZAPAS_D) return true;
            }
            return false;
        }

        // WYJASNIENIE: od kiedy do kiedy pociag wpuszczony w chwili t0 zajmuje D
        //              (od wjazdu przodu do wyjazdu tylu), czas = droga / predkosc
        (long od, long doo) OknoD(Sciezka tor, int kierunek, double v, double dlugosc, long t0)
        {
            double a = tor.Strefy["D"][0], b = tor.Strefy["D"][1];
            double start = kierunek > 0 ? tor.Semafor["+"] : tor.Semafor["-"];
            double doWjazdu = kierunek > 0 ? a - start : start - b;
            double przejazd = (b - a) + dlugosc;
            long od = t0 + (long)(doWjazdu / v * 1000);
            long doo = od + (long)(przejazd / v * 1000) + 1;
            return (od, doo);
        }

        bool CzekajDo(long czas)
        {
            lock (Zamek)
            {
                while (!koniec && !stopNowych && zegar.Teraz < czas)
                    Monitor.Wait(Zamek, 20);
                return !koniec && !stopNowych;
            }
        }

        // WYJASNIENIE: pociag zjechal z mapy - usuwam go z listy i budze dyspozytora (moze ktos czeka)
        public void PociagWyjechal(Pociag p)
        {
            lock (Zamek)
            {
                Pociagi.Remove(p);
                Monitor.PulseAll(Zamek);
            }
        }

        // ZADANIE: F12 (po limicie: nie tworzymy nowych pociagow, czekamy az zjada z mapy, Join)
        public void ZakonczLagodnie()
        {
            lock (Zamek)
            {
                stopNowych = true;
                Monitor.PulseAll(Zamek);
            }
            watek.Join();
            lock (Zamek)
            {
                while (!koniec && Pociagi.Count > 0)
                    Monitor.Wait(Zamek);
            }
            CzekajNaWszystkie();
        }

        // ZADANIE: F12 (zamkniecie okna: koniec od razu, wszystkie watki przez Join)
        public void Zakoncz()
        {
            lock (Zamek)
            {
                koniec = true;
                Monitor.PulseAll(Zamek);
            }
            watek.Join();
            CzekajNaWszystkie();
        }

        void CzekajNaWszystkie()
        {
            List<Pociag> kopia;
            lock (Zamek) { kopia = new List<Pociag>(wszystkie); }
            foreach (Pociag p in kopia) p.Czekaj();
        }
    }
}
