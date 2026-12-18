// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Przeniesienie obrazu do innego stylu zobrazowania (prośba właściciela 2026-12-16: „i co ja mam ręcznie przesuwać?” – Łódź Kaliska z EbiScreen
/// do MOR-1). Obraz projektuje człowiek, a przeniesienie zdejmuje z niego tylko przepisywanie. Id węzłów, odcinków i elementów zostają, więc mapa
/// obiektów gry pasuje dalej. Kroki:
/// <list type="bullet">
/// <item>symbole: typ, którego styl docelowy nie zna, odpada; odmiana spoza stylu – domyślna; pierwszy opis wraca na miejsce domyślne stylu;</item>
/// <item>łączniki: każdy ciąg ukośnych i pionowych kawałków między torami (w EbiScreen fazka 45°, pion, fazka) staje się jednym zwykłym skosem
/// stylu (MOR-1: 1 : 2). Jeden koniec łącznika przesuwa się wzdłuż swojego toru, a pozostałe łączniki na tym torze idą za nim. Koniec na torze
/// pionowym albo łącznik, który się nie zgadza z sąsiednimi, zostaje do poprawy (<see cref="Wynik.DoPoprawy"/>);</item>
/// <item>rzędy: rysunek przesuwa się w pionie tak, żeby najwyższy tor leżał na pierwszej prowadnicy obrazu wzorcowego; prowadnice – rzędne torów.</item>
/// </list>
/// Obraz źródłowy zostaje bez zmian.
/// </summary>
public static class ObrPrzestyl
{
    /// <summary>Obraz w stylu docelowym, uwagi dla człowieka i punkty do poprawy [j.] z powodem.</summary>
    public sealed record Wynik(ObrObraz Obraz, List<string> Uwagi, List<(int X, int Y, string Powod)> DoPoprawy);

    /// <summary>
    /// Kopia obrazu <paramref name="src"/> w stylu <paramref name="cel"/>. <paramref name="wzor"/> – obraz docelowy (pusty obraz zobrazowania albo nowy):
    /// z niego id, nazwa (gdy podana), strefy, napis stacji i pierwsza prowadnica; wymiary rosną, jeśli rysunek się nie mieści.
    /// <paramref name="gra"/> – tor gry odcinka źródła (id odcinka → ID gry, null – nieprzypięty); kawałki łącznika tego samego toru stają się jednym odcinkiem.
    /// </summary>
    public static Wynik Przenies(ObrObraz src, ObrStyl cel, ObrObraz wzor, int siatka = 8, Func<string, string> gra = null)
    {
        var o = src.Kopia();
        o.Styl = cel; o.Szkic = null;
        var uwagi = new List<string>(); var popr = new List<(int, int, string)>();
        Symbole(o, src.Styl, cel, uwagi);
        Lacznik(o, cel, siatka, uwagi, popr, gra);
        int przes = Rzedy(o, wzor, siatka);
        for (int i = 0; i < popr.Count; i++) popr[i] = (popr[i].Item1, popr[i].Item2 + przes, popr[i].Item3);
        foreach (var el in o.Elementy)
            if (el.Opisy.FirstOrDefault() is ObrOpis d) d.D = ObrSymbole.OpisDomyslny(o, el);
        // obraz wzorcowy daje miejsce w zobrazowaniu
        o.Id = wzor.Id;
        if (!string.IsNullOrWhiteSpace(wzor.Nazwa)) o.Nazwa = wzor.Nazwa;
        o.Rodzaj = wzor.Rodzaj; o.Posterunki = new(wzor.Posterunki); o.NapisStacji = wzor.NapisStacji; o.OpisyOdcinkow = wzor.OpisyOdcinkow;
        int szer0 = wzor.Szer, wys0 = wzor.Wys;
        o.Strefy = wzor.Strefy.Select(s => new ObrStrefa { Rodzaj = s.Rodzaj, Prost = (int[])s.Prost.Clone() }).ToList();
        // pas u dołu (strefa przy dolnej krawędzi) zostaje pod rysunkiem: obraz rośnie o tyle, ile rysunek wchodzi w pas
        var (mx, my) = Zasieg(o);
        int dol = o.Strefy.Where(s => s.Prost is { Length: 4 } p && p[1] > 0 && p[1] + p[3] >= wys0).Select(s => s.Prost[3]).DefaultIfEmpty(0).Max();
        o.Szer = Math.Max(szer0, Gora(mx + 4 * siatka, siatka));
        o.Wys = Math.Max(wys0, Gora(my + 6 * siatka + dol, siatka));
        ObrStrefa.Dopasuj(o, szer0, wys0);
        if (o.Szer != szer0 || o.Wys != wys0) uwagi.Add($"obraz powiększony do {o.Szer} × {o.Wys}, żeby rysunek się zmieścił");
        return new Wynik(o, uwagi, popr);
    }

