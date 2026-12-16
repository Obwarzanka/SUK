// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lcs.Jzh;

/// <summary>
/// Układ torów gry SimRail ze zrzutu logiki moda SimRailMost (zrzut_*.json, sekcja „fizyczne”): rozjazdy (ostrze, wprost, bok,
/// położenie „+” iglicy), sąsiedztwo torów i obwody torowe. Rozjazd krzyżowy ma w grze połówki „…ab” i „…cd” – tu jeden węzeł.
/// </summary>
public sealed class ToryGry
{
    /// <summary>Ramię rozjazdu: ostrze, gałąź prosta, gałąź odchylona; przy rozjeździe krzyżowym ramion się nie rozróżnia.</summary>
    public enum Ramie { Ostrze, Wprost, Bok, Dowolne }

    public sealed class Element
    {
        public string Nazwa, Ostrze, Wprost, Bok;
        public bool Zwrotnica, Krzyzowy, PlusBok;
        public string[] Sasiedzi = Array.Empty<string>(), Obwody = Array.Empty<string>();
        public double Dlugosc;
    }

    /// <summary>Droga po torach gry z węzła: przez jakie ramię wyszła, gdzie doszła i obwody po kolei (bez obwodów węzłów na końcach).</summary>
    public sealed record Droga(Ramie Start, string Koniec, Ramie KoniecRamie, List<string> Obwody, int Posrednie, double Dlugosc);

    const double LimitDrogi = 15000;
    const int LimitPosrednich = 4;

