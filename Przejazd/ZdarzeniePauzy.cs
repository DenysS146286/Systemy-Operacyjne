using System.Threading;

namespace Przejazd
{
    // ZADANIE: T2, T4, F10 (wlasne zdarzenie do pauzowania watkow)
    // WYJASNIENIE: gdy pauza wlaczona, watki pojazdow zatrzymuja sie w Czekaj() na Monitor.Wait
    //              i nie zuzywaja procesora. Wznow() budzi wszystkich naraz (PulseAll)
    public class ZdarzeniePauzy
    {
        object zamek = new object();
        bool pauza = false;
        bool koniec = false;

        public void Czekaj()
        {
            lock (zamek)
            {
                while (pauza && !koniec)
                    Monitor.Wait(zamek);
            }
        }

        public void Ustaw(bool wlaczona)
        {
            lock (zamek)
            {
                pauza = wlaczona;
                Monitor.PulseAll(zamek);
            }
        }

        public void Zakoncz()
        {
            lock (zamek)
            {
                koniec = true;
                Monitor.PulseAll(zamek);
            }
        }
    }
}
