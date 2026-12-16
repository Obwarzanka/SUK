// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Text.Json.Nodes;

namespace Lcs.Model;

/// <summary>
/// Blok blokady stacyjnej w zobrazowaniu (Ie-104 § 8 pkt 20, Ie-20 § 19) – projektuje go człowiek w edytorze zobrazowania (zakładka
/// „Blokada stacyjna”). Odwołania do UT: posterunki (<see cref="UtPost.Id"/>), semafory (<see cref="UtDevice.Id"/>), zwrotnice
/// (<see cref="UtTurnout.Id"/> + „+” / „-”). Eksport do <c>station.json</c> (sekcja „blokadaStacyjna”) – <see cref="DoSymulatora"/>.
/// </summary>
public class ObrBlokStacyjny
{
    public string Id { get; set; } = ObrId.Nowy();
    /// <summary>Oznaczenie na obrazie (Ie-104 pkt 20 ust. 3): „Oz”, „Dn1R”, „DnX1”, „DnSzA”.</summary>
    public string Label { get; set; } = "";
    /// <summary>„nakaz”, „nakazSz” albo „zgoda”.</summary>
    public string Rodzaj { get; set; } = Nakaz;
    /// <summary>Nastawnia dysponująca i wykonawcza – posterunki UT.</summary>
    public string Dysp { get; set; }
    public string Wyk { get; set; }
    /// <summary>Semafory (UT), których przebiegi uzależnia blok; <see cref="Konce"/> – końce przebiegów (UT), pusta – każdy.</summary>
    public List<string> Sygnaly { get; set; } = new();
    public List<string> Konce { get; set; } = new();
    /// <summary>Warunki dania bloku: zwrotnica UT z położeniem („id+”, „id-”).</summary>
    public List<string> Zwrotnice { get; set; } = new();
    /// <summary>Dodatkowe zgody (Id bloków „zgoda”) – Ie-104 pkt 20 ust. 3 lit. g.</summary>
    public List<string> WymagaZgody { get; set; } = new();
    /// <summary>
    /// Zgody przeciwne (Id bloków „zgoda” w drugą stronę) – dwie nastawnie dysponujące, Ie-20 § 19 ust. 2: tylko zgody, para Dz-Oz w każdą
    /// stronę; czynna zgoda wyklucza przeciwną. Relacja symetryczna (edytor wpisuje ją w obu blokach).
    /// </summary>
    public List<string> Przeciwne { get; set; } = new();
    /// <summary>„samoczynny” (po zwolnieniu przebiegu) albo „reczny” (poleceniem).</summary>
    public string Zwrot { get; set; } = Samoczynny;

    public const string Nakaz = "nakaz", NakazSz = "nakazSz", Zgoda = "zgoda", Samoczynny = "samoczynny", Reczny = "reczny";
    public static readonly (string Key, string Name)[] Rodzaje = { (Nakaz, "nakaz (Dn → On)"), (NakazSz, "nakaz na sygnał zastępczy (DnSz)"), (Zgoda, "zgoda (Dz → Oz)") };
    public static readonly (string Key, string Name)[] Zwroty = { (Samoczynny, "samoczynnie po zwolnieniu przebiegu"), (Reczny, "poleceniem (oDn / oZZ)") };
    /// <summary>Posterunek, w którym blok uzależnia przebiegi: wykonawcza (nakaz) albo dysponująca (zgoda).</summary>
    public string Uzalezniony => Rodzaj == Zgoda ? Dysp : Wyk;
}

/// <summary>Ramka bloków na obrazie (Ie-104 pkt 20 ust. 1 lit. b): lewy górny róg [j.], zwrot grotu (±1), wiersze Id bloków, posterunek strony.</summary>
public class ObrRamkaBs
{
    public string Id { get; set; } = ObrId.Nowy();
    public int[] P { get; set; } = { 0, 0 };
    public int Kier { get; set; } = 1;
    /// <summary>Wysokość [j.] przy blokach grupowych (lit. h); 0 – wg liczby wierszy.</summary>
    public int H { get; set; }
    /// <summary>Posterunek UT, na którego obrazie stoi ramka (lit. c – także wykonawcza); null – każdy.</summary>
    public string Post { get; set; }
    public List<List<string>> Wiersze { get; set; } = new();
}

