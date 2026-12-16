# Changelog

Wersje według SemVer. Numer wersji jest widoczny w oknie programu i w zdarzeniu `CONFIG` (pole `version`).

## [1.1.0] - 2026-12-16

Uwagi prowadzącego po pierwszej prezentacji.

### Dodane
- wybór auta myszką: kliknięte auto staje się "szkodliwe" - świeci czerwonym neonem i psuje się
  na 5-15 s w najbliższym bezpiecznym miejscu (F9); przycisk "Auto awaryjne" też daje taki neon;
- `SemaforNiesprawiedliwy` (bez kolejki FIFO, `Pulse` budzi dowolny wątek) obok sprawiedliwego `Semafor`;
  wspólny interfejs `ISemafor`, wybór w `config.json` (`"semafor": "fifo"` / `"niesprawiedliwy"`) (T2).

### Poprawione
- pociągi czekające przed semaforem były rysowane poza mapą (tor jest dłuższy niż mapa) -
  rysowanie jest teraz przycięte do mapy (`ClipToBounds`);
- awaria (przycisk i auto szkodliwe) mogła trafić auto stojące na linii zatrzymania: dostawało zgodę
  na wjazd już zepsute i stało na przejeździe (R08). Awaria tylko w bezpiecznym miejscu
  (`Samochod.BezpieczneNaAwarie`), zepsute auto nie prosi o wjazd.

## [1.0.0] - 2026-12-09 (tag final)

### Dodane
- przycisk "Auto awaryjne": nowe auto, które samo zepsuje się na drodze (poza strefami) na 5-15 s (F9);
- plik konfiguracji podawany w linii poleceń; `config_obciazenie.json` (40 aut, x20) do testu T9;
- log testu obciążeniowego T9 (`docs/test_obciazeniowy/`, 40 aut, x20, 11 min, walidator: 0 naruszeń)
  i dokument projektowy w PDF (`docs/dokument_projektowy.pdf`).

### Poprawione
- R06: czas fazy przejazdu w logu bywał o kilka ms krótszy niż 3 s / 1,5 s - początek fazy
  to teraz dokładnie czas zapisany w logu;
- R16 w teście obciążeniowym: wyłączone dławienie procesu przez Windows 11 (timer 1 ms działa też,
  gdy okno nie jest na wierzchu), krok ruchu 20 ms, rysowanie ok. 30 kl./s, wątek migawek z najwyższym priorytetem,
  migawki co 50 ms zamiast 100 ms (zapas, gdy wątek się spóźni);
- R02 w teście obciążeniowym: auto pamięta 16 ostatnich kroków ruchu, migawka bierze ten sprzed swojego czasu;
- GC w trybie niskich opóźnień, wysoki priorytet procesu; logger przed każdym zdarzeniem dopisuje
  brakujące migawki, gdy wątek migawek się spóźnił (`Logger.DopiszZalegleMigawki`);
- R14: generator bierze drugi wjazd, gdy wylosowany jest zajęty (kolejka przed V1 tuż przy wjeździe A).

## [0.3.0] - 2026-12-07 (tag k3)

### Dodane
- przejazdy H1 i V1: automat OPEN -> WARN -> CLOSING -> CLOSED -> OPENING, osobny wątek sterownika
  na każdy przejazd, migające światła 2 Hz i animowane szlabany (F5; R03-R07);
- zasada "nie wjeżdżaj, jeśli nie zjedziesz": auto wjeżdża tylko przy OPEN, z miejscem za strefą
  i zdąży zjechać przed planowanym zamknięciem (F3; R08);
- dyspozytor planuje wjazd pociągu z wyprzedzeniem 7 s i rezerwuje przejazd (F4, F5);
- zwężenie W: jeden kierunek naraz, pojemność 3, seria max 2 gdy druga strona czeka, `W_WAIT` (F8; R12, R13);
- przycisk Awaria: losowe auto poza strefami staje na 5-15 s, `BREAKDOWN` / `REPAIRED` (F9);
- panel: pauza / wznowienie (własne `ZdarzeniePauzy`), mnożnik x1-x20, liczniki na żywo (F10);
- `config.json`: mapa, ziarno, liczba aut, cel, mnożnik (F11);
- `ZAGROZENIA.md`, `SECURITY.md`, SBOM CycloneDX (`docs/sbom/sbom.json`).

### Zmienione
- strefa W w `mapa.json` obejmuje cały zjazd kierunku A na pas B (A czekający przed W nie stoi na pasie B).

### Poprawione
- R13: auto czekało przed W ponad 90 s - auta A utykały w W przez kolejkę do przejazdu H1.
  Teraz do W wjeżdża się tylko z miejscem za strefą (albo w kolumnie za autem, które już jest w W),
  a seria z jednej strony to najwyżej 2 auta.

## [0.2.0] - 2026-12-07 (tag k2)

### Dodane
- własny `Semafor` zliczający, sprawiedliwy FIFO (bilety), na `Monitor.Wait/PulseAll` (T2);
- samochody w obu kierunkach (pasy A i B), każdy w osobnym wątku, jazda za poprzednikiem
  bez wyprzedzania i bez kolizji, odstęp min. 20 px (F2; R01, R02);
- generator samochodów: losowe odstępy, losowa prędkość k = 1..5, wjazd tylko gdy obszar wjazdu wolny,
  najwyżej 15 aut naraz przez `Semafor` (F2; R14);
- zakończenie po wyjeździe 50 samochodów: `STOP_SPAWN`, czekanie aż wszystkie pojazdy zjadą,
  `Join` wszystkich wątków, `END` (F12; R15);
- samochody w migawkach SNAP; rysowanie samochodów (kolor = poziom prędkości).

### Poprawione
- R02: w migawce samochód bywał "z przyszłości" (zaktualizował się po odczycie czasu migawki),
  co dawało prędkość > vmax. Migawka liczy teraz pozycję z poprzedniego odcinka ruchu.

## [0.1.0] - 2026-12-06 (tag k1)

### Dodane
- okno WPF z mapą 7, skalowanie z zachowaniem proporcji (F1);
- zegar symulacji z pauzą i mnożnikiem (T6);
- własny bufor ograniczony producent-konsument (T2, T7);
- logger w osobnym wątku, log JSON Lines, zdarzenia `CONFIG` i `END` (T7, R00);
- migawki `SNAP` co 100 ms czasu symulacji (R16);
- `mapa.json` z geometrią mapy 7 i nakładka diagnostyczna przełączana przyciskiem;
- pociągi na liniach LH i LV z obu końców: stała prędkość, czekanie tylko przed semaforem poza mapą,
  jednotorowość, wyłączność skrzyżowania D (F4, F6, F7; R09, R10, R11);
- README (przeznaczenie i ograniczenia, deklaracja AI), LICENSE.

### Poprawione
- przerwy między migawkami > 250 ms przy mnożniku x20: timer systemu 1 ms (`timeBeginPeriod`)
  i wyższy priorytet wątku migawek.
