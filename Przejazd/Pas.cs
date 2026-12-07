using System.Threading;

namespace Przejazd
{
    // ZADANIE: T5, F2 (kazdy pas ma wlasny monitor; samochody jada jeden za drugim)
    // WYJASNIENIE: pas to sciezka (A albo B) i lista samochodow w kolejnosci: pierwszy na liscie
    //              jest najdalej, ostatni dopiero wjechal. Wyprzedzanie jest niemozliwe, bo kolejnosc
    //              na liscie sie nie zmienia
    public class Pas
    {
        public object Zamek = new object();
        public Sciezka Sciezka;
        public List<Samochod> Auta = new List<Samochod>();

        public Pas(Sciezka sciezka)
        {
            Sciezka = sciezka;
        }

        // WYJASNIENIE: auto przed danym autem (null, gdy jest pierwsze). Wolac pod Zamek
        public Samochod? Poprzednik(Samochod s)
        {
            int i = Auta.IndexOf(s);
            return i > 0 ? Auta[i - 1] : null;
        }

        // WYJASNIENIE: ostatnie auto na pasie (to, ktore najblizej wjazdu). Wolac pod Zamek
        public Samochod? Ostatni()
        {
            return Auta.Count > 0 ? Auta[Auta.Count - 1] : null;
        }
    }
}
