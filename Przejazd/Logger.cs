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
                DopiszZalegleMigawki(t);
                ostatniT = t;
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
                DopiszZalegleMigawki(t);
                ostatniT = t;
                bufor.Wstaw("{\"t\":" + t + ",\"ev\":\"" + ev + "\"" + pola(t) + "}");
            }
        }

        long ostatniT = 0;                  // czas ostatniego zapisanego zdarzenia (pod kolejnosc)
        long ostatniaMigawka = 0;           // czas ostatniej migawki SNAP
        Func<long, string>? polaMigawki;    // jak policzyc migawke dla czasu t (ustawia Migawki)
        const long KROK_MIGAWEK = 50;
        const long MAKS_PRZERWA = 200;      // regulamin: <= 250 ms; dopisujemy juz po 200

        // WYJASNIENIE: Migawki mowia loggerowi, jak policzyc migawke (null = juz nie dopisywac)
        public void UstawMigawki(Func<long, string>? pola)
        {
            lock (kolejnosc) { polaMigawki = pola; }
        }

        // ZADANIE: R16, R00 (migawki bez przerw, czas w pliku niemalejacy)
        // WYJASNIENIE: wolane pod kolejnosc PRZED kazdym zdarzeniem. Jesli od ostatniej migawki minelo
        //              ponad 200 ms (watek migawek sie spoznil - np. system go na chwile wstrzymal),
        //              najpierw dopisuje brakujace migawki co 50 ms. Pozycje da sie policzyc dla czasu
        //              z przeszlosci (pociag: wzor; auto: historia krokow). Kazda ma czas >= ostatniego
        //              zdarzenia w pliku i <= t, wiec kolejnosc czasu w pliku sie zgadza
        void DopiszZalegleMigawki(long t)
        {
            if (polaMigawki == null) return;
            while (t - ostatniaMigawka > MAKS_PRZERWA)
            {
                long ts = Math.Max(ostatniaMigawka + KROK_MIGAWEK, ostatniT);
                if (ts > t) break;
                bufor.Wstaw("{\"t\":" + ts + ",\"ev\":\"SNAP\"" + polaMigawki(ts) + "}");
                ostatniT = ts;
                ostatniaMigawka = ts;
            }
        }

        // ZADANIE: R16 (zwykla migawka z watku Migawki)
        // WYJASNIENIE: najpierw ewentualnie brakujace, potem migawka "teraz". Zwraca jej czas
        public long ZapiszMigawke(Func<long, string> pola)
        {
            lock (kolejnosc)
            {
                long teraz = zegar.Teraz;
                DopiszZalegleMigawki(teraz);
                bufor.Wstaw("{\"t\":" + teraz + ",\"ev\":\"SNAP\"" + pola(teraz) + "}");
                ostatniT = teraz;
                ostatniaMigawka = teraz;
                return teraz;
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
