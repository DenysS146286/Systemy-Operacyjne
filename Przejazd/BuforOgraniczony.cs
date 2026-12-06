namespace Przejazd
{
    // ZADANIE: T2, T7 - wlasny bufor ograniczony (producent-konsument), bez ConcurrentQueue
    // WYJASNIENIE: wiele watkow wklada zdarzenia, jeden watek (logger) je wyjmuje
    public class BuforOgraniczony<T>
    {
        object zamek = new object();
        Queue<T> kolejka = new Queue<T>();
        int pojemnosc;
        bool zamkniety = false;

        public BuforOgraniczony(int pojemnosc)
        {
            this.pojemnosc = pojemnosc;
        }

        // ZADANIE: T7 - gdy bufor pelny, producent czeka, zdarzen nie wolno gubic
        // WYJASNIENIE: Monitor.Wait usypia watek i oddaje lock (T4 - brak aktywnego czekania),
        //              while zamiast if, bo po obudzeniu trzeba jeszcze raz sprawdzic warunek
        public void Wstaw(T element)
        {
            lock (zamek)
            {
                while (kolejka.Count >= pojemnosc)
                    Monitor.Wait(zamek);
                kolejka.Enqueue(element);
                Monitor.PulseAll(zamek);  // budzi konsumenta
            }
        }

        // ZADANIE: T7 - jeden watek loggera wyjmuje zdarzenia po kolei
        // WYJASNIENIE: gdy pusto - spi; zwraca false, gdy bufor zamkniety i pusty (koniec pracy)
        public bool Pobierz(out T element)
        {
            lock (zamek)
            {
                while (kolejka.Count == 0 && !zamkniety)
                    Monitor.Wait(zamek);
                if (kolejka.Count == 0)
                {
                    element = default!;
                    return false;
                }
                element = kolejka.Dequeue();
                Monitor.PulseAll(zamek);  // budzi producentow, jest miejsce
                return true;
            }
        }

        // ZADANIE: F12 - poprawne zakonczenie programu
        // WYJASNIENIE: nikt juz nic nie wlozy; konsument dokonczy reszte i wyjdzie z petli, wtedy Join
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