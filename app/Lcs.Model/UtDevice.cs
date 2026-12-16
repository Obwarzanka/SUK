// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Urządzenie przytorowe przypięte do toru (Ig-10 zał. 8): położenie = tor + kilometraż <see cref="S"/> [m w terenie od początku toru],
/// <see cref="Dir"/> +1 – działa dla jazdy w stronę rosnącego kilometrażu toru, −1 – przeciwnie; <see cref="Side"/> +1 – stoi po prawej
/// patrząc w kierunku działania, −1 – po lewej. XYZ znaku wynika z toru, więc urządzenie jedzie razem z torem.
/// </summary>
public class UtDevice
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Kind { get; set; } = Semafor;
    /// <summary>Nazwa (opis na planie), np. „A”, „Tm12”, „Wk3” – wpisuje projektant.</summary>
    public string Name { get; set; } = "";
    public string Track { get; set; }
    public double S { get; set; }
    public int Dir { get; set; } = 1;
    public int Side { get; set; } = 1;
    /// <summary>Semafor świetlny: liczba komór (2–5) – z <see cref="Lights"/>, zostaje dla starych plików.</summary>
    public int Heads { get; set; } = 3;
    /// <summary>
    /// Komory sygnalizatora świetlnego od masztu (od dołu) wg BSK ISDR „Oznaczenia urządzeń srk”: C – czerwona, Z – zielona,
    /// P – pomarańczowa, B – biała, N – niebieska. Puste – domyślne dla rodzaju (<see cref="DefaultLights"/>).
    /// </summary>
    public string Lights { get; set; }

    /// <summary>Komory wg BSK: semafor 2 – CZ, 3 – PCZ, 4 – BPCZ, 5 – BPCPZ; tarcza ostrzegawcza PZ; tarcza manewrowa BN.</summary>
    public static string DefaultLights(string kind, int heads) => kind switch
    {
        Semafor => heads switch { <= 2 => "CZ", 3 => "PCZ", 4 => "BPCZ", _ => "BPCPZ" },
        TarczaOstrz => "PZ",
        TarczaMan => "BN",
        _ => "",
    };
    /// <summary>Komory do rysowania (zapisane albo domyślne).</summary>
    public string LightsOrDefault => string.IsNullOrEmpty(Lights) ? DefaultLights(Kind, Heads) : Lights;
    /// <summary>Kolor komory świecącej w stanie zasadniczym (gruba kreska); puste – domyślny: semafor C, tarcza ostrzegawcza P, manewrowa N.</summary>
    public string Lit { get; set; }
    public char LitOrDefault => !string.IsNullOrEmpty(Lit) ? Lit[0] : Kind switch { Semafor => 'C', TarczaOstrz => 'P', TarczaMan => 'N', _ => ' ' };
    /// <summary>Maszt: <c>prosty</c>, <c>wysiegnik</c> (z wysięgnikiem), <c>karzel</c> (karzełkowy, bez masztu); puste – prosty (tarcza manewrowa z <see cref="Dwarf"/> – karzełkowy).</summary>
    public string Mast { get; set; }
    public string MastOrDefault => !string.IsNullOrEmpty(Mast) ? Mast : Dwarf ? MastKarzel : MastProsty;
    /// <summary>Pasy świetlne pod komorami (BSK ss5; od masztu pomarańczowy, potem zielony) – tylko semafor.</summary>
    public bool StripeZ { get; set; }
    public bool StripeP { get; set; }
    /// <summary>Wskaźnik W24 na maszcie (BSK ss4, ss5).</summary>
    public bool W24 { get; set; }
    /// <summary>Wskaźnik W21 z cyfrą (np. „5”, BSK ss6); puste – brak.</summary>
    public string W21 { get; set; }
    /// <summary>W21 świetlny: zapala się z sygnałem zezwalającym i pokazuje prędkość przebiegu (Ie-1); false – tablica odblaskowa z cyfrą <see cref="W21"/>.</summary>
    public bool W21Swietlny { get; set; }
    /// <summary>
    /// W8 / W9 (Ie-1 § W8, W9): prędkość dozwolona [km/h, co 5]. W9 – strona zwrócona w kierunku <see cref="Dir"/> (kąt w dół i liczba) oznacza
    /// początek ograniczenia, druga strona (kąt w górę) – koniec ograniczenia dla jazdy przeciwnej; null – tablica tylko z oznaczeniem końca.
    /// </summary>
    public int? Vw { get; set; }
    /// <summary>W9: na stronie końca litera C – ograniczenie dotyczy czoła pociągu (kończy się, gdy minie je czoło).</summary>
    public bool W9C { get; set; }

    /// <summary>
    /// Wspólna konstrukcja (bramka albo wysięgnik nad kilkoma torami): sygnalizatory z tym samym kluczem wiszą na jednej belce, niezależnie
    /// od odległości. Puste – bramka z sąsiadami w tym samym miejscu (do 8 m), wysięgnik – własny maszt. Łączy projektant („Połącz z…”).
    /// </summary>
    public string Konstrukcja { get; set; }
    /// <summary>Konstrukcja: liczba słupów (1 albo 2; null – bramka 2, wysięgnik 1). Ustawiana na wszystkich członkach konstrukcji.</summary>
    public int? Slupy { get; set; }
    /// <summary>Jedyny słup konstrukcji: +1 – po prawej, −1 – po lewej patrząc w kierunku jazdy; null – po stronie większości sygnalizatorów.</summary>
    public int? SlupStrona { get; set; }
    /// <summary>Tory, nad którymi belka przechodzi dodatkowo (bez sygnalizatora na nich), np. bramka nad dwoma torami z jednym semaforem.</summary>
    public List<string> NadTorami { get; set; }
    /// <summary>
    /// Belka konstrukcji przesunięta wzdłuż toru względem sygnalizatorów [m; + w stronę jazdy pierwszego członka] – rysunek jak w terenie
    /// (konstrukcja stoi obok miejsca sygnalizatorów), km sygnalizatorów bez zmian. Null – belka w miejscu sygnalizatorów. Na wszystkich członkach.
    /// </summary>
    public double? BelkaOff { get; set; }
    /// <summary>
    /// Zasięg belki [m]: wysunięcie końca belki poza wyliczony koniec (skrajny tor, semafor) po lewej / po prawej patrząc w kierunku jazdy
    /// pierwszego członka; ujemne – krótsza. Tam stoi słup. Null – 0. Na wszystkich członkach (rysunek jak w terenie, np. słup za rowem).
    /// </summary>
    public double? BelkaL { get; set; }
    public double? BelkaP { get; set; }
    /// <summary>Kopia (podgląd przesuwania).</summary>
    public UtDevice Copy() => (UtDevice)MemberwiseClone();

    public const string MastProsty = "prosty", MastWysiegnik = "wysiegnik", MastBramka = "bramka", MastKarzel = "karzel";
    /// <summary>Mocowanie sygnalizatora: na maszcie (słup), na wysięgniku, na bramce sygnałowej nad torem, karzełkowy (na podłożu).</summary>
    public static readonly (string Key, string Name)[] Masts = { (MastProsty, "na maszcie (słup)"), (MastWysiegnik, "na wysięgniku"), (MastBramka, "na bramce"), (MastKarzel, "karzełkowy") };
    /// <summary>Kolory komór: litera i nazwa.</summary>
    public static readonly (char Key, string Name)[] Colors = { ('C', "czerwona"), ('Z', "zielona"), ('P', "pomarańczowa"), ('B', "biała"), ('N', "niebieska") };

    /// <summary>
    /// Światło komory: stałe, stałe lub pulsujące (na planie 2 kreski), tylko pulsujące (4 kreski) – uwaga właściciela 2026-10-17;
    /// komora nieczynna (na planie kreskowana, nie świeci – kolor zostaje w zapisie) – uwaga właściciela 2026-10-22 (plan, semafor E7).
    /// </summary>
    public const int Stale = 0, StaleLubPulsujace = 1, TylkoPulsujace = 2, Nieczynna = 3;
    public static readonly (int Key, string Name)[] PulseModes = { (Stale, "stałe"), (StaleLubPulsujace, "stałe lub pulsujące"), (TylkoPulsujace, "tylko pulsujące"), (Nieczynna, "nieczynna") };
    /// <summary>Komory czynne (bez nieczynnych) – do symulatora i zobrazowania.</summary>
    public static List<(char C, int Pulse)> Czynne(string s) => ParseLights(s).Where(x => x.Pulse != Nieczynna).ToList();

    /// <summary>
    /// Komory: litera koloru i rodzaj światła (<see cref="Stale"/>, <see cref="StaleLubPulsujace"/> – „*” po literze,
    /// <see cref="TylkoPulsujace"/> – „**”, <see cref="Nieczynna"/> – „-”), np. „B*PCZ**”, „B-P-CP-Z-”.
    /// </summary>
    public static List<(char C, int Pulse)> ParseLights(string s)
    {
        var res = new List<(char, int)>();
        foreach (var ch in s ?? "")
        {
            if (ch == '*' && res.Count > 0 && res[^1].Item2 != Nieczynna) res[^1] = (res[^1].Item1, Math.Min(TylkoPulsujace, res[^1].Item2 + 1));
            else if (ch == '-' && res.Count > 0) res[^1] = (res[^1].Item1, Nieczynna);
            else if ("CZPBN".Contains(ch)) res.Add((ch, Stale));
        }
        return res;
    }
    public static string FormatLights(IEnumerable<(char C, int Pulse)> l) => string.Concat(l.Select(x => x.C + (x.Pulse == Nieczynna ? "-" : new string('*', Math.Clamp(x.Pulse, 0, 2)))));
    public static bool ValidLights(string s) => !string.IsNullOrEmpty(s) && s.All(c => "CZPBN*-".Contains(c)) && ParseLights(s).Count is >= 1 and <= 7;

    /// <summary>Układy gotowe (BSK ss3–ss9): nazwa, komory, świeci zasadniczo, maszt, W24, pasy świetlne (pomarańczowy i zielony).</summary>
    public static readonly (string Name, string Lights, char Lit, string Mast, bool W24, bool Stripes)[] Presets =
    {
        ("semafor 2-komorowy (C Z)", "CZ", 'C', MastProsty, false, false),
        ("semafor 3-komorowy bez manewrowej (P C Z)", "P*CZ", 'C', MastProsty, false, false),
        ("semafor 4-komorowy z manewrową (B P C Z)", "B*PCZ*", 'C', MastProsty, false, false),
        ("semafor 4-komorowy na wysięgniku, W24", "B*PCZ*", 'C', MastWysiegnik, true, false),
        ("semafor 5-komorowy (B P C P Z)", "B*PCP*Z*", 'C', MastProsty, false, false),
        ("semafor 5-komorowy z pasami i W24 (BSK ss5)", "B*PCP*Z*", 'C', MastProsty, true, true),
        ("tarcza ostrzegawcza (P Z)", "P*Z", 'P', MastProsty, false, false),
        ("tarcza manewrowa karzełkowa (B N)", "B*N", 'N', MastKarzel, false, false),
        ("tarcza manewrowa wysoka (B N)", "B*N", 'N', MastProsty, false, false),
    };
    /// <summary>Tarcza manewrowa karzełkowa (bez masztu).</summary>
    public bool Dwarf { get; set; }

    /// <summary>
    /// Funkcja semafora (decyzja właściciela 2026-10-17, PLAN_EDYTOR_UT.md § 7 pkt 4): wjazdowy, wyjazdowy, drogowskazowy, odstępowy,
    /// powtarzacz, PK; puste – nie określona („Sprawdź” przypomina). Od niej zależy symbol na pulpicie i rola w zależnościach.
    /// </summary>
    public string Funkcja { get; set; }

    public const string FWjazdowy = "wjazdowy", FWyjazdowy = "wyjazdowy", FDrogowskazowy = "drogowskazowy", FOdstepowy = "odstepowy",
        FPowtarzacz = "sp", FPk = "pk";
    public static readonly (string Key, string Name)[] Funkcje =
    {
        (FWjazdowy, "wjazdowy"), (FWyjazdowy, "wyjazdowy"), (FDrogowskazowy, "drogowskazowy"), (FOdstepowy, "odstępowy"),
        (FPowtarzacz, "powtarzacz (Sp)"), (FPk, "PK – punkt końcowy przebiegu"),
    };
    public static string FunkcjaName(string f) => Funkcje.FirstOrDefault(x => x.Key == f).Name ?? "";

    /// <summary>
    /// Tarcza ostrzegawcza albo powtarzacz (Sp): id semafora powtarzanego albo id szlaku (<see cref="UtLine"/>, informacja z sąsiedniej
    /// stacji); puste – nie wskazano („Sprawdź” przypomina). Wskazuje projektant, program może tylko zaproponować
    /// (<see cref="Urzadzenia.Propozycja"/>). W symulatorze – <c>repeats</c>.
    /// </summary>
    public string Powtarza { get; set; }
    /// <summary>Urządzenie powtarza sygnał innego semafora: tarcza ostrzegawcza albo semafor – powtarzacz.</summary>
    public bool Powtarzajacy => Kind == TarczaOstrz || (Kind == Semafor && Funkcja == FPowtarzacz);

    public const string Semafor = "semafor", TarczaOstrz = "to", TarczaMan = "tm", Koziol = "koziol", Wykolejnica = "wk",
        LicznikOsi = "lo", Zlacze = "zlacze", Ukres = "ukres", W4 = "w4", W5 = "w5", W8 = "w8", W9 = "w9";

    /// <summary>Rodzaje: klucz, nazwa w programie, miejsce w Ig-10, czy ma kierunek działania, przedrostek nazwy.</summary>
    public static readonly (string Key, string Name, string Ig10, bool Directed, string Prefix)[] Kinds =
    {
        (Semafor, "Semafor świetlny", "zał. 8, s. 27", true, ""),
        (TarczaOstrz, "Tarcza ostrzegawcza", "zał. 8, s. 27", true, "To"),
        (TarczaMan, "Tarcza manewrowa", "zał. 8, s. 29", true, "Tm"),
        (Wykolejnica, "Wykolejnica", "zał. 8, s. 52", true, "Wk"),
        (Koziol, "Kozioł oporowy", "zał. 8, s. 25", true, ""),
        (LicznikOsi, "Licznik osi", "zał. 8, s. 51", false, "lo"),
        (Zlacze, "Złącze izolowane", "zał. 8, s. 50", false, ""),
        (Ukres, "Ukres (W17)", "zał. 8, s. 24", false, ""),
        (W4, "Wskaźnik W4", "zał. 8, s. 33", true, ""),
        (W5, "Wskaźnik W5", "zał. 8, s. 30", true, ""),
        (W8, "Wskaźnik W8 (ograniczenie prędkości)", "zał. 8, s. 34 – słupek; obraz wg Ie-1", true, ""),
        (W9, "Wskaźnik W9 (odcinek ograniczonej prędkości)", "zał. 8, s. 34 – słupek; obraz wg Ie-1", true, ""),
    };

    public static (string Key, string Name, string Ig10, bool Directed, string Prefix) KindInfo(string k) => Kinds.FirstOrDefault(x => x.Key == k);
    public bool Directed => KindInfo(Kind).Directed;
}

