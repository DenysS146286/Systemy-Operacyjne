namespace Zad4
{
    internal class Zad4
    {
        // zasoby skrzyzowania: 0 = N, 1 = E, 2 = S, 3 = W
        static string[] nazwa = { "N", "E", "S", "W" };
        static object[] zasob = { new object(), new object(), new object(), new object() };

        static string tryb = "zakleszczenie";  // "zakleszczenie", "kolejnosc", "tryenter"
        static int postep = 0;                  // ile razy jakies auto przejechalo
        static int[] trzyma = { -1, -1, -1, -1 };  // ktory zasob trzyma auto i
        static int[] czeka = { -1, -1, -1, -1 };   // na ktory zasob czeka auto i
        static int wycofania = 0;
        static volatile bool koniec = false;

        static void Samochod(object? o)
        {
            int nr = (int)o!;
            int pierwszy = nr;            // skret w lewo: biore swoj wjazd...
            int drugi = (nr + 1) % 4;     // ...i nastepny
            Random rnd = new Random(nr);

            if (tryb == "kolejnosc")
            {
                // poprawka 1: zawsze najpierw zasob o mniejszym numerze
                if (drugi < pierwszy)
                {
                    int t = pierwszy; pierwszy = drugi; drugi = t;
                }
            }

            for (int przejazd = 0; przejazd < 5; przejazd++)
            {
                czeka[nr] = pierwszy;
                Monitor.Enter(zasob[pierwszy]);
                czeka[nr] = -1;
                trzyma[nr] = pierwszy;
                Thread.Sleep(50);

                czeka[nr] = drugi;
                if (tryb == "tryenter")
                {
                    // poprawka 2: czekam max 100 ms, jak sie nie uda - oddaje pierwszy i probuje od nowa
                    while (!Monitor.TryEnter(zasob[drugi], 100))
                    {
                        Interlocked.Increment(ref wycofania);
                        trzyma[nr] = -1;
                        Monitor.Exit(zasob[pierwszy]);
                        Thread.Sleep(rnd.Next(10, 50));  // losowa przerwa, zeby nie bylo livelocka
                        Monitor.Enter(zasob[pierwszy]);
                        trzyma[nr] = pierwszy;
                    }
                }
                else
                {
                    Monitor.Enter(zasob[drugi]);
                }
                czeka[nr] = -1;

                // przejazd przez skrzyzowanie
                Thread.Sleep(10);
                Interlocked.Increment(ref postep);

                Monitor.Exit(zasob[drugi]);
                Monitor.Exit(zasob[pierwszy]);
                trzyma[nr] = -1;
            }
        }

        // jesli przez 2 s nikt nie przejechal - zakleszczenie
        static void Straznik()
        {
            int ostatni = -1;
            while (!koniec)
            {
                Thread.Sleep(2000);
                int teraz = postep;
                if (!koniec && teraz == ostatni)
                {
                    Console.WriteLine("ZAKLESZCZENIE! Brak postepu przez 2 s:");
                    for (int i = 0; i < 4; i++)
                    {
                        string t = trzyma[i] >= 0 ? nazwa[trzyma[i]] : "-";
                        string c = czeka[i] >= 0 ? nazwa[czeka[i]] : "-";
                        Console.WriteLine("  Auto " + i + " trzyma " + t + ", czeka na " + c);
                    }
                    Environment.Exit(1);
                }
                ostatni = teraz;
            }
        }

        static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                tryb = args[0];
            }
            else
            {
                Console.Write("Tryb (zakleszczenie / kolejnosc / tryenter): ");
                tryb = Console.ReadLine()!;
            }
            Console.WriteLine("Tryb: " + tryb);

            Thread straznik = new Thread(Straznik);
            straznik.IsBackground = true;
            straznik.Start();

            Thread[] auta = new Thread[4];
            for (int i = 0; i < 4; i++)
            {
                auta[i] = new Thread(Samochod);
                auta[i].Start(i);
            }
            for (int i = 0; i < 4; i++) auta[i].Join();
            koniec = true;

            Console.WriteLine("Wszystkie auta przejechaly. Przejazdow: " + postep + ", wycofan: " + wycofania);
        }
    }
}