    static int Gora(int v, int g) => (v + g - 1) / g * g;

    // ---- symbole ----
    static void Symbole(ObrObraz o, ObrStyl z, ObrStyl cel, List<string> uwagi)
    {
        var odpada = o.Elementy.Where(e => !cel.Zna(e.Typ)).ToList();
        foreach (var g in odpada.GroupBy(e => e.Typ))
            uwagi.Add($"{ObrSymbole.NazwaTypu(g.Key)} ({g.Count()}) – styl {cel.Nazwa} go nie ma, pominięto");
        o.Elementy.RemoveAll(odpada.Contains);
        var zmiana = new Dictionary<string, int>();
        foreach (var el in o.Elementy)
        {
            var od = cel.Odmiany(el.Typ);
            if (od.Count == 0 ? el.Styl == null : od.Any(x => x.Styl == el.Styl)) continue;
            var nazwa = z?.Odmiany(el.Typ).FirstOrDefault(x => x.Styl == el.Styl).Nazwa ?? el.Styl ?? "";
            var k = $"{ObrSymbole.NazwaTypu(el.Typ)} „{nazwa}” → {(od.Count > 0 ? $"„{od[0].Nazwa}”" : "bez odmiany")}";
            zmiana[k] = zmiana.GetValueOrDefault(k) + 1;
            el.Styl = od.Count > 0 ? od[0].Styl : null;
        }
        foreach (var (k, n) in zmiana) uwagi.Add($"{k} ({n}) – sprawdź");
    }

    // ---- łączniki ----
    sealed class Kaw { public int[] A, B; public ObrOdcinek E; public bool Uk => A[1] != B[1]; }
    sealed class Ciag
    {
        public List<int[]> Pkt = new();      // od końca do końca
        public List<Kaw> Kaw = new();
        public bool Pomin, Konflikt;
        public int Cel;                        // docelowe dx (koniec − początek)
        public int[] P0 => Pkt[0];
        public int[] P1 => Pkt[^1];
    }