/// <summary>Urządzenia: położenie na torze, kolejne nazwy, sprawdzanie.</summary>
public static class Urzadzenia
{
    /// <summary>Punkt na osi toru i kierunek działania [rad] (null – brak toru).</summary>
    public static (XY P, double Az, double K)? Pos(UtProject p, UtDevice d)
    {
        var t = p.Tracks.FirstOrDefault(x => x.Id == d.Track); if (t == null) return null;
        var r = Trasa.Compute(t); if (r.Elements.Count == 0) return null;
        var (pt, az) = r.At(Math.Clamp(d.S, 0, r.Length));
        return (pt, d.Dir < 0 ? az + Math.PI : az, r.K);
    }

    /// <summary>Nazwa zajęta przez inne urządzenie tego samego posterunku (nazwy powtarzają się między posterunkami, np. „A” na każdej stacji).</summary>
    public static bool NameTaken(UtProject p, string name, string track, string exceptId = null)
    {
        if (string.IsNullOrEmpty(name)) return false;
        var g = Posterunki.Grupa(p, track);
        return p.Devices.Any(x => x.Id != exceptId && x.Name == name && Posterunki.Grupa(p, x.Track) == g);
    }

    /// <summary>Podpowiedź nazwy: semafory – kolejna wolna litera, inne – przedrostek + kolejny numer; złącze, kozioł, ukres – bez nazwy.
    /// Wolna w posterunku toru <paramref name="track"/> (null – w całym obszarze).</summary>
    public static string NextName(UtProject p, string kind, string track = null)
    {
        var g = track != null ? Posterunki.Grupa(p, track) : null;
        var used = p.Devices.Where(x => g == null || Posterunki.Grupa(p, x.Track) == g).Select(x => x.Name).ToHashSet();
        if (kind == UtDevice.Semafor)
        {
            foreach (var c in "ABCDEFGHJKLMNPRSTUWYZ") if (!used.Contains(c.ToString())) return c.ToString();
            return "";
        }
        var pre = UtDevice.KindInfo(kind).Prefix; if (string.IsNullOrEmpty(pre)) return "";
        for (int i = 1; ; i++) if (!used.Contains(pre + i)) return pre + i;
    }

