namespace Lcs.Jzh;

public enum Pol { Plus, Minus }
public enum Syg { Stoj, Pociagowy, Manewrowy, Zastepczy }
public enum StanPrzebiegu { Nastawianie, Utwierdzony }

/// <summary>Przejazd przez kostkę: wjazd i wyjazd punktem na brzegu.</summary>
public sealed record Krok(Kostka K, Kier Wej, Kier Wyj);

/// <summary>Odcinek izolowany: zajętość (przekaźnik torowy) i utwierdzenie w przebiegu.</summary>
public sealed class OdcinekStan
{
    public string Nazwa;
    public bool Zajety;
    internal bool Poprz;
    public PrzebiegStan Przebieg;
    public readonly List<Kostka> Kostki = new();
    public bool Utwierdzony => Przebieg is { Stan: StanPrzebiegu.Utwierdzony };
}

/// <summary>Zwrotnica (moduł CVL).</summary>
public sealed class ZwrotnicaStan
{
    public Kostka K;
    public OdcinekStan Odc;
    public Pol Pol;
    /// <summary>Położenie, do którego zwrotnica jest przekładana (null – nie jest).</summary>
    public Pol? Cel;
    public double Czas;
    public bool Rozpruta, IglicePrzywrocone, BrakKontroli, Zamknieta, Lokalna, Uziemienie;
    /// <summary>Przebieg, w którym zwrotnica leży.</summary>
    public PrzebiegStan Przebieg;
    /// <summary>Przebiegi, dla których zwrotnica daje ochronę boczną.</summary>
    public readonly List<PrzebiegStan> Ochrona = new();
    /// <summary>Rozkaz IZ ważny do tej chwili.</summary>
    public double IzDo = -1;
    public string Nazwa => K.Nazwa;
    public bool Kontrola => Cel == null && !Rozpruta && !BrakKontroli;
    public bool Utwierdzona => Przebieg != null || Ochrona.Count > 0;
    public bool W(Pol p) => Kontrola && Pol == p;
}

/// <summary>Sygnalizator (moduły HSLF, HSL, DSL).</summary>
public sealed class SygnalizatorStan
{
    public Kostka K;
    public Syg Sygnal;
    public bool Zamkniety, ZarowkaStoj, Sz;
    public string Nazwa => K.Nazwa;
}

/// <summary>Przebieg: wybrany (nastawianie) albo utwierdzony. Każdy odcinek to osobna sekcja utwierdzenia.</summary>
public sealed class PrzebiegStan
{
    public Kostka Pocz, Koniec;
    public bool Manewrowy;
    public List<Krok> Droga;
    public List<OdcinekStan> Odcinki;
    public bool[] Zwolniony, Przejechany;
    /// <summary>Sygnalizatory przebiegu: początkowy i pośrednie (przebieg złożony); Od – indeks pierwszego odcinka za sygnalizatorem.</summary>
    public readonly List<(SygnalizatorStan S, int Od, Syg Sygnal)> Sygnaly = new();
    public readonly List<(ZwrotnicaStan Z, Pol P)> Zwr = new();
    /// <summary>Ochrona boczna: zwrotnica Z w położeniu P chroni zwrotnicę Dla.</summary>
    public readonly List<(ZwrotnicaStan Z, Pol P, ZwrotnicaStan Dla)> Ochr = new();
    public StanPrzebiegu Stan;
    public double Czas;
    public bool Samoczynny, Otwarty, Wykorzystany;
    /// <summary>Pozostały czas zwolnienia czasowego (−1 – brak).</summary>
    public double Zcz = -1;
    public string Opis => $"{Pocz.Nazwa} – {Koniec.Nazwa}" + (Manewrowy ? " (manewrowy)" : "");
}

public sealed class Komunikat
{
    public double Czas;
    public string Tekst;
    public bool Alarm;
}

/// <summary>
/// Zależności JZH-111 – logika modułów wg opisu urządzeń (Beskidzka Strona Kolejowa, srk_izh111):
/// wybór drogi od sygnalizatora początkowego do końcowego, wariant zasadniczy, samoczynne przestawienie zwrotnic,
/// ochrona boczna (bez niej nastawianie się przerywa), utwierdzenie sekcjami, zwalnianie kolejne po przejeździe,
/// Zcz (120 s), Zw, STOP, Sz/NSz, S, IZ, RZ, Ln. Szczegóły nieopisane w źródłach – PLAN_JZH111.md („domysły”).
/// </summary>
public sealed class Zaleznosci
{
    public const double CzasPrzekladania = 4.0, CzasZcz = 120.0, CzasNastawiania = 20.0, CzasIz = 10.0;

    public readonly JzhProjekt P;
    public readonly Uklad U;
    public readonly Dictionary<string, OdcinekStan> Odcinki = new();
    public readonly Dictionary<Kostka, ZwrotnicaStan> Zwrotnice = new();
    public readonly Dictionary<Kostka, SygnalizatorStan> Sygnalizatory = new();
    public readonly List<PrzebiegStan> Przebiegi = new();
    public readonly List<Pociag> Pociagi = new();
    public readonly Dictionary<string, int> Liczniki = new() { [Rozkazy.Sz] = 0, [Rozkazy.NSz] = 0, [Rozkazy.Zcz] = 0 };
    public readonly List<Komunikat> Dziennik = new();
    public double Teraz;
    public event Action<Komunikat> NowyKomunikat;

