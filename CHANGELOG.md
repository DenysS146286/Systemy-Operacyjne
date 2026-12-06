# Changelog

Wersje według SemVer. Numer wersji jest widoczny w oknie programu i w zdarzeniu `CONFIG` (pole `version`).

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
