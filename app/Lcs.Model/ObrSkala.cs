// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Przeskalowanie rysunku obrazu (prośba właściciela 2026-12-07: „przeskalowanie pulpitu do mniejszego albo większego, kompatybilne
/// z rozdzieleniem jednego obszaru do kilku obrazów”; decyzja: w edytorze zobrazowania, tylko geometria). Skaluje się położenie –
/// węzły, załamania, elementy wolne, długość peronu, zasięg przejazdu, prowadnice, ramki blokady stacyjnej, wymiary obrazu –
/// względem lewego górnego rogu obrazu (0, 0). Wielkość symboli, czcionek i przesunięcia opisów zostają (czytelność na pulpicie).
/// Strefy pulpitu (panel poleceń…) zostają tej samej wielkości; przyklejone do prawej / dolnej krawędzi – przy nowej krawędzi.
/// Wymiary i krawędź obrazu przeliczane tą samą funkcją co punkty, więc koniec toru na krawędzi (dalszy ciąg na sąsiednim obrazie
/// obszaru) zostaje na krawędzi, a obrazy obszaru – te same co na pulpicie (strony obok siebie, x0 += szerokość) – nadal do siebie pasują.
/// Po zaokrągleniu do siatki ukos 45° mógłby się przekrzywić o krok – punkt ukosu przesuwany jest wtedy wzdłuż swojego drugiego
/// (poziomego / pionowego) odcinka, tak żeby wszystkie odcinki co 45° nadal były co 45°.
/// Skala osobno szerokości i wysokości (prośba właściciela 2026-12-09): przedziały osi pod ukosami zmieniają się tak samo w obu osiach
/// (współczynnikiem bliższym 100 %, przy samej szerokości – wcale), resztę – proste odcinki – rozciąga albo ściska wybrana oś. Ukosy zostają co 45°.
/// </summary>
public static class ObrSkala
{
    public const double Min = 0.25, Max = 4;

    /// <summary>Wynik: ile ukosów poprawiono, ile odcinków przestało być co 45°, ile odcinków ma zerową długość, ile węzłów na sobie.</summary>
    public sealed record Wynik(int Ukosy, int NieCo45, int Zerowe, int NaSobie)
    {
        public bool Czysty => NieCo45 == 0 && Zerowe == 0 && NaSobie == 0;
        /// <summary>Funkcje osi użyte przy skali (np. do zapamiętanych położeń w mapie gry).</summary>
        public Func<int, int> Fx { get; init; }
        public Func<int, int> Fy { get; init; }
        /// <summary>Styl skalowanych obrazów – opis kątów.</summary>
        public ObrStyl Styl { get; init; }
        public string Opis()
        {
            var l = new List<string>();
            if (Ukosy > 0) l.Add($"poprawiono ukosów {Styl.Katy}: {Ukosy}");
            if (NieCo45 > 0) l.Add($"odcinków nie {Styl.KierunkiOpis}: {NieCo45}");
            if (Zerowe > 0) l.Add($"odcinków zerowej długości (za małe): {Zerowe}");
            if (NaSobie > 0) l.Add($"węzłów w tym samym miejscu: {NaSobie}");
            return string.Join("; ", l);
        }
    }

    /// <summary>Wartość [j.] po skali <paramref name="s"/>, zaokrąglona do siatki <paramref name="siatka"/> (0 – do 1 j.).</summary>
    public static int Wart(int v, double s, int siatka)
    {
        int g = Math.Max(1, siatka);
        return (int)Math.Round(v * s / g, MidpointRounding.AwayFromZero) * g;
    }

