using System.Threading;

namespace Przejazd
{
    // WYJASNIENIE: jedna strefa na drodze auta (przejazd H1/V1 albo zwezenie W):
    //              gdzie linia zatrzymania, gdzie koniec strefy i kto pilnuje wjazdu
    public class Bramka
    {
        public string Nazwa = "";
        public double Stop, Koniec;
        public PrzejazdKolejowy? Przejazd;
        public Zwezenie? Zwezenie;
    }

    // ZADANIE: F2, T1 (kazdy samochod to osobny, nazwany watek)
    // WYJASNIENIE: samochod jedzie po swoim pasie z predkoscia vmax, ale nigdy nie podjedzie blizej
    //              niz 20 px do tylu poprzednika i nie minie linii zatrzymania bez zgody.
    //              Gdy nie moze jechac - spi w Monitor.Wait (T4)
    public class Samochod
    {
        public const double DLUGOSC = 150;     // px
        public const double ODSTEP = 20;       // minimalny odstep zderzak-zderzak (MIN_GAP)

        public string Id;
        public string Kierunek;                // "A" albo "B" (tez nazwa pasa)
        public int Poziom;                     // k = 1..5
        public double V;                       // vmax = 50 * k px/s
        public double Dlugosc = DLUGOSC;

        // stan ruchu - zmieniany i czytany tylko pod pas.Zamek
        public double S = 0;                   // pozycja przodu przy ostatniej aktualizacji
        public long TS;                        // czas tej aktualizacji
        public double Granica;                 // dalej nie wolno: tyl poprzednika / linia zatrzymania
        public double S0, G0;                  // poprzednia aktualizacja (dla migawki, patrz Pozycja)
        public long TS0;
        public long AwariaDo = 0;              // do kiedy stoi z powodu awarii (F9)
        public bool WStrefie => wStrefach.Count > 0;

        List<Bramka> bramki;                   // strefy na mojej drodze, po kolei
        int nastepna = 0;                      // pierwsza strefa, na ktora jeszcze nie mam zgody
        List<Bramka> wStrefach = new List<Bramka>();

        Pas pas;
        ZegarSymulacji zegar;
        Logger logger;
        Generator generator;
        ZdarzeniePauzy pauza;
        Thread? watek;

        public Samochod(string id, Pas pas, int poziom, List<Bramka> bramki, ZegarSymulacji zegar,
                        Logger logger, Generator generator, ZdarzeniePauzy pauza)
        {
            Id = id; this.pas = pas; Kierunek = pas.Sciezka.Nazwa;
            Poziom = poziom; V = 50.0 * poziom; this.bramki = bramki;
            this.zegar = zegar; this.logger = logger; this.generator = generator; this.pauza = pauza;
        }

        // ZADANIE: T8, R01, R02 (pozycja w migawce dla czasu t)
        // WYJASNIENIE: od ostatniej aktualizacji auto jechalo z V, ale nie dalej niz Granica.
        //              Gdy migawka ma czas t sprzed ostatniej aktualizacji, licze z poprzedniej.
        //              Wolac pod pas.Zamek
        public double Pozycja(long t)
        {
            if (t < TS)
                return Odcinek(S0, TS0, G0, t);
            return Odcinek(S, TS, Granica, t);
        }

        double Odcinek(double s0, long ts, double granica, long t)
        {
            if (t < ts) t = ts;
            double s = s0 + V * (t - ts) / 1000.0;
            if (s > granica) s = granica;
            return Math.Max(s0, s);
        }

        void Zapamietaj()
        {
            S0 = S; TS0 = TS; G0 = Granica;
        }

        public void Uruchom()
        {
            watek = new Thread(Jedz);
            watek.Name = Id;
            watek.Start();
        }

