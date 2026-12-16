using System.IO;
using System.Text.Json;

namespace Przejazd
{
    // ZADANIE: F11 (konfiguracja w pliku JSON: mapa, ziarno, obciazenie)
    // WYJASNIENIE: to samo ziarno daje ten sam ciag losowan (czasy, predkosci, dlugosci)
    public class Konfiguracja
    {
        public int mapa { get; set; } = 7;
        public int ziarno { get; set; } = 1;
        public int maksAut { get; set; } = 15;   // ile aut naraz (min. 10, max. 40)
        public int cel { get; set; } = 50;       // po tylu wyjazdach koniec
        public double mnoznik { get; set; } = 1;
        public string semafor { get; set; } = "fifo";   // "fifo" (sprawiedliwy) albo "niesprawiedliwy"

        public static Konfiguracja Wczytaj(string plik)
        {
            if (!File.Exists(plik)) return new Konfiguracja();
            Konfiguracja k = JsonSerializer.Deserialize<Konfiguracja>(File.ReadAllText(plik)) ?? new Konfiguracja();
            k.maksAut = Math.Clamp(k.maksAut, 10, 40);
            return k;
        }
    }
}
