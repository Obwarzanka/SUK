// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Podział obrazu na wycinki – kilka zakładek pulpitu z jednego rysunku, jak w EbiScreen (decyzja właściciela 2026-12-07).
/// Granice z linii cięcia (stawianych myszą) albo z podziału na równe części; każda granica przesuwa się tak, żeby tor przecięty
/// linią cięcia był w całości na obu sąsiednich wycinkach („powielony na odcinkach”). Rysunek się nie zmienia.
/// </summary>
public static class ObrWycinki
{
    /// <summary>Zapas za końcem toru przeciętego granicą [kroki siatki] – numer zwrotnicy i symbol przy końcu nie są ucięte.</summary>
    public const int Zapas = 3;

    /// <summary>Wycinki obrazu do eksportu: poprawne (X1 &gt; X0), w obrębie obrazu; pusta lista – cały obraz jedną zakładką.</summary>
    public static List<ObrWycinek> Poprawne(ObrObraz o) => Poprawne(o.Wycinki, o.Szer);
    public static List<ObrWycinek> Poprawne(ZobObraz o) => Poprawne(o.Wycinki, o.Szer);
    static List<ObrWycinek> Poprawne(List<ObrWycinek> lista, int szer) =>
        (lista ?? new()).Where(w => w.X1 > w.X0).Select(w => new ObrWycinek
        {
            Id = w.Id, Nazwa = w.Nazwa, X0 = Math.Max(0, w.X0), X1 = Math.Min(szer, w.X1),
        }).Where(w => w.X1 > w.X0).ToList();

    /// <summary>Punkty odcinka toru: węzeł A, załamania, węzeł B.</summary>
    static IEnumerable<int[]> Punkty(ObrObraz o, ObrOdcinek e)
    {
        if (ObrGraf.Wezel(o, e.A) is ObrWezel a) yield return a.P;
        foreach (var p in e.Pkt ?? new()) yield return p;
        if (ObrGraf.Wezel(o, e.B) is ObrWezel b) yield return b.P;
    }

    static (int Min, int Max) ZakresX(ObrObraz o, ObrOdcinek e)
    {
        var xs = Punkty(o, e).Select(p => p[0]).ToList();
        return xs.Count == 0 ? (0, 0) : (xs.Min(), xs.Max());
    }

    /// <summary>Odcinki toru przecięte pionową linią x (linia między końcami, nie w samym węźle).</summary>
    public static List<ObrOdcinek> Przeciete(ObrObraz o, int x) =>
        o.Odcinki.Where(e => ZakresX(o, e) is var (a, b) && a < x && b > x).ToList();

    /// <summary>Zakres rysunku w poziomie [j.] (węzły, załamania, elementy wolne); pusty rysunek – cały obraz.</summary>
    public static (int X0, int X1) Zakres(ObrObraz o)
    {
        var xs = o.Wezly.Select(w => w.P[0]).Concat(o.Odcinki.SelectMany(e => (e.Pkt ?? new()).Select(p => p[0])))
            .Concat(o.Elementy.Where(e => e.Na == null && e.P != null).SelectMany(e => new[] { e.P[0], e.P[0] + (e.Rozm?.Length > 0 ? e.Rozm[0] : 0) })).ToList();
        return xs.Count == 0 ? (0, o.Szer) : (Math.Max(0, xs.Min()), Math.Min(o.Szer, xs.Max()));
    }

    /// <summary>
    /// Linie cięcia na n równych części rysunku; każda przesunięta (do ćwierci części) tam, gdzie nie ma rozjazdu ani symbolu
    /// i tnie najmniej torów – żeby granica nie wypadła w głowicy.
    /// </summary>
    public static List<int> RowneCiecia(ObrObraz o, int n, int siatka)
    {
        var r = new List<int>();
        if (n < 2) return r;
        var (z0, z1) = Zakres(o);
        double d = (double)(z1 - z0) / n;
        if (d < siatka * 4) return r;
        // miejsca do omijania: rozjazdy (węzeł z co najmniej 3 torami) i symbole na torach
        var unikaj = o.Wezly.Where(w => ObrGraf.Przy(o, w.Id).Count >= 3).Select(w => w.P[0])
            .Concat(o.Elementy.Select(e => PolozenieX(o, e)).Where(x => x != null).Select(x => x.Value)).ToList();
        for (int i = 1; i < n; i++)
        {
            double c = z0 + i * d;
            int najl = ZobTory.Grid((int)Math.Round(c), siatka); double ocena = double.MaxValue;
            int zasieg = (int)(d / 4);
            for (int x = ZobTory.Grid((int)(c - zasieg), siatka); x <= c + zasieg; x += siatka)
            {
                int blisko = unikaj.Count(u => Math.Abs(u - x) < 2 * siatka);
                double oc = blisko * 1e6 + Przeciete(o, x).Count * 1e3 + Math.Abs(x - c);
                if (oc < ocena) { ocena = oc; najl = x; }
            }
            if (!r.Contains(najl)) r.Add(najl);
        }
        r.Sort();
        return r;
    }

