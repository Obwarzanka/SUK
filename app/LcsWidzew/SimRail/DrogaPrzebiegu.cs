// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json;
using LcsWidzew.Model;

namespace LcsWidzew.SimRail;

/// <summary>
/// Wariant przebiegu z katalogu gry (mod: „RouteCatalog”, serwer SRK: <c>SrkKlient.KatalogDoPliku</c>). Od D1
/// (PLAN_DROGA_PRZEBIEGU.md) katalog SRK podaje też drogę wariantu: obwody po kolei, elementy, drogę ochronną i ochronę boczną.
/// </summary>
public sealed class WariantGryDane
{
    public string Id = "", Typ = "P", Start = "", Koniec = "", Posterunek = "";
    public bool Domyslny;
    /// <summary>Zwrotnice z położeniem („z1985=Plus”).</summary>
    public List<string> Zw = new();
    /// <summary>Obwody drogi po kolei (SRK <c>includedIsolateds</c>), elementy (<c>includedElements</c>), droga ochronna (<c>overlap</c>),
    /// ochrona boczna (<c>flankProtection</c>, „obwód=SkipProtection”).</summary>
    public List<string> Obwody = new(), Elementy = new(), Ochronna = new(), Boczna = new();
    public double Dlugosc, Predkosc;
    /// <summary>Skąd droga: „katalog” – z katalogu gry, „srk” – uzupełniona z zapisanych danych stacji SRK (tryb moda), „” – brak.</summary>
    public string ZrodloDrogi = "";