        // ZADANIE: F2, F3, F8, T4 (jazda, linie zatrzymania, strefy)
        // WYJASNIENIE: jeden krok:
        //   1) pod blokada pasa licze nowa pozycje (granica = tyl poprzednika albo linia zatrzymania),
        //      sprawdzam, z ktorych stref juz zjechalem i czy stoje przed nastepna;
        //   2) BEZ blokady pasa zglaszam wyjazd ze stref i pytam o wjazd do nastepnej
        //      (hierarchia blokad: nigdy pas -> przejazd/zwezenie, bo przejazd loguje, a log czyta pasy);
        //   3) krok ruchu Thread.Sleep(10).
        void Jedz()
        {
            bool wyjechal = false;
            while (true)
            {
                pauza.Czekaj();
                var zjechane = new List<Bramka>();
                Bramka? czekamNa = null;
                bool naprawiony = false;
                bool stoje = false;
                lock (pas.Zamek)
                {
                    if (generator.Koniec) break;
                    long t = zegar.Teraz;
                    Samochod? przed = pas.Poprzednik(this);
                    double granica = przed == null ? double.MaxValue : przed.S - przed.Dlugosc - ODSTEP;
                    if (nastepna < bramki.Count) granica = Math.Min(granica, bramki[nastepna].Stop);
                    Zapamietaj();
                    S = Odcinek(S, TS, Granica, t);
                    if (AwariaDo > 0)
                    {
                        if (t >= AwariaDo) { AwariaDo = 0; naprawiony = true; }
                        else granica = S;                // awaria: stoje w miejscu
                    }
                    Granica = Math.Max(granica, S);
                    TS = t;
                    Monitor.PulseAll(pas.Zamek);

                    foreach (Bramka b in wStrefach)
                        if (S - Dlugosc > b.Koniec) zjechane.Add(b);
                    foreach (Bramka b in zjechane) wStrefach.Remove(b);

                    if (S - Dlugosc > pas.Sciezka.Dlugosc)
                    {
                        pas.Auta.Remove(this);
                        Monitor.PulseAll(pas.Zamek);
                        wyjechal = true;
                    }
                    else if (nastepna < bramki.Count && S >= bramki[nastepna].Stop - 0.01)
                        czekamNa = bramki[nastepna];
                    else if (S >= Granica && AwariaDo == 0)
                        stoje = true;
                }

                foreach (Bramka b in zjechane) Wyjedz(b);
                if (naprawiony) logger.Zapisz("REPAIRED", ",\"id\":\"" + Id + "\"");
                if (wyjechal) break;

                if (czekamNa != null)
                {
                    if (!Wjedz(czekamNa)) break;
                    lock (pas.Zamek)
                    {
                        Zapamietaj();
                        TS = zegar.Teraz;          // czas czekania nie liczy sie do jazdy
                        nastepna++;
                        wStrefach.Add(czekamNa);
                    }
                    continue;
                }
                if (stoje)
                {
                    lock (pas.Zamek)
                    {
                        if (!generator.Koniec) Monitor.Wait(pas.Zamek);   // czekam, az poprzednik ruszy
                        Zapamietaj();
                        TS = zegar.Teraz;
                    }
                    continue;
                }
                Thread.Sleep(10);  // krok ruchu (T4: max 20 ms)
            }
            if (wyjechal)
            {
                logger.Zapisz("CAR_EXIT", ",\"id\":\"" + Id + "\"");
                generator.Wyjechal();
            }
        }

        // ZADANIE: F3 (nie wjezdzaj, jesli nie zjedziesz), F8 (zwezenie)
        // WYJASNIENIE: przejazd: najpierw czekam, az za strefa bedzie miejsce na cale auto
        //              (korek za przejazdem nie uwiezi mnie na torach), potem pytam sterownik.
        //              Zwezenie: czekam w kolejce zwezenia
        bool Wjedz(Bramka b)
        {
            while (true)
            {
                double s;
                // WYJASNIENIE: i przed przejazdem, i przed zwezeniem czekam, az za strefa bedzie miejsce
                //              na cale auto - wtedy nie utkne w strefie przez korek dalej (F3, R08, R13)
                lock (pas.Zamek)
                {
                    while (true)
                    {
                        if (generator.Koniec) return false;
                        Samochod? przed = pas.Poprzednik(this);
                        if (przed == null || przed.S - przed.Dlugosc >= b.Koniec + Dlugosc + ODSTEP) break;
                        if (b.Zwezenie != null && przed.wStrefach.Contains(b)) break;   // jade w kolumnie za nim przez W
                        Monitor.Wait(pas.Zamek);
                    }
                    s = S;
                }
                if (b.Zwezenie != null)
                    return b.Zwezenie.Wjedz(Id, Kierunek);
                long zjedzieDo = zegar.Teraz + (long)((b.Koniec + Dlugosc - s) / V * 1000) + 500;
                if (b.Przejazd!.SprobujWjechac(Id, zjedzieDo)) return true;
                if (generator.Koniec) return false;
                b.Przejazd.CzekajNaZmiane();
            }
        }

        void Wyjedz(Bramka b)
        {
            if (b.Zwezenie != null) b.Zwezenie.Wyjedz(Id, Kierunek);
            else b.Przejazd!.AutoWyjechalo(Id);
        }

        public void Czekaj()
        {
            watek?.Join();
        }
    }
}
