// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

/// <summary>Jeden wariant (droga) przebiegu pociągowego w tablicy przebiegów.</summary>
public sealed class WariantPrzebiegu
{
    public Kostka Pocz, Koniec;
    public List<Krok> Droga;
    /// <summary>Położenia zwrotnic drogi w kolejności jazdy, np. „1+”, „3-”.</summary>
    public List<string> Polozenia;
    /// <summary>Semafory po drodze (przebieg złożony).</summary>
    public List<string> Przez;
    public int Nr, Ile;
    /// <summary>Wariant, który komputer wybierze, gdy żadna zwrotnica nie wymusza innego.</summary>
    public bool Zasadniczy;
    /// <summary>Wybór wynika z wpisu projektanta, nie z ustawień zwrotnic.</summary>
    public bool ZWpisu;
}

public sealed partial class Zaleznosci
{
    const int MaksWariantow = 64; // jak w Szukaj

    /// <summary>Położenia zwrotnic na drodze, zapis jak w <see cref="WariantZasadniczy.Zwrotnice"/>.</summary>
    public List<string> PolozeniaDrogi(IEnumerable<Krok> d) =>
        Wymagania(d.ToList()).Select(w => $"{w.Z.Nazwa?.Trim()}{(w.P == Pol.Plus ? "+" : "-")}").Distinct().ToList();

    static bool SemaforNaDrodze(Krok k) => k.K.JestSemaforem && k.Wyj == k.K.Kierunek;

    /// <summary>
    /// Niezgodność drogi z wariantami zaznaczonymi w tablicy: najpierw wpis całego przebiegu, potem liczba odcinków przebiegu
    /// złożonego (od semafora do semafora) prowadzonych inaczej, niż zaznaczono.
    /// </summary>
    (int Calosc, int Odcinki) OdstepstwaOdTablicy(Kostka a, List<Krok> d)
    {
        if (P.WariantyZasadnicze == null || d.Count == 0) return (0, 0);
        bool Inaczej(string od, string koniec, IEnumerable<Krok> cz) => P.WariantDla(od, koniec) is { } w && !w.Pasuje(PolozeniaDrogi(cz));
        int calosc = Inaczej(a.Nazwa, d[^1].K.Nazwa, d) ? 1 : 0, odcinki = 0, pocz = 0;
        var od = a;
        for (int i = 0; i < d.Count; i++)
        {
            if (i < d.Count - 1 && !SemaforNaDrodze(d[i])) continue;
            if (Inaczej(od.Nazwa, d[i].K.Nazwa, d.Skip(pocz).Take(i - pocz + 1))) odcinki++;
            (od, pocz) = (d[i].K, i + 1);
        }
        return (calosc, odcinki);
    }

    /// <summary>
    /// Tablica przebiegów pociągowych: od każdego semafora do każdego semafora i szlaku, wszystkie drogi z układu torów.
    /// <paramref name="zlozone"/> – także przebiegi przez pośrednie semafory.
    /// </summary>
    public List<WariantPrzebiegu> PrzebiegiPociagowe(bool zlozone)
    {
        var wyn = new List<WariantPrzebiegu>();
        foreach (var a in P.Kostki.Where(k => k.JestSemaforem && !string.IsNullOrWhiteSpace(k.Nazwa)).OrderBy(k => k.Nazwa, StringComparer.CurrentCultureIgnoreCase))
            foreach (var g in DrogiOd(a, zlozone).OrderBy(g => g.Key.Nazwa, StringComparer.CurrentCultureIgnoreCase))
            {
                var zas = WybierzDroge(a, false, g.Value);
                bool wpis = P.WariantDla(a.Nazwa, g.Key.Nazwa) is { } w && zas != null && w.Pasuje(PolozeniaDrogi(zas));
                int nr = 0;
                foreach (var d in g.Value)
                    wyn.Add(new()
                    {
                        Pocz = a, Koniec = g.Key, Droga = d, Polozenia = PolozeniaDrogi(d), Nr = ++nr, Ile = g.Value.Count,
                        Przez = d.SkipLast(1).Where(SemaforNaDrodze).Select(k => k.K.Nazwa).ToList(),
                        Zasadniczy = d == zas, ZWpisu = wpis && d == zas,
                    });
            }
        return wyn;
    }

    Dictionary<Kostka, List<List<Krok>>> DrogiOd(Kostka a, bool zlozone)
    {
        var wyn = new Dictionary<Kostka, List<List<Krok>>>();
        var sciezka = new List<Krok>();
        var odw = new HashSet<Kostka> { a };

        void Dfs(Kostka k, Kier wej)
        {
            if (sciezka.Count > 500 || !odw.Add(k)) return;
            foreach (var wyj in Uklad.Wyjscia(k, wej))
            {
                var kr = new Krok(k, wej, wyj);
                bool zgodny = wyj == k.Kierunek;
                bool koniec = zgodny && (k.Typ == TypKostki.Szlak || SemaforNaDrodze(kr));
                sciezka.Add(kr);
                if (koniec && !string.IsNullOrWhiteSpace(k.Nazwa))
                {
                    if (!wyn.TryGetValue(k, out var l)) wyn[k] = l = new();
                    if (l.Count < MaksWariantow) l.Add(new(sciezka));
                }
                bool dalej = koniec ? zlozone && k.Typ != TypKostki.Szlak : !(zgodny && k.Typ == TypKostki.Koziol);
                if (dalej && U.Sasiad(k, wyj) is { } n) Dfs(n.K, n.Wej);
                sciezka.RemoveAt(sciezka.Count - 1);
            }
            odw.Remove(k);
        }

        if (U.Sasiad(a, a.Kierunek) is { } s) Dfs(s.K, s.Wej);
        return wyn;
    }

    /// <summary>Wpisy tablicy przebiegów, które nie pasują już do torów (zmieniony układ albo nazwy).</summary>
    public List<string> SprawdzWarianty()
    {
        var wyn = new List<string>();
        foreach (var w in P.WariantyZasadnicze ?? new())
        {
            var (a, b) = (Obiekt(w.Pocz), Obiekt(w.Koniec));
            if (a?.JestSemaforem == true && b != null && Szukaj(a, b, false).Any(d => w.Pasuje(PolozeniaDrogi(d)))) continue;
            wyn.Add($"uwaga {(a == null ? "" : $"[{a.X},{a.Y}] ")}przebieg {w.Pocz} – {w.Koniec}: wariant zasadniczy {string.Join(" ", w.Zwrotnice)} nie pasuje do torów – zaznacz od nowa w tablicy „Przebiegi…”");
        }
        return wyn;
    }
}
