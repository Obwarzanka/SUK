// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lcs.Model;

/// <summary>
/// Przypięcia zobrazowania do obiektów gry SimRail (PLAN_POSTERUNKI_SIMRAIL.md, P3; decyzja A – mapa osobnym plikiem):
/// <c>&lt;układ&gt;.simrail.json</c> obok <c>&lt;układ&gt;.zob.json</c> – obraz → element / odcinek rysunku → ID obiektu gry
/// (railNetworkName). Model zobrazowania zostaje ogólny; mapę tworzy <c>pulpit_do_zob.py</c>, przypięcia ręczne zapisuje edytor
/// (zakładka Gra), pulpit SUK buduje z niej <c>zob_do_suk.py</c>. Wartość <see cref="Bez"/> – świadomie bez obiektu gry.
/// Pozostałe pola mapy (posterunek, kod, numery, geom, blokady) zostają bez zmian.
/// </summary>
public sealed class ObrMapaGry
{
    /// <summary>Przypięcie „bez obiektu gry” (świadomie) – konwerter nie szuka wtedy obiektu po numerze ani położeniu.</summary>
    public const string Bez = "-";
    public const string Elementy = "elementy", Odcinki = "odcinki", PolaSbl = "pola";

    readonly JsonObject root;
    bool kopia;
    public string Plik { get; }
    public string Posterunek => root["posterunek"]?.GetValue<string>() ?? "";
    public string Kod => root["kod"]?.GetValue<string>() ?? "";

    ObrMapaGry(string plik, JsonObject r) { Plik = plik; root = r; }

    /// <summary>Plik mapy dla zobrazowania: „Rogow.zob.json” → „Rogow.simrail.json”.</summary>
    public static string PlikDla(string zob) => zob == null ? null
        : zob.EndsWith(".zob.json", StringComparison.OrdinalIgnoreCase) ? zob[..^".zob.json".Length] + ".simrail.json" : zob + ".simrail.json";

    /// <summary>Pliki gry obok zobrazowania (mapa, stan przypięć, podręczne wyniki konwertera) – rozszerzenia po „&lt;układ&gt;”.</summary>
    public static readonly string[] PlikiObok = { ".simrail.json", ".przypiecia_gry.json", ".topologia_gry.json", ".stacje_gry.json" };

    static string Baza(string zob) => zob.EndsWith(".zob.json", StringComparison.OrdinalIgnoreCase) ? zob[..^".zob.json".Length] : zob;

    /// <summary>
    /// „Zapisz jako” zobrazowania pod inną nazwą: pliki gry (<see cref="PlikiObok"/>) idą za nim – mapa szukana jest tylko obok
    /// zobrazowania (uwaga właściciela 2026-12-07: po zapisie pod nową nazwą zniknęła zakładka Gra). Mapa już leżąca pod nową nazwą
    /// zostaje w .bak. Zwraca liczbę skopiowanych plików.
    /// </summary>
    public static int KopiujObok(string zZob, string doZob)
    {
        if (zZob == null || doZob == null) return 0;
        string z = Baza(Path.GetFullPath(zZob)), d = Baza(Path.GetFullPath(doZob));
        if (string.Equals(z, d, StringComparison.OrdinalIgnoreCase)) return 0;
        int n = 0;
        foreach (var r in PlikiObok)
        {
            if (!File.Exists(z + r)) continue;
            if (r == ".simrail.json" && File.Exists(d + r)) File.Copy(d + r, d + r + ".bak", true);
            File.Copy(z + r, d + r, true); n++;
        }
        return n;
    }

    /// <summary>Mapa obok zobrazowania; null – nie ma (zobrazowanie spoza SimRail).</summary>
    public static ObrMapaGry Wczytaj(string zob)
    {
        var p = PlikDla(zob);
        if (p == null || !File.Exists(p)) return null;
        return JsonNode.Parse(File.ReadAllText(p)) is JsonObject r ? new ObrMapaGry(p, r) : null;
    }

    /// <summary>
    /// Nowa, pusta mapa obok zobrazowania narysowanego bez pulpitu gry (wpis nazw obiektów SimRail ręcznie, w edytorze):
    /// posterunek gry i kod SUK, bez przypięć. Istniejącej mapy nie nadpisuje (null). Konwerter (zob_do_suk.py) czyta ją jak mapę z pulpit_do_zob.py.
    /// </summary>
    public static ObrMapaGry Utworz(string zob, string posterunek, string kod)
    {
        var p = PlikDla(zob);
        if (p == null || File.Exists(p)) return null;
        var m = new ObrMapaGry(p, new JsonObject
        {
            ["opis"] = "ID SimRail elementów i odcinków zobrazowania (obraz → id rysunku → railNetworkName). Utworzona w edytorze zobrazowania – nazwy wpisane ręcznie.",
            // „zrodlo”: „edytor” – brak ID gry przy torze = jeszcze nieprzypięty (konwerter nie rysuje go przerywaną linią jak tor bez obwodu w grze)
            ["zrodlo"] = "edytor",
            ["posterunek"] = (posterunek ?? "").Trim(), ["kod"] = (kod ?? "").Trim().ToUpperInvariant(),
            ["obrazy"] = new JsonObject(), ["blokady"] = new JsonObject(),
        });
        m.Zapisz();
        return m;
    }

