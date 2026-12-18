// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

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
    bool tabor;
    StanLicznika licznik;
    /// <summary>Odcinek wskazuje zajętość: stoi na nim tabor albo licznik osi ma błąd / czeka na pierwszy przejazd. Ustawia się samą obecność taboru.</summary>
    public bool Zajety
    {
        get => tabor || licznik != StanLicznika.Sprawny;
        set
        {
            if (tabor && !value && licznik == StanLicznika.Oczekuje) licznik = StanLicznika.Sprawny; // pierwszy przejazd po zerowaniu
            tabor = value;
        }
    }
    /// <summary>Na odcinku stoi tabor (niezależnie od błędu licznika osi).</summary>
    public bool Tabor => tabor;
    public StanLicznika Licznik { get => licznik; internal set => licznik = value; }
    internal bool Poprz;
    public PrzebiegStan Przebieg;
    public readonly List<Kostka> Kostki = new();
    /// <summary>Blokada samoczynna, której odcinek jest odstępem.</summary>
    public BlokadaSbl Blokada;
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
    /// <summary>Chwila ostatniego rozruchu napędu.</summary>
    internal double RuszylaO = double.NegativeInfinity;
    public bool Rozpruta, IglicePrzywrocone, BrakKontroli, Zamknieta, Lokalna, Uziemienie;
    /// <summary>Przebieg, w którym zwrotnica leży.</summary>
    public PrzebiegStan Przebieg;
    /// <summary>Przebiegi, dla których zwrotnica daje ochronę boczną.</summary>
    public readonly List<PrzebiegStan> Ochrona = new();
    /// <summary>Rozkaz IZ ważny do tej chwili.</summary>
    public double IzDo = -1;
    /// <summary>Rejon manewrowy, w którym zwrotnica jest w obsłudze lokalnej.</summary>
    public RejonStan Rejon;
    /// <summary>Rejony, dla których zwrotnica stoi na granicy w położeniu ochronnym (nie wolno jej przestawić).</summary>
    public readonly List<RejonStan> OchronaRejonu = new();
    public string Nazwa => K.Nazwa;
    /// <summary>Zwrotnica sprzężona (druga z pary) – przestawia się razem z tą; null – brak.</summary>
    public ZwrotnicaStan Para;
    /// <summary>Położenie zwrotnicy sprzężonej, gdy ta stoi w <paramref name="p"/>.</summary>
    public Pol PolPary(Pol p) => K.SprzezonaOdwrotnie ? (p == Pol.Plus ? Pol.Minus : Pol.Plus) : p;
    /// <summary>Zamknięta rozkazem STOP albo utwierdzona jako ochrona rejonu manewrowego.</summary>
    public bool Zablokowana => Zamknieta || OchronaRejonu.Count > 0;
    public bool Kontrola => Cel == null && !Rozpruta && !BrakKontroli;
    public bool Utwierdzona => Przebieg != null || Ochrona.Count > 0;
    public bool W(Pol p) => Kontrola && Pol == p;
}

/// <summary>Rejon manewrowy (Rm): zwrotnice w rejonie przekazywane razem do obsługi lokalnej, zwrotnice graniczne w położeniu ochronnym.</summary>
public sealed class RejonStan
{
    public Kostka K;
    public readonly List<ZwrotnicaStan> Zwr = new();
    public readonly List<(ZwrotnicaStan Z, Pol P)> Ochr = new();
    public bool Lokalny;
    public string Nazwa => K.Nazwa;
}

/// <summary>Sygnalizator (moduły HSLF, HSL, DSL).</summary>
public sealed class SygnalizatorStan
{
    public Kostka K;
    public Syg Sygnal;
    public bool Zamkniety, ZarowkaStoj, Sz;
    /// <summary>Sygnał zastępczy z W24 (NSz).</summary>
    public bool SzW24;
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
    /// <summary>Sygnalizatory, które sygnałem Stój chronią zwrotnicę Dla – tylko do podglądu modułów, zależności ich nie utwierdzają.</summary>
    public readonly List<(SygnalizatorStan S, ZwrotnicaStan Dla)> OchrSyg = new();
    public StanPrzebiegu Stan;
    /// <summary>Czas od rozkazu albo od ostatniej ułożonej zwrotnicy (limit nastawiania).</summary>
    public double Czas;
    /// <summary>Nastawianie: najwięcej zwrotnic ułożonych dotąd.</summary>
    internal int Ulozone;
    public bool Samoczynny, Otwarty, Wykorzystany;
    /// <summary>Zwolnienie rozkazem (Zw, Zcz), a nie po przejeździe – połączenie z grą zwalnia wtedy przebieg także w grze.</summary>
    public bool ZwolnionyRozkazem;
    /// <summary>Przebieg złożony na szlak: ostatni semafor zostaje na Stój, dopóki blokada liniowa nie pozwoli wyprawić pociągu.</summary>
    public SygnalizatorStan CzekaNaBlokade;
    /// <summary>Manewr: sygnalizatory, przed którymi po podaniu sygnału stał tabor (zajęty odcinek dojazdowy).</summary>
    internal readonly HashSet<SygnalizatorStan> DojazdZajety = new();
    /// <summary>Przebieg pociągowy: czas od wjazdu na ostatni odcinek i zwolnienia poprzednich sekcji.</summary>
    public double CzasKonca;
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
public sealed partial class Zaleznosci
{
    public const double CzasPrzekladania = 4.0, CzasZcz = 120.0, CzasNastawiania = 20.0, CzasIz = 10.0;
    /// <summary>Opóźnienie zwolnienia końca przebiegu pociągowego (BN-79/3506-33 p. 3.1.5 f – co najmniej 20 s).</summary>
    public const double CzasZwolnieniaKonca = 20.0;

    public readonly JzhProjekt P;
    public readonly Uklad U;
    public readonly Dictionary<string, OdcinekStan> Odcinki = new();
    public readonly Dictionary<Kostka, ZwrotnicaStan> Zwrotnice = new();
    public readonly Dictionary<Kostka, SygnalizatorStan> Sygnalizatory = new();
    public readonly Dictionary<Kostka, RejonStan> Rejony = new();
    public readonly List<PrzebiegStan> Przebiegi = new();
    /// <summary>Blokady liniowe (kostka szlaku → blokada). Szlaku bez blokady tu nie ma.</summary>
    public readonly Dictionary<Kostka, BlokadaStan> Blokady = new();
    /// <summary>Powtarzacze sygnalizatorów sąsiada, które wskazują sygnał zezwalający – ustawia gra albo instruktor, zależności ich nie używają.</summary>
    public readonly HashSet<PowtarzaczSasiada> SygnalySasiada = new();
    public readonly List<Pociag> Pociagi = new();
    public readonly Dictionary<string, int> Liczniki = new() { [Rozkazy.Sz] = 0, [Rozkazy.NSz] = 0, [Rozkazy.Zcz] = 0, [Rozkazy.IZ] = 0, [Rozkazy.RZ] = 0 };
    public readonly List<Komunikat> Dziennik = new();
    public double Teraz;
    public event Action<Komunikat> NowyKomunikat;
    /// <summary>Dzwonek blokady: żądanie kierunku albo zmiana stanu bloków.</summary>
    public event Action Dzwonek;
    internal void Zadzwon() => Dzwonek?.Invoke();
    /// <summary>Polecenie przestawienia zwrotnicy (początek przekładania) – połączenie z grą wysyła je do gry.</summary>
    public event Action<ZwrotnicaStan, Pol> ZwrotnicaRusza;
    /// <summary>Zwrotnice, których położenie podaje gra: przekładanie kończy meldunek z gry, nie czas (<see cref="CzasPrzekladania"/>).</summary>
    public Func<ZwrotnicaStan, bool> PolozenieZGry;
    /// <summary>
    /// Odcinki, których zajętości nikt nie podaje (gra połączona, odcinek bez przypisania): przy zwalnianiu kolejnym uznaje się je
    /// za przejechane, gdy pociąg zajął dalszy odcinek, a poprzedni jest zwolniony (domysł D10). Bez tego zwalnianie stawało.
    /// </summary>
    public Func<OdcinekStan, bool> ZajetoscNieznana;
    /// <summary>
    /// Zwrotnica utwierdzona w przebiegu, którego ten pulpit nie nastawił (nastawiony w samej grze): gra jej nie przestawi. Zwrotnicy
    /// się wtedy nie rusza, a przebieg, który jej potrzebuje, jest odrzucany od razu – bez przestawiania pozostałych zwrotnic.
    /// </summary>
    public Func<ZwrotnicaStan, bool> UtwierdzonaPozaPulpitem;
    bool WInnymPrzebiegu(ZwrotnicaStan z) => !z.Utwierdzona && !GraZwalnia(z) && UtwierdzonaPozaPulpitem?.Invoke(z) == true;
    /// <summary>
    /// Zwrotnica zwolniona na pulpicie (sekcyjnie za pociągiem albo rozkazem), którą gra jeszcze trzyma w tym samym przebiegu. Następny
    /// przebieg przez nią przyjmuje się od razu, jak w JZH, ale czeka z jej przestawieniem na zwolnienie w grze.
    /// </summary>
    public Func<ZwrotnicaStan, bool> ZwalnianaWGrze;
    bool GraZwalnia(ZwrotnicaStan z) => ZwalnianaWGrze?.Invoke(z) == true;