    public Zaleznosci(JzhProjekt p)
    {
        P = p;
        U = new Uklad(p);
        foreach (var k in p.Kostki.Where(k => k.JestTorem))
        {
            if (!string.IsNullOrWhiteSpace(k.Odcinek))
            {
                if (!Odcinki.TryGetValue(k.Odcinek, out var o)) Odcinki[k.Odcinek] = o = new OdcinekStan { Nazwa = k.Odcinek };
                o.Kostki.Add(k);
            }
        }
        foreach (var k in p.Kostki)
        {
            if (k.Typ == TypKostki.Zwrotnica) Zwrotnice[k] = new ZwrotnicaStan { K = k, Odc = Odc(k), Pol = Pol.Plus };
            else if (k.Typ == TypKostki.Sygnalizator) Sygnalizatory[k] = new SygnalizatorStan { K = k };
        }
    }

    public OdcinekStan Odc(Kostka k) => k?.Odcinek != null && Odcinki.TryGetValue(k.Odcinek, out var o) ? o : null;
    public Kostka Obiekt(string nazwa) => P.Kostki.FirstOrDefault(k => k.MaPrzyciskAdresowy && string.Equals(k.Nazwa, nazwa, StringComparison.OrdinalIgnoreCase));
    public static string Zn(Pol p) => p == Pol.Plus ? "+" : "−";

    string Msg(string t, bool alarm = false)
    {
        var m = new Komunikat { Czas = Teraz, Tekst = t, Alarm = alarm };
        Dziennik.Add(m);
        if (Dziennik.Count > 500) Dziennik.RemoveAt(0);
        NowyKomunikat?.Invoke(m);
        return t;
    }

    // ───────────────────────── rozkazy ─────────────────────────

    /// <summary>Rozkaz z pulpitu: przycisk rozkazu wciśnięty razem z przyciskami adresowymi a1 (i a2).</summary>
    public string Wykonaj(string rozkaz, Kostka a1, Kostka a2 = null)
    {
        switch (rozkaz)
        {
            case Rozkazy.P: case Rozkazy.M: return Nastaw(a1, a2, rozkaz == Rozkazy.M);
            case Rozkazy.Plus: return Przestaw(a1, Pol.Plus);
            case Rozkazy.Minus: return Przestaw(a1, Pol.Minus);
            case Rozkazy.IZ: return Iz(a1);
            case Rozkazy.Stop: return Stop(a1);
            case Rozkazy.Zw: return Zwolnij(a1);
            case Rozkazy.Zcz: return Zcz(a1);
            case Rozkazy.S: return Samoczynnosc(a1);
            case Rozkazy.RZ: return Rz(a1);
            case Rozkazy.Ln: return Ln(a1);
            case Rozkazy.Sz: return SzWlacz(a1, false);
            case Rozkazy.NSz: return SzWlacz(a1, true);
            default: return Msg($"Rozkaz {rozkaz} nie jest obsługiwany.");
        }
    }

    string Przestaw(Kostka a, Pol p)
    {
        if (a?.Typ != TypKostki.Zwrotnica) return Msg("Zwrotnica: wciśnij przycisk zwrotnicy, potem + albo −.");
        var z = Zwrotnice[a];
        bool iz = z.IzDo >= Teraz;
        z.IzDo = -1;
        if (z.Lokalna) return Msg($"Zwrotnica {z.Nazwa} w obsłudze lokalnej (Ln).");
        if (z.Zamknieta) return Msg($"Zwrotnica {z.Nazwa} zamknięta (STOP) – zwolnij rozkazem Zw.");
        if (z.Utwierdzona) return Msg($"Zwrotnica {z.Nazwa} utwierdzona w przebiegu.");
        if (z.Uziemienie) return Msg($"Zwrotnica {z.Nazwa}: zwarcie doziemne – przestawienie niemożliwe.", true);
        if (z.Rozpruta) return Msg($"Zwrotnica {z.Nazwa} rozpruta – po doprowadzeniu iglic skasuj rozkazem RZ.");
        if (z.BrakKontroli) return Msg($"Zwrotnica {z.Nazwa}: brak kontroli położenia (usterka).", true);
        if (z.Odc?.Zajety == true && !iz) return Msg($"Odcinek {z.Odc.Nazwa} zajęty – zwrotnicę {z.Nazwa} przestawia się rozkazem IZ (adres + IZ, potem {Zn(p)}).");
        if (z.Cel == null && z.Pol == p) return Msg($"Zwrotnica {z.Nazwa} już w położeniu {Zn(p)}.");
        Rusz(z, p);
        return Msg($"Zwrotnica {z.Nazwa} – przestawianie na {Zn(p)}" + (iz ? " (IZ)." : "."));
    }

    void Rusz(ZwrotnicaStan z, Pol p)
    {
        if (z.Cel == p) return;
        if (z.Cel == null && z.Pol == p) return;
        // zawrócenie w trakcie przekładania – tyle czasu, ile już przekładano
        z.Czas = z.Cel != null ? CzasPrzekladania - z.Czas : CzasPrzekladania;
        z.Cel = p;
    }

    string Iz(Kostka a)
    {
        if (a?.Typ != TypKostki.Zwrotnica) return Msg("IZ: wciśnij przycisk zwrotnicy, potem IZ, potem + albo −.");
        var z = Zwrotnice[a];
        z.IzDo = Teraz + CzasIz;
        return Msg($"IZ – zwrotnica {z.Nazwa}: wybierz + albo − (w ciągu {CzasIz:0} s).");
    }

