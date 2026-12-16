// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Posterunek ruchu (stacja, posterunek odgałęźny, mijanka…) – obszar w UT (PLAN_EDYTOR_UT.md § 7 pkt 5): tory przypisane do posterunku
/// (<see cref="UtTrack.Post"/>), rozjazdy i urządzenia dziedziczą posterunek z toru. Kod (np. „LW”) jest przedrostkiem nazw obiektów
/// w symulatorze, nazwa – opisem na obrazach.
/// </summary>
public class UtPost
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    /// <summary>Kod posterunku (np. „LW”) – wpisuje projektant.</summary>
    public string Kod { get; set; } = "";
    /// <summary>Nazwa (np. „Łódź Widzew”).</summary>
    public string Nazwa { get; set; } = "";
}

/// <summary>
/// Szlak z blokadą liniową (PLAN_EDYTOR_ZOBRAZOWANIA.md § 6 pkt 3, decyzja właściciela 2026-10-17: szlaki definiuje się w UT).
/// Końce: semafor wjazdowy posterunku albo koniec toru na granicy obszaru (posterunek sąsiedni spoza obszaru). Tory szlaku
/// program wyznacza z układu – po torach między końcami (<see cref="Szlaki.Droga"/>).
/// </summary>
public class UtLine
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    /// <summary>Oznaczenie szlaku (np. „1A”, „2ŁW”) – wpisuje projektant.</summary>
    public string Numer { get; set; } = "";
    /// <summary>Nazwa pełna (np. „Łódź Widzew – Łódź Andrzejów”) – propozycja z posterunków na końcach (<see cref="Szlaki.ProponujNazwy"/>).</summary>
    public string Nazwa { get; set; } = "";
    /// <summary>Nazwa skrócona (np. „ŁW – ŁA”).</summary>
    public string NazwaSkr { get; set; } = "";
    /// <summary>Numer linii kolejowej (np. „17”).</summary>
    public string Linia { get; set; } = "";
    /// <summary>Numer toru szlakowego (np. „1”, „2”).</summary>
    public string Tor { get; set; } = "";
    /// <summary>Rodzaj blokady liniowej (<see cref="Typy"/>, kody jak w symulatorze).</summary>
    public string Typ { get; set; } = Sbl;
    /// <summary>Stawność SBL: 2, 3 albo 4 (KOMPUTERY.pdf 1.6.1).</summary>
    public int Stawnosc { get; set; } = 3;
    /// <summary>Kierunek pociągów o numerach parzystych (EDR wymusza parzystość numeru w dzienniku ruchu):
    /// 0 – nie ustalono, 1 – od końca 1 do końca 2, 2 – od końca 2 do końca 1. Ustala projektant.</summary>
    public int Parzysty { get; set; }
    /// <summary>Dwa końce szlaku.</summary>
    public List<UtLineEnd> Konce { get; set; } = new();

    public const string Sbl = "sbl", Sbl1 = "sbl1", Pol = "pol", Pol1 = "pol1", C = "c", C1 = "c1", Tel = "tel";
    public static readonly (string Key, string Name)[] Typy =
    {
        (Sbl, "SBL dwukierunkowa (samoczynna)"), (Sbl1, "SBL jednokierunkowa"), (Pol, "PBL dwukierunkowa (półsamoczynna)"),
        (Pol1, "PBL jednokierunkowa"), (C, "PBL typu C dwukierunkowa (trzyokienkowa)"), (C1, "PBL typu C jednokierunkowa"),
        (Tel, "bez blokady – telefoniczne zapowiadanie"),
    };
    public bool Samoczynna => Typ is Sbl or Sbl1;
}

/// <summary>
/// Koniec szlaku: semafor wjazdowy (<see cref="Semafor"/>), miejsce na torze (<see cref="Track"/> + <see cref="S"/>) albo koniec toru
/// na granicy obszaru (<see cref="Track"/> + <see cref="AtStart"/>).
/// </summary>
public class UtLineEnd
{
    /// <summary>Semafor wjazdowy posterunku na końcu szlaku (id urządzenia); null – miejsce albo koniec toru na granicy obszaru.</summary>
    public string Semafor { get; set; }
    public string Track { get; set; }
    public bool AtStart { get; set; }
    /// <summary>Miejsce na torze [m od początku toru] – koniec szlaku w środku toru (granica obszaru); null – koniec toru (<see cref="AtStart"/>).</summary>
    public double? S { get; set; }
    /// <summary>Posterunek sąsiedni spoza obszaru (koniec na granicy obszaru), np. „Łódź Andrzejów”.</summary>
    public string Sasiad { get; set; } = "";
    /// <summary>Oznaczenie końca szlaku na pulpicie (np. „1A”, „1G”) – puste: numer szlaku.</summary>
    public string Oznaczenie { get; set; } = "";
}

/// <summary>Kawałek toru należący do szlaku: tor, km od–do [m w terenie od początku toru] (S0 ≤ S1).</summary>
public record SzlakKawalek(string Track, double S0, double S1)
{
    public bool Contains(double s, double tol = 0.01) => s > S0 + tol && s < S1 - tol;
}

/// <summary>Droga szlaku: kawałki torów od końca 1 do końca 2, semafory odstępowe po drodze, uwagi; Err – drogi brak.</summary>
public record SzlakDroga(List<SzlakKawalek> Kawalki, List<UtDevice> Semafory, List<string> Uwagi, string Err)
{
    public double Dlugosc => Kawalki.Sum(k => k.S1 - k.S0);
}

/// <summary>Szlaki: droga po torach, przynależność miejsca toru do szlaku albo posterunku, kontrola.</summary>
public static class Szlaki
{
    /// <summary>Opis końca szlaku (do paneli i uwag).</summary>
    public static string Opis(UtProject p, UtLineEnd e)
    {
        if (e.Semafor != null)
        {
            var d = p.Devices.FirstOrDefault(x => x.Id == e.Semafor);
            var post = d != null ? Posterunki.Of(p, d.Track) : null;
            return d == null ? "semafor (usunięty)" : $"semafor {d.Name}" + (post != null ? $" ({post.Kod})" : "");
        }
        var t = p.Tracks.FirstOrDefault(x => x.Id == e.Track);
        var nr = t?.Number.Length > 0 ? t.Number : "?";
        return (e.S is double s ? $"tor {nr} km {s:0} m" : $"{(e.AtStart ? "początek" : "koniec")} toru {nr}") + (e.Sasiad.Length > 0 ? $" – {e.Sasiad}" : " – granica obszaru");
    }

