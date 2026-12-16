using System.Threading;

namespace Przejazd
{
    // ZADANIE: T2 (wlasny semafor zliczajacy, sprawiedliwy FIFO - SemaphoreSlim jest zakazany)
    // WYJASNIENIE: semafor to licznik wolnych miejsc. Czekaj() bierze miejsce, Zwolnij() oddaje.
    //              FIFO robimy biletami jak w kolejce u lekarza: kto pierwszy wzial bilet, ten pierwszy wchodzi
    public class Semafor : ISemafor
    {
        object zamek = new object();
        int wolne;
        long nastepnyBilet = 0;   // numer, ktory dostanie nastepny chetny
        long obslugiwany = 0;     // numer biletu, ktory moze teraz wejsc
        bool zamkniety = false;

        public Semafor(int poczatkowo)
        {
            wolne = poczatkowo;
        }

        // ZADANIE: T2, T4 (czekanie tylko przez Monitor.Wait)
        // WYJASNIENIE: czekam, az bedzie moja kolej (bilet) i bedzie wolne miejsce.
        //              Zwraca false, gdy semafor zamkniety (koniec programu)
        public bool Czekaj()
        {
            lock (zamek)
            {
                long moj = nastepnyBilet++;
                while (!zamkniety && (moj != obslugiwany || wolne == 0))
                    Monitor.Wait(zamek);
                if (zamkniety) return false;
                wolne--;
                obslugiwany++;
                Monitor.PulseAll(zamek);  // nastepny w kolejce moze sprawdzic, czy juz jego kolej
                return true;
            }
        }

        public void Zwolnij()
        {
            lock (zamek)
            {
                wolne++;
                Monitor.PulseAll(zamek);
            }
        }

        public void Zamknij()
        {
            lock (zamek)
            {
                zamkniety = true;
                Monitor.PulseAll(zamek);
            }
        }
    }
}