    /// <summary>Sygnalizator, który może wisieć na wspólnej konstrukcji (semafor, tarcza ostrzegawcza, tarcza manewrowa).</summary>
    public static bool Sygnalizator(UtDevice d) => d.Kind is UtDevice.Semafor or UtDevice.TarczaOstrz or UtDevice.TarczaMan;

    /// <summary>
    /// Konstrukcje wsporcze: bramki (każda, także z jednym semaforem) i wysięgniki wspólne (połączone, co najmniej 2 sygnalizatory).
    /// Najpierw połączone przez projektanta (<see cref="UtDevice.Konstrukcja"/>), potem bramki bez klucza w tym samym miejscu (do 8 m
    /// wzdłuż toru, do 40 m w poprzek, ten sam kierunek). Rodzaj – mocowanie pierwszego członka.
    /// </summary>
    public static List<(string Mast, List<UtDevice> M)> Konstrukcje(UtProject p)
    {
        var res = new List<(string, List<UtDevice>)>();
        var g = p.Devices.Where(d => Sygnalizator(d) && d.MastOrDefault is UtDevice.MastBramka or UtDevice.MastWysiegnik)
            .Select(d => (D: d, Pos: Pos(p, d))).Where(x => x.Pos != null).ToList();
        foreach (var grp in g.Where(x => !string.IsNullOrEmpty(x.D.Konstrukcja)).GroupBy(x => x.D.Konstrukcja))
        {
            var m = grp.Select(x => x.D).ToList(); var mast = m[0].MastOrDefault;
            if (mast == UtDevice.MastBramka || m.Count >= 2) res.Add((mast, m));
        }
        var free = g.Where(x => string.IsNullOrEmpty(x.D.Konstrukcja) && x.D.MastOrDefault == UtDevice.MastBramka).ToList();
        var used = new HashSet<string>();
        foreach (var a in free)
        {
            if (used.Contains(a.D.Id)) continue;
            var grp = new List<UtDevice> { a.D }; used.Add(a.D.Id);
            var (pa, aza, ka) = a.Pos.Value; var da = Element.Dir(aza);
            foreach (var b in free)
            {
                if (used.Contains(b.D.Id)) continue;
                var (pb, azb, _) = b.Pos.Value; var db = Element.Dir(azb);
                var w = pb - pa; double along = Math.Abs(w.X * da.X + w.Y * da.Y) / ka, across = Math.Abs(w.X * da.Y - w.Y * da.X) / ka;
                if (da.X * db.X + da.Y * db.Y > 0.98 && along < 8 && across < 40) { grp.Add(b.D); used.Add(b.D.Id); }
            }
            res.Add((UtDevice.MastBramka, grp));
        }
        return res;
    }