    /// <summary>Koniec szlaku z miejsca na torze: przy samym końcu toru (do 1 m) – koniec toru, inaczej miejsce w środku toru.</summary>
    public static UtLineEnd Miejsce(string track, double s, double len) =>
        s < 1 ? new() { Track = track, AtStart = true } : s > len - 1 ? new() { Track = track, AtStart = false } : new() { Track = track, S = Math.Round(s, 2) };

    /// <summary>Kierunek wzdłuż km toru końca <paramref name="i"/> w głąb drogi szlaku (+1 / −1); null – brak drogi.</summary>
    public static int? WGlab(UtProject p, UtLine l, int i, SzlakDroga d = null)
    {
        d ??= Droga(p, l);
        if (d.Err != null || d.Kawalki.Count == 0) return null;
        var k = i == 0 ? d.Kawalki[0] : d.Kawalki[^1];
        var r = Topologia.Routes(p);
        if (Start(p, l.Konce[i], r) is not var (_, s, _)) return null;
        return Math.Abs(k.S0 - s) < Math.Abs(k.S1 - s) ? 1 : -1;
    }

    /// <summary>
    /// Miejsce końca szlaku i kierunki wyjścia z niego w głąb szlaku: tor, km, kierunki wzdłuż km (+1 / −1). Semafor – obie strony
    /// (najpierw przeciwna do kierunku działania, jak przy wjazdowym), bo zwrot semafora nie wyznacza szlaku; koniec toru – w głąb toru.
    /// </summary>
    static (string Track, double S, int[] Dirs)? Start(UtProject p, UtLineEnd e, Dictionary<string, TrasaResult> r)
    {
        if (e.Semafor != null)
        {
            var d = p.Devices.FirstOrDefault(x => x.Id == e.Semafor);
            if (d == null || !r.ContainsKey(d.Track)) return null;
            int pierwszy = d.Dir == 0 ? 1 : -d.Dir;
            // semafor na samym końcu toru bywa zapisany o kilka cm za końcem (km zaokrąglony) – w obrębie toru
            return (d.Track, Math.Clamp(d.S, 0, r[d.Track].Length), new[] { pierwszy, -pierwszy });
        }
        if (e.Track == null || !r.TryGetValue(e.Track, out var rt)) return null;
        if (e.S is double sv) return (e.Track, Math.Clamp(sv, 0, rt.Length), new[] { 1, -1 });
        return (e.Track, e.AtStart ? 0 : rt.Length, new[] { e.AtStart ? 1 : -1 });
    }

    /// <summary>
    /// Droga szlaku po torach od końca 1 do końca 2: z końca 1 w tę stronę, w którą da się dojść do końca 2 (zwrot semaforów na końcach
    /// nie ma znaczenia), przez styki końców torów (nie przez rozjazdy; przy kilku torach najpierw najbardziej na wprost, potem pozostałe),
    /// do semafora albo końca toru końca 2. Gdy dojść się da w obie strony – krótsza droga.
    /// </summary>
    public static SzlakDroga Droga(UtProject p, UtLine l, Dictionary<string, TrasaResult> r = null, List<Styk> styki = null)
    {
        var uw = new List<string>();
        if (l.Konce.Count != 2) return new(new(), new(), uw, "szlak bez dwóch końców");
        r ??= Topologia.Routes(p);
        if (Start(p, l.Konce[0], r) is not var (track, s, dirs)) return new(new(), new(), uw, $"koniec 1 ({Opis(p, l.Konce[0])}) – brak toru albo semafora");
        if (Start(p, l.Konce[1], r) is not var (bTrack, bS, _)) return new(new(), new(), uw, $"koniec 2 ({Opis(p, l.Konce[1])}) – brak toru albo semafora");
        styki ??= Topologia.Styki(p, r);
        List<SzlakKawalek> best = null; List<string> bestUw = null; var errs = new List<string>();
        foreach (var dir in dirs)
        {
            var res = new List<SzlakKawalek>(); var u = new List<string>(); string e = null; int kroki = 0;
            if (!Szukaj(p, r, styki, track, s, dir, bTrack, bS, res, u, new HashSet<string>(), ref e, ref kroki)) { if (e != null && !errs.Contains(e)) errs.Add(e); continue; }
            if (best == null || res.Sum(k => k.S1 - k.S0) < best.Sum(k => k.S1 - k.S0)) { best = res; bestUw = u; }
        }
        // błąd z każdej strony szukania (z semafora – w obie strony)
        if (best == null) return Wynik(p, new(), uw, $"brak drogi po torach do końca 2 ({Opis(p, l.Konce[1])})" + (errs.Count > 0 ? $" – {string.Join("; ", errs)}" : ""));
        return Wynik(p, best, bestUw, null);
    }

    /// <summary>Szukanie drogi w głąb (krok drogi szlaku): z miejsca na torze w kierunku dir do końca 2; res – kawałki od startu.</summary>
    static bool Szukaj(UtProject p, Dictionary<string, TrasaResult> r, List<Styk> styki, string track, double s, int dir, string bTrack, double bS,
        List<SzlakKawalek> res, List<string> uw, HashSet<string> seen, ref string err, ref int kroki)
    {
        if (++kroki > 2000) { err ??= "droga szlaku za długa"; return false; }
        // koniec 2 na tym torze, przed nami
        if (track == bTrack && (dir > 0 ? bS >= s - 0.05 : bS <= s + 0.05)) { res.Add(new(track, Math.Min(s, bS), Math.Max(s, bS))); return true; }
        if (!seen.Add(track + (dir > 0 ? "+" : "-"))) { err ??= "droga szlaku zawraca w pętli"; return false; }
        double se = dir > 0 ? r[track].Length : 0;
        bool atStart = se == 0;
        var dalej = Dalej(styki, track, atStart, se);
        if (dalej.Count == 0) { err ??= $"droga urywa się na {(atStart ? "początku" : "końcu")} toru {Nr(p, track)}"; return false; }
        res.Add(new(track, Math.Min(s, se), Math.Max(s, se)));
        foreach (var (nt, fromStart) in WgProstosci(r, track, atStart, dalej))
        {
            int n = res.Count, nu = uw.Count;
            if (dalej.Count > 1) uw.Add($"na {(atStart ? "początku" : "końcu")} toru {Nr(p, track)} schodzą się {dalej.Count + 1} tory – droga szlaku poszła torem {Nr(p, nt)}");
            if (Szukaj(p, r, styki, nt, fromStart ? 0 : r[nt].Length, fromStart ? 1 : -1, bTrack, bS, res, uw, seen, ref err, ref kroki)) return true;
            res.RemoveRange(n, res.Count - n); uw.RemoveRange(nu, uw.Count - nu);
        }
        res.RemoveAt(res.Count - 1); seen.Remove(track + (dir > 0 ? "+" : "-"));
        return false;
    }