    static List<string> Lista(JsonElement r, string n) =>
        r.TryGetProperty(n, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToList() : new();

    public static WariantGryDane Z(JsonElement r)
    {
        string S(string n) => r.TryGetProperty(n, out var v) ? v.ValueKind switch { JsonValueKind.String => v.GetString() ?? "", JsonValueKind.Number => v.GetRawText(), _ => "" } : "";
        double D(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
        var w = new WariantGryDane
        {
            Id = S("id"), Typ = S("typ") == "M" ? "M" : "P", Start = S("start"), Koniec = S("koniec"), Posterunek = S("posterunek"),
            Domyslny = r.TryGetProperty("domyslny", out var dv) && dv.ValueKind == JsonValueKind.True,
            Zw = Lista(r, "zw"), Obwody = Lista(r, "obwody"), Elementy = Lista(r, "elementy"), Ochronna = Lista(r, "ochronna"), Boczna = Lista(r, "boczna"),
            Dlugosc = D("dlugosc"), Predkosc = D("predkosc"),
        };
        if (w.Obwody.Count > 0) w.ZrodloDrogi = "katalog";
        return w;
    }

    /// <summary>Zestaw zwrotnic do porównań (bez wielkości liter, posortowany).</summary>
    public string KluczZw => string.Join(" ", Zw.Select(z => z.ToLowerInvariant()).OrderBy(x => x, StringComparer.Ordinal));

    /// <summary>
    /// Tryb moda (katalog bez drogi): obwody, elementy, droga ochronna i ochrona boczna z zapisanych danych stacji SRK
    /// (<c>%LOCALAPPDATA%\SUK\LcsWidzew\srk_stacje\&lt;posterunek&gt;.yaml</c>). Id wariantów moda i SRK się nie pokrywają
    /// (sprawdzone 2026-12-09, Chociszew: 0 z 40) – łączone po początku, końcu, rodzaju i zestawie zwrotnic.
    /// </summary>
    public static int UzupelnijZSrk(IEnumerable<WariantGryDane> warianty, IEnumerable<string> posterunki)
    {
        var bezDrogi = warianty.Where(w => w.Obwody.Count == 0).ToList();
        if (bezDrogi.Count == 0) return 0;
        var srk = WczytajSrk(posterunki);
        if (srk.Count == 0) return 0;
        var wg = srk.GroupBy(p => (p.Start.ToLowerInvariant(), p.Koniec.ToLowerInvariant(), p.Typ)).ToDictionary(g => g.Key, g => g.ToList());
        int n = 0;
        foreach (var w in bezDrogi)
        {
            if (!wg.TryGetValue((w.Start.ToLowerInvariant(), w.Koniec.ToLowerInvariant(), w.Typ), out var l)) continue;
            var p = l.FirstOrDefault(x => x.KluczZw == w.KluczZw);
            if (p == null) continue;
            w.Obwody = p.Obwody; w.Elementy = p.Elementy; w.Ochronna = p.Ochronna; w.Boczna = p.Boczna;
            if (w.Dlugosc == 0) w.Dlugosc = p.Dlugosc;
            if (w.Predkosc == 0) w.Predkosc = p.Predkosc;
            w.ZrodloDrogi = "srk"; n++;
        }
        return n;
    }

    /// <summary>Katalog zapisanych danych stacji SRK.</summary>
    public static string KatalogSrk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "LcsWidzew", "srk_stacje");

    /// <summary>Warianty z zapisanych danych stacji SRK posterunków (nazwy jak w grze; pusta lista – wszystkie pliki).</summary>
    public static List<WariantGryDane> WczytajSrk(IEnumerable<string> posterunki, string katalog = null)
    {
        katalog ??= KatalogSrk;
        var wynik = new List<WariantGryDane>();
        if (!Directory.Exists(katalog)) return wynik;
        var klucze = posterunki?.Select(SimRailMapa.Klucz).Where(k => k.Length > 0).ToHashSet() ?? new();
        foreach (var plik in Directory.GetFiles(katalog, "*.yaml"))
        {
            var post = Path.GetFileNameWithoutExtension(plik);
            if (klucze.Count > 0 && !klucze.Contains(SimRailMapa.Klucz(post))) continue;
            try
            {
                foreach (var p in SrkKlient.CzytajKatalog(File.ReadAllText(plik), post).Where(p => p.Rodzaj != null))
                    wynik.Add(new WariantGryDane
                    {
                        Id = p.Id, Typ = p.Rodzaj, Start = p.Start, Koniec = p.Koniec, Posterunek = p.Posterunek, Domyslny = p.Domyslny,
                        Zw = p.Zwrotnice ?? new(), Obwody = p.Obwody ?? new(), Elementy = p.Elementy ?? new(), Ochronna = p.Ochronna ?? new(),
                        Boczna = p.Boczna ?? new(), Dlugosc = p.Dlugosc, Predkosc = p.Predkosc, ZrodloDrogi = "srk",
                    });
            }
            catch { }
        }
        return wynik;
    }
}

/// <summary>Droga przebiegu położona na rysunku (A2): tory i odcinki po kolei, zwrotnice na drodze; <see cref="Blad"/> – nie da się położyć.</summary>
public sealed class DrogaNaRysunku
{
    public List<string> Edges = new(), Secs = new();
    /// <summary>Zwrotnice na drodze (od ostrza i na ostrze) z położeniem.</summary>
    public List<(string Num, string Pos)> Sw = new();
    public string Blad, Wezel;
    /// <summary>Zwrotnica, na której droga się urwała (brak położenia w wariancie albo nieczynna gałąź).</summary>
    public string BladZw;
    public bool Ok => Blad == null;
}

/// <summary>Wariant gry położony na rysunku i sprawdzony z obwodami gry (A2 + A3).</summary>
public sealed class DrogaWariantu
{
    public WariantGryDane W;
    /// <summary>Początek i koniec w SUK; EndKind jak w <see cref="Sim.RouteDef"/> („sig”, „szlak”, „szlakM”).</summary>
    public string Start, End, EndKind, EndNode;
    /// <summary>Zwrotnice wariantu w SUK (bez zwrotnic gry spoza mapy).</summary>
    public List<(string Num, string Pos)> Sw = new();
    public bool ZwPelne = true;
    public DrogaNaRysunku Droga;
    /// <summary>„zgodny”, „niezgodny”, „bez obwodów” (katalog bez drogi – tylko położony), „niekładalny”, „pominięty” (początek / koniec spoza mapy).</summary>
    public string Status = "pominięty";
    public string Opis = "";
    /// <summary>Odcinki SUK drogi ochronnej (z <c>overlap</c> wariantu) i obwody gry tylko w ochronie bocznej.</summary>
    public List<string> OchronnaSecs = new();
    public bool Polozony => Droga?.Ok == true;
}

/// <summary>
/// Jedna droga przebiegu (PLAN_DROGA_PRZEBIEGU.md): wariant gry kładziony na rysunek raz, deterministycznie – bez przeszukiwania
/// i bez limitów. Z niej korzysta tablica przebiegów pulpitu zdalnego (przebiegi „gra:” mają tory i odcinki), zaznaczanie
/// drogi i test <c>--test-drogi</c>.
/// </summary>
public static class DrogaPrzebiegu
{
    /// <summary>Węzeł „X_r” (tor rozcięty w narożniku przez zob_do_suk.py) to ten sam punkt co „X”.</summary>
    public static string Wezel(Station L, string id) => id != null && id.EndsWith("_r", StringComparison.Ordinal) && L.Nodes.ContainsKey(id[..^2]) ? id[..^2] : id;

