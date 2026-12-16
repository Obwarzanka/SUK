// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Text.RegularExpressions;
using Ramie = Lcs.Jzh.ToryGry.Ramie;

namespace Lcs.Jzh;

/// <summary>
/// Dopasowanie pulpitu JZH do układu torów gry. Punktem wyjścia są zwrotnice dopasowane po numerze (albo już przypisane);
/// sąsiedztwo zwrotnic na pulpicie i w grze potwierdza je, wskazuje sprzeczne i dopasowuje zwrotnice o innej nazwie w grze.
/// Potem obwody: odcinki toru między dwiema zwrotnicami pulpitu ↔ obwody na drodze między tymi samymi zwrotnicami w grze.
/// Nic nie przypisuje – tylko uzupełnia <see cref="WierszGry"/> o propozycje i uwagi.
/// </summary>
sealed class DopasowanieTorow
{
    /// <summary>Tor pulpitu od ramienia zwrotnicy do następnej zwrotnicy, szlaku albo kozła.</summary>
    sealed record Lancuch(Kostka A, Kier WyjA, Kostka B, Kier WejB, List<Kostka> Kostki);

    readonly Uklad u;
    readonly ToryGry T;
    readonly List<WierszGry> zwr;
    readonly Dictionary<string, WierszGry> odc;
    readonly HashSet<string> dostepne;
    readonly List<Lancuch> lancuchy = new();
    readonly Dictionary<Kostka, string> gra = new();              // zwrotnica pulpitu → nazwa w grze
    readonly HashSet<string> wezlyUzyte = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<(Kostka, Kier), Ramie> ramiona = new();   // gałąź pulpitu → gałąź w grze (wynik z torów)
    static readonly Regex Polowka = new(@"^(.*\d)(ab|cd)$", RegexOptions.IgnoreCase);