/// <summary>Eksport blokady stacyjnej do <c>station.json</c> i kontrola danych.</summary>
public static class ObrBlokadaStacyjna
{
    /// <summary>
    /// Klucze bloków w symulatorze („KOD:oznaczenie”, przy powtórzeniu z numerem) i sekcja „blokadaStacyjna” (bez ramek – te są w „display”).
    /// <paramref name="sigKey"/> – id urządzenia UT → sygnalizator symulatora; <paramref name="swKey"/> – id rozjazdu UT → zwrotnica symulatora.
    /// </summary>
    public static (JsonObject Sekcja, Dictionary<string, string> Klucze) Eksport(UtProject ut, IList<ObrBlokStacyjny> bloki,
        IReadOnlyDictionary<string, string> sigKey, IReadOnlyDictionary<string, string> swKey, List<string> uw)
    {
        var klucze = new Dictionary<string, string>();
        var sek = new JsonObject();
        if (bloki == null || bloki.Count == 0) return (null, klucze);
        string Kod(string postId) => ut.Posts.FirstOrDefault(p => p.Id == postId)?.Kod is { Length: > 0 } k ? k : null;
        foreach (var b in bloki)
        {
            var baza = $"{Kod(b.Dysp) ?? "BS"}:{(b.Label.Length > 0 ? b.Label : "blok")}";
            var k = baza; for (int i = 2; klucze.ContainsValue(k); i++) k = $"{baza}_{i}";
            klucze[b.Id] = k;
        }
        foreach (var b in bloki)
        {
            string nazwa = b.Label.Length > 0 ? b.Label : "(bez oznaczenia)";
            string dysp = Kod(b.Dysp), wyk = Kod(b.Wyk);
            if (dysp == null || wyk == null) uw.Add($"blok stacyjny {nazwa}: nie wskazano nastawni dysponującej albo wykonawczej – pominięty");
            if (dysp == null || wyk == null) continue;
            var syg = new JsonArray(); var konce = new JsonArray(); var zwr = new JsonArray(); var zg = new JsonArray(); var prz = new JsonArray();
            foreach (var s in b.Sygnaly) if (sigKey.TryGetValue(s, out var sk)) syg.Add(sk); else uw.Add($"blok stacyjny {nazwa}: semafor UT {s} nie trafił do symulatora");
            foreach (var s in b.Konce) if (sigKey.TryGetValue(s, out var sk)) konce.Add(sk); else uw.Add($"blok stacyjny {nazwa}: koniec przebiegu UT {s} nie trafił do symulatora");
            foreach (var z in b.Zwrotnice)
                if (z.Length > 1 && z[^1] is '+' or '-' && swKey.TryGetValue(z[..^1], out var zk)) zwr.Add(zk + z[^1]);
                else uw.Add($"blok stacyjny {nazwa}: zwrotnica UT {z} nie trafiła do symulatora");
            foreach (var z in b.WymagaZgody) if (klucze.TryGetValue(z, out var zk)) zg.Add(zk);
            foreach (var z in b.Przeciwne) if (klucze.TryGetValue(z, out var zk)) prz.Add(zk);
            if (syg.Count == 0) uw.Add($"blok stacyjny {nazwa}: brak semaforów – blok niczego nie uzależnia");
            sek[klucze[b.Id]] = new JsonObject
            {
                ["rodzaj"] = b.Rodzaj, ["label"] = b.Label, ["dysp"] = dysp, ["wyk"] = wyk, ["sygnaly"] = syg, ["konce"] = konce,
                ["zwrotnice"] = zwr, ["wymagaZgody"] = zg, ["przeciwne"] = prz, ["zwrot"] = b.Zwrot == ObrBlokStacyjny.Reczny ? "reczny" : "samoczynny",
            };
        }
        return (new JsonObject { ["bloki"] = sek, ["ramki"] = new JsonArray() }, klucze);
    }

    /// <summary>Ramka w formacie „display.blokadaStacyjnaRamki” (x przesunięte o początek strony).</summary>
    public static JsonObject Ramka(UtProject ut, ObrRamkaBs r, IReadOnlyDictionary<string, string> klucze, double x0)
    {
        var w = new JsonArray();
        foreach (var row in r.Wiersze)
        {
            var a = new JsonArray(); foreach (var id in row) if (klucze.TryGetValue(id, out var k)) a.Add(k);
            if (a.Count > 0) w.Add(a);
        }
        if (w.Count == 0) return null;
        var o = new JsonObject { ["x"] = r.P[0] + x0, ["y"] = r.P[1], ["kier"] = r.Kier < 0 ? -1 : 1, ["bloki"] = w };
        if (r.H > 0) o["h"] = r.H;
        if (r.Post != null && ut.Posts.FirstOrDefault(p => p.Id == r.Post)?.Kod is { Length: > 0 } kod) o["post"] = kod;
        return o;
    }

