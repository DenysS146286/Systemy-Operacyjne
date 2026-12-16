# Przejazd kolejowy 2.0 - mapa 7

Projekt zaliczeniowy z Systemów operacyjnych (Uniwersytet Opolski).
Autor: Denys Sydoruk, II rok, grupa 2. Projekt realizowany samodzielnie.

Współbieżna symulacja ruchu drogowego i kolejowego w C# / .NET 8 (WPF).
Każdy pociąg (a w kolejnych etapach każdy samochód) to osobny wątek `System.Threading.Thread`,
synchronizacja wyłącznie przez `lock` / `Monitor`, `Interlocked`, `Volatile` i `Thread.Join`.

## Uruchomienie

1. Otworzyć `Project.slnx` w Visual Studio 2022 (lub nowszym), .NET 8.
2. Uruchomić projekt `Przejazd` (F5 albo Ctrl+F5).
3. Panel: Nakładka, Pauza, Awaria (psuje losowe auto), Auto awaryjne (nowe auto, które samo
   zepsuje się na drodze), mnożnik x1-x20, liczniki. **Kliknięcie myszką na auto** czyni je
   "szkodliwym": świeci czerwonym neonem i psuje się w najbliższym bezpiecznym miejscu.
   Ustawienia w `Przejazd/config.json` (ziarno, liczba aut 10-40, cel, mnożnik startowy).
   Symulacja kończy się sama po wyjeździe `cel` samochodów (w tytule okna: "symulacja zakonczona").
   Inny plik konfiguracji można podać w linii poleceń, np. test obciążeniowy:
   `dotnet Przejazd.dll config_obciazenie.json` (40 aut, x20).
4. Po zamknięciu okna log symulacji jest w `Przejazd\bin\<Debug|Release>\net8.0-windows7.0\symulacja.jsonl`.
5. Sprawdzenie logu walidatorem:

       dotnet run -c Release --project Walidator -- symulacja.jsonl

## Struktura

| Plik | Co robi |
|---|---|
| `Przejazd/ZegarSymulacji.cs` | zegar symulacji z pauzą i mnożnikiem (T6) |
| `Przejazd/BuforOgraniczony.cs` | własny bufor producent-konsument na `Monitor.Wait/PulseAll` (T2, T7) |
| `Przejazd/Logger.cs` | jeden wątek zapisujący log JSON Lines (T7) |
| `Przejazd/Migawki.cs` | wątek zapisujący migawki SNAP co 50 ms (R16, T8) |
| `Przejazd/Mapa.cs`, `Przejazd/mapa.json` | geometria mapy 7: ścieżki, strefy, linie zatrzymania, semafory |
| `Przejazd/Pociag.cs` | wątek pociągu, pozycja liczona z czasu symulacji (F4, T6) |
| `Przejazd/Dyspozytor.cs` | wątek dyspozytora: tworzy pociągi i decyduje o wjeździe (F4, F6, F7) |
| `Przejazd/Semafor.cs` | własny semafor zliczający, sprawiedliwy FIFO (bilety) (T2) |
| `Przejazd/SemaforNiesprawiedliwy.cs`, `Przejazd/ISemafor.cs` | semafor niesprawiedliwy i wspólny interfejs; wybór w `config.json` (T2) |
| `Przejazd/Pas.cs` | pas ruchu A albo B: lista samochodów w kolejności, własny monitor (T5) |
| `Przejazd/Samochod.cs` | wątek samochodu: jazda za poprzednikiem bez kolizji (F2) |
| `Przejazd/Generator.cs` | wątek generatora samochodów, awarie, koniec po 50 wyjazdach (F2, F9, F12) |
| `Przejazd/PrzejazdKolejowy.cs` | przejazd H1 / V1: automat stanów i wątek sterownika (F3, F5) |
| `Przejazd/Zwezenie.cs` | zwężenie W: ruch wahadłowy, pojemność 3, bez zagłodzenia (F8) |
| `Przejazd/ZdarzeniePauzy.cs` | własne zdarzenie do pauzowania wątków (T2, F10) |
| `Przejazd/Konfiguracja.cs`, `Przejazd/config.json` | konfiguracja: mapa, ziarno, obciążenie, mnożnik (F11) |
| `ZAGROZENIA.md` | analiza zagrożeń (L2) |
| `SECURITY.md` | zgłaszanie błędów i podatności (L5) |
| `docs/sbom/sbom.json` | wykaz składników (SBOM, CycloneDX) (L4) |
| `docs/dokument_projektowy.pdf` | dokument projektowy (PDF, z `docs/dokument_projektowy.md`) |
| `docs/test_obciazeniowy/` | log testu obciążeniowego T9 (40 aut, x20, 11 min) i wynik walidatora: 0 naruszeń |
| `narzedzia/buduj_mape.py` | skrypt, którym zmierzono geometrię mapy 7 i wygenerowano `mapa.json` |
| `docs/dokument_projektowy.md` | dokument projektowy (zasoby, hierarchia blokad, obliczenia) |

## Przeznaczenie i ograniczenia

**Do czego służy:** program jest symulacją edukacyjną. Pokazuje współbieżną pracę wielu wątków,
które konkurują o wspólne zasoby (linie kolejowe, skrzyżowanie torów D, przejazdy, pasy ruchu),
oraz zapisuje log zdarzeń, który można sprawdzić walidatorem.

**Do czego NIE służy:** programu nie wolno używać do sterowania prawdziwym przejazdem kolejowym,
sygnalizacją ani ruchem pojazdów. Nie jest to system czasu rzeczywistego i nie ma żadnych
certyfikatów bezpieczeństwa.

**Znane ograniczenia (stan na wersję 1.1.0):**
- w zwężeniu W z jednego kierunku przejeżdżają najwyżej 2 auta z rzędu, gdy druga strona czeka
  (regulamin pozwala na 5) - kosztem przepustowości, żeby nikt nie czekał dłużej niż 90 s;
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
- wygenerowało kod klas `Pociag`, `Dyspozytor`, `Migawki`, `Semafor`, `Pas`, `Samochod`, `Generator`,
  `PrzejazdKolejowy`, `Zwezenie`, `ZdarzeniePauzy`, `Konfiguracja`, `SemaforNiesprawiedliwy`
  oraz skrypt `narzedzia/buduj_mape.py`,
  który zmierzył geometrię mapy 7 (`mapa.json`);
- pomagało szukać błędów (np. przerwy między migawkami przy x20).

Klasy `ZegarSymulacji`, `BuforOgraniczony`, `Logger`, `Mapa` oraz okno WPF przepisywałem ręcznie
z wyjaśnieniami AI. Cały kod przeanalizowałem; za kod odpowiadam ja, nie narzędzie.
Każdy fragment w kodzie ma komentarz `ZADANIE` (które wymaganie realizuje) i `WYJASNIENIE`.

## Zależności (SBOM)

Program używa tylko biblioteki standardowej .NET 8 (WPF, `System.Text.Json`) - bez pakietów NuGet.
SBOM wygenerowany narzędziem `dotnet CycloneDX` (`docs/sbom/sbom.json`):

    dotnet tool install --global CycloneDX
    dotnet-CycloneDX Przejazd/Przejazd.csproj --output docs/sbom --filename sbom.json --output-format Json

## Licencja

MIT, zob. plik `LICENSE`. Grafiki map i samochodów pochodzą z pakietu prowadzącego.
