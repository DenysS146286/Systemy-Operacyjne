# Dokument projektowy - Przejazd kolejowy 2.0, mapa 7

Wersja dokumentu: v2 (etap K2). Autor: Denys Sydoruk.

## 1. Mapa 7 i geometria

Geometria jest w `Przejazd/mapa.json`, w pikselach pliku `mapa_7.png` (4267 x 3200).
Zmierzono ją skryptem `narzedzia/buduj_mape.py`: biała przerywana linia na środku drogi wyznacza
oś jezdni (3 proste odcinki i 2 półokręgi), środek pasa leży 83 px od osi (1/4 szerokości drogi 333 px).

| Ścieżka | Co to jest | Długość [px] |
|---|---|---|
| A | pas kierunku A: wjazd lewa krawędź (górny odcinek), wyjazd prawa krawędź (dolny) | 11035.8 |
| B | pas kierunku B, odwrotnie | 10901.1 |
| LH | oś toru poziomego, y = 2270, od x = -1000 do x = 5267 | 6267.0 |
| LV | oś toru pionowego, x = 192, od y = -1000 do y = 4200 | 5200.0 |

Pozycja każdego pojazdu to `s` - długość łuku w px od początku jego ścieżki.
Tory zaczynają się 1000 px przed mapą, żeby pociąg mógł czekać na semaforze poza widocznym obszarem.

Strefy (przedziały `s`):

| Strefa | A | B | LH | LV |
|---|---|---|---|---|
| V1 (przejazd LV x droga, górny odcinek) | 94.0 - 290.1 | 10611.0 - 10807.1 | - | 1778.0 - 2150.0 |
| H1 (przejazd LH x droga, lewy zakręt) | 6861.0 - 7057.6 | 3715.3 - 3915.6 | 1364.2 - 1734.3 | - |
| D (skrzyżowanie torów) | - | - | 1094.2 - 1290.2 | 3172.0 - 3368.0 |
| W (zwężenie, środkowy odcinek) | 4585.0 - 5885.0 | 4555.8 - 5853.8 | - | - |
| widoczny odcinek toru | - | - | 1000.2 - 5266.8 | 1000.0 - 4200.0 |

Strefa przejazdu obejmuje torowisko (oś +- 79 px) z marginesem 20 px.
Semafory wjazdowe: LH `+` s = 950.2, `-` s = 5316.8; LV `+` s = 950.0, `-` s = 4250.0 (50 px poza mapą).

## 2. Wątki

| Wątek | Klasa | Ile |
|---|---|---|
| UI (tylko rysuje, `CompositionTarget.Rendering`) | `MainWindow` | 1 |
| Logger | `Logger` | 1 |
| Migawki SNAP | `Migawki` | 1 |
| Dyspozytor pociągów | `Dyspozytor` | 1 |
| Pociąg | `Pociag` | po jednym na pociąg, nazwa = id (`T1`, `T2`, ...) |
| Generator samochodów | `Generator` | 1 |
| Samochód | `Samochod` | po jednym na samochód, nazwa = id (`C1`, `C2`, ...) |

## 3. Zasoby współdzielone i monitory

| Zasób | Chroniony przez | Kto używa |
|---|---|---|
| kolejka zdarzeń logu | `BuforOgraniczony.zamek` | wszyscy producenci, wątek Logger |
| kolejność wstawiania do logu (czas niemalejący) | `Logger.kolejnosc` | wszyscy, którzy logują |
| czas symulacji, mnożnik, pauza | `ZegarSymulacji.zamek` | wszyscy |
| lista pociągów na mapie, okna czasu w D, zajętość linii | `Dyspozytor.Zamek` | Dyspozytor, Pociąg (wyjazd), Migawki, UI |
| flaga końca wątku migawek | `Migawki.zamek` | Migawki, wątek zamykający |
| pas A: lista aut i ich pozycje | `Pas.Zamek` (pas A) | samochody na A, Generator, Migawki, UI |
| pas B: lista aut i ich pozycje | `Pas.Zamek` (pas B) | samochody na B, Generator, Migawki, UI |
| liczniki aut (utworzone, na mapie, wyjechały), flaga końca | `Generator.zamek` | Generator, samochody |
| wolne miejsca na mapie (maks. 15 aut) | `Semafor.zamek` | Generator, samochody |