    /// <summary>Zmiana głównego posterunku gry i kodu SUK (np. literówka przy „Utwórz mapę gry…”); przypięcia zostają. Zapis od razu.</summary>
    public void UstawPosterunek(string posterunek, string kod)
    {
        var l = Posterunki;
        var p = new PosterunekGry((posterunek ?? "").Trim(), (kod ?? "").Trim().ToUpperInvariant());
        if (l.Count > 0 && l[0].Kod != p.Kod) PrzepiszPosterunekEl(l[0].Kod, p.Kod);
        if (l.Count == 0) l.Add(p); else l[0] = p;
        ZapiszPosterunki(l);
    }

    /// <summary>Posterunek gry zobrazowania: nazwa jak w grze (pole „posterunek” zrzutu logiki moda) i kod SUK (prefiks id obiektów SUK).</summary>
    public sealed record PosterunekGry(string Nazwa, string Kod);

    /// <summary>
    /// Posterunki gry tego zobrazowania (LCS, sąsiednie nastawnie na jednym rysunku): pole „posterunkiGry” [{nazwa, kod}], a bez niego –
    /// jeden („posterunek”, „kod”). Pierwszy = główny (kod układu SUK). Konwerter daje każdemu elementowi i odcinkowi kod jego posterunku
    /// (ręcznie – <see cref="PosterunekEl"/>, z gry, po prefiksie nastawni w ID, po sąsiadach).
    /// </summary>
    public List<PosterunekGry> Posterunki
    {
        get
        {
            var l = new List<PosterunekGry>();
            if (root["posterunkiGry"] is JsonArray a)
                foreach (var x in a)
                    if (x?["kod"]?.GetValue<string>() is string k && !string.IsNullOrWhiteSpace(k) && !l.Any(p => p.Kod == k.Trim().ToUpperInvariant()))
                        l.Add(new PosterunekGry((x["nazwa"]?.GetValue<string>() ?? "").Trim(), k.Trim().ToUpperInvariant()));
            if (l.Count == 0 && (Posterunek != "" || Kod != "")) l.Add(new PosterunekGry(Posterunek, Kod));
            return l;
        }
    }

    /// <summary>Lista posterunków do mapy: „posterunek”, „kod” = pierwszy; „posterunkiGry” tylko przy kilku (jeden – format jak dawniej).</summary>
    void ZapiszPosterunki(List<PosterunekGry> l)
    {
        root["posterunek"] = l.Count > 0 ? l[0].Nazwa : "";
        root["kod"] = l.Count > 0 ? l[0].Kod : "";
        if (l.Count > 1) root["posterunkiGry"] = new JsonArray(l.Select(p => (JsonNode)new JsonObject { ["nazwa"] = p.Nazwa, ["kod"] = p.Kod }).ToArray());
        else root.Remove("posterunkiGry");
        Zapisz();
    }

    static string BladPosterunku(string nazwa, string kod) =>
        nazwa == "" || kod == "" ? "podaj nazwę posterunku w grze i kod SUK" : kod.Contains(':') || kod.Contains('~') ? "kod bez „:” i „~”" : null;

    /// <summary>Nowy posterunek gry (kod nie może się powtarzać). Zapis od razu. Komunikat błędu albo null.</summary>
    public string DodajPosterunek(string nazwa, string kod)
    {
        nazwa = (nazwa ?? "").Trim(); kod = (kod ?? "").Trim().ToUpperInvariant();
        if (BladPosterunku(nazwa, kod) is string b) return b;
        var l = Posterunki;
        if (l.Any(p => p.Kod == kod)) return $"kod {kod} już jest";
        if (l.Any(p => string.Equals(p.Nazwa, nazwa, StringComparison.CurrentCultureIgnoreCase))) return $"posterunek „{nazwa}” już jest";
        l.Add(new PosterunekGry(nazwa, kod));
        ZapiszPosterunki(l);
        return null;
    }

    /// <summary>Zmiana nazwy / kodu posterunku (ręczne przypisania elementów idą za kodem). Komunikat błędu albo null.</summary>
    public string ZmienPosterunek(string kodByl, string nazwa, string kod)
    {
        nazwa = (nazwa ?? "").Trim(); kod = (kod ?? "").Trim().ToUpperInvariant();
        if (BladPosterunku(nazwa, kod) is string b) return b;
        var l = Posterunki; int i = l.FindIndex(p => p.Kod == kodByl);
        if (i < 0) return $"nie ma posterunku {kodByl}";
        if (kod != kodByl && l.Any(p => p.Kod == kod)) return $"kod {kod} już jest";
        l[i] = new PosterunekGry(nazwa, kod);
        if (kod != kodByl) PrzepiszPosterunekEl(kodByl, kod);
        ZapiszPosterunki(l);
        return null;
    }