    /// <summary>Tory przy węźle razem z bliźniakiem „_r”: (tor, węzeł toru).</summary>
    static IEnumerable<(string E, string N)> TorWezla(Station L, string id)
    {
        var w = Wezel(L, id);
        if (L.Nodes.TryGetValue(w, out var n)) foreach (var e in n.Edges) yield return (e, w);
        if (L.Nodes.TryGetValue(w + "_r", out var r)) foreach (var e in r.Edges) yield return (e, w + "_r");
    }

    /// <summary>
    /// A2: droga od semafora <paramref name="start"/> w kierunku jego obowiązywania wg położeń zwrotnic <paramref name="pol"/>
    /// (numer SUK → „+” / „−”). Zwrotnica od ostrza – gałąź z wariantu (brak położenia – błąd); od gałęzi – na ostrze, gdy gałąź
    /// jest czynna; węzeł bez zwrotnicy – tor w kierunku jazdy, na skrzyżowaniu na wprost. Koniec – gdy <paramref name="koniec"/>
    /// przyjmie węzeł; szlak, koniec toru albo pętla przed nim – błąd z miejscem.
    /// </summary>
    public static DrogaNaRysunku Poloz(Station L, string start, IReadOnlyDictionary<string, string> pol, Func<string, bool> koniec, string opisKonca)
    {
        var d = new DrogaNaRysunku();
        if (!L.Signals.TryGetValue(start, out var sd) || sd.Node == null || !L.Nodes.ContainsKey(sd.Node)) { d.Blad = $"semafor {Station.Lbl(start)} nie leży na torze"; return d; }
        int dir = sd.Dir;
        string nid = sd.Node, from = null, ostatniaZw = null;
        var byly = new HashSet<string>(StringComparer.Ordinal);
        string Gdzie() => ostatniaZw != null ? $" za zwrotnicą {Station.Lbl(ostatniaZw)}" : $" za semaforem {Station.Lbl(start)}";
        for (int krok = 0; krok < 5000; krok++)
        {
            var n = L.Nodes[Wezel(L, nid)];
            string next = null, nextNode = null;
            if (n.Switch != null && L.Switches.TryGetValue(n.Switch, out var sw))
            {
                if (from != null && from != sw.Tip && from != sw.Plus && from != sw.Minus) { d.Blad = $"tor {from} nie należy do zwrotnicy {Station.Lbl(sw.Num)}"; return d; }
                bool odOstrza = from == null ? sw.TipDir != dir : from == sw.Tip;
                if (odOstrza)
                {
                    if (!pol.TryGetValue(sw.Num, out var p)) { d.Blad = $"zwrotnica {Station.Lbl(sw.Num)} na drodze, a wariant nie podaje jej położenia"; d.BladZw = sw.Num; return d; }
                    next = p == "+" ? sw.Plus : sw.Minus;
                    d.Sw.Add((sw.Num, p));
                }
                else
                {
                    var p = from == sw.Plus ? "+" : "-";
                    if (pol.TryGetValue(sw.Num, out var pw) && pw != p) { d.Blad = $"przejazd przez nieczynną gałąź zwrotnicy {Station.Lbl(sw.Num)} (wariant: {Station.Lbl(sw.Num)}{pw}, droga po {p})"; d.BladZw = sw.Num; return d; }
                    next = sw.Tip;
                    d.Sw.Add((sw.Num, p));
                }
                ostatniaZw = sw.Num;
                nextNode = TorWezla(L, nid).Where(x => x.E == next).Select(x => x.N).FirstOrDefault() ?? n.Id;
            }
            else
            {
                var wsz = TorWezla(L, nid).Where(x => x.E != from && L.Edges.TryGetValue(x.E, out var e) && !e.Dismantled && !e.Link).ToList();
                var kand = wsz.Where(x => L.EdgeDir(x.E, x.N) == dir).ToList();
                if (kand.Count > 1 && from != null && TorWezla(L, nid).Count() > 3 && L.Straight(TorWezla(L, nid).First(x => x.E == from).N, from, kand.Select(x => x.E)) is string st)
                    kand = kand.Where(x => x.E == st).ToList();
                // tor pionowy bez kierunku (zobrazowanie) – węzeł przelotowy: jedyny tor dalej
                if (kand.Count == 0 && from != null && wsz.Count == 1) kand = wsz;
                // łącznik obrazów (Link) – droga przechodzi na drugi obraz
                if (kand.Count == 0) kand = TorWezla(L, nid).Where(x => x.E != from && L.Edges.TryGetValue(x.E, out var e) && e.Link).ToList();
                if (kand.Count == 0) { d.Blad = $"koniec toru{Gdzie()} (węzeł {n.Id})"; return d; }
                if (kand.Count > 1) { d.Blad = $"rozgałęzienie bez zwrotnicy w węźle {n.Id}{Gdzie()}"; return d; }
                (next, nextNode) = kand[0];
            }
            if (next == null || !L.Edges.TryGetValue(next, out var ed) || ed.Dismantled) { d.Blad = $"tor rozebrany albo brak toru{Gdzie()}"; return d; }
            if (L.NoPass.Count > 0 && L.NoPass.Any(q => q.A == next && d.Edges.Contains(q.B) || q.B == next && d.Edges.Contains(q.A))) { d.Blad = $"brak przejazdu w rozjeździe krzyżowym{Gdzie()}"; return d; }
            if (!byly.Add(next)) { d.Blad = $"pętla{Gdzie()}"; return d; }
            d.Edges.Add(next);
            if (ed.Sec != null && (d.Secs.Count == 0 || d.Secs[^1] != ed.Sec)) d.Secs.Add(ed.Sec);
            var nn = L.Other(next, nextNode);
            if (koniec(nn)) { d.Wezel = nn; return d; }
            if (L.Boundaries.TryGetValue(nn, out var sz)) { d.Blad = $"droga wyszła na szlak {Station.Lbl(sz)}{Gdzie()} zamiast {opisKonca}"; return d; }
            if (L.TrackEnds.ContainsKey(nn) || L.FarEnds.ContainsKey(nn) || L.Bumpers.Contains(nn)) { d.Blad = $"koniec toru{Gdzie()} zamiast {opisKonca}"; return d; }
            from = next; nid = nn;
        }
        d.Blad = "droga za długa";
        return d;
    }

