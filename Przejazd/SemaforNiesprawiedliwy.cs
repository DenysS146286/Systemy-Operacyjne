using System.Threading;

namespace Przejazd
{
    // ZADANIE: T2 (semafor zliczajacy NIESPRAWIEDLIWY - dla porownania z wersja FIFO)
    // WYJASNIENIE: tylko licznik wolnych miejsc, bez biletow. Gdy zwolni sie miejsce, bierze je ten,
    //              kto pierwszy zlapie blokade - moze to byc watek, ktory przyszedl przed chwila,
    //              a nie ten, ktory czeka najdluzej. Taki watek moze czekac bardzo dlugo (zaglodzenie),
    //              za to semafor jest prostszy i troche szybszy (mniej budzenia)
    public class SemaforNiesprawiedliwy : ISemafor
    {
        object zamek = new object();
        int wolne;
        bool zamkniety = false;

        public SemaforNiesprawiedliwy(int poczatkowo)
        {
            wolne = poczatkowo;
        }

        public bool Czekaj()
        {
            lock (zamek)
            {
                while (!zamkniety && wolne == 0)
                    Monitor.Wait(zamek);
                if (zamkniety) return false;
                wolne--;
                return true;
            }
        }

        // WYJASNIENIE: Pulse budzi JEDEN dowolny czekajacy watek - nie wiadomo ktory (stad niesprawiedliwosc)
        public void Zwolnij()
        {
            lock (zamek)
            {
                wolne++;
                Monitor.Pulse(zamek);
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