Nie ma jednej globalnej blokady całej symulacji (T5).

## 4. Hierarchia blokad i brak zakleszczenia

Blokady zakładamy tylko w tej kolejności (z lewej do prawej):

    Logger.kolejnosc  ->  Dyspozytor.Zamek  ->  ZegarSymulacji.zamek
    Logger.kolejnosc  ->  Pas.Zamek (A, potem B, nigdy dwa naraz)  ->  Generator.zamek
    Logger.kolejnosc  ->  BuforOgraniczony.zamek
    Semafor.zamek - liść (trzymając go, nie bierzemy innych blokad)

- `Migawki` buduje SNAP wewnątrz `Logger.kolejnosc` i tam bierze `Dyspozytor.Zamek` (lista pociągów).
- `Dyspozytor` nigdy nie woła loggera, trzymając `Dyspozytor.Zamek`: decyzję podejmuje pod blokadą,
  a `TRAIN_SPAWN` zapisuje już po jej zwolnieniu.
- `Pociag` loguje, nie trzymając żadnej blokady.
- `Samochod` trzyma `Pas.Zamek` przy ruchu i tam sprawdza flagę końca (`Generator.zamek`);
  `CAR_EXIT` loguje już bez blokady.
- `Generator` loguje `CAR_SPAWN` bez blokady pasa, a dopiero potem dopisuje auto do pasa
  (wjazd zostaje wolny, bo tylko generator dodaje auta).
- `ZegarSymulacji.zamek` i `BuforOgraniczony.zamek` są liśćmi: trzymając je, nie bierzemy innych blokad.

Ponieważ wszystkie wątki biorą blokady w jednej, stałej kolejności, nie da się utworzyć cyklu
czekających wątków. Łamiemy warunek Coffmana **czekanie cykliczne**, więc zakleszczenie nie jest możliwe.

## 5. Dopuszczanie pociągu do wjazdu

Pociąg nie może zwolnić na mapie (F4, R11), więc wszystko jest sprawdzane przed semaforem.
Dyspozytor wpuszcza pociąg w chwili `t`, tylko gdy:

1. **linia jest wolna** - na danej linii nie ma żadnego innego pociągu (F7, R10). To najprostsza
   wersja jednotorowości: nie ma przeciwnych kierunków ani nachodzenia na siebie;
2. **okno czasu w D nie koliduje** z oknem pociągu na drugiej linii, z zapasem 1000 ms (F6, R09).

Okno w D liczymy od razu, bo prędkość jest stała:

    od  = t + (odległość od semafora do początku D) / v
    do  = od + (długość D + długość pociągu) / v

Jeśli warunki nie są spełnione, dyspozytor czeka `Monitor.Wait(Zamek, 20)` (bez aktywnego czekania, T4)
i sprawdza ponownie; budzi go też `PulseAll` przy wyjeździe pociągu.

### Obliczenia dla mapy 7

Długość D na obu torach: 196 px. Pociąg: v = 250 - 450 px/s, długość 600 - 900 px.

| | najkrócej | najdłużej |
|---|---|---|
| czas zajęcia D = (196 + długość) / v | (196 + 600) / 450 = 1.77 s | (196 + 900) / 250 = 4.38 s |

Czas jazdy od semafora do początku D:

| Linia, kierunek | odległość [px] | czas przy 450 px/s | czas przy 250 px/s |
|---|---|---|---|
| LH `+` | 1094.2 - 950.2 = 144.0 | 0.32 s | 0.58 s |
| LH `-` | 5316.8 - 1290.2 = 4026.6 | 8.95 s | 16.11 s |
| LV `+` | 3172.0 - 950.0 = 2222.0 | 4.94 s | 8.89 s |
| LV `-` | 4250.0 - 3368.0 = 882.0 | 1.96 s | 3.53 s |