    /// <summary>
    /// Tory dalej od węzła <paramref name="wezel"/> (za torem <paramref name="from"/>) w kierunku <paramref name="dir"/> wg bieżących położeń
    /// zwrotnic, dopóki tor należy do odcinków <paramref name="secs"/> (droga ochronna wariantu, B3).
    /// </summary>
    public static List<string> DalejWgPolozen(Station L, string wezel, int dir, string from, Func<string, string> pol, HashSet<string> secs)
    {
        var wynik = new List<string>();
        string nid = wezel;
        for (int k = 0; k < 60 && nid != null && L.Nodes.ContainsKey(Wezel(L, nid)); k++)
        {
            var n = L.Nodes[Wezel(L, nid)];
            string next;
            if (n.Switch != null && L.Switches.TryGetValue(n.Switch, out var sw))
            {
                bool odOstrza = from == null ? sw.TipDir != dir : from == sw.Tip;
                next = odOstrza ? (pol(sw.Num) ?? "+") == "+" ? sw.Plus : sw.Minus : sw.Tip;
            }
            else
            {
                var wsz = TorWezla(L, nid).Where(x => x.E != from && L.Edges.TryGetValue(x.E, out var e) && !e.Dismantled && !e.Link).ToList();
                var kand = wsz.Where(x => L.EdgeDir(x.E, x.N) == dir).ToList();
                if (kand.Count > 1 && from != null && TorWezla(L, nid).FirstOrDefault(x => x.E == from) is { E: not null } f && L.Straight(f.N, from, kand.Select(x => x.E)) is string st)
                    kand = kand.Where(x => x.E == st).ToList();
                if (kand.Count == 0 && wsz.Count == 1) kand = wsz;
                next = kand.Count == 1 ? kand[0].E : null;
            }
            if (next == null || !L.Edges.TryGetValue(next, out var ed) || ed.Sec == null || !secs.Contains(ed.Sec) || wynik.Contains(next)) break;
            wynik.Add(next);
            var nn = TorWezla(L, nid).Where(x => x.E == next).Select(x => x.N).FirstOrDefault() ?? n.Id;
            nid = L.Other(next, nn); from = next;
        }
        return wynik;
    }

