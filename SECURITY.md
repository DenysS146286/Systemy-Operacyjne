# Zgłaszanie błędów i podatności (L5)

## Jak zgłosić

- Utwórz **Issue** w repozytorium GitHub (zakładka *Issues*), w tytule `[BUG]` albo `[SECURITY]`.
- Albo napisz e-mail do autora: 146286@student.uni.opole.pl.

W zgłoszeniu podaj: wersję programu (widoczna w oknie i w zdarzeniu `CONFIG` w logu), plik `config.json`
(ziarno!), log `symulacja.jsonl` i wynik walidatora, opis kroków do powtórzenia.

## Kto odpowiada

Projekt realizuje jedna osoba: **Denys Sydoruk** - odpowiada za analizę, poprawkę i nową wersję.

## Czas reakcji

| Etap | Czas |
|---|---|
| potwierdzenie zgłoszenia | do 2 dni roboczych |
| reprodukcja i analiza (z ziarnem z `config.json`) | do 5 dni roboczych |
| poprawka, wpis w `CHANGELOG.md`, nowa wersja (SemVer, poprawka = PATCH) | do 10 dni roboczych |

## Procedura

1. Reprodukcja: uruchomienie z tym samym `config.json`, sprawdzenie logu walidatorem.
2. Analiza: która reguła / które zagrożenie z `ZAGROZENIA.md`; znalezienie przyczyny w kodzie.
3. Poprawka w osobnym commicie, ponowny test walidatorem.
4. Wpis w `CHANGELOG.md`, podbicie wersji (`WERSJA` w `MainWindow.xaml.cs`), tag w repozytorium.

Program jest symulacją edukacyjną (zob. README, "Przeznaczenie i ograniczenia") - nie steruje prawdziwymi urządzeniami.