    public DopasowanieTorow(Uklad u, ToryGry t, List<WierszGry> wiersze, IEnumerable<string> zwrotniceListy)
    {
        this.u = u; T = t;
        zwr = wiersze.Where(w => w.Rodzaj == RodzajGry.Zwrotnica).ToList();
        odc = wiersze.Where(w => w.Rodzaj == RodzajGry.Obwod).ToDictionary(w => w.Odcinek);
        dostepne = zwrotniceListy.Where(t.JestZwrotnica).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    static string WezelPulpitu(Kostka k) => Polowka.Match(k.Nazwa ?? "") is { Success: true } m ? m.Groups[1].Value : k.Nazwa;
    static bool TenSamKrzyzowy(Kostka a, Kostka b) => a != b && a.Nazwa != b.Nazwa && WezelPulpitu(a) == WezelPulpitu(b);

    public void Wykonaj()
    {
        foreach (var w in zwr)
            foreach (var a in new[] { w.K.Wsp, w.K.Plus, w.K.Minus }) lancuchy.Add(Idz(w.K, a));
        foreach (var w in zwr)
            if ((w.Obecny ?? w.Propozycja) is { } n && T.JestZwrotnica(n)) Przypnij(w.K, n);
        Wywnioskuj();
        Ocen();
        Obwody();
        SprawdzPlus();
    }

    void Przypnij(Kostka k, string n) { gra[k] = n; wezlyUzyte.Add(T.Wezel(n)); }

    Lancuch Idz(Kostka a, Kier wyj)
    {
        var l = new List<Kostka>();
        var (tu, w) = (a, wyj);
        for (int i = 0; i < 1000; i++)
        {
            if (u.Sasiad(tu, w) is not { } n) return new(a, wyj, null, default, l);
            if (n.K.Typ is TypKostki.Zwrotnica) return new(a, wyj, n.K, n.Wej, l);
            l.Add(n.K);
            if (n.K.Typ is TypKostki.Szlak or TypKostki.Koziol) return new(a, wyj, n.K, n.Wej, l);
            var d = Uklad.Wyjscia(n.K, n.Wej).ToList();
            if (d.Count != 1) return new(a, wyj, null, default, l);
            (tu, w) = (n.K, d[0]);
        }
        return new(a, wyj, null, default, l);
    }

    // ───────── zwrotnice ─────────

    /// <summary>Najbliższe przypisane zwrotnice (węzły gry) za ramieniem zwrotnicy pulpitu; przez nieprzypisane przechodzi dalej.</summary>
    HashSet<string> ZaRamieniem(Kostka k, Kier wyj)
    {
        var wynik = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byly = new HashSet<(Kostka, Kier)>();
        var stos = new Stack<(Kostka K, Kier Wyj, int Gl)>();
        stos.Push((k, wyj, 0));
        while (stos.TryPop(out var s))
        {
            if (!byly.Add((s.K, s.Wyj))) continue;
            var l = lancuchy.First(x => x.A == s.K && x.WyjA == s.Wyj);
            if (l.B?.Typ != TypKostki.Zwrotnica || l.B == k) continue;
            // druga połówka tego samego rozjazdu krzyżowego – węzeł wspólny, idź dalej
            if (gra.TryGetValue(l.B, out var g) && !TenSamKrzyzowy(l.B, k)) { wynik.Add(T.Wezel(g)); continue; }
            if (s.Gl < 4) foreach (var d in Uklad.Wyjscia(l.B, l.WejB)) stos.Push((l.B, d, s.Gl + 1));
        }
        return wynik;
    }

    /// <summary>Ile ramion zwrotnicy pulpitu ma w grze tego samego sąsiada, i ile dało się porównać.</summary>
    (int Zgodne, int Razem, string Rozne) Zgodnosc(Kostka k, string n)
    {
        var w = T.Wezel(n);
        var drogi = T.Drogi(w, x => wezlyUzyte.Contains(x) && !x.Equals(w, StringComparison.OrdinalIgnoreCase)).Where(d => d.Koniec != null).ToList();
        bool krzyz = T.JestKrzyzowy(n);
        int zg = 0, raz = 0;
        var rozne = new List<string>();
        foreach (var a in new[] { k.Wsp, k.Plus, k.Minus })
        {
            var p = ZaRamieniem(k, a);
            p.Remove(w);
            if (p.Count == 0) continue;
            var g = drogi.Where(d => krzyz || (d.Start == Ramie.Ostrze) == (a == k.Wsp)).Select(d => d.Koniec).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (g.Count == 0) continue;
            raz++;
            if (g.Overlaps(p)) zg++;
            else rozne.Add($"na pulpicie obok {string.Join(", ", p)}, w grze {string.Join(", ", g)}");
        }
        return (zg, raz, rozne.FirstOrDefault());
    }

    /// <summary>Zwrotnice bez dopasowania po numerze: jedyna wolna zwrotnica gry, której wszyscy sąsiedzi się zgadzają (co najmniej dwaj).</summary>
    void Wywnioskuj()
    {
        for (bool zmiana = true; zmiana;)
        {
            zmiana = false;
            foreach (var w in zwr.Where(w => !gra.ContainsKey(w.K)))
            {
                var kand = dostepne.Where(n => !wezlyUzyte.Contains(T.Wezel(n)) && !T.JestKrzyzowy(n))
                    .Select(n => (N: n, Z: Zgodnosc(w.K, n))).Where(x => x.Z.Zgodne >= 2 && x.Z.Zgodne == x.Z.Razem)
                    .OrderByDescending(x => x.Z.Zgodne).ToList();
                if (kand.Count == 0 || kand.Count > 1 && kand[1].Z.Zgodne == kand[0].Z.Zgodne) continue;
                Przypnij(w.K, kand[0].N);
                w.Propozycja = kand[0].N;
                w.Uwaga = null;   // „w grze nie ma numeru” – już nieaktualne
                PrzypisaniaGry.Dopisz(w, "inna nazwa w grze – dopasowana po sąsiednich zwrotnicach");
                zmiana = true;
            }
        }
        // za mało sąsiadów, żeby rozstrzygnąć – tylko podpowiedź
        foreach (var w in zwr.Where(w => !gra.ContainsKey(w.K)))
        {
            var kand = dostepne.Where(n => !wezlyUzyte.Contains(T.Wezel(n)) && !T.JestKrzyzowy(n) && Zgodnosc(w.K, n) is { Zgodne: > 0 } z && z.Zgodne == z.Razem).Take(4).ToList();
            if (kand.Count > 0) PrzypisaniaGry.Dopisz(w, "po sąsiedztwie możliwe: " + string.Join(", ", kand));
        }
    }

    void Ocen()
    {
        foreach (var w in zwr)
        {
            if (!gra.TryGetValue(w.K, out var n)) continue;
            var (zg, raz, rozne) = Zgodnosc(w.K, n);
            if (raz == 0) { w.Pewnosc = Pewnosc.Numer; continue; }
            w.Pewnosc = zg == raz ? Pewnosc.Tory : zg == 0 ? Pewnosc.Sprzeczne : Pewnosc.Czesciowe;
            if (zg < raz) PrzypisaniaGry.Dopisz(w, $"układ torów: zgodne ramiona {zg} z {raz} – {rozne}");
            if (w.Pewnosc != Pewnosc.Sprzeczne) continue;
            var lepsze = dostepne.Where(x => !x.Equals(n, StringComparison.OrdinalIgnoreCase) && !T.JestKrzyzowy(x) && Zgodnosc(w.K, x) is { Zgodne: >= 2 } z && z.Zgodne == z.Razem).Take(2).ToList();
            if (lepsze.Count == 1) PrzypisaniaGry.Dopisz(w, "po torach pasuje " + lepsze[0]);
        }
    }

    // ───────── obwody ─────────

    static bool Pasuje(Ramie r, bool ostrze) => r == Ramie.Dowolne || (r == Ramie.Ostrze) == ostrze;

    void Obwody()
    {
        var zeZwrotnica = u.P.Kostki.Where(k => k.Typ == TypKostki.Zwrotnica && k.Odcinek != null).Select(k => k.Odcinek).ToHashSet();
        var wynik = new Dictionary<string, List<string>>();
        var niepewne = new HashSet<string>();   // odcinki przy zwrotnicach, których układ torów nie potwierdza w całości
        bool Pewna(Kostka k) => k == null || !gra.ContainsKey(k) || zwr.First(w => w.K == k).Pewnosc == Pewnosc.Tory;

        // odcinki toru na drodze, bez odcinków zwrotnic (ich zajętość podaje zwrotnica)
        List<string> Odcinki(Lancuch l) => l.Kostki.Select(k => k.Odcinek).Where(o => !string.IsNullOrWhiteSpace(o) && !zeZwrotnica.Contains(o)).Distinct().ToList();

        void Zapisz(Lancuch l, IEnumerable<(string Odc, List<string> Obw)> pary)
        {
            foreach (var (o, ob) in pary)
                if (ob.Count > 0 && wynik.TryAdd(o, ob) && !(Pewna(l.A) && Pewna(l.B))) niepewne.Add(o);
        }

        // 1. między dwiema przypisanymi zwrotnicami
        var zrobione = new HashSet<(Kostka, Kier)>();
        var niejasne = new List<(Lancuch L, List<ToryGry.Droga> D)>();
        foreach (var l in lancuchy)
        {
            if (l.B?.Typ != TypKostki.Zwrotnica || TenSamKrzyzowy(l.A, l.B) || zrobione.Contains((l.B, l.WejB))) continue;
            if (!gra.TryGetValue(l.A, out var ga) || !gra.TryGetValue(l.B, out var gb)) continue;
            zrobione.Add((l.A, l.WyjA));
            string wa = T.Wezel(ga), wb = T.Wezel(gb);
            var d = T.Drogi(wa, wezlyUzyte.Contains)
                .Where(x => string.Equals(x.Koniec, wb, StringComparison.OrdinalIgnoreCase) && Pasuje(x.Start, l.WyjA == l.A.Wsp) && Pasuje(x.KoniecRamie, l.WejB == l.B.Wsp))
                .OrderBy(x => x.Posrednie).ThenBy(x => x.Dlugosc).ToList();
            if (d.Count == 0) continue;
            if (d.Count > 1 && d[1].Posrednie == d[0].Posrednie) { niejasne.Add((l, d)); continue; }
            Przyjmij(l, d[0]);
        }
        // dwa tory równoległe między tymi samymi zwrotnicami: ta droga, której gałęzie nie są zajęte, a potem „+” do „+”
        foreach (var (l, d) in niejasne)
        {
            var wolne = d.Where(x => Wolna(l.A, l.WyjA, x.Start) && Wolna(l.B, l.WejB, x.KoniecRamie)).ToList();
            if (wolne.Count > 1) wolne = wolne.Where(x => x.Start == WgPlusa(l.A, l.WyjA) && x.KoniecRamie == WgPlusa(l.B, l.WejB)).ToList();
            if (wolne.Count == 1) Przyjmij(l, wolne[0]);
        }

        void Przyjmij(Lancuch l, ToryGry.Droga d)
        {
            if (d.Start != Ramie.Dowolne) ramiona[(l.A, l.WyjA)] = d.Start;
            if (d.KoniecRamie != Ramie.Dowolne) ramiona[(l.B, l.WejB)] = d.KoniecRamie;
            var o = Odcinki(l);
            var ob = d.Obwody;
            // cały tor w obwodzie zwrotnicy (np. zwrotnica bez własnej izolacji leży w obwodzie toru „it…”)
            if (ob.Count == 0) ob = T.ObwodyWezla(T.Wezel(gra[l.A])).Concat(T.ObwodyWezla(T.Wezel(gra[l.B]))).Where(Torowy).Distinct().ToList();
            Zapisz(l, Wyrownaj(o, ob));
        }

        // 2. od zwrotnicy do szlaku, kozła albo zwrotnicy bez obiektu gry
        foreach (var l in lancuchy)
        {
            if (!gra.TryGetValue(l.A, out var ga) || l.B != null && l.B.Typ == TypKostki.Zwrotnica && gra.ContainsKey(l.B)) continue;
            var o = Odcinki(l).Where(x => !wynik.ContainsKey(x)).ToList();
            if (o.Count == 0) continue;
            var d = T.Drogi(T.Wezel(ga), _ => true, 0).Where(x => Pasuje(x.Start, l.WyjA == l.A.Wsp) && Wolna(l.A, l.WyjA, x.Start)).ToList();
            if (d.Count > 1) d = d.Where(x => x.Start == Ramie.Dowolne || x.Start == WgPlusa(l.A, l.WyjA)).ToList();
            if (d.Count != 1) continue;
            // szlak: pulpit kończy się na pierwszym obwodzie szlaku, w grze tor biegnie dalej
            Zapisz(l, l.B?.Typ == TypKostki.Szlak && d[0].Obwody.Count > o.Count
                ? o.Select((x, i) => (x, new List<string> { d[0].Obwody[i] }))
                : Wyrownaj(o, d[0].Obwody));
        }

        foreach (var (o, ob) in wynik)
        {
            if (!odc.TryGetValue(o, out var w)) continue;
            var nowe = string.Join(", ", ob);
            if (w.Propozycja != null && !ob.Contains(w.Propozycja, StringComparer.OrdinalIgnoreCase))
            {
                PrzypisaniaGry.Dopisz(w, $"po torach wychodzi {nowe}, po numerze {w.Propozycja}");
                w.Pewnosc = Pewnosc.Sprzeczne;
                continue;
            }
            w.Uwaga = null;
            w.Propozycja = nowe;
            w.Pewnosc = niepewne.Contains(o) ? Pewnosc.Czesciowe : Pewnosc.Tory;
            if (w.Pewnosc == Pewnosc.Czesciowe) PrzypisaniaGry.Dopisz(w, "sąsiednia zwrotnica nie w pełni zgodna z układem torów gry");
            if (w.Obecny != null && !PrzypisaniaGry.TeSame(w.Obecny, nowe)) PrzypisaniaGry.Dopisz(w, "po torach wychodzi inny obwód niż przypisany");
        }
        // zwrotnica bez własnej izolacji: leży w obwodzie toru, więc zajętość odcinka podaje ten obwód
        foreach (var g in zwr.Where(w => w.K.Odcinek != null && gra.ContainsKey(w.K)).GroupBy(w => w.K.Odcinek))
        {
            if (!odc.TryGetValue(g.Key, out var w) || w.Propozycja != null) continue;
            var ob = g.SelectMany(x => T.ObwodyWezla(T.Wezel(gra[x.K]))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (ob.Count == 0 || !ob.All(Torowy)) continue;
            w.Uwaga = null;
            w.Propozycja = string.Join(", ", ob);
            w.Pewnosc = Pewnosc.Tory;
            PrzypisaniaGry.Dopisz(w, "zwrotnica leży w obwodzie toru");
        }
    }

    static bool Torowy(string o) => o[(o.LastIndexOf('_') + 1)..].StartsWith("it", StringComparison.OrdinalIgnoreCase) && !WspolnyZwrotnic.IsMatch(o);

    /// <summary>„…it8/9” – wspólny obwód zwrotnic 8 i 9, mimo „it” w nazwie.</summary>
    static readonly Regex WspolnyZwrotnic = new(@"\d/\d", RegexOptions.Compiled);

    bool Wolna(Kostka k, Kier a, Ramie r) =>
        r == Ramie.Dowolne || !ramiona.Any(x => x.Key.Item1 == k && (x.Key.Item2 == a ? x.Value != r : x.Value == r));

    /// <summary>Gałąź gry odpowiadająca gałęzi pulpitu według „+” iglicy.</summary>
    Ramie WgPlusa(Kostka k, Kier a)
    {
        if (a == k.Wsp) return Ramie.Ostrze;
        bool plus = (a == k.Plus) ^ k.GraOdwrotnie;
        return plus ^ T[gra[k]].PlusBok ? Ramie.Wprost : Ramie.Bok;
    }

    /// <summary>
    /// Odcinki pulpitu ↔ obwody gry wzdłuż tej samej drogi. Najpierw pary o tym samym numerze, między nimi – po kolei, gdy liczba się
    /// zgadza; jeden odcinek na kilku obwodach dostaje wszystkie, kilka odcinków na jednym obwodzie – ten sam. Reszta bez propozycji.
    /// </summary>
    static IEnumerable<(string, List<string>)> Wyrownaj(List<string> o, List<string> ob)
    {
        if (o.Count == 0 || ob.Count == 0) return Array.Empty<(string, List<string>)>();
        if (o.Count == ob.Count) return o.Select((x, i) => (x, new List<string> { ob[i] }));
        if (o.Count == 1) return new[] { (o[0], ob) };
        if (ob.Count == 1) return o.Select(x => (x, ob));
        for (int i = 0; i < o.Count; i++)
        {
            int j = ob.FindIndex(x => x.EndsWith("_it" + o[i], StringComparison.OrdinalIgnoreCase));
            if (j < 0) continue;
            // obwody przed pierwszym i za ostatnim odcinkiem należą do tego odcinka
            int od = i == 0 ? 0 : j, po = i == o.Count - 1 ? ob.Count - 1 : j;
            return Wyrownaj(o.Take(i).ToList(), ob.Take(od).ToList())
                .Append((o[i], ob.GetRange(od, po - od + 1)))
                .Concat(Wyrownaj(o.Skip(i + 1).ToList(), ob.Skip(po + 1).ToList()));
        }
        return Array.Empty<(string, List<string>)>();
    }

    /// <summary>„+” na pulpicie i w grze na tej samej gałęzi (polecenia do gry idą jako Plus / Minus).</summary>
    void SprawdzPlus()
    {
        foreach (var w in zwr)
        {
            if (!gra.TryGetValue(w.K, out var n) || T.JestKrzyzowy(n) || w.Pewnosc != Pewnosc.Tory) continue;
            foreach (var a in new[] { w.K.Plus, w.K.Minus })
                if (ramiona.TryGetValue((w.K, a), out var r) && r != WgPlusa(w.K, a))
                {
                    PrzypisaniaGry.Dopisz(w, "„+” w grze jest na drugiej gałęzi – zamień „+” z „−” albo zaznacz odwrotne położenie w grze");
                    break;
                }
        }
    }
}