    /// <summary>Usunięcie posterunku (zostaje co najmniej jeden); ręczne przypisania do niego znikają – konwerter przypisze od nowa.</summary>
    public string UsunPosterunek(string kod)
    {
        var l = Posterunki;
        if (l.Count <= 1) return "zobrazowanie musi mieć co najmniej jeden posterunek";
        if (l.RemoveAll(p => p.Kod == kod) == 0) return $"nie ma posterunku {kod}";
        PrzepiszPosterunekEl(kod, null);
        ZapiszPosterunki(l);
        return null;
    }

    void PrzepiszPosterunekEl(string byl, string nowy)
    {
        if (root["obrazy"] is not JsonObject ob) return;
        foreach (var (_, on) in ob)
        {
            // domyślny posterunek obrazu dołączonego zobrazowania idzie za kodem
            if (on is JsonObject oo && oo["posterunek"]?.GetValue<string>() == byl) { if (nowy == null) oo.Remove("posterunek"); else oo["posterunek"] = nowy; }
            if (on?["posterunekEl"] is JsonObject pe)
                foreach (var (_, gn) in pe)
                    if (gn is JsonObject g)
                        foreach (var id in g.Where(kv => kv.Value?.GetValue<string>() == byl).Select(kv => kv.Key).ToList())
                            if (nowy == null) g.Remove(id); else g[id] = nowy;
        }
    }

    /// <summary>Posterunek elementu / odcinka wybrany ręcznie (kod) albo null – automatycznie (konwerter).</summary>
    public string PosterunekEl(string obraz, string rodzaj, string id) =>
        root["obrazy"]?[obraz]?["posterunekEl"]?[rodzaj]?[id]?.GetValue<string>();

    /// <summary>Ręczny posterunek elementu / odcinka (kod) albo null – automatycznie. Bez zapisu (<see cref="Zapisz"/>).</summary>
    public void UstawPosterunekEl(string obraz, string rodzaj, string id, string kod)
    {
        if (root["obrazy"] is not JsonObject ob) { if (kod == null) return; root["obrazy"] = ob = new JsonObject(); }
        if (ob[obraz] is not JsonObject o) { if (kod == null) return; ob[obraz] = o = new JsonObject(); }
        if (o["posterunekEl"] is not JsonObject pe) { if (kod == null) return; o["posterunekEl"] = pe = new JsonObject(); }
        if (pe[rodzaj] is not JsonObject g) { if (kod == null) return; pe[rodzaj] = g = new JsonObject(); }
        if (kod == null) g.Remove(id); else g[id] = kod;
    }

    JsonObject Grupa(string obraz, string rodzaj, bool utworz)
    {
        if (root["obrazy"] is not JsonObject ob) { if (!utworz) return null; root["obrazy"] = ob = new JsonObject(); }
        if (ob[obraz] is not JsonObject o) { if (!utworz) return null; ob[obraz] = o = new JsonObject(); }
        if (o[rodzaj] is not JsonObject g) { if (!utworz) return null; o[rodzaj] = g = new JsonObject(); }
        return g;
    }

    /// <summary>ID gry przypięte w mapie (null – brak, <see cref="Bez"/> – świadomie bez obiektu gry).</summary>
    public string Gra(string obraz, string rodzaj, string id) => Grupa(obraz, rodzaj, false)?[id]?.GetValue<string>();

    /// <summary>Wszystkie przypięcia obrazu w mapie (elementy, odcinki i pola odstępów SBL – id „element#nr”; także <see cref="Bez"/>).</summary>
    public IEnumerable<(string Rodzaj, string Id, string Gra)> Przypiete(string obraz)
    {
        foreach (var r in new[] { Elementy, Odcinki })
            if (Grupa(obraz, r, false) is { } g)
                foreach (var (id, v) in g)
                    if (v is JsonValue jv && jv.TryGetValue<string>(out var s)) yield return (r, id, s);
        if (Grupa(obraz, PolaSbl, false) is { } p)
            foreach (var (id, _) in p)
            {
                var l = Pola(obraz, id);
                for (int i = 0; i < l.Count; i++) if (l[i].Length > 0) yield return (PolaSbl, $"{id}#{i}", l[i]);
            }
    }