    /// <summary>Konstrukcja, na której wisi sygnalizator (null – własny maszt).</summary>
    public static (string Mast, List<UtDevice> M)? KonstrukcjaOf(UtProject p, string id)
    {
        foreach (var k in Konstrukcje(p)) if (k.M.Any(x => x.Id == id)) return k;
        return null;
    }

    /// <summary>
    /// Sygnalizatory, z którymi można połączyć <paramref name="d"/> we wspólną konstrukcję: ten sam kierunek, do 60 m wzdłuż i w poprzek,
    /// jeszcze nie na tej samej konstrukcji; najbliższe pierwsze.
    /// </summary>
    public static List<UtDevice> DoPolaczenia(UtProject p, UtDevice d)
    {
        if (Pos(p, d) is not var (pa, aza, ka)) return new();
        var da = Element.Dir(aza);
        var mine = KonstrukcjaOf(p, d.Id)?.M.Select(x => x.Id).ToHashSet() ?? new HashSet<string> { d.Id };
        return p.Devices.Where(x => Sygnalizator(x) && !mine.Contains(x.Id))
            .Select(x => (D: x, Pos: Pos(p, x))).Where(x => x.Pos != null)
            .Select(x =>
            {
                var (pb, azb, _) = x.Pos.Value; var db = Element.Dir(azb); var w = pb - pa;
                return (x.D, Dot: da.X * db.X + da.Y * db.Y, Along: Math.Abs(w.X * da.X + w.Y * da.Y) / ka, Across: Math.Abs(w.X * da.Y - w.Y * da.X) / ka);
            })
            .Where(x => x.Dot > 0.9 && x.Along < 60 && x.Across < 60).OrderBy(x => x.Along + x.Across).Select(x => x.D).ToList();
    }

