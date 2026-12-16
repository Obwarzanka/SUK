// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

/// <summary>Stan modułu w podglądzie (kolor). Kolejność nie ma znaczenia.</summary>
public enum FazaModulu
{
    Spoczynek,
    /// <summary>Wciśnięty przycisk początku: sygnał dochodzi do modułu; wciśnięty także koniec: moduł leży na wyznaczonej drodze.</summary>
    Sygnal,
    /// <summary>Przebieg wybrany, zwrotnice się przekładają – jeszcze bez sygnału zezwalającego.</summary>
    Nastawianie,
    Utwierdzony,
    Ochrona,
    /// <summary>Odcinek zajęty, usterka, zamknięcie (STOP) albo obsługa lokalna.</summary>
    Przeszkoda,
}

/// <summary>
/// Opis działania modułów do podglądu: tylko odczyt stanu zależności i wciśniętych przycisków adresowych.
/// Moduły i kolejność działania wg BSK (srk_izh111); nie zmienia niczego w <see cref="Zaleznosci"/>.
/// </summary>
public sealed class ModulyStan
{
    public readonly Zaleznosci Z;
    Kostka a, b;
    /// <summary>Moduły, do których dochodzi sygnał z modułu początkowego; true – mogą być końcem przebiegu.</summary>
    readonly Dictionary<Kostka, bool> zasieg = new();
    readonly HashSet<Kostka> droga = new();

    public ModulyStan(Zaleznosci z) => Z = z;

    /// <summary>Kostka odpowiada modułowi (albo końcowi przebiegu: szlak, kozioł z przyciskiem).</summary>
    public static bool JestModulem(Kostka k) => k != null &&
        (k.Typ is TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak || k.Typ == TypKostki.Koziol && k.PrzyciskAdresowy || JestSkrzyzowaniem(k));

    static bool JestSkrzyzowaniem(Kostka k) => k.Typ == TypKostki.Tor && k.ParyK().Count() > 1 && !k.DwaOdcinki; // dwa osobne łuki to nie skrzyżowanie

    /// <summary>Symbol modułu wg BSK. Szlak: moduł powiązania z blokadą – MBL (typ C), LBL (JZB-111); przy innych blokadach i bez blokady nie ma modułu.</summary>
    public string Symbol(Kostka k) => k.Typ switch
    {
        TypKostki.Zwrotnica => "CVL",
        TypKostki.Sygnalizator => k.Rodzaj switch { RodzajSyg.SemaforWjazdowy => "HSLF", RodzajSyg.SemaforWyjazdowy => "HSL", _ => "DSL" },
        TypKostki.Szlak => Z.P.BlokadaDla(k.Nazwa)?.Typ switch { TypBlokady.C or TypBlokady.C1 => "MBL", TypBlokady.Jzb111 => "LBL", _ => "szlak" },
        TypKostki.Koziol => "kozioł",
        _ => "SKL",
    };

    /// <summary>Wciśnięte przyciski adresowe. Droga liczona tylko przy zmianie przycisków.</summary>
    public void Adresy(Kostka poczatek, Kostka koniec)
    {
        if (poczatek?.Typ != TypKostki.Sygnalizator) poczatek = koniec = null;
        if (poczatek == a && koniec == b) return;
        a = poczatek;
        b = koniec;
        zasieg.Clear();
        droga.Clear();
        if (a == null) return;
        if (b == null) { LiczZasieg(); return; }
        bool man = !a.JestSemaforem || !(b.JestSemaforem || b.Typ == TypKostki.Szlak);
        var d = Z.WybierzDroge(a, man, Z.Szukaj(a, b, man));
        if (d == null) return;
        droga.Add(a);
        foreach (var kr in d) droga.Add(kr.K);
    }

    void LiczZasieg()
    {
        bool poc = a.JestSemaforem, man = !poc || a.Manewrowy;
        zasieg[a] = false;
        var kol = new Queue<(Kostka K, Kier Wej)>();
        var byly = new HashSet<(Kostka, Kier)>();
        if (Z.U.Sasiad(a, a.Kierunek) is { } s) kol.Enqueue(s);
        while (kol.TryDequeue(out var x))
        {
            if (!byly.Add(x)) continue;
            var k = x.K;
            bool wKierunku = k.Typ == TypKostki.Sygnalizator && k.Kierunek != x.Wej;
            bool koniec = wKierunku && (k.JestSemaforem || man) || k.Typ == TypKostki.Szlak && poc || k.Typ == TypKostki.Koziol && k.PrzyciskAdresowy && man;
            zasieg[k] = koniec || zasieg.GetValueOrDefault(k);
            if (!poc && wKierunku && k.JestSemaforem && !k.Manewrowy) continue;
            foreach (var w in Uklad.Wyjscia(k, x.Wej))
                if (Z.U.Sasiad(k, w) is { } n) kol.Enqueue(n);
        }
    }

