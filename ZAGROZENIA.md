# Analiza zagrożeń (L2)

Dla każdego zagrożenia: przyczyna współbieżnościowa, zabezpieczenie w kodzie i reguła walidatora, która je sprawdza.

| # | Zagrożenie | Przyczyna współbieżnościowa | Zabezpieczenie (plik / klasa) | Weryfikacja |
|---|---|---|---|---|
| 1 | Samochód na przejeździe przy opuszczonym szlabanie | auto wjeżdża w chwili, gdy sterownik zaczyna zamykać; wyścig między decyzją auta a zmianą stanu | `PrzejazdKolejowy.SprobujWjechac` - sprawdzenie stanu i zapis ENTER pod jedną blokadą `Zamek`; auto musi zjechać 1 s przed planowanym CLOSING | R03, R04 |
| 2 | Pociąg wjeżdża na otwarty przejazd | pociąg nie może zwolnić, a przejazd nie zdąży się zamknąć | `Dyspozytor.Pracuj` - planowanie wjazdu z wyprzedzeniem 7 s (`NajwczesniejszeOstrzezenie`, `Rezerwuj`) | R05, R06 |
| 3 | Samochód uwięziony na przejeździe przez korek za nim | auto wjeżdża, a dalej stoi kolejka / auto z awarią | `Samochod.Wjedz` - wjazd tylko gdy za strefą jest miejsce na całe auto (`przed.S - dlugosc >= koniec strefy + 150 + 20`) | R08 |
| 4 | Dwa pociągi w skrzyżowaniu D | pociągi na dwóch liniach planowane niezależnie | `Dyspozytor.PrzesuniecieD`, `OknoD` - okna czasu w D z zapasem 1 s | R09 |
| 5 | Pociągi z przeciwnych kierunków na jednej linii | dwa pociągi wpuszczone na tę samą linię | `Dyspozytor.LiniaZajeta` - najwyżej jeden pociąg na linii | R10 |
| 6 | Pociąg hamuje / czeka na mapie | czekanie na zasób po wjeździe | pozycja pociągu liczona z czasu (`Pociag.Przod`), wszystkie warunki sprawdzane przed semaforem | R11 |
| 7 | Kolizja samochodów na pasie | dwa wątki aut zmieniają pozycje równocześnie | `Samochod.Jedz` - ruch pod `Pas.Zamek`, granica = tył poprzednika - 20 px | R01 |
| 8 | Zderzenie czołowe w zwężeniu W | auta z obu stron wjeżdżają naraz | `Zwezenie.Wjedz` - jeden kierunek naraz, pojemność 3, decyzja pod `Zwezenie.Zamek` | R12 |
| 9 | Zagłodzenie jednej strony zwężenia | ciągły ruch z drugiej strony | `Zwezenie.Wjedz` - seria najwyżej 2 auta, gdy druga strona czeka; pierwszeństwo dla czekających | R13 |
| 10 | Zakleszczenie wątków | blokady brane w różnej kolejności | stała hierarchia blokad (dokument projektowy, rozdz. 4) | brak reguły - **ryzyko rezydualne**, sprawdzane testem obciążeniowym (program kończy się z END) |
| 11 | Zgubione zdarzenia w logu | pełny bufor, producent wyrzuca zdarzenie | `BuforOgraniczony.Wstaw` - producent czeka w `Monitor.Wait` | R15 (bilans spawn/exit) |
| 12 | Czas w logu maleje | dwa wątki biorą czas i wkładają do bufora w innej kolejności | `Logger.Zapisz` - odczyt czasu i wstawienie pod jedną blokadą | R00 |
| 13 | Niespójna migawka (auta "na sobie") | odczyt pozycji z różnych chwil | `Migawki.PolaSnap`, `Samochod.Pozycja` - wszystkie pozycje dla tego samego `t` | R01, R16 |
| 14 | Przerwy w migawkach przy x20 | system budzi wątki co ok. 15,6 ms | `timeBeginPeriod(1)`, wyższy priorytet wątku migawek | R16 |
| 15 | Program nie kończy się po zamknięciu okna | wątek czeka w nieskończoność | każda klasa ma `Zakoncz()` z flagą końca, `PulseAll` i `Join` | brak reguły - **ryzyko rezydualne**, sprawdzone ręcznie (zamknięcie < 0,3 s) |
| 17 | Auto awaryjne / szkodliwe psuje się na przejeździe, w W, tuż przed linią zatrzymania albo tuż za strefą | awaria w chwili, gdy auto czeka na zgodę albo blokuje wyjazd ze strefy | `Samochod.BezpieczneNaAwarie` - awaria tylko w bezpiecznym miejscu; zepsute auto nie prosi o wjazd | R08, R13 |
| 18 | Zagłodzenie przy semaforze niesprawiedliwym | brak kolejki FIFO - nowy wątek może wyprzedzić czekających | domyślnie `Semafor` FIFO; niesprawiedliwy tylko do porównania (config) | brak reguły - **ryzyko rezydualne** przy `"semafor": "niesprawiedliwy"` (u nas czeka tylko jeden wątek - generator) |
| 16 | Awaria blokuje przejazd | auto psuje się w strefie przejazdu | `Generator.Awaria` - awaria tylko auta poza strefami; zasada z pkt 3 | R08 |

## Ryzyka rezydualne

- **Zakleszczenie (10)** - walidator go nie wykrywa. Ograniczamy je hierarchią blokad; objaw: program nie dochodzi do END.
- **Zamykanie programu (15)** - nie ma reguły w walidatorze, sprawdzone ręcznie.
- **Obciążenie komputera** - przy x20 i bardzo zajętym systemie odstęp migawek może przekroczyć 250 ms (R16).
- **Czekanie przed W** - przy bardzo wolnych autach (k = 1) i długich zamknięciach przejazdu H1 czas czekania
  zbliża się do 90 s; w testach najdłużej ok. 60 s.