    /// <summary>
    /// Połączenie we wspólną konstrukcję: <paramref name="other"/> (z całą swoją konstrukcją) przechodzi na konstrukcję <paramref name="d"/>
    /// – ten sam klucz i mocowanie (bramka albo wysięgnik; z masztu – bramka), a dołączane sygnalizatory przesuwają się na swoich torach
    /// w miejsce konstrukcji (najbliższy punkt toru) – wszystkie stoją w jednym miejscu. Zwraca liczbę dołączonych.
    /// </summary>
    public static int Polacz(UtProject p, UtDevice d, UtDevice other)
    {
        var a = KonstrukcjaOf(p, d.Id)?.M ?? new List<UtDevice> { d };
        var b = KonstrukcjaOf(p, other.Id)?.M ?? new List<UtDevice> { other };
        var mast = d.MastOrDefault is UtDevice.MastBramka or UtDevice.MastWysiegnik ? d.MastOrDefault : UtDevice.MastBramka;
        var key = a.Select(x => x.Konstrukcja).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? Guid.NewGuid().ToString("N")[..8];
        if (Pos(p, d) is not var (pa, _, _)) return 0;
        var (slupy, strona, tory) = Ustawienia(mast, a);
        bool set = a.Any(x => x.Slupy != null || x.SlupStrona != null || x.NadTorami != null || x.BelkaOff != null || x.BelkaL != null || x.BelkaP != null);
        double? off = a.Select(x => x.BelkaOff).FirstOrDefault(x => x != null);
        var (bl, bp) = BelkaZasieg(a);
        foreach (var x in a) { x.Konstrukcja = key; x.Mast = mast; x.Dwarf = false; }
        foreach (var x in b.Where(x => !a.Contains(x)))
        {
            x.Konstrukcja = key; x.Mast = mast; x.Dwarf = false;
            // ustawienia konstrukcji (słupy, belka nad torami) – z konstrukcji, do której dołącza
            if (set) { x.Slupy = slupy; x.SlupStrona = strona == 0 ? null : strona; x.NadTorami = tory.Count > 0 ? tory.ToList() : null; x.BelkaOff = off; x.BelkaL = bl == 0 ? null : bl; x.BelkaP = bp == 0 ? null : bp; }
            else { x.Slupy = null; x.SlupStrona = null; x.NadTorami = null; x.BelkaOff = null; x.BelkaL = null; x.BelkaP = null; }
            if (p.Tracks.FirstOrDefault(t => t.Id == x.Track) is UtTrack t && Trasa.Compute(t) is var r && r.Elements.Count > 0)
                x.S = Math.Round(Math.Clamp(r.Nearest(pa, 0.1).S, 0, r.Length), 2);
        }
        return b.Count(x => !a.Contains(x));
    }

