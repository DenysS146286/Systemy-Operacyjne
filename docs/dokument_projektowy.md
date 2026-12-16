# Dokument projektowy - Przejazd kolejowy 2.0, mapa 7

Wersja dokumentu: v5 (wersja programu 1.1.0). Autor: Denys Sydoruk.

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
| W (zwężenie, środkowy odcinek) | 4325.1 - 6106.7 | 4407.8 - 6055.8 | - | - |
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
| Sterownik przejazdu | `PrzejazdKolejowy` | 2 (`Sterownik-H1`, `Sterownik-V1`) |
| Awaria (krótki) | `Generator.Awaria` | po jednym na kliknięcie |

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
| przejazd H1: stan, auta i pociągi w strefie, rezerwacja | `PrzejazdKolejowy.Zamek` (H1) | sterownik H1, auta, pociągi LH, dyspozytor |
| przejazd V1: jw. | `PrzejazdKolejowy.Zamek` (V1) | sterownik V1, auta, pociągi LV, dyspozytor |
| zwężenie W: kierunek, liczba aut, seria, czekający | `Zwezenie.Zamek` | auta A i B |
| pauza | `ZdarzeniePauzy.zamek` | auta, pociągi, przycisk Pauza |

Nie ma jednej globalnej blokady całej symulacji (T5).

## 4. Hierarchia blokad i brak zakleszczenia

Blokady zakładamy tylko w tej kolejności (z lewej do prawej):

    PrzejazdKolejowy.Zamek  ->  Logger.kolejnosc
    Zwezenie.Zamek          ->  Logger.kolejnosc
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
- Przejazd i zwężenie zapisują zdarzenia (XING, ENTER, LEAVE, W_WAIT) pod swoją blokadą, żeby kolejność
  w logu zgadzała się ze stanem. Dlatego auto **nigdy** nie woła przejazdu ani zwężenia, trzymając
  `Pas.Zamek` (inaczej: Pas -> Przejazd -> Logger -> Pas = cykl). Auto najpierw puszcza pas, potem pyta.
- Dyspozytor pyta przejazd (`NajwczesniejszeOstrzezenie`, `Rezerwuj`), nie trzymając `Dyspozytor.Zamek`.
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

## 6. Przejazdy H1 i V1

### Diagram stanów przejazdu

    OPEN --(nadszedł czas rezerwacji)--> WARN --(>= 3 s i strefa pusta)--> CLOSING
      ^                                                                       |
      |                                                                   (>= 1,5 s)
      |                                                                       v
    OPEN <--(>= 1,5 s)-- OPENING <--(pociąg zjechał, brak rezerwacji)-- CLOSED

Sterownik (osobny wątek) co ok. 20 ms (`Monitor.Wait(Zamek, 20)`) sprawdza, czy pora na następny stan.
Każda zmiana: zapis `XING` pod blokadą i `PulseAll` (budzi auta czekające przed przejazdem).

### Dopuszczenie pociągu (z przejazdem)

    pociąg gotowy --> czeka, aż linia wolna --> plan tA:
         ostrzegaj = najwcześniej(tA + dojazd do przejazdu - 7 s)     (auta muszą zjechać)
         tA = ostrzegaj + 7 s - dojazd
         przesuń tA, jeśli okno w D koliduje z drugą linią   (powtarzaj, aż oba OK)
    --> Rezerwuj(ostrzegaj) --> czekaj do tA przed semaforem --> TRAIN_SPAWN, jazda

- WARN zaczyna się **7 s** przed dojazdem pociągu: 3 s WARN + 1,5 s CLOSING + 2,5 s zapasu.
  Pociąg wjeżdża przy CLOSED (R05), a od WARN do wjazdu pociągu mija 7 s < 12 s (R07).
- Czas jazdy od semafora do strefy przejazdu bywa krótszy niż 7 s - wtedy pociąg czeka przed
  semaforem, a przejazd już ostrzega:

| Linia, kierunek | do przejazdu [px] | przy 450 px/s | przy 250 px/s |
|---|---|---|---|
| LH `+` -> H1 | 1364.2 - 950.2 = 414.0 | 0.92 s | 1.66 s |
| LH `-` -> H1 | 5316.8 - 1734.3 = 3582.5 | 7.96 s | 14.33 s |
| LV `+` -> V1 | 1778.0 - 950.0 = 828.0 | 1.84 s | 3.31 s |
| LV `-` -> V1 | 4250.0 - 2150.0 = 2100.0 | 4.67 s | 8.40 s |