    readonly Dictionary<string, Element> el = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Element>> wezly = new(StringComparer.OrdinalIgnoreCase);
    static readonly Regex Polowka = new(@"^(.*\d)(ab|cd|a|b|c|d)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public ToryGry(IEnumerable<Element> elementy)
    {
        foreach (var e in elementy) el.TryAdd(e.Nazwa, e);
        foreach (var e in el.Values.Where(e => e.Zwrotnica))
        {
            var w = Wezel(e.Nazwa);
            if (!wezly.TryGetValue(w, out var l)) wezly[w] = l = new();
            l.Add(e);
        }
    }

    /// <summary>Czy w grze jest taki element toru albo obwód (na dowolnym posterunku).</summary>
    public bool Zna(string n) => el.ContainsKey(n) || (obwody ??= el.Values.SelectMany(e => e.Obwody).ToHashSet(StringComparer.OrdinalIgnoreCase)).Contains(n);
    HashSet<string> obwody;

    public int LiczbaWezlow => wezly.Count;

    /// <summary>Nazwa węzła: rozjazd zwykły – sam, połówka rozjazdu krzyżowego – numer bez „ab” / „cd”.</summary>
    public string Wezel(string n) =>
        n != null && el.TryGetValue(n, out var e) && e.Krzyzowy && Polowka.Match(n) is { Success: true } m ? m.Groups[1].Value : n;

    public bool JestZwrotnica(string n) => n != null && el.TryGetValue(n, out var e) && e.Zwrotnica;
    public bool JestKrzyzowy(string n) => n != null && el.TryGetValue(n, out var e) && e.Krzyzowy;
    public Element this[string n] => n != null && el.TryGetValue(n, out var e) ? e : null;

    /// <summary>Obwód torowy (nie „Automat …”, który w grze służy do samoczynnego zwalniania).</summary>
    static IEnumerable<string> Obw(Element e) => e.Obwody.Where(o => !o.StartsWith("Automat ", StringComparison.OrdinalIgnoreCase));

    public HashSet<string> ObwodyWezla(string wezel) =>
        (wezly.TryGetValue(wezel, out var l) ? l.SelectMany(Obw) : Array.Empty<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    IEnumerable<(Ramie R, string Tor)> Ramiona(string wezel)
    {
        if (!wezly.TryGetValue(wezel, out var l)) yield break;
        if (!l[0].Krzyzowy)
        {
            var z = l[0];
            if (z.Ostrze != null) yield return (Ramie.Ostrze, z.Ostrze);
            if (z.Wprost != null) yield return (Ramie.Wprost, z.Wprost);
            if (z.Bok != null) yield return (Ramie.Bok, z.Bok);
            yield break;
        }
        foreach (var t in l.SelectMany(z => z.Sasiedzi).Distinct(StringComparer.OrdinalIgnoreCase)) yield return (Ramie.Dowolne, t);
    }

    Ramie RamieOd(string wezel, string tor)
    {
        foreach (var (r, t) in Ramiona(wezel)) if (string.Equals(t, tor, StringComparison.OrdinalIgnoreCase)) return r;
        return Ramie.Dowolne;
    }

    /// <summary>Czy w ruchu bez nawrotu można przejechać węzeł od ramienia <paramref name="wej"/> do <paramref name="wyj"/>.</summary>
    static bool Przejazd(Ramie wej, Ramie wyj) => wej == Ramie.Dowolne || wyj == Ramie.Dowolne || (wej == Ramie.Ostrze) != (wyj == Ramie.Ostrze);

    /// <summary>
    /// Drogi od węzła do najbliższych węzłów z <paramref name="cele"/>; przez inne rozjazdy (w zobrazowaniu nieprzypisane)
    /// przechodzi dalej. Koniec null – tor się kończy albo droga wychodzi poza limit.
    /// </summary>
    public List<Droga> Drogi(string start, Func<string, bool> cele, int posrednie = LimitPosrednich)
    {
        var wynik = new List<Droga>();
        var wl = ObwodyWezla(start);
        foreach (var (r, t) in Ramiona(start)) Idz(r, start, t, new List<string>(), 0, 0, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start });
        return wynik;

        void Idz(Ramie r0, string skad, string n, List<string> obw, int posr, double dl, HashSet<string> byly)
        {
            void Koniec(string w, Ramie r)
            {
                var pomin = w == null ? wl : wl.Concat(ObwodyWezla(w)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                wynik.Add(new(r0, w, r, obw.Where(o => !pomin.Contains(o)).ToList(), posr, dl));
            }
            obw = new(obw);
            string poprz = skad;
            for (int i = 0; i < 2000; i++)
            {
                if (n == null || !el.TryGetValue(n, out var e) || dl > LimitDrogi) { Koniec(null, Ramie.Dowolne); return; }
                if (e.Zwrotnica)
                {
                    var w = Wezel(n);
                    if (byly.Contains(w)) return;   // tor wewnątrz rozjazdu krzyżowego albo pętla
                    var wej = RamieOd(w, poprz);
                    if (cele(w)) { Koniec(w, wej); return; }
                    if (posr >= posrednie) { Koniec(null, Ramie.Dowolne); return; }
                    foreach (var o in ObwodyWezla(w)) if (!obw.Contains(o)) obw.Add(o);
                    foreach (var (r, t) in Ramiona(w).Where(x => Przejazd(wej, x.R) && !string.Equals(x.Tor, poprz, StringComparison.OrdinalIgnoreCase)))
                        Idz(r0, w, t, obw, posr + 1, dl, new(byly, StringComparer.OrdinalIgnoreCase) { w });
                    return;
                }
                // tor na styku dwóch obwodów: najpierw ten, który był przed nim
                foreach (var o in Obw(e).OrderBy(o => obw.Contains(o) || wl.Contains(o) ? 0 : 1)) if (!obw.Contains(o)) obw.Add(o);
                dl += e.Dlugosc;
                // sąsiad toru rozjazdu krzyżowego bywa podany nazwą dowolnej połówki – porównanie po węźle
                var dalej = e.Sasiedzi.Where(s => !string.Equals(Wezel(s), Wezel(poprz), StringComparison.OrdinalIgnoreCase)).ToList();
                (poprz, n) = (n, dalej.Count > 0 ? dalej[0] : null);
            }
            Koniec(null, Ramie.Dowolne);
        }
    }

    // ───────── odczyt zrzutu logiki ─────────

    /// <summary>Czy plik jest zrzutem logiki moda (a nie listą *.stacje_gry.json) – po nazwie.</summary>
    public static bool JestZrzutem(string plik)
    {
        var n = Path.GetFileName(plik);
        return n.StartsWith("zrzut_", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("zrzut_serwer_", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Zrzut logiki: lista obiektów gry z posterunkami i układ torów.</summary>
    public static (List<ObiektListyGry> Lista, ToryGry Tory) Wczytaj(string plik)
    {
        using var fs = File.OpenRead(plik);
        using var doc = JsonDocument.Parse(fs);
        var r = doc.RootElement;
        if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("logiczne", out var lg) || !r.TryGetProperty("fizyczne", out var fz) ||
            lg.ValueKind != JsonValueKind.Array || fz.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("To nie jest zrzut logiki moda SimRailMost (brak sekcji „logiczne” i „fizyczne”).");

        static string T(JsonElement e, string p) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
        static JsonElement Pola(JsonElement e) => e.TryGetProperty("pola", out var p) ? p : default;

        var lista = new List<ObiektListyGry>();
        var stacja = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var izolacje = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in lg.EnumerateArray())
        {
            if (T(e, "klucz") is not { } n) continue;
            var st = T(e, "posterunek") ?? "";
            var typ = T(Pola(e), "Type");
            if (typ == "LogicalIsolated") izolacje.Add(n);
            var rodzaj = typ switch
            {
                "LogicalIsolated" => PrzypisaniaGry.RodzajZNazwy(n, "odcinek"),
                "LogicalSemaphor" => RodzajGry.Sygnalizator,
                "LogicalEOSR" => RodzajGry.KoniecSzlaku,
                _ => RodzajGry.Inny
            };
            if (st.Length > 0) stacja[n] = st;
            lista.Add(new(n, st, rodzaj));
        }

        var elementy = new List<Element>();
        var stZwr = new Dictionary<string, string>();
        var stToru = new Dictionary<string, string>();
        foreach (var e in fz.EnumerateArray())
        {
            if (T(e, "klucz") is not { } n) continue;
            var p = Pola(e);
            var typ = T(p, "Type");
            if (typ is not ("PhysicalTrack" or "PhysicalSwitch" or "PhysicalSwitchCross" or "PhysicalDerail")) continue;
            var x = new Element { Nazwa = n, Zwrotnica = typ is "PhysicalSwitch" or "PhysicalSwitchCross", Krzyzowy = typ == "PhysicalSwitchCross" };
            if (x.Zwrotnica)
            {
                x.Ostrze = T(p, "InNeighbourName"); x.Wprost = T(p, "StraightNeighbourName"); x.Bok = T(p, "SideNeighbourName");
                x.PlusBok = T(p, "plus_iglicy") == "Bok";
                stZwr[n] = T(e, "posterunek") ?? "";
            }
            if (p.ValueKind == JsonValueKind.Object && p.TryGetProperty("field_Public_Double_0", out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetDouble(out var dl) && dl is > 0 and < 1e6) x.Dlugosc = dl;
            if (e.TryGetProperty("sasiedzi", out var s) && s.ValueKind == JsonValueKind.Array)
                x.Sasiedzi = s.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String && v.GetString().Length > 0).Select(v => v.GetString()).ToArray();
            if (e.TryGetProperty("obwody", out var o) && o.ValueKind == JsonValueKind.Array)
                x.Obwody = o.EnumerateArray().Select(v => T(v, "nazwa")).Where(v => v != null && izolacje.Contains(v)).ToArray();
            elementy.Add(x);
            if (T(e, "posterunek") is { } sp) stToru[n] = sp;
        }
        var tory = new ToryGry(elementy);

        // rozjazd bez posterunku: posterunek jego obwodu, potem – rozjazdów z tym samym kodem stacji w nazwie
        static string Kod(string n)
        {
            int i = n.LastIndexOf('_');
            if (i <= 0) return null;
            var k = n[..i].ToLowerInvariant();
            return k.StartsWith("z_", StringComparison.Ordinal) ? k[2..] : k;   // „z_zw_1” i „Zw_Tm1” → „zw”
        }
        foreach (var (n, st) in stZwr.Where(x => x.Value.Length == 0).ToList())
            stZwr[n] = tory[n].Obwody.Select(o => stacja.GetValueOrDefault(o)).FirstOrDefault(v => v != null) ?? "";
        var wgKodu = stZwr.Where(x => x.Value.Length > 0 && Kod(x.Key) != null).GroupBy(x => Kod(x.Key))
            .ToDictionary(g => g.Key, g => g.GroupBy(x => x.Value).OrderByDescending(h => h.Count()).First().Key);
        // sygnalizator, obwód bez posterunku – też po kodzie stacji
        for (int i = 0; i < lista.Count; i++)
            if (lista[i].Stacja.Length == 0 && lista[i].Rodzaj != RodzajGry.Inny && Kod(lista[i].Nazwa) is { } kl && wgKodu.TryGetValue(kl, out var sl))
                lista[i] = lista[i] with { Stacja = sl };
        // rozjazd bez kodu stacji w nazwie (np. „z1409”): posterunek najbliższego toru
        foreach (var n in stZwr.Where(x => x.Value.Length == 0 && Kod(x.Key) == null).Select(x => x.Key).ToList())
        {
            var byly = new HashSet<string> { n };
            var kol = new Queue<(string N, int Gl)>(new[] { (n, 0) });
            while (kol.TryDequeue(out var q))
            {
                if (stToru.TryGetValue(q.N, out var sq)) { stZwr[n] = sq; break; }
                if (q.Gl < 12 && tory[q.N] is { } eq) foreach (var s in eq.Sasiedzi) if (byly.Add(s)) kol.Enqueue((s, q.Gl + 1));
            }
        }
        foreach (var (n, st) in stZwr)
        {
            // pojedyncze iglice „…a”, „…b” rozjazdu krzyżowego nie są sterowane osobno – na liście tylko „…ab”, „…cd”
            if (tory[n].Krzyzowy && Polowka.Match(n) is { Success: true } m && m.Groups[2].Length == 1 &&
                (tory.JestZwrotnica(m.Groups[1].Value + "ab") || tory.JestZwrotnica(m.Groups[1].Value + "cd"))) continue;
            lista.Add(new(n, st.Length > 0 ? st : Kod(n) is { } k ? wgKodu.GetValueOrDefault(k, "") : "", RodzajGry.Zwrotnica));
        }
        return (lista, tory);
    }

    /// <summary>Katalogi ze zrzutami moda: zmienna SUK_ZRZUTY, SIMRAIL_DIR, biblioteki Steam.</summary>
    static IEnumerable<string> Katalogi()
    {
        if (Environment.GetEnvironmentVariable("SUK_ZRZUTY") is { Length: > 0 } z) yield return z;
        if (Environment.GetEnvironmentVariable("SIMRAIL_DIR") is { Length: > 0 } g) yield return Path.Combine(g, "UserData", "SimRailMost");
        var steam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        var bib = new List<string> { steam };
        try
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf")), "\"path\"\\s+\"([^\"]+)\""))
                bib.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        foreach (var b in bib) yield return Path.Combine(b, "steamapps", "common", "SimRail", "UserData", "SimRailMost");
    }

    /// <summary>Najnowszy zrzut logiki moda; null – nie znaleziono.</summary>
    public static string NajnowszyZrzut() =>
        Katalogi().Where(Directory.Exists).SelectMany(k => Directory.EnumerateFiles(k, "zrzut_*.json")).Where(JestZrzutem)
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
}