    public Zaleznosci(JzhProjekt p)
    {
        P = p;
        U = new Uklad(p);
        foreach (var k in p.Kostki.Where(k => k.JestTorem))
        {
            foreach (var n in (k.DwaOdcinki ? new[] { k.Odcinek, k.Odcinek2 } : new[] { k.Odcinek }).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct())
            {
                if (!Odcinki.TryGetValue(n, out var o)) Odcinki[n] = o = new OdcinekStan { Nazwa = n };
                o.Kostki.Add(k);
            }
        }
        foreach (var k in p.Kostki)
        {
            if (k.Typ == TypKostki.Zwrotnica) Zwrotnice[k] = new ZwrotnicaStan { K = k, Odc = Odc(k), Pol = Pol.Plus };
            else if (k.Typ == TypKostki.Sygnalizator) Sygnalizatory[k] = new SygnalizatorStan { K = k };
        }
        // zwrotnice sprzężone – tylko para wzajemna (kontrola zgłasza resztę jako błąd)
        foreach (var z in Zwrotnice.Values.Where(z => !string.IsNullOrWhiteSpace(z.K.Sprzezona)))
            if (Zwrotnice.Values.FirstOrDefault(q => q != z && string.Equals(q.Nazwa, z.K.Sprzezona, StringComparison.OrdinalIgnoreCase)) is { } q &&
                string.Equals(q.K.Sprzezona, z.Nazwa, StringComparison.OrdinalIgnoreCase))
                z.Para = q;
        foreach (var z in Zwrotnice.Values.Where(z => z.Para != null && z.K.SprzezonaOdwrotnie && string.CompareOrdinal(z.Nazwa, z.Para.Nazwa) > 0)) z.Pol = Pol.Minus;
        foreach (var k in p.Kostki.Where(k => k.Typ == TypKostki.Rejon))
        {
            var r = new RejonStan { K = k };
            ZwrotnicaStan Zn(string n) => Zwrotnice.Values.FirstOrDefault(z => string.Equals(z.Nazwa, n, StringComparison.OrdinalIgnoreCase));
            foreach (var n in k.RejonZwrotnice ?? new()) if (Zn(n) is { } z) r.Zwr.Add(z);
            foreach (var o in k.RejonOchrona ?? new())
                if (Uklad.ParsujOchrone(o, out var n, out var minus) && Zn(n) is { } z) r.Ochr.Add((z, minus ? Pol.Minus : Pol.Plus));
            Rejony[k] = r;
        }
        foreach (var k in p.Kostki.Where(k => k.Typ == TypKostki.Szlak))
        {
            if (p.BlokadaDla(k.Nazwa) is not { } b || BlokadaStan.Utworz(this, b, k) is not { } bl) continue;
            Blokady[k] = bl;
            if (bl is BlokadaSbl sbl) foreach (var o in sbl.Odstepy) o.Blokada = sbl;
        }
    }

    /// <summary>Blokada szlaku o tej nazwie; null – szlak bez blokady.</summary>
    public BlokadaStan Blokada(string szlak) => szlak == null ? null : Blokady.Values.FirstOrDefault(b => string.Equals(b.Szlak.Nazwa, szlak, StringComparison.OrdinalIgnoreCase));
    BlokadaStan BlokadaWyjazdu(PrzebiegStan r) => !r.Manewrowy && Blokady.TryGetValue(r.Koniec, out var b) ? b : null;

    /// <summary>Odcinki, które zajmuje przebieg. Dalsze odstępy blokady samoczynnej do przebiegu wyjazdowego nie należą – tylko pierwszy.</summary>
    List<OdcinekStan> OdcinkiDrogi(List<Krok> droga)
    {
        var odc = droga.Select(kr => Odc(kr.K, kr.Wej)).Where(o => o != null).Distinct().ToList();
        if (droga.Count > 0 && Blokady.TryGetValue(droga[^1].K, out var b) && b is BlokadaSbl) odc.RemoveAll(o => b.Odstepy.IndexOf(o) > 0);
        return odc;
    }

    public OdcinekStan Odc(Kostka k) => k?.Odcinek != null && Odcinki.TryGetValue(k.Odcinek, out var o) ? o : null;
    /// <summary>Odcinek toru, na który wjeżdża się punktem <paramref name="p"/> (kostka z dwoma łukami ma dwa odcinki).</summary>
    public OdcinekStan Odc(Kostka k, Kier p) => k?.OdcinekPunktu(p) is { } n && Odcinki.TryGetValue(n, out var o) ? o : null;
    public Kostka Obiekt(string nazwa) => P.Kostki.FirstOrDefault(k => k.MaPrzyciskAdresowy && string.Equals(k.Nazwa, nazwa, StringComparison.OrdinalIgnoreCase));
    public static string Zn(Pol p) => p == Pol.Plus ? "+" : "−";

