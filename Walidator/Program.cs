// Walidator logu symulacji - projekt "Przejazd kolejowy 2.0", Systemy operacyjne.
//
// Użycie:
//   dotnet run -c Release -- symulacja.jsonl [--max-przyklady 5] [--json raport.json]
// lub po publikacji:
//   walidator symulacja.jsonl
//
// Kod wyjścia: 0 = brak naruszeń, 1 = są naruszenia, 2 = log nieczytelny.
// Parametry (P) ustala prowadzący; wartości w zdarzeniu CONFIG są tylko porównywane.

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Walidator;

static class P
{
    public const double V_UNIT = 50.0;          // px/s na jeden poziom prędkości samochodu
    public const double MIN_GAP = 20.0;         // minimalny odstęp zderzak-zderzak [px]
    public const long T_WARN_MIN = 3000;        // minimalny czas migania przed opuszczaniem [ms]
    public const long T_GATE_MIN = 1500;        // minimalny czas ruchu szlabanu [ms]
    public const long MAX_IDLE_CLOSED = 12000;  // max. czas przejazdu nieotwartego bez pociągu [ms]
    public const long MAX_XING_DWELL = 9000;    // max. pobyt samochodu w strefie przejazdu [ms]
    public const int W_CAP = 3;                 // pojemność zwężenia
    public const int W_BATCH = 5;               // max. wjazdów z rzędu, gdy drugi kierunek czeka
    public const long W_MAX_WAIT = 90000;       // max. czas oczekiwania przed zwężeniem [ms]
    public const int N_MIN_CARS = 10;           // min. liczba samochodów jednocześnie
    public const long N_MIN_GRACE = 3000;       // dopuszczalny spadek poniżej N_MIN [ms]
    public const long SNAP_MAX_DT = 250;        // max. odstęp migawek [ms]
    public const double TRAIN_V_TOL = 0.02;     // tolerancja stałości prędkości pociągu
    public const double CAR_V_TOL = 1.10;       // tolerancja przekroczenia vmax
    public const int TARGET_EXITED = 50;        // min. liczba samochodów, które wyjechały

    public static readonly Dictionary<string, double> AsDict = new()
    {
        ["V_UNIT"] = V_UNIT, ["MIN_GAP"] = MIN_GAP, ["T_WARN_MIN"] = T_WARN_MIN, ["T_GATE_MIN"] = T_GATE_MIN,
        ["MAX_IDLE_CLOSED"] = MAX_IDLE_CLOSED, ["MAX_XING_DWELL"] = MAX_XING_DWELL, ["W_CAP"] = W_CAP,
        ["W_BATCH"] = W_BATCH, ["W_MAX_WAIT"] = W_MAX_WAIT, ["N_MIN_CARS"] = N_MIN_CARS,
        ["N_MIN_GRACE"] = N_MIN_GRACE, ["SNAP_MAX_DT"] = SNAP_MAX_DT, ["TRAIN_V_TOL"] = TRAIN_V_TOL,
        ["CAR_V_TOL"] = CAR_V_TOL, ["TARGET_EXITED"] = TARGET_EXITED,
    };

    // Topologia map: przejazdy oraz czy jest zwężenie W
    public static readonly Dictionary<int, (string[] Xings, bool W)> Maps = new()
    {
        [0] = (new[] { "H1" }, false),                       // mapa ćwiczeniowa (Lista 4)
        [1] = (new[] { "H1", "V1", "V2", "V3" }, false),
        [2] = (new[] { "H1", "V1" }, true),
        [3] = (new[] { "H1", "V1" }, true),
        [4] = (new[] { "H1", "V1", "V2", "V3" }, true),
        [5] = (new[] { "H1", "V1", "V2", "V3" }, false),
        [6] = (new[] { "H1", "V1" }, true),
        [7] = (new[] { "H1", "V1" }, true),
    };

    public static readonly Dictionary<string, string> ValidNext = new()
    {
        ["OPEN"] = "WARN", ["WARN"] = "CLOSING", ["CLOSING"] = "CLOSED", ["CLOSED"] = "OPENING", ["OPENING"] = "OPEN",
    };