    /// <summary>
    /// Pola odstępów SBL (element „odstępy SBL”): ID izolacji gry każdego pola, po kolei od stacji (jak <see cref="ObrSymbole.PolaSbl"/>);
    /// "" – pole nieprzypięte. Konwerter (zob_do_suk.py) zastępuje tor pod rzędem pól kreskami pól z tymi izolacjami i dokłada je do odstępów szlaku.
    /// </summary>
    public List<string> Pola(string obraz, string el) =>
        Grupa(obraz, PolaSbl, false)?[el] is JsonArray a ? a.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s : "").ToList() : new();

    /// <summary>
    /// Nazwa odcinka izolowanego na obrazie z ID gry, bez numeru linii i skrótów posterunków (polecenie właściciela 2026-12-15:
    /// „bez skrótów typu Lc_Itz”), pisownia wg wzoru Będzina i Sosnowca Głównego (KOMPUTERY.pdf): odstęp SBL z numerem (km) zostaje
    /// jak w grze – „l1_it2854” → „it2854”; odcinek stacyjny – „JT” + reszta z pierwszą literą wielką: „l1_lc_itz” → „JTZ”,
    /// „l1_lc_itza” → „JTZa”, „l1_lc_its1” → „JTS1”, „l1_lc_it3ca” → „JT3ca”, odcinek między posterunkami „l154_it_lc_pmi_1” → „JT1”.
    /// ID bez części „it…” – null.
    /// </summary>
    public static string NazwaOdcinka(string gra)
    {
        if (string.IsNullOrWhiteSpace(gra) || gra.Trim() == Bez) return null;
        var cz = gra.Trim().Split('_', StringSplitOptions.RemoveEmptyEntries);
        int k = Array.FindLastIndex(cz, c => c.StartsWith("it", StringComparison.OrdinalIgnoreCase));
        if (k < 0) return null;
        // „it” osobno („l154_it_lc_pmi_1”): po nim skróty posterunków, nazwa to ostatnia część
        var r = cz[k].Length > 2 ? cz[k][2..] : k < cz.Length - 1 ? cz[^1] : "";
        if (r.Length == 0) return null;
        // „it2854” – odstęp SBL (numer km): na wzorze tak samo jak w grze
        if (cz[k].Length > 2 && r.All(char.IsDigit)) return "it" + r;
        return "JT" + char.ToUpperInvariant(r[0]) + r[1..].ToLowerInvariant();
    }

    /// <summary>Przypięcie pola <paramref name="i"/> odstępów SBL (null / "" – usunięcie). Bez zapisu – <see cref="Zapisz"/>.</summary>
    public void UstawPole(string obraz, string el, int i, string gra)
    {
        if (i < 0) return;
        var l = Pola(obraz, el);
        while (l.Count <= i) l.Add("");
        l[i] = (gra ?? "").Trim();
        while (l.Count > 0 && l[^1].Length == 0) l.RemoveAt(l.Count - 1);
        var g = Grupa(obraz, PolaSbl, l.Count > 0);
        if (g == null) return;
        if (l.Count == 0) g.Remove(el); else g[el] = new JsonArray(l.Select(x => (JsonNode)JsonValue.Create(x)).ToArray());
    }

    /// <summary>Przypięcie ręczne: ID gry, <see cref="Bez"/> albo null (usunięcie – konwerter znów zaproponuje).</summary>
    public void Ustaw(string obraz, string rodzaj, string id, string gra)
    {
        var g = Grupa(obraz, rodzaj, gra != null);
        if (g == null) return;
        if (string.IsNullOrWhiteSpace(gra)) g.Remove(id); else g[id] = gra.Trim();
    }

    /// <summary>Znane ID gry danego rodzaju (wszystkie obrazy): elementy – z numerów (<c>zwr:</c>, <c>syg:</c>, <c>wyk:</c>), strzałki blokady – z pola „blokady”,
    /// odcinki – obwody / tory z przypięć odcinków. Do wyboru ręcznego.</summary>
    public List<string> Znane(string rodzaj, string prefiksNumeru = null)
    {
        var w = new SortedSet<string>(StringComparer.Ordinal);
        if (root["obrazy"] is not JsonObject ob) return w.ToList();
        foreach (var (_, on) in ob)
        {
            if (on is not JsonObject o) continue;
            if (rodzaj == Elementy && prefiksNumeru != null && o["numery"] is JsonObject nr)
                foreach (var (k, v) in nr)
                    if (k.StartsWith(prefiksNumeru + ":", StringComparison.Ordinal) && v is JsonArray a)
                        foreach (var x in a) if (x?.GetValue<string>() is string s) w.Add(s);
            if (rodzaj == Elementy && prefiksNumeru == Blokada && root["blokady"] is JsonObject bl)
                foreach (var (k, _) in bl) w.Add(k);
            if (o[rodzaj] is JsonObject g && prefiksNumeru == null)
                foreach (var (_, v) in g) if (v?.GetValue<string>() is string s && s != Bez) w.Add(s);
        }
        return w.ToList();
    }

    /// <summary>
    /// Typy blokad liniowych (pole „blokady”: ID blokady gry → typ). Wartość z pulpitu gry (lineBlockType: SHL, Eac, Eap…) albo typ SUK
    /// wybrany ręcznie (<see cref="TypyBlokadSuk"/>) – zob_do_suk.py bierze typ SUK wprost, kod gry tłumaczy.
    /// </summary>
    public static readonly (string Kod, string Nazwa)[] TypyBlokadSuk =
    {
        // jednokierunkowe: „…wj” – pociągi jadą do tej stacji (blok końcowy tutaj), bez przyrostka – od tej stacji (blok początkowy tutaj)
        ("sbl", "SBL dwukierunkowa"), ("sbl1", "SBL jednokier. – wyjazd ode mnie"), ("sbl1wj", "SBL jednokier. – wjazd do mnie"),
        ("pol", "PBL dwukierunkowa"), ("pol1", "PBL jednokier. – wyjazd (blok początkowy u mnie)"),
        ("pol1wj", "PBL jednokier. – wjazd (blok końcowy u mnie)"),
        // typ C (trzyokienkowa, Ie-104 § 8 pkt 19): Po, Ko, Pzk, dPo, dKo – bez Wbl
        ("c", "PBL typu C dwukierunkowa"), ("c1", "PBL typu C jednokier. – wyjazd (Po u mnie)"), ("c1wj", "PBL typu C jednokier. – wjazd (Ko u mnie)"),
        ("tel", "bez blokady – telefoniczne zapowiadanie"),
    };

    /// <summary>Typ SUK dla kodu gry (jak TYPY_BLOKAD w zob_do_suk.py); kod niezrozumiały – SBL.</summary>
    public static string TypSuk(string wpis)
    {
        var w = (wpis ?? "").Trim().ToLowerInvariant();
        if (TypyBlokadSuk.Any(t => t.Kod == w)) return w;
        return w switch { "eap" or "ctz" => "pol", "tel" => "tel", _ => "sbl" };      // „c” (typ C z gry) – wprost, jest na liście
    }

    /// <summary>Pulpit gry, na który zobrazowanie jest nakładką (pole „pulpitGry”): komputerowy (EBI, domyślnie) albo Domino.</summary>
    public const string PulpitKomputer = "komputer", PulpitDomino = "domino";

    public string PulpitGry
    {
        get => string.Equals(root["pulpitGry"]?.GetValue<string>(), PulpitDomino, StringComparison.OrdinalIgnoreCase) ? PulpitDomino : PulpitKomputer;
        set { if (value == PulpitDomino) root["pulpitGry"] = PulpitDomino; else root.Remove("pulpitGry"); }
    }

    public List<(string Gra, string Wpis)> Blokady() =>
        root["blokady"] is JsonObject b ? b.Select(kv => (kv.Key, kv.Value?.GetValue<string>() ?? "")).OrderBy(x => x.Key, StringComparer.Ordinal).ToList() : new();

    public void UstawBlokade(string gra, string typ)
    {
        if (root["blokady"] is not JsonObject b) root["blokady"] = b = new JsonObject();
        var k = b.Select(kv => kv.Key).FirstOrDefault(x => string.Equals(x, gra, StringComparison.OrdinalIgnoreCase)) ?? gra;
        if (string.IsNullOrWhiteSpace(typ)) b.Remove(k); else b[k] = typ;
    }

    /// <summary>
    /// Pamięć przypięć na przerysowanie (uwaga właściciela 2026-12-07: po usunięciu i narysowaniu toru od nowa przypięcia ginęły):
    /// położenie każdego przypiętego odcinka („geom”: x1, y1, x2, y2) i numer każdego przypiętego elementu („numery”: „zwr:12” → ID gry).
    /// Wpisy usuniętych odcinków / elementów zostają – konwerter daje nowemu odcinkowi w tym samym miejscu obiekt gry starego
    /// (stan „położenie”), nowemu elementowi o tym numerze – obiekt starego („numer”). Bez zapisu (<see cref="Zapisz"/>).
    /// </summary>
    public void Pamietaj(ObrObraz o)
    {
        if (o == null) return;
        var od = Grupa(o.Id, Odcinki, false); var el = Grupa(o.Id, Elementy, false);
        if (od == null && el == null) return;
        var ob = (JsonObject)root["obrazy"]![o.Id]!;
        if (od != null)
        {
            if (ob["geom"] is not JsonObject g) ob["geom"] = g = new JsonObject();
            foreach (var e in o.Odcinki)
                if (od[e.Id]?.GetValue<string>() is string gra && gra != Bez && e.Pkt.Count == 0)
                {
                    var (a, b) = ObrGraf.Konce(o, e);
                    g[e.Id] = new JsonArray(a[0], a[1], b[0], b[1]);
                }
        }
        if (el != null)
        {
            if (ob["numery"] is not JsonObject nr) ob["numery"] = nr = new JsonObject();
            foreach (var e in o.Elementy)
            {
                var rodz = RodzajElementu(e.Typ);
                var tekst = e.Opisy.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d.Tekst))?.Tekst?.Trim();
                if (rodz is null or Blokada || string.IsNullOrEmpty(tekst) || el[e.Id]?.GetValue<string>() is not string gra || gra == Bez) continue;
                var k = $"{rodz}:{tekst}";
                if (nr[k] is not JsonArray l) nr[k] = l = new JsonArray();
                if (!l.Any(x => x?.GetValue<string>() == gra)) l.Add(gra);
            }
        }
    }

    /// <summary>Kopia „geom” obrazu (null – brak) – do cofnięcia przeskalowania (mapa nie należy do cofania zobrazowania).</summary>
    public JsonObject Geom(string obraz) => root["obrazy"]?[obraz]?["geom"]?.DeepClone() as JsonObject;

    /// <summary>„geom” obrazu z kopii (<see cref="Geom"/>); null – usunięcie. Bez zapisu.</summary>
    public void UstawGeom(string obraz, JsonObject g)
    {
        if (root["obrazy"]?[obraz] is not JsonObject o) return;
        if (g == null) o.Remove("geom"); else o["geom"] = g.DeepClone();
    }

    /// <summary>
    /// Przeskalowanie zapamiętanych położeń odcinków obrazu (<see cref="ObrSkala"/>) – także usuniętych, żeby konwerter po przerysowaniu
    /// znalazł obiekt gry w nowym miejscu. Bez zapisu.
    /// </summary>
    public void SkalujGeom(string obraz, Func<int, int> fx, Func<int, int> fy)
    {
        if (root["obrazy"]?[obraz]?["geom"] is not JsonObject g) return;
        foreach (var (_, v) in g.ToList())
            if (v is JsonArray a)
                for (int i = 0; i < a.Count; i++)
                    if (a[i] is JsonValue x && x.TryGetValue<double>(out var d)) a[i] = (i % 2 == 0 ? fx : fy)((int)Math.Round(d));
    }

    /// <summary>Mapa utworzona w edytorze (brak ID gry przy torze = jeszcze nieprzypięty), nie z pulpitu gry.</summary>
    public bool ZEdytora => root["zrodlo"]?.GetValue<string>() == "edytor" || (root["opis"]?.GetValue<string>() ?? "").Contains("Utworzona w edytorze");

    /// <summary>
    /// Dołączenie mapy innego zobrazowania (<see cref="ObrLaczenie"/>): jej posterunki (nowe kody) dochodzą do listy, mapy obrazów – pod nowymi id
    /// (<paramref name="noweId"/>: id obrazu w <paramref name="inna"/> → id w tym zobrazowaniu) z domyślnym posterunkiem obrazu („posterunek” –
    /// główny posterunek <paramref name="inna"/>) i źródłem („zrodlo”: gra / edytor), typy blokad – brakujące. Zapis od razu. Zwraca uwagi.
    /// </summary>
    public List<string> Dolacz(ObrMapaGry inna, IReadOnlyDictionary<string, string> noweId)
    {
        var uwagi = new List<string>();
        var l = Posterunki; var pi = inna.Posterunki;
        var kody = new Dictionary<string, string>();     // kod w dołączanej mapie → kod tutaj
        foreach (var p in pi)
        {
            var jest = l.FirstOrDefault(x => string.Equals(x.Nazwa, p.Nazwa, StringComparison.CurrentCultureIgnoreCase));
            if (jest != null) { kody[p.Kod] = jest.Kod; continue; }            // ten sam posterunek gry – jego kod
            var kod = p.Kod;
            if (l.Any(x => x.Kod == kod))
            {
                // ten sam kod, inny posterunek (np. „GEN” z pulpit_do_zob.py) – nowy kod z inicjałów nazwy; zmiana w zakładce Gra
                var baza = new string(p.Nazwa.Split(new[] { ' ', '_', '-', '.' }, StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0])).Where(char.IsLetterOrDigit).ToArray());
                if (baza.Length < 2) baza = new string(p.Nazwa.Where(char.IsLetter).Take(2).ToArray()).ToUpperInvariant();
                if (baza.Length < 2) baza = kod;
                kod = baza;
                for (int n = 2; l.Any(x => x.Kod == kod); n++) kod = baza + n;
                uwagi.Add($"kod {p.Kod} ma już posterunek „{l.First(x => x.Kod == p.Kod).Nazwa}” – „{p.Nazwa}” dostał kod {kod} (zmiana: zakładka Gra, Posterunki)");
            }
            kody[p.Kod] = kod;
            l.Add(new PosterunekGry(p.Nazwa, kod));
        }
        string Kod(string k) => k != null && kody.TryGetValue(k, out var n) ? n : k;
        if (root["obrazy"] is not JsonObject ob) root["obrazy"] = ob = new JsonObject();
        foreach (var (stary, nowy) in noweId)
        {
            var o = inna.root["obrazy"]?[stary]?.DeepClone() as JsonObject ?? new JsonObject();
            o["posterunek"] = o["posterunek"]?.GetValue<string>() is string pk ? Kod(pk) : pi.Count > 0 ? Kod(pi[0].Kod) : null;
            if (o["posterunek"] == null) o.Remove("posterunek");
            if (o["posterunekEl"] is JsonObject pe)
                foreach (var (_, gn) in pe)
                    if (gn is JsonObject g)
                        foreach (var (id, v) in g.ToList()) g[id] = Kod(v?.GetValue<string>());
            o["zrodlo"] ??= inna.ZEdytora ? "edytor" : "gra";
            ob[nowy] = o;
        }
        if (inna.root["blokady"] is JsonObject bi && bi.Count > 0)
        {
            if (root["blokady"] is not JsonObject b) root["blokady"] = b = new JsonObject();
            foreach (var (k, v) in bi)
                if (!b.Any(x => string.Equals(x.Key, k, StringComparison.OrdinalIgnoreCase))) b[k] = v?.DeepClone();
        }
        ZapiszPosterunki(l);
        return uwagi;
    }

    /// <summary>Domyślny posterunek obrazu dołączonego z innego zobrazowania (kod) albo null – główny.</summary>
    public string PosterunekObrazu(string obraz) => root["obrazy"]?[obraz]?["posterunek"]?.GetValue<string>();

    public void Zapisz()
    {
        // poprzednia wersja – raz na otwarcie mapy (.bak), jak przy zapisie zobrazowania
        if (!kopia && File.Exists(Plik)) { File.Copy(Plik, Plik + ".bak", true); kopia = true; }
        var tmp = Plik + ".tmp";
        File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        File.Move(tmp, Plik, true);
    }

    public const string Blokada = "blk";

    /// <summary>Rodzaj obiektu gry dla typu elementu (jak RODZ_EL w zob_do_suk.py, plus strzałka blokady); null – element bez obiektu gry (napis, peron…).</summary>
    public static string RodzajElementu(string typ) => typ switch
    {
        ObrSymbole.Zwrotnica => "zwr",
        // powtórzenie stanu – obiekt gry (np. semafor wjazdowy stacji sąsiedniej, jak WJ w Łazach); zob_do_suk.py → „repeaters”, obiekt „gra:ID”
        ObrSymbole.Semafor or ObrSymbole.Tarcza or ObrSymbole.Powtarzacz or ObrSymbole.Pk or ObrSymbole.PowtorzenieStanu => "syg",
        ObrSymbole.Wykolejnica => "wyk",
        // strzałka blokady – ID blokady liniowej gry (EBI300LineBlock); konwerter nie zgaduje go po numerze, tylko z mapy
        ObrSymbole.StrzalkaBlokady => Blokada,
        _ => null,
    };
}

