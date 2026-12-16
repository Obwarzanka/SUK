// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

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
/// Między dwiema nastawniami dysponującymi tylko zgody (Ie-20 § 19 ust. 2): para Dz-Oz w każdą stronę – blok „zgoda” A → B i B → A
/// powiązane polem <see cref="Przeciwne"/>; wtedy <see cref="Dysp"/> to nastawnia otrzymująca zgodę (Oz), <see cref="Wyk"/> – dająca (Dz).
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
    /// <summary>
    /// Zgody przeciwne (dwie nastawnie dysponujące, Ie-20 § 19 ust. 2): bloki „zgoda” w drugą stronę między tymi samymi posterunkami.
    /// Czynna zgoda wyklucza danie przeciwnej – nastawnia, która dała zgodę, nie dostanie zgody w drugą stronę do jej zwrotu (i odwrotnie).
    /// Relacja symetryczna – wystarczy wpis w jednym z bloków.
    /// </summary>
    public List<string> Przeciwne = new();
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
    /// Sekcja „blokadaStacyjna”: { "bloki": { id: { rodzaj, label, dysp, wyk, sygnaly[], konce[], zwrotnice["LW:13+"], wymagaZgody[], przeciwne[], zwrot: "samoczynny"|"reczny" } },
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
                    Sygnaly = Lista(v, "sygnaly"), Konce = Lista(v, "konce"), WymagaZgody = Lista(v, "wymagaZgody"), Przeciwne = Lista(v, "przeciwne"),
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

    /// <summary>Zgody przeciwne bloku <paramref name="b"/> – z jego pola i z pól innych bloków (relacja symetryczna).</summary>
    public static IEnumerable<BlokStacyjnyDef> Przeciwne(Station st, BlokStacyjnyDef b) =>
        st.BlokiStacyjne.Values.Where(o => o.Id != b.Id && o.Zgoda && b.Zgoda && (b.Przeciwne.Contains(o.Id) || o.Przeciwne.Contains(b.Id)));

    /// <summary>
    /// Dwie nastawnie dysponujące (Ie-20 § 19 ust. 2): posterunki, między którymi są zgody w obie strony – wtedy blokada stacyjna
    /// to tylko zgody (para Dz-Oz w każdą stronę), bez nakazów.
    /// </summary>
    public static bool DwieDysponujace(Station st, string a, string b) =>
        a != null && b != null && a != b && st.BlokiStacyjne.Values.Any(x => x.Zgoda && x.Wyk == a && x.Dysp == b) && st.BlokiStacyjne.Values.Any(x => x.Zgoda && x.Wyk == b && x.Dysp == a);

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
            foreach (var z in b.Przeciwne)
                if (!st.BlokiStacyjne.TryGetValue(z, out var zb) || !zb.Zgoda || !b.Zgoda) u.Add($"blok {b.Id}: przeciwne – {z} {(b.Zgoda ? "nie jest blokiem zgody" : "dotyczy tylko bloków zgody")}");
                else if (zb.Dysp != b.Wyk || zb.Wyk != b.Dysp) u.Add($"blok {b.Id}: przeciwne {z} – zgoda przeciwna musi iść w drugą stronę ({b.Dysp} → {b.Wyk})");
            if (b.Nakaz && DwieDysponujace(st, b.Dysp, b.Wyk))
                u.Add($"blok {b.Id}: nakaz między dwiema nastawniami dysponującymi {b.Dysp} i {b.Wyk} (zgody w obie strony) – Ie-20 § 19 ust. 2: tylko zgody");
        }
        foreach (var r in st.RamkiBs) foreach (var id in r.Bloki) if (!st.BlokiStacyjne.ContainsKey(id)) u.Add($"ramka ({r.X:0}, {r.Y:0}): nieznany blok {id}");
        return u;
    }
}