    public static readonly (string Id, string Desc)[] Rules =
    {
        ("R00", "Log: znaczniki czasu niemalejące, poprawny JSON, wymagane pola"),
        ("R01", "Samochody: brak kolizji (odstęp >= długość + MIN_GAP) na tym samym pasie"),
        ("R02", "Samochody: brak cofania się, prędkość <= vmax"),
        ("R03", "Przejazd: samochód wjeżdża tylko przy stanie OPEN"),
        ("R04", "Przejazd: opuszczanie (CLOSING) tylko przy pustej strefie"),
        ("R05", "Przejazd: pociąg wjeżdża tylko przy CLOSED i pustej strefie"),
        ("R06", "Przejazd: poprawne przejścia automatu i minimalne czasy faz"),
        ("R07", "Przejazd: brak zbędnie długiego zamknięcia (bez pociągu) > MAX_IDLE_CLOSED"),
        ("R08", "Przejazd: samochód nie zatrzymuje się w strefie (dwell <= MAX_XING_DWELL)"),
        ("R09", "Skrzyżowanie torów D: co najwyżej jeden pociąg naraz"),
        ("R10", "Linia jednotorowa: brak pociągów w przeciwnych kierunkach naraz; brak nakładania"),
        ("R11", "Pociąg: stała prędkość na całej mapie (brak hamowania/czekania)"),
        ("R12", "Zwężenie W: jeden kierunek naraz, pojemność <= W_CAP"),
        ("R13", "Zwężenie W: sprawiedliwość (W_BATCH) i brak zagłodzenia (W_MAX_WAIT)"),
        ("R14", "Obciążenie: >= N_MIN_CARS samochodów jednocześnie (po rozgrzaniu)"),
        ("R15", "Zakończenie: END, >= TARGET_EXITED samochodów wyjechało, bilans spawn/exit"),
        ("R16", "Migawki SNAP: regularne (odstęp <= SNAP_MAX_DT)"),
    };
}

sealed class Report
{
    public readonly Dictionary<string, List<(long? T, string Msg)>> V = new();
    public Report() { foreach (var r in P.Rules) V[r.Id] = new(); }
    public void Add(string rule, long? t, string msg) => V[rule].Add((t, msg));
}

sealed record Car(string Dir, int Vmax, double Len);
sealed record Train(string Line, string Dir, double V, double Len);