    string Stop(Kostka a)
    {
        if (a?.Typ == TypKostki.Zwrotnica)
        {
            var z = Zwrotnice[a];
            if (z.Cel != null) return Msg($"Zwrotnica {z.Nazwa} w trakcie przekładania.");
            if (z.Zamknieta) return Msg($"Zwrotnica {z.Nazwa} już zamknięta.");
            z.Zamknieta = true;
            return Msg($"Zwrotnica {z.Nazwa} zamknięta w położeniu {Zn(z.Pol)} (STOP).");
        }
        if (a?.Typ == TypKostki.Sygnalizator)
        {
            var s = Sygnalizatory[a];
            if (s.Zamkniety) return Msg($"{a.Opis} już zamknięty.");
            s.Zamkniety = true;
            if (s.Sygnal != Syg.Stoj && !s.Sz) s.Sygnal = Syg.Stoj;
            return Msg($"{Wielka(a.Opis)} zamknięty (STOP) – sygnał Stój.");
        }
        return Msg("STOP: wciśnij przycisk zwrotnicy albo sygnalizatora.");
    }

    string Zwolnij(Kostka a)
    {
        if (a == null) return Msg("Zw: wciśnij przycisk obiektu.");
        if (a.Typ == TypKostki.Zwrotnica)
        {
            var z = Zwrotnice[a];
            if (z.Zamknieta) { z.Zamknieta = false; return Msg($"Zwrotnica {z.Nazwa} zwolniona."); }
            if (z.Lokalna) { z.Lokalna = false; return Msg($"Zwrotnica {z.Nazwa} – obsługa lokalna odwołana."); }
            return Msg($"Zwrotnica {z.Nazwa}: nic do zwolnienia.");
        }
        if (a.Typ == TypKostki.Sygnalizator && Sygnalizatory[a].Zamkniety)
        {
            var s = Sygnalizatory[a];
            s.Zamkniety = false;
            foreach (var r in Przebiegi.Where(r => r.Otwarty && !r.Wykorzystany && r.Zcz < 0 && r.Sygnaly.Any(x => x.S == s)))
                if (Warunki(r, out _)) foreach (var x in r.Sygnaly.Where(x => x.S == s)) s.Sygnal = x.Sygnal;
            return Msg($"{Wielka(a.Opis)} zwolniony" + (s.Sygnal != Syg.Stoj ? " – sygnał zezwalający przywrócony." : "."));
        }
        var rs = Przebiegi.FirstOrDefault(r => r.Pocz == a && r.Samoczynny);
        if (rs != null) { rs.Samoczynny = false; return Msg($"Samoczynność przebiegu {rs.Opis} wyłączona."); }
        var rn = Przebiegi.FirstOrDefault(r => r.Pocz == a && r.Stan == StanPrzebiegu.Nastawianie);
        if (rn != null) { ZwolnijCaly(rn); return Msg($"Nastawianie przebiegu {rn.Opis} przerwane."); }
        var rm = Przebiegi.FirstOrDefault(r => r.Koniec == a && r.Manewrowy);
        if (rm != null) { ZwolnijCaly(rm); return Msg($"Przebieg {rm.Opis} zwolniony (Zw)."); }
        if (Przebiegi.Any(r => r.Koniec == a)) return Msg("Przebieg pociągowy zwalnia się rozkazem Zcz na sygnalizatorze końcowym.");
        return Msg($"Zw – {a.Opis}: nic do zwolnienia.");
    }

    string Zcz(Kostka a)
    {
        var r = Przebiegi.FirstOrDefault(x => x.Koniec == a && !x.Manewrowy);
        if (r == null)
        {
            if (a != null && Przebiegi.Any(x => x.Koniec == a)) return Msg("Przebieg manewrowy zwalnia się rozkazem Zw.");
            return Msg("Zcz: wciśnij przycisk końca przebiegu pociągowego (sygnalizator końcowy albo szlak).");
        }
        if (r.Zcz >= 0) return Msg($"Zwolnienie czasowe przebiegu {r.Opis} już trwa.");
        ZamknijSygnaly(r);
        r.Wykorzystany = true;
        Liczniki[Rozkazy.Zcz]++;
        if (r.Stan == StanPrzebiegu.Nastawianie) { ZwolnijCaly(r); return Msg($"Przebieg {r.Opis} (nienastawiony) zwolniony."); }
        r.Zcz = CzasZcz;
        return Msg($"Zwolnienie czasowe przebiegu {r.Opis} – {CzasZcz:0} s.");
    }

    string Samoczynnosc(Kostka a)
    {
        var r = Przebiegi.FirstOrDefault(x => x.Pocz == a && !x.Manewrowy);
        if (r == null) return Msg("S: najpierw nastaw przebieg pociągowy, potem przycisk semafora początkowego + S.");
        if (r.Samoczynny) return Msg($"Przebieg {r.Opis} już samoczynny.");
        r.Samoczynny = true;
        return Msg($"Samoczynność przebiegu {r.Opis} włączona.");
    }

    string Rz(Kostka a)
    {
        if (a?.Typ != TypKostki.Zwrotnica) return Msg("RZ: wciśnij przycisk zwrotnicy.");
        var z = Zwrotnice[a];
        if (!z.Rozpruta) return Msg($"Zwrotnica {z.Nazwa} nie jest rozpruta.");
        if (!z.IglicePrzywrocone) return Msg($"Zwrotnica {z.Nazwa}: iglice nie są w położeniu końcowym – RZ niemożliwe.");
        z.Rozpruta = false;
        z.IglicePrzywrocone = false;
        return Msg($"Zwrotnica {z.Nazwa}: rozprucie skasowane, położenie {Zn(z.Pol)}.");
    }

    string Ln(Kostka a)
    {
        if (a?.Typ != TypKostki.Zwrotnica) return Msg("Ln: wciśnij przycisk zwrotnicy.");
        var z = Zwrotnice[a];
        if (z.Lokalna) return Msg($"Zwrotnica {z.Nazwa} już w obsłudze lokalnej.");
        if (z.Utwierdzona) return Msg($"Zwrotnica {z.Nazwa} utwierdzona (przebieg albo ochrona boczna) – Ln niemożliwe.");
        if (z.Cel != null) return Msg($"Zwrotnica {z.Nazwa} w trakcie przekładania.");
        z.Lokalna = true;
        return Msg($"Zwrotnica {z.Nazwa} przekazana do obsługi lokalnej.");
    }

    string SzWlacz(Kostka a, bool nsz)
    {
        if (a?.Typ != TypKostki.Sygnalizator || !a.JestSemaforem) return Msg("Sygnał zastępczy: wciśnij przycisk semafora i trzymaj Sz.");
        if (nsz && !a.W24) return Msg($"Semafor {a.Nazwa} nie ma wskaźnika W24 – NSz niemożliwe.");
        var s = Sygnalizatory[a];
        if (s.Zamkniety) return Msg($"Semafor {a.Nazwa} zamknięty (STOP) – sygnał zastępczy niemożliwy.");
        s.Sz = true;
        s.Sygnal = Syg.Zastepczy;
        Liczniki[nsz ? Rozkazy.NSz : Rozkazy.Sz]++;
        foreach (var r in Przebiegi.Where(r => r.Pocz == a && r.Stan == StanPrzebiegu.Utwierdzony)) r.Otwarty = true;
        return Msg($"Sygnał zastępczy{(nsz ? " z W24" : "")} na semaforze {a.Nazwa} (dopóki trzymany przycisk).");
    }

    /// <summary>Puszczenie przycisku Sz / NSz.</summary>
    public void SzWylacz()
    {
        foreach (var s in Sygnalizatory.Values.Where(s => s.Sz))
        {
            s.Sz = false;
            s.Sygnal = Syg.Stoj;
        }
    }

    static string Wielka(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s[1..];

    // ───────────────────────── przebiegi ─────────────────────────

    string Nastaw(Kostka a, Kostka b, bool man)
    {
        string typ = man ? "manewrowego" : "pociągowego";
        if (a == null || b == null) return Msg("Przebieg: wciśnij przycisk sygnalizatora początkowego, potem końcowego, potem P albo M.");
        if (a.Typ != TypKostki.Sygnalizator) return Msg($"Przebieg zaczyna się od sygnalizatora ({a.Opis} nim nie jest).");
        if (!man && !a.JestSemaforem) return Msg($"Z tarczy {a.Nazwa} nie ma przebiegu pociągowego.");
        if (man && a.JestSemaforem && !a.Manewrowy) return Msg($"Semafor {a.Nazwa} nie ma sygnału manewrowego.");
        if (Przebiegi.Any(r => r.Pocz == a)) return Msg($"Od {a.Nazwa} jest już nastawiony przebieg.");
        if (b.Typ == TypKostki.Zwrotnica) return Msg("Koniec przebiegu: sygnalizator, szlak albo kozioł.");
        if (b.Typ == TypKostki.Szlak && man) return Msg("Przebieg manewrowy nie kończy się na szlaku.");
        if (b.Typ == TypKostki.Koziol && !man) return Msg("Przebieg pociągowy nie kończy się na kozle.");
        if (b.Typ == TypKostki.Sygnalizator && !man && !b.JestSemaforem) return Msg("Przebieg pociągowy kończy się na semaforze albo na szlaku.");

        var drogi = Szukaj(a, b, man);
        if (drogi.Count == 0) return Msg($"Brak drogi przebiegu {typ} {a.Nazwa} – {b.Nazwa}.");
        // wariant: zwrotnice zamknięte (STOP) wyznaczają wariant, zwrotnice w obsłudze lokalnej wykluczają drogę
        var dop = drogi.Where(d => Wymagania(d).All(w => !w.Z.Lokalna && !(w.Z.Zamknieta && w.Z.Pol != w.P))).ToList();
        if (dop.Count == 0)
        {
            var blok = Wymagania(drogi[0]).FirstOrDefault(w => w.Z.Lokalna || (w.Z.Zamknieta && w.Z.Pol != w.P)).Z;
            return Msg($"Przebieg {a.Nazwa} – {b.Nazwa} niemożliwy: zwrotnica {blok?.Nazwa} zamknięta w innym położeniu albo w obsłudze lokalnej.");
        }
        var droga = dop.OrderBy(d => Wymagania(d).Count(w => w.Wybor && w.P != (w.Z.K.ZasadniczoMinus ? Pol.Minus : Pol.Plus))).ThenBy(d => d.Count).First();
        var wym = Wymagania(droga).GroupBy(w => w.Z).Select(g => g.First()).ToList();

        var odc = new List<OdcinekStan>();
        foreach (var kr in droga)
        {
            var o = Odc(kr.K);
            if (o != null && !odc.Contains(o)) odc.Add(o);
        }
        foreach (var o in odc)
            if (o.Przebieg != null) return Msg($"Odcinek {o.Nazwa} jest w przebiegu {o.Przebieg.Opis} – przebieg sprzeczny.");
        if (!man)
            foreach (var o in odc)
                if (o.Zajety) return Msg($"Odcinek {o.Nazwa} zajęty – przebieg pociągowy niemożliwy.");
        foreach (var w in wym)
        {
            var z = w.Z;
            if (z.Rozpruta) return Msg($"Zwrotnica {z.Nazwa} rozpruta.");
            if (z.Uziemienie) return Msg($"Zwrotnica {z.Nazwa}: zwarcie doziemne.");
            if (z.Ochrona.Any(r => r.Ochr.Any(x => x.Z == z && x.P != w.P))) return Msg($"Zwrotnica {z.Nazwa} utwierdzona jako ochrona boczna innego przebiegu.");
            if (!z.W(w.P) && z.Odc?.Zajety == true) return Msg($"Zwrotnica {z.Nazwa} na zajętym odcinku – nie można jej przestawić.");
        }

        // ochrona boczna: dla każdej zwrotnicy w drodze – od nieużywanej nogi na zewnątrz
        var naDrodze = new HashSet<Kostka>(droga.Select(k => k.K)) { a };
        var ochr = new List<(ZwrotnicaStan Z, Pol P, ZwrotnicaStan Dla)>();
        foreach (var kr in droga.Where(k => k.K.Typ == TypKostki.Zwrotnica))
        {
            var dla = Zwrotnice[kr.K];
            var noga = new[] { kr.K.Plus, kr.K.Minus }.First(n => n != kr.Wej && n != kr.Wyj);
            var lista = new List<(ZwrotnicaStan Z, Pol P)>();
            OchronaBoczna(kr.K, noga, naDrodze, lista);
            foreach (var (oz, op) in lista)
            {
                string pow = null;
                if (wym.Any(w => w.Z == oz && w.P != op)) pow = "leży w drodze przebiegu w innym położeniu";
                else if (oz.Lokalna) pow = "w obsłudze lokalnej";
                else if (oz.Zamknieta && oz.Pol != op) pow = "zamknięta (STOP) w innym położeniu";
                else if (oz.Rozpruta || oz.BrakKontroli) pow = "bez kontroli położenia";
                else if (oz.Uziemienie) pow = "zwarcie doziemne";
                else if (oz.Przebieg != null && oz.Przebieg.Zwr.Any(x => x.Z == oz && x.P != op)) pow = $"w przebiegu {oz.Przebieg.Opis}";
                else if (oz.Ochrona.Any(r => r.Ochr.Any(x => x.Z == oz && x.P != op))) pow = "ochrona innego przebiegu w innym położeniu";
                else if (!oz.W(op) && oz.Odc?.Zajety == true) pow = "na zajętym odcinku";
                if (pow != null)
                    return Msg($"Brak ochrony bocznej zwrotnicy {dla.Nazwa}: zwrotnica {oz.Nazwa} ({Zn(op)}) {pow} – nastawianie przerwane.");
                if (!wym.Any(w => w.Z == oz)) ochr.Add((oz, op, dla));
            }
        }

        var r = new PrzebiegStan
        {
            Pocz = a, Koniec = b, Manewrowy = man, Droga = droga, Odcinki = odc,
            Zwolniony = new bool[odc.Count], Przejechany = new bool[odc.Count], Stan = StanPrzebiegu.Nastawianie,
        };
        r.Sygnaly.Add((Sygnalizatory[a], 0, man ? Syg.Manewrowy : Syg.Pociagowy));
        for (int i = 0; i < droga.Count; i++)
        {
            var k = droga[i].K;
            if (k == b || k.Typ != TypKostki.Sygnalizator || droga[i].Wyj != k.Kierunek) continue;
            int od = i + 1 < droga.Count ? odc.IndexOf(Odc(droga[i + 1].K)) : odc.Count - 1;
            r.Sygnaly.Add((Sygnalizatory[k], Math.Max(0, od), k.JestSemaforem && !man ? Syg.Pociagowy : Syg.Manewrowy));
        }
        foreach (var w in wym) r.Zwr.Add((w.Z, w.P));
        r.Ochr.AddRange(ochr);

        foreach (var o in odc) o.Przebieg = r;
        foreach (var w in wym) w.Z.Przebieg = r;
        foreach (var o in ochr) if (!o.Z.Ochrona.Contains(r)) o.Z.Ochrona.Add(r);
        Przebiegi.Add(r);
        return Msg($"Przebieg {(man ? "manewrowy" : "pociągowy")} {r.Opis} – nastawianie.");
    }

    /// <summary>Wymagane położenia zwrotnic na drodze; Wybor – zwrotnica przejeżdżana od ostrza (wyznacza wariant).</summary>
    List<(ZwrotnicaStan Z, Pol P, bool Wybor)> Wymagania(List<Krok> d)
    {
        var w = new List<(ZwrotnicaStan, Pol, bool)>();
        foreach (var kr in d)
        {
            if (kr.K.Typ != TypKostki.Zwrotnica) continue;
            var z = Zwrotnice[kr.K];
            if (kr.Wej == kr.K.Wsp) w.Add((z, kr.Wyj == kr.K.Plus ? Pol.Plus : Pol.Minus, true));
            else w.Add((z, kr.Wej == kr.K.Plus ? Pol.Plus : Pol.Minus, false));
        }
        return w;
    }

    /// <summary>
    /// Szukanie dróg od sygnalizatora początkowego do końca – odpowiednik rozesłania sygnału z modułu początkowego
    /// do wszystkich modułów i powrotu sygnału od modułu końcowego.
    /// </summary>
    public List<List<Krok>> Szukaj(Kostka a, Kostka b, bool man)
    {
        var wyn = new List<List<Krok>>();
        var s = U.Sasiad(a, a.Kierunek);
        if (s == null) return wyn;
        var sciezka = new List<Krok>();
        var odw = new HashSet<Kostka> { a };

        void Dfs(Kostka k, Kier wej)
        {
            if (wyn.Count >= 64 || sciezka.Count > 500 || odw.Contains(k)) return;
            odw.Add(k);
            foreach (var wyj in Uklad.Wyjscia(k, wej))
            {
                var kr = new Krok(k, wej, wyj);
                bool zgodny = k.Typ is TypKostki.Sygnalizator or TypKostki.Szlak or TypKostki.Koziol && wyj == k.Kierunek;
                if (k == b)
                {
                    if (zgodny) { sciezka.Add(kr); wyn.Add(new List<Krok>(sciezka)); sciezka.RemoveAt(sciezka.Count - 1); }
                    continue;
                }
                // pośredni sygnalizator tego samego kierunku: przebieg złożony – manewr tylko przez semafor z sygnałem manewrowym
                if (k.Typ == TypKostki.Sygnalizator && zgodny && man && k.JestSemaforem && !k.Manewrowy) continue;
                if (k.Typ is TypKostki.Szlak or TypKostki.Koziol && zgodny) continue;
                var n = U.Sasiad(k, wyj);
                if (n == null) continue;
                sciezka.Add(kr);
                Dfs(n.Value.K, n.Value.Wej);
                sciezka.RemoveAt(sciezka.Count - 1);
            }
            odw.Remove(k);
        }

        Dfs(s.Value.K, s.Value.Wej);
        return wyn;
    }

    /// <summary>
    /// Ochrona boczna od nieużywanej nogi zwrotnicy: zwrotnica wjeżdżana od nogi plus/minus musi stać w drugim położeniu,
    /// sygnalizator zwrócony w stronę przebiegu (Stój) chroni, od ostrza – obie gałęzie dalej.
    /// </summary>
    void OchronaBoczna(Kostka start, Kier noga, HashSet<Kostka> naDrodze, List<(ZwrotnicaStan Z, Pol P)> wym)
    {
        var odw = new HashSet<Kostka>();

        void Dalej(Kostka k, Kier w, int g)
        {
            var n = U.Sasiad(k, w);
            if (n != null) Idz(n.Value.K, n.Value.Wej, g + 1);
        }

        void Idz(Kostka k, Kier wej, int g)
        {
            if (naDrodze.Contains(k) || g > 80 || !odw.Add(k)) return;
            switch (k.Typ)
            {
                case TypKostki.Sygnalizator when k.Kierunek == wej:
                    return;
                case TypKostki.Szlak:
                case TypKostki.Koziol:
                    return;
                case TypKostki.Zwrotnica:
                    var z = Zwrotnice[k];
                    if (wej == k.Plus) { wym.Add((z, Pol.Minus)); return; }
                    if (wej == k.Minus) { wym.Add((z, Pol.Plus)); return; }
                    Dalej(k, k.Plus, g);
                    Dalej(k, k.Minus, g);
                    return;
            }
            foreach (var w in Uklad.Wyjscia(k, wej)) Dalej(k, w, g);
        }

        Dalej(start, noga, 0);
    }

    bool Warunki(PrzebiegStan r, out string pow)
    {
        foreach (var (z, p) in r.Zwr.Concat(r.Ochr.Select(o => (o.Z, o.P))))
        {
            if (!z.W(p))
            {
                pow = z.Rozpruta ? $"rozprucie zwrotnicy {z.Nazwa}" : $"brak kontroli zwrotnicy {z.Nazwa}";
                return false;
            }
        }
        pow = null;
        return true;
    }

    bool Otworz(PrzebiegStan r, bool cicho)
    {
        if (r.Wykorzystany || r.Zcz >= 0 || r.Otwarty) return false;
        if (!Warunki(r, out var pow)) { if (!cicho) Msg($"Sygnał zezwalający na {r.Pocz.Nazwa} niemożliwy: {pow}.", true); return false; }
        OdcinekStan zaj = r.Manewrowy
            ? r.Odcinki.FirstOrDefault(o => o.Zajety && r.Zwr.Any(w => w.Z.Odc == o))
            : r.Odcinki.FirstOrDefault(o => o.Zajety);
        if (zaj != null) { if (!cicho) Msg($"Przebieg {r.Opis}: odcinek {zaj.Nazwa} zajęty – sygnał Stój."); return false; }
        if (r.Sygnaly[0].S.Zamkniety) { if (!cicho) Msg($"Przebieg {r.Opis}: sygnalizator {r.Pocz.Nazwa} zamknięty (STOP)."); return false; }
        foreach (var (s, _, sygnal) in r.Sygnaly)
            if (!s.Zamkniety && !s.Sz) s.Sygnal = sygnal;
        r.Otwarty = true;
        for (int i = 0; i < r.Odcinki.Count; i++)
            if (r.Odcinki[i].Zajety) r.Przejechany[i] = true; // manewr na tor zajęty
        return true;
    }

    void ZamknijSygnaly(PrzebiegStan r)
    {
        foreach (var (s, _, _) in r.Sygnaly)
            if (!s.Sz) s.Sygnal = Syg.Stoj;
    }

    void ZwolnijOdcinek(PrzebiegStan r, int i)
    {
        r.Zwolniony[i] = true;
        var o = r.Odcinki[i];
        if (o.Przebieg == r) o.Przebieg = null;
        foreach (var (z, _) in r.Zwr)
            if (z.Odc == o && z.Przebieg == r) z.Przebieg = null;
        foreach (var oz in r.Ochr.Select(x => x.Z).Distinct().ToList())
            if (!r.Ochr.Any(y => y.Z == oz && y.Dla.Przebieg == r)) oz.Ochrona.Remove(r);
    }

    void ZwolnijCaly(PrzebiegStan r)
    {
        ZamknijSygnaly(r);
        for (int i = 0; i < r.Odcinki.Count; i++) if (!r.Zwolniony[i]) ZwolnijOdcinek(r, i);
        foreach (var (z, _) in r.Zwr) if (z.Przebieg == r) z.Przebieg = null;
        foreach (var (z, _, _) in r.Ochr) z.Ochrona.Remove(r);
        Przebiegi.Remove(r);
    }

    // ───────────────────────── czas ─────────────────────────

    public void Tick(double dt)
    {
        Teraz += dt;
        foreach (var z in Zwrotnice.Values)
        {
            if (z.Cel == null) continue;
            z.Czas -= dt;
            if (z.Czas <= 0) { z.Pol = z.Cel.Value; z.Cel = null; }
        }
        foreach (var p in Pociagi.ToList())
        {
            p.Tick(this, dt);
            if (p.Gotowy) Pociagi.Remove(p);
        }
        foreach (var r in Przebiegi.ToList()) Obsluz(r, dt);
        foreach (var o in Odcinki.Values) o.Poprz = o.Zajety;
    }

    void Obsluz(PrzebiegStan r, double dt)
    {
        r.Czas += dt;
        if (r.Stan == StanPrzebiegu.Nastawianie)
        {
            bool gotowe = true;
            foreach (var (z, p) in r.Zwr.Concat(r.Ochr.Select(o => (o.Z, o.P))))
            {
                if (z.W(p)) continue;
                gotowe = false;
                if (!z.Rozpruta && !z.BrakKontroli && !z.Lokalna && !z.Uziemienie && !z.Zamknieta && z.Odc?.Zajety != true) Rusz(z, p);
            }
            if (gotowe)
            {
                r.Stan = StanPrzebiegu.Utwierdzony;
                Msg($"Przebieg {r.Opis} utwierdzony.");
                Otworz(r, false);
            }
            else if (r.Czas > CzasNastawiania)
            {
                Msg($"Przebieg {r.Opis} nie nastawił się w {CzasNastawiania:0} s – zwolniony.", true);
                ZwolnijCaly(r);
            }
            return;
        }

        if (r.Zcz >= 0)
        {
            r.Zcz -= dt;
            if (r.Zcz <= 0) { Msg($"Przebieg {r.Opis} zwolniony czasowo."); ZwolnijCaly(r); }
            return;
        }

        // jazda: wjazd na odcinek przebiegu zamyka sygnalizatory przed nim
        for (int i = 0; i < r.Odcinki.Count; i++)
        {
            var o = r.Odcinki[i];
            if (!r.Otwarty || r.Zwolniony[i] || !o.Zajety || o.Poprz) continue;
            r.Przejechany[i] = true;
            r.Wykorzystany = true;
            foreach (var (s, od, _) in r.Sygnaly)
                if (od <= i && !s.Sz) s.Sygnal = Syg.Stoj;
        }

        // utrata kontroli zwrotnicy przy sygnale zezwalającym – sygnał cofnięty, przebieg do zwolnienia Zcz / Zw
        if (r.Sygnaly.Any(s => s.S.Sygnal is Syg.Pociagowy or Syg.Manewrowy) && !Warunki(r, out var pow))
        {
            ZamknijSygnaly(r);
            r.Wykorzystany = true;
            Msg($"Sygnał zezwalający {r.Pocz.Nazwa} cofnięty: {pow}.", true);
        }

        if (!r.Otwarty && !r.Wykorzystany) { Otworz(r, true); return; }

        if (r.Samoczynny)
        {
            if (r.Wykorzystany && r.Przejechany.All(x => x) && r.Odcinki.All(o => !o.Zajety))
            {
                Array.Clear(r.Przejechany);
                r.Wykorzystany = false;
                r.Otwarty = false;
                if (Otworz(r, true)) Msg($"Przebieg samoczynny {r.Opis} – sygnał zezwalający ponownie.");
            }
            return;
        }

        // zwalnianie kolejne: odcinek zajęty i zwolniony, sygnał Stój, poprzednia sekcja zwolniona
        var start = r.Sygnaly[0].S;
        for (int i = 0; i < r.Odcinki.Count; i++)
        {
            if (r.Zwolniony[i]) continue;
            bool ost = i == r.Odcinki.Count - 1;
            bool ok = r.Przejechany[i] && (i == 0 || r.Zwolniony[i - 1]) && start.Sygnal == Syg.Stoj && (ost || !r.Odcinki[i].Zajety);
            if (!ok) break;
            ZwolnijOdcinek(r, i);
        }
        if (r.Zwolniony.All(x => x))
        {
            Msg($"Przebieg {r.Opis} zwolniony po przejeździe.");
            ZwolnijCaly(r);
        }
    }

    // ───────────────────────── instruktor ─────────────────────────

    public void UstawZajetosc(OdcinekStan o, bool zaj)
    {
        if (o == null || o.Zajety == zaj) return;
        o.Zajety = zaj;
        Msg($"Instruktor: odcinek {o.Nazwa} {(zaj ? "zajęty" : "wolny")}.");
    }

    public void Rozpruj(ZwrotnicaStan z)
    {
        z.Rozpruta = true;
        z.IglicePrzywrocone = false;
        z.Cel = null;
        Msg($"Zwrotnica {z.Nazwa} rozpruta.", true);
    }

    public void DoprowadzIglice(ZwrotnicaStan z)
    {
        if (!z.Rozpruta) return;
        z.IglicePrzywrocone = true;
        Msg($"Instruktor: iglice zwrotnicy {z.Nazwa} doprowadzone do położenia {Zn(z.Pol)} – można RZ.");
    }

    public void UstawBrakKontroli(ZwrotnicaStan z, bool b)
    {
        z.BrakKontroli = b;
        Msg(b ? $"Zwrotnica {z.Nazwa}: brak kontroli położenia." : $"Zwrotnica {z.Nazwa}: kontrola położenia przywrócona.", b);
    }

    public void UstawUziemienie(ZwrotnicaStan z, bool b)
    {
        z.Uziemienie = b;
        Msg(b ? $"Zwarcie doziemne w obwodach zwrotnicy {z.Nazwa}." : $"Zwrotnica {z.Nazwa}: zwarcie doziemne usunięte.", b);
    }

    public void UstawZarowke(SygnalizatorStan s, bool przepalona)
    {
        s.ZarowkaStoj = przepalona;
        Msg(przepalona ? $"Przepalona żarówka światła Stój: {s.Nazwa}." : $"Żarówka {s.Nazwa} wymieniona.", przepalona);
    }

    /// <summary>Pociąg (manewr) staje przed sygnalizatorem i rusza, gdy sygnalizator pokaże sygnał zezwalający.</summary>
    public string PociagPrzed(Kostka syg)
    {
        if (syg?.Typ != TypKostki.Sygnalizator) return Msg("Pociąg stawia się przed sygnalizatorem.");
        var o = Odc(syg);
        if (o == null) return Msg($"{Wielka(syg.Opis)} bez odcinka.");
        if (Pociagi.Any(p => p.Start == syg && p.Glowa < 0)) return Msg($"Przed {syg.Nazwa} już czeka pociąg.");
        o.Zajety = true;
        Pociagi.Add(new Pociag { Start = syg, Postoj = o });
        return Msg($"Instruktor: pociąg przed {syg.Opis} (odcinek {o.Nazwa}).");
    }
}

/// <summary>Prosty pociąg instruktora: zajmuje kolejne odcinki przebiegu, tył zwalnia odcinek za sobą.</summary>
public sealed class Pociag
{
    public const double CzasOdcinka = 4.0, CzasOgona = 2.0;
    public Kostka Start;
    public OdcinekStan Postoj;
    public List<OdcinekStan> Trasa;
    public int Glowa = -1;
    public bool Wyjazd, Koniec, Gotowy;
    double t;
    readonly List<(OdcinekStan O, double T)> doZwolnienia = new();

    public void Tick(Zaleznosci z, double dt)
    {
        for (int i = doZwolnienia.Count - 1; i >= 0; i--)
        {
            var (o, tt) = doZwolnienia[i];
            tt -= dt;
            if (tt <= 0) { o.Zajety = false; doZwolnienia.RemoveAt(i); }
            else doZwolnienia[i] = (o, tt);
        }
        if (Koniec) { Gotowy = doZwolnienia.Count == 0; return; }
        if (Trasa == null)
        {
            // czeka na sygnał zezwalający (albo zastępczy)
            var s = z.Sygnalizatory[Start];
            if (s.Sygnal == Syg.Stoj) return;
            var r = z.Przebiegi.FirstOrDefault(x => x.Pocz == Start);
            if (r == null) return;
            Trasa = r.Odcinki.ToList();
            Wyjazd = r.Koniec.Typ == TypKostki.Szlak;
            t = 1.0;
        }
        t -= dt;
        if (t > 0) return;
        if (Glowa + 1 < Trasa.Count)
        {
            var poprz = Glowa >= 0 ? Trasa[Glowa] : Postoj;
            Glowa++;
            Trasa[Glowa].Zajety = true;
            if (poprz != null && poprz != Trasa[Glowa]) doZwolnienia.Add((poprz, CzasOgona));
            t = CzasOdcinka;
        }
        else
        {
            if (Wyjazd && Glowa >= 0) doZwolnienia.Add((Trasa[Glowa], CzasOgona));
            Koniec = true;
        }
    }
}
