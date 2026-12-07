# Ściąga: wymaganie -> gdzie w kodzie

Szukanie w VS: Ctrl+Shift+F i wpisać np. `T7`.

| Wymaganie | Co to znaczy | Gdzie |
|---|---|---|
| F1 | mapa w WPF, skalowanie, UI tylko rysuje | `MainWindow.xaml` (Viewbox), `MainWindow.RysujPojazdy` |
| F2 | samochody w obu kierunkach, za poprzednikiem, bez kolizji | `Samochod.Jedz`, `Pas`, `Generator.Pracuj` |
| F4 | pociągi, stała prędkość, czekają tylko przed semaforem | `Pociag`, `Dyspozytor.Pracuj` |
| F6 | w D najwyżej jeden pociąg | `Dyspozytor.KolizjaWD`, `OknoD` |
| F7 | linia jednotorowa | `Dyspozytor.LiniaZajeta` |
| F10 | nakładka diagnostyczna (przycisk) | `MainWindow.PrzelaczNaklad`, `RysujNaklad` |
| F12 | koniec: Join wszystkich wątków, END | `MainWindow.PrzyZamknieciu`, `*.Zakoncz()` |
| T1 | każdy pociąg osobny nazwany wątek + logger, dyspozytor | `Pociag.Uruchom`, `Logger`, `Dyspozytor` |
| T2 | własny bufor ograniczony i semafor FIFO | `BuforOgraniczony`, `Semafor` |
| T4 | brak aktywnego czekania, tylko `Monitor.Wait` | `BuforOgraniczony`, `Dyspozytor`, `Migawki` |
| T5 | osobne blokady, hierarchia | `docs/dokument_projektowy.md` rozdz. 4 |
| T6 | zegar z pauzą i mnożnikiem, pozycja pociągu z czasu | `ZegarSymulacji`, `Pociag.Przod` |
| T7 | jeden wątek loggera, bufor, czas niemalejący | `Logger.Zapisz`, `Logger.Pracuj` |
| T8 | spójna migawka | `Logger.Zapisz(ev, Func)`, `Migawki.PolaSnap` |
| R00 | log poprawny, czas niemalejący | `Logger.Zapisz` (lock `kolejnosc`) |
| R09 | jeden pociąg w D | `Dyspozytor.KolizjaWD` |
| R10 | jednotorowość | `Dyspozytor.LiniaZajeta` |
| R11 | stała prędkość pociągu | `Pociag.Przod` (wzór z czasu) |
| R16 | SNAP co <= 250 ms | `Migawki.Pracuj` (co 100 ms) |
| R01 | brak kolizji aut (odstęp >= 150 + 20) | `Samochod.Jedz` (granica) |
| R02 | auto nie cofa się, prędkość <= vmax | `Samochod.Pozycja` |
| R14 | >= 10 aut naraz | `Generator` (MAKS_AUT = 15) |
| R15 | END, >= 50 aut wyjechało | `Generator.Pracuj`, `MainWindow.KoniecSymulacji` |

## Najczęstsze pytania na obronie

- **Dlaczego `while`, a nie `if` przy `Monitor.Wait`?** Po obudzeniu trzeba jeszcze raz sprawdzić warunek,
  bo ktoś mógł go zmienić albo obudzenie było bez powodu.
- **Dlaczego `lock`, a nie `Interlocked`?** `Interlocked` zmienia jedną zmienną; tu kilka kroków musi
  się wykonać razem (sprawdź, czekaj, włóż, obudź).
- **Co robi `Join`?** Czeka, aż wątek się skończy. Bez niego program mógłby się zamknąć, zanim logger
  zapisze END.
- **Jak nie ma zakleszczenia?** Stała kolejność blokad (rozdz. 4 dokumentu) - nie ma czekania cyklicznego.
- **Monitor a semafor?** Monitor = blokada + czekanie na warunek (`Wait/Pulse`). Semafor = licznik
  pozwoleń. Nasz `Semafor` jest zbudowany na monitorze: licznik `wolne` + bilety FIFO.
- **Dlaczego semafor jest sprawiedliwy?** Każdy dostaje bilet z rosnącym numerem i wchodzi dopiero,
  gdy obsługiwany jest jego numer - jak kolejka u lekarza, nikt nie wepchnie się przed innych.