static class Program
{
    static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static double D(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
    static string F(double x) => x.ToString("0.0", CultureInfo.InvariantCulture);

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length < 1) { Console.WriteLine("Użycie: walidator <log.jsonl> [--max-przyklady N] [--json raport.json]"); return 2; }
        string path = args[0], jsonOut = null;
        int maxEx = 5;
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--max-przyklady") maxEx = int.Parse(args[i + 1]);
            if (args[i] == "--json") jsonOut = args[i + 1];
        }

        var rep = new Report();
        var events = new List<(long T, string Ev, JsonElement E, int Ln)>();
        try
        {
            int ln = 0;
            foreach (var raw in File.ReadLines(path, Encoding.UTF8))
            {
                ln++;
                var line = raw.Trim();
                if (line.Length == 0) continue;
                JsonElement e;
                try { e = JsonDocument.Parse(line).RootElement.Clone(); }
                catch (JsonException) { rep.Add("R00", null, $"linia {ln}: niepoprawny JSON"); continue; }
                if (!e.TryGetProperty("t", out var tEl) || !e.TryGetProperty("ev", out var evEl) || tEl.ValueKind != JsonValueKind.Number)
                { rep.Add("R00", null, $"linia {ln}: brak pola t lub ev"); continue; }
                events.Add(((long)Math.Round(tEl.GetDouble()), evEl.GetString(), e, ln));
            }
        }
        catch (IOException ex) { Console.WriteLine($"Nie można otworzyć logu: {ex.Message}"); return 2; }
        if (events.Count == 0) { Console.WriteLine("Pusty log."); return 2; }

        int? mapId = null;
        var xings = new HashSet<string>();
        bool hasW = false;
        var cars = new Dictionary<string, Car>();
        var trains = new Dictionary<string, Train>();
        var inside = new Dictionary<string, HashSet<string>>();
        HashSet<string> In(string z) { if (!inside.TryGetValue(z, out var s)) inside[z] = s = new(); return s; }
        var enterT = new Dictionary<(string, string), long>();
        var xstate = new Dictionary<string, (string St, long Since)>();
        var idleSince = new Dictionary<string, long?>();
        var lineDir = new Dictionary<string, Dictionary<string, string>>();
        var wWait = new Dictionary<string, (string Dir, long T)>();
        string wRunDir = null; int wRunLen = 0;
        var lastSnap = new Dictionary<string, (long T, double S)>();
        long? lastT = null, lastSnapT = null, belowSince = null;
        int spawned = 0, exited = 0, alive = 0;
        bool reachedMin = false, stopSpawn = false, ended = false;
        bool IsTrain(string o) => trains.ContainsKey(o);

        foreach (var (t, ev, e, ln) in events)
        {
            if (lastT.HasValue && t < lastT.Value) rep.Add("R00", t, $"linia {ln}: czas maleje ({lastT} -> {t})");
            lastT = lastT.HasValue ? Math.Max(lastT.Value, t) : t;

            // R14: liczba samochodów
            if (reachedMin && !stopSpawn)
            {
                if (alive < P.N_MIN_CARS)
                {
                    if (belowSince == null) belowSince = t;
                    else if (t - belowSince > P.N_MIN_GRACE)
                    { rep.Add("R14", t, $"poniżej {P.N_MIN_CARS} samochodów od t={belowSince}"); belowSince = t; }
                }
                else belowSince = null;
            }

            // R07: zbędnie długie zamknięcie
            foreach (var z in idleSince.Keys.ToList())
            {
                var since = idleSince[z];
                if (since.HasValue && t - since.Value > P.MAX_IDLE_CLOSED)
                { rep.Add("R07", t, $"{z}: przejazd nieotwarty bez pociągu od t={since}"); idleSince[z] = t; }
            }

            switch (ev)
            {
                case "CONFIG":
                {
                    int m = (int)D(e, "map");
                    if (!P.Maps.ContainsKey(m)) rep.Add("R00", t, $"nieznany numer mapy: {m}");
                    else
                    {
                        mapId = m; hasW = P.Maps[m].W;
                        foreach (var z in P.Maps[m].Xings) { xings.Add(z); xstate[z] = ("OPEN", t); idleSince[z] = null; }
                    }
                    foreach (var kv in P.AsDict)
                    {
                        double v = D(e, kv.Key);
                        if (!double.IsNaN(v) && Math.Abs(v - kv.Value) > 1e-9)
                            rep.Add("R00", t, $"CONFIG.{kv.Key}={v} różni się od wymaganego {kv.Value}");
                    }
                    break;
                }
                case "CAR_SPAWN":
                {
                    string id = S(e, "id");
                    int vmax = (int)D(e, "vmax");
                    cars[id] = new Car(S(e, "dir"), vmax, D(e, "len"));
                    spawned++; alive++;
                    if (alive >= P.N_MIN_CARS) reachedMin = true;
                    if (vmax < 1 || vmax > 5) rep.Add("R02", t, $"{id}: vmax poza skalą 1..5");
                    break;
                }
                case "CAR_EXIT":
                    alive--; exited++; lastSnap.Remove(S(e, "id"));
                    break;
                case "STOP_SPAWN":
                    stopSpawn = true;
                    break;
                case "TRAIN_SPAWN":
                    trains[S(e, "id")] = new Train(S(e, "line"), S(e, "dir"), D(e, "v"), D(e, "len"));
                    break;
                case "TRAIN_EXIT":
                    lastSnap.Remove(S(e, "id"));
                    break;
                case "XING":
                {
                    string z = S(e, "zone"), st = S(e, "state");
                    var (prev, since) = xstate.TryGetValue(z, out var xs) ? xs : ("OPEN", t);
                    if (!P.ValidNext.TryGetValue(prev, out var nx) || nx != st)
                        rep.Add("R06", t, $"{z}: niedozwolone przejście {prev} -> {st}");
                    else
                    {
                        long dur = t - since;
                        if (prev == "WARN" && dur < P.T_WARN_MIN) rep.Add("R06", t, $"{z}: WARN trwał {dur} ms < {P.T_WARN_MIN}");
                        if ((prev == "CLOSING" || prev == "OPENING") && dur < P.T_GATE_MIN) rep.Add("R06", t, $"{z}: {prev} trwał {dur} ms < {P.T_GATE_MIN}");
                    }
                    if (st == "CLOSING")
                    {
                        var carsIn = In(z).Where(o => !IsTrain(o)).ToList();
                        if (carsIn.Count > 0) rep.Add("R04", t, $"{z}: opuszczanie szlabanu z samochodami w strefie [{string.Join(", ", carsIn)}]");
                    }
                    xstate[z] = (st, t);
                    bool trainsIn = In(z).Any(IsTrain);
                    if (st == "OPEN") idleSince[z] = null;
                    else if (st == "WARN" && !trainsIn) idleSince[z] = t;
                    break;
                }
                case "ENTER":
                {
                    string o = S(e, "obj"), z = S(e, "zone");
                    var zin = In(z);
                    if (zin.Contains(o)) rep.Add("R00", t, $"{o} ponownie wjeżdża do {z} bez LEAVE");
                    if (xings.Contains(z))
                    {
                        string st = xstate.TryGetValue(z, out var xs) ? xs.St : "OPEN";
                        if (IsTrain(o))
                        {
                            var carsIn = zin.Where(c => !IsTrain(c)).ToList();
                            if (st != "CLOSED" || carsIn.Count > 0)
                                rep.Add("R05", t, $"{o} wjeżdża na {z} (stan {st}, samochody: [{string.Join(", ", carsIn)}])");
                            idleSince[z] = null;
                        }
                        else
                        {
                            if (st != "OPEN") rep.Add("R03", t, $"{o} wjeżdża na {z} przy stanie {st}");
                            if (zin.Any(IsTrain)) rep.Add("R03", t, $"{o} wjeżdża na {z} gdy jest tam pociąg");
                        }
                    }
                    else if (z == "D")
                    {
                        if (zin.Any(IsTrain)) rep.Add("R09", t, $"{o} wjeżdża na D, a jest tam [{string.Join(", ", zin)}]");
                    }
                    else if (z == "LH" || z == "LV")
                    {
                        string d = trains.TryGetValue(o, out var tr) ? tr.Dir : null;
                        if (!lineDir.TryGetValue(z, out var ld)) lineDir[z] = ld = new();
                        var others = ld.Where(kv => kv.Key != o).ToList();
                        if (others.Any(kv => kv.Value != d))
                            rep.Add("R10", t, $"{o} ({d}) wjeżdża na {z}, przeciwny kierunek zajęty: [{string.Join(", ", others.Select(kv => kv.Key + ":" + kv.Value))}]");
                        ld[o] = d;
                    }
                    else if (z == "W")
                    {
                        if (!hasW) rep.Add("R00", t, "zdarzenie W na mapie bez zwężenia");
                        string d = cars.TryGetValue(o, out var c) ? c.Dir : null;
                        var dirs = zin.Where(cars.ContainsKey).Select(x => cars[x].Dir).ToHashSet();
                        if (dirs.Count > 0 && !dirs.Contains(d))
                            rep.Add("R12", t, $"{o} ({d}) wjeżdża do W, a jadą tam [{string.Join(", ", dirs)}]");
                        if (zin.Count + 1 > P.W_CAP) rep.Add("R12", t, $"W: przekroczona pojemność ({zin.Count + 1})");
                        var otherWaiting = wWait.Where(kv => kv.Value.Dir != d && kv.Value.T <= t).Select(kv => kv.Key).ToList();
                        if (d == wRunDir) wRunLen++; else { wRunDir = d; wRunLen = 1; }
                        if (otherWaiting.Count > 0 && wRunLen > P.W_BATCH)
                            rep.Add("R13", t, $"W: {wRunLen}. wjazd z kierunku {d}, a czeka [{string.Join(", ", otherWaiting.Take(3))}]");
                        if (wWait.TryGetValue(o, out var ww))
                        {
                            long waited = t - ww.T;
                            if (waited > P.W_MAX_WAIT) rep.Add("R13", t, $"{o} czekał przed W {waited} ms");
                            wWait.Remove(o);
                        }
                    }
                    zin.Add(o);
                    enterT[(o, z)] = t;
                    break;
                }
                case "LEAVE":
                {
                    string o = S(e, "obj"), z = S(e, "zone");
                    var zin = In(z);
                    if (!zin.Contains(o)) rep.Add("R00", t, $"{o} opuszcza {z} bez wcześniejszego ENTER");
                    zin.Remove(o);
                    long t0 = enterT.TryGetValue((o, z), out var tt) ? tt : t;
                    enterT.Remove((o, z));
                    if (xings.Contains(z) && !IsTrain(o) && t - t0 > P.MAX_XING_DWELL)
                        rep.Add("R08", t, $"{o} przebywał w {z} {t - t0} ms");
                    if (xings.Contains(z) && IsTrain(o))
                    {
                        string st = xstate.TryGetValue(z, out var xs) ? xs.St : "OPEN";
                        if (st != "OPEN" && !zin.Any(IsTrain)) idleSince[z] = t;
                    }
                    if ((z == "LH" || z == "LV") && lineDir.TryGetValue(z, out var ld)) ld.Remove(o);
                    break;
                }
                case "W_WAIT":
                    wWait[S(e, "id")] = (S(e, "dir"), t);
                    break;
                case "SNAP":
                {
                    if (lastSnapT.HasValue && t - lastSnapT.Value > P.SNAP_MAX_DT)
                        rep.Add("R16", t, $"przerwa między SNAP {t - lastSnapT} ms");
                    lastSnapT = t;

                    var lanes = new Dictionary<string, List<(double S, string Id)>>();
                    if (e.TryGetProperty("cars", out var carsEl) && carsEl.ValueKind == JsonValueKind.Array)
                        foreach (var it in carsEl.EnumerateArray())
                        {
                            string cid = it[0].GetString(), lane = it[1].GetString();
                            double s = it[2].GetDouble();
                            if (!lanes.TryGetValue(lane, out var lst)) lanes[lane] = lst = new();
                            lst.Add((s, cid));
                            if (lastSnap.TryGetValue(cid, out var ls))
                            {
                                if (s < ls.S - 0.5) rep.Add("R02", t, $"{cid} cofa się ({F(ls.S)} -> {F(s)})");
                                double dt = (t - ls.T) / 1000.0;
                                if (dt > 0 && cars.TryGetValue(cid, out var c))
                                {
                                    double vmax = c.Vmax * P.V_UNIT, v = (s - ls.S) / dt;
                                    if (v > vmax * P.CAR_V_TOL + 5) rep.Add("R02", t, $"{cid} jedzie {v:0} px/s > vmax {vmax:0}");
                                }
                            }
                            lastSnap[cid] = (t, s);
                        }
                    foreach (var (lane, lst) in lanes)
                    {
                        lst.Sort((a, b) => b.S.CompareTo(a.S)); // od najdalej wysuniętego
                        for (int i = 0; i + 1 < lst.Count; i++)
                        {
                            var (s1, c1) = lst[i]; var (s2, c2) = lst[i + 1];
                            double need = (cars.TryGetValue(c1, out var c) ? c.Len : 0) + P.MIN_GAP;
                            if (s1 - s2 < need - 0.5)
                                rep.Add("R01", t, $"pas {lane}: {c2} za blisko {c1} (odstęp {F(s1 - s2)} < {need})");
                        }
                    }

                    var byLine = new Dictionary<string, List<(double S, string Id)>>();
                    if (e.TryGetProperty("trains", out var trEl) && trEl.ValueKind == JsonValueKind.Array)
                        foreach (var it in trEl.EnumerateArray())
                        {
                            string tid = it[0].GetString(), line = it[1].GetString();
                            double s = it[2].GetDouble();
                            if (!byLine.TryGetValue(line, out var lst)) byLine[line] = lst = new();
                            lst.Add((s, tid));
                            if (lastSnap.TryGetValue(tid, out var ls) && trains.TryGetValue(tid, out var tr))
                            {
                                double dt = (t - ls.T) / 1000.0;
                                if (dt > 0)
                                {
                                    double v = Math.Abs(s - ls.S) / dt;
                                    if (Math.Abs(v - tr.V) > tr.V * P.TRAIN_V_TOL + 2)
                                        rep.Add("R11", t, $"{tid}: prędkość {F(v)} px/s, zadeklarowana {F(tr.V)}");
                                }
                            }
                            lastSnap[tid] = (t, s);
                        }
                    foreach (var (line, lst) in byLine)
                    {
                        lst.Sort((a, b) => a.S.CompareTo(b.S));
                        for (int i = 0; i + 1 < lst.Count; i++)
                        {
                            var (s1, a1) = lst[i]; var (s2, a2) = lst[i + 1];
                            string d = trains.TryGetValue(a1, out var tr1) ? tr1.Dir : null;
                            string rear = d == "+" ? a2 : a1;   // pociąg, którego tył jest między przodami
                            double need = trains.TryGetValue(rear, out var tr) ? tr.Len : 0;
                            if (s2 - s1 < need) rep.Add("R10", t, $"{line}: pociągi {a1} i {a2} nachodzą na siebie");
                        }
                    }
                    break;
                }
                case "END":
                    ended = true;
                    break;
            }
        }

        // podsumowanie
        if (mapId == null) rep.Add("R00", null, "brak poprawnego zdarzenia CONFIG z numerem mapy");
        if (!ended) rep.Add("R15", lastT, "brak zdarzenia END (program nie zakończył się poprawnie)");
        if (exited < P.TARGET_EXITED) rep.Add("R15", lastT, $"wyjechało tylko {exited} samochodów (< {P.TARGET_EXITED})");
        if (spawned - exited != alive) rep.Add("R15", lastT, "niespójny bilans CAR_SPAWN/CAR_EXIT");
        if (mapId != null)
        {
            var seen = events.Where(x => x.Ev == "XING").Select(x => S(x.E, "zone")).ToHashSet();
            foreach (var z in xings.Where(q => !seen.Contains(q))) rep.Add("R06", null, $"przejazd {z} ani razu nie zmienił stanu");
        }
        if (!reachedMin) rep.Add("R14", null, $"nigdy nie było {P.N_MIN_CARS} samochodów naraz");

        Console.WriteLine($"Walidator - mapa {mapId}, zdarzeń: {events.Count}, czas symulacji: {lastT} ms");
        Console.WriteLine($"Samochody: utworzone {spawned}, wyjechały {exited}; pociągi: {trains.Count}");
        Console.WriteLine(new string('-', 72));
        int total = 0;
        foreach (var (id, desc) in P.Rules)
        {
            var list = rep.V[id];
            total += list.Count;
            Console.WriteLine($"[{(list.Count == 0 ? "OK  " : "BŁĄD")}] {id} {desc}" + (list.Count > 0 ? $"  ({list.Count} naruszeń)" : ""));
            foreach (var (tt, msg) in list.Take(maxEx)) Console.WriteLine($"        t={tt}: {msg}");
        }
        Console.WriteLine(new string('-', 72));
        Console.WriteLine("WYNIK: " + (total == 0 ? "ZALICZONY (0 naruszeń)" : $"NIEZALICZONY ({total} naruszeń)"));

        if (jsonOut != null)
        {
            var obj = rep.V.ToDictionary(kv => kv.Key, kv => kv.Value.Select(x => new object[] { x.T, x.Msg }).ToList());
            File.WriteAllText(jsonOut, JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        }
        return total == 0 ? 0 : 1;
    }
}
