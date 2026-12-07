# Przejazd kolejowy 2.0 - mapa 7

Projekt zaliczeniowy z Systemów operacyjnych (Uniwersytet Opolski).
Autor: Denys Sydoruk, II rok, grupa 2. Projekt realizowany samodzielnie.

Współbieżna symulacja ruchu drogowego i kolejowego w C# / .NET 8 (WPF).
Każdy pociąg (a w kolejnych etapach każdy samochód) to osobny wątek `System.Threading.Thread`,
synchronizacja wyłącznie przez `lock` / `Monitor`, `Interlocked`, `Volatile` i `Thread.Join`.

## Uruchomienie

1. Otworzyć `Project.slnx` w Visual Studio 2022 (lub nowszym), .NET 8.
2. Uruchomić projekt `Przejazd` (F5 albo Ctrl+F5).
3. Po zamknięciu okna log symulacji jest w `Przejazd\bin\<Debug|Release>\net8.0-windows7.0\symulacja.jsonl`.
4. Sprawdzenie logu walidatorem:

       dotnet run -c Release --project Walidator -- symulacja.jsonl

## Struktura

| Plik | Co robi |
|---|---|
| `Przejazd/ZegarSymulacji.cs` | zegar symulacji z pauzą i mnożnikiem (T6) |
| `Przejazd/BuforOgraniczony.cs` | własny bufor producent-konsument na `Monitor.Wait/PulseAll` (T2, T7) |
| `Przejazd/Logger.cs` | jeden wątek zapisujący log JSON Lines (T7) |
| `Przejazd/Migawki.cs` | wątek zapisujący migawki SNAP co 100 ms (R16, T8) |
| `Przejazd/Mapa.cs`, `Przejazd/mapa.json` | geometria mapy 7: ścieżki, strefy, linie zatrzymania, semafory |
| `Przejazd/Pociag.cs` | wątek pociągu, pozycja liczona z czasu symulacji (F4, T6) |
| `Przejazd/Dyspozytor.cs` | wątek dyspozytora: tworzy pociągi i decyduje o wjeździe (F4, F6, F7) |
| `Przejazd/Semafor.cs` | własny semafor zliczający, sprawiedliwy FIFO (bilety) (T2) |
| `Przejazd/Pas.cs` | pas ruchu A albo B: lista samochodów w kolejności, własny monitor (T5) |
| `Przejazd/Samochod.cs` | wątek samochodu: jazda za poprzednikiem bez kolizji (F2) |
| `Przejazd/Generator.cs` | wątek generatora samochodów, koniec po 50 wyjazdach (F2, F12) |
| `narzedzia/buduj_mape.py` | skrypt, którym zmierzono geometrię mapy 7 i wygenerowano `mapa.json` |
| `docs/dokument_projektowy.md` | dokument projektowy (zasoby, hierarchia blokad, obliczenia) |

## Przeznaczenie i ograniczenia

**Do czego służy:** program jest symulacją edukacyjną. Pokazuje współbieżną pracę wielu wątków,
które konkurują o wspólne zasoby (linie kolejowe, skrzyżowanie torów D, przejazdy, pasy ruchu),
oraz zapisuje log zdarzeń, który można sprawdzić walidatorem.

**Do czego NIE służy:** programu nie wolno używać do sterowania prawdziwym przejazdem kolejowym,
sygnalizacją ani ruchem pojazdów. Nie jest to system czasu rzeczywistego i nie ma żadnych
certyfikatów bezpieczeństwa.

**Znane ograniczenia (stan na wersję 0.2.0):**
- przejazdy ze szlabanami (H1, V1) i zwężenie W są w trakcie realizacji (etap K3) - na razie
  samochody nie zatrzymują się przed torami i w zwężeniu jadą bez ruchu wahadłowego;
- na jednej linii kolejowej jest jednocześnie najwyżej jeden pociąg (prostsze, ale zmniejsza ruch);
- przy mnożniku x20 odstępy migawek zależą od tego, jak szybko system budzi wątki; program prosi
  Windows o dokładność timera 1 ms, ale przy bardzo obciążonym komputerze odstęp może wyjść większy
  niż 250 ms;
- program był testowany tylko na Windows 11, .NET 8.

Program nie obiecuje więcej, niż pokazuje walidator na logu z danego uruchomienia.

## Deklaracja użycia AI

Przy projekcie korzystałem z asystenta AI (Claude). AI:
- pomagało rozplanować projekt na etapy i tłumaczyło pojęcia (monitor, producent-konsument,
  warunki Coffmana, zegar symulacji);
- wygenerowało kod klas `Pociag`, `Dyspozytor`, `Migawki`, `Semafor`, `Pas`, `Samochod`, `Generator`
  oraz skrypt `narzedzia/buduj_mape.py`,
  który zmierzył geometrię mapy 7 (`mapa.json`);
- pomagało szukać błędów (np. przerwy między migawkami przy x20).

Klasy `ZegarSymulacji`, `BuforOgraniczony`, `Logger`, `Mapa` oraz okno WPF przepisywałem ręcznie
z wyjaśnieniami AI. Cały kod przeanalizowałem; za kod odpowiadam ja, nie narzędzie.
Każdy fragment w kodzie ma komentarz `ZADANIE` (które wymaganie realizuje) i `WYJASNIENIE`.

## Licencja

MIT, zob. plik `LICENSE`. Grafiki map i samochodów pochodzą z pakietu prowadzącego.
