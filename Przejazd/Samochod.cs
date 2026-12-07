using System.Threading;

namespace Przejazd
{
    // ZADANIE: F2, T1 (kazdy samochod to osobny, nazwany watek)
    // WYJASNIENIE: samochod jedzie po swoim pasie z predkoscia vmax, ale nigdy nie podjedzie blizej
    //              niz 20 px do tylu poprzednika. Gdy nie moze jechac - spi w Monitor.Wait (T4)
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
        public double Granica;                 // dalej nie wolno: tyl poprzednika minus odstep
        public double S0, G0;                  // poprzednia aktualizacja (dla migawki, patrz Pozycja)
        public long TS0;

        Pas pas;
        ZegarSymulacji zegar;
        Logger logger;
        Generator generator;
        Thread? watek;

        public Samochod(string id, Pas pas, int poziom, ZegarSymulacji zegar, Logger logger, Generator generator)
        {
            Id = id; this.pas = pas; Kierunek = pas.Sciezka.Nazwa;
            Poziom = poziom; V = 50.0 * poziom;
            this.zegar = zegar; this.logger = logger; this.generator = generator;
        }

        // ZADANIE: T8, R01, R02 (pozycja w migawce dla czasu t)
        // WYJASNIENIE: od ostatniej aktualizacji auto jechalo z V, ale nie dalej niz Granica.
        //              Dzieki temu migawka pokazuje plynny ruch z predkoscia <= vmax (R02)
        //              i nigdy nie najezdza na poprzednika (R01). Wolac pod pas.Zamek
        //              Gdy migawka ma czas t sprzed ostatniej aktualizacji (auto zdazylo sie ruszyc,
        //              zanim migawka przeczytala pas), licze z poprzedniej aktualizacji - nie z "przyszlosci"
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

        // WYJASNIENIE: przed kazda zmiana zapamietuje poprzedni stan. Wolac pod pas.Zamek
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

        // ZADANIE: F2, T4 (jazda za poprzednikiem bez kolizji, bez aktywnego czekania)
        // WYJASNIENIE: co krok (10 ms) pod blokada pasa: licze nowa pozycje, ograniczam ja tylem
        //              poprzednika, budze innych (PulseAll), bo ktos za mna moze czekac.
        //              Jesli stoje - Monitor.Wait, az ktos przede mna ruszy albo wyjedzie
        void Jedz()
        {
            bool wyjechal = false;
            while (true)
            {
                lock (pas.Zamek)
                {
                    if (generator.Koniec) break;
                    long t = zegar.Teraz;
                    Samochod? przed = pas.Poprzednik(this);
                    double granica = przed == null ? double.MaxValue : przed.S - przed.Dlugosc - ODSTEP;
                    Zapamietaj();
                    S = Odcinek(S, TS, Granica, t);
                    Granica = granica;     // granica nigdy nie maleje: poprzednik jedzie tylko do przodu
                    TS = t;
                    Monitor.PulseAll(pas.Zamek);

                    if (S - Dlugosc > pas.Sciezka.Dlugosc)
                    {
                        pas.Auta.Remove(this);
                        Monitor.PulseAll(pas.Zamek);
                        wyjechal = true;
                        break;
                    }
                    if (S >= Granica)
                    {
                        Monitor.Wait(pas.Zamek);  // stoje - czekam az poprzednik ruszy
                        Zapamietaj();
                        TS = zegar.Teraz;          // czas stania nie liczy sie do jazdy
                        continue;
                    }
                }
                Thread.Sleep(10);  // krok ruchu (T4: max 20 ms)
            }
            if (wyjechal)
            {
                logger.Zapisz("CAR_EXIT", ",\"id\":\"" + Id + "\"");
                generator.Wyjechal();
            }
        }

        public void Czekaj()
        {
            watek?.Join();
        }
    }
}
