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

        public Dictionary<string, PrzejazdKolejowy> Przejazdy;
        public ZdarzeniePauzy Pauza;
        public int CzekaNaSemaforze = 0;             // do licznika w panelu (F10)

        public Dyspozytor(ZegarSymulacji zegar, Logger logger, Dictionary<string, Sciezka> sciezki, int ziarno,
                          Dictionary<string, PrzejazdKolejowy> przejazdy, ZdarzeniePauzy pauza)
        {
            this.zegar = zegar; this.logger = logger; this.sciezki = sciezki;
            Przejazdy = przejazdy; Pauza = pauza;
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

                // ZADANIE: F4, F7 (pociag czeka tylko przed semaforem, poza mapa; linia jednotorowa)
                // WYJASNIENIE: najpierw czekam, az linia bedzie wolna. Monitor.Wait - bez aktywnego czekania (T4)
                lock (Zamek)
                {
                    CzekaNaSemaforze = 1;
                    while (!koniec && !stopNowych && LiniaZajeta(linia))
                        Monitor.Wait(Zamek, 20);
                    // WYJASNIENIE: koniec symulacji - pociag nie wjedzie, wiec zeruje licznik w panelu
                    if (koniec || stopNowych) { CzekaNaSemaforze = 0; return; }
                }

                // ZADANIE: F3, F5, F6 (przewidywanie: kiedy wpuscic pociag)
                // WYJASNIENIE: pociag nie moze zwolnic, wiec planuje z gory chwile wjazdu tA tak, zeby:
                //   - przejazd zaczal ostrzegac (WARN) 7 s przed dojazdem pociagu i zdazyl sie zamknac,
                //     a auta juz wpuszczone na przejazd zdazyly zjechac (NajwczesniejszeOstrzezenie);
                //   - okno czasu w D nie nachodzilo na pociag z drugiej linii (PrzesuniecieD).
                //   Powtarzam, az oba warunki sa spelnione, potem rezerwuje przejazd i czekam do tA
                PrzejazdKolejowy przejazd = linia == "LH" ? Przejazdy["H1"] : Przejazdy["V1"];
                long doPrzejazdu = (long)(DoStrefy(p, przejazd.Nazwa) / v * 1000);
                long tA = zegar.Teraz + 100;
                long ostrzegaj;
                while (true)
                {
                    long chce = Math.Max(tA + doPrzejazdu - PrzejazdKolejowy.WYPRZEDZENIE, zegar.Teraz + 50);
                    ostrzegaj = przejazd.NajwczesniejszeOstrzezenie(chce);
                    tA = Math.Max(tA, ostrzegaj + PrzejazdKolejowy.WYPRZEDZENIE - doPrzejazdu);
                    long przesun;
                    lock (Zamek) { przesun = PrzesuniecieD(p, tA); }
                    if (przesun == 0) break;
                    tA += przesun;
                }
                przejazd.Rezerwuj(ostrzegaj);
                if (!CzekajDo(tA))
                {
                    przejazd.Anuluj();
                    lock (Zamek) { CzekaNaSemaforze = 0; }
                    return;
                }
                lock (Zamek)
                {
                    p.Ustaw(zegar.Teraz);
                    Pociagi.Add(p);
                    wszystkie.Add(p);
                    CzekaNaSemaforze = 0;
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
        //              Jesli jego okno czasu w D nachodzi na okno pociagu z drugiej linii,
        //              zwracam, o ile ms trzeba przesunac wjazd (0 = nie trzeba)
        long PrzesuniecieD(Pociag nowy, long t)
        {
            var (od1, do1) = OknoD(nowy.Tor, nowy.Kierunek, nowy.V, nowy.Dlugosc, t);
            long przesun = 0;
            foreach (Pociag p in Pociagi)
            {
                if (p.Tor.Nazwa == nowy.Tor.Nazwa) continue;
                var (od2, do2) = OknoD(p.Tor, p.Kierunek, p.V, p.Dlugosc, p.T0);
                if (od1 < do2 + ZAPAS_D && od2 < do1 + ZAPAS_D)
                    przesun = Math.Max(przesun, do2 + ZAPAS_D - od1 + 1);
            }
            return przesun;
        }

        // WYJASNIENIE: ile px od semafora do poczatku strefy (w kierunku jazdy)
        double DoStrefy(Pociag p, string strefa)
        {
            double a = p.Tor.Strefy[strefa][0], b = p.Tor.Strefy[strefa][1];
            double start = p.Kierunek > 0 ? p.Tor.Semafor["+"] : p.Tor.Semafor["-"];
            return p.Kierunek > 0 ? a - start : start - b;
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