/// <summary>
/// Stan przypięć z konwertera (<c>zob_do_suk.py --tylko-przypiecia</c> → <c>&lt;układ&gt;.przypiecia_gry.json</c>): dla każdego
/// elementu i odcinka – ID gry, skąd (mapa, numer, położenie, sąsiedzi, bez) albo brak / niejednoznaczny z kandydatami.
/// Jedno źródło reguł – edytor tylko pokazuje wynik konwertera.
/// </summary>
public sealed class ObrStanGry
{
    /// <param name="Post">kod posterunku (kilka posterunków w zobrazowaniu); PostZ – skąd: reczny, gra, prefiks, sasiedzi, tor, glowny.</param>
    /// <param name="Podzial">propozycja podziału odcinka z topologii gry: punkty (od końca A) i obwody kolejnych części.</param>
    /// <param name="Topologia">obwód z topologii gry inny niż w mapie (uwaga, bez zmiany).</param>
    public sealed record Poz(string Gra, string Stan, IReadOnlyList<string> Kandydaci, string Post = null, string PostZ = null,
                             PodzialGry Podzial = null, string Topologia = null);
    /// <summary>
    /// Propozycja podziału odcinka rysunku na granicach obwodów gry (zob_do_suk.py / topologia_gry.py). <paramref name="Zgodne"/> – przypięcia
    /// z mapy zgodne z podziałem, choć to nie obwody części (import .ebis: tor gry tNNNN leżący na obwodach z propozycji).
    /// </summary>
    public sealed record PodzialGry(IReadOnlyList<int[]> Punkty, IReadOnlyList<string> Obwody, IReadOnlyList<string> Zgodne = null)
    {
        /// <summary>Przypięcie z mapy nie przeczy podziałowi: obwód jednej z części albo tor zgodny wg konwertera.</summary>
        public bool Zgadza(string gra) => Obwody.Contains(gra) || (Zgodne?.Contains(gra) ?? false);
    }
    public const string Mapa = "mapa", Numer = "numer", Polozenie = "polozenie", Sasiedzi = "sasiedzi", BezObiektu = "bez", Brak = "brak", Niejednoznaczny = "niejednoznaczny",
                        Topologia = "topologia";