    /// <summary>
    /// Funkcja jednej osi: wartości obecne na rysunku (posortowane) → po skali, ściśle rosnąco co najmniej o krok siatki – różne współrzędne
    /// zostają różne (krótki ukos 8 j. przy 50 % nie znika, tor nie wchodzi na sąsiedni), ta sama wartość na kilku obrazach – ten sam wynik.
    /// </summary>
    sealed class Os
    {
        readonly SortedDictionary<int, int> m = new();
        readonly double s; readonly int g;
        /// <param name="ukos">przedziały osi zajęte przez ukosy (przed skalą) – skalowane współczynnikiem <paramref name="sUkos"/>; null – całość <paramref name="s"/></param>
        public Os(IEnumerable<int> wartosci, double s, int siatka, List<(int Od, int Do)> ukos = null, double sUkos = 1)
        {
            this.s = s; g = Math.Max(1, siatka);
            int? pop = null; int? popV = null; double r = 0;
            foreach (var v in wartosci.Distinct().OrderBy(x => x))
            {
                int w;
                if (ukos == null) w = Wart(v, s, g);
                else
                {
                    // narastająco: każdy przedział między kolejnymi wartościami swoim współczynnikiem
                    if (popV is int a) r += (v - a) * (ukos.Any(u => u.Od <= a && v <= u.Do) ? sUkos : s);
                    else r = v * s;
                    w = (int)Math.Round(r / g, MidpointRounding.AwayFromZero) * g;
                }
                if (pop is int q && w < q + g) w = q + g;
                m[v] = w; pop = w; popV = v;
            }
        }
        public int this[int v]
        {
            get
            {
                if (m.TryGetValue(v, out var w)) return w;
                // wartość spoza rysunku (nie powinna się zdarzać) – skala, ale nie przed poprzednią / za następną znaną
                w = Wart(v, s, g);
                foreach (var (k, x) in m) { if (k < v && w < x) w = x; if (k > v && w > x) { w = x; break; } }
                return w;
            }
        }
    }

    /// <summary>
    /// Przeskalowanie obrazów w miejscu, jedną funkcją osi dla wszystkich (obszar na kilku obrazach). <paramref name="s"/> – 0,25…4.
    /// </summary>
    public static Wynik Skaluj(IReadOnlyList<ObrObraz> obrazy, double s, int siatka) => Skaluj(obrazy, s, s, siatka);

