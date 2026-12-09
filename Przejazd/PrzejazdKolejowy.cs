using System.Threading;

namespace Przejazd
{
    // ZADANIE: F5, T1 (przejazd z automatem stanow i osobnym watkiem sterownika)
    // WYJASNIENIE: OPEN -> WARN -> CLOSING -> CLOSED -> OPENING -> OPEN.
    //              Dyspozytor rezerwuje przejazd dla pociagu (kiedy zaczac ostrzegac), sterownik
    //              pilnuje czasow faz, a samochody pytaja, czy wolno wjechac
    public class PrzejazdKolejowy
    {
        public const long WARN_MS = 3000;       // miganie przed opuszczaniem (min. 3 s)
        public const long SZLABAN_MS = 1500;    // opuszczanie i podnoszenie (min. 1,5 s)
        public const long WYPRZEDZENIE = 7000;  // WARN zaczyna sie 7 s przed wjazdem pociagu
        public const long ZAPAS_AUTA = 1000;    // auto musi zjechac 1 s przed opuszczaniem

        public string Nazwa;
        public object Zamek = new object();
        public string Stan = "OPEN";
        long odKiedy = 0;                        // od kiedy trwa obecny stan
        public long OdKiedy => odKiedy;

        HashSet<string> auta = new HashSet<string>();   // auta w strefie (lub wpuszczone)
        long autaZjadaDo = 0;                    // najpozniej kiedy wpuszczone auta zjada
        int pociagi = 0;                          // pociagi w strefie
        long? ostrzegajOd = null;                // rezerwacja: od kiedy WARN (null = brak)
        bool koniec = false;

        ZegarSymulacji zegar;
        Logger logger;
        Thread watek;

        public PrzejazdKolejowy(string nazwa, ZegarSymulacji zegar, Logger logger)
        {
            Nazwa = nazwa; this.zegar = zegar; this.logger = logger;
            watek = new Thread(Steruj);
            watek.Name = "Sterownik-" + nazwa;
            watek.Start();
        }

        // ZADANIE: F5, R06, R07 (sterownik: pilnuje kolejnosci stanow i minimalnych czasow)
        // WYJASNIENIE: co ok. 20 ms sprawdza, czy pora przejsc do nastepnego stanu.
        //              CLOSING tylko przy pustej strefie (R04). Monitor.Wait z limitem - bez aktywnego czekania
        void Steruj()
        {
            lock (Zamek)
            {
                while (!koniec)
                {
                    long t = zegar.Teraz;
                    long ile = t - odKiedy;
                    if (Stan == "OPEN" && ostrzegajOd != null && t >= ostrzegajOd)
                        Zmien("WARN", t);
                    else if (Stan == "WARN" && ile >= WARN_MS && auta.Count == 0)
                        Zmien("CLOSING", t);
                    else if (Stan == "CLOSING" && ile >= SZLABAN_MS)
                        Zmien("CLOSED", t);
                    else if (Stan == "CLOSED" && pociagi == 0 && ostrzegajOd == null)
                        Zmien("OPENING", t);
                    else if (Stan == "OPENING" && ile >= SZLABAN_MS)
                        Zmien("OPEN", t);
                    Monitor.Wait(Zamek, 20);
                }
            }
        }

        // WYJASNIENIE: zmiana stanu + XING do logu pod Zamek (kolejnosc zdarzen sie zgadza);
        //              PulseAll budzi auta czekajace przed przejazdem
        //              Poczatek stanu (odKiedy) to DOKLADNIE czas zapisany w logu: logger podaje go
        //              funkcji, ktora od razu go zapamietuje. Wtedy czas fazy w logu (R06) nigdy nie
        //              wyjdzie krotszy niz ten, ktory odmierza sterownik
        void Zmien(string nowy, long t)
        {
            Stan = nowy;
            logger.Zapisz("XING", tt =>
            {
                odKiedy = tt;
                return ",\"zone\":\"" + Nazwa + "\",\"state\":\"" + nowy + "\"";
            });
            Monitor.PulseAll(Zamek);
        }

        // ZADANIE: F4, F5 (dyspozytor planuje pociag tak, by przejazd zdazyl sie zamknac)
        // WYJASNIENIE: najwczesniej kiedy moge zaczac ostrzegac: nie przed "chce",
        //              i tak, zeby wpuszczone auta zjechaly przed opuszczaniem szlabanu
        public long NajwczesniejszeOstrzezenie(long chce)
        {
            lock (Zamek)
            {
                long t = zegar.Teraz;
                long od = Math.Max(chce, autaZjadaDo + ZAPAS_AUTA - WARN_MS);
                if (Stan != "OPEN") od = Math.Max(od, t + SZLABAN_MS + 500);  // najpierw musi sie otworzyc
                return od;
            }
        }

        public void Rezerwuj(long ostrzegaj)
        {
            lock (Zamek)
            {
                ostrzegajOd = ostrzegaj;
                Monitor.PulseAll(Zamek);
            }
        }

        // WYJASNIENIE: pociag jednak nie przyjedzie (koniec symulacji) - zwalniam rezerwacje
        public void Anuluj()
        {
            lock (Zamek)
            {
                ostrzegajOd = null;
                Monitor.PulseAll(Zamek);
            }
        }

        // ZADANIE: F3, R03 (nie wjezdzaj, jesli nie zjedziesz)
        // WYJASNIENIE: auto wjedzie tylko gdy przejazd OPEN, nie ma pociagu i auto zdazy zjechac
        //              co najmniej 1 s przed planowanym opuszczaniem szlabanu.
        //              Jesli tak - od razu zapisuje ENTER (pod Zamek, wiec przed ewentualnym WARN)
        public bool SprobujWjechac(string id, long zjedzieDo)
        {
            lock (Zamek)
            {
                if (Stan != "OPEN" || pociagi > 0) return false;
                if (ostrzegajOd != null && zjedzieDo + ZAPAS_AUTA > ostrzegajOd + WARN_MS) return false;
                auta.Add(id);
                autaZjadaDo = Math.Max(autaZjadaDo, zjedzieDo);
                logger.Zapisz("ENTER", ",\"obj\":\"" + id + "\",\"zone\":\"" + Nazwa + "\"");
                return true;
            }
        }

        public void AutoWyjechalo(string id)
        {
            lock (Zamek)
            {
                auta.Remove(id);
                logger.Zapisz("LEAVE", ",\"obj\":\"" + id + "\",\"zone\":\"" + Nazwa + "\"");
                Monitor.PulseAll(Zamek);
            }
        }

        // WYJASNIENIE: auto czeka przed linia zatrzymania, az cos sie zmieni (stan, wyjazd innego auta)
        public void CzekajNaZmiane()
        {
            lock (Zamek)
            {
                if (!koniec) Monitor.Wait(Zamek, 200);
            }
        }

        // ZADANIE: R05 (pociag wjezdza tylko przy CLOSED)
        public void PociagWjezdza(string id)
        {
            lock (Zamek)
            {
                pociagi++;
                logger.Zapisz("ENTER", ",\"obj\":\"" + id + "\",\"zone\":\"" + Nazwa + "\"");
            }
        }

        // WYJASNIENIE: pociag zjechal - koniec rezerwacji, sterownik moze otwierac
        public void PociagWyjechal(string id)
        {
            lock (Zamek)
            {
                pociagi--;
                if (pociagi == 0) ostrzegajOd = null;
                logger.Zapisz("LEAVE", ",\"obj\":\"" + id + "\",\"zone\":\"" + Nazwa + "\"");
                Monitor.PulseAll(Zamek);
            }
        }

        public void Zakoncz()
        {
            lock (Zamek)
            {
                koniec = true;
                Monitor.PulseAll(Zamek);
            }
            watek.Join();
        }
    }
}