    static void Lacznik(ObrObraz o, ObrStyl cel, int g, List<string> uwagi, List<(int, int, string)> popr, Func<string, string> gra)
    {
        var ref_ = ReferenceEqualityComparer.Instance;
        var (sx, sy) = cel.Skos;
        int krok = g * sy / sx;     // co tyle w pionie zwykły skos trafia w siatkę (MOR-1: 16 j.)
        Dictionary<string, ObrWezel> wez = null; List<Kaw> kaw = null; Dictionary<int[], List<Kaw>> przy = null; HashSet<int[]> wezlaPkt = null; List<Ciag> ciagi = null;
        Buduj();
        // węzły po drodze łącznika (w EbiScreen fazki to osobne odcinki): kawałki tego samego toru gry – jeden odcinek; bez toru gry – tylko gdy
        // węzłów jest więcej, niż zmieści skos w siatce
        int scalone = 0;
        foreach (var c in ciagi)
        {
            var wewn = c.Pkt.Skip(1).Take(c.Pkt.Count - 2).Where(wezlaPkt.Contains).ToList();
            bool tlok = wewn.Count > Math.Abs(c.P1[1] - c.P0[1]) / krok - 1;
            foreach (var p in wewn)
            {
                var wz = o.Wezly.First(w => ReferenceEquals(w.P, p));
                var dwa = ObrGraf.Przy(o, wz.Id);
                if (dwa.Count != 2 || dwa[0].Styl != dwa[1].Styl || o.Elementy.Any(e => e.Na == wz.Id)) continue;
                string g0 = gra?.Invoke(dwa[0].Id), g1 = gra?.Invoke(dwa[1].Id);
                if (g0 != g1 || g0 == null && !tlok) continue;
                Scal(o, wz, dwa[0], dwa[1]); scalone++;
            }
        }
        if (scalone > 0) { Buduj(); uwagi.Add($"podziały na łącznikach scalone: {scalone} (ten sam tor gry albo brak miejsca w siatce)"); }

        void Buduj()
        {
        wez = o.Wezly.ToDictionary(w => w.Id);
        kaw = new List<Kaw>();
        przy = new Dictionary<int[], List<Kaw>>(ref_);
        wezlaPkt = new HashSet<int[]>(ref_);
        foreach (var w in o.Wezly) wezlaPkt.Add(w.P);
        foreach (var e in o.Odcinki)
        {
            if (!wez.TryGetValue(e.A, out var a) || !wez.TryGetValue(e.B, out var b)) continue;
            var pts = new List<int[]> { a.P }; pts.AddRange(e.Pkt); pts.Add(b.P);
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var k = new Kaw { A = pts[i], B = pts[i + 1], E = e };
                kaw.Add(k);
                Dodaj(k.A, k); Dodaj(k.B, k);
            }
        }
        // ciągi ukośnych / pionowych kawałków między torami
        ciagi = new List<Ciag>(); var byl = new HashSet<Kaw>(ref_);
        foreach (var k0 in kaw.Where(k => k.Uk))
        {
            if (!byl.Add(k0)) continue;
            var c = new Ciag(); c.Kaw.Add(k0);
            var przod = new List<int[]> { k0.B }; var tyl = new List<int[]> { k0.A };
            bool petla = false;
            foreach (var (lista, start) in new[] { (przod, k0), (tyl, k0) })
            {
                var p = lista[0]; var od = start;
                while (Srodek(p))
                {
                    var n = przy[p].First(k => !ReferenceEquals(k, od));
                    if (!byl.Add(n)) { petla = true; break; }
                    c.Kaw.Add(n); od = n; p = Drugi(n, p); lista.Add(p);
                }
            }
            if (petla) continue;
            tyl.Reverse(); c.Pkt.AddRange(tyl); c.Pkt.AddRange(przod);
            ciagi.Add(c);
        }
        }
        void Dodaj(int[] p, Kaw k) { if (!przy.TryGetValue(p, out var l)) przy[p] = l = new(); l.Add(k); }
        bool Srodek(int[] p) => przy[p].Count == 2 && przy[p].All(k => k.Uk);
        int[] Drugi(Kaw k, int[] p) => ReferenceEquals(k.A, p) ? k.B : k.A;

        // docelowy skos; pion, nieparzysty krok, ciąg zawracający – bez zmian
        foreach (var c in ciagi)
        {
            int dx = c.P1[0] - c.P0[0], dy = c.P1[1] - c.P0[1];
            bool mono = true;
            for (int i = 0; i + 1 < c.Pkt.Count; i++)
            {
                int ddy = c.Pkt[i + 1][1] - c.Pkt[i][1], ddx = c.Pkt[i + 1][0] - c.Pkt[i][0];
                if (Math.Sign(ddy) != Math.Sign(dy) || ddx != 0 && Math.Sign(ddx) != Math.Sign(dx)) mono = false;
            }
            if (dx == 0 || !mono || Math.Abs(dy) * sx % (sy * g) != 0) { c.Pomin = true; continue; }
            c.Cel = Math.Sign(dx) * Math.Abs(dy) * sx / sy;
            if (c.Cel == dx && c.Pkt.Count == 2) c.Pomin = true;      // już jest zwykłym skosem
        }