    static string Nr(UtProject p, string track) => p.Tracks.FirstOrDefault(x => x.Id == track) is UtTrack t && t.Number.Length > 0 ? t.Number : "(bez numeru)";

    /// <summary>Tory dalej za końcem toru (styki koniec – koniec): tor i czy wchodzi się od jego początku.</summary>
    static List<(string Track, bool FromStart)> Dalej(List<Styk> styki, string track, bool atStart, double se) =>
        styki.Where(x => x.Track == track && x.AtStart == atStart && x.OtherEnd).Select(x => (x.Other, x.OtherS < 1e-6))
            .Concat(styki.Where(x => x.Other == track && x.OtherEnd && Math.Abs(x.OtherS - se) < 0.06).Select(x => (x.Track, x.AtStart)))
            .Distinct().ToList();

    /// <summary>Spośród torów za stykiem – najbardziej na wprost (najmniejsza zmiana kierunku jazdy).</summary>
    static (string Track, bool FromStart) Prosto(Dictionary<string, TrasaResult> r, string track, bool atStart, List<(string Track, bool FromStart)> dalej) =>
        WgProstosci(r, track, atStart, dalej).First();

    /// <summary>Tory za stykiem od najbardziej na wprost.</summary>
    static IEnumerable<(string Track, bool FromStart)> WgProstosci(Dictionary<string, TrasaResult> r, string track, bool atStart, List<(string Track, bool FromStart)> dalej)
    {
        var rt = r[track]; double azOut = atStart ? rt.At(0).Az + Math.PI : rt.At(rt.Length).Az;
        return dalej.OrderBy(x =>
        {
            var rn = r[x.Track]; double az = x.FromStart ? rn.At(0).Az : rn.At(rn.Length).Az + Math.PI;
            return Math.Abs(Math.IEEERemainder(az - azOut, 2 * Math.PI));
        }).ToList();
    }

    /// <summary>Propozycja szlaku z miejsca na torze: końce, droga, uwagi, błąd (null – można utworzyć).</summary>
    public record Propozycja(UtLineEnd A, UtLineEnd B, SzlakDroga Droga, List<string> Uwagi, string Err);

    /// <summary>
    /// Szlak z miejsca na torze (narzędzie Szlak, PLAN_EDYTOR_UT.md § 5j): od klikniętego miejsca w obie strony po torach – wzdłuż toru
    /// (przez rozjazdy po torze zasadniczym), przez styki końców torów (przy kilku – najbardziej na wprost) – do pierwszego semafora
    /// wjazdowego działającego w stronę marszu (ze szlaku do posterunku) albo do końca toru bez dalszego połączenia (granica obszaru).
    /// Semafor bez funkcji na torze posterunku też kończy szlak (z uwagą); na torze bez posterunku to odstępowy. Granicą posterunku są
    /// semafory wjazdowe, nie przypisanie toru (tor bywa jednym ciągiem przez stację i szlaki): gdy w marszu pierwszy jest semafor wjazdowy
    /// odwrócony (działający od stacji na szlak), miejsce leży w obrębie posterunku – błąd. Szlak nie wchodzi na tory posterunku: na jego
    /// granicy kończy się na ostatnim semaforze w stronę stacji (gdy nie jest wjazdowy – uwaga), nawet jeśli dalej stoi inny wjazdowy.
    /// </summary>
    public static Propozycja Proponuj(UtProject p, string track, double s, Dictionary<string, TrasaResult> r = null, List<Styk> styki = null)
    {
        r ??= Topologia.Routes(p); styki ??= Topologia.Styki(p, r);
        var uw = new List<string>();
        if (p.Tracks.FirstOrDefault(x => x.Id == track) is not UtTrack t0 || !r.TryGetValue(track, out var r0) || r0.Elements.Count == 0) return new(null, null, null, uw, "brak toru");
        var a = Idz(p, track, s, -1, r, styki, uw, out var ea); var b = Idz(p, track, s, 1, r, styki, uw, out var eb);
        if (a == null || b == null)
        {
            // tor stacyjny bez wyjścia na szlak w żadną stronę – to po prostu miejsce w obrębie posterunku
            if (t0.Post != null && (ea ?? eb ?? "").StartsWith("tor ")) return new(null, null, null, uw, $"tor {Nr(p, track)} leży w obrębie posterunku {Posterunki.Of(p, track)?.Kod} – najedź na tor szlaku (przed semaforem wjazdowym)");
            return new(a, b, null, uw, ea ?? eb);
        }
        var d = Droga(p, new UtLine { Konce = new() { a, b } }, r, styki);
        // rozjazdy na drodze: szlak bywa z bocznicą, ale zwykle to znak, że tory stacji nie mają posterunku albo semafor wjazdowy – funkcji
        var rz = p.Turnouts.Where(z => d.Kawalki.Any(k => k.Track == z.Track && k.Contains(z.S, 0.5))).Select(z => z.Number).Distinct().ToList();
        if (rz.Count > 0) uw.Add($"na drodze szlaku {(rz.Count > 1 ? "rozjazdy" : "rozjazd")} {string.Join(", ", rz.Take(6))}{(rz.Count > 6 ? "…" : "")} – czy to na pewno szlak? Przypisz tory stacji do posterunku albo ustaw semaforom funkcję „wjazdowy”");
        return new(a, b, d, uw.Concat(d.Uwagi).Distinct().ToList(), d.Err);
    }

