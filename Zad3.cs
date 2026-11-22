namespace Zad3
{
    internal class Zad3
    {
        const int ODCINKI = 20;
        const int AUTA = 10;

        static object[] odcinek = new object[ODCINKI];  // blokada na kazdy odcinek
        static int[] pozycja = new int[AUTA];             // na ktorym odcinku jest auto (-1 = nie wyjechalo, 20 = dojechalo)
        static object stan = new object();                // pilnuje tablicy pozycja
        static bool zlaKolejnosc = false;                 // true = najpierw zwalnia, potem zajmuje
        static volatile bool koniec = false;
        static int naruszenia = 0;

        static void UstawPozycje(int auto, int p)
        {
            lock (stan) { pozycja[auto] = p; }
        }

        static void Samochod(object? o)
        {
            int nr = (int)o!;
            Random rnd = new Random(nr);

            Monitor.Enter(odcinek[0]);
            UstawPozycje(nr, 0);
            for (int k = 0; k < ODCINKI - 1; k++)
            {
                Thread.Sleep(rnd.Next(5, 31));  // jazda po odcinku k
                if (!zlaKolejnosc)
                {
                    // dobrze: reka za reka - najpierw nastepny, potem zwalniam biezacy
                    Monitor.Enter(odcinek[k + 1]);
                    try
                    {
                        UstawPozycje(nr, k + 1);
                    }
                    finally
                    {
                        Monitor.Exit(odcinek[k]);
                    }
                }
                else
                {
                    // zle: najpierw zwalniam, potem zajmuje nastepny
                    Monitor.Exit(odcinek[k]);
                    Monitor.Enter(odcinek[k + 1]);
                    UstawPozycje(nr, k + 1);
                }
            }
            Thread.Sleep(rnd.Next(5, 31));
            UstawPozycje(nr, ODCINKI);
            Monitor.Exit(odcinek[ODCINKI - 1]);
        }

        // co 10 ms sprawdza: auto i nie moze byc na tym samym albo dalszym odcinku niz auto i-1
        static void Kontrola()
        {
            while (!koniec)
            {
                lock (stan)  // czytam cala tablice naraz, zeby nie zlapac polowy zmiany
                {
                    for (int i = 1; i < AUTA; i++)
                    {
                        bool obaNaDrodze = pozycja[i] >= 0 && pozycja[i - 1] < ODCINKI;
                        if (obaNaDrodze && pozycja[i] >= pozycja[i - 1])
                            naruszenia++;
                    }
                }
                Thread.Sleep(10);
            }
        }

        static void Main(string[] args)
        {
            string odp;
            if (args.Length > 0)
            {
                odp = args[0];
            }
            else
            {
                Console.Write("Wersja (dobrze / zle): ");
                odp = Console.ReadLine()!;
            }
            zlaKolejnosc = odp == "zle";
            for (int i = 0; i < ODCINKI; i++) odcinek[i] = new object();
            for (int i = 0; i < AUTA; i++) pozycja[i] = -1;

            Thread kontrola = new Thread(Kontrola);
            kontrola.Start();

            Thread[] auta = new Thread[AUTA];
            for (int i = 0; i < AUTA; i++)
            {
                auta[i] = new Thread(Samochod);
                auta[i].Start(i);
                Thread.Sleep(20);  // start co 20 ms
            }
            for (int i = 0; i < AUTA; i++) auta[i].Join();

            koniec = true;
            kontrola.Join();
            Console.WriteLine("Tryb: " + (zlaKolejnosc ? "najpierw zwalnia (zle)" : "reka za reka (dobrze)"));
            Console.WriteLine("Naruszenia: " + naruszenia);
        }
    }
}