Okna liczone są od chwili wpuszczenia, więc pociąg czeka przed semaforem najwyżej do końca okna
pociągu z drugiej linii (maks. ok. 16.1 + 4.4 + 1 s). Nie ma zagłodzenia: każdy pociąg z drugiej linii
w końcu wyjeżdża, a nowe pociągi powstają dopiero po wpuszczeniu poprzedniego.

## 6. Samochody

- Pas ma listę aut w kolejności (pierwsze = najdalej). Kolejność się nie zmienia, więc nie ma wyprzedzania.
- Krok ruchu (co 10 ms, pod `Pas.Zamek`): nowa pozycja = poprzednia + vmax * czas,
  ale nie dalej niż **granica = tył poprzednika - 20 px** (R01). Potem `PulseAll` - auto za mną może ruszyć.
- Gdy auto stoi (doszło do granicy), czeka w `Monitor.Wait(Pas.Zamek)`, aż poprzednik ruszy
  albo wyjedzie - bez aktywnego czekania (T4).
- Generator: najwyżej 15 aut naraz (`Semafor`), nowe auto tylko gdy ostatnie auto na pasie odjechało
  od wjazdu co najmniej 150 + 20 px. Po wyjeździe 50 aut: `STOP_SPAWN`, czekanie aż mapa będzie pusta
  (także pociągi), `Join` wszystkich wątków, `END`.
- **Brak zagłodzenia:** `Semafor` jest FIFO (bilety), więc nikt nie czeka w nieskończoność na miejsce;
  na pasie auto czeka tylko na poprzednika, który zawsze w końcu jedzie dalej albo wyjeżdża.

## 7. Log i migawki

- Log JSON Lines pisze jeden wątek `Logger` (T7). Producenci wkładają gotowe linie do
  `BuforOgraniczony<string>` (pojemność 1000); gdy bufor jest pełny, producent czeka w `Monitor.Wait`,
  zdarzenia nie giną.
- **Czas niemalejący (R00):** w `Logger.Zapisz` odczyt czasu i wstawienie do bufora są pod jedną
  blokadą `kolejnosc`, więc kolejność w pliku jest taka jak kolejność odczytu czasu.
- **Spójna migawka (T8):** SNAP jest budowany pod `Logger.kolejnosc` funkcją, która dostaje dokładnie ten
  sam czas `t`, który trafia do linii. Pozycja pociągu to wzór od `t`, a listę pociągów czytamy pod
  `Dyspozytor.Zamek`, więc wszystkie pozycje są z tej samej chwili.
  Pozycja samochodu w migawce: od ostatniej aktualizacji auto jedzie z vmax, ale nie dalej niż granica,
  wszystko liczone dla tego samego `t` (pas czytamy pod `Pas.Zamek`). Jeśli auto zdążyło się
  zaktualizować już po odczycie `t`, bierzemy jego poprzedni odcinek ruchu.
- **Regularność (R16):** wątek migawek śpi `Monitor.Wait` maks. 20 ms realnych, podzielone przez mnożnik.
  Program ustawia timer systemu na 1 ms (`timeBeginPeriod`), a wątek migawek ma wyższy priorytet.

## 8. Znalezione błędy współbieżności

| # | Objaw | Przyczyna | Poprawka | Commit |
|---|---|---|---|---|
| 1 | przy x20 przerwy między SNAP ok. 300 ms (R16) | Windows budzi wątki co ok. 15.6 ms, przy x20 to ok. 310 ms symulacji | `timeBeginPeriod(1)` + wyższy priorytet wątku migawek | (uzupełnić po commicie) |
| 2 | rzadko prędkość auta w migawce > vmax (R02) | auto aktualizowało pozycję między odczytem czasu migawki a odczytem pasu - migawka widziała pozycję "z przyszłości" | migawka liczy pozycję z poprzedniego odcinka ruchu, gdy `t` jest sprzed ostatniej aktualizacji | (uzupełnić po commicie) |
| 3 | | | | |