    /// <summary>
    /// Ustawienia konstrukcji z jej członków: liczba słupów (bramka 2, wysięgnik 1, chyba że ustawiono), strona jedynego słupu
    /// (0 – po stronie większości sygnalizatorów), tory, nad którymi belka przechodzi dodatkowo.
    /// </summary>
    public static (int Slupy, int Strona, List<string> NadTorami) Ustawienia(string mast, List<UtDevice> m)
    {
        int slupy = m.Select(x => x.Slupy).FirstOrDefault(x => x is 1 or 2) ?? (mast == UtDevice.MastBramka ? 2 : 1);
        int strona = m.Select(x => x.SlupStrona).FirstOrDefault(x => x is 1 or -1) ?? 0;
        var tory = m.SelectMany(x => x.NadTorami ?? new()).Distinct().Where(t => m.All(x => x.Track != t)).ToList();
        return (slupy, strona, tory);
    }

    /// <summary>Przesunięcie belki względem sygnalizatorów [m] (<see cref="UtDevice.BelkaOff"/>, 0 – w miejscu sygnalizatorów).</summary>
    public static double BelkaOff(List<UtDevice> m) => m.Select(x => x.BelkaOff).FirstOrDefault(x => x != null) ?? 0;
    /// <summary>Zasięg belki poza wyliczone końce [m] po lewej i po prawej (<see cref="UtDevice.BelkaL"/>, <see cref="UtDevice.BelkaP"/>).</summary>
    public static (double L, double P) BelkaZasieg(List<UtDevice> m) =>
        (m.Select(x => x.BelkaL).FirstOrDefault(x => x != null) ?? 0, m.Select(x => x.BelkaP).FirstOrDefault(x => x != null) ?? 0);

    /// <summary>Największa odległość toru od konstrukcji [m], nad którym może przechodzić belka (dalszy – pomijany na rysunku, uwaga).</summary>
    public const double NadToremZasieg = 25;
    /// <summary>Tory w pobliżu konstrukcji (do 25 m w poprzek), nad którymi może przechodzić belka – bez torów jej sygnalizatorów; najbliższe pierwsze.</summary>
    public static List<(UtTrack T, double Dist)> ToryPrzyKonstrukcji(UtProject p, List<UtDevice> m)
    {
        if (m.Count == 0 || Pos(p, m[0]) is not var (pa, _, ka)) return new();
        return p.Tracks.Where(t => m.All(x => x.Track != t.Id)).Select(t => (T: t, R: Trasa.Compute(t))).Where(x => x.R.Elements.Count > 0)
            .Select(x => (x.T, Dist: x.R.Nearest(pa, 0.25).Dist / ka)).Where(x => x.Dist < NadToremZasieg).OrderBy(x => x.Dist).ToList();
    }