    /// <summary>
    /// A2 dla wariantu gry: początek, koniec (semafor albo szlak „…kps”) i zwrotnice z mapy, droga na rysunku, potem A3 – kontrola
    /// obwodów. <paramref name="suk"/> – obiekt gry → obiekt SUK (null – brak w mapie), <paramref name="gry"/> – obiekt SUK → obiekty gry.
    /// <paramref name="start"/> – semafor SUK początku (kopia „X~2” na innym obrazie); null – z mapy.
    /// </summary>
    public static DrogaWariantu Poloz(Station L, WariantGryDane w, Func<string, string> suk, Func<string, IEnumerable<string>> gry, string start = null,
                                      Func<string, bool> czyObwod = null)
    {
        var dw = new DrogaWariantu { W = w };
        var s = start ?? suk(w.Start);
        if (s == null || !L.Signals.ContainsKey(s)) { dw.Opis = $"początek {w.Start} bez semafora w mapie"; return dw; }
        dw.Start = s;
        foreach (var z in w.Zw)
        {
            var q = z.Split('='); var num = q.Length == 2 ? suk(q[0]) : null;
            if (num == null || !L.Switches.ContainsKey(num)) { dw.ZwPelne = false; continue; }
            dw.Sw.Add((num, q[1].Equals("Plus", StringComparison.OrdinalIgnoreCase) ? "+" : "-"));
        }
        var pol = dw.Sw.GroupBy(x => x.Num).ToDictionary(g => g.Key, g => g.First().Pos);
        // koniec: semafor, a „…kps” – szlak, którego semafor wjazdowy to „…”; semafor „…” bez mapy – szlak z drogi (SzlakZDrogi)
        if (w.Koniec.EndsWith("kps", StringComparison.OrdinalIgnoreCase))
        {
            var wj = suk(w.Koniec[..^3]);
            var bl = wj == null ? null : L.Blocks.Values.FirstOrDefault(b => b.Ends.Any(x => x.EntrySig == wj || x.EntrySig == Baza(wj)));
            if (bl != null) { dw.End = bl.Id; dw.EndNode = bl.Ends.First(x => x.EntrySig == wj || x.EntrySig == Baza(wj)).Boundary; }
            else if (SimRailSession.SzlakZDrogi(L, s, dw.Sw) is (string blz, string wz)) { dw.End = blz; dw.EndNode = wz; }
            if (dw.End != null) dw.EndKind = w.Typ == "M" ? "szlakM" : "szlak";
        }
        if (dw.End == null)
        {
            var e = suk(w.Koniec);
            if (e == null || !L.Signals.ContainsKey(e)) { dw.Start = s; dw.Opis = $"koniec {w.Koniec} bez semafora ani szlaku w mapie"; return dw; }
            dw.End = e; dw.EndKind = "sig"; dw.EndNode = L.Signals[e].Node;
        }
        // koniec: węzeł semafora (także jego kopia „X~2” na tym samym obrazie, gdy droga przechodzi łącznikiem) albo granica szlaku
        var konce = new HashSet<string>(StringComparer.Ordinal);
        if (dw.EndKind == "sig")
        {
            foreach (var x in L.Signals.Values.Where(x => x.Name == dw.End || Baza(x.Name) == Baza(dw.End))) if (x.Node != null) konce.Add(Wezel(L, x.Node));
        }
        else
        {
            // ten sam szlak narysowany na kilku obrazach („szA~ŻP~2”)
            foreach (var be in L.Blocks.Values.Where(b => BazaSzlaku(b.Id) == BazaSzlaku(dw.End)).SelectMany(b => b.Ends)) if (be.Boundary != null) konce.Add(Wezel(L, be.Boundary));
            if (dw.EndNode != null) konce.Add(Wezel(L, dw.EndNode));
        }
        dw.Droga = Poloz(L, s, pol, nn => konce.Contains(Wezel(L, nn)), dw.EndKind == "sig" ? $"semafor {Station.Lbl(dw.End)}" : $"szlak {Station.Lbl(dw.End)}");
        if (!dw.Droga.Ok)
        {
            dw.Status = "niekładalny"; dw.Opis = dw.Droga.Blad;
            // podpowiedź do mapy (C4): zwrotnica rysunku bez obiektu gry
            if (dw.Droga.BladZw is string bz && !gry(bz).Any() && !gry(Baza(bz)).Any()) dw.Opis += " – zwrotnica bez obiektu gry w mapie";
            return dw;
        }
        dw.EndNode = dw.Droga.Wezel ?? dw.EndNode;
        // droga ochronna z wariantu: obwody gry → odcinki SUK
        foreach (var o in w.Ochronna) if (suk(o) is string so && L.Sections.ContainsKey(so) && !dw.OchronnaSecs.Contains(so)) dw.OchronnaSecs.Add(so);
        if (w.Obwody.Count == 0) { dw.Status = "bez obwodów"; dw.Opis = "katalog bez drogi wariantu – położony bez kontroli obwodów"; return dw; }
        var (ok, opis) = Porownaj(L, dw.Droga.Secs, w.Obwody, suk, gry, czyObwod);
        dw.Status = ok ? "zgodny" : "niezgodny"; dw.Opis = opis;
        return dw;
    }

