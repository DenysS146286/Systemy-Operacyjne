# Ściąga: wymaganie -> gdzie w kodzie

Szukanie w VS: Ctrl+Shift+F i wpisać np. `T7`.

| Wymaganie | Co to znaczy | Gdzie |
|---|---|---|
| F1 | mapa w WPF, skalowanie, UI tylko rysuje | `MainWindow.xaml` (Viewbox), `MainWindow.RysujPojazdy` |
| F2 | samochody w obu kierunkach, za poprzednikiem, bez kolizji | `Samochod.Jedz`, `Pas`, `Generator.Pracuj` |
| F3 | nie wjeżdżaj, jeśli nie zjedziesz | `PrzejazdKolejowy.SprobujWjechac`, `Samochod.Wjedz` |
| F5 | automat przejazdu, światła, szlabany | `PrzejazdKolejowy.Steruj`, `MainWindow.RysujPrzejazdy` |
| F8 | zwężenie W | `Zwezenie.Wjedz`, `Zwezenie.Wyjedz` |
| F9 | awaria, auto awaryjne, wybór auta myszką (neon) | `Generator.UczynSzkodliwym`, `Samochod.BezpieczneNaAwarie`, `MainWindow.KliknietoMape` |
| F11 | konfiguracja JSON | `Konfiguracja`, `config.json` |
| F4 | pociągi, stała prędkość, czekają tylko przed semaforem | `Pociag`, `Dyspozytor.Pracuj` |
| F6 | w D najwyżej jeden pociąg | `Dyspozytor.KolizjaWD`, `OknoD` |
| F7 | linia jednotorowa | `Dyspozytor.LiniaZajeta` |
| F10 | panel: nakładka, pauza, mnożnik, liczniki | `MainWindow.PrzelaczNaklad`, `PrzelaczPauze`, `ZmienMnoznik`, `RysujLiczniki` |
| F12 | koniec: Join wszystkich wątków, END | `MainWindow.PrzyZamknieciu`, `*.Zakoncz()` |
| T1 | każdy pociąg osobny nazwany wątek + logger, dyspozytor | `Pociag.Uruchom`, `Logger`, `Dyspozytor` |
| T2 | własny bufor ograniczony, semafor FIFO i niesprawiedliwy | `BuforOgraniczony`, `Semafor`, `SemaforNiesprawiedliwy`, `ISemafor` |
| T4 | brak aktywnego czekania, tylko `Monitor.Wait` | `BuforOgraniczony`, `Dyspozytor`, `Migawki` |
| T5 | osobne blokady, hierarchia | `docs/dokument_projektowy.md` rozdz. 4 |
| T6 | zegar z pauzą i mnożnikiem, pozycja pociągu z czasu | `ZegarSymulacji`, `Pociag.Przod` |
| T7 | jeden wątek loggera, bufor, czas niemalejący | `Logger.Zapisz`, `Logger.Pracuj` |
| T8 | spójna migawka | `Logger.Zapisz(ev, Func)`, `Migawki.PolaSnap` |
| R00 | log poprawny, czas niemalejący | `Logger.Zapisz` (lock `kolejnosc`) |
| R09 | jeden pociąg w D | `Dyspozytor.KolizjaWD` |
| R10 | jednotorowość | `Dyspozytor.LiniaZajeta` |
| R11 | stała prędkość pociągu | `Pociag.Przod` (wzór z czasu) |
| R16 | SNAP co <= 250 ms | `Migawki.Pracuj` (co 50 ms), `Logger.DopiszZalegleMigawki` (dopisuje brakujące) |
| R03 | auto wjeżdża tylko przy OPEN | `PrzejazdKolejowy.SprobujWjechac` |
| R04 | CLOSING tylko przy pustej strefie | `PrzejazdKolejowy.Steruj` (`auta.Count == 0`) |
| R05 | pociąg wjeżdża tylko przy CLOSED | `Dyspozytor` (plan 7 s), `PrzejazdKolejowy.PociagWjezdza` |
| R06 | kolejność stanów i minimalne czasy | `PrzejazdKolejowy.Steruj` (WARN_MS, SZLABAN_MS) |
| R07 | przejazd zamknięty bez pociągu najwyżej 12 s | WARN 7 s przed pociągiem; `Anuluj` |
| R08 | auto w strefie najwyżej 9 s | miejsce za strefą (`Samochod.Wjedz`) |
| R12 | W: jeden kierunek, max 3 | `Zwezenie.Wjedz` |
| R13 | W: seria i brak zagłodzenia | `Zwezenie.Wjedz` (SERIA = 2) |
| R01 | brak kolizji aut (odstęp >= 150 + 20) | `Samochod.Jedz` (granica) |
| R02 | auto nie cofa się, prędkość <= vmax | `Samochod.Pozycja` |
| R14 | >= 10 aut naraz | `Generator` (maksAut = 15; drugi wjazd, gdy pierwszy zajęty) |
| R15 | END, >= 50 aut wyjechało | `Generator.Pracuj`, `MainWindow.KoniecSymulacji` |

## Najczęstsze pytania na obronie

- **Zagłodzenie?** Wątek czeka w nieskończoność, bo inni ciągle go wyprzedzają. U nas: semafor FIFO (bilety)
  i zwężenie W (seria max 2, pierwszeństwo dla czekającej strony).
- **Inwersja priorytetów?** Wątek o wysokim priorytecie czeka na blokadę trzymaną przez wątek o niskim
  priorytecie, a ten nie dostaje procesora. U nas wątek migawek ma wyższy priorytet, ale bierze blokady
  tylko na krótko (odczyt pozycji), więc długo nie czeka.
- **Sekcja krytyczna?** Kawałek kodu, który w danej chwili może wykonywać tylko jeden wątek
  (u nas: wszystko w `lock`).

- **Dlaczego `while`, a nie `if` przy `Monitor.Wait`?** Po obudzeniu trzeba jeszcze raz sprawdzić warunek,
  bo ktoś mógł go zmienić albo obudzenie było bez powodu.
- **Dlaczego `lock`, a nie `Interlocked`?** `Interlocked` zmienia jedną zmienną; tu kilka kroków musi
  się wykonać razem (sprawdź, czekaj, włóż, obudź).
- **Co robi `Join`?** Czeka, aż wątek się skończy. Bez niego program mógłby się zamknąć, zanim logger
  zapisze END.
- **Jak nie ma zakleszczenia?** Stała kolejność blokad (rozdz. 4 dokumentu) - nie ma czekania cyklicznego.
- **Monitor a semafor?** Monitor = blokada + czekanie na warunek (`Wait/Pulse`). Semafor = licznik
  pozwoleń. Nasz `Semafor` jest zbudowany na monitorze: licznik `wolne` + bilety FIFO.
- **Semafor sprawiedliwy a niesprawiedliwy?** Sprawiedliwy (FIFO): wchodzi ten, kto czeka najdłużej
  (bilety). Niesprawiedliwy: miejsce bierze ten, kto pierwszy złapie blokadę - może to być wątek,
  który dopiero przyszedł; `Pulse` budzi dowolny wątek. Prostszy i szybszy, ale możliwe zagłodzenie.
- **Dlaczego semafor jest sprawiedliwy?** Każdy dostaje bilet z rosnącym numerem i wchodzi dopiero,
  gdy obsługiwany jest jego numer - jak kolejka u lekarza, nikt nie wepchnie się przed innych.