    /// <summary>Położenie elementu w poziomie [j.]: na odcinku – w miejscu T między węzłami, w węźle – węzeł, wolny – punkt; null – nie wiadomo.</summary>
    public static int? PolozenieX(ObrObraz o, ObrElement e)
    {
        if (e.Na == null) return e.P?[0];
        if (ObrGraf.Wezel(o, e.Na) is ObrWezel w) return w.P[0];
        if (ObrGraf.Odcinek(o, e.Na) is ObrOdcinek s && ObrGraf.Wezel(o, s.A) is ObrWezel a && ObrGraf.Wezel(o, s.B) is ObrWezel b)
            return (int)Math.Round(a.P[0] + (b.P[0] - a.P[0]) * e.T);
        return null;
    }

    /// <summary>
    /// Wycinki z linii cięcia: części [0, c1], [c1, c2] … [ck, szer]; granica w głąb sąsiedniej części do końca każdego toru przeciętego
    /// linią (z zapasem), więc tor na granicy jest na obu wycinkach. Nazwy „nazwa obrazu 1, 2…”.
    /// </summary>
    public static List<ObrWycinek> ZCiec(ObrObraz o, IEnumerable<int> ciecia, int siatka)
    {
        var c = ciecia.Where(x => x > 0 && x < o.Szer).Distinct().OrderBy(x => x).ToList();
        var r = new List<ObrWycinek>();
        if (c.Count == 0) return r;
        var granice = new List<int> { 0 }; granice.AddRange(c); granice.Add(o.Szer);
        string baza = o.Nazwa.Length > 0 ? o.Nazwa : "Obraz";
        for (int i = 0; i + 1 < granice.Count; i++)
        {
            int x0 = granice[i], x1 = granice[i + 1];
            // lewa granica (linia cięcia) – w lewo do początku torów przeciętych; prawa – w prawo do ich końca
            if (i > 0) foreach (var e in Przeciete(o, x0)) x0 = Math.Min(x0, ZakresX(o, e).Min - Zapas * siatka);
            if (i + 2 < granice.Count) foreach (var e in Przeciete(o, x1)) x1 = Math.Max(x1, ZakresX(o, e).Max + Zapas * siatka);
            x0 = Math.Max(0, x0 / siatka * siatka); x1 = Math.Min(o.Szer, (x1 + siatka - 1) / siatka * siatka);
            r.Add(new ObrWycinek { Nazwa = $"{baza} {i + 1}", X0 = x0, X1 = x1 });
        }
        return r;
    }

    /// <summary>Linie cięcia odczytane z istniejących wycinków (środek zakładki dwóch sąsiednich) – do poprawiania podziału.</summary>
    public static List<int> Ciecia(ObrObraz o, int siatka)
    {
        var w = Poprawne(o).OrderBy(x => x.X0).ToList(); var r = new List<int>();
        for (int i = 0; i + 1 < w.Count; i++) r.Add(ZobTory.Grid((w[i].X1 + w[i + 1].X0) / 2, siatka));
        return r;
    }

    /// <summary>Uwagi do podziału: wycinek pusty, poza obrazem, luka między wycinkami (tory nie widoczne na żadnej zakładce).</summary>
    public static List<string> Uwagi(ObrObraz o)
    {
        var u = new List<string>();
        var w = (o.Wycinki ?? new()).OrderBy(x => x.X0).ToList();
        if (w.Count == 0) return u;
        foreach (var x in w)
        {
            if (x.X1 <= x.X0) u.Add($"wycinek „{x.Nazwa}”: pusty zakres {x.X0}–{x.X1}");
            else if (x.X0 < 0 || x.X1 > o.Szer) u.Add($"wycinek „{x.Nazwa}” wychodzi poza obraz (0–{o.Szer}) – na pulpicie ucięty");
        }
        var (z0, z1) = Zakres(o);
        int dokad = z0;
        foreach (var x in w.Where(x => x.X1 > x.X0))
        {
            if (x.X0 > dokad && x.X0 < z1) u.Add($"luka {dokad}–{x.X0} j. – tego kawałka rysunku nie ma na żadnej zakładce pulpitu");
            dokad = Math.Max(dokad, x.X1);
        }
        if (dokad < z1) u.Add($"luka {dokad}–{z1} j. – tego kawałka rysunku nie ma na żadnej zakładce pulpitu");
        return u;
    }
}