    /// <summary>
    /// Szlak z zaznaczonych torów (funkcja „szlak” w panelu toru): tory muszą tworzyć jeden ciąg przez styki końców. Na każdym wolnym końcu
    /// ciągu – semafor do 30 m od końca (na tym torze albo na torze dalej, bez odstępowych i powtarzaczy; wjazdowy najpierw), inaczej
    /// koniec toru. FreeTrack, FreeAtStart – wolny koniec ciągu.
    /// </summary>
    public static (List<(UtLineEnd E, string FreeTrack, bool FreeAtStart)> Konce, string Err) ZTorow(UtProject p, IEnumerable<string> tracks, Dictionary<string, TrasaResult> r = null, List<Styk> styki = null)
    {
        r ??= Topologia.Routes(p); styki ??= Topologia.Styki(p, r);
        var T = tracks.Where(x => r.TryGetValue(x, out var rt) && rt.Elements.Count > 0).ToHashSet();
        if (T.Count == 0) return (null, "nie zaznaczono torów");
        var wolne = new List<(string Track, bool AtStart)>();
        foreach (var t in T)
            foreach (var at in new[] { true, false })
                if (!Dalej(styki, t, at, at ? 0 : r[t].Length).Any(x => T.Contains(x.Track))) wolne.Add((t, at));
        if (wolne.Count == 0) return (null, "zaznaczone tory tworzą pętlę");
        // jeden ciąg: od wolnego końca przez styki dochodzi się do wszystkich torów
        var byl = new HashSet<string> { wolne[0].Track }; var kolejka = new Queue<string>(byl);
        while (kolejka.Count > 0)
        {
            var t = kolejka.Dequeue();
            foreach (var at in new[] { true, false })
                foreach (var n in Dalej(styki, t, at, at ? 0 : r[t].Length)) if (T.Contains(n.Track) && byl.Add(n.Track)) kolejka.Enqueue(n.Track);
        }
        if (wolne.Count != 2 || byl.Count != T.Count)
            return (null, $"zaznaczone tory nie tworzą jednego ciągu (tory {string.Join(", ", T.Select(x => Nr(p, x)))}) – zaznacz tory szlaku po kolei, połączone końcami");
        UtLineEnd Kon(string t, bool at)
        {
            double se = at ? 0 : r[t].Length;
            var kand = new List<(UtDevice D, double Dist)>();
            bool Ok(UtDevice d) => d.Kind == UtDevice.Semafor && !d.Powtarzajacy && d.Funkcja is not (UtDevice.FOdstepowy or UtDevice.FPowtarzacz);
            kand.AddRange(p.Devices.Where(d => d.Track == t && Ok(d) && Math.Abs(d.S - se) <= 30).Select(d => (d, Math.Abs(d.S - se))));
            foreach (var (nt, fromStart) in Dalej(styki, t, at, se).Where(x => !T.Contains(x.Track)))
            {
                double ne = fromStart ? 0 : r[nt].Length;
                kand.AddRange(p.Devices.Where(d => d.Track == nt && Ok(d) && Math.Abs(d.S - ne) <= 30).Select(d => (d, Math.Abs(d.S - ne))));
            }
            var best = kand.OrderBy(x => x.D.Funkcja == UtDevice.FWjazdowy ? 0 : 1).ThenBy(x => x.Dist).FirstOrDefault().D;
            return best != null ? new UtLineEnd { Semafor = best.Id } : new UtLineEnd { Track = t, AtStart = at };
        }
        return (wolne.Select(w => (Kon(w.Track, w.AtStart), w.Track, w.AtStart)).ToList(), null);
    }

    /// <summary>
    /// Szlak <paramref name="l"/> rozszerzony o tory <paramref name="nowe"/>: ciąg z torów drogi i nowych (<see cref="ZTorow"/>), dawny koniec
    /// zostaje, gdy ciąg kończy się za nim na jego torze. Wynik – nowe końce (w kolejności dawnych) albo błąd.
    /// </summary>
    public static (List<UtLineEnd> Konce, string Err) Rozszerz(UtProject p, UtLine l, IEnumerable<string> nowe, Dictionary<string, TrasaResult> r = null, List<Styk> styki = null)
    {
        r ??= Topologia.Routes(p); styki ??= Topologia.Styki(p, r);
        var d = Droga(p, l, r, styki);
        var stare = d.Err == null && d.Kawalki.Count > 0 ? d.Kawalki.Select(k => k.Track).ToList() : new();
        var (kon, err) = ZTorow(p, stare.Concat(nowe), r, styki);
        if (err != null) return (null, err);
        // dawny koniec zostaje, gdy za nim (na zewnątrz drogi) koniec jego toru jest nadal wolnym końcem ciągu
        var res = kon.Select(k => k.E).ToList(); var uzyte = new bool[2]; int[] gdzie = { -1, -1 };
        if (stare.Count > 0)
            for (int i = 0; i < 2; i++)
            {
                var tor = i == 0 ? d.Kawalki[0].Track : d.Kawalki[^1].Track;
                if (WGlab(p, l, i, d) is not int wg) continue;
                bool naPoczatku = -wg < 0;
                int j = Enumerable.Range(0, 2).FirstOrDefault(x => !uzyte[x] && kon[x].FreeTrack == tor && kon[x].FreeAtStart == naPoczatku, -1);
                if (j >= 0) { res[j] = l.Konce[i]; uzyte[j] = true; gdzie[i] = j; }
            }
        // kolejność jak dawniej (koniec 1 – przy dawnym końcu 1)
        if (gdzie[0] == 1 || gdzie[1] == 0) res.Reverse();
        return (res, null);
    }