### Dopuszczenie samochodu ("nie wjeżdżaj, jeśli nie zjedziesz", F3)

Auto staje na linii zatrzymania (10 px przed strefą) i wjeżdża tylko, gdy jednocześnie:

1. za strefą jest miejsce na całe auto: tył poprzednika >= koniec strefy + 150 + 20 px
   (korek ani awaria dalej nie uwięzi auta na torach);
2. przejazd jest OPEN i nie ma w nim pociągu;
3. auto zjedzie co najmniej 1 s przed planowanym CLOSING (= WARN + 3 s).

Najdłuższa strefa przejazdu dla aut: H1 na pasie B, 200.3 px. Najgorszy czas opuszczenia
(najwolniejsze auto, k = 1, 50 px/s): (200.3 + 10 + 150) / 50 = **7.2 s** (+0,5 s zapasu) < 9 s (R08).

## 7. Zwężenie W

### Diagram stanów

    PUSTE --(wjazd A)--> JEDZIE A (1-3 auta) --(wszyscy zjechali)--> PUSTE
    PUSTE --(wjazd B)--> JEDZIE B (1-3 auta) --(wszyscy zjechali)--> PUSTE

- Wjazd z kierunku X, gdy: W puste albo jedzie tam X i jest < 3 aut (R12);
  oraz nie wjechały już 2 auta z rzędu z X, gdy ktoś czeka z drugiej strony (R13).
- Gdy W się opróżni, a ktoś czeka z drugiej strony - kierunek przechodzi na drugą stronę.
- Do W wjeżdża się tylko z miejscem za strefą albo w kolumnie za autem, które już jest w W -
  auto nie utknie w W przez kolejkę do przejazdu H1.
- Długość W: A 1781.6 px, B 1648.0 px; najwolniejsze auto przejeżdża ok. 39 s. W testach najdłuższe
  czekanie przed W ok. 60 s (< 90 s).

## 8. Samochody, awarie i auto awaryjne

- Pas ma listę aut w kolejności (pierwsze = najdalej). Kolejność się nie zmienia, więc nie ma wyprzedzania.
- Krok ruchu (co 10 ms, pod `Pas.Zamek`): nowa pozycja = poprzednia + vmax * czas,
  ale nie dalej niż **granica = tył poprzednika - 20 px** (R01). Potem `PulseAll` - auto za mną może ruszyć.
- Gdy auto stoi (doszło do granicy), czeka w `Monitor.Wait(Pas.Zamek)`, aż poprzednik ruszy
  albo wyjedzie - bez aktywnego czekania (T4).
- Generator: najwyżej 15 aut naraz (`Semafor`), nowe auto tylko gdy ostatnie auto na pasie odjechało
  od wjazdu co najmniej 150 + 20 px. Po wyjeździe 50 aut: `STOP_SPAWN`, czekanie aż mapa będzie pusta
  (także pociągi), `Join` wszystkich wątków, `END`.
- **Awaria (F9):** przycisk "Awaria" psuje losowe auto na 5-15 s. Kliknięcie myszką na auto czyni je
  "szkodliwym" (czerwony neon) - psuje się w najbliższym bezpiecznym miejscu; przycisk "Auto awaryjne"
  dodaje nowe takie auto. **Bezpieczne miejsce** (`BezpieczneNaAwarie`): auto nie jest w strefie, nie stoi
  tuż przed linią zatrzymania (dostałoby zgodę na wjazd już zepsute) i nie stoi tuż za strefą
  (zablokowałoby wyjazd z przejazdu albo z W). Zepsute auto nie prosi o wjazd do strefy.
- **Semafor sprawiedliwy i niesprawiedliwy (T2):** `Semafor` (FIFO, bilety - kto pierwszy przyszedł,
  ten pierwszy wchodzi) i `SemaforNiesprawiedliwy` (tylko licznik; `Pulse` budzi dowolny wątek,
  a nowy wątek może "wepchnąć się" przed czekających - możliwe zagłodzenie). Wspólny interfejs
  `ISemafor`, wybór w `config.json`. Domyślnie FIFO.
  Auta za nim stoją w kolejce; dzięki zasadzie "miejsce za strefą" nikt nie zostaje na torach ani w W.
- **Brak zagłodzenia:** `Semafor` jest FIFO (bilety), więc nikt nie czeka w nieskończoność na miejsce;
  na pasie auto czeka tylko na poprzednika, który zawsze w końcu jedzie dalej albo wyjeżdża.