    /// <summary>
    /// Wspólna konstrukcja w jednym przekroju: pozostałe sygnalizatory konstrukcji <paramref name="d"/> przesuwają się na swoich torach do
    /// punktu najbliższego <paramref name="d"/> (prostopadle do toru) – belka bramki idzie w poprzek torów jak na planie, nie ukośnie.
    /// Zwraca liczbę przesuniętych.
    /// </summary>
    public static int Wyrownaj(UtProject p, UtDevice d)
    {
        if (KonstrukcjaOf(p, d.Id) is not var (_, m) || m.Count < 2 || Pos(p, d) is not var (pa, _, _)) return 0;
        int n = 0;
        foreach (var x in m.Where(x => x.Id != d.Id))
        {
            if (p.Tracks.FirstOrDefault(t => t.Id == x.Track) is not UtTrack t || Trasa.Compute(t) is not { Elements.Count: > 0 } r) continue;
            double s = Math.Round(Math.Clamp(Naprawa.Near(r, pa, x.S, 200), 0, r.Length), 2);
            if (Math.Abs(s - x.S) > 0.005) { x.S = s; n++; }
        }
        return n;
    }

    /// <summary>Największe odsunięcie członków konstrukcji od przekroju <paramref name="d"/> wzdłuż toru [m] (0 – w jednym przekroju).</summary>
    public static double Przekrzywienie(UtProject p, UtDevice d)
    {
        if (KonstrukcjaOf(p, d.Id) is not var (_, m) || m.Count < 2 || Pos(p, d) is not var (pa, aza, ka)) return 0;
        var da = Element.Dir(aza);
        return m.Where(x => x.Id != d.Id).Select(x => Pos(p, x) is var (pb, _, _) ? Math.Abs((pb - pa).X * da.X + (pb - pa).Y * da.Y) / ka : 0).DefaultIfEmpty(0).Max();
    }

    /// <summary>Odłączenie od wspólnej konstrukcji: własny klucz – sam na bramce (albo na własnym wysięgniku), nawet tuż obok innych.</summary>
    public static void Odlacz(UtDevice d) => d.Konstrukcja = Guid.NewGuid().ToString("N")[..8];

    /// <summary>Uwagi: poza torem, nazwa powtórzona, kozioł nie na końcu toru.</summary>
    public static List<string> Check(UtProject p, UtDevice d)
    {
        var res = new List<string>();
        var t = p.Tracks.FirstOrDefault(x => x.Id == d.Track);
        if (t == null) { res.Add("brak toru"); return res; }
        var r = Trasa.Compute(t);
        if (d.S < -0.01 || d.S > r.Length + 0.01) res.Add("poza torem");
        if (d.Name.Length > 0 && NameTaken(p, d.Name, d.Track, d.Id)) res.Add($"nazwa „{d.Name}” powtórzona");
        if (d.Kind == UtDevice.Semafor && string.IsNullOrEmpty(d.Funkcja)) res.Add("funkcja semafora nie określona (wjazdowy, wyjazdowy…)");
        if (d.Kind == UtDevice.Koziol && Math.Min(d.S, r.Length - d.S) > 1) res.Add("kozioł nie stoi na końcu toru");
        if (Sygnalizator(d) && !string.IsNullOrEmpty(d.Konstrukcja) && (d.MastOrDefault is UtDevice.MastBramka or UtDevice.MastWysiegnik) && Pos(p, d) is var (pa, aza, ka))
        {
            var da = Element.Dir(aza);
            var far = p.Devices.Where(x => x.Id != d.Id && x.Konstrukcja == d.Konstrukcja && Sygnalizator(x) && (x.MastOrDefault is UtDevice.MastBramka or UtDevice.MastWysiegnik))
                .Where(x => Pos(p, x) is var (pb, _, _) && Math.Abs((pb - pa).X * da.X + (pb - pa).Y * da.Y) / ka > 8).Select(x => x.Name).ToList();
            if (far.Count > 0) res.Add($"na wspólnej konstrukcji z {string.Join(", ", far)}, ale ponad 8 m od nich wzdłuż toru – „Ustaw bramkę w przekroju” w panelu albo odłącz");
        }
        if (Sygnalizator(d) && d.NadTorami?.Count > 0 && Pos(p, d) is var (pd, _, kd))
            foreach (var tid in d.NadTorami)
                if (p.Tracks.FirstOrDefault(x => x.Id == tid) is UtTrack nt && Trasa.Compute(nt) is var rn && rn.Elements.Count > 0 && rn.Nearest(pd, 0.25).Dist / kd >= NadToremZasieg)
                    res.Add($"belka „także nad torem {(nt.Number.Length > 0 ? nt.Number : "(bez numeru)")}”, a ten tor nie przechodzi pod konstrukcją – odznacz go w panelu");
        if (d.Powtarzajacy)
        {
            if (string.IsNullOrEmpty(d.Powtarza)) res.Add("nie wskazano semafora powtarzanego (pole „Powtarza”, przycisk „Zaproponuj”)");
            else if (p.Devices.FirstOrDefault(x => x.Id == d.Powtarza) is UtDevice m)
            {
                if (m.Kind != UtDevice.Semafor || m.Powtarzajacy || m.Funkcja == UtDevice.FPk) res.Add($"powtarza {UtDevice.KindInfo(m.Kind).Name.ToLower()} {m.Name} – to nie jest semafor z sygnałem do powtórzenia");
            }
            else if (!p.Lines.Any(x => x.Id == d.Powtarza)) res.Add("semafor powtarzany (albo szlak) usunięty – wskaż na nowo");
        }
        return res;
    }

