using System.Globalization;
using System.Threading;

namespace Przejazd
{
    // ZADANIE: F4, T1 (kazdy pociag to osobny, nazwany watek)
    // WYJASNIENIE: pociag jedzie po swoim torze (LH albo LV) ze stala predkoscia od semafora do wyjazdu z mapy
    public class Pociag
    {
        public string Id;
        public Sciezka Tor;
        public int Kierunek;      // +1 = jedzie w strone rosnacego s ("+"), -1 = w strone malejacego ("-")
        public double V;          // px/s, stala na calej mapie
        public double Dlugosc;    // px
        public long T0;           // czas symulacji, gdy dostal zgode na wjazd
        public double S0;         // gdzie byl przod w chwili T0 (semafor)

        ZegarSymulacji zegar;
        Logger logger;
        Dyspozytor dyspozytor;
        Thread? watek;
        HashSet<string> wStrefach = new HashSet<string>();

        public Pociag(string id, Sciezka tor, int kierunek, double v, double dlugosc,
                      ZegarSymulacji zegar, Logger logger, Dyspozytor dyspozytor)
        {
            Id = id; Tor = tor; Kierunek = kierunek; V = v; Dlugosc = dlugosc;
            this.zegar = zegar; this.logger = logger; this.dyspozytor = dyspozytor;
        }

        public string Kier => Kierunek > 0 ? "+" : "-";

        // ZADANIE: T6, R11 (pozycja liczona z czasu symulacji, a nie przez dodawanie krokow)
        // WYJASNIENIE: droga = predkosc * czas, wiec predkosc jest naprawde stala, nawet gdy watek sie spozni
        public double Przod(long t)
        {
            return S0 + Kierunek * V * (t - T0) / 1000.0;
        }

        public double Tyl(long t)
        {
            return Przod(t) - Kierunek * Dlugosc;
        }

        // WYJASNIENIE: dyspozytor ustawia start (pod swoim lock), potem watek rusza
        public void Ustaw(long t0)
        {
            T0 = t0;
            S0 = Kierunek > 0 ? Tor.Semafor["+"] : Tor.Semafor["-"];
        }

        public void Uruchom()
        {
            watek = new Thread(Jedz);
            watek.Name = Id;
            watek.Start();
        }

        // ZADANIE: F4, R09, R10 (ruch pociagu i zdarzenia ENTER/LEAVE dla stref)
        // WYJASNIENIE: co krok licze pozycje z zegara i sprawdzam, czy pociag zachodzi na strefe.
        //              Weszedl - ENTER, wyszedl - LEAVE. Thread.Sleep(20) to tylko krok ruchu (T4: max 20 ms)
        void Jedz()
        {
            double[] widok = Tor.Strefy[Tor.Nazwa];
            while (!dyspozytor.Koniec)
            {
                dyspozytor.Pauza.Czekaj();
                long t = zegar.Teraz;
                double przod = Przod(t), tyl = Tyl(t);
                foreach (var strefa in Tor.Strefy)
                {
                    double a = strefa.Value[0], b = strefa.Value[1];
                    bool wStrefie = Kierunek > 0 ? (przod >= a && tyl <= b) : (przod <= b && tyl >= a);
                    // ZADANIE: F5, R05 (przejazd: wjazd i zjazd zglaszam sterownikowi, on zapisuje do logu)
                    dyspozytor.Przejazdy.TryGetValue(strefa.Key, out PrzejazdKolejowy? przejazd);
                    if (wStrefie && wStrefach.Add(strefa.Key))
                    {
                        if (przejazd != null) przejazd.PociagWjezdza(Id);
                        else logger.Zapisz("ENTER", ",\"obj\":\"" + Id + "\",\"zone\":\"" + strefa.Key + "\"");
                    }
                    else if (!wStrefie && wStrefach.Remove(strefa.Key))
                    {
                        if (przejazd != null) przejazd.PociagWyjechal(Id);
                        else logger.Zapisz("LEAVE", ",\"obj\":\"" + Id + "\",\"zone\":\"" + strefa.Key + "\"");
                    }
                }
                bool wyjechal = Kierunek > 0 ? tyl > widok[1] : tyl < widok[0];
                if (wyjechal)
                {
                    logger.Zapisz("TRAIN_EXIT", ",\"id\":\"" + Id + "\"");
                    break;
                }
                Thread.Sleep(20);
            }
            dyspozytor.PociagWyjechal(this);
        }

        public void Czekaj()
        {
            watek?.Join();
        }

        public static string L(double x)
        {
            return x.ToString("0.0", CultureInfo.InvariantCulture);  // kropka, nie przecinek
        }
    }
}