    /// <summary>Dwie nastawnie dysponujące (Ie-20 § 19 ust. 2): między posterunkami są zgody w obie strony.</summary>
    public static bool DwieDysponujace(IEnumerable<ObrBlokStacyjny> bloki, string a, string b) =>
        a != null && b != null && a != b && bloki.Any(x => x.Rodzaj == ObrBlokStacyjny.Zgoda && x.Wyk == a && x.Dysp == b) && bloki.Any(x => x.Rodzaj == ObrBlokStacyjny.Zgoda && x.Wyk == b && x.Dysp == a);

    /// <summary>Uwagi do bloku (panel edytora i Sprawdź): posterunki, semafory, warunki – nastawnie i obiekty z UT.</summary>
    public static List<string> Uwagi(UtProject ut, ObrBlokStacyjny b, IList<ObrBlokStacyjny> wszystkie) => Uwagi(ObrBsZrodlo.ZUt(ut), b, wszystkie);

    /// <summary>Uwagi do bloku: posterunki, semafory, warunki – ze źródła (UT albo posterunki gry i elementy obrazów).</summary>
    public static List<string> Uwagi(ObrBsZrodlo z, ObrBlokStacyjny b, IList<ObrBlokStacyjny> wszystkie)
    {
        var u = new List<string>();
        string skad = z.Gra ? "z obrazu" : "z UT";
        if (string.IsNullOrWhiteSpace(b.Label)) u.Add("brak oznaczenia (np. Oz, DnX1)");
        if (b.Dysp == null || b.Wyk == null) u.Add("wskaż nastawnię dysponującą i wykonawczą");
        else if (b.Dysp == b.Wyk) u.Add("nastawnia dysponująca i wykonawcza to ten sam posterunek");
        foreach (var p in new[] { b.Dysp, b.Wyk })
            if (p != null && z.Posty.All(x => x.Id != p)) u.Add($"posterunek {p} nie istnieje {(z.Gra ? "wśród posterunków gry" : "w UT")}");
        if (b.Sygnaly.Count == 0) u.Add("brak semaforów");
        foreach (var s in b.Sygnaly)
            if (z.Semafor(s) is not { } d) u.Add($"semafor {s} usunięty {skad}");
            else if (b.Uzalezniony != null && d.Post != null && d.Post != b.Uzalezniony)
                u.Add($"semafor {d.Nazwa} należy do innego posterunku niż {(b.Rodzaj == ObrBlokStacyjny.Zgoda ? "dysponująca" : "wykonawcza")}");
        foreach (var s in b.Konce) if (z.Semafor(s) == null) u.Add($"koniec przebiegu {s} usunięty {skad}");
        foreach (var x in b.Zwrotnice) if (x.Length < 2 || z.Zwrotnica(x[..^1]) == null) u.Add($"zwrotnica {x} usunięta {skad}");
        foreach (var x in b.WymagaZgody) if (wszystkie.FirstOrDefault(y => y.Id == x) is not { Rodzaj: ObrBlokStacyjny.Zgoda }) u.Add("dodatkowa zgoda – to nie blok zgody");
        foreach (var x in b.Przeciwne)
            if (wszystkie.FirstOrDefault(y => y.Id == x) is not { Rodzaj: ObrBlokStacyjny.Zgoda } o || b.Rodzaj != ObrBlokStacyjny.Zgoda) u.Add("zgoda przeciwna – to nie para bloków zgody");
            else if (o.Dysp != b.Wyk || o.Wyk != b.Dysp) u.Add($"zgoda przeciwna {o.Label} nie idzie w drugą stronę ({z.Kod(b.Dysp)} → {z.Kod(b.Wyk)})");
        if (b.Rodzaj != ObrBlokStacyjny.Zgoda && DwieDysponujace(wszystkie, b.Dysp, b.Wyk))
            u.Add($"nakaz między dwiema nastawniami dysponującymi {z.Kod(b.Dysp)} i {z.Kod(b.Wyk)} (zgody w obie strony) – Ie-20 § 19 ust. 2: tylko zgody");
        return u;
    }
}

/// <summary>
/// Skąd blokada stacyjna bierze nastawnie, semafory i zwrotnice (decyzja właściciela 2026-11-30: „z posterunków gry”):
/// <list type="bullet">
/// <item>UT – posterunki (<see cref="UtPost.Id"/>), semafory i rozjazdy UT z posterunkiem toru; eksport <see cref="DoSymulatora"/>;</item>
/// <item>gra (zobrazowanie bez posterunków w UT, z mapą obiektów SimRail) – posterunki gry (kod SUK), semafory i zwrotnice – elementy
/// obrazów (Id elementu) z posterunkiem z mapy / stanu przypięć; eksport <c>zob_do_suk.py</c> (pulpit zdalny SimRail).</item>
/// </list>
/// </summary>
public sealed class ObrBsZrodlo
{
    /// <summary>Obiekt do wyboru: Id (UT albo elementu obrazu), nazwa na liście, posterunek (Id UT albo kod gry; null – nieznany).</summary>
    public sealed record Obiekt(string Id, string Nazwa, string Post);

    public bool Gra { get; private init; }
    /// <summary>Posterunki: Id (UT) albo kod (gra) i opis na liście.</summary>
    public List<(string Id, string Nazwa)> Posty { get; private init; } = new();
    public List<Obiekt> Semafory { get; private init; } = new();
    public List<Obiekt> Zwrotnice { get; private init; } = new();

    public Obiekt Semafor(string id) => Semafory.FirstOrDefault(x => x.Id == id);
    public Obiekt Zwrotnica(string id) => Zwrotnice.FirstOrDefault(x => x.Id == id);
    /// <summary>Krótka nazwa posterunku (kod) do listy bloków; „?” – nieznany.</summary>
    public string Kod(string id) => id != null && kody.TryGetValue(id, out var k) && k.Length > 0 ? k : "?";
    Dictionary<string, string> kody = new();

    public static ObrBsZrodlo ZUt(UtProject ut) => new()
    {
        Posty = ut.Posts.Select(p => (p.Id, $"{p.Kod} – {p.Nazwa}")).ToList(),
        kody = ut.Posts.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First().Kod),
        Semafory = ut.Devices.Where(d => d.Kind == UtDevice.Semafor && d.Funkcja is not (UtDevice.FOdstepowy or UtDevice.FPowtarzacz))
            .OrderBy(d => d.Name, StringComparer.Ordinal).Select(d => new Obiekt(d.Id, d.Name, Posterunki.Of(ut, d.Track)?.Id)).ToList(),
        Zwrotnice = ut.Turnouts.Where(t => t.Number.Length > 0).OrderBy(t => t.Number, StringComparer.Ordinal)
            .Select(t => new Obiekt(t.Id, t.Number, Posterunki.Of(ut, t.Track)?.Id)).ToList(),
    };

    /// <summary>
    /// Z posterunków gry: <paramref name="posty"/> – (kod, nazwa w grze); <paramref name="postEl"/> – posterunek elementu (obraz, Id elementu →
    /// kod albo null). Semafory i zwrotnice – elementy obrazów z opisem (numerem); ten sam numer na kilku obrazach – z nazwą obrazu.
    /// </summary>
    public static ObrBsZrodlo ZGry(ObrProject p, IReadOnlyList<(string Kod, string Nazwa)> posty, Func<string, string, string> postEl)
    {
        List<Obiekt> El(string typ)
        {
            var l = p.Obrazy.SelectMany(o => o.Elementy.Where(e => e.Typ == typ).Select(e => (O: o, E: e, N: e.Opisy.FirstOrDefault(d => d.Tekst?.Trim().Length > 0)?.Tekst.Trim() ?? "")))
                .Where(x => x.N.Length > 0).ToList();
            var ile = l.GroupBy(x => x.N).ToDictionary(g => g.Key, g => g.Count());
            return l.Select(x => new Obiekt(x.E.Id, ile[x.N] > 1 ? $"{x.N} ({x.O.Nazwa})" : x.N, postEl(x.O.Id, x.E.Id) ?? (posty.Count == 1 ? posty[0].Kod : null)))
                .OrderBy(x => x.Nazwa, StringComparer.Ordinal).ToList();
        }
        return new()
        {
            Gra = true,
            Posty = posty.Select(x => (x.Kod, x.Nazwa.Length > 0 && x.Nazwa != x.Kod ? $"{x.Kod} – {x.Nazwa}" : x.Kod)).ToList(),
            kody = posty.GroupBy(x => x.Kod).ToDictionary(g => g.Key, g => g.Key),
            Semafory = El(ObrSymbole.Semafor), Zwrotnice = El(ObrSymbole.Zwrotnica),
        };
    }
}
