namespace Lcs.Jzh;

/// <summary>
/// Połączenia kostek – „schemat geograficzny” JZH-111: moduły łączy się tak, jak leżą obiekty w terenie,
/// a drogi przebiegów wynikają z tych połączeń. Tu: kostki łączą się, gdy ich punkty na brzegu leżą naprzeciw siebie.
/// </summary>
public sealed class Uklad
{
    public readonly JzhProjekt P;
    readonly Dictionary<(int, int), Kostka> mapa = new();

    public Uklad(JzhProjekt p)
    {
        P = p;
        foreach (var k in p.Kostki) mapa[(k.X, k.Y)] = k;
    }

    public Kostka At(int x, int y) => mapa.TryGetValue((x, y), out var k) ? k : null;

    /// <summary>Wyjścia z kostki po wjeździe punktem <paramref name="wej"/> (bez względu na położenie zwrotnicy).</summary>
    public static IEnumerable<Kier> Wyjscia(Kostka k, Kier wej)
    {
        if (k.Typ == TypKostki.Zwrotnica)
        {
            if (wej == k.Wsp) return new[] { k.Plus, k.Minus };
            if (wej == k.Plus || wej == k.Minus) return new[] { k.Wsp };
            return Array.Empty<Kier>();
        }
        var w = new List<Kier>();
        foreach (var (a, b) in k.ParyK())
        {
            if (a == wej) w.Add(b);
            else if (b == wej) w.Add(a);
        }
        return w;
    }

    /// <summary>Kostka za punktem <paramref name="wyj"/> i jej punkt wejścia; null, gdy tor się tam kończy.</summary>
    public (Kostka K, Kier Wej)? Sasiad(Kostka k, Kier wyj)
    {
        if (k.Typ is TypKostki.Szlak or TypKostki.Koziol && wyj == k.Kierunek) return null;
        var n = At(k.X + wyj.Dx(), k.Y + wyj.Dy());
        var w = wyj.Przeciwny();
        if (n == null || !n.JestTorem || !n.Punkty().Contains(w)) return null;
        if (n.Typ is TypKostki.Szlak or TypKostki.Koziol && w == n.Kierunek) return null;
        return (n, w);
    }

    /// <summary>Kontrola zobrazowania przed uruchomieniem pulpitu. Wiersze „błąd: …” i „uwaga: …”.</summary>
    public List<string> Sprawdz()
    {
        var wynik = new List<string>();
        void B(Kostka k, string t) => wynik.Add($"błąd: [{k.X},{k.Y}] {t}");
        void Uw(Kostka k, string t) => wynik.Add($"uwaga: [{k.X},{k.Y}] {t}");
        var nazwy = new Dictionary<string, Kostka>(StringComparer.OrdinalIgnoreCase);

        foreach (var k in P.Kostki.OrderBy(k => k.Y).ThenBy(k => k.X))
        {
            if (k.X < 0 || k.Y < 0 || k.X >= P.Kolumny || k.Y >= P.Wiersze) Uw(k, "kostka poza obszarem pulpitu");
            switch (k.Typ)
            {
                case TypKostki.Przycisk:
                    if (!Rozkazy.Przyciski.Any(r => r.Kod == k.Rozkaz)) B(k, $"przycisk z nieznanym rozkazem „{k.Rozkaz}”");
                    continue;
                case TypKostki.Lampa:
                    if (!Rozkazy.Lampy.Any(r => r.Kod == k.Rozkaz)) B(k, $"lampka bez znanej funkcji „{k.Rozkaz}”");
                    continue;
                case TypKostki.Licznik:
                    if (!Rozkazy.Liczniki.Any(r => r.Kod == k.Rozkaz)) B(k, $"licznik bez znanej funkcji „{k.Rozkaz}”");
                    continue;
                case TypKostki.Napis:
                    if (string.IsNullOrWhiteSpace(k.Tekst)) Uw(k, "pusty napis");
                    continue;
            }

            if (k.Typ == TypKostki.Zwrotnica)
            {
                if (new[] { k.Wsp, k.Plus, k.Minus }.Distinct().Count() != 3) B(k, "zwrotnica musi mieć trzy różne końce (wspólny, plus, minus)");
            }
            else if (!k.ParyK().Any()) B(k, "kostka bez toru");

            if (k.Typ is TypKostki.Sygnalizator or TypKostki.Szlak or TypKostki.Koziol)
            {
                if (k.ParyK().Count() != 1) B(k, "sygnalizator, szlak i kozioł leżą na jednym torze (jedna para punktów)");
                if (!k.Punkty().Contains(k.Kierunek)) B(k, "kierunek poza torem kostki");
            }
            if (string.IsNullOrWhiteSpace(k.Odcinek)) B(k, "tor bez odcinka izolowanego");

            if (k.MaPrzyciskAdresowy)
            {
                if (string.IsNullOrWhiteSpace(k.Nazwa)) B(k, $"{NazwaTypu(k)} bez nazwy");
                else if (nazwy.TryGetValue(k.Nazwa.Trim(), out var inna)) B(k, $"nazwa „{k.Nazwa}” powtarza się (też [{inna.X},{inna.Y}])");
                else nazwy[k.Nazwa.Trim()] = k;
            }

            foreach (var p in k.Punkty())
            {
                if (k.Typ is TypKostki.Szlak or TypKostki.Koziol && p == k.Kierunek)
                {
                    var n = At(k.X + p.Dx(), k.Y + p.Dy());
                    if (n != null && n.JestTorem && n.Punkty().Contains(p.Przeciwny()))
                        Uw(k, $"za końcem {(k.Typ == TypKostki.Szlak ? "szlaku" : "kozła")} leży dalszy tor – nie będzie połączony");
                    continue;
                }
                if (Sasiad(k, p) == null) B(k, $"wyjście {p.Opis()} bez połączenia – dołóż tor, kozioł albo szlak");
            }
        }

        foreach (var (kod, _) in new[] { (Rozkazy.P, ""), (Rozkazy.M, ""), (Rozkazy.Plus, ""), (Rozkazy.Minus, ""), (Rozkazy.Zw, ""), (Rozkazy.Zcz, "") })
            if (!P.Kostki.Any(k => k.Typ == TypKostki.Przycisk && k.Rozkaz == kod))
                wynik.Add($"uwaga: brak przycisku rozkazu {Rozkazy.Napis(kod)}");
        return wynik;
    }

    static string NazwaTypu(Kostka k) => k.Typ switch
    {
        TypKostki.Zwrotnica => "zwrotnica",
        TypKostki.Sygnalizator => "sygnalizator",
        TypKostki.Szlak => "szlak",
        TypKostki.Koziol => "kozioł z przyciskiem",
        _ => "kostka"
    };
}