## 9. Log i migawki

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
  Migawka co 50 ms (regulamin: co najwyżej 250 ms). Program ustawia timer systemu na 1 ms
  (`timeBeginPeriod`), wyłącza dławienie procesu przez Windows (`SetProcessInformation`),
  a wątek migawek ma najwyższy priorytet.
  Jeśli mimo to wątek migawek się spóźni (system na chwilę go wstrzyma), logger **przed każdym
  zdarzeniem** (od dowolnego wątku) sprawdza, czy od ostatniej migawki minęło ponad 200 ms; jeśli tak,
  najpierw dopisuje brakujące migawki co 50 ms (`Logger.DopiszZalegleMigawki`). Pozycje da się policzyć
  dla czasu z przeszłości (pociąg: wzór, auto: historia 16 ostatnich kroków). Każda ma czas
  >= ostatniego zdarzenia w pliku i <= czasu bieżącego zdarzenia (R00).

## 10. Test obciążeniowy (T9)

`config_obciazenie.json`: 40 aut naraz, mnożnik x20, ziarno 20261208. Uruchomienie:
`dotnet Przejazd.dll config_obciazenie.json` (Release), 660 s czasu rzeczywistego (ok. 3,7 h symulacji).

| | wynik |
|---|---|
| samochody utworzone / wyjechały | 1080 / 1040 |
| pociągi | 923 |
| zdarzeń w logu | 219 494 |
| walidator | **ZALICZONY (0 naruszeń)** |

Log i wynik walidatora: `docs/test_obciazeniowy/` (log spakowany - plik 165 MB jest za duży dla GitHub).
Dodatkowo 3 pełne przebiegi (15 aut, x20, ziarna 7, 11, 20261121, z autami awaryjnymi) - 0 naruszeń.

## 11. Znalezione błędy współbieżności

| # | Objaw | Przyczyna | Poprawka | Commit |
|---|---|---|---|---|
| 1 | przy x20 przerwy między SNAP ok. 300 ms (R16) | Windows budzi wątki co ok. 15.6 ms, przy x20 to ok. 310 ms symulacji | `timeBeginPeriod(1)` + wyższy priorytet wątku migawek | `8ee212c` |
| 2 | rzadko prędkość auta w migawce > vmax (R02) | auto aktualizowało pozycję między odczytem czasu migawki a odczytem pasu - migawka widziała pozycję "z przyszłości" | migawka liczy pozycję z poprzedniego odcinka ruchu, gdy `t` jest sprzed ostatniej aktualizacji | `edc9d91` |
| 3 | auto czekało przed W 106 s (R13) | auta A wjeżdżały do W, choć za W stała kolejka do zamkniętego H1 - utykały w W, druga strona czekała | wjazd do W tylko z miejscem za strefą (albo w kolumnie), seria max 2 | commit K3 |
| 4 | WARN trwał w logu 2983-2999 ms zamiast >= 3000 ms (R06), tylko w teście obciążeniowym | sterownik mierzył czas fazy od chwili odczytu zegara, a do logu trafiał nieco późniejszy czas (logger sam czyta zegar) | początek fazy = dokładnie czas zapisany w logu (logger podaje go funkcji, która go zapamiętuje) | commit final |
| 5 | test obciążeniowy: tysiące przerw między SNAP > 250 ms (R16) | Windows 11 ignoruje `timeBeginPeriod`, gdy okno nie jest na wierzchu (oszczędzanie energii); do tego 40 aut co 10 ms zajmowało procesor | `SetProcessInformation` wyłącza dławienie procesu; krok ruchu aut i pociągów 20 ms; rysowanie ok. 30 kl./s; wątek migawek z najwyższym priorytetem; migawki co 50 ms; auto pamięta 16 ostatnich kroków (R02); GC w trybie niskich opóźnień i wysoki priorytet procesu; logger przed każdym zdarzeniem dopisuje brakujące migawki (`Logger.DopiszZalegleMigawki`) | commit final |
| 6 | przy jednym ziarnie mniej niż 10 aut na mapie przez > 3 s (R14) | generator czekał na wylosowanym wjeździe A, a tam stała kolejka przed zamkniętym V1 (linia zatrzymania 84 px od wjazdu); wjazd B był wolny | gdy wylosowany wjazd jest zajęty, generator bierze drugi; czeka tylko, gdy oba zajęte | commit final |
| 7 | auto stało na przejeździe V1 15,6 s (R08) | awaria trafiła auto czekające na linii zatrzymania; zgoda przyszła, gdy było już zepsute | awaria tylko w bezpiecznym miejscu, zepsute auto nie prosi o wjazd | commit 1.1.0 |