    /// <summary>Osobno szerokość (<paramref name="sx"/>) i wysokość (<paramref name="sy"/>), każda 0,25…4.</summary>
    public static Wynik Skaluj(IReadOnlyList<ObrObraz> obrazy, double sx, double sy, int siatka)
    {
        if (sx < Min || sx > Max) throw new ArgumentOutOfRangeException(nameof(sx));
        if (sy < Min || sy > Max) throw new ArgumentOutOfRangeException(nameof(sy));
        bool rowne = Math.Abs(sx - sy) < 1e-9;
        double s = rowne ? sx : Math.Abs(sx - 1) <= Math.Abs(sy - 1) ? sx : sy;   // współczynnik ukosów
        var styl = obrazy[0].Styl; int gy = styl.SiatkaRzedow(siatka);
        var ux = new List<(int, int)>(); var uy = new List<(int, int)>();
        void Ukosy(List<ObrWezel> wezly, List<ObrOdcinek> odcinki)
        {
            var wz = wezly.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
            foreach (var e in odcinki)
            {
                if (!wz.TryGetValue(e.A, out var a) || !wz.TryGetValue(e.B, out var b) || a.P is not { Length: 2 } || b.P is not { Length: 2 }) continue;
                var pts = new List<int[]> { a.P }; pts.AddRange(e.Pkt); pts.Add(b.P);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    int[] p = pts[i], q = pts[i + 1];
                    if (p[0] == q[0] || p[1] == q[1]) continue;   // poziomy / pionowy – rozciągany
                    ux.Add((Math.Min(p[0], q[0]), Math.Max(p[0], q[0]))); uy.Add((Math.Min(p[1], q[1]), Math.Max(p[1], q[1])));
                }
            }
        }
        if (!rowne) foreach (var o in obrazy) { Ukosy(o.Wezly, o.Odcinki); if (o.Szkic != null) Ukosy(o.Szkic.Wezly, o.Szkic.Odcinki); }
        var xs = new List<int>(); var ys = new List<int>();
        void Pkt(int[] p) { if (p is { Length: >= 2 }) { xs.Add(p[0]); ys.Add(p[1]); } }
        foreach (var o in obrazy)
        {
            xs.Add(0); ys.Add(0); xs.Add(o.Szer); ys.Add(o.Wys);
            foreach (var w in o.Wezly.Concat(o.Szkic?.Wezly ?? new())) Pkt(w.P);
            foreach (var e in o.Odcinki.Concat(o.Szkic?.Odcinki ?? new())) foreach (var p in e.Pkt) Pkt(p);
            foreach (var e in o.Elementy.Concat(o.Szkic?.Elementy ?? new()))
            {
                Pkt(e.P);
                foreach (var lp in ObrSymbole.PunktyLinii(e)) Pkt(lp);
                if (e.Typ == ObrSymbole.Peron && e.P is { Length: 2 } && e.Rozm is { Length: 2 }) xs.Add(e.P[0] + e.Rozm[0]);
            }
            ys.AddRange(o.Rzedy);
            foreach (var r in o.RamkiBs ?? new()) Pkt(r.P);
            Pkt(o.NapisStacji);
            foreach (var st in o.Strefy.Where(x => x.Prost is { Length: 4 })) Pkt(st.Prost);
        }
        var fx = rowne ? new Os(xs, s, siatka) : new Os(xs, sx, siatka, ux, s);
        var fy = rowne ? new Os(ys, s, gy) : new Os(ys, sy, gy, uy, s);
        int uk = 0, nie = 0, zer = 0, nas = 0;
        foreach (var o in obrazy)
        {
            var w = Skaluj(o, fx, fy, sy, siatka);
            uk += w.Ukosy; nie += w.NieCo45; zer += w.Zerowe; nas += w.NaSobie;
        }
        return new Wynik(uk, nie, zer, nas) { Fx = v => fx[v], Fy = v => fy[v], Styl = styl };
    }

    public static Wynik Skaluj(ObrObraz o, double s, int siatka) => Skaluj(new[] { o }, s, siatka);

    /// <param name="sy">skala wysokości – zasięg przejazdu (w górę i w dół)</param>
    static Wynik Skaluj(ObrObraz o, Os fx, Os fy, double sy, int siatka)
    {
        int szer0 = o.Szer, wys0 = o.Wys;
        o.Szer = fx[o.Szer]; o.Wys = fy[o.Wys];
        var w = SkalujGraf(o.Styl, o.Wezly, o.Odcinki, fx, fy, siatka);
        SkalujElementy(o.Elementy, fx, fy, sy, siatka);
        o.Rzedy = o.Rzedy.Select(y => fy[y]).Distinct().OrderBy(y => y).ToList();
        // przy krawędzi – ObrStrefa.Dopasuj (od krawędzi do krawędzi rozciąga się, przy prawej / dolnej idzie za nią); wewnątrz – położenie po skali
        var wewn = o.Strefy.Where(x => x.Prost is { Length: 4 })
            .Select(x => (P: x.Prost, X: x.Prost[0] > 0 && x.Prost[0] + x.Prost[2] < szer0, Y: x.Prost[1] > 0 && x.Prost[1] + x.Prost[3] < wys0)).ToList();
        ObrStrefa.Dopasuj(o, szer0, wys0);
        foreach (var (p, wx, wy) in wewn)
        {
            if (wx) p[0] = Math.Max(0, Math.Min(fx[p[0]], o.Szer - p[2]));
            if (wy) p[1] = Math.Max(0, Math.Min(fy[p[1]], o.Wys - p[3]));
        }
        foreach (var r in o.RamkiBs ?? new()) if (r.P is { Length: 2 }) r.P = new[] { fx[r.P[0]], fy[r.P[1]] };
        if (o.NapisStacji is { Length: 2 } ns) o.NapisStacji = new[] { fx[ns[0]], fy[ns[1]] };
        if (o.Szkic != null) { SkalujGraf(o.Styl, o.Szkic.Wezly, o.Szkic.Odcinki, fx, fy, siatka); SkalujElementy(o.Szkic.Elementy, fx, fy, sy, siatka); }
        return w;
    }

    /// <summary>Długość (zasięg przejazdu) po skali – co najmniej jeden krok siatki.</summary>
    static int Dl(int v, double s, int siatka) => Math.Max(Math.Max(1, siatka), Wart(v, s, siatka));

    static void SkalujElementy(List<ObrElement> el, Os fx, Os fy, double sy, int siatka)
    {
        foreach (var e in el)
        {
            int[] p0 = e.P;
            var lin = ObrSymbole.PunktyLinii(e);
            if (e.P is { Length: 2 }) e.P = new[] { fx[e.P[0]], fy[e.P[1]] };
            if (lin.Count > 0) ObrSymbole.UstawPunktyLinii(e, lin.Select(q => new[] { fx[q[0]], fy[q[1]] }).ToList());
            if (e.Rozm is not { Length: 2 }) continue;
            // peron: długość wzdłuż toru (grubość zostaje); przejazd: zasięg linii w górę i w dół – do sąsiednich torów
            if (e.Typ == ObrSymbole.Peron && p0 is { Length: 2 }) e.Rozm = new[] { Math.Max(Math.Max(1, siatka), fx[p0[0] + e.Rozm[0]] - e.P[0]), e.Rozm[1] };
            else if (e.Typ == ObrSymbole.Przejazd) e.Rozm = new[] { Dl(e.Rozm[0], sy, siatka), Dl(e.Rozm[1], sy, siatka) };
        }
    }

    /// <summary>Odcinek łamanej: punkty (tablice z węzła albo załamania – wspólne z rysunkiem) i kierunek przed skalą.</summary>
    sealed record Odc(int[] P, int[] Q, int Sx, int Sy, bool Ukos, int Kx, int Ky);

    static Wynik SkalujGraf(ObrStyl styl, List<ObrWezel> wezly, List<ObrOdcinek> odcinki, Os fx, Os fy, int siatka)
    {
        var wz = wezly.ToDictionary(x => x.Id, x => x);
        var odc = new List<Odc>();
        var przy = new Dictionary<int[], List<Odc>>(ReferenceEqualityComparer.Instance);
        foreach (var e in odcinki)
        {
            if (!wz.TryGetValue(e.A, out var a) || !wz.TryGetValue(e.B, out var b)) continue;
            var pts = new List<int[]> { a.P }; pts.AddRange(e.Pkt); pts.Add(b.P);
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                int dx = pts[i + 1][0] - pts[i][0], dy = pts[i + 1][1] - pts[i][1];
                var (kx, ky) = styl.Krok(dx, dy);
                var d = new Odc(pts[i], pts[i + 1], Math.Sign(dx), Math.Sign(dy), dx != 0 && dy != 0 && styl.Osiowy(pts[i], pts[i + 1]), Math.Abs(kx), Math.Abs(ky));
                odc.Add(d);
                foreach (var p in new[] { d.P, d.Q }) { if (!przy.TryGetValue(p, out var l)) przy[p] = l = new(); l.Add(d); }
            }
        }
        // osiowe przed skalą (w kierunkach stylu) – takie mają zostać
        var osiowe = odc.Where(d => d.Sx == 0 || d.Sy == 0 || d.Ukos).ToHashSet();
        // skala w miejscu: tablice węzłów i załamań są wspólne z odcinkami łamanej
        foreach (var p in przy.Keys) { p[0] = fx[p[0]]; p[1] = fy[p[1]]; }
        foreach (var w in wezly.Where(w => !przy.ContainsKey(w.P))) w.P = new[] { fx[w.P[0]], fy[w.P[1]] };

        bool Dobry(Odc d)
        {
            int dx = d.Q[0] - d.P[0], dy = d.Q[1] - d.P[1];
            if (Math.Sign(dx) != d.Sx || Math.Sign(dy) != d.Sy) return false;   // zerowy albo odwrócony
            return !d.Ukos || Math.Abs(dx) * d.Ky == Math.Abs(dy) * d.Kx;
        }
        // poprawka ukosów: przesunięcie jednego końca w x albo y tak, żeby ukos zachował pochylenie, a inne odcinki osiowe tego punktu – nadal dobre
        int ukosy = 0;
        for (int przebieg = 0; przebieg < 8; przebieg++)
        {
            bool zmiana = false;
            foreach (var d in odc.Where(d => d.Ukos && osiowe.Contains(d) && !Dobry(d)))
            {
                int dx = Math.Abs(d.Q[0] - d.P[0]), dy = Math.Abs(d.Q[1] - d.P[1]);
                var proby = new List<(int[] Pt, int Os, int Wart)>
                {
                    (d.Q, 0, d.P[0] + d.Sx * dy * d.Kx / d.Ky), (d.P, 0, d.Q[0] - d.Sx * dy * d.Kx / d.Ky),
                    (d.Q, 1, d.P[1] + d.Sy * dx * d.Ky / d.Kx), (d.P, 1, d.Q[1] - d.Sy * dx * d.Ky / d.Kx),
                };
                foreach (var (pt, os, v) in proby.OrderBy(x => Math.Abs(x.Wart - x.Pt[x.Os])))
                {
                    if (v == pt[os] || Math.Abs(v - pt[os]) > 2 * Math.Max(1, siatka)) continue;
                    int stara = pt[os]; pt[os] = v;
                    if (przy[pt].Where(osiowe.Contains).All(Dobry)) { zmiana = true; ukosy++; break; }
                    pt[os] = stara;
                }
            }
            if (!zmiana) break;
        }
        int nie45 = odc.Count(d => osiowe.Contains(d) && Math.Sign(d.Q[0] - d.P[0]) == d.Sx && Math.Sign(d.Q[1] - d.P[1]) == d.Sy && !Dobry(d));
        int zerowe = odc.Count(d => d.P[0] == d.Q[0] && d.P[1] == d.Q[1]);
        int naSobie = wezly.Count - wezly.Select(w => (w.P[0], w.P[1])).Distinct().Count();
        return new Wynik(ukosy, nie45, zerowe, naSobie) { Styl = styl };
    }
}
