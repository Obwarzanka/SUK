// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json;

namespace Lcs.Jzh;

/// <summary>Rodzaj obiektu gry przypisywanego do zobrazowania.</summary>
public enum RodzajGry { Zwrotnica, Sygnalizator, KoniecSzlaku, Obwod, Inny }

/// <summary>Obiekt gry SimRail: nazwa, posterunek gry, rodzaj.</summary>
public sealed record ObiektListyGry(string Nazwa, string Stacja, RodzajGry Rodzaj);

/// <summary>Na czym opiera się dopasowanie obiektu gry.</summary>
public enum Pewnosc
{
    /// <summary>Tylko numer albo nazwa.</summary>
    Numer,
    /// <summary>Układ torów gry potwierdza.</summary>
    Tory,
    /// <summary>Zgadza się tylko część sąsiednich zwrotnic.</summary>
    Czesciowe,
    /// <summary>Układ torów gry temu przeczy.</summary>
    Sprzeczne,
}

/// <summary>Jedno miejsce przypisania: obiekt pulpitu (kostka) albo odcinek izolowany.</summary>
public sealed class WierszGry
{
    public RodzajGry Rodzaj;
    /// <summary>Kostka obiektu; dla odcinka – pierwsza jego kostka (do pokazania na pulpicie).</summary>
    public Kostka K;
    /// <summary>Nazwa odcinka (tylko <see cref="RodzajGry.Obwod"/>).</summary>
    public string Odcinek;
    public string Obecny, Propozycja, Uwaga;
    public Pewnosc Pewnosc;
    /// <summary>Podpowiedzi do wyboru ręcznego: obiekty gry tego rodzaju jeszcze nieprzypisane.</summary>
    public List<string> Wolne;
}

/// <summary>
/// Przypisania obiektów pulpitu JZH do obiektów gry SimRail. Program tylko podpowiada (po numerach i nazwach),
/// przypisanie zatwierdza projektant. Nazwy w grze: zwrotnica „z_Xx_104”, sygnalizator „Xx_H13”, koniec szlaku „Xx_Akps”,
/// obwód torowy „l1_xx_it104” (tor), „l1_xx_iz104/108” (zwrotnice).
/// </summary>
public static class PrzypisaniaGry
{
    /// <summary>
    /// Rodzaj po nazwie (lista z pliku nie podaje rodzaju, mod podaje – <paramref name="rodzajModa"/>, ale semafory często jako „inny”).
    /// Mod podaje nazwy małymi literami, plik – z dużymi, dlatego wielkość liter nie ma znaczenia.
    /// </summary>
    public static RodzajGry RodzajZNazwy(string n, string rodzajModa = null)
    {
        if (string.IsNullOrEmpty(n) || n.Contains(' ')) return RodzajGry.Inny;   // np. „Automat Xx_K-2”
        if (n.EndsWith("kps", StringComparison.OrdinalIgnoreCase)) return RodzajGry.KoniecSzlaku;
        if (rodzajModa is "blokada" or "przejazd") return RodzajGry.Inny;
        if (rodzajModa == "odcinek") return RodzajGry.Obwod;
        if (rodzajModa == "zwrotnica") return RodzajGry.Zwrotnica;
        int i = n.LastIndexOf('_');
        if (i < 0 || n.EndsWith("off", StringComparison.OrdinalIgnoreCase)) return RodzajGry.Inny;
        var k = n[(i + 1)..].ToLowerInvariant();
        if (k.Length > 2 && k.EndsWith("bl", StringComparison.Ordinal)) return RodzajGry.Inny;   // blokada liniowa
        if (n.StartsWith("z_", StringComparison.OrdinalIgnoreCase)) return RodzajGry.Zwrotnica;
        if (k.StartsWith("it", StringComparison.Ordinal) || k.StartsWith("iz", StringComparison.Ordinal) || k.StartsWith("wk", StringComparison.Ordinal) ||
            (k.Length > 1 && k[0] == 'i' && char.IsDigit(k[1]))) return RodzajGry.Obwod;
        return k.Length > 0 && char.IsLetter(k[0]) ? RodzajGry.Sygnalizator : RodzajGry.Inny;
    }