    public string Plik { get; private init; }
    public DateTime Utworzono { get; private init; }
    public List<string> Nieumieszczone { get; } = new();
    readonly Dictionary<(string Obraz, string Rodzaj, string Id), Poz> poz = new();

    public static string PlikDla(string zob) => zob == null ? null
        : zob.EndsWith(".zob.json", StringComparison.OrdinalIgnoreCase) ? zob[..^".zob.json".Length] + ".przypiecia_gry.json" : zob + ".przypiecia_gry.json";

    public static ObrStanGry Wczytaj(string zob)
    {
        var p = PlikDla(zob);
        if (p == null || !File.Exists(p)) return null;
        if (JsonNode.Parse(File.ReadAllText(p)) is not JsonObject r) return null;
        var s = new ObrStanGry { Plik = p, Utworzono = DateTime.TryParse(r["utworzono"]?.GetValue<string>(), out var t) ? t : File.GetLastWriteTime(p) };
        if (r["obrazy"] is JsonObject ob)
            foreach (var (oid, on) in ob)
                foreach (var rodz in new[] { ObrMapaGry.Elementy, ObrMapaGry.Odcinki })
                    if (on?[rodz] is JsonObject g)
                        foreach (var (id, v) in g)
                            s.poz[(oid, rodz, id)] = new Poz(v?["gra"]?.GetValue<string>(), v?["stan"]?.GetValue<string>() ?? Brak,
                                (v?["kandydaci"] as JsonArray)?.Select(x => x?.GetValue<string>()).Where(x => x != null).ToList() ?? new List<string>(),
                                v?["post"]?.GetValue<string>(), v?["postZ"]?.GetValue<string>(), CzytajPodzial(v?["podzial"]), v?["topologia"]?.GetValue<string>());
        if (r["nieumieszczone"] is JsonArray n) s.Nieumieszczone.AddRange(n.Select(x => x?.GetValue<string>()).Where(x => x != null));
        return s;
    }