    static UtLineEnd Idz(UtProject p, string track, double s, int dir, Dictionary<string, TrasaResult> r, List<Styk> styki, List<string> uw, out string err)
    {
        err = null; var seen = new HashSet<string>();
        string post0 = p.Tracks.FirstOrDefault(x => x.Id == track)?.Post;     // posterunek miejsca startu (tor szlaku – zwykle żaden)
        UtDevice ostatni = null;                                               // ostatni semafor w stronę marszu (kandydat na koniec przy granicy posterunku)
        for (int k = 0; k < 500; k++)
        {
            var t = p.Tracks.First(x => x.Id == track); double len = r[track].Length, se = dir > 0 ? len : 0;
            // semafory działające w stronę marszu, przed nami na tym torze
            var sem = p.Devices.Where(d => d.Kind == UtDevice.Semafor && d.Track == track && (dir > 0 ? d.S > s + 1e-6 : d.S < s - 1e-6))
                .OrderBy(d => dir * d.S).ToList();
            var wj = sem.FirstOrDefault(d => d.Funkcja == UtDevice.FWjazdowy || (d.Dir == dir && string.IsNullOrEmpty(d.Funkcja) && t.Post != null));
            // wjazdowy odwrócony: na torze posterunku – miejsce w obrębie posterunku; na torze szlaku (bez posterunku) zwrot semafora
            // nie przesądza o szlaku – koniec szlaku z uwagą
            if (wj != null && wj.Dir != dir && post0 == null)
            {
                uw.Add($"semafor {wj.Name} na końcu szlaku zwrócony w stronę szlaku – sprawdź zwrot (wjazdowy działa dla jazdy ze szlaku do posterunku)");
                return new UtLineEnd { Semafor = wj.Id };
            }
            if (wj != null && wj.Dir != dir)
            {
                var po = Posterunki.Of(p, wj.Track);
                err = $"to miejsce leży w obrębie posterunku{(po != null ? " " + po.Kod : "")} (za semaforem wjazdowym {wj.Name}) – najedź na tor szlaku przed semaforem wjazdowym";
                return null;
            }
            if (wj != null)
            {
                if (wj.Funkcja != UtDevice.FWjazdowy) uw.Add($"semafor {wj.Name} na końcu szlaku nie ma funkcji – ustaw „wjazdowy”");
                return new UtLineEnd { Semafor = wj.Id };
            }
            ostatni = sem.LastOrDefault(d => d.Dir == dir && d.Funkcja is not (UtDevice.FOdstepowy or UtDevice.FPowtarzacz)) ?? ostatni;
            if (!seen.Add(track + (dir > 0 ? "+" : "-"))) { err = "droga zawraca w pętli – wskaż końce ręcznie (Ctrl + klik)"; return null; }
            bool atStart = se == 0;
            var dalej = Dalej(styki, track, atStart, se);
            if (dalej.Count == 0)
            {
                // koniec toru: granica obszaru (zaznaczona albo tor poza posterunkami); tor posterunku bez zaznaczenia – brak wjazdowego
                if (t.Post != null && !(atStart ? t.OpenStart : t.OpenEnd)) { err = $"tor {Nr(p, track)} posterunku {Posterunki.Of(p, track)?.Kod} kończy się bez semafora wjazdowego w tę stronę – postaw go albo wskaż końce ręcznie (Ctrl + klik)"; return null; }
                return new UtLineEnd { Track = track, AtStart = atStart };
            }
            var (nt, fromStart) = Prosto(r, track, atStart, dalej);
            if (dalej.Count > 1) uw.Add($"na {(atStart ? "początku" : "końcu")} toru {Nr(p, track)} schodzą się tory – szlak poszedł najbardziej na wprost (tor {Nr(p, nt)})");
            // wejście na tor posterunku (innego niż miejsce startu): szlak kończy się na granicy – na ostatnim semaforze w stronę stacji
            // przed nią (jakakolwiek funkcja poza odstępowym – z uwagą), inaczej na pierwszym na torze posterunku
            var np = p.Tracks.First(x => x.Id == nt).Post;
            if (np != null && np != post0)
            {
                var kod = p.Posts.FirstOrDefault(x => x.Id == np)?.Kod;
                var kand = ostatni ?? p.Devices.Where(d => d.Kind == UtDevice.Semafor && d.Track == nt && d.Dir == (fromStart ? 1 : -1))
                    .OrderBy(d => fromStart ? d.S : -d.S).FirstOrDefault();
                if (kand == null) { err = $"na granicy posterunku {kod} (tor {Nr(p, nt)}) brak semafora w stronę stacji – postaw semafor wjazdowy albo wskaż końce ręcznie (Ctrl + klik)"; return null; }
                if (kand.Funkcja != UtDevice.FWjazdowy)
                    uw.Add($"semafor {kand.Name} na granicy posterunku {kod} ma funkcję „{(string.IsNullOrEmpty(kand.Funkcja) ? "brak" : kand.Funkcja)}” – na końcu szlaku powinien być wjazdowy");
                return new UtLineEnd { Semafor = kand.Id };
            }
            track = nt; s = fromStart ? -1e-3 : r[nt].Length + 1e-3; dir = fromStart ? 1 : -1;
        }
        err = "droga za długa"; return null;
    }

    /// <summary>
    /// Nazwy szlaku z końców: pełna „posterunek 1 – posterunek 2” (nazwa posterunku semafora wjazdowego albo posterunek sąsiedni przy
    /// końcu na granicy obszaru) i skrócona z kodów (posterunek sąsiedni – pierwsze litery wyrazów, np. „Łódź Andrzejów” → „ŁA”).
    /// </summary>
    public static (string Pelna, string Skr) ProponujNazwy(UtProject p, UtLine l)
    {
        (string N, string K) Koniec(UtLineEnd e)
        {
            if (e.Semafor != null && p.Devices.FirstOrDefault(x => x.Id == e.Semafor) is UtDevice d && Posterunki.Of(p, d.Track) is UtPost po)
                return (po.Nazwa.Length > 0 ? po.Nazwa : po.Kod, po.Kod.Length > 0 ? po.Kod : Skrot(po.Nazwa));
            if (e.Sasiad.Length > 0) return (e.Sasiad, Skrot(e.Sasiad));
            return ("?", "?");
        }
        var ks = l.Konce.Select(Koniec).ToList();
        if (ks.Count < 2) return ("", "");
        return ($"{ks[0].N} – {ks[1].N}", $"{ks[0].K} – {ks[1].K}");
    }

    /// <summary>Skrót nazwy posterunku: pierwsze litery wyrazów (wielkie), np. „Łódź Andrzejów” → „ŁA”, „Koluszki” → „K”.</summary>
    public static string Skrot(string nazwa) =>
        string.Concat(nazwa.Split(new[] { ' ', '-', '–' }, StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetter(w[0])).Select(w => char.ToUpper(w[0])));

    static SzlakDroga Wynik(UtProject p, List<SzlakKawalek> k, List<string> uw, string err)
    {
        // semafory na szlaku (bez semaforów końców), w kolejności drogi
        var sem = new List<UtDevice>();
        foreach (var kw in k)
            sem.AddRange(p.Devices.Where(d => d.Kind == UtDevice.Semafor && d.Track == kw.Track && kw.Contains(d.S)).OrderBy(d => d.S));
        return new(k, sem, uw, err);
    }

    /// <summary>Drogi wszystkich szlaków (do przynależności miejsc i kontroli).</summary>
    public static Dictionary<string, SzlakDroga> Drogi(UtProject p, Dictionary<string, TrasaResult> r = null, List<Styk> styki = null)
    {
        r ??= Topologia.Routes(p); styki ??= Topologia.Styki(p, r);
        return p.Lines.ToDictionary(l => l.Id, l => Droga(p, l, r, styki));
    }

    /// <summary>Szlak, do którego należy miejsce toru (null – posterunek albo nic).</summary>
    public static UtLine At(UtProject p, Dictionary<string, SzlakDroga> drogi, string track, double s) =>
        p.Lines.FirstOrDefault(l => drogi.TryGetValue(l.Id, out var d) && d.Kawalki.Any(k => k.Track == track && k.Contains(s)));