    /// <summary>Tor fizyczny gry („t61398”) – nie obwód.</summary>
    static bool CzyTor(string n) => n.Length > 1 && n[0] == 't' && n.Skip(1).All(char.IsDigit);

    /// <summary>Szlak bez przyrostka kopii na innym obrazie: „szA~ŻP~2” → „szA~ŻP”.</summary>
    static string BazaSzlaku(string id) => id != null && System.Text.RegularExpressions.Regex.Match(id, @"^(.*)~\d+$") is { Success: true } m ? m.Groups[1].Value : id;

    static string Baza(string id) { var i = id?.IndexOf('~') ?? -1; return i > 0 ? id[..i] : id; }

    /// <summary>
    /// A3: odcinki drogi na rysunku przetłumaczone mapą na obwody gry muszą dać ten sam ciąg co obwody wariantu. Pomijane: odcinek
    /// rysunku bez obwodu gry (most), obwód gry bez odcinka na rysunku; obwody gry przed pierwszym i za ostatnim odcinkiem rysunku
    /// (tor za semaforem początkowym, szlak za końcem) – tylko w opisie. Wynik: zgodność i pierwsze rozbieżne miejsce.
    /// </summary>
    public static (bool Ok, string Opis) Porownaj(Station L, List<string> secs, List<string> obwody, Func<string, string> suk, Func<string, IEnumerable<string>> gry,
                                                  Func<string, bool> czyObwod = null)
    {
        var zbiorG = new HashSet<string>(obwody, StringComparer.OrdinalIgnoreCase);
        // ciąg rysunku: na odcinek – obwody gry tego odcinka (te z wariantu, a bez nich – wszystkie z mapy)
        var R = new List<(string Sec, HashSet<string> Obw)>();
        foreach (var s in secs)
        {
            // tylko obwody (mapa przypina do odcinka także tory gry „tNNNN”, a te nie są obwodami)
            var wszystkie = gry(s).Concat(gry(Baza(s))).Where(o => czyObwod == null ? zbiorG.Contains(o) || !CzyTor(o) : czyObwod(o)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (wszystkie.Count == 0) continue;                                    // most – odcinek bez obwodu gry
            var wWar = wszystkie.Where(zbiorG.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase);
            R.Add((s, wWar.Count > 0 ? wWar : wszystkie));
        }
        // ciąg gry: obwody z odcinkiem na rysunku
        var G = obwody.Where(o => suk(o) is string so && (L.Sections.ContainsKey(so) || L.Sections.Keys.Any(k => Baza(k) == so))).ToList();
        if (R.Count == 0) return (false, "droga na rysunku bez odcinków z obwodem gry");
        if (G.Count == 0) return (false, "obwody wariantu bez odcinków na rysunku");
        // końce: obwody gry przed pierwszym / za ostatnim odcinkiem rysunku i odwrotnie
        var uwagi = new List<string>();
        int g0 = 0, g1 = G.Count - 1, r0 = 0, r1 = R.Count - 1;
        while (g0 <= g1 && !R.Any(r => r.Obw.Contains(G[g0]))) uwagi.Add($"gra przed: {G[g0++]}");
        while (g1 >= g0 && !R.Any(r => r.Obw.Contains(G[g1]))) uwagi.Add($"gra za: {G[g1--]}");
        while (r0 <= r1 && !G.Skip(g0).Take(g1 - g0 + 1).Any(R[r0].Obw.Contains)) uwagi.Add($"rysunek przed: {Station.Lbl(R[r0++].Sec)}");
        while (r1 >= r0 && !G.Skip(g0).Take(g1 - g0 + 1).Any(R[r1].Obw.Contains)) uwagi.Add($"rysunek za: {Station.Lbl(R[r1--].Sec)}");
        int i = g0, j = r0;
        string Uw() => uwagi.Count > 0 ? "; " + string.Join(", ", uwagi) : "";
        while (i <= g1 && j <= r1)
        {
            if (!R[j].Obw.Contains(G[i]))
                return (false, $"od obwodu {G[i]}: gra – {G[i]}, rysunek – {Station.Lbl(R[j].Sec)} ({string.Join("/", R[j].Obw)})" + Uw());
            // jeden odcinek rysunku = kilka kolejnych obwodów gry
            var obw = R[j].Obw;
            while (i <= g1 && obw.Contains(G[i])) i++;
            j++;
            // jeden obwód gry = kilka kolejnych odcinków rysunku (obwód podzielony na rysunku)
            var ost = G[i - 1];
            while (j <= r1 && R[j].Obw.Contains(ost) && !(i <= g1 && R[j].Obw.Contains(G[i]))) j++;
        }
        if (i <= g1) return (false, $"rysunek kończy się przed obwodem {G[i]}" + Uw());
        if (j <= r1) return (false, $"gra kończy się przed odcinkiem {Station.Lbl(R[j].Sec)}" + Uw());
        return (true, string.Join(", ", uwagi));
    }

    /// <summary>
    /// Test bez gry (<c>--test-drogi</c>): wszystkie warianty z danych stacji SRK posterunków układu (albo z katalogu
    /// <c>*.przebiegi_gry.json</c>) położone na rysunku i sprawdzone z obwodami gry; raport do pliku.
    /// </summary>
    public static string Test(string uklad, string wynik, string zrodlo = null)
    {
        var st = Station.Load(uklad); var L = st.View;
        var mapa = SimRailMapa.Wczytaj(SimRailMapa.PlikDla(uklad));
        var doSuk = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var doGry = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (g, s) in mapa.Pary)
        {
            doSuk.TryAdd(g, s);
            if (!doGry.TryGetValue(s, out var l)) doGry[s] = l = new();
            if (!l.Contains(g, StringComparer.OrdinalIgnoreCase)) l.Add(g);
        }
        string Suk(string n) => n != null && doSuk.TryGetValue(n, out var s) ? s : null;
        IEnumerable<string> Gry(string s) => s != null && doGry.TryGetValue(s, out var l) ? l : Enumerable.Empty<string>();
        List<WariantGryDane> warianty;
        string opisZrodla;
        if (zrodlo != null && File.Exists(zrodlo))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(zrodlo));
            warianty = doc.RootElement.GetProperty("przebiegi").EnumerateArray().Select(WariantGryDane.Z).ToList();
            int u = WariantGryDane.UzupelnijZSrk(warianty, mapa.Posterunki);
            opisZrodla = $"katalog {Path.GetFileName(zrodlo)} (drogę z danych SRK uzupełniono dla {u})";
        }
        else
        {
            warianty = WariantGryDane.WczytajSrk(mapa.Posterunki, zrodlo);
            opisZrodla = $"dane stacji SRK ({zrodlo ?? WariantGryDane.KatalogSrk}; posterunki: {string.Join(", ", mapa.Posterunki)})";
            // posterunek bez zapisanych danych SRK – katalog moda obok układu (bez obwodów: tylko kładzenie drogi)
            var kat = Path.ChangeExtension(uklad, null) + ".przebiegi_gry.json";
            if (warianty.Count == 0 && File.Exists(kat))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(kat));
                warianty = doc.RootElement.GetProperty("przebiegi").EnumerateArray().Select(WariantGryDane.Z).ToList();
                opisZrodla = $"katalog moda {Path.GetFileName(kat)} (brak danych SRK posterunków {string.Join(", ", mapa.Posterunki)})";
            }
        }
        var obwodyGry = warianty.SelectMany(w => w.Obwody.Concat(w.Ochronna)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wyniki = warianty.Select(w => Poloz(L, w, Suk, Gry, czyObwod: obwodyGry.Count > 0 ? obwodyGry.Contains : null)).Where(d => d.Start != null).ToList();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Drogi przebiegów gry na rysunku – {Path.GetFileName(uklad)}");
        sb.AppendLine($"Źródło: {opisZrodla}");
        sb.AppendLine($"Wariantów od semaforów pulpitu: {wyniki.Count} (z {warianty.Count} w danych)");
        foreach (var g in wyniki.GroupBy(d => d.Status).OrderBy(g => g.Key)) sb.AppendLine($"  {g.Key}: {g.Count()}");
        foreach (var g in wyniki.GroupBy(d => d.W.Posterunek).OrderBy(g => g.Key))
            sb.AppendLine($"  {g.Key}: zgodne {g.Count(d => d.Status == "zgodny")} z {g.Count()}, niezgodne {g.Count(d => d.Status == "niezgodny")}, niekładalne {g.Count(d => d.Status == "niekładalny")}, pominięte {g.Count(d => d.Status == "pominięty")}");
        // B1 pkt 3 bez gry: stan „obwody wariantu utwierdzone, zwrotnice wg wariantu” – ile innych dróg od tego semafora też by pasowało
        var pol = wyniki.Where(d => d.Polozony).ToList();
        bool ZObw(string sec) => Gry(sec).Concat(Gry(Baza(sec))).Any(o => obwodyGry.Count == 0 ? !CzyTor(o) : obwodyGry.Contains(o));
        int jedn = 0; var niejedn = new List<string>();
        foreach (var g in pol.GroupBy(d => (d.Start, d.W.Typ)))
            foreach (var d in g)
            {
                var sek = d.Droga.Secs.Where(ZObw).ToHashSet();
                var poz = d.Droga.Sw.Concat(d.Sw).GroupBy(x => x.Num).ToDictionary(x => x.Key, x => x.First().Pos);
                var klucz = string.Join(" ", d.Droga.Edges);
                var inne = g.Where(o => string.Join(" ", o.Droga.Edges) != klucz && o.Droga.Secs.Where(ZObw).All(sek.Contains) && o.Droga.Secs.Any(ZObw)
                                        && o.Droga.Sw.All(x => !poz.TryGetValue(x.Num, out var p) || p == x.Pos))
                            .Select(o => string.Join(" ", o.Droga.Edges)).Distinct().Count();
                if (inne == 0) jedn++; else niejedn.Add($"{d.W.Typ} {d.W.Start} → {d.W.Koniec} [{string.Join(" ", d.W.Zw)}]: pasuje też {inne} innych dróg (rysowana część wspólna)");
            }
        sb.AppendLine($"Rozpoznanie wariantu po obwodach i zwrotnicach (bez gry): jednoznaczne {jedn} z {pol.Count} położonych");
        // przyczyny niekładalnych – zgrupowane (pierwsze słowa błędu)
        sb.AppendLine();
        sb.AppendLine("Najczęstsze przyczyny (niekładalne):");
        foreach (var g in wyniki.Where(d => d.Status == "niekładalny").GroupBy(d => d.Opis).OrderByDescending(g => g.Count()).Take(40))
            sb.AppendLine($"  {g.Count(),4} × {g.Key}");
        sb.AppendLine(); sb.AppendLine("=== rozpoznanie niejednoznaczne ===");
        foreach (var x in niejedn.OrderBy(x => x, StringComparer.Ordinal)) sb.AppendLine(x);
        foreach (var status in new[] { "niezgodny", "niekładalny", "pominięty" })
        {
            sb.AppendLine(); sb.AppendLine($"=== {status} ===");
            foreach (var d in wyniki.Where(d => d.Status == status).OrderBy(d => d.W.Posterunek).ThenBy(d => d.W.Start).ThenBy(d => d.W.Koniec))
                sb.AppendLine($"{d.W.Typ} {d.W.Start} → {d.W.Koniec} [{string.Join(" ", d.W.Zw)}] id {d.W.Id}: {d.Opis}" + (d.ZwPelne ? "" : " (zwrotnice gry bez mapy)"));
        }
        File.WriteAllText(wynik, sb.ToString());
        var pods = $"{wyniki.Count(d => d.Status == "zgodny")} zgodnych z {wyniki.Count}";
        return pods;
    }
}