    static PodzialGry CzytajPodzial(JsonNode n)
    {
        if (n?["punkty"] is not JsonArray p || n["obwody"] is not JsonArray ob) return null;
        var pk = p.OfType<JsonArray>().Where(x => x.Count >= 2).Select(x => new[] { x[0]!.GetValue<int>(), x[1]!.GetValue<int>() }).ToList();
        var o = ob.Select(x => x?.GetValue<string>()).ToList();
        var zg = (n["zgodne"] as JsonArray)?.Select(x => x?.GetValue<string>()).Where(x => !string.IsNullOrEmpty(x)).ToList();
        return pk.Count > 0 && o.Count == pk.Count + 1 && o.All(x => !string.IsNullOrEmpty(x)) ? new PodzialGry(pk, o, zg) : null;
    }

    /// <summary>Propozycje z topologii gry na obrazie: podziały odcinków i przypięcia całych odcinków (stan „topologia”).</summary>
    public IEnumerable<(string Id, Poz P)> PropozycjeTopologii(string obraz) =>
        Obrazu(obraz).Where(x => x.Rodzaj == ObrMapaGry.Odcinki && (x.P.Podzial != null || x.P.Stan == Topologia)).Select(x => (x.Id, x.P));

    public Poz Stan(string obraz, string rodzaj, string id) => poz.TryGetValue((obraz, rodzaj, id), out var p) ? p : null;