        // przesunięcia końców wzdłuż torów: s[koniec] − s[początek] = Cel − dx
        var stale = new HashSet<int[]>(ref_);
        foreach (var c in ciagi.Where(c => c.Pomin)) foreach (var p in c.Pkt) stale.Add(p);
        // koniec, przy którym jest kawałek pionowy spoza ciągu (np. pion bez fazek), nie może jechać w bok
        foreach (var c in ciagi.Where(c => !c.Pomin))
            foreach (var p in new[] { c.P0, c.P1 })
                if (przy[p].Any(k => k.Uk && !c.Kaw.Contains(k) && !ciagi.Any(d => !d.Pomin && d.Kaw.Contains(k)))) stale.Add(p);
        var kraw = new Dictionary<int[], List<(int[] Do, int D, Ciag C)>>(ref_);
        foreach (var c in ciagi.Where(c => !c.Pomin))
        {
            int d = c.Cel - (c.P1[0] - c.P0[0]);
            Kr(c.P0, c.P1, d, c); Kr(c.P1, c.P0, -d, c);
        }
        void Kr(int[] a, int[] b, int d, Ciag c) { if (!kraw.TryGetValue(a, out var l)) kraw[a] = l = new(); l.Add((b, d, c)); }
        var s = new Dictionary<int[], int>(ref_);
        var poz = new Dictionary<int[], List<Kaw>>(ref_);
        foreach (var k in kaw.Where(k => !k.Uk && k.A[0] != k.B[0]))
            foreach (var p in new[] { k.A, k.B }) { if (!poz.TryGetValue(p, out var l)) poz[p] = l = new(); l.Add(k); }
        // przesunięcia od punktów startowych (przesunięcie 0); niezgodność z innym łącznikiem – policzona, bez wpisu
        (Dictionary<int[], int> L, int Konf) Rozchodz(IEnumerable<int[]> start)
        {
            var l = new Dictionary<int[], int>(ref_); var q = new Queue<int[]>(); int konf = 0;
            foreach (var p in start) { l[p] = 0; q.Enqueue(p); }
            while (q.Count > 0)
            {
                var a = q.Dequeue();
                foreach (var (b, d, _) in kraw[a])
                {
                    int chce = l[a] + d;
                    if (l.TryGetValue(b, out var jest)) { if (jest != chce) konf++; continue; }
                    if (stale.Contains(b) || s.ContainsKey(b)) { konf++; continue; }
                    l[b] = chce; q.Enqueue(b);
                }
            }
            return (l, konf);
        }
        // tory poziome, które po przesunięciu zrobią się krótsze niż krok siatki (albo zawrócą)
        int Kolizje(Dictionary<int[], int> l)
        {
            int n = 0;
            foreach (var p in l.Keys)
                if (poz.TryGetValue(p, out var lk))
                    foreach (var k in lk)
                    {
                        int sa = l.TryGetValue(k.A, out var x) ? x : s.GetValueOrDefault(k.A), sb = l.TryGetValue(k.B, out var y) ? y : s.GetValueOrDefault(k.B);
                        int stara = k.B[0] - k.A[0], zn = Math.Sign(stara), nowa = (k.B[0] + sb - k.A[0] - sa) * zn;
                        if (nowa < Math.Min(g, stara * zn)) n++;
                    }
            return n;
        }
        void Zatwierdz(Dictionary<int[], int> l) { foreach (var (p, d) in l) s[p] = d; }
        Zatwierdz(Rozchodz(stale.Where(kraw.ContainsKey)).L);
        // pozostałe grupy łączników: koniec, który stoi w miejscu, wybrany tak, żeby nic się nie zderzyło; przy remisie – najbliżej środka stacji
        double sr = o.Wezly.Count > 0 ? (o.Wezly.Min(w => w.P[0]) + o.Wezly.Max(w => w.P[0])) / 2.0 : 0;
        foreach (var p in kraw.Keys.OrderBy(p => Math.Abs(p[0] - sr)).ThenBy(p => p[1]).ToList())
        {
            if (s.ContainsKey(p)) continue;
            var grupa = Rozchodz(new[] { p }).L.Keys.OrderBy(x => Math.Abs(x[0] - sr)).ThenBy(x => x[1]).Take(60).ToList();
            Dictionary<int[], int> best = null; int bw = int.MaxValue;
            foreach (var r in grupa)
            {
                var (l, konf) = Rozchodz(new[] { r });
                int w = konf * 1000 + Kolizje(l) * 10;
                if (w < bw) { bw = w; best = l; }
                if (w == 0) break;
            }
            Zatwierdz(best);
        }

