using System.Windows;

namespace Przejazd
{
    public partial class MainWindow : Window
    {
        // ZADANIE: T6, T7 (jeden zegar i jeden logger na cala symulacje)
        // WYJASNIENIE: tworze je raz, potem przekazuje innym watkom
        ZegarSymulacji zegar = new ZegarSymulacji();
        Logger logger;
        Migawki migawki;

        public MainWindow()
        {
            InitializeComponent();

            // ZADANIE: R00, L3 (pierwsze zdarzenie CONFIG z mapa, ziarnem i wersja)
            // WYJASNIENIE: walidator wymaga, zeby log zaczynal sie od CONFIG
            logger = new Logger(zegar, "symulacja.jsonl");
            logger.Zapisz("CONFIG", ",\"map\":7,\"seed\":1,\"version\":\"0.1.0\"");

            migawki = new Migawki(zegar, logger);
            Closing += PrzyZamknieciu;
        }

        // ZADANIE: F12 (zamkniecie okna konczy program poprawnie)
        // WYJASNIENIE: ostatnie zdarzenie END, potem czekam az logger zapisze wszystko
        void PrzyZamknieciu(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            migawki.Zakoncz();
            logger.Zapisz("END", ",\"exited\":0");
            logger.Zakoncz();
        }
    }
}