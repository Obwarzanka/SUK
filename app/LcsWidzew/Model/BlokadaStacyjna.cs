using System.Text.Json;

namespace LcsWidzew.Model;

/// <summary>
/// Blok blokady stacyjnej (Ie-104 § 8 pkt 20, zał. pkt 18, polecenia pkt 8; Ie-20 § 19). Para bloków między nastawnią dysponującą
/// (posterunek <see cref="Dysp"/>) a wykonawczą (posterunek <see cref="Wyk"/>):
/// <list type="bullet">
/// <item>„nakaz” – Dn (dysponująca) → On (wykonawcza): sygnał zezwalający w nastawni wykonawczej (przebiegi pociągowe od <see cref="Sygnaly"/>) dopiero po nakazie;</item>
/// <item>„nakazSz” – DnSz → OnSz: sygnał zastępczy na <see cref="Sygnaly"/> dopiero po nakazie na Sz;</item>
/// <item>„zgoda” – Dz (wykonawcza) → Oz (dysponująca): przebieg pociągowy dysponującej od <see cref="Sygnaly"/> dopiero po zgodzie.</item>
/// </list>
/// Bloki projektuje człowiek (station.json, sekcja „blokadaStacyjna”) – program ich nie generuje.
/// </summary>
public class BlokStacyjnyDef
{
    public string Id, Label;
    /// <summary>„nakaz”, „nakazSz” albo „zgoda”.</summary>
    public string Rodzaj = "nakaz";
    /// <summary>Posterunki: nastawnia dysponująca i wykonawcza.</summary>
    public string Dysp, Wyk;
    /// <summary>Sygnalizatory, których przebiegi (sygnał zastępczy przy „nakazSz”) uzależnia blok – w nastawni wykonawczej (nakaz) albo dysponującej (zgoda).</summary>
    public List<string> Sygnaly = new();
    /// <summary>Końce przebiegów (sygnalizator, szlak, znacznik końca); pusta – każdy koniec od <see cref="Sygnaly"/>.</summary>
    public List<string> Konce = new();
    /// <summary>
    /// Warunki dania bloku w nastawni dającej (Ie-20 § 19 ust. 3): zwrotnice w położeniu („LW:13+”, „LW:14-”). Do zwrotu bloku są
    /// zamknięte w tym położeniu – nie przestawi ich polecenie ani przebieg sprzeczny (KOMPUTERY.pdf Tabela 26).
    /// </summary>
    public List<(string Zwr, string Pol)> Zwrotnice = new();
    /// <summary>Ie-104 pkt 20 ust. 3 lit. g: nakaz wymaga dodatkowej zgody (bloki „zgoda” od innej nastawni wykonawczej) – Oz w ramce nakazów.</summary>
    public List<string> WymagaZgody = new();
    /// <summary>Zwrot po wykorzystaniu: true – samoczynnie po zwolnieniu przebiegu (domyślnie), false – poleceniem obsługi (decyzja właściciela 2026-11-29: do ustawienia w bloku).</summary>
    public bool ZwrotSamoczynny = true;

    public bool Nakaz => Rodzaj is "nakaz" or "nakazSz";
    public bool NaSz => Rodzaj == "nakazSz";
    public bool Zgoda => Rodzaj == "zgoda";
    /// <summary>Posterunek dający blok (Dn – dysponująca, Dz – wykonawcza) i otrzymujący (On – wykonawcza, Oz – dysponująca).</summary>
    public string Dajacy => Zgoda ? Wyk : Dysp;
    public string Otrzymujacy => Zgoda ? Dysp : Wyk;
    /// <summary>Posterunek, w którym blok uzależnia przebiegi (sygnalizatory <see cref="Sygnaly"/>).</summary>
    public string Uzalezniony => Otrzymujacy;
    public string RodzajNazwa => Rodzaj switch { "nakazSz" => "nakaz na sygnał zastępczy", "zgoda" => "zgoda", _ => "nakaz" };
}

/// <summary>
/// Ramka bloków na obrazie (Ie-104 § 8 pkt 20 ust. 1 lit. b, h): strzałka szara skierowana grotem w kierunku, dla którego otrzymywana
/// jest zgoda lub wydawany jest nakaz; bloki w jednym albo dwóch wierszach. Współrzędne obrazu pulpitu (lewy górny róg).
/// </summary>
public class RamkaBsDef
{
    public double X, Y;
    /// <summary>Zwrot grotu: −1 – w lewo, +1 – w prawo.</summary>
    public int Kier = 1;
    /// <summary>Wysokość ramki [px] – większa przy blokach grupowych (lit. h); 0 – jeden wiersz albo dwa (lit. e).</summary>
    public double H;
    /// <summary>Strona: posterunek, na którego obrazie stoi ramka (dysponująca, a przy lit. c – także wykonawcza). Pusta – każdy obraz.</summary>
    public string Post;
    /// <summary>Wiersze bloków (zwykle jeden; Ie-104 pkt 20 ust. 3 lit. e – dwa).</summary>
    public List<List<string>> Wiersze = new();
    public IEnumerable<string> Bloki => Wiersze.SelectMany(w => w);
}

public static class BlokadaStacyjnaJson
{
    static string S(JsonElement e, string n, string def = null) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : def;
    static List<string> Lista(JsonElement e, string n) =>
        e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToList() : new();

