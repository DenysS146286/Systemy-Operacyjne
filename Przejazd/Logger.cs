using System.IO;
using System.Threading;

namespace Przejazd
{
    // ZADANIE: T7 (logger: jeden watek pisze do pliku, reszta wklada do bufora, nic nie ginie)
    // WYJASNIENIE: kazde zdarzenie to jedna linia JSON w pliku .jsonl, ktory czyta walidator
    public class Logger
    {
        BuforOgraniczony<string> bufor = new BuforOgraniczony<string> (1000);
        ZegarSymulacji zegar;
        StreamWriter plik;
        Thread watek;
        object kolejnosc = new object ();

        // ZADANIE: T1 (osobny watek loggera)
        // WYJASNIENIE: otwieram plik i startuje watek, ktory bedzie zapisywa
        public Logger(ZegarSymulacji zegar, string sciezka) { 
            this.zegar = zegar;
            plik = new StreamWriter(sciezka);
            watek = new Thread(Pracuj);
            watek.Name = "Logger";
            watek.Start();
        }
        // ZADANIE: T7 (jeden watek zapisujacy)
        // WYJASNIENIE: wyjmuje zdarzenia z bufora i zapisuje; gdy bufor zamkniety i pusty - konczy
        void Pracuj() {
            while (bufor.Pobierz(out string linia))
                plik.WriteLine(linia);
            plik.Close();
        }
        // ZADANIE: T7, R00 (znaczniki czasu w pliku musza byc niemalejace)
        // WYJASNIENIE: czas biore i wkladam do bufora pod jednym lock - kto pierwszy wzial czas,
        // ten pierwszy jest w buforze, wiec w pliku czas nigdy nie maleje
        public void Zapisz(string ev, string pola)
        {
            lock (kolejnosc) {
                long t = zegar.Teraz;
                bufor.Wstaw("{\"t\":" + t + ",\"ev\":\"" + ev + "\"" + pola + "}");
            }
        }
        // ZADANIE: R11, T8 (SNAP: pozycje policzone dokladnie dla czasu t zapisanego w linii)
        // WYJASNIENIE: tu nie podaje gotowego tekstu, tylko funkcje, ktora dostaje t i z niego liczy pola.
        //              Czas i pozycje sa z tej samej chwili, a kolejnosc w pliku dalej rosnaca
        public void Zapisz(string ev, Func<long, string> pola)
        {
            lock (kolejnosc)
            {
                long t = zegar.Teraz;
                bufor.Wstaw("{\"t\":" + t + ",\"ev\":\"" + ev + "\"" + pola(t) + "}");
            }
        }

        // ZADANIE: F12(zamkniecie logu na koniec)
        // WYJASNIENIE: zamykam bufor, czekam (Join) az logger zapisze wszystko, co zostalo
        public void Zakoncz()
        {
            bufor.Zamknij();
            watek.Join();
        }
    }
}