    /// <summary>Komunikat do dziennika pulpitu (np. z połączenia z grą).</summary>
    public void Komunikuj(string t, bool alarm = false) => Msg(t, alarm);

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
            case Rozkazy.Zw: return a2 != null ? ZwolnijPare(a1, a2, false) : Zwolnij(a1);
            case Rozkazy.Zcz: return a2 != null ? ZwolnijPare(a1, a2, true) : Zcz(a1);
            case Rozkazy.S: return Samoczynnosc(a1);
            case Rozkazy.ZwS:
            {
                var rs = Przebiegi.FirstOrDefault(r => r.Pocz == a1 && r.Samoczynny);
                if (a1 == null || rs == null) return Msg("ZwS: wciśnij przycisk semafora początkowego przebiegu samoczynnego.");
                rs.Samoczynny = false;
                return Msg($"Samoczynność przebiegu {rs.Opis} wyłączona.");
            }
            case Rozkazy.RZ: return Rz(a1);
            case Rozkazy.Ln: return Ln(a1);
            case Rozkazy.Sz: return SzWlacz(a1, false);
            case Rozkazy.NSz: return SzWlacz(a1, true);
            default:
                if (FunkcjeBlokady.Przyciski.Any(f => f.Kod == rozkaz))
                    return a1?.Typ == TypKostki.Szlak ? PolecenieBlokady(a1.Nazwa, rozkaz) : Msg($"{Rozkazy.Napis(rozkaz)}: wciśnij przycisk szlaku, potem {Rozkazy.Napis(rozkaz)}.");
                return Msg($"Rozkaz {rozkaz} nie jest obsługiwany.");
        }
    }

    /// <summary>Przycisk blokady szlaku: własny przycisk toru albo przycisk szlaku + rozkaz grupowy.</summary>
    public string PolecenieBlokady(string szlak, string funkcja) =>
        Blokada(szlak) is { } b ? b.Polecenie(funkcja) : Msg($"Szlak {szlak} nie ma blokady liniowej – {Rozkazy.Napis(funkcja)} nie działa.");

    string Przestaw(Kostka a, Pol p)
    {
        if (a?.Typ != TypKostki.Zwrotnica) return Msg("Zwrotnica: wciśnij przycisk zwrotnicy, potem + albo −.");
        var z = Zwrotnice[a];
        bool iz = z.IzDo >= Teraz;
        z.IzDo = -1;
        if (Przeszkoda(z, p, iz) is { } pz) return pz;
        // zwrotnica sprzężona przestawia się razem – te same warunki (IZ dotyczy pary)
        if (z.Para is { } q && Przeszkoda(q, z.PolPary(p), iz, $"zwrotnica sprzężona z {z.Nazwa}: ") is { } pq) return pq;
        if (z.Cel == null && z.Pol == p && (z.Para == null || z.Para.W(z.PolPary(p)))) return Msg($"Zwrotnica {z.Nazwa} już w położeniu {Zn(p)}.");
        if (!PradPozwala(z)) return Msg($"Zwrotnica {z.Nazwa}: pracują inne napędy, prąd nastawczy byłby za duży – powtórz za chwilę.");
        if (iz) Liczniki[Rozkazy.IZ]++;
        Rusz(z, p);
        return Msg($"Zwrotnica {z.Nazwa}{(z.Para != null ? $" (sprzężona z {z.Para.Nazwa})" : "")} – przestawianie na {Zn(p)}" + (iz ? " (IZ)." : "."));
    }

    /// <summary>Powód, dla którego zwrotnicy nie wolno przestawić rozkazem + / − (null – wolno). Komunikat od razu w dzienniku.</summary>
    string Przeszkoda(ZwrotnicaStan z, Pol p, bool iz, string pre = "")
    {
        if (z.Lokalna) return Msg(pre + (z.Rejon != null ? $"Zwrotnica {z.Nazwa} w rejonie manewrowym {z.Rejon.Nazwa} (obsługa lokalna)." : $"Zwrotnica {z.Nazwa} w obsłudze lokalnej (Ln)."));
        if (z.Zamknieta) return Msg(pre + $"Zwrotnica {z.Nazwa} zamknięta (STOP) – zwolnij rozkazem Zw.");
        if (z.OchronaRejonu.Count > 0) return Msg(pre + $"Zwrotnica {z.Nazwa} w położeniu ochronnym rejonu manewrowego {z.OchronaRejonu[0].Nazwa}.");
        // sprzężona, która już stoi jak trzeba, nie rusza się – wolno ją mieć utwierdzoną albo na zajętym odcinku
        bool stoi = pre != "" && z.Cel == null && z.Pol == p;
        if (z.Utwierdzona && !stoi) return Msg(pre + $"Zwrotnica {z.Nazwa} utwierdzona w przebiegu.");
        if (GraZwalnia(z)) return Msg(pre + $"Zwrotnica {z.Nazwa}: przebieg zwolniony, ale gra jeszcze ją trzyma – ponów za chwilę.");
        if (WInnymPrzebiegu(z)) return Msg(pre + $"Zwrotnica {z.Nazwa} utwierdzona w grze w przebiegu nastawionym poza pulpitem – przestawienie niemożliwe do jego zwolnienia.");
        if (z.Uziemienie) return Msg(pre + $"Zwrotnica {z.Nazwa}: zwarcie doziemne – przestawienie niemożliwe.", true);
        if (z.Rozpruta) return Msg(pre + $"Zwrotnica {z.Nazwa} rozpruta – po doprowadzeniu iglic skasuj rozkazem RZ.");
        if (z.BrakKontroli) return Msg(pre + $"Zwrotnica {z.Nazwa}: brak kontroli położenia (usterka).", true);
        if (z.Odc?.Zajety == true && !iz && !stoi) return Msg(pre + $"Odcinek {z.Odc.Nazwa} zajęty – zwrotnicę {z.Nazwa} przestawia się rozkazem IZ (adres + IZ, potem {Zn(p)}).");
        return null;
    }

    /// <summary>Przestawienie zwrotnicy razem ze sprzężoną (para rusza jednocześnie, jak jeden napęd).</summary>
    void Rusz(ZwrotnicaStan z, Pol p)
    {
        RuszJedna(z, p);
        if (z.Para is { } q) RuszJedna(q, z.PolPary(p));
    }

    void RuszJedna(ZwrotnicaStan z, Pol p)
    {
        if (z.Cel == p) return;
        if (z.Cel == null && z.Pol == p) return;
        // zawrócenie w trakcie przekładania – tyle czasu, ile już przekładano
        z.Czas = z.Cel != null ? CzasPrzekladania - z.Czas : CzasPrzekladania;
        z.Cel = p;
        z.RuszylaO = Teraz;
        ZwrotnicaRusza?.Invoke(z, p);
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
            if (z.Para is { } q) q.Zamknieta = true;
            return Msg($"Zwrotnica {z.Nazwa}{(z.Para != null ? $" i sprzężona {z.Para.Nazwa}" : "")} zamknięta w położeniu {Zn(z.Pol)} (STOP).");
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

    /// <summary>Zw / Zcz przy dwóch wciśniętych adresach (jak przy nastawianiu): dotyczy przebiegu o tych końcach, nie samego początku.</summary>
    string ZwolnijPare(Kostka a, Kostka b, bool zcz)
    {
        var r = Przebiegi.FirstOrDefault(x => x.Pocz == a && x.Koniec == b) ?? Przebiegi.FirstOrDefault(x => x.Pocz == b && x.Koniec == a);
        if (r == null) return Msg($"{(zcz ? Rozkazy.Zcz : Rozkazy.Zw)}: nie ma przebiegu {a.Nazwa} – {b.Nazwa}.");
        if (zcz) return ZczPrzebiegu(r);
        if (r.Stan == StanPrzebiegu.Nastawianie) return PrzerwijNastawianie(r);
        return r.Manewrowy ? ZwManewru(r) : Msg($"Przebieg pociągowy {r.Opis} zwalnia się rozkazem Zcz.");
    }

    string PrzerwijNastawianie(PrzebiegStan r)
    {
        r.ZwolnionyRozkazem = true;
        ZwolnijCaly(r);
        return Msg($"Nastawianie przebiegu {r.Opis} przerwane.");
    }

    string ZwManewru(PrzebiegStan r)
    {
        r.ZwolnionyRozkazem = true;
        ZwolnijCaly(r);
        return Msg($"Przebieg {r.Opis} zwolniony (Zw).");
    }

    string Zwolnij(Kostka a)
    {
        if (a == null) return Msg("Zw: wciśnij przycisk obiektu.");
        if (a.Typ == TypKostki.Zwrotnica)
        {
            var z = Zwrotnice[a];
            if (z.Zamknieta)
            {
                z.Zamknieta = false;
                if (z.Para is { } q) q.Zamknieta = false;
                return Msg($"Zwrotnica {z.Nazwa}{(z.Para != null ? $" i sprzężona {z.Para.Nazwa}" : "")} zwolniona.");
            }
            if (z.Lokalna && z.Rejon != null) return Msg($"Zwrotnica {z.Nazwa} w rejonie manewrowym {z.Rejon.Nazwa} – odwołaj rejon (przycisk {z.Rejon.Nazwa} + Zw).");
            if (z.Lokalna) { z.Lokalna = false; return Msg($"Zwrotnica {z.Nazwa} – obsługa lokalna odwołana."); }
            return Msg($"Zwrotnica {z.Nazwa}: nic do zwolnienia.");
        }
        if (a.Typ == TypKostki.Rejon) return OdwolajRejon(Rejony[a]);
        if (a.Typ == TypKostki.Sygnalizator && Sygnalizatory[a].Zamkniety)
        {
            var s = Sygnalizatory[a];
            s.Zamkniety = false;
            string blok = null;
            foreach (var r in Przebiegi.Where(r => r.Otwarty && !r.Wykorzystany && r.Zcz < 0 && r.CzekaNaBlokade != s && r.Sygnaly.Any(x => x.S == s)))
            {
                // ponowny sygnał na szlak też wymaga zgody blokady: przy półsamoczynnej po odpadnięciu Pwl już go nie będzie
                if (!Warunki(r, out _) || !ZgodaBlokady(r, s, out blok)) continue;
                foreach (var x in r.Sygnaly.Where(x => x.S == s)) s.Sygnal = x.Sygnal;
                if (BlokadaStan.Wypuszczajacy(r) == s) BlokadaWyjazdu(r)?.SygnalPodany();
            }
            return Msg($"{Wielka(a.Opis)} zwolniony" + (s.Sygnal != Syg.Stoj ? " – sygnał zezwalający przywrócony." : blok != null ? $" – zostaje sygnał Stój: {blok}." : "."));
        }
        var rs = Przebiegi.FirstOrDefault(r => r.Pocz == a && r.Samoczynny);
        if (rs != null) { rs.Samoczynny = false; return Msg($"Samoczynność przebiegu {rs.Opis} wyłączona."); }
        var rn = Przebiegi.FirstOrDefault(r => r.Pocz == a && r.Stan == StanPrzebiegu.Nastawianie);
        if (rn != null) return PrzerwijNastawianie(rn);
        var rm = Przebiegi.FirstOrDefault(r => r.Koniec == a && r.Manewrowy);
        if (rm != null) return ZwManewru(rm);
        if (Przebiegi.Any(r => r.Koniec == a)) return Msg("Przebieg pociągowy zwalnia się rozkazem Zcz na sygnalizatorze końcowym.");
        var rp = Przebiegi.FirstOrDefault(r => r.Pocz == a);
        if (rp != null) return Msg($"Przebieg {rp.Opis} zwalnia się na końcu: przycisk {rp.Koniec.Nazwa} + {(rp.Manewrowy ? Rozkazy.Zw : Rozkazy.Zcz)}.");
        return Msg($"Zw – {a.Opis}: nic do zwolnienia.");
    }

    string Zcz(Kostka a)
    {
        var r = Przebiegi.FirstOrDefault(x => x.Koniec == a && !x.Manewrowy);
        if (r == null)
        {
            if (a != null && Przebiegi.Any(x => x.Koniec == a)) return Msg("Przebieg manewrowy zwalnia się rozkazem Zw.");
            var rp = Przebiegi.FirstOrDefault(x => x.Pocz == a);
            if (a != null && rp != null) return Msg($"Przebieg {rp.Opis} zwalnia się na końcu: przycisk {rp.Koniec.Nazwa} + {(rp.Manewrowy ? Rozkazy.Zw : Rozkazy.Zcz)}.");
            return Msg("Zcz: wciśnij przycisk końca przebiegu pociągowego (sygnalizator końcowy albo szlak).");
        }
        return ZczPrzebiegu(r);
    }

    string ZczPrzebiegu(PrzebiegStan r)
    {
        if (r.Manewrowy) return Msg("Przebieg manewrowy zwalnia się rozkazem Zw.");
        if (r.Zcz >= 0) return Msg($"Zwolnienie czasowe przebiegu {r.Opis} już trwa.");
        ZamknijSygnaly(r);
        r.Wykorzystany = true;
        r.ZwolnionyRozkazem = true;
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
        if (BlokadaWyjazdu(r) is { SamoczynnoscMozliwa: false }) return Msg($"S niemożliwe – szlak {r.Koniec.Nazwa} ma blokadę półsamoczynną (jeden sygnał na jedno zwolnienie).");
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
        Liczniki[Rozkazy.RZ]++;
        return Msg($"Zwrotnica {z.Nazwa}: rozprucie skasowane, położenie {Zn(z.Pol)}.");
    }

    string Ln(Kostka a)
    {
        if (a?.Typ == TypKostki.Rejon) return PrzekazRejon(Rejony[a]);
        if (a?.Typ != TypKostki.Zwrotnica) return Msg("Ln: wciśnij przycisk zwrotnicy albo rejonu manewrowego.");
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
        s.SzW24 = nsz;
        s.Sygnal = Syg.Zastepczy;
        Liczniki[nsz ? Rozkazy.NSz : Rozkazy.Sz]++;
        var kl = Rozkazy.KluczLicznika(Rozkazy.Sz, a.Nazwa); // licznik semafora liczy oba: Sz i NSz
        Liczniki[kl] = Liczniki.GetValueOrDefault(kl) + 1;
        foreach (var r in Przebiegi.Where(r => r.Pocz == a && r.Stan == StanPrzebiegu.Utwierdzony)) r.Otwarty = true;
        return Msg($"Sygnał zastępczy{(nsz ? " z W24" : "")} na semaforze {a.Nazwa} (dopóki trzymany przycisk).");
    }

    /// <summary>Przekazanie rejonu manewrowego do obsługi lokalnej (Rm + Ln): zwrotnice graniczne muszą stać w położeniu ochronnym.</summary>
    string PrzekazRejon(RejonStan r)
    {
        if (r.Lokalny) return Msg($"Rejon manewrowy {r.Nazwa} już w obsłudze lokalnej.");
        foreach (var z in r.Zwr)
        {
            if (z.Utwierdzona) return Msg($"Rejon {r.Nazwa}: zwrotnica {z.Nazwa} utwierdzona (przebieg albo ochrona) – przekazanie niemożliwe.");
            if (z.Cel != null) return Msg($"Rejon {r.Nazwa}: zwrotnica {z.Nazwa} w trakcie przekładania.");
            if (z.Lokalna) return Msg($"Rejon {r.Nazwa}: zwrotnica {z.Nazwa} już w obsłudze lokalnej (Ln) – najpierw Zw.");
        }
        foreach (var (z, p) in r.Ochr)
            if (!z.W(p)) return Msg($"Rejon {r.Nazwa}: zwrotnica graniczna {z.Nazwa} nie stoi w położeniu ochronnym {Zn(p)} – ustaw ją przed przekazaniem.");
        foreach (var z in r.Zwr) { z.Lokalna = true; z.Rejon = r; }
        foreach (var (z, _) in r.Ochr) z.OchronaRejonu.Add(r);
        r.Lokalny = true;
        return Msg($"Rejon manewrowy {r.Nazwa} przekazany do obsługi lokalnej (zwrotnice {string.Join(", ", r.Zwr.Select(z => z.Nazwa))}).");
    }

    string OdwolajRejon(RejonStan r)
    {
        if (!r.Lokalny) return Msg($"Rejon manewrowy {r.Nazwa} nie jest w obsłudze lokalnej.");
        var bez = r.Zwr.FirstOrDefault(z => !z.Kontrola);
        if (bez != null) return Msg($"Rejon {r.Nazwa}: zwrotnica {bez.Nazwa} bez kontroli położenia – odwołanie niemożliwe.", true);
        foreach (var z in r.Zwr) { z.Lokalna = false; z.Rejon = null; }
        foreach (var (z, _) in r.Ochr) z.OchronaRejonu.Remove(r);
        r.Lokalny = false;
        return Msg($"Rejon manewrowy {r.Nazwa} odwołany z obsługi lokalnej.");
    }

    /// <summary>Instruktor: przestawienie na miejscu zwrotnicy w obsłudze lokalnej (Ln albo rejon manewrowy).</summary>
    public string PrzestawLokalnie(ZwrotnicaStan z)
    {
        if (!z.Lokalna) return Msg($"Zwrotnica {z.Nazwa} nie jest w obsłudze lokalnej.");
        if (z.Rozpruta || z.Uziemienie || z.Cel != null) return Msg($"Zwrotnica {z.Nazwa}: przestawienie na miejscu niemożliwe.");
        if (!PradPozwala(z)) return Msg($"Zwrotnica {z.Nazwa}: pracują inne napędy, prąd nastawczy byłby za duży – powtórz za chwilę.");
        var p = z.Pol == Pol.Plus ? Pol.Minus : Pol.Plus;
        if (z.Para is { } q && !q.W(z.PolPary(p)) && (q.Utwierdzona || q.Zablokowana || q.Rozpruta || q.Uziemienie))
            return Msg($"Zwrotnica {z.Nazwa}: sprzężona {q.Nazwa} utwierdzona albo zamknięta – przestawienie na miejscu niemożliwe.");
        Rusz(z, p);
        return Msg($"Obsługa lokalna: zwrotnica {z.Nazwa} przestawiana na {Zn(p)}.");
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
        var dop = drogi.Where(Dopuszczalna).ToList();
        if (dop.Count == 0)
        {
            var wym0 = Wymagania(drogi[0]);
            if (drogi.All(d => SprzecznaPara(Wymagania(d))))
            {
                var g = wym0.First(w => w.Z.Para is { } q && wym0.Any(x => x.Z == q && x.P != w.Z.PolPary(w.P))).Z;
                return Msg($"Przebieg {a.Nazwa} – {b.Nazwa} niemożliwy: zwrotnice sprzężone {g.Nazwa} i {g.Para?.Nazwa} musiałyby stać w niezgodnych położeniach.");
            }
            var blok = wym0.FirstOrDefault(w => w.Z.Lokalna || (w.Z.Zablokowana && w.Z.Pol != w.P)).Z;
            return Msg($"Przebieg {a.Nazwa} – {b.Nazwa} niemożliwy: zwrotnica {blok?.Nazwa} zamknięta w innym położeniu albo w obsłudze lokalnej.");
        }
        var droga = WybierzDroge(a, man, dop);
        var wym = Wymagania(droga).GroupBy(w => w.Z).Select(g => g.First()).ToList();

        var odc = OdcinkiDrogi(droga);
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
            if (WInnymPrzebiegu(z)) return Msg($"Przebieg {a.Nazwa} – {b.Nazwa}: zwrotnica {z.Nazwa} utwierdzona w grze w przebiegu nastawionym poza pulpitem – przebieg sprzeczny, nastaw po jego zwolnieniu.", true);
            if (z.Ochrona.Any(r => r.Ochr.Any(x => x.Z == z && x.P != w.P))) return Msg($"Zwrotnica {z.Nazwa} utwierdzona jako ochrona boczna innego przebiegu.");
            if (!z.W(w.P) && z.Odc?.Zajety == true) return Msg($"Zwrotnica {z.Nazwa} na zajętym odcinku – nie można jej przestawić.");
        }

        // zwrotnice sprzężone ze zwrotnicami drogi (same spoza drogi): przestawiają się z parą i są utwierdzane jak ochronne – nie należą do drogi
        var sprz = wym.Where(w => w.Z.Para is { } q && !wym.Any(x => x.Z == q)).Select(w => (Z: w.Z.Para, P: w.Z.PolPary(w.P), Dla: w.Z)).ToList();

        // ochrona boczna: dla każdej zwrotnicy w drodze – od nieużywanej nogi na zewnątrz; przebieg manewrowy jej nie wymaga (BN-79/3506-33 p. 3.1.6 a)
        var naDrodze = new HashSet<Kostka>(droga.Select(k => k.K)) { a };
        var surowe = new List<(ZwrotnicaStan Z, Pol P, ZwrotnicaStan Dla)>();
        var ochrSyg = new List<(SygnalizatorStan S, ZwrotnicaStan Dla)>();
        foreach (var kr in droga.Where(k => !man && k.K.Typ == TypKostki.Zwrotnica))
        {
            var dla = Zwrotnice[kr.K];
            var noga = new[] { kr.K.Plus, kr.K.Minus }.First(n => n != kr.Wej && n != kr.Wyj);
            var lista = new List<(ZwrotnicaStan Z, Pol P)>();
            OchronaBoczna(kr.K, noga, naDrodze, lista, s => ochrSyg.Add((s, dla)));
            foreach (var (oz, op) in lista) surowe.Add((oz, op, dla));
        }
        // zwrotnica ochronna wjeżdżana od obu nóg (żądana w obu położeniach) nie chroni – w każdym położeniu prowadzi ku drodze;
        // ochrony szuka się dalej, za jej ostrzem (domysł D1a). Tak samo zwrotnica spoza drogi, którą przebieg ustawia przez sprzężenie
        // w innym położeniu, niż żądałaby ochrona – nie chroni, ochrona dalej za jej ostrzem (domysł). Także zwrotnica utwierdzona
        // w innym położeniu jako ochrona innego przebiegu (albo sprzężona z jego zwrotnicą) – ochrona dalej za nią (decyzja właściciela
        // 2026-12-16: „Tak, szukaj dalej”); stoi przy tym utwierdzona, więc nie zmieni położenia, póki tamten przebieg jej nie zwolni.
        bool InnaOchrona(ZwrotnicaStan z, Pol p) => z.Ochrona.Any(r => r.Ochr.Any(x => x.Z == z && x.P != p));
        var zaOstrzem = new HashSet<ZwrotnicaStan>();
        for (int iter = 0; iter < 20; iter++)
        {
            var obie = surowe.GroupBy(o => o.Z).Where(g => !naDrodze.Contains(g.Key.K) &&
                (g.Select(o => o.P).Distinct().Count() > 1 || sprz.Any(w => w.Z == g.Key && g.Any(o => o.P != w.P)) ||
                 g.Any(o => InnaOchrona(o.Z, o.P) && !sprz.Any(w => w.Z == o.Z)))).Select(g => g.Key).ToList();
            if (obie.Count == 0) break;
            foreach (var oz in obie)
            {
                var dla = surowe.First(o => o.Z == oz).Dla;
                surowe.RemoveAll(o => o.Z == oz);
                if (!zaOstrzem.Add(oz)) continue;
                var dalej = new HashSet<Kostka>(naDrodze) { oz.K };
                var lista = new List<(ZwrotnicaStan Z, Pol P)>();
                OchronaBoczna(oz.K, oz.K.Wsp, dalej, lista, s => ochrSyg.Add((s, dla)));
                foreach (var (z2, p2) in lista) if (!zaOstrzem.Contains(z2)) surowe.Add((z2, p2, dla));
            }
        }

        surowe.AddRange(sprz);
        // zwrotnica ochronna przestawia też swoją sprzężoną – ta musi dać się ustawić i jest utwierdzana razem z nią
        foreach (var (oz, op, dla) in surowe.ToList())
            if (oz.Para is { } q && !surowe.Any(s => s.Z == q && s.P == oz.PolPary(op))) surowe.Add((q, oz.PolPary(op), dla));

        var ochr = new List<(ZwrotnicaStan Z, Pol P, ZwrotnicaStan Dla)>();
        foreach (var (oz, op, dla) in surowe)
        {
            string pow = null;
            if (wym.Any(w => w.Z == oz && w.P != op)) pow = "leży w drodze przebiegu w innym położeniu";
            else if (surowe.Any(s => s.Z == oz && s.P != op)) pow = $"sprzężona z {oz.Para?.Nazwa} – ochrona wymaga obu położeń";
            else if (oz.Lokalna) pow = "w obsłudze lokalnej";
            else if (oz.Zablokowana && oz.Pol != op) pow = oz.Zamknieta ? "zamknięta (STOP) w innym położeniu" : "w położeniu ochronnym rejonu manewrowego";
            else if (oz.Rozpruta || oz.BrakKontroli) pow = "bez kontroli położenia";
            else if (oz.Uziemienie) pow = "zwarcie doziemne";
            else if (oz.Przebieg != null && oz.Przebieg.Zwr.Any(x => x.Z == oz && x.P != op)) pow = $"w przebiegu {oz.Przebieg.Opis}";
            else if (oz.Ochrona.Any(r => r.Ochr.Any(x => x.Z == oz && x.P != op))) pow = "ochrona innego przebiegu w innym położeniu";
            else if (!oz.W(op) && oz.Odc?.Zajety == true) pow = "na zajętym odcinku";
            else if (!oz.W(op) && WInnymPrzebiegu(oz)) pow = "utwierdzona w grze w przebiegu nastawionym poza pulpitem";
            if (pow != null)
                return Msg((sprz.Contains((oz, op, dla)) ? $"Przebieg {a.Nazwa} – {b.Nazwa}: zwrotnica {oz.Nazwa} sprzężona z {dla.Nazwa} ({Zn(op)})" : $"Brak ochrony bocznej zwrotnicy {dla.Nazwa}: zwrotnica {oz.Nazwa} ({Zn(op)})") + $" {pow} – nastawianie przerwane.");
            if (!wym.Any(w => w.Z == oz) && !ochr.Any(o => o.Z == oz && o.P == op)) ochr.Add((oz, op, dla));
        }

        var r = Utworz(a, b, man, droga, odc, wym.Select(w => (w.Z, w.P)), ochr, new bool[odc.Count]);
        r.OchrSyg.AddRange(ochrSyg.Distinct());
        return Msg($"Przebieg {(man ? "manewrowy" : "pociągowy")} {r.Opis} – nastawianie.");
    }

    /// <summary>Przebieg z gotową drogą: zajmuje odcinki i zwrotnice niezwolnionych sekcji (<paramref name="zwolniony"/>).</summary>
    PrzebiegStan Utworz(Kostka a, Kostka b, bool man, List<Krok> droga, List<OdcinekStan> odc, IEnumerable<(ZwrotnicaStan Z, Pol P)> wym,
        List<(ZwrotnicaStan Z, Pol P, ZwrotnicaStan Dla)> ochr, bool[] zwolniony)
    {
        var r = new PrzebiegStan
        {
            Pocz = a, Koniec = b, Manewrowy = man, Droga = droga, Odcinki = odc,
            Zwolniony = zwolniony, Przejechany = new bool[odc.Count], Stan = StanPrzebiegu.Nastawianie,
        };
        bool Wolna(OdcinekStan o) => o != null && odc.IndexOf(o) is >= 0 and var i && zwolniony[i];
        r.Sygnaly.Add((Sygnalizatory[a], 0, man ? Syg.Manewrowy : Syg.Pociagowy));
        for (int i = 0; i < droga.Count; i++)
        {
            var k = droga[i].K;
            if (k == b || k.Typ != TypKostki.Sygnalizator || droga[i].Wyj != k.Kierunek) continue;
            int od = i + 1 < droga.Count ? odc.IndexOf(Odc(droga[i + 1].K, droga[i + 1].Wej)) : odc.Count - 1;
            r.Sygnaly.Add((Sygnalizatory[k], Math.Max(0, od), k.JestSemaforem && !man ? Syg.Pociagowy : Syg.Manewrowy));
        }
        r.Zwr.AddRange(wym);
        r.Ochr.AddRange(ochr);

        foreach (var o in odc) if (!Wolna(o)) o.Przebieg = r;
        foreach (var (z, _) in r.Zwr) if (!Wolna(z.Odc)) z.Przebieg = r;
        foreach (var o in ochr) if (!Wolna(o.Dla.Odc) && !o.Z.Ochrona.Contains(r)) o.Z.Ochrona.Add(r);
        Przebiegi.Add(r);
        return r;
    }

    /// <summary>
    /// Przebieg nastawiony wcześniej z tego pulpitu (przed ponownym uruchomieniem), który gra nadal trzyma – odtworzony od razu jako
    /// utwierdzony, bez przekładania zwrotnic. null – nie da się (inna droga, odcinek w innym przebiegu).
    /// </summary>
    internal PrzebiegStan Odtworz(ZapisPrzebiegu s)
    {
        if (Obiekt(s.Pocz) is not { } a || Obiekt(s.Koniec) is not { } b || Przebiegi.Any(x => x.Pocz == a)) return null;
        var droga = Szukaj(a, b, s.Manewrowy).FirstOrDefault(d => Wymagania(d) is var w && w.Select(x => x.Z).Distinct().Count() == s.Zwr.Count &&
            w.All(x => x.Z.Nazwa != null && s.Zwr.TryGetValue(x.Z.Nazwa, out var plus) && plus == (x.P == Pol.Plus)));
        if (droga == null) return null;
        var odc = OdcinkiDrogi(droga);
        if (s.Zwolniony?.Length != odc.Count || s.Przejechany?.Length != odc.Count) return null;
        if (odc.Where((o, i) => !s.Zwolniony[i] && o.Przebieg != null).Any()) return null;
        var ochr = s.Ochr.Select(o => (Z: Zwrotnice.Values.FirstOrDefault(z => z.Nazwa == o.Z), P: o.Plus ? Pol.Plus : Pol.Minus, Dla: Zwrotnice.Values.FirstOrDefault(z => z.Nazwa == o.Dla)))
            .Where(o => o.Z != null && o.Dla != null).ToList();
        var r = Utworz(a, b, s.Manewrowy, droga, odc, Wymagania(droga).GroupBy(w => w.Z).Select(g => (g.Key, g.First().P)), ochr, (bool[])s.Zwolniony.Clone());
        s.Przejechany.CopyTo(r.Przejechany, 0);
        r.Stan = StanPrzebiegu.Utwierdzony;
        r.Samoczynny = s.Samoczynny; r.Otwarty = s.Otwarty; r.Wykorzystany = s.Wykorzystany; r.Zcz = s.Zcz;
        for (int i = 0; i < r.Sygnaly.Count && i < (s.Sygnaly?.Length ?? 0); i++)
        {
            var (sg, od, sygnal) = r.Sygnaly[i];
            if (s.Sygnaly[i] && !sg.Zamkniety && !r.Przejechany[Math.Min(od, odc.Count - 1)] && !r.Zwolniony[Math.Min(od, odc.Count - 1)]) sg.Sygnal = sygnal;
        }
        return r;
    }

    bool Dopuszczalna(List<Krok> d) => Wymagania(d) is var wym && wym.All(w => !w.Z.Lokalna && !(w.Z.Zablokowana && w.Z.Pol != w.P)) && !SprzecznaPara(wym);

    /// <summary>Droga przez obie zwrotnice pary sprzężonej w niezgodnych położeniach.</summary>
    static bool SprzecznaPara(List<(ZwrotnicaStan Z, Pol P, bool Wybor)> wym) => wym.Any(w => w.Z.Para is { } q && wym.Any(x => x.Z == q && x.P != w.Z.PolPary(w.P)));

    /// <summary>
    /// Droga dopuszczalna o wariancie zasadniczym: najpierw wg tablicy przebiegów (tylko pociągowe), potem wg ustawień zwrotnic,
    /// potem najkrótsza; null, gdy żadnej nie ma.
    /// </summary>
    public List<Krok> WybierzDroge(Kostka a, bool man, IEnumerable<List<Krok>> drogi) => drogi.Where(Dopuszczalna)
        .OrderBy(d => man ? (0, 0) : OdstepstwaOdTablicy(a, d))
        .ThenBy(d => Wymagania(d).Count(w => w.Wybor && w.P != (w.Z.K.ZasadniczoMinus ? Pol.Minus : Pol.Plus))).ThenBy(d => d.Count).FirstOrDefault();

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
    void OchronaBoczna(Kostka start, Kier noga, HashSet<Kostka> naDrodze, List<(ZwrotnicaStan Z, Pol P)> wym, Action<SygnalizatorStan> sygnalizator)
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
                    sygnalizator(Sygnalizatory[k]);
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
        // tylko sekcje jeszcze utwierdzone: zwrotnicę zwolnioną za pociągiem może już przestawiać inny przebieg
        foreach (var (z, p) in r.Zwr.Where(x => x.Z.Przebieg == r).Concat(r.Ochr.Where(o => o.Z.Ochrona.Contains(r)).Select(o => (o.Z, o.P))))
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

    /// <summary>
    /// Zgoda blokady liniowej na sygnał zezwalający na <paramref name="s"/>: semafor wypuszczający na szlak – warunki wyjazdu, semafor
    /// wjazdowy z tego szlaku – warunki wjazdu. Sprawdzana tylko przy podawaniu sygnału (zestyki w obwodzie sygnałowym), nigdy potem:
    /// przeciwwtórność odpada właśnie od podanego sygnału i nie może go zgasić.
    /// </summary>
    bool ZgodaBlokady(PrzebiegStan r, SygnalizatorStan s, out string pow)
    {
        pow = null;
        if (r.Manewrowy) return true;
        if (BlokadaStan.Wypuszczajacy(r) == s && BlokadaWyjazdu(r) is { } b && !b.WyjazdMozliwy(out pow)) { pow = $"szlak {b.Szlak.Nazwa} – {pow}"; return false; }
        if (Blokady.Values.FirstOrDefault(x => x.Wjazdowy == s) is { } w && !w.WjazdMozliwy(out pow)) { pow = $"szlak {w.Szlak.Nazwa} – {pow}"; return false; }
        return true;
    }

    bool Otworz(PrzebiegStan r, bool cicho)
    {
        if (r.Wykorzystany || r.Zcz >= 0 || r.Otwarty) return false;
        if (!Warunki(r, out var pow)) { if (!cicho) Msg($"Sygnał zezwalający na {r.Pocz.Nazwa} niemożliwy: {pow}.", true); return false; }
        // przebieg manewrowy nie wymaga kontroli zajętości (BN-79/3506-33 p. 3.1.6 a)
        var zaj = r.Manewrowy ? null : r.Odcinki.FirstOrDefault(o => o.Zajety);
        if (zaj != null) { if (!cicho) Msg($"Przebieg {r.Opis}: odcinek {zaj.Nazwa} zajęty – sygnał Stój."); return false; }
        if (r.Sygnaly[0].S.Zamkniety) { if (!cicho) Msg($"Przebieg {r.Opis}: sygnalizator {r.Pocz.Nazwa} zamknięty (STOP)."); return false; }
        if (!ZgodaBlokady(r, r.Sygnaly[0].S, out pow)) { if (!cicho) Msg($"Przebieg {r.Opis}: na {r.Pocz.Nazwa} sygnał Stój – {pow}."); return false; }
        // przebieg złożony: na szlak wypuszcza ostatni semafor, pozostałe otwierają się normalnie (domysł)
        var wyp = BlokadaStan.Wypuszczajacy(r);
        r.CzekaNaBlokade = wyp != null && wyp != r.Sygnaly[0].S && !ZgodaBlokady(r, wyp, out pow) ? wyp : null;
        if (r.CzekaNaBlokade != null) Msg($"Przebieg {r.Opis}: na {wyp.Nazwa} sygnał Stój – {pow}.");
        foreach (var (s, _, sygnal) in r.Sygnaly)
            if (!s.Zamkniety && !s.Sz && s != r.CzekaNaBlokade) s.Sygnal = sygnal;
        r.Otwarty = true;
        if (wyp != null && wyp.Sygnal == Syg.Pociagowy) BlokadaWyjazdu(r)?.SygnalPodany();
        for (int i = 0; i < r.Odcinki.Count; i++)
            if (r.Odcinki[i].Zajety) r.Przejechany[i] = true; // manewr na tor zajęty
        return true;
    }

    /// <summary>Semafor wstrzymany przez blokadę (przebieg złożony): sygnał, gdy blokada już pozwala.</summary>
    void PonowBlokade(PrzebiegStan r)
    {
        var s = r.CzekaNaBlokade;
        int od = r.Sygnaly.First(x => x.S == s).Od;
        if (r.Przejechany[od] || r.Zwolniony[od]) { r.CzekaNaBlokade = null; return; }
        if (s.Zamkniety || s.Sz || r.Odcinki.Skip(od).Any(o => o.Zajety) || !Warunki(r, out _) || !ZgodaBlokady(r, s, out _)) return;
        r.CzekaNaBlokade = null;
        s.Sygnal = Syg.Pociagowy;
        BlokadaWyjazdu(r)?.SygnalPodany();
        Msg($"Przebieg {r.Opis}: sygnał zezwalający na {s.Nazwa} – blokada szlaku {r.Koniec.Nazwa} pozwala.");
    }

    void ZamknijSygnaly(PrzebiegStan r)
    {
        r.CzekaNaBlokade = null;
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
            if (z.Czas <= 0 && PolozenieZGry?.Invoke(z) != true) { z.Pol = z.Cel.Value; z.Cel = null; }
        }
        foreach (var p in Pociagi.ToList())
        {
            p.Tick(this, dt);
            if (p.Gotowy) Pociagi.Remove(p);
        }
        foreach (var r in Przebiegi.ToList()) Obsluz(r, dt);
        foreach (var b in Blokady.Values) b.Tick(dt);
        foreach (var o in Odcinki.Values) o.Poprz = o.Tabor;
        LiczPrad(dt);
    }

    /// <summary>
    /// Kolejność przestawiania przy nastawianiu przebiegowym: od końca przebiegu do początku, po każdej zwrotnicy drogi –
    /// zwrotnice, które dają jej ochronę boczną (domysł D12).
    /// </summary>
    static List<(ZwrotnicaStan Z, Pol P)> KolejnoscZwrotnic(PrzebiegStan r) =>
        Enumerable.Reverse(r.Zwr).SelectMany(w => r.Ochr.Where(o => o.Dla == w.Z).Select(o => (o.Z, o.P)).Prepend(w)).Distinct().ToList();

    void Obsluz(PrzebiegStan r, double dt)
    {
        r.Czas += dt;
        if (r.Stan == StanPrzebiegu.Nastawianie)
        {
            // zwrotnice ruszają kolejno: następna, gdy pozwala na to prąd nastawczy całej stacji (najwyżej dwa napędy naraz)
            var kolej = KolejnoscZwrotnic(r);
            int ulozone = kolej.Count(x => x.Z.W(x.P));
            if (ulozone > r.Ulozone) { r.Ulozone = ulozone; r.Czas = 0; }
            foreach (var (z, p) in kolej)
            {
                if (z.W(p) || z.Cel == p || z.Rozpruta || z.BrakKontroli || z.Lokalna || z.Uziemienie || z.Zablokowana || z.Odc?.Zajety == true) continue;
                // gra trzyma ją jeszcze po poprzednim przebiegu – pozostałe mogą iść, czekanie nie liczy się do limitu
                if (GraZwalnia(z)) { r.Czas = 0; continue; }
                if (PradPozwala(z)) Rusz(z, p);
                // zasilanie zajęte przez inne przebiegi – czekanie nie liczy się do limitu nastawiania
                else if (!kolej.Any(x => x.Z.Cel == x.P)) r.Czas = 0;
                break;
            }
            if (ulozone == kolej.Count)
            {
                r.Stan = StanPrzebiegu.Utwierdzony;
                Msg($"Przebieg {r.Opis} utwierdzony.");
                Otworz(r, false);
            }
            else if (r.Czas > CzasNastawiania)
            {
                Msg($"Przebieg {r.Opis} nie nastawił się ({CzasNastawiania:0} s bez ułożenia kolejnej zwrotnicy) – zwolniony.", true);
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

        // jazda: wjazd na odcinek przebiegu pociągowego zamyka sygnalizatory przed nim
        for (int i = 0; i < r.Odcinki.Count; i++)
        {
            var o = r.Odcinki[i];
            if (!r.Otwarty || r.Zwolniony[i] || !o.Tabor || o.Poprz) continue;
            r.Przejechany[i] = true;
            r.Wykorzystany = true;
            if (r.Manewrowy) continue;
            foreach (var (s, od, _) in r.Sygnaly)
                if (od <= i && !s.Sz) s.Sygnal = Syg.Stoj;
        }

        if (r.Manewrowy && r.Otwarty) ZgasManewrowe(r);

        // utrata kontroli zwrotnicy przy sygnale zezwalającym – sygnał cofnięty, przebieg do zwolnienia Zcz / Zw
        if (r.Sygnaly.Any(s => s.S.Sygnal is Syg.Pociagowy or Syg.Manewrowy) && !Warunki(r, out var pow))
        {
            ZamknijSygnaly(r);
            r.Wykorzystany = true;
            Msg($"Sygnał zezwalający {r.Pocz.Nazwa} cofnięty: {pow}.", true);
        }

        if (!r.Otwarty && !r.Wykorzystany) { Otworz(r, true); return; }
        if (r.CzekaNaBlokade != null) PonowBlokade(r);

        // odcinki bez zajętości: pociąg jest już na dalszym odcinku
        if (ZajetoscNieznana != null && r.Wykorzystany)
            for (int i = r.Odcinki.Count - 1, dalej = 0; i >= 0; i--)
            {
                if (!ZajetoscNieznana(r.Odcinki[i])) { if (r.Przejechany[i]) dalej++; continue; }
                // za nim nie ma już odcinka z zajętością (np. szlak bez obwodu) – wystarczy zwolnienie poprzedniego
                bool ostatnie = Enumerable.Range(i + 1, r.Odcinki.Count - i - 1).All(j => ZajetoscNieznana(r.Odcinki[j]));
                if (dalej > 0 || ostatnie && i > 0 && r.Przejechany[i - 1] && !r.Odcinki[i - 1].Zajety) r.Przejechany[i] = true;
            }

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

        // zwalnianie kolejne: odcinek zajęty i zwolniony, sygnał Stój, poprzednia sekcja zwolniona; przebieg pociągowy – także następna
        // sekcja zajęta, a koniec przebiegu z opóźnieniem (BN-79/3506-33 p. 3.1.5 c, f)
        var start = r.Sygnaly[0].S;
        for (int i = 0; i < r.Odcinki.Count; i++)
        {
            if (r.Zwolniony[i]) continue;
            bool ost = i == r.Odcinki.Count - 1;
            bool ok = r.Przejechany[i] && (i == 0 || r.Zwolniony[i - 1]) && start.Sygnal == Syg.Stoj;
            if (ok && r.Manewrowy) ok = ost || !r.Odcinki[i].Zajety;
            else if (ok && ost) ok = (r.CzasKonca += dt) >= CzasZwolnieniaKonca;
            else if (ok) ok = !r.Odcinki[i].Zajety && r.Przejechany[i + 1];
            if (!ok) break;
            ZwolnijOdcinek(r, i);
        }
        if (r.Zwolniony.All(x => x))
        {
            Msg($"Przebieg {r.Opis} zwolniony po przejeździe.");
            ZwolnijCaly(r);
        }
    }

    /// <summary>
    /// Sygnał „manewrowanie dozwolone” gaśnie po zjechaniu taboru z pierwszego odcinka za sygnalizatorem (BN-79/3506-33 p. 3.1.6 c).
    /// Gdy ten odcinek jest ostatnim w przebiegu, tabor z niego nie zjeżdża – sygnał gaśnie po wjechaniu całego taboru, czyli po
    /// zwolnieniu odcinka dojazdowego (domysł D11).
    /// </summary>
    void ZgasManewrowe(PrzebiegStan r)
    {
        foreach (var (s, od, _) in r.Sygnaly)
        {
            if (s.Sygnal != Syg.Manewrowy || od >= r.Odcinki.Count) continue;
            var o = r.Odcinki[od];
            var doj = od > 0 ? r.Odcinki[od - 1] : Odc(r.Pocz);
            if (doj == o || doj != null && ZajetoscNieznana?.Invoke(doj) == true) doj = null;
            if (doj?.Zajety == true) r.DojazdZajety.Add(s);
            if (!r.Przejechany[od]) continue;
            bool zjechal = !o.Zajety;
            bool wjechal = od == r.Odcinki.Count - 1 && doj?.Zajety != true && (r.Wykorzystany || r.DojazdZajety.Contains(s));
            if (!zjechal && !wjechal) continue;
            r.Wykorzystany = true;
            s.Sygnal = Syg.Stoj;
        }
    }

    // ───────────────────────── instruktor ─────────────────────────

    public void UstawZajetosc(OdcinekStan o, bool zaj)
    {
        if (o == null || o.Tabor == zaj) return;
        o.Zajety = zaj;
        Msg($"Instruktor: odcinek {o.Nazwa} {(zaj ? "zajęty" : o.Zajety ? "bez taboru – błąd licznika osi, nadal wskazuje zajętość" : "wolny")}.");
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
    PrzebiegStan przebieg;
    /// <summary>Koniec przebiegu, którym pociąg jedzie (kostka szlaku – wyjazd); null – pociąg jeszcze czeka.</summary>
    public Kostka Cel => przebieg?.Koniec;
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
            przebieg = r;
            Trasa = r.Odcinki.ToList();
            Wyjazd = r.Koniec.Typ == TypKostki.Szlak;
            t = 1.0;
        }
        t -= dt;
        if (t > 0) return;
        if (Glowa + 1 < Trasa.Count)
        {
            // przebieg złożony: semafor po drodze jeszcze na Stój (czeka na blokadę) – pociąg staje przed nim
            if (Glowa >= 0 && przebieg.CzekaNaBlokade is { Sz: false } c && przebieg.Sygnaly.Any(s => s.S == c && s.Od == Glowa + 1)) return;
            var poprz = Glowa >= 0 ? Trasa[Glowa] : Postoj;
            Glowa++;
            Trasa[Glowa].Zajety = true;
            if (poprz != null && poprz != Trasa[Glowa]) doZwolnienia.Add((poprz, CzasOgona));
            t = CzasOdcinka;
        }
        else
        {
            if (Wyjazd && Glowa >= 0 && !(z.Blokady.TryGetValue(Cel, out var bl) && bl.PociagZeStacji(Trasa[Glowa]))) doZwolnienia.Add((Trasa[Glowa], CzasOgona));
            Koniec = true;
        }
    }
}
