# Walidator logu — Przejazd kolejowy 2.0

Wymagania: .NET 8 SDK.

    dotnet run -c Release -- symulacja.jsonl
    dotnet run -c Release -- symulacja.jsonl --max-przyklady 10 --json raport.json

Jeden plik wykonywalny (np. do udostępnienia studentom bez SDK):

    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true

Kod wyjścia: 0 = brak naruszeń, 1 = naruszenia, 2 = log nieczytelny.
Parametry i topologia map: klasa `P` na początku `Program.cs`.
`przyklad_log.jsonl` to syntetyczny log testowy (celowo z dwoma naruszeniami: R07 i R15).