    /// <summary>Wiersze opisu stanu modułu i faza (kolor).</summary>
    public (FazaModulu Faza, List<string> Opis) Stan(Kostka k)
    {
        var t = new List<string>();
        var f = FazaModulu.Spoczynek;
        // pierwszy ustawiony stan daje kolor, następne tylko dopisują opis
        void D(FazaModulu x, string s) { if (f == FazaModulu.Spoczynek) f = x; t.Add(s); }

        var odc = Z.Odc(k);
        if (k.Typ == TypKostki.Zwrotnica)
        {
            var z = Z.Zwrotnice[k];
            if (z.Rozpruta) D(FazaModulu.Przeszkoda, "rozpruta");
            if (z.BrakKontroli) D(FazaModulu.Przeszkoda, "brak kontroli położenia");
            if (z.Uziemienie) D(FazaModulu.Przeszkoda, "zwarcie doziemne");
            if (odc?.Zajety == true) D(FazaModulu.Przeszkoda, $"odcinek {odc.Nazwa} zajęty");
            if (z.Cel is { } cel) D(FazaModulu.Nastawianie, $"przekłada się na {Zaleznosci.Zn(cel)}");
            if (z.Przebieg is { } r) D(FazaPrzebiegu(r), $"w drodze przebiegu {r.Opis}{Dopisek(r)}");
            foreach (var o in z.Ochrona)
                foreach (var x in o.Ochr.Where(x => x.Z == z && x.Dla.Przebieg == o))
                    D(FazaModulu.Ochrona, $"ochrona boczna zwrotnicy {x.Dla.Nazwa} w położeniu {Zaleznosci.Zn(x.P)} ({o.Opis})");
            if (z.Lokalna) D(FazaModulu.Przeszkoda, "obsługa lokalna");
            if (z.Zamknieta) D(FazaModulu.Przeszkoda, "zamknięta (STOP)");
            if (z.OchronaRejonu.Count > 0) D(FazaModulu.Ochrona, "położenie ochronne rejonu " + string.Join(", ", z.OchronaRejonu.Select(x => x.Nazwa)));
        }
        else if (k.Typ == TypKostki.Sygnalizator)
        {
            var s = Z.Sygnalizatory[k];
            if (s.Zamkniety) D(FazaModulu.Przeszkoda, "zamknięty (STOP)");
            if (s.ZarowkaStoj) D(FazaModulu.Przeszkoda, "przepalona żarówka światła Stój");
            foreach (var r in Z.Przebiegi)
            {
                int i = r.Sygnaly.FindIndex(x => x.S == s);
                // sygnalizator przestaje być czynny w przebiegu, gdy pociąg wjechał na pierwszy odcinek za nim
                if (i >= 0 && !(r.Odcinki.Count > r.Sygnaly[i].Od && r.Przejechany[r.Sygnaly[i].Od] && s.Sygnal == Syg.Stoj))
                    D(FazaPrzebiegu(r), (i == 0 ? "początek przebiegu " : "pośredni w przebiegu ") + r.Opis + Dopisek(r));
                if (r.Koniec == k) D(FazaPrzebiegu(r), $"koniec przebiegu {r.Opis}{Dopisek(r)}");
                foreach (var x in r.OchrSyg.Where(x => x.S == s && x.Dla.Przebieg == r))
                    D(FazaModulu.Ochrona, $"sygnałem Stój chroni zwrotnicę {x.Dla.Nazwa} ({r.Opis})");
            }
        }
        else
        {
            if (odc?.Zajety == true) D(FazaModulu.Przeszkoda, $"odcinek {odc.Nazwa} zajęty");
            foreach (var r in Z.Przebiegi)
                if (r.Koniec == k) D(FazaPrzebiegu(r), $"koniec przebiegu {r.Opis}{Dopisek(r)}");
            if (JestSkrzyzowaniem(k) && odc?.Przebieg is { } p) D(FazaPrzebiegu(p), $"w drodze przebiegu {p.Opis}{Dopisek(p)}");
        }

        if (k == a) D(FazaModulu.Sygnal, b == null ? "początek: wysyła sygnał do modułów" : "początek wybranej drogi");
        else if (k == b) D(FazaModulu.Sygnal, droga.Count > 0 ? "koniec: odsyła sygnał, który wyznacza drogę" : "wybrany koniec – brak drogi");
        else if (droga.Contains(k)) D(FazaModulu.Sygnal, "na wyznaczonej drodze");
        else if (b == null && zasieg.TryGetValue(k, out var kon)) D(FazaModulu.Sygnal, kon ? "dochodzi sygnał – możliwy koniec" : "dochodzi sygnał – możliwy element drogi");
        if (t.Count == 0) t.Add("spoczynek");
        return (f, t);
    }

