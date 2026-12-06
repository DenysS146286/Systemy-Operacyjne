using System.Diagnostics;

namespace Przejazd
{
    // ZADANIE: T6 - wlasny zegar symulacji z pauza i mnoznikiem x1..x20 (F10)
    // WYJASNIENIE: czas symulacji = czas zebrany do ostatniej zmiany + (teraz - moment zmiany) * mnoznik
    public class ZegarSymulacji
    {
        object zamek = new object();
        Stopwatch prawdziwy = Stopwatch.StartNew();
        double zebrane = 0;     // czas symulacji zebrany do ostatniej zmiany
        double odKiedy = 0;     // prawdziwy czas ostatniej zmiany
        double mnoznik = 1;
        bool pauza = false;

        // ZADANIE: T6 - zmiana mnoznika/pauzy nie moze cofnac ani przeskoczyc czasu
        // WYJASNIENIE: przed kazda zmiana doliczam czas, ktory juz minal, STARYM mnoznikiem
        void Zbierz () { 
            double teraz = prawdziwy.Elapsed.TotalMilliseconds;
            if (!pauza)  {
                zebrane += (teraz - odKiedy) * mnoznik;
                odKiedy = teraz;
            }
        }

        // ZADANIE: T6, R00 - aktualny czas symulacji w ms, niemalejacy
        // WYJASNIENIE: wszystko pod jednym lock, nikt nie zobaczy polowy zmiany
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

        // ZADANIE: F10 - mnoznik predkosci zmieniany w trakcie dzialania
        // WYJASNIENIE: najpierw Zbierz(), dopiero potem nowy mnoznik
        public double Mnoznik
        {
            get { lock (zamek) { return mnoznik; } }
            set
            {
                if (value < 1) value = 1;
                if (value > 20) value = 20;
                lock (zamek) { Zbierz(); mnoznik = value; }
            }
        }

        // ZADANIE: F10 - pauza i wznowienie
        // WYJASNIENIE: Zbierz() i ustawiam flage; w pauzie Teraz zwraca stale "zebrane"
        public bool Wstrzymany
        {
            get { lock (zamek) { return pauza; } }
        }

        public void Pauza() { lock (zamek) { Zbierz(); pauza = true; } }
        public void Wznow() { lock (zamek) { Zbierz(); pauza = false; } }
    }
}
