// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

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
        if (k.KoniecToru == wyj) return null;
        var n = At(k.X + wyj.Dx(), k.Y + wyj.Dy());
        var w = wyj.Przeciwny();
        if (n == null || !n.JestTorem || !n.Punkty().Contains(w)) return null;
        if (n.Typ is TypKostki.Szlak or TypKostki.Koziol && w == n.Kierunek) return null;
        if (n.KoniecToru == w) return null;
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
                    if (FunkcjeBlokady.ZLicznikiem.Contains(k.Rozkaz))
                    {
                        if (P.BlokadaDla(k.Nazwa) is not { } bl) B(k, $"licznik {k.Rozkaz}: {(string.IsNullOrWhiteSpace(k.Nazwa) ? "podaj nazwę szlaku" : $"szlak „{k.Nazwa}” nie ma blokady")}");
                        else if (!FunkcjeBlokady.DlaTypu(bl.Typ).Contains(k.Rozkaz)) B(k, $"licznik {k.Rozkaz} nie pasuje do blokady szlaku {bl.Szlak} ({FunkcjeBlokady.Opis(bl.Typ)})");
                    }
                    else if (!string.IsNullOrWhiteSpace(k.Nazwa) && !P.Kostki.Any(o => o.JestSemaforem && string.Equals(o.Nazwa, k.Nazwa, StringComparison.OrdinalIgnoreCase)))
                        B(k, $"licznik: nie ma semafora „{k.Nazwa}”");
                    continue;
                case TypKostki.PrzyciskBlokady:
                case TypKostki.LampkaBlokady:
                {
                    bool prz = k.Typ == TypKostki.PrzyciskBlokady;
                    var co = prz ? "przycisk blokady" : "lampka blokady";
                    if (!(prz ? FunkcjeBlokady.Przyciski : FunkcjeBlokady.Lampki).Any(f => f.Kod == k.Rozkaz)) B(k, $"{co} bez znanej funkcji „{k.Rozkaz}”");
                    else if (string.IsNullOrWhiteSpace(k.Szlak)) B(k, $"{co} {Rozkazy.Napis(k.Rozkaz)} bez szlaku");
                    else if (P.BlokadaDla(k.Szlak) is not { Typ: not TypBlokady.Brak } bl) B(k, $"{co} {Rozkazy.Napis(k.Rozkaz)}: szlak „{k.Szlak}” nie ma blokady (przycisk Blokady…)");
                    else if (bl.Typ != TypBlokady.Jzb111 && !(prz ? FunkcjeBlokady.DlaTypu(bl.Typ) : FunkcjeBlokady.LampkiTypu(bl.Typ)).Contains(k.Rozkaz))
                        B(k, $"{co} {Rozkazy.Napis(k.Rozkaz)} nie pasuje do blokady szlaku {bl.Szlak} ({FunkcjeBlokady.Opis(bl.Typ)})");
                    continue;
                }
                case TypKostki.Napis:
                    if (string.IsNullOrWhiteSpace(k.Tekst)) Uw(k, "pusty napis");
                    continue;
                case TypKostki.Peron:
                    if (k.Szerokosc < 1) Uw(k, "peron bez szerokości (przyjęto 1 kostkę)");
                    continue;
                case TypKostki.Amperomierz:
                    if (k.Pola().Any(f => f.X >= P.Kolumny || f.Y >= P.Wiersze)) Uw(k, "amperomierz wystaje poza pulpit");
                    if (k.Pola().Skip(1).Select(f => At(f.X, f.Y)).FirstOrDefault(o => o != null) is { } pod) Uw(k, $"amperomierz zakrywa kostkę [{pod.X},{pod.Y}]");
                    continue;
                case TypKostki.Rejon:
                {
                    if (string.IsNullOrWhiteSpace(k.Nazwa)) B(k, "rejon manewrowy bez nazwy");
                    else if (nazwy.TryGetValue(k.Nazwa.Trim(), out var inna)) B(k, $"nazwa „{k.Nazwa}” powtarza się (też [{inna.X},{inna.Y}])");
                    else nazwy[k.Nazwa.Trim()] = k;
                    var zwr = P.Kostki.Where(o => o.Typ == TypKostki.Zwrotnica).Select(o => o.Nazwa).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (k.RejonZwrotnice is not { Count: > 0 }) B(k, "rejon manewrowy bez zwrotnic");
                    foreach (var n in k.RejonZwrotnice ?? new()) if (!zwr.Contains(n)) B(k, $"rejon: nie ma zwrotnicy „{n}”");
                    foreach (var o in k.RejonOchrona ?? new())
                    {
                        if (!ParsujOchrone(o, out var n, out _)) B(k, $"rejon: ochrona „{o}” – zapis nazwa+ albo nazwa-");
                        else if (!zwr.Contains(n)) B(k, $"rejon: nie ma zwrotnicy ochronnej „{n}”");
                        else if (k.RejonZwrotnice?.Contains(n, StringComparer.OrdinalIgnoreCase) == true) B(k, $"rejon: zwrotnica {n} jest i w rejonie, i na granicy");
                    }
                    continue;
                }
            }

            if (k.Typ == TypKostki.Zwrotnica)
            {
                if (new[] { k.Wsp, k.Plus, k.Minus }.Distinct().Count() != 3) B(k, "zwrotnica musi mieć trzy różne końce (wspólny, plus, minus)");
                if (!string.IsNullOrWhiteSpace(k.Sprzezona))
                {
                    var q = P.Kostki.FirstOrDefault(o => o.Typ == TypKostki.Zwrotnica && string.Equals(o.Nazwa, k.Sprzezona, StringComparison.OrdinalIgnoreCase));
                    if (q == null) B(k, $"zwrotnica sprzężona „{k.Sprzezona}” nie istnieje");
                    else if (q == k) B(k, "zwrotnica sprzężona sama ze sobą");
                    else if (!string.Equals(q.Sprzezona, k.Nazwa, StringComparison.OrdinalIgnoreCase)) B(k, $"sprzężenie niewzajemne: {q.Nazwa} nie jest sprzężona z {k.Nazwa}");
                    else if (q.SprzezonaOdwrotnie != k.SprzezonaOdwrotnie) B(k, $"sprzężenie z {q.Nazwa}: położenia przeciwne ustawione tylko przy jednej zwrotnicy");
                }
            }
            else if (!k.ParyK().Any()) B(k, "kostka bez toru");

            if (k.Typ is TypKostki.Sygnalizator or TypKostki.Szlak or TypKostki.Koziol or TypKostki.StrzalkiBlokady)
            {
                if (k.ParyK().Count() != 1) B(k, "sygnalizator, szlak, kozioł i strzałki blokady leżą na jednym torze (jedna para punktów)");
                if (!k.Punkty().Contains(k.Kierunek)) B(k, "kierunek poza torem kostki");
            }
            if (k.Typ == TypKostki.StrzalkiBlokady)
            {
                if (string.IsNullOrWhiteSpace(k.Szlak)) B(k, "stan blokady bez szlaku");
                else if (P.BlokadaDla(k.Szlak) is not { Typ: not TypBlokady.Brak }) B(k, $"stan blokady: szlak „{k.Szlak}” nie ma blokady (przycisk Blokady…)");
            }
            if (k.Powtarzacze is { Count: > 0 } powt)
            {
                if (!k.MiejsceNaPowtarzacz) B(k, "powtarzacz sygnalizatora sąsiada może stać tylko przy kostce z jednym torem (tor albo stan blokady)");
                foreach (var p in powt)
                {
                    if (string.IsNullOrWhiteSpace(p.Nazwa)) B(k, "powtarzacz sygnalizatora sąsiada bez nazwy");
                    if (!k.Punkty().Contains(p.Kierunek)) B(k, $"powtarzacz {p.Nazwa}: kierunek poza torem kostki");
                    if (p.Kierunek == Kier.W && !string.IsNullOrWhiteSpace(k.Tekst)) Uw(k, $"powtarzacz {p.Nazwa} nachodzi na podpis „{k.Tekst}” nad torem");
                }
                if (powt.GroupBy(p => p.Kierunek).Any(g => g.Count() > 1)) B(k, "dwa powtarzacze sąsiada dla tego samego kierunku jazdy");
            }
            if (string.IsNullOrWhiteSpace(k.Odcinek)) B(k, "tor bez odcinka izolowanego");
            if (k.KoniecToru is { } kt && !k.Punkty().Contains(kt)) B(k, "wolny koniec toru poza torem kostki");
            if (!string.IsNullOrWhiteSpace(k.Odcinek2) && !k.DwaOdcinki) B(k, "drugi odcinek można podać tylko dla kostki toru");
            if (k.DwieSzczeliny && !(P.Blokady ?? new()).Any(b => b.Odstepy is { } o && o.IndexOf(k.Odcinek) is >= 0 and var i && o.IndexOf(k.Odcinek2) is >= 0 and var j && Math.Abs(i - j) == 1))
                B(k, $"dwa odcinki na jednym torze ({k.Odcinek}, {k.Odcinek2}) – tylko dla sąsiednich odstępów blokady samoczynnej");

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
                if (k.KoniecToru == p) continue;
                if (Sasiad(k, p) == null) B(k, $"wyjście {p.Opis()} bez połączenia – dołóż tor, kozioł albo szlak");
            }
        }

        // odcinek w kilku rozłącznych miejscach – np. zwrotnica 104 i tor 104 nazwane tak samo
        foreach (var g in P.Kostki.Where(k => k.JestTorem).SelectMany(k => (k.DwaOdcinki ? new[] { k.Odcinek, k.Odcinek2 } : new[] { k.Odcinek }).Distinct().Select(o => (Odc: o, K: k)))
                     .Where(x => !string.IsNullOrWhiteSpace(x.Odc)).GroupBy(x => x.Odc, x => x.K))
        {
            var zbior = g.ToHashSet();
            var start = g.OrderBy(k => k.Y).ThenBy(k => k.X).First();
            var stos = new Stack<Kostka>(new[] { start });
            zbior.Remove(start);
            while (stos.TryPop(out var k))
                foreach (var p in k.Punkty().Where(p => k.OdcinekPunktu(p) == g.Key))
                    if (Sasiad(k, p) is { } n && n.K.OdcinekPunktu(n.Wej) == g.Key && zbior.Remove(n.K)) stos.Push(n.K);
            if (zbior.OrderBy(k => k.Y).ThenBy(k => k.X).FirstOrDefault() is { } inna)
                Uw(inna, $"odcinek „{g.Key}” leży w kilku rozłącznych miejscach (też [{start.X},{start.Y}]) – zajętość i utwierdzenie będą wspólne");
        }

        SprawdzBlokady(wynik);

        if (P.Kostki.Any(k => k.Typ == TypKostki.Przycisk && (k.Rozkaz is Rozkazy.Sz or Rozkazy.NSz)) && SemaforyBezLicznika() is { Count: > 0 } bezSz)
            wynik.Add($"uwaga: semafory bez licznika Sz: {string.Join(", ", bezSz)}");

        // przypisania do gry
        foreach (var g in P.Kostki.Where(k => k.Typ is TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak && !string.IsNullOrWhiteSpace(k.ObiektGry))
                     .GroupBy(k => k.ObiektGry.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            B(g.Last(), $"obiekt gry „{g.Key}” przypisany kilka razy: {string.Join(", ", g.Select(k => k.Opis))}");
        var odcinki = P.Kostki.Where(k => k.JestTorem).SelectMany(k => new[] { k.Odcinek, k.Odcinek2 }).Where(o => o != null).ToHashSet();
        foreach (var o in (P.OdcinkiGry ?? new()).Keys.Where(o => !odcinki.Contains(o)))
            wynik.Add($"uwaga: obwody gry przypisane do odcinka „{o}”, którego nie ma na pulpicie");

        foreach (var k in P.Kostki.Where(k => k.Typ == TypKostki.Przycisk && !string.IsNullOrWhiteSpace(k.KolorPrzycisku)))
            if (Rozkazy.KolorWgWytycznych(k.Rozkaz) is { } w && !string.Equals(w.Hex, k.KolorPrzycisku, StringComparison.OrdinalIgnoreCase))
                B(k, $"przycisk {Rozkazy.Napis(k.Rozkaz)} ma kolor {k.KolorPrzycisku}, a wg wytycznych: {w.Opis}");

        foreach (var (kod, _) in new[] { (Rozkazy.P, ""), (Rozkazy.M, ""), (Rozkazy.Plus, ""), (Rozkazy.Minus, ""), (Rozkazy.Zw, ""), (Rozkazy.Zcz, "") })
            if (!P.Kostki.Any(k => k.Typ == TypKostki.Przycisk && k.Rozkaz == kod))
                wynik.Add($"uwaga: brak przycisku rozkazu {Rozkazy.Napis(kod)}");
        return wynik;
    }

    void SprawdzBlokady(List<string> wynik)
    {
        var szlaki = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var odcinki = P.Kostki.Where(k => k.JestTorem).SelectMany(k => new[] { k.Odcinek, k.Odcinek2 }).Where(o => o != null).ToHashSet();
        foreach (var b in P.Blokady ?? new())
        {
            void Bl(string t) => wynik.Add($"błąd: blokada szlaku {b.Szlak}: {t}");
            void Uw(string t) => wynik.Add($"uwaga: blokada szlaku {b.Szlak}: {t}");
            if (!P.Kostki.Any(k => k.Typ == TypKostki.Szlak && string.Equals(k.Nazwa, b.Szlak, StringComparison.OrdinalIgnoreCase))) { Bl("nie ma szlaku o tej nazwie"); continue; }
            if (!szlaki.Add(b.Szlak)) { Bl("wpisana drugi raz"); continue; }
            if (b.Typ == TypBlokady.Brak) continue;
            if (b.Typ == TypBlokady.Jzb111) { Uw("JZB-111 nie ma jeszcze logiki – szlak działa bez blokady"); continue; }
            bool jedno = b.Typ is TypBlokady.C1 or TypBlokady.Sbl1, pbl = b.Typ is TypBlokady.C or TypBlokady.C1 or TypBlokady.Eap;
            if (jedno && b.Kierunek == KierBlokady.Brak) Bl("blokada jednokierunkowa – podaj kierunek");
            bool wyjazd = !jedno || b.Kierunek != KierBlokady.Przyjazd, przyjazd = !jedno || b.Kierunek == KierBlokady.Przyjazd;

            var wj = P.Kostki.FirstOrDefault(k => k.JestSemaforem && string.Equals(k.Nazwa, b.SemaforWjazdowy, StringComparison.OrdinalIgnoreCase));
            if (wj == null && !string.IsNullOrWhiteSpace(b.SemaforWjazdowy)) Bl($"nie ma semafora „{b.SemaforWjazdowy}”");
            else if (wj == null && przyjazd)
            {
                if (pbl) Bl("podaj semafor wjazdowy – bez niego Ko będzie niemożliwe"); else Uw("bez semafora wjazdowego nie będzie pociągów ze szlaku");
            }
            if (!string.IsNullOrWhiteSpace(b.OdcinekZaWjazdem) && !odcinki.Contains(b.OdcinekZaWjazdem)) Bl($"nie ma odcinka „{b.OdcinekZaWjazdem}” (stwierdzenie wjazdu)");
            foreach (var o in b.Odstepy ?? new()) if (!odcinki.Contains(o)) Bl($"nie ma odstępu „{o}”");
            if (!pbl)
            {
                if (b.Odstepy is not { Count: > 0 }) Bl("blokada samoczynna bez odstępów");
                else if (wj != null && wj.Odcinek != b.Odstepy[0]) Uw($"pierwszy odstęp ({b.Odstepy[0]}) to nie odcinek przed semaforem {wj.Nazwa} ({wj.Odcinek}) – odstępy podaje się od stacji");
            }

            bool Jest(string f) => P.Kostki.Any(k => k.Typ == TypKostki.PrzyciskBlokady && k.Rozkaz == f && string.Equals(k.Szlak, b.Szlak, StringComparison.OrdinalIgnoreCase) || k.Typ == TypKostki.Przycisk && k.Rozkaz == f);
            var potrzebne = b.Typ switch
            {
                TypBlokady.C or TypBlokady.C1 => new[] { wyjazd && !b.PoSamoczynne ? FunkcjeBlokady.Po : null, przyjazd ? FunkcjeBlokady.Ko : null, jedno ? null : FunkcjeBlokady.Poz, wyjazd ? FunkcjeBlokady.dPo : null, przyjazd ? FunkcjeBlokady.dKo : null },
                TypBlokady.Eap => new[] { FunkcjeBlokady.Wbl, FunkcjeBlokady.Poz, FunkcjeBlokady.Ko, FunkcjeBlokady.dPo, FunkcjeBlokady.dKo },
                TypBlokady.Eac => new[] { FunkcjeBlokady.Wbl, FunkcjeBlokady.Pzk, FunkcjeBlokady.Zwbl },
                _ => Array.Empty<string>(),
            };
            var brak = potrzebne.Where(f => f != null && !Jest(f)).ToList();
            if (brak.Count > 0) Uw($"brak przycisków: {string.Join(", ", brak)}");
            bool stan = P.Kostki.Any(k => k.Typ == TypKostki.StrzalkiBlokady && string.Equals(k.Szlak, b.Szlak, StringComparison.OrdinalIgnoreCase));
            bool Lampka(string f) => P.Kostki.Any(k => k.Typ == TypKostki.LampkaBlokady && k.Rozkaz == f && string.Equals(k.Szlak, b.Szlak, StringComparison.OrdinalIgnoreCase));
            if (b.Typ is TypBlokady.C or TypBlokady.C1 && wyjazd && !Lampka(FunkcjeBlokady.Pwl)) Uw("brak lampki Pwl");
            if (!stan && !FunkcjeBlokady.LampkiTypu(b.Typ).Any(f => f != FunkcjeBlokady.Pwl && Lampka(f))) Uw("stanu blokady nie widać na pulpicie (kostka strzałek / bloków albo lampki)");
            // grupowy przycisk Wbl, Zwbl… może być wspólny dla wielu szlaków, liczniki są osobne
            foreach (var f in FunkcjeBlokady.ZLicznikiem.Where(f => FunkcjeBlokady.DlaTypu(b.Typ).Contains(f) && Jest(f)))
                if (!P.Kostki.Any(k => k.Typ == TypKostki.Licznik && k.Rozkaz == f && string.Equals(k.Nazwa, b.Szlak, StringComparison.OrdinalIgnoreCase)))
                    Uw($"przycisk {f} bez licznika");
        }
    }

    /// <summary>Semafory, które nie mają własnego licznika Sz.</summary>
    public List<string> SemaforyBezLicznika() => P.Kostki.Where(s => s.JestSemaforem && !string.IsNullOrWhiteSpace(s.Nazwa) &&
        !P.Kostki.Any(k => k.Typ == TypKostki.Licznik && k.Rozkaz == Rozkazy.Sz && string.Equals(k.Nazwa?.Trim(), s.Nazwa.Trim(), StringComparison.OrdinalIgnoreCase))).Select(s => s.Nazwa.Trim()).ToList();

    /// <summary>Zapis zwrotnicy ochronnej rejonu: „nazwa+” albo „nazwa-” (też „−”).</summary>
    public static bool ParsujOchrone(string s, out string nazwa, out bool minus)
    {
        nazwa = null; minus = false;
        s = s?.Trim();
        if (string.IsNullOrEmpty(s) || s.Length < 2) return false;
        char z = s[^1];
        if (z != '+' && z != '-' && z != '−') return false;
        minus = z != '+';
        nazwa = s[..^1].Trim();
        return nazwa.Length > 0;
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
