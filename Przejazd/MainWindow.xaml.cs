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
        const string WERSJA = "1.1.0";
        Konfiguracja konf;
        ZdarzeniePauzy pauza = new ZdarzeniePauzy();
        Dictionary<string, PrzejazdKolejowy> przejazdy = new Dictionary<string, PrzejazdKolejowy>();
        Zwezenie zwezenie;

        // ZADANIE: R16 (SNAP co najwyzej co 250 ms, takze przy x20)
        // WYJASNIENIE: Windows domyslnie budzi watki co ok. 15,6 ms. Przy x20 to ok. 310 ms symulacji.
        //              timeBeginPeriod(1) prosi system o dokladnosc 1 ms
        [System.Runtime.InteropServices.DllImport("winmm.dll")]
        static extern uint timeBeginPeriod(uint ms);

        // WYJASNIENIE: Windows 11 oszczedza energie i IGNORUJE timeBeginPeriod, gdy okno programu nie jest
        //              na wierzchu (np. przy dlugim tescie w tle). Ta funkcja mowi systemowi: nie dlawic
        //              tego procesu (ani timera, ani predkosci watkow)
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct DlawienieProcesu { public uint Version, ControlMask, StateMask; }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool SetProcessInformation(IntPtr proces, int klasa, ref DlawienieProcesu info, int rozmiar);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        static void WylaczDlawienie()
        {
            // klasa 4 = ProcessPowerThrottling; maska 0x1 = predkosc watkow, 0x4 = ignorowanie rozdzielczosci timera;
            // StateMask = 0 oznacza: te oszczedzanie WYLACZONE
            var info = new DlawienieProcesu { Version = 1, ControlMask = 0x1 | 0x4, StateMask = 0 };
            SetProcessInformation(GetCurrentProcess(), 4, ref info, System.Runtime.InteropServices.Marshal.SizeOf(info));
        }

        public MainWindow()
        {
            InitializeComponent();
            WylaczDlawienie();
            timeBeginPeriod(1);
            // WYJASNIENIE: odsmiecanie pamieci (GC) zatrzymuje na chwile wszystkie watki; ten tryb unika
            //              dlugich przerw. Wyzszy priorytet procesu - inne programy nie zabieraja procesora (R16)
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
            System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.High;
            // ZADANIE: rozdz. 2.1 (geometria z mapa.json)
            // WYJASNIENIE: wczytuje sciezki raz na starcie i rysuje nakladke (na razie ukryta)
            sciezki = Mapa.Wczytaj("mapa.json");
            RysujNaklad();

            // ZADANIE: F11 (konfiguracja z pliku: mapa, ziarno, obciazenie)
            // WYJASNIENIE: domyslnie config.json; inny plik mozna podac w linii polecen,
            //              np. "Przejazd.exe config_obciazenie.json" (test obciazeniowy T9)
            string[] argumenty = Environment.GetCommandLineArgs();
            konf = Konfiguracja.Wczytaj(argumenty.Length > 1 ? argumenty[1] : "config.json");
            zegar.Mnoznik = konf.mnoznik;
            SuwakMnoznik.Value = konf.mnoznik;

            // ZADANIE: R00, L3 (pierwsze zdarzenie CONFIG z mapa, ziarnem i wersja)
            // WYJASNIENIE: walidator wymaga, zeby log zaczynal sie od CONFIG
            logger = new Logger(zegar, "symulacja.jsonl");
            logger.Zapisz("CONFIG", ",\"map\":" + konf.mapa + ",\"seed\":" + konf.ziarno + ",\"version\":\"" + WERSJA + "\"");
            Wersja.Text = "v" + WERSJA;

            // ZADANIE: F5, F8 (przejazdy H1, V1 z wlasnymi sterownikami i zwezenie W)
            przejazdy["H1"] = new PrzejazdKolejowy("H1", zegar, logger);
            przejazdy["V1"] = new PrzejazdKolejowy("V1", zegar, logger);
            zwezenie = new Zwezenie(zegar, logger);

            // ZADANIE: F4 (pociagi)
            // WYJASNIENIE: dyspozytor sam w swoim watku tworzy i wpuszcza pociagi
            dyspozytor = new Dyspozytor(zegar, logger, sciezki, konf.ziarno, przejazdy, pauza);
            migawki = new Migawki(zegar, logger, dyspozytor);

            // ZADANIE: F2, F12 (samochody; po 50 wyjazdach symulacja konczy sie sama)
            generator = new Generator(zegar, logger, sciezki, konf, przejazdy, zwezenie, pauza, KoniecSymulacji);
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

        int klatkaRysowania = 0;

        void RysujPojazdy(object? sender, EventArgs e)
        {
            // WYJASNIENIE: Rendering przychodzi ok. 60 razy/s; rysujemy co drugi raz (ok. 30 kl./s - minimum z F1),
            //              zeby watek UI nie zabieral procesora watkom symulacji przy 40 autach i x20
            if (++klatkaRysowania % 2 != 0) return;
            Pojazdy.Children.Clear();
            long t = zegar.Teraz;
            RysujPrzejazdy(t);
            RysujLiczniki();

            // ZADANIE: F1, F2 (samochod rysowany od tylu do przodu; kolor = poziom predkosci k)
            foreach (Pas pas in generator.Pasy.Values)
            {
                lock (pas.Zamek)
                {
                    foreach (Samochod s in pas.Auta)
                    {
                        double przod = s.Pozycja(t);
                        // ZADANIE: F9 (auto szkodliwe wyroznione czerwonym neonem)
                        // WYJASNIENIE: pod autem gruba czerwona linia z rozmytym czerwonym "swieceniem"
                        if (s.Awaryjne)
                        {
                            var neon = Linia(pas.Sciezka, przod - s.Dlugosc - 25, przod + 25, Brushes.Red, 150);
                            neon.Effect = new System.Windows.Media.Effects.DropShadowEffect
                            {
                                Color = Colors.Red, BlurRadius = 80, ShadowDepth = 0, Opacity = 1
                            };
                            Pojazdy.Children.Add(neon);
                        }
                        // zepsute auto miga na pomaranczowo
                        Brush kolor = kolorAuta[s.Poziom];
                        if (s.AwariaDo > 0 && (t / 250) % 2 == 0) kolor = Brushes.Orange;
                        Pojazdy.Children.Add(Linia(pas.Sciezka, przod - s.Dlugosc, przod, kolor, 80));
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

        // ZADANIE: F5 (migajace swiatla 2 Hz i animowany szlaban)
        // WYJASNIENIE: przy kazdej strefie przejazdu na obu pasach rysuje szlaban (gruba linia w poprzek
        //              pasa). Kolor: zielony OPEN, czerwony migajacy przy WARN/CLOSING/CLOSED/OPENING.
        //              Szlaban "opada": jego dlugosc zalezy od tego, jak dawno zaczal sie CLOSING/OPENING
        void RysujPrzejazdy(long t)
        {
            bool zapalone = (t / 250) % 2 == 0;   // 2 Hz: 250 ms swieci, 250 ms nie
            foreach (PrzejazdKolejowy p in przejazdy.Values)
            {
                string stan;
                long odKiedy;
                lock (p.Zamek) { stan = p.Stan; odKiedy = p.OdKiedy; }
                double opuszczenie = stan switch
                {
                    "OPEN" or "WARN" => 0,
                    "CLOSING" => Math.Min(1, (t - odKiedy) / (double)PrzejazdKolejowy.SZLABAN_MS),
                    "CLOSED" => 1,
                    _ => 1 - Math.Min(1, (t - odKiedy) / (double)PrzejazdKolejowy.SZLABAN_MS),
                };
                Brush swiatlo = stan == "OPEN" ? Brushes.LimeGreen : (zapalone ? Brushes.Red : Brushes.DarkGray);
                foreach (string pas in new[] { "A", "B" })
                {
                    Sciezka sc = sciezki[pas];
                    double stop = sc.Stop[p.Nazwa];
                    var (x, y) = sc.Punkt(stop);
                    var (x2, y2) = sc.Punkt(stop + 5);
                    double dx = x2 - x, dy = y2 - y, d = Math.Sqrt(dx * dx + dy * dy);
                    double nx = -dy / d, ny = dx / d;         // kierunek w poprzek pasa
                    var kolko = new Ellipse { Width = 50, Height = 50, Fill = swiatlo };
                    Canvas.SetLeft(kolko, x + nx * 110 - 25);
                    Canvas.SetTop(kolko, y + ny * 110 - 25);
                    Pojazdy.Children.Add(kolko);
                    if (opuszczenie > 0)
                    {
                        double dl = 90 * opuszczenie;
                        Pojazdy.Children.Add(new Line
                        {
                            X1 = x + nx * 85, Y1 = y + ny * 85, X2 = x + nx * (85 - dl * 2), Y2 = y + ny * (85 - dl * 2),
                            Stroke = Brushes.White, StrokeThickness = 22
                        });
                    }
                }
            }
        }

        // ZADANIE: F10 (liczniki na zywo)
        int klatka = 0;
        void RysujLiczniki()
        {
            if (++klatka % 10 != 0) return;      // wystarczy kilka razy na sekunde
            Liczniki.Text = "Na mapie: " + generator.NaMapie + "   Wyjechaly: " + generator.Wyjechalo +
                            "   Pociagi przed semaforem: " + dyspozytor.CzekaNaSemaforze +
                            "   Najdluzej przed W: " + (zwezenie.NajdluzszeCzekanie / 1000.0).ToString("0.0") + " s";
        }

        // ZADANIE: F10 (pauza i wznowienie)
        // WYJASNIENIE: zatrzymuje zegar symulacji i usypia watki pojazdow (ZdarzeniePauzy)
        void PrzelaczPauze(object sender, RoutedEventArgs e)
        {
            if (zegar.Wstrzymany)
            {
                zegar.Wznow();
                pauza.Ustaw(false);
                PrzyciskPauza.Content = "Pauza";
            }
            else
            {
                pauza.Ustaw(true);
                zegar.Pauza();
                PrzyciskPauza.Content = "Wznow";
            }
        }

        // ZADANIE: F10 (mnoznik predkosci x1..x20 w trakcie dzialania)
        void ZmienMnoznik(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            zegar.Mnoznik = e.NewValue;
            if (TekstMnoznik != null) TekstMnoznik.Text = "x" + (int)e.NewValue;
        }

        // ZADANIE: F9 (przycisk Awaria)
        // WYJASNIENIE: watek UI tylko rysuje (F1), wiec awarie robi krotki osobny watek
        void ZrobAwarie(object sender, RoutedEventArgs e)
        {
            var w = new Thread(generator.Awaria);
            w.Name = "Awaria";
            w.Start();
        }

        // ZADANIE: F9 (wybor auta myszka)
        // WYJASNIENIE: szukam auta najblizej miejsca klikniecia (srodek auta, do 150 px).
        //              Samo oznaczenie robi krotki osobny watek - watek UI tylko rysuje (F1)
        void KliknietoMape(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            Point p = e.GetPosition(Plansza);
            long t = zegar.Teraz;
            string? najblizsze = null;
            double najmniej = 150;
            foreach (Pas pas in generator.Pasy.Values)
            {
                lock (pas.Zamek)
                {
                    foreach (Samochod s in pas.Auta)
                    {
                        var (x, y) = pas.Sciezka.Punkt(s.Pozycja(t) - s.Dlugosc / 2);
                        double d = Math.Sqrt((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y));
                        if (d < najmniej) { najmniej = d; najblizsze = s.Id; }
                    }
                }
            }
            if (najblizsze == null) return;
            string id = najblizsze;
            var w = new Thread(() => generator.UczynSzkodliwym(id));
            w.Name = "Szkodliwe";
            w.Start();
        }

        // ZADANIE: F9 (przycisk "Auto awaryjne")
        // WYJASNIENIE: zamowienie przekazuje krotki osobny watek - watek UI tylko rysuje (F1)
        void DodajAutoAwaryjne(object sender, RoutedEventArgs e)
        {
            var w = new Thread(generator.DodajAwaryjne);
            w.Name = "AutoAwaryjne";
            w.Start();
        }

        // ZADANIE: F12 (zakonczenie po limicie: wszystkie pojazdy zjechaly, Join, END, zamkniecie logu)
        // WYJASNIENIE: wola to watek generatora, gdy 50 aut wyjechalo i mapa jest pusta
        void KoniecSymulacji()
        {
            dyspozytor.ZakonczLagodnie();
            zwezenie.Zakoncz();
            foreach (PrzejazdKolejowy p in przejazdy.Values) p.Zakoncz();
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
            pauza.Zakoncz();
            dyspozytor.Zakoncz();
            zwezenie.Zakoncz();
            generator.Zakoncz();
            if (juzKoniec) return;
            foreach (PrzejazdKolejowy p in przejazdy.Values) p.Zakoncz();
            migawki.Zakoncz();
            logger.Zapisz("END", ",\"exited\":" + generator.Wyjechalo);
            logger.Zakoncz();
        }
    }
}