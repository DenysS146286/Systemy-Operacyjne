using System.IO;
using System.Text.Json;

namespace Przejazd
{
    // ZADANIE: rozdz. 2.1 (geometria mapy w pliku mapa.json)
    // WYJASNIENIE: tak wyglada jedna sciezka w pliku - JsonSerializer sam wpisze dane do tych pol
    public class SciezkaDane
    {
        public double[][] punkty { get; set; } = [];
        public Dictionary<string, double[]> strefy { get; set; } = new();
        public Dictionary<string, double>? stop { get; set; }
        public Dictionary<string, double>? semafor { get; set; }
    }

    // ZADANIE: rozdz. 2.1
    // WYJASNIENIE: caly plik: numer mapy i sciezki A, B (pasy) oraz LH, LV (tory)
    public class MapaDane
    {
        public int mapa { get; set; }
        public Dictionary<string, SciezkaDane> sciezki { get; set; } = new();
    }

    // ZADANIE: rozdz. 2.1 (pozycja to s - dlugosc luku w px od poczatku sciezki)
    // WYJASNIENIE: sciezka to lamana (punkty polaczone odcinkami). Dla kazdego punktu licze,
    //              ile px jest od poczatku (S), a potem z dowolnego s umiem wyliczyc (x, y)
    public class Sciezka
    {
        public string Nazwa;
        public double[] X, Y, S;
        public double Dlugosc;
        public Dictionary<string, double[]> Strefy;
        public Dictionary<string, double> Stop;
        public Dictionary<string, double> Semafor;

        public Sciezka(string nazwa, SciezkaDane d)
        {
            Nazwa = nazwa;
            int n = d.punkty.Length;
            X = new double[n];
            Y = new double[n];
            S = new double[n];
            for (int i = 0; i < n; i++)
            {
                X[i] = d.punkty[i][0];
                Y[i] = d.punkty[i][1];
                if (i > 0)
                {
                    double dx = X[i] - X[i - 1], dy = Y[i] - Y[i - 1];
                    S[i] = S[i - 1] + Math.Sqrt(dx * dx + dy * dy);  // Pitagoras
                }
            }
            Dlugosc = S[n - 1];
            Strefy = d.strefy;
            Stop = d.stop ?? new Dictionary<string, double>();
            Semafor = d.semafor ?? new Dictionary<string, double>();
        }

        // ZADANIE: F1, F2, F4 (pojazd rysowany w miejscu s na sciezce)
        // WYJASNIENIE: szukam odcinka, na ktorym lezy s, i ide po nim proporcjonalnie (t od 0 do 1)
        public (double x, double y) Punkt(double s)
        {
            if (s <= 0) return (X[0], Y[0]);
            for (int i = 1; i < S.Length; i++)
            {
                if (s <= S[i])
                {
                    double t = (s - S[i - 1]) / (S[i] - S[i - 1]);
                    return (X[i - 1] + (X[i] - X[i - 1]) * t, Y[i - 1] + (Y[i] - Y[i - 1]) * t);
                }
            }
            return (X[X.Length - 1], Y[Y.Length - 1]);
        }
    }

    public static class Mapa
    {
        // ZADANIE: rozdz. 2.1
        // WYJASNIENIE: czytam plik i z kazdej sciezki w pliku robie obiekt Sciezka
        public static Dictionary<string, Sciezka> Wczytaj(string plik)
        {
            MapaDane dane = JsonSerializer.Deserialize<MapaDane>(File.ReadAllText(plik))!;
            var wynik = new Dictionary<string, Sciezka>();
            foreach (var para in dane.sciezki)
                wynik[para.Key] = new Sciezka(para.Key, para.Value);
            return wynik;
        }
    }
}