    /// <summary>
    /// Sekcja „blokadaStacyjna”: { "bloki": { id: { rodzaj, label, dysp, wyk, sygnaly[], konce[], zwrotnice["LW:13+"], wymagaZgody[], zwrot: "samoczynny"|"reczny" } },
    /// "ramki": [ { x, y, kier, h, post, bloki: [id…] albo [[id…],[id…]] } ] }.
    /// </summary>
    public static void Wczytaj(JsonElement r, Station st)
    {
        if (!r.TryGetProperty("blokadaStacyjna", out var bs) || bs.ValueKind != JsonValueKind.Object) return;
        if (bs.TryGetProperty("bloki", out var bl) && bl.ValueKind == JsonValueKind.Object)
            foreach (var p in bl.EnumerateObject())
            {
                var v = p.Value;
                var b = new BlokStacyjnyDef
                {
                    Id = p.Name, Label = S(v, "label", Station.Lbl(p.Name)), Rodzaj = S(v, "rodzaj", "nakaz"), Dysp = S(v, "dysp"), Wyk = S(v, "wyk"),
                    Sygnaly = Lista(v, "sygnaly"), Konce = Lista(v, "konce"), WymagaZgody = Lista(v, "wymagaZgody"),
                    ZwrotSamoczynny = S(v, "zwrot", "samoczynny") != "reczny"
                };
                if (b.Rodzaj is not ("nakaz" or "nakazSz" or "zgoda")) b.Rodzaj = "nakaz";
                foreach (var z in Lista(v, "zwrotnice"))
                    if (z.Length > 1 && z[^1] is '+' or '-') b.Zwrotnice.Add((z[..^1], z[^1..]));
                st.BlokiStacyjne[b.Id] = b;
            }
        st.RamkiBs = Ramki(bs);
    }

    public static List<RamkaBsDef> Ramki(JsonElement bs)
    {
        var res = new List<RamkaBsDef>();
        if (!bs.TryGetProperty("ramki", out var ra) || ra.ValueKind != JsonValueKind.Array) return res;
        foreach (var v in ra.EnumerateArray())
        {
            var f = new RamkaBsDef
            {
                X = v.TryGetProperty("x", out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDouble() : 0,
                Y = v.TryGetProperty("y", out var y) && y.ValueKind == JsonValueKind.Number ? y.GetDouble() : 0,
                Kier = v.TryGetProperty("kier", out var k) && k.ValueKind == JsonValueKind.Number && k.GetInt32() < 0 ? -1 : 1,
                H = v.TryGetProperty("h", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetDouble() : 0,
                Post = S(v, "post")
            };
            if (v.TryGetProperty("bloki", out var b) && b.ValueKind == JsonValueKind.Array)
            {
                var proste = b.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()).ToList();
                if (proste.Count > 0) f.Wiersze.Add(proste);
                foreach (var w in b.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Array))
                    f.Wiersze.Add(w.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()).ToList());
            }
            if (f.Wiersze.Count > 0) res.Add(f);
        }
        return res;
    }

    /// <summary>Kontrola danych (uwagi dla projektanta, nie poprawia pliku).</summary>
    public static List<string> Uwagi(Station st)
    {
        var u = new List<string>();
        foreach (var b in st.BlokiStacyjne.Values)
        {
            if (string.IsNullOrEmpty(b.Dysp) || string.IsNullOrEmpty(b.Wyk)) u.Add($"blok {b.Id}: brak posterunku dysp / wyk");
            else if (b.Dysp == b.Wyk) u.Add($"blok {b.Id}: nastawnia dysponująca i wykonawcza to ten sam posterunek {b.Dysp}");
            foreach (var p in new[] { b.Dysp, b.Wyk }) if (!string.IsNullOrEmpty(p) && !st.Posts.ContainsKey(p)) u.Add($"blok {b.Id}: nieznany posterunek {p}");
            if (b.Sygnaly.Count == 0) u.Add($"blok {b.Id}: brak sygnalizatorów");
            foreach (var s in b.Sygnaly)
                if (!st.Signals.TryGetValue(s, out var sd)) u.Add($"blok {b.Id}: nieznany sygnalizator {s}");
                else if (sd.Post != b.Uzalezniony) u.Add($"blok {b.Id}: sygnalizator {Station.Lbl(s)} należy do {sd.Post}, a {b.RodzajNazwa} uzależnia przebiegi posterunku {b.Uzalezniony}");
            foreach (var (z, _) in b.Zwrotnice) if (!st.Switches.ContainsKey(z)) u.Add($"blok {b.Id}: nieznana zwrotnica {z}");
            foreach (var z in b.WymagaZgody)
                if (!st.BlokiStacyjne.TryGetValue(z, out var zb) || !zb.Zgoda) u.Add($"blok {b.Id}: wymagaZgody – {z} nie jest blokiem zgody");
                else if (!b.Nakaz || zb.Dysp != b.Dysp) u.Add($"blok {b.Id}: wymagaZgody {z} – zgoda dla innej nastawni dysponującej");
        }
        foreach (var r in st.RamkiBs) foreach (var id in r.Bloki) if (!st.BlokiStacyjne.ContainsKey(id)) u.Add($"ramka ({r.X:0}, {r.Y:0}): nieznany blok {id}");
        return u;
    }
}