    /// <summary>Po przypięciu ręcznym w edytorze – stan tej pozycji bez ponownego uruchamiania konwertera.</summary>
    public void Ustaw(string obraz, string rodzaj, string id, string gra)
    {
        var p = Stan(obraz, rodzaj, id);
        poz[(obraz, rodzaj, id)] = (gra == null ? new Poz(null, Brak, p?.Kandydaci ?? Array.Empty<string>())
                                    : gra == ObrMapaGry.Bez ? new Poz(null, BezObiektu, Array.Empty<string>()) : new Poz(gra, Mapa, Array.Empty<string>()))
                                   with { Post = p?.Post, PostZ = p?.PostZ, Podzial = p?.Podzial, Topologia = p?.Topologia };
    }

    /// <summary>Pozycja stanu wprost (cofnięcie przyjęcia propozycji z topologii); null – usunięta.</summary>
    public void UstawPoz(string obraz, string rodzaj, string id, Poz p)
    {
        if (p == null) poz.Remove((obraz, rodzaj, id)); else poz[(obraz, rodzaj, id)] = p;
    }

    /// <summary>Po ręcznym wyborze posterunku w edytorze (kod; null – automatycznie: do „Przelicz” posterunek nieznany).</summary>
    public void UstawPost(string obraz, string rodzaj, string id, string kod)
    {
        var p = Stan(obraz, rodzaj, id) ?? new Poz(null, Brak, Array.Empty<string>());
        poz[(obraz, rodzaj, id)] = p with { Post = kod, PostZ = kod == null ? null : "reczny" };
    }

    /// <summary>Skąd posterunek (pole postZ konwertera).</summary>
    public static string OpisPost(string z) => z switch
    {
        "reczny" => "wybrany ręcznie", "gra" => "z gry", "prefiks" => "po prefiksie nastawni w ID", "sasiedzi" => "po sąsiednich odcinkach",
        "tor" => "z toru, na którym stoi", "glowny" => "główny (nic nie wskazuje innego)", "obraz" => "posterunek obrazu (dołączone zobrazowanie)", null => "nieznany – Przelicz (F5)", _ => z,
    };

    public IEnumerable<(string Rodzaj, string Id, Poz P)> Obrazu(string obraz) =>
        poz.Where(kv => kv.Key.Obraz == obraz).Select(kv => (kv.Key.Rodzaj, kv.Key.Id, kv.Value));

    /// <summary>Do przypięcia: brak albo niejednoznaczny.</summary>
    public static bool DoPrzypiecia(Poz p) => p != null && (p.Stan == Brak || p.Stan == Niejednoznaczny);

    public static string Opis(string stan) => stan switch
    {
        Mapa => "z mapy", Numer => "po numerze z opisu", "semafor" => "od semafora przy strzałce (ID semafora w grze + „bl”)", Polozenie => "po położeniu (leży na odcinku z gry)", Topologia => "po topologii gry (droga między zwrotnicami)", Sasiedzi => "po sąsiadach (ten sam obwód po obu końcach)",
        BezObiektu => "świadomie bez obiektu gry", "pola" => "pod polami odstępów SBL (izolacje pól)", Niejednoznaczny => "do wyjaśnienia – numer niejednoznaczny", Brak => "brak obiektu gry", _ => stan,
    };
}