    /// <summary>Opis tego, co powtarza urządzenie (do paneli i list): „semafor A (MJ)”, „szlak 1A”; null – nic albo usunięte.</summary>
    public static string PowtarzaOpis(UtProject p, string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (p.Devices.FirstOrDefault(x => x.Id == id) is UtDevice m)
            return $"semafor {m.Name}" + (Posterunki.Of(p, m.Track) is UtPost post && post.Kod.Length > 0 ? $" ({post.Kod})" : "");
        return p.Lines.FirstOrDefault(x => x.Id == id) is UtLine l ? $"szlak {l.Numer}" : null;
    }

    /// <summary>
    /// Propozycja semafora powtarzanego (tylko podpowiedź – zatwierdza projektant): pierwszy semafor przed urządzeniem w kierunku jego
    /// działania, zwrócony w tę samą stronę (bez powtarzaczy i PK), do <paramref name="maxLen"/> m. Po torze zasadniczym (przez rozjazdy
    /// na wprost), dalej przez styki końców torów. Null – brak w zasięgu.
    /// </summary>
    public static UtDevice Propozycja(UtProject p, UtDevice d, double maxLen = 3000, Dictionary<string, TrasaResult> r = null, List<Styk> styki = null)
    {
        r ??= Topologia.Routes(p); styki ??= Topologia.Styki(p, r);
        if (!r.ContainsKey(d.Track)) return null;
        string track = d.Track; double s = d.S; int dir = d.Dir >= 0 ? 1 : -1; double done = 0;
        var seen = new HashSet<string>();
        for (int k = 0; k < 200 && done < maxLen; k++)
        {
            var len = r[track].Length;
            var cand = p.Devices.Where(x => x.Id != d.Id && x.Track == track && x.Kind == UtDevice.Semafor && !x.Powtarzajacy && x.Funkcja != UtDevice.FPk
                    && x.Dir == dir && (dir > 0 ? x.S > s + 1e-6 : x.S < s - 1e-6))
                .OrderBy(x => Math.Abs(x.S - s)).FirstOrDefault();
            if (cand != null) return done + Math.Abs(cand.S - s) <= maxLen ? cand : null;
            double se = dir > 0 ? len : 0;
            done += Math.Abs(se - s);
            if (!seen.Add(track + (dir > 0 ? "+" : "-"))) return null;
            bool atStart = dir < 0;
            var rt = r[track]; var az = rt.At(se).Az + (dir < 0 ? Math.PI : 0);
            // dalej: tor dochodzący końcem do tego końca albo tor, w który ten koniec wchodzi (np. koniec odgałęzienia na torze zasadniczym)
            var dalej = styki.Where(x => x.Other == track && x.OtherEnd && Math.Abs(x.OtherS - se) < 0.06).Select(x => (T: x.Track, S: x.AtStart ? 0.0 : r[x.Track].Length, D: x.AtStart ? 1 : -1))
                .Concat(styki.Where(x => x.Track == track && x.AtStart == atStart).Select(x =>
                {
                    var oaz = r[x.Other].At(x.OtherS).Az;
                    return (T: x.Other, S: x.OtherS, D: Math.Cos(oaz - az) >= 0 ? 1 : -1);
                }))
                .Where(x => x.T != track && r.ContainsKey(x.T)).ToList();
            if (dalej.Count == 0) return null;
            (track, s, dir) = dalej[0];
        }
        return null;
    }
}