    /// <summary>Lista z pliku „*.stacje_gry.json” (obiekt gry → posterunek gry).</summary>
    public static List<ObiektListyGry> Wczytaj(string plik)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(plik));
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("stacje", out var st) || st.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("To nie jest lista obiektów gry (*.stacje_gry.json) – brak pola „stacje”.");
        return st.EnumerateObject().Where(o => o.Value.ValueKind == JsonValueKind.String)
            .Select(o => new ObiektListyGry(o.Name, o.Value.GetString() ?? "", RodzajZNazwy(o.Name))).ToList();
    }

    /// <summary>Lista obiektów odebranych z moda SimRailMost.</summary>
    public static List<ObiektListyGry> ZModa(MostGry m) =>
        m.Obiekty().Select(o => new ObiektListyGry(o.Nazwa, o.Stacja, RodzajZNazwy(o.Nazwa, o.Rodzaj))).ToList();

    /// <summary>
    /// Lista z pliku uzupełniona listą z gry: ten sam obiekt raz, z nazwą z pliku (gra nie podaje wielkich liter) i posterunkiem z gry;
    /// końców szlaków („…kps”) mod nie podaje – są tylko w pliku.
    /// </summary>
    public static List<ObiektListyGry> Polacz(IEnumerable<ObiektListyGry> plik, IEnumerable<ObiektListyGry> gra)
    {
        var d = new Dictionary<string, ObiektListyGry>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in plik) d.TryAdd(o.Nazwa, o);
        foreach (var o in gra)
            d[o.Nazwa] = d.TryGetValue(o.Nazwa, out var p) ? p with { Stacja = o.Stacja.Length > 0 ? o.Stacja : p.Stacja, Rodzaj = o.Rodzaj == RodzajGry.Inny ? p.Rodzaj : o.Rodzaj } : o;
        return d.Values.ToList();
    }

    /// <summary>Kod stacji w nazwach gry – najczęstszy w nazwach zwrotnic „z_kod_numer”.</summary>
    static string KodStacji(IEnumerable<ObiektListyGry> lista) =>
        lista.Where(o => o.Rodzaj == RodzajGry.Zwrotnica).Select(o => o.Nazwa.Split('_')).Where(c => c.Length == 3)
            .GroupBy(c => c[1].ToLowerInvariant()).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();

    /// <summary>Posterunek gry, którego nazwa jest w nazwie stacji projektu (najdłuższa); null – nie ma.</summary>
    public static string ProponujPosterunek(JzhProjekt p, IEnumerable<string> posterunki) =>
        posterunki.Where(s => s.Length > 0 && (p.Nazwa ?? "").Contains(s, StringComparison.OrdinalIgnoreCase)).OrderByDescending(s => s.Length).FirstOrDefault();

    static string Koncowka(string n) => n[(n.LastIndexOf('_') + 1)..];

    /// <summary>Semafor wjazdowy toru szlaku: pierwszy semafor od strony szlaku dotyczący jazdy do stacji (przed pierwszą zwrotnicą).</summary>
    public static Kostka SemaforWjazdowy(Uklad u, Kostka szlak)
    {
        var tu = szlak;
        var wyj = szlak.Tyl;
        for (int i = 0; i < 500; i++)
        {
            if (u.Sasiad(tu, wyj) is not { } n) return null;
            if (n.K.Typ == TypKostki.Zwrotnica) return null;
            if (n.K.JestSemaforem && n.K.Tyl == n.Wej) return n.K;
            var w = Uklad.Wyjscia(n.K, n.Wej).ToList();
            if (w.Count != 1) return null;
            (tu, wyj) = (n.K, w[0]);
        }
        return null;
    }

    internal static void Dopisz(WierszGry w, string t) => w.Uwaga = w.Uwaga == null ? t : w.Uwaga + "; " + t;

    /// <summary>Wszystkie miejsca przypisania z propozycjami z listy <paramref name="lista"/> (obiekty wybranego posterunku; może być pusta).
    /// Z układem torów gry <paramref name="tory"/> – propozycje sprawdzone i uzupełnione po torach (<see cref="DopasowanieTorow"/>).</summary>
    public static List<WierszGry> Wiersze(JzhProjekt p, IReadOnlyCollection<ObiektListyGry> lista, ToryGry tory = null)
    {
        var wynik = new List<WierszGry>();
        var u = new Uklad(p);
        var znane = lista.Select(o => o.Nazwa).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wg = lista.Where(o => o.Rodzaj != RodzajGry.Inny).ToLookup(o => (o.Rodzaj, Koncowka(o.Nazwa).ToLowerInvariant()), o => o.Nazwa);

        var kod = KodStacji(lista);
        bool Wlasny(string n)
        {
            var przed = n[..Math.Max(0, n.LastIndexOf('_'))].ToLowerInvariant();
            return kod != null && (przed == kod || przed.EndsWith("_" + kod));
        }

        void Dopasuj(WierszGry w, string koncowka)
        {
            var kand = wg[(w.Rodzaj, koncowka.ToLowerInvariant())].ToList();
            // mod podaje też obiekty sąsiadów (np. semafor B stacji sąsiedniej) – pierwszeństwo mają nazwy z kodem tej stacji
            if (kand.Count > 1 && kand.Count(Wlasny) == 1) kand = kand.Where(Wlasny).ToList();
            if (kand.Count == 1) w.Propozycja = kand[0];
            else if (kand.Count > 1) Dopisz(w, "kilka pasujących: " + string.Join(", ", kand));
            else if (lista.Count > 0 && w.Obecny == null) Dopisz(w, $"w grze nie ma „{koncowka}”");
        }

        foreach (var k in p.Kostki.Where(k => k.Typ is TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak).OrderBy(k => k.Typ).ThenBy(k => k.Nazwa, PorownanieNazw))
        {
            var w = new WierszGry
            {
                K = k, Obecny = k.ObiektGry,
                Rodzaj = k.Typ switch { TypKostki.Zwrotnica => RodzajGry.Zwrotnica, TypKostki.Sygnalizator => RodzajGry.Sygnalizator, _ => RodzajGry.KoniecSzlaku }
            };
            wynik.Add(w);
            if (k.Typ == TypKostki.Szlak)
            {
                var s = SemaforWjazdowy(u, k);
                if (s == null) Dopisz(w, "nie znaleziono semafora wjazdowego tego toru");
                else Dopasuj(w, s.Nazwa + "kps");
            }
            else if (!string.IsNullOrWhiteSpace(k.Nazwa)) Dopasuj(w, k.Nazwa.Trim());
        }

        foreach (var g in p.Kostki.Where(k => k.JestTorem && !string.IsNullOrWhiteSpace(k.Odcinek)).GroupBy(k => k.Odcinek).OrderBy(g => g.Key, PorownanieNazw))
        {
            var zwr = g.Where(k => k.Typ == TypKostki.Zwrotnica).ToList();
            var w = new WierszGry
            {
                Rodzaj = RodzajGry.Obwod, Odcinek = g.Key, K = zwr.FirstOrDefault() ?? g.First(),
                Obecny = p.OdcinkiGry != null && p.OdcinkiGry.TryGetValue(g.Key, out var o) ? o : null
            };
            wynik.Add(w);
            if (zwr.Count > 0)
            {
                // zajętość odcinka ze zwrotnicą podaje sama zwrotnica; wspólny obwód kilku zwrotnic – tylko do wiadomości
                var numery = zwr.Select(k => Cyfry(k.Nazwa)).Where(n => n.Length > 0).ToHashSet();
                var ob = lista.Where(x => x.Rodzaj == RodzajGry.Obwod).Select(x => (x.Nazwa, K: Koncowka(x.Nazwa)))
                    .Where(x => x.K.StartsWith("iz", StringComparison.OrdinalIgnoreCase) && x.K[2..].Split('/').Any(numery.Contains)).Select(x => x.Nazwa).ToList();
                Dopisz(w, "zajętość podaje zwrotnica" + (ob.Count > 0 ? " (obwód w grze: " + string.Join(", ", ob) + ")" : ""));
            }
            else if (char.IsDigit(g.Key[0])) Dopasuj(w, "it" + g.Key);
            else if (w.Obecny == null) Dopisz(w, "nazwa bez numeru toru – przypisz ręcznie");
        }

        if (tory != null && lista.Count > 0)
            new DopasowanieTorow(u, tory, wynik, lista.Where(o => o.Rodzaj == RodzajGry.Zwrotnica).Select(o => o.Nazwa)).Wykonaj();

        var zajete = wynik.SelectMany(w => Nazwy(w.Obecny)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wolne = lista.Where(o => o.Rodzaj != RodzajGry.Inny && !zajete.Contains(o.Nazwa)).GroupBy(o => o.Rodzaj)
            .ToDictionary(g => g.Key, g => g.Select(o => o.Nazwa).OrderBy(Koncowka, PorownanieNazw).ToList());
        foreach (var w in wynik)
        {
            w.Wolne = wolne.GetValueOrDefault(w.Rodzaj) ?? new();
            if (TeSame(w.Propozycja, w.Obecny)) w.Propozycja = null;
            if (w.Obecny == null || lista.Count == 0) continue;
            var brak = Nazwy(w.Obecny).Where(n => !znane.Contains(n) && tory?.Zna(n) != true).ToList();
            if (brak.Count > 0) Dopisz(w, "nie ma na liście gry: " + string.Join(", ", brak));
        }
        return wynik;
    }

    /// <summary>Wpisuje przypisanie (null albo puste – kasuje).</summary>
    public static void Ustaw(JzhProjekt p, WierszGry w, string nazwa)
    {
        nazwa = string.IsNullOrWhiteSpace(nazwa) ? null : nazwa.Trim();
        if (w.Rodzaj == RodzajGry.Obwod) UstawOdcinek(p, w.Odcinek, nazwa);
        else w.K.ObiektGry = nazwa;
    }

    /// <summary>Obwody gry odcinka (kilka – po przecinku); null albo puste – kasuje.</summary>
    public static void UstawOdcinek(JzhProjekt p, string odcinek, string obwody)
    {
        obwody = string.Join(", ", Nazwy(obwody));
        if (obwody.Length == 0) p.OdcinkiGry?.Remove(odcinek);
        else (p.OdcinkiGry ??= new())[odcinek] = obwody;
        if (p.OdcinkiGry is { Count: 0 }) p.OdcinkiGry = null;
    }

    /// <summary>Te same obiekty (kilka – w dowolnej kolejności).</summary>
    internal static bool TeSame(string a, string b) => Nazwy(a).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(Nazwy(b));

    static string[] Nazwy(string v) => (v ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    static string Cyfry(string n) => new((n ?? "").TakeWhile(char.IsDigit).ToArray());

    /// <summary>Kolejność nazw: najpierw numery według wartości (2 przed 10), potem tekst.</summary>
    static readonly IComparer<string> PorownanieNazw = Comparer<string>.Create((a, b) =>
    {
        string ca = Cyfry(a), cb = Cyfry(b);
        if (ca.Length > 0 != cb.Length > 0) return ca.Length > 0 ? -1 : 1;
        if (long.TryParse(ca, out var x) && long.TryParse(cb, out var y) && x != y) return x.CompareTo(y);
        return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
    });
}