    /// <summary>Kontrola szlaków: numer, końce, droga, funkcje semaforów na szlaku i na końcach.</summary>
    public static List<(bool Error, string Text, string Track, double S, string Id)> Check(UtProject p, Dictionary<string, SzlakDroga> drogi)
    {
        var res = new List<(bool, string, string, double, string)>();
        Dictionary<string, TrasaResult> rt = null; OdcinkiResult odc = null;
        foreach (var l in p.Lines)
        {
            var nm = $"szlak {(l.Numer.Length > 0 ? l.Numer : "(bez numeru)")}";
            var d = drogi[l.Id];
            var (tr, s0) = d.Kawalki.Count > 0 ? (d.Kawalki[0].Track, (d.Kawalki[0].S0 + d.Kawalki[0].S1) / 2) : (l.Konce.FirstOrDefault()?.Track, 0.0);
            if (l.Numer.Length == 0) res.Add((true, "szlak bez numeru", tr, s0, l.Id));
            else if (p.Lines.Any(x => x.Id != l.Id && x.Numer == l.Numer) && p.Lines.First(x => x.Numer == l.Numer).Id == l.Id) res.Add((true, $"numer szlaku {l.Numer} powtórzony", tr, s0, l.Id));
            if (d.Err != null) { res.Add((true, $"{nm}: {d.Err}", tr, s0, l.Id)); continue; }
            foreach (var u in d.Uwagi) res.Add((false, $"{nm}: {u}", tr, s0, l.Id));
            foreach (var e in l.Konce)
            {
                if (e.Semafor != null && p.Devices.FirstOrDefault(x => x.Id == e.Semafor) is UtDevice sd && sd.Funkcja != UtDevice.FWjazdowy)
                    res.Add((false, $"{nm}: na końcu {Opis(p, e)} – funkcja semafora powinna być „wjazdowy”", sd.Track, sd.S, l.Id));
                // zwrot wjazdowego tylko jako uwaga – nie wpływa na drogę szlaku
                else if (e.Semafor != null && p.Devices.FirstOrDefault(x => x.Id == e.Semafor) is UtDevice wd && wd.Dir != 0
                    && (e == l.Konce[0] ? d.Kawalki[0] : d.Kawalki[^1]) is var k && k.Track == wd.Track && k.S1 - k.S0 > 0.05
                    && (Math.Abs(k.S0 - wd.S) < 0.05) == (wd.Dir > 0))
                    res.Add((false, $"{nm}: semafor wjazdowy {wd.Name} zwrócony w stronę szlaku – działa dla jazdy z posterunku na szlak", wd.Track, wd.S, l.Id));
                if (e.Semafor == null && e.S == null && p.Tracks.FirstOrDefault(x => x.Id == e.Track) is UtTrack t && !(e.AtStart ? t.OpenStart : t.OpenEnd))
                    res.Add((false, $"{nm}: koniec {Opis(p, e)} nie jest zaznaczony jako granica obszaru", e.Track, 0, l.Id));
                if (e.Semafor == null && e.Sasiad.Length == 0) res.Add((false, $"{nm}: na końcu {Opis(p, e)} brak nazwy posterunku sąsiedniego", e.Track, 0, l.Id));
            }
            foreach (var sd in d.Semafory.Where(x => x.Funkcja is not (UtDevice.FOdstepowy or UtDevice.FPowtarzacz)))
                res.Add((false, $"{nm}: semafor {sd.Name} na szlaku – funkcja powinna być „odstępowy”", sd.Track, sd.S, l.Id));
            if (!l.Samoczynna && d.Semafory.Any(x => x.Funkcja == UtDevice.FOdstepowy))
                res.Add((false, $"{nm}: semafory odstępowe na szlaku bez SBL ({UtLine.Typy.First(x => x.Key == l.Typ).Name})", tr, s0, l.Id));
            // jak Odcinki.Check – dopóki odcinki nie są projektowane, bez uwag
            if (l.Samoczynna && p.Sections.Count > 0 && d.Semafory.Any(x => x.Funkcja == UtDevice.FOdstepowy))
            {
                rt ??= Topologia.Routes(p); odc ??= Odcinki.Compute(p, rt);
                foreach (var (sd, nast) in OdstepyBezGranicy(p, l, d, rt, odc))
                    res.Add((false, $"{nm}: między semaforem odstępowym {sd.Name} a {(nast != null ? "semaforem " + nast.Name : "końcem szlaku")} brak granicy odcinka (licznik osi, złącze) – odstęp nie ma osobnej kontroli niezajętości", sd.Track, sd.S, l.Id));
            }
        }
        // semafor odstępowy poza szlakami
        foreach (var sd in p.Devices.Where(x => x.Kind == UtDevice.Semafor && x.Funkcja == UtDevice.FOdstepowy))
            if (At(p, drogi, sd.Track, sd.S) == null) res.Add((false, $"semafor odstępowy {sd.Name} nie leży na żadnym szlaku", sd.Track, sd.S, null));
        return res;
    }

    /// <summary>
    /// Odstępy SBL bez osobnej kontroli niezajętości. Odstęp (Dz.U. 2015 poz. 360) to tor od semafora odstępowego do następnego semafora
    /// tego samego kierunku (albo do końca szlaku); komputer zależności liczy go od pierwszej granicy odcinka za semaforem, więc w odstępie
    /// musi leżeć granica odcinka (licznik osi, złącze) – od 0,5 m przed semaforem do 0,5 m przed następnym. Bez niej odstęp zlewa się
    /// z poprzednim. Wynik: semafor odstępowy i następny semafor tego kierunku (null – koniec szlaku).
    /// </summary>
    static IEnumerable<(UtDevice Sem, UtDevice Nast)> OdstepyBezGranicy(UtProject p, UtLine l, SzlakDroga d, Dictionary<string, TrasaResult> r, OdcinkiResult odc)
    {
        if (d.Kawalki.Count == 0 || l.Konce.Count == 0) yield break;
        XY P(string tr, double s) => r.TryGetValue(tr, out var rr) && rr.Elements.Count > 0 ? rr.At(Math.Clamp(s, 0, rr.Length)).P : new XY(0, 0);
        static double Dist(XY a, XY b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        // kawałki w kolejności drogi od końca 1, z kierunkiem przejścia (From → To) i odległością od początku drogi
        var e0 = l.Konce[0];
        XY prev;
        if (e0.Semafor != null && p.Devices.FirstOrDefault(x => x.Id == e0.Semafor) is UtDevice s0) prev = P(s0.Track, s0.S);
        else if (e0.Track != null && r.TryGetValue(e0.Track, out var r0)) prev = P(e0.Track, e0.S ?? (e0.AtStart ? 0 : r0.Length));
        else yield break;
        var kaw = new List<(string Track, double From, double To, double D0, double D1)>(); double len = 0;
        foreach (var k in d.Kawalki)
        {
            bool odS0 = Dist(P(k.Track, k.S0), prev) <= Dist(P(k.Track, k.S1), prev);
            double from = odS0 ? k.S0 : k.S1, to = odS0 ? k.S1 : k.S0, dl = k.S1 - k.S0;
            kaw.Add((k.Track, from, to, len, len + dl));
            len += dl; prev = P(k.Track, to);
        }
        int CompAt(double dd)
        {
            var k = kaw.FirstOrDefault(x => dd >= x.D0 && dd <= x.D1); if (k.Track == null) return -1;
            return odc.At(k.Track, k.From + Math.Sign(k.To - k.From) * (dd - k.D0));
        }
        // semafory odstępowe: miejsce na drodze i kierunek działania względem drogi
        var sem = new List<(UtDevice Dev, double D, int Kier)>();
        foreach (var sd in d.Semafory.Where(x => x.Funkcja == UtDevice.FOdstepowy && x.Dir != 0))
            if (kaw.FirstOrDefault(x => x.Track == sd.Track && sd.S >= Math.Min(x.From, x.To) && sd.S <= Math.Max(x.From, x.To)) is { Track: not null } k)
                sem.Add((sd, k.D0 + Math.Abs(sd.S - k.From), sd.Dir * Math.Sign(k.To - k.From)));
        const double Delta = 0.5;
        foreach (int kier in new[] { 1, -1 })
        {
            // u – odległość w kierunku jazdy od początku szlaku tego kierunku
            double U(double dd) => kier > 0 ? dd : len - dd;
            var ciag = sem.Where(x => x.Kier == kier).OrderBy(x => U(x.D)).ToList();
            for (int i = 0; i < ciag.Count; i++)
            {
                double ua = U(ciag[i].D) - Delta, ub = (i + 1 < ciag.Count ? U(ciag[i + 1].D) : len) - Delta;
                if (ub - ua < 1) continue;                                 // dwa semafory w jednym miejscu
                int ca = CompAt(U(Math.Max(ua, 0.01))), cb = CompAt(U(ub));
                if (ca >= 0 && ca == cb) yield return (ciag[i].Dev, i + 1 < ciag.Count ? ciag[i + 1].Dev : null);
            }
        }
    }
}

/// <summary>Posterunki: przynależność torów i obiektów, kontrola.</summary>
public static class Posterunki
{
    /// <summary>Posterunek toru (null – tor bez posterunku).</summary>
    public static UtPost Of(UtProject p, string track) =>
        p.Tracks.FirstOrDefault(t => t.Id == track)?.Post is string pid ? p.Posts.FirstOrDefault(x => x.Id == pid) : null;