    static FazaModulu FazaPrzebiegu(PrzebiegStan r) => r.Stan == StanPrzebiegu.Nastawianie ? FazaModulu.Nastawianie : FazaModulu.Utwierdzony;
    static string Dopisek(PrzebiegStan r) => r.Stan == StanPrzebiegu.Nastawianie ? " – nastawianie" : " – utwierdzony";

    /// <summary>Położenie zwrotnicy albo sygnał, do szczegółów modułu.</summary>
    public string Polozenie(Kostka k) => k.Typ switch
    {
        TypKostki.Zwrotnica => Z.Zwrotnice[k] is var z && z.Kontrola ? $"położenie {Zaleznosci.Zn(z.Pol)}" : "bez kontroli położenia",
        TypKostki.Sygnalizator => Z.Sygnalizatory[k].Sygnal switch
        {
            Syg.Pociagowy => "sygnał zezwalający pociągowy", Syg.Manewrowy => "sygnał zezwalający manewrowy", Syg.Zastepczy => "sygnał zastępczy", _ => "sygnał Stój"
        },
        _ => null
    };

    /// <summary>Programowanie modułu w gniazdach (to, co z niego ma model).</summary>
    public static IEnumerable<string> Gniazda(Kostka k)
    {
        if (k.Typ == TypKostki.Zwrotnica) yield return "wariant zasadniczy: " + (k.ZasadniczoMinus ? "−" : "+");
        if (!k.JestSemaforem) yield break;
        yield return "sygnał manewrowy: " + (k.Manewrowy ? "tak" : "nie");
        yield return "W24 (NSz): " + (k.W24 ? "tak" : "nie");
    }

    /// <summary>Kolejne etapy przebiegu: znak „✓” – zrobione, „…” – trwa, „–” – jeszcze nie.</summary>
    public static List<string> Etapy(PrzebiegStan r)
    {
        bool utw = r.Stan == StanPrzebiegu.Utwierdzony;
        var l = new List<string> { $"✓ droga wyznaczona, sekcje: {string.Join(", ", r.Odcinki.Select(o => o.Nazwa))}" };
        string Zw(IEnumerable<(ZwrotnicaStan Z, Pol P)> w) =>
            string.Join(", ", w.Distinct().Select(x => x.Z.Nazwa + Zaleznosci.Zn(x.P) + (utw || x.Z.W(x.P) ? "" : " (czeka)")));
        string znak = utw ? "✓" : "…";
        l.Add($"{znak} zwrotnice w drodze: {(r.Zwr.Count == 0 ? "brak" : Zw(r.Zwr))}");
        var och = new List<string>();
        if (r.Ochr.Count > 0) och.Add(Zw(r.Ochr.Select(o => (o.Z, o.P))));
        if (r.OchrSyg.Count > 0) och.Add(string.Join(", ", r.OchrSyg.Select(o => o.S.Nazwa).Distinct()) + " (Stój)");
        l.Add($"{(r.Ochr.Count == 0 ? "✓" : znak)} ochrona boczna: {(och.Count == 0 ? "niepotrzebna" : string.Join(", ", och))}");
        l.Add((utw ? "✓" : "–") + " moduły utwierdzone");
        l.Add((r.Otwarty ? "✓" : "–") + $" sygnał zezwalający na {r.Pocz.Nazwa}" + (r.Otwarty && r.Sygnaly[0].S.Sygnal == Syg.Stoj ? " (już zgaszony)" : ""));
        int zw = r.Zwolniony.Count(x => x);
        l.Add(r.Zcz >= 0 ? $"… zwolnienie czasowe, zostało {Math.Ceiling(r.Zcz):0} s"
            : $"{(zw > 0 ? "…" : "–")} zwalnianie za pociągiem: {zw} z {r.Odcinki.Count} sekcji" +
              (r.CzasKonca > 0 ? $", koniec za {Math.Ceiling(Zaleznosci.CzasZwolnieniaKonca - r.CzasKonca):0} s" : ""));
        return l;
    }
}
