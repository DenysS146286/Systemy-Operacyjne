namespace Przejazd
{
    // ZADANIE: T2 (semafor: wspolny interfejs dla wersji sprawiedliwej i niesprawiedliwej)
    // WYJASNIENIE: Generator nie wie, ktora wersje dostal - wybiera ja config.json ("semafor")
    public interface ISemafor
    {
        bool Czekaj();   // bierze jedno miejsce (czeka, gdy brak); false = semafor zamkniety
        void Zwolnij();  // oddaje jedno miejsce
        void Zamknij();  // koniec programu - budzi wszystkich czekajacych
    }
}