    /// <summary>
    /// Grupa nazw (nazwy semaforów, numery rozjazdów i nazwy odcinków nie mogą się powtarzać w obrębie posterunku): id posterunku toru.
    /// Obszar bez posterunków – jedna grupa „”; gdy posterunki są, tor jeszcze nieprzypisany ma własną grupę – nie wiadomo, do której stacji
    /// należy, więc nie blokuje nazw innych stacji (uwaga właściciela 2026-10-30: wiele posterunków na jednym UT).
    /// </summary>
    public static string Grupa(UtProject p, string track) =>
        p.Tracks.FirstOrDefault(t => t.Id == track)?.Post ?? (p.Posts.Count > 0 ? "?" + track : "");

    /// <summary>
    /// Tory posterunku z jego semaforów wjazdowych (zlecenie właściciela 2026-10-30: „zaznacz semafory wjazdowe – posterunek sam się
    /// wytwarza”): od każdego semafora w stronę jego działania (do stacji), po stykach torów (rozjazdy, łączniki, końce torów), bez
    /// przechodzenia za zaznaczone semafory, bez wchodzenia na drogi szlaków i na tory innych posterunków. Tor z semaforem wchodzi cały.
    /// Uwagi: tory innego posterunku na drodze, szlak, semafor zwrócony na zewnątrz.
    /// </summary>
    public static (List<string> Tory, List<string> Uwagi) ZSemaforow(UtProject p, IReadOnlyCollection<string> semafory, string postId = null,
        Dictionary<string, TrasaResult> r = null, List<Styk> styki = null)
    {
        // stacja po stronie, w którą działają semafory; gdy stamtąd nie ma dokąd iść (semafory odwrócone w UT) – po drugiej stronie
        var sel = p.Devices.Where(d => semafory.Contains(d.Id)).ToList();
        var w = Obszar(p, sel.Select(d => (d.Track, (double?)(d.S + d.Dir))).ToList(), semafory, postId, r, styki);
        if (w.Tory.Count <= sel.Select(d => d.Track).Distinct().Count())
        {
            var w2 = Obszar(p, sel.Select(d => (d.Track, (double?)(d.S - d.Dir))).ToList(), semafory, postId, r, styki);
            if (w2.Tory.Count > w.Tory.Count) w = w2;
        }
        return (w.Tory, w.Uwagi);
    }

    /// <summary>
    /// Stacja z jednego toru (uwaga właściciela 2026-10-30: „na długich stacjach ciężko zaznaczyć wszystko”): od toru <paramref name="track"/>
    /// (albo od toru semafora) po stykach do semaforów wjazdowych projektu (funkcja „wjazdowy”), szlaków i torów innych posterunków.
    /// Semafory – semafory wjazdowe na torach stacji (do opisu przed utworzeniem posterunku).
    /// </summary>
    public static (List<string> Tory, List<string> Uwagi, List<UtDevice> Semafory) ZeStacji(UtProject p, string track, string postId = null)
    {
        var w = Obszar(p, new List<(string, double?)> { (track, null) }, Array.Empty<string>(), postId, null, null);
        var uw = w.Uwagi;
        if (w.Granice.Count == 0) uw.Add("nie znaleziono semaforów wjazdowych – ustaw im funkcję „wjazdowy” albo zaznacz je (Shift + klik)");
        return (w.Tory, uw, w.Granice);
    }

