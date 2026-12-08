using System.Threading;

namespace Przejazd
{
    // ZADANIE: F8 (zwezenie W: ruch wahadlowy, pojemnosc 3, bez zaglodzenia)
    // WYJASNIENIE: w W jedzie naraz tylko jeden kierunek i najwyzej 3 auta. Gdy z drugiej strony
    //              ktos czeka, z jednego kierunku wpuszczamy najwyzej SERIA aut z rzedu - potem
    //              kolej drugiej strony. Dzieki temu nikt nie czeka w nieskonczonosc (R13)
    public class Zwezenie
    {
        public const int POJEMNOSC = 3;
        public const int SERIA = 2;               // regulamin pozwala na 5; mniej = krotsze czekanie drugiej strony (R13)

        public object Zamek = new object();
        string kierunek = "";                     // kto teraz jedzie ("A", "B" albo "" = pusto)
        int wSrodku = 0;
        int zRzedu = 0;                           // ile wjazdow z rzedu z obecnego kierunku
        Dictionary<string, int> czeka = new Dictionary<string, int> { ["A"] = 0, ["B"] = 0 };
        Dictionary<string, long> czekaOd = new Dictionary<string, long>();
        public long NajdluzszeCzekanie = 0;       // do licznika w panelu (F10)
        bool koniec = false;

        ZegarSymulacji zegar;
        Logger logger;

        public Zwezenie(ZegarSymulacji zegar, Logger logger)
        {
            this.zegar = zegar; this.logger = logger;
        }

        string Drugi(string k) => k == "A" ? "B" : "A";

        // ZADANIE: F8, R12, R13 (wjazd do W)
        // WYJASNIENIE: auto stoi przed linia zatrzymania i czeka (Monitor.Wait), az:
        //              - W jest puste albo jedzie tam moj kierunek i jest miejsce (R12),
        //              - nie przekroczylismy serii, gdy druga strona czeka (R13).
        //              Gdy musi czekac, zapisuje W_WAIT (raz). Zwraca false przy zamknieciu programu
        public bool Wjedz(string id, string kier)
        {
            lock (Zamek)
            {
                bool czekal = false;
                while (!koniec)
                {
                    string inny = Drugi(kier);
                    bool seriaPelna = zRzedu >= SERIA && czeka[inny] > 0;
                    bool mozna;
                    if (wSrodku == 0)
                    {
                        if (kierunek == "") mozna = true;
                        else if (kierunek == kier) mozna = !seriaPelna;
                        // W puste, ostatnio jechal drugi kierunek: ustepuje, jesli tam ktos czeka
                        // i nie wykorzystal jeszcze swojej serii
                        else mozna = czeka[inny] == 0 || zRzedu >= SERIA;
                    }
                    else
                    {
                        mozna = kierunek == kier && wSrodku < POJEMNOSC && !seriaPelna;
                    }
                    if (mozna) break;
                    if (!czekal)
                    {
                        czekal = true;
                        czeka[kier]++;
                        czekaOd[id] = zegar.Teraz;
                        logger.Zapisz("W_WAIT", ",\"id\":\"" + id + "\",\"dir\":\"" + kier + "\"");
                    }
                    Monitor.Wait(Zamek);
                }
                if (koniec) return false;
                if (czekal)
                {
                    czeka[kier]--;
                    long ile = zegar.Teraz - czekaOd[id];
                    czekaOd.Remove(id);
                    if (ile > NajdluzszeCzekanie) NajdluzszeCzekanie = ile;
                }
                if (kierunek != kier)
                {
                    kierunek = kier;      // zmiana kierunku - nowa seria
                    zRzedu = 0;
                }
                zRzedu++;
                wSrodku++;
                logger.Zapisz("ENTER", ",\"obj\":\"" + id + "\",\"zone\":\"W\"");
                return true;
            }
        }

        // WYJASNIENIE: auto zjechalo z W - zwalnia miejsce i budzi czekajacych.
        //              Gdy W jest puste, a druga strona czeka - oddaje jej kierunek
        public void Wyjedz(string id, string kier)
        {
            lock (Zamek)
            {
                wSrodku--;
                logger.Zapisz("LEAVE", ",\"obj\":\"" + id + "\",\"zone\":\"W\"");
                if (wSrodku == 0 && czeka[Drugi(kier)] > 0)
                {
                    kierunek = Drugi(kier);
                    zRzedu = 0;
                }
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
        }
    }
}