        // kierunki poziomych kawałków przed przesunięciem
        var poziome = kaw.Where(k => !k.Uk && k.A[0] != k.B[0]).Select(k => (K: k, Zn: Math.Sign(k.B[0] - k.A[0]))).ToList();
        foreach (var (p, d) in s) p[0] += d;
        int skosy = 0, konfl = 0;
        foreach (var c in ciagi.Where(c => !c.Pomin))
        {
            int dx = c.P1[0] - c.P0[0], dy = c.P1[1] - c.P0[1];
            if (dx != c.Cel) { c.Konflikt = true; konfl++; }
            else skosy++;
            // środek ciągu na prostej: załamania odcinka znikają, węzły po drodze – w siatce, kolejno
            var wewn = c.Pkt.Skip(1).Take(c.Pkt.Count - 2).ToList();
            foreach (var p in wewn.Where(p => !wezlaPkt.Contains(p)))
                foreach (var k in c.Kaw) k.E.Pkt.Remove(p);
            var wz = wewn.Where(wezlaPkt.Contains).ToList();
            int sloty = Math.Abs(dy) / krok - 1;
            bool zmiesci = !c.Konflikt && wz.Count <= sloty;
            int ost = 0;
            for (int i = 0; i < wz.Count; i++)
            {
                var p = wz[i];
                double t = (double)(p[1] - c.P0[1]) / dy;
                if (zmiesci)
                {
                    int n = (int)Math.Round(t * (sloty + 1));
                    n = Math.Clamp(n, ost + 1, sloty - (wz.Count - 1 - i));
                    ost = n;
                    p[1] = c.P0[1] + Math.Sign(dy) * n * krok;
                    p[0] = c.P0[0] + (p[1] - c.P0[1]) * dx / dy;
                }
                else p[0] = (int)Math.Round((c.P0[0] + t * dx) / g) * g;
            }
            if (c.Konflikt) popr.Add(((c.P0[0] + c.P1[0]) / 2, (c.P0[1] + c.P1[1]) / 2, "łącznik nie wyszedł zwykłym skosem – inne łączniki na tych torach"));
            else if (!zmiesci) popr.Add(((c.P0[0] + c.P1[0]) / 2, (c.P0[1] + c.P1[1]) / 2, "za dużo podziałów na łączniku – podziały poza siatką"));
        }
        foreach (var (k, zn) in poziome)
        {
            int d = k.B[0] - k.A[0];
            if (Math.Sign(d) != zn) popr.Add(((k.A[0] + k.B[0]) / 2, k.A[1], "tor poziomy za krótki po przesunięciu łącznika – rozsuń"));
        }
        uwagi.Add($"łączniki: {skosy} zamienione na skos {sx} : {sy}" + (konfl > 0 ? $", {konfl} do poprawy" : "")
                  + (ciagi.Count(c => c.Pomin) is int pm and > 0 ? $", {pm} bez zmian (pion, skos stylu albo krok poza siatką)" : ""));
    }

    /// <summary>
    /// Dwa odcinki w węźle <paramref name="w"/> w jeden (zostaje <paramref name="e1"/>, węzeł staje się załamaniem): elementy drugiego przechodzą
    /// na pierwszy w tym samym miejscu toru, przypięcia drugiego odpadają.
    /// </summary>
    static void Scal(ObrObraz o, ObrWezel w, ObrOdcinek e1, ObrOdcinek e2)
    {
        var wez = o.Wezly.ToDictionary(x => x.Id);
        List<int[]> Pts(ObrOdcinek e) { var l = new List<int[]> { wez[e.A].P }; l.AddRange(e.Pkt); l.Add(wez[e.B].P); return l; }
        static double Dl(List<int[]> l) { double d = 0; for (int i = 0; i + 1 < l.Count; i++) d += Math.Sqrt(Math.Pow(l[i + 1][0] - l[i][0], 2) + Math.Pow(l[i + 1][1] - l[i][1], 2)); return d; }
        // e1 od drugiego końca do w, e2 od w do drugiego końca
        bool odw1 = e1.A == w.Id, odw2 = e2.B == w.Id;
        var p1 = Pts(e1); if (odw1) p1.Reverse();
        var p2 = Pts(e2); if (odw2) p2.Reverse();
        double d1 = Dl(p1), d2 = Dl(p2), d = d1 + d2;
        if (d <= 0) return;
        foreach (var el in o.Elementy)
        {
            if (el.Na == e1.Id)
            {
                double s = (odw1 ? 1 - el.T : el.T) * d1;
                el.T = s / d; if (odw1) el.Kier = -el.Kier;
            }
            else if (el.Na == e2.Id)
            {
                double s = d1 + (odw2 ? 1 - el.T : el.T) * d2;
                el.Na = e1.Id; el.T = s / d; if (odw2) el.Kier = -el.Kier;
            }
        }
        e1.A = odw1 ? e1.B : e1.A;
        e1.B = odw2 ? e2.A : e2.B;
        e1.Pkt = p1.Skip(1).Take(p1.Count - 2).Concat(new[] { new[] { w.P[0], w.P[1] } }).Concat(p2.Skip(1).Take(p2.Count - 2)).ToList();
        o.Odcinki.Remove(e2); o.Wezly.Remove(w);
        o.Przypiecia.RemoveAll(x => x.El == e2.Id || x.El == w.Id);
    }

    // ---- rzędy ----
    /// <summary>Przesunięcie rysunku na prowadnice obrazu wzorcowego; zwraca przesunięcie w pionie [j.].</summary>
    static int Rzedy(ObrObraz o, ObrObraz wzor, int g)
    {
        var wez = o.Wezly.ToDictionary(w => w.Id);
        var ys = new SortedSet<int>();
        foreach (var e in o.Odcinki)
        {
            if (!wez.TryGetValue(e.A, out var a) || !wez.TryGetValue(e.B, out var b)) continue;
            var pts = new List<int[]> { a.P }; pts.AddRange(e.Pkt); pts.Add(b.P);
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pts[i][1] == pts[i + 1][1] && pts[i][0] != pts[i + 1][0]) ys.Add(pts[i][1]);
        }
        if (ys.Count == 0) { o.Rzedy = new(wzor.Rzedy); return 0; }
        int pierwszy = wzor.Rzedy.Count > 0 ? wzor.Rzedy[0] : ys.Min;
        int dy = (pierwszy - ys.Min) / g * g;
        if (dy != 0)
        {
            foreach (var w in o.Wezly) w.P[1] += dy;
            foreach (var e in o.Odcinki) foreach (var p in e.Pkt) p[1] += dy;
            foreach (var el in o.Elementy) if (el.P is { Length: 2 }) el.P[1] += dy;
            if (o.RamkiBs != null) foreach (var r in o.RamkiBs) r.P[1] += dy;
        }
        o.Rzedy = ys.Select(y => y + dy).ToList();
        return dy;
    }

    static (int X, int Y) Zasieg(ObrObraz o)
    {
        int mx = 0, my = 0;
        foreach (var w in o.Wezly) { mx = Math.Max(mx, w.P[0]); my = Math.Max(my, w.P[1]); }
        foreach (var e in o.Odcinki) foreach (var p in e.Pkt) { mx = Math.Max(mx, p[0]); my = Math.Max(my, p[1]); }
        foreach (var el in o.Elementy.Where(e => e.P is { Length: 2 }))
        {
            mx = Math.Max(mx, el.P[0] + (el.Rozm is { Length: > 0 } r ? r[0] : 0));
            my = Math.Max(my, el.P[1] + (el.Rozm is { Length: > 1 } r2 ? r2[1] : 0));
        }
        return (mx, my);
    }
}