    /// <summary>
    /// Tory od miejsc <paramref name="start"/> (tor i km – po której stronie semafora zacząć; null – kawałek toru z największą liczbą
    /// połączeń, czyli zwykle strona stacji) po stykach. Granice: semafory <paramref name="semafory"/> i wszystkie z funkcją „wjazdowy” –
    /// dzielą tor w swoim km niezależnie od kierunku (uwaga właściciela 2026-10-30: część semaforów wjazdowych stoi w UT odwrotnie);
    /// semafor wjazdowy działający od stacji na zewnątrz – uwaga. Dalej: drogi szlaków i tory innych posterunków.
    /// Granice – semafory na granicy osiągniętego obszaru.
    /// </summary>
    static (List<string> Tory, List<string> Uwagi, List<UtDevice> Granice) Obszar(UtProject p, List<(string Track, double? S)> start,
        IReadOnlyCollection<string> semafory, string postId, Dictionary<string, TrasaResult> r, List<Styk> styki)
    {
        r ??= Topologia.Routes(p); styki ??= Topologia.Styki(p, r);
        var uw = new List<string>();
        var sem = p.Devices.Where(d => (semafory.Contains(d.Id) || d.Kind == UtDevice.Semafor && d.Funkcja == UtDevice.FWjazdowy) && r.ContainsKey(d.Track)).ToList();
        var drogi = Szlaki.Drogi(p, r, styki);
        // kawałki torów między semaforami wjazdowymi: numer kawałka = liczba semaforów przed km
        var bar = sem.GroupBy(d => d.Track).ToDictionary(g => g.Key, g => g.Select(d => d.S).OrderBy(x => x).ToList());
        int Seg(string tr, double s) => bar.TryGetValue(tr, out var b) ? b.Count(v => v < s) : 0;
        double Dl(string tr) => r[tr].Length;
        // długość kawałka i toru [m]
        double Kaw(string tr, int i)
        {
            if (!bar.TryGetValue(tr, out var b)) return Dl(tr);
            double a = i == 0 ? 0 : Math.Clamp(b[i - 1], 0, Dl(tr)), e = i >= b.Count ? Dl(tr) : Math.Clamp(b[i], 0, Dl(tr));
            return Math.Max(0, e - a);
        }
        // styki toru: km na nim, tor sąsiedni, km na sąsiednim
        List<(double S, string U, double Y)> Styki(string t) =>
            styki.Where(x => x.Track == t).Select(x => (x.AtStart ? 0 : Dl(t), x.Other, x.OtherS))
                .Concat(styki.Where(x => x.Other == t).Select(x => (x.OtherS, x.Track, x.AtStart ? 0 : Dl(x.Track)))).ToList();
        var seen = new HashSet<(string, int)>(); var q = new Queue<(string T, int G)>();
        foreach (var (t0, s0) in start)
        {
            if (!r.ContainsKey(t0)) continue;
            // bez km – najdłuższy kawałek toru między semaforami (tor między dwoma wjazdowymi to tor stacji)
            int g0 = s0 is double sv ? Seg(t0, sv) : bar.TryGetValue(t0, out var b0) ? Enumerable.Range(0, b0.Count + 1).OrderByDescending(i => Kaw(t0, i)).First() : 0;
            if (seen.Add((t0, g0))) q.Enqueue((t0, g0));
        }
        var inni = new HashSet<string>();
        while (q.Count > 0)
        {
            var (t, g) = q.Dequeue();
            foreach (var (s, u, y) in Styki(t))
            {
                if (Seg(t, s) != g || !r.ContainsKey(u)) continue;
                var key = (u, Seg(u, y)); if (seen.Contains(key)) continue;
                var tu = p.Tracks.FirstOrDefault(x => x.Id == u); if (tu == null) continue;
                if (tu.Post != null && tu.Post != postId) { inni.Add(u); continue; }
                // droga szlaku – posterunek się tu kończy (szlak zaczyna się za semaforem wjazdowym)
                double y1 = Math.Clamp(y + (y < 0.01 ? 1 : -1), 0, Dl(u));
                if (Szlaki.At(p, drogi, u, y1) != null) continue;
                seen.Add(key); q.Enqueue(key);
            }
        }
        // semafory na granicy obszaru; kierunek do środka stacji = w stronę osiągniętego kawałka
        var gran = new List<UtDevice>(); var odwr = new List<string>();
        foreach (var d in sem)
        {
            int k = Seg(d.Track, d.S + 1e-6);     // kawałek za semaforem (rosnący km)
            bool przed = seen.Contains((d.Track, k - 1)), za = seen.Contains((d.Track, k));
            if (przed == za) continue;              // nie na granicy (oba albo żaden kawałek w obszarze)
            gran.Add(d);
            if ((za ? 1 : -1) != d.Dir) odwr.Add(d.Name);
        }
        if (odwr.Count > 0) uw.Add($"semafory {string.Join(", ", odwr)} działają od stacji na zewnątrz – jeśli to wjazdowe tej stacji, odwróć ich kierunek w panelu");
        if (inni.Count > 0) uw.Add($"tory innego posterunku na drodze ({inni.Count}) – zostają przy swoim posterunku");
        foreach (var d in sem.Where(d => semafory.Contains(d.Id) && d.Funkcja is not (null or "" or UtDevice.FWjazdowy)))
            uw.Add($"semafor {d.Name} ma funkcję „{d.Funkcja}”, nie „wjazdowy”");
        // tor do posterunku, gdy po stronie stacji leży co najmniej 50 m albo połowa jego długości (kilkumetrowy kawałek przed semaforem
        // wjazdowym na torze szlaku nie ciągnie całego toru); tory startu – zawsze
        var tory = seen.GroupBy(x => x.Item1).Where(g => start.Any(s => s.Track == g.Key) || g.Sum(x => Kaw(g.Key, x.Item2)) >= Math.Min(50, Dl(g.Key) / 2) - 0.01)
            .Select(g => g.Key).ToList();
        return (tory, uw, gran);
    }

    /// <summary>Dwie rzeczy na torach <paramref name="a"/> i <paramref name="b"/> w tej samej grupie nazw (<see cref="Grupa"/>).</summary>
    public static bool TaGrupa(UtProject p, string a, string b) => Grupa(p, a) == Grupa(p, b);

    /// <summary>Kontrola: kod pusty / powtórzony, tory bez posterunku (gdy posterunki są), posterunek bez torów.</summary>
    public static List<(bool Error, string Text, string Track, string Id)> Check(UtProject p, Dictionary<string, SzlakDroga> drogi, Dictionary<string, TrasaResult> r)
    {
        var res = new List<(bool, string, string, string)>();
        foreach (var x in p.Posts)
        {
            var first = p.Tracks.FirstOrDefault(t => t.Post == x.Id)?.Id;
            if (x.Kod.Length == 0) res.Add((true, $"posterunek {x.Nazwa} bez kodu", first, x.Id));
            else if (p.Posts.Any(y => y.Id != x.Id && y.Kod == x.Kod) && p.Posts.First(y => y.Kod == x.Kod).Id == x.Id) res.Add((true, $"kod posterunku {x.Kod} powtórzony", first, x.Id));
            if (first == null) res.Add((false, $"posterunek {x.Kod} bez torów", null, x.Id));
        }
        foreach (var t in p.Tracks.Where(t => t.Post != null && !p.Posts.Any(x => x.Id == t.Post)))
            res.Add((true, $"tor {(t.Number.Length > 0 ? t.Number : "?")}: posterunek usunięty", t.Id, null));
        if (p.Posts.Count == 0) return res;
        foreach (var t in p.Tracks.Where(t => t.Post == null && r.TryGetValue(t.Id, out var rt) && rt.Elements.Count > 0))
        {
            // tor w całości na szlaku nie potrzebuje posterunku
            double len = r[t.Id].Length;
            double naSzlaku = drogi.Values.SelectMany(d => d.Kawalki).Where(k => k.Track == t.Id).Sum(k => k.S1 - k.S0);
            if (naSzlaku < len - 0.5) res.Add((false, $"tor {(t.Number.Length > 0 ? t.Number : "?")} nie należy do posterunku ani do szlaku", t.Id, null));
        }
        return res;
    }
}
