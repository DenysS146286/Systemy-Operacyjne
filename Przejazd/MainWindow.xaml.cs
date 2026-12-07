using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Przejazd
{
    public partial class MainWindow : Window
    {
        // ZADANIE: T6, T7 (jeden zegar i jeden logger na cala symulacje)
        // WYJASNIENIE: tworze je raz, potem przekazuje innym watkom
        ZegarSymulacji zegar = new ZegarSymulacji();
        Logger logger;
        Migawki migawki;
        Dictionary<string, Sciezka> sciezki;
        Dyspozytor dyspozytor;
        Generator generator;
        object stanKonca = new object();   // chroni flage zakonczone (END zapisujemy dokladnie raz)
        bool zakonczone = false;
        const string WERSJA = "0.2.0";

        // ZADANIE: R16 (SNAP co najwyzej co 250 ms, takze przy x20)
        // WYJASNIENIE: Windows domyslnie budzi watki co ok. 15,6 ms. Przy x20 to ok. 310 ms symulacji.
        //              timeBeginPeriod(1) prosi system o dokladnosc 1 ms
        [System.Runtime.InteropServices.DllImport("winmm.dll")]
        static extern uint timeBeginPeriod(uint ms);

        public MainWindow()
        {
            InitializeComponent();
            timeBeginPeriod(1);
            // ZADANIE: rozdz. 2.1 (geometria z mapa.json)
            // WYJASNIENIE: wczytuje sciezki raz na starcie i rysuje nakladke (na razie ukryta)
            sciezki = Mapa.Wczytaj("mapa.json");
            RysujNaklad();

            // ZADANIE: R00, L3 (pierwsze zdarzenie CONFIG z mapa, ziarnem i wersja)
            // WYJASNIENIE: walidator wymaga, zeby log zaczynal sie od CONFIG
            logger = new Logger(zegar, "symulacja.jsonl");
            logger.Zapisz("CONFIG", ",\"map\":7,\"seed\":1,\"version\":\"" + WERSJA + "\"");
            Wersja.Text = "v" + WERSJA;

            // ZADANIE: F4 (pociagi)
            // WYJASNIENIE: dyspozytor sam w swoim watku tworzy i wpuszcza pociagi
            dyspozytor = new Dyspozytor(zegar, logger, sciezki, 1);
            migawki = new Migawki(zegar, logger, dyspozytor);

            // ZADANIE: F2, F12 (samochody; po 50 wyjazdach symulacja konczy sie sama)
            generator = new Generator(zegar, logger, sciezki, 1, KoniecSymulacji);
            migawki.UstawGenerator(generator);

            // ZADANIE: F1, T1 (watek UI tylko rysuje, ok. 60 razy na sekunde)
            // WYJASNIENIE: CompositionTarget.Rendering wolno uzyc tylko do rysowania (T3)
            CompositionTarget.Rendering += RysujPojazdy;
            Closing += PrzyZamknieciu;
        }

        // ZADANIE: rozdz. 2.1 (nakladka diagnostyczna: sciezki, strefy, linie zatrzymania)
        // WYJASNIENIE: kazda sciezka to linia (Polyline), strefy grubsza czerwona linia na sciezce,
        //              linie zatrzymania zolte kwadraty. Wszystko w pikselach mapy, jak w mapa.json
        void RysujNaklad()
        {
            var kolory = new Dictionary<string, Brush>
            {
                ["A"] = Brushes.Lime,
                ["B"] = Brushes.DodgerBlue,
                ["LH"] = Brushes.Magenta,
                ["LV"] = Brushes.Orange
            };
            foreach (Sciezka sc in sciezki.Values)
            {
                Naklad.Children.Add(Linia(sc, 0, sc.Dlugosc, kolory[sc.Nazwa], 12));
                foreach (var strefa in sc.Strefy)
                {
                    if (strefa.Key == "LH" || strefa.Key == "LV") continue;  // to caly widoczny tor
                    Naklad.Children.Add(Linia(sc, strefa.Value[0], strefa.Value[1], Brushes.Red, 30));
                }
                foreach (double s in sc.Stop.Values)
                {
                    var (x, y) = sc.Punkt(s);
                    var kwadrat = new Rectangle { Width = 40, Height = 40, Fill = Brushes.Yellow };
                    Canvas.SetLeft(kwadrat, x - 20);
                    Canvas.SetTop(kwadrat, y - 20);
                    Naklad.Children.Add(kwadrat);
                }
            }
        }

        // WYJASNIENIE: kawalek sciezki od s0 do s1 jako lamana co 10 px
        Polyline Linia(Sciezka sc, double s0, double s1, Brush kolor, double grubosc)
        {
            var linia = new Polyline { Stroke = kolor, StrokeThickness = grubosc, Opacity = 0.8 };
            for (double s = s0; s < s1; s += 10)
            {
                var (x, y) = sc.Punkt(s);
                linia.Points.Add(new Point(x, y));
            }
            var (xk, yk) = sc.Punkt(s1);
            linia.Points.Add(new Point(xk, yk));
            return linia;
        }

        // ZADANIE: F10 (przelacznik nakladki diagnostycznej w UI)
        // WYJASNIENIE: pokazuje albo chowa cala warstwe Naklad
        void PrzelaczNaklad(object sender, RoutedEventArgs e)
        {
            if (Naklad.Visibility == Visibility.Visible)
                Naklad.Visibility = Visibility.Collapsed;
            else
                Naklad.Visibility = Visibility.Visible;
        }

        // ZADANIE: F12 (zamkniecie okna konczy program poprawnie)
        // WYJASNIENIE: ostatnie zdarzenie END, potem czekam az logger zapisze wszystko
        // ZADANIE: F1, F4 (pociag rysowany z wlasciwa dlugoscia)
        // WYJASNIENIE: co klatke czyszcze warstwe Pojazdy i rysuje pociag jako gruba linie
        //              od tylu do przodu, po ksztalcie toru
        Brush[] kolorAuta = { Brushes.Gray, Brushes.SteelBlue, Brushes.SeaGreen, Brushes.Goldenrod, Brushes.OrangeRed, Brushes.Crimson };

        void RysujPojazdy(object? sender, EventArgs e)
        {
            Pojazdy.Children.Clear();
            long t = zegar.Teraz;

            // ZADANIE: F1, F2 (samochod rysowany od tylu do przodu; kolor = poziom predkosci k)
            foreach (Pas pas in generator.Pasy.Values)
            {
                lock (pas.Zamek)
                {
                    foreach (Samochod s in pas.Auta)
                    {
                        double przod = s.Pozycja(t);
                        Pojazdy.Children.Add(Linia(pas.Sciezka, przod - s.Dlugosc, przod, kolorAuta[s.Poziom], 80));
                    }
                }
            }
            lock (dyspozytor.Zamek)
            {
                foreach (Pociag p in dyspozytor.Pociagi)
                {
                    double a = Math.Min(p.Przod(t), p.Tyl(t));
                    double b = Math.Max(p.Przod(t), p.Tyl(t));
                    Pojazdy.Children.Add(Linia(p.Tor, a, b, Brushes.DarkRed, 70));
                }
            }
        }

        // ZADANIE: F12 (zakonczenie po limicie: wszystkie pojazdy zjechaly, Join, END, zamkniecie logu)
        // WYJASNIENIE: wola to watek generatora, gdy 50 aut wyjechalo i mapa jest pusta
        void KoniecSymulacji()
        {
            dyspozytor.ZakonczLagodnie();
            migawki.Zakoncz();
            lock (stanKonca)
            {
                if (zakonczone) return;   // okno juz sie zamyka - END zapisze PrzyZamknieciu
                zakonczone = true;
            }
            logger.Zapisz("END", ",\"exited\":" + generator.Wyjechalo);
            logger.Zakoncz();
            Dispatcher.BeginInvoke(() => Title = "Przejazd kolejowy 2.0 - symulacja zakonczona");
        }

        // ZADANIE: F12 (zamkniecie okna w trakcie konczy program poprawnie, szybko)
        // WYJASNIENIE: najpierw zatrzymuje pociagi (nie czekamy, az zjada), potem auta, migawki,
        //              na koncu END i logger. Kazdy Zakoncz() robi Join swoich watkow
        void PrzyZamknieciu(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            CompositionTarget.Rendering -= RysujPojazdy;
            bool juzKoniec;
            lock (stanKonca)
            {
                juzKoniec = zakonczone;
                zakonczone = true;
            }
            dyspozytor.Zakoncz();
            generator.Zakoncz();
            if (juzKoniec) return;
            migawki.Zakoncz();
            logger.Zapisz("END", ",\"exited\":" + generator.Wyjechalo);
            logger.Zakoncz();
        }
    }
}