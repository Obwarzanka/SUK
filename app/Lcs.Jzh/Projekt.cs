// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lcs.Jzh;

/// <summary>Rodzaj kostki pulpitu JZH-111.</summary>
public enum TypKostki
{
    /// <summary>Tor: prosty, ukośny, łuk albo skrzyżowanie (kilka par punktów).</summary>
    Tor,
    /// <summary>Zwrotnica (moduł CVL): koniec wspólny, plus (zasadniczy) i minus.</summary>
    Zwrotnica,
    /// <summary>Sygnalizator z przyciskiem adresowym (moduły HSLF, HSL, DSL).</summary>
    Sygnalizator,
    /// <summary>Granica stacji – wyjazd na szlak, z przyciskiem adresowym (koniec przebiegu wyjazdowego).</summary>
    Szlak,
    /// <summary>Kozioł oporowy, opcjonalnie z przyciskiem adresowym (koniec przebiegu manewrowego).</summary>
    Koziol,
    /// <summary>Przycisk rozkazu (grupa poza schematem torów).</summary>
    Przycisk,
    /// <summary>Lampka zbiorcza (np. Uziemienie).</summary>
    Lampa,
    /// <summary>Licznik (Sz, NSz, Zcz).</summary>
    Licznik,
    /// <summary>Napis na pulpicie.</summary>
    Napis,
    /// <summary>Rejon manewrowy (Rm) – przycisk adresowy i lampka żółta; przekazanie do obsługi lokalnej: Rm + Ln, odwołanie: Rm + Zw.</summary>
    Rejon,
    /// <summary>Peron – prostokąt z podpisem, na kilka kostek (Szerokosc).</summary>
    Peron,
    /// <summary>Przycisk blokady liniowej jednego szlaku (Po, Ko, Poz, dPo…), opcjonalnie z lampką – działa sam, bez przycisku adresowego.</summary>
    PrzyciskBlokady,
    /// <summary>Lampka albo szczelina blokady liniowej (Pwl, kTor, blok Po / Poz / Ko…).</summary>
    LampkaBlokady,
    /// <summary>Tor szlaku ze stanem blokady: strzałki kierunku (SBL, Eap) albo trzy szczeliny bloków (typ C); może mieć przycisk adresowy szlaku.</summary>
    StrzalkiBlokady,
    /// <summary>Amperomierz prądu nastawczego zwrotnic – kwadrat o boku Szerokosc kostek, kostka to lewe górne pole.</summary>
    Amperomierz,
}

/// <summary>Typ blokady liniowej szlaku (PLAN_BLOKADY_JZH.md § 1).</summary>
public enum TypBlokady
{
    /// <summary>Bez blokady – telefoniczne zapowiadanie pociągów.</summary>
    Brak,
    /// <summary>Półsamoczynna przekaźnikowa jednokierunkowa („dwuokienkowa”): Po, Ko, Pwl.</summary>
    C1,
    /// <summary>Półsamoczynna przekaźnikowa typu C, dwukierunkowa („trzyokienkowa”): Po, Ko, Poz, Pwl. Moduł MBL.</summary>
    C,
    /// <summary>Półsamoczynna dwukierunkowa Eap: Wbl, Poz, Ko; blok początkowy samoczynny.</summary>
    Eap,
    /// <summary>Samoczynna dwukierunkowa Eac (i podobne): Wbl, Pzk, Zwbl, A, STOP, odstępy.</summary>
    Eac,
    /// <summary>Samoczynna jednokierunkowa.</summary>
    Sbl1,
    /// <summary>JZB-111 (IZB-111), moduł LBL – jeszcze bez logiki, działa jak <see cref="Brak"/>.</summary>
    Jzb111,
}

/// <summary>Kierunek blokady widziany z tej stacji.</summary>
public enum KierBlokady { Brak, Wyjazd, Przyjazd }

/// <summary>Blokada liniowa jednego szlaku. Ustawia projektant; szlak bez wpisu działa bez blokady.</summary>
public sealed class BlokadaSzlaku
{
    /// <summary>Nazwa kostki szlaku.</summary>
    public string Szlak { get; set; }
    public TypBlokady Typ { get; set; }
    /// <summary>Blokada jednokierunkowa (C1, Sbl1): stały kierunek.</summary>
    public KierBlokady Kierunek { get; set; }
    /// <summary>Typ C: w stanie początkowym pozwolenie jest na tej stacji.</summary>
    public bool PozwoleniePocz { get; set; }
    /// <summary>Semafor wjazdowy z tego szlaku (nazwa).</summary>
    public string SemaforWjazdowy { get; set; }
    /// <summary>Odcinek stwierdzający wjazd (zajęcie i zwolnienie); puste – pierwszy odcinek za semaforem wjazdowym.</summary>
    public string OdcinekZaWjazdem { get; set; }
    /// <summary>SBL: odstępy (odcinki izolowane) od stacji w stronę sąsiada.</summary>
    public List<string> Odstepy { get; set; }
    /// <summary>Typ C, C1: blok początkowy samoczynnie po zwolnieniu przebiegu wyjazdowego (Ie-10 § 28); bez tego – przycisk Po.</summary>
    public bool PoSamoczynne { get; set; }
    /// <summary>Nazwa posterunku sąsiedniego, do komunikatów.</summary>
    public string Sasiad { get; set; }

    public BlokadaSzlaku Kopia()
    {
        var b = (BlokadaSzlaku)MemberwiseClone();
        if (Odstepy != null) b.Odstepy = new List<string>(Odstepy);
        return b;
    }
}

/// <summary>Przyciski, lampki i liczniki blokad liniowych oraz to, które mają sens przy danym typie.</summary>
public static class FunkcjeBlokady
{
    public const string Po = "Po", Ko = "Ko", Poz = "Poz", dPo = "dPo", dKo = "dKo", Wbl = "Wbl", oWbl = "oWbl", Pzk = "Pzk", Zwbl = "Zwbl", Aw = "Aw", Stop = "STOPbl", Zer = "Zer";
    public const string Pwl = "Pwl", kTor = "kTor", Wjazd = "Wjazd", Odjazd = "Odjazd", Przyjazd = "Przyjazd";

    public static readonly (string Kod, string Opis)[] Przyciski =
    {
        (Po, "blok początkowy – po wyprawieniu pociągu"),
        (Ko, "blok końcowy – po wjeździe pociągu"),
        (Poz, "blok pozwolenia – oddanie pozwolenia sąsiadowi (typ C), zgoda na kierunek (Eap)"),
        (dPo, "doraźne zwolnienie bloku początkowego – po wyjeździe na Sz lub rozkaz (licznik)"),
        (dKo, "doraźne zwolnienie bloku końcowego – przed wjazdem na Sz lub rozkaz (licznik)"),
        (Wbl, "włączenie blokady – żądanie kierunku wyjazdowego; odwołanie zamknięcia toru"),
        (oWbl, "odwołanie żądania kierunku (wyciągnięcie Wbl)"),
        (Pzk, "pozwolenie na kierunek żądany przez sąsiada"),
        (Zwbl, "zwolnienie kierunku blokady – stacja przyjmująca (licznik)"),
        (Aw, "awaryjna zmiana kierunku – przycisk plombowany (licznik)"),
        (Stop, "zamknięcie toru szlakowego"),
        (Zer, "zerowanie liczników osi odstępów – przy zajętości bez taboru (licznik)"),
    };

    public static readonly (string Kod, string Opis)[] Lampki =
    {
        (Po, "blok początkowy: biała – odblokowany, czerwona – zablokowany"),
        (Poz, "blok pozwolenia: biała – pozwolenie u nas, czerwona – u sąsiada"),
        (Ko, "blok końcowy: biała – odblokowany (pociąg w drodze), czerwona – zablokowany"),
        (Pwl, "przeciwwtórność – czerwona po podaniu sygnału wyjazdowego"),
        (Wjazd, "wjazd stwierdzony – można nacisnąć Ko"),
        (kTor, "kontrola toru szlakowego – czerwona, gdy zajęty dowolny odstęp"),
        (Odjazd, "strzałka kierunku wyjazdowego"),
        (Przyjazd, "strzałka kierunku przyjazdowego"),
    };

    /// <summary>Funkcje z licznikiem użyć (licznik jednego szlaku: rozkaz + nazwa szlaku).</summary>
    public static readonly string[] ZLicznikiem = { dPo, dKo, Zwbl, Aw, Zer };

    public static string[] DlaTypu(TypBlokady t) => t switch
    {
        TypBlokady.C1 => new[] { Po, Ko, dPo, dKo },
        TypBlokady.C => new[] { Po, Ko, Poz, dPo, dKo },
        TypBlokady.Eap => new[] { Wbl, oWbl, Poz, Ko, dPo, dKo },
        TypBlokady.Eac => new[] { Wbl, oWbl, Pzk, Zwbl, Aw, Stop, Zer },
        TypBlokady.Sbl1 => new[] { Wbl, Stop, Zer },
        _ => Array.Empty<string>(),
    };

    public static string[] LampkiTypu(TypBlokady t) => t switch
    {
        TypBlokady.C1 => new[] { Po, Ko, Pwl, Wjazd },
        TypBlokady.C => new[] { Po, Poz, Ko, Pwl, Wjazd },
        TypBlokady.Eap => new[] { Odjazd, Przyjazd, Pwl, Wjazd },
        TypBlokady.Eac or TypBlokady.Sbl1 => new[] { Odjazd, Przyjazd, kTor },
        _ => Array.Empty<string>(),
    };

    public static string Opis(TypBlokady t) => t switch
    {
        TypBlokady.Brak => "bez blokady (telefoniczne zapowiadanie)",
        TypBlokady.C1 => "C1 – półsamoczynna jednokierunkowa",
        TypBlokady.C => "C – półsamoczynna dwukierunkowa",
        TypBlokady.Eap => "Eap – półsamoczynna dwukierunkowa",
        TypBlokady.Eac => "Eac – samoczynna dwukierunkowa",
        TypBlokady.Sbl1 => "samoczynna jednokierunkowa",
        TypBlokady.Jzb111 => "JZB-111 (jeszcze bez logiki)",
        _ => t.ToString(),
    };
}

/// <summary>Rodzaj sygnalizatora – odpowiada modułom JZH-111: HSLF, HSL, DSL.</summary>
public enum RodzajSyg
{
    /// <summary>Semafor wjazdowy (HSLF).</summary>
    SemaforWjazdowy,
    /// <summary>Semafor wyjazdowy albo drogowskazowy (HSL).</summary>
    SemaforWyjazdowy,
    /// <summary>Tarcza manewrowa (DSL).</summary>
    TarczaManewrowa,
}

/// <summary>
/// Powtarzacz sygnalizatora stacji sąsiedniej (np. C1, E1 z Łaz na pulpicie Zawiercia): jedna zielona soczewka obok toru szlaku i nazwa.
/// Tylko wskazanie – bez przycisku i bez wpływu na zależności.
/// </summary>
public sealed class PowtarzaczSasiada
{
    public string Nazwa { get; set; }
    /// <summary>Punkt kostki, w stronę którego prowadzi jazda, której sygnalizator dotyczy. Powtarzacz stoi po prawej stronie toru w tym kierunku.</summary>
    public Kier Kierunek { get; set; }
    /// <summary>Sygnalizator sąsiada w grze SimRail (np. „LA_C1”).</summary>
    public string ObiektGry { get; set; }
    public PowtarzaczSasiada Kopia() => (PowtarzaczSasiada)MemberwiseClone();
}

/// <summary>Jedna kostka pulpitu. Położenie w siatce (X – kolumna, Y – wiersz).</summary>
public sealed class Kostka
{
    public int X { get; set; }
    public int Y { get; set; }
    public TypKostki Typ { get; set; }
    /// <summary>Tor, sygnalizator, szlak, kozioł: pary punktów, np. „W-E”. Sygnalizator, szlak i kozioł mają jedną parę.</summary>
    public List<string> Pary { get; set; } = new();
    /// <summary>Zwrotnica: koniec wspólny (ostrze).</summary>
    public Kier Wsp { get; set; }
    public Kier Plus { get; set; }
    public Kier Minus { get; set; }
    /// <summary>Sygnalizator: punkt, którym wyjeżdża jazda, której sygnalizator dotyczy. Szlak i kozioł: koniec otwarty (szlak) albo zamknięty (kozioł).</summary>
    public Kier Kierunek { get; set; }
    public RodzajSyg Rodzaj { get; set; }
    /// <summary>Semafor z sygnałem manewrowym.</summary>
    public bool Manewrowy { get; set; }
    /// <summary>Semafor ze wskaźnikiem W24 (sygnał zastępczy NSz).</summary>
    public bool W24 { get; set; }
    /// <summary>Zwrotnica: wariant zasadniczy przy kilku drogach przebiegu – minus (domyślnie plus). Programowane w gnieździe modułu.</summary>
    public bool ZasadniczoMinus { get; set; }
    /// <summary>Kozioł: ma przycisk adresowy (koniec przebiegu manewrowego).</summary>
    public bool PrzyciskAdresowy { get; set; }
    /// <summary>Nazwa obiektu: zwrotnicy, sygnalizatora, szlaku.</summary>
    public string Nazwa { get; set; }
    /// <summary>Odcinek izolowany, do którego należy tor kostki.</summary>
    public string Odcinek { get; set; }
    /// <summary>Tor z dwoma niezależnymi łukami w jednej kostce (np. dwa równoległe tory pod 45°): odcinek drugiej pary punktów. Puste – ten sam co pierwszej.</summary>
    public string Odcinek2 { get; set; }
    /// <summary>Punkt, w którym tor się kończy bez dalszej kostki: krótki koniec wykolejnicy albo żeberka rysowany do brzegu kostki.</summary>
    public Kier? KoniecToru { get; set; }
    /// <summary>Przycisk, lampka, licznik: rozkaz (Rozkazy).</summary>
    public string Rozkaz { get; set; }
    /// <summary>Napis.</summary>
    public string Tekst { get; set; }
    /// <summary>Kolor przycisku (adresowego albo rozkazu), „#RRGGBB”. Każdy przycisk ma własny kolor; null – domyślny.</summary>
    public string KolorPrzycisku { get; set; }
    /// <summary>Peron: szerokość w kostkach. Amperomierz: bok w kostkach.</summary>
    public int Szerokosc { get; set; }
    /// <summary>Rejon manewrowy: zwrotnice przekazywane do obsługi lokalnej (nazwy).</summary>
    public List<string> RejonZwrotnice { get; set; }
    /// <summary>Rejon manewrowy: zwrotnice na granicach w położeniu ochronnym, np. „5+”, „1-”.</summary>
    public List<string> RejonOchrona { get; set; }
    /// <summary>
    /// Obiekt gry SimRail (nazwa z moda SimRailMost): zwrotnica (np. „z_Zw_108ab”), sygnalizator („Zw_E13”), szlak – koniec
    /// przebiegu wyjazdowego w grze (semafor wjazdowy toru szlaku + „kps”, np. „Zw_Akps”). Przypisuje projektant.
    /// </summary>
    public string ObiektGry { get; set; }
    /// <summary>Zwrotnica: w grze plus i minus zamienione względem rysunku (gdy nie zgadza się położenie zasadnicze).</summary>
    public bool GraOdwrotnie { get; set; }
    /// <summary>Zwrotnica sprzężona: numer drugiej zwrotnicy pary – przestawiają się razem (jeden napęd albo jeden przycisk). Para musi być wzajemna.</summary>
    public string Sprzezona { get; set; }
    /// <summary>Zwrotnica sprzężona: druga stoi w położeniu przeciwnym (ta „+” – tamta „−”).</summary>
    public bool SprzezonaOdwrotnie { get; set; }
    /// <summary>Przycisk, lampka i strzałki blokady: nazwa szlaku, którego blokady dotyczą. Funkcja przycisku i lampki – <see cref="Rozkaz"/>.</summary>
    public string Szlak { get; set; }
    /// <summary>Przycisk blokady: obok przycisku jest lampka.</summary>
    public bool ZLampka { get; set; }
    /// <summary>Lampka blokady w postaci szczeliny.</summary>
    public bool Szczelina { get; set; }
    /// <summary>Powtarzacze sygnalizatorów stacji sąsiedniej przy torze – najwyżej jeden na kierunek jazdy.</summary>
    public List<PowtarzaczSasiada> Powtarzacze { get; set; }

    /// <summary>Kostka, przy której może stać powtarzacz sąsiada: jeden tor bez własnego przycisku sygnalizatora.</summary>
    [JsonIgnore] public bool MiejsceNaPowtarzacz => Typ is TypKostki.Tor or TypKostki.StrzalkiBlokady && Pary.Count == 1;
    public PowtarzaczSasiada Powtarzacz(Kier kierunek) => Powtarzacze?.FirstOrDefault(p => p.Kierunek == kierunek);

    /// <summary>Powtarzacz sąsiada dla kierunku jazdy; nazwa pusta – usuwa.</summary>
    public void UstawPowtarzacz(Kier kierunek, string nazwa)
    {
        var p = Powtarzacz(kierunek);
        if (string.IsNullOrWhiteSpace(nazwa)) Powtarzacze?.Remove(p);
        else if (p != null) p.Nazwa = nazwa.Trim();
        else (Powtarzacze ??= new()).Add(new() { Nazwa = nazwa.Trim(), Kierunek = kierunek });
        if (Powtarzacze is { Count: 0 }) Powtarzacze = null;
    }

    [JsonIgnore] public bool JestTorem => Typ is TypKostki.Tor or TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak or TypKostki.Koziol or TypKostki.StrzalkiBlokady;
    [JsonIgnore] public bool MaPrzyciskAdresowy => Typ is TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak or TypKostki.Rejon || (Typ == TypKostki.Koziol && PrzyciskAdresowy);
    [JsonIgnore] public bool MaPrzycisk => MaPrzyciskAdresowy || Typ is TypKostki.Przycisk or TypKostki.PrzyciskBlokady || (Typ == TypKostki.StrzalkiBlokady && PrzyciskAdresowy);
    [JsonIgnore] public bool JestBlokada => Typ is TypKostki.PrzyciskBlokady or TypKostki.LampkaBlokady or TypKostki.StrzalkiBlokady;
    [JsonIgnore] public bool JestSemaforem => Typ == TypKostki.Sygnalizator && Rodzaj != RodzajSyg.TarczaManewrowa;
    /// <summary>Nazwa do komunikatów.</summary>
    [JsonIgnore] public string Opis => Typ switch
    {
        TypKostki.Zwrotnica => $"zwrotnica {Nazwa}",
        TypKostki.Sygnalizator => (JestSemaforem ? "semafor " : "tarcza ") + Nazwa,
        TypKostki.Szlak => $"szlak {Nazwa}",
        TypKostki.Koziol => $"kozioł {Nazwa}",
        TypKostki.Rejon => $"rejon manewrowy {Nazwa}",
        TypKostki.PrzyciskBlokady => $"przycisk {Rozkazy.Napis(Rozkaz)} blokady szlaku {Szlak}",
        TypKostki.LampkaBlokady => $"lampka {Rozkaz} blokady szlaku {Szlak}",
        TypKostki.StrzalkiBlokady => $"stan blokady szlaku {Szlak}",
        TypKostki.Amperomierz => "amperomierz",
        _ => $"kostka [{X},{Y}]"
    };

    /// <summary>Pola siatki zajęte przez kostkę (peron i amperomierz – kilka).</summary>
    public IEnumerable<(int X, int Y)> Pola()
    {
        int w = Typ is TypKostki.Peron or TypKostki.Amperomierz ? Math.Max(1, Szerokosc) : 1, h = Typ == TypKostki.Amperomierz ? w : 1;
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) yield return (X + i, Y + j);
    }

    public static string Para(Kier a, Kier b) => $"{a}-{b}";

    public static bool ParsujPare(string s, out Kier a, out Kier b)
    {
        a = b = default;
        var cz = s?.Split('-');
        return cz is { Length: 2 } && Enum.TryParse(cz[0], out a) && Enum.TryParse(cz[1], out b) && a != b;
    }

    public IEnumerable<(Kier A, Kier B)> ParyK()
    {
        foreach (var s in Pary)
            if (ParsujPare(s, out var a, out var b)) yield return (a, b);
    }

    [JsonIgnore] public bool DwaOdcinki => Typ == TypKostki.Tor && !string.IsNullOrWhiteSpace(Odcinek2) && Pary.Count is 1 or 2;
    /// <summary>Jeden tor z dwoma odcinkami – dwa odstępy blokady samoczynnej w jednej kostce (dwie szczeliny).</summary>
    [JsonIgnore] public bool DwieSzczeliny => DwaOdcinki && Pary.Count == 1;

    /// <summary>Odcinek toru, do którego prowadzi punkt <paramref name="p"/>.</summary>
    public string OdcinekPunktu(Kier p)
    {
        if (!DwaOdcinki) return Odcinek;
        if (Pary.Count == 1) return ParsujPare(Pary[0], out _, out var b1) && p == b1 ? Odcinek2 : Odcinek;
        return ParsujPare(Pary[1], out var a, out var b) && (p == a || p == b) ? Odcinek2 : Odcinek;
    }

    /// <summary>Punkty połączeń toru na brzegu kostki.</summary>
    public IEnumerable<Kier> Punkty()
    {
        if (Typ == TypKostki.Zwrotnica) return new[] { Wsp, Plus, Minus };
        if (!JestTorem) return Array.Empty<Kier>();
        return ParyK().SelectMany(p => new[] { p.A, p.B }).Distinct();
    }

    /// <summary>Sygnalizator, szlak, kozioł: drugi koniec pary (wejście od strony stacji / od strony dojazdu).</summary>
    public Kier Tyl => ParyK().Select(p => p.A == Kierunek ? p.B : p.A).FirstOrDefault();

    public Kostka Kopia()
    {
        var k = (Kostka)MemberwiseClone();
        k.Pary = new List<string>(Pary);
        if (Powtarzacze != null) k.Powtarzacze = Powtarzacze.Select(p => p.Kopia()).ToList();
        if (RejonZwrotnice != null) k.RejonZwrotnice = new List<string>(RejonZwrotnice);
        if (RejonOchrona != null) k.RejonOchrona = new List<string>(RejonOchrona);
        return k;
    }

    /// <summary>Przekształca wszystkie kierunki kostki (obrót, odbicie).</summary>
    public void Przeksztalc(Func<Kier, Kier> f)
    {
        Pary = ParyK().Select(p => Para(f(p.A), f(p.B))).ToList();
        if (KoniecToru is { } kt) KoniecToru = f(kt);
        Wsp = f(Wsp); Plus = f(Plus); Minus = f(Minus); Kierunek = f(Kierunek);
        foreach (var p in Powtarzacze ?? new()) p.Kierunek = f(p.Kierunek);
    }
}

/// <summary>Rozkazy (przyciski rozkazu) pulpitu JZH-111 i ich opisy.</summary>
public static class Rozkazy
{
    public const string P = "P", M = "M", Plus = "+", Minus = "-", Stop = "STOP", Zw = "Zw", Zcz = "Zcz", Sz = "Sz", NSz = "NSz",
        S = "S", IZ = "IZ", RZ = "RZ", Ln = "Ln", PZ = "PZ", DN = "DN", ZwS = "ZwS";
    public const string Uziemienie = "Uziemienie";

    public static readonly (string Kod, string Opis)[] Przyciski =
    {
        (P, "przebieg pociągowy (początek + koniec + P)"),
        (M, "przebieg manewrowy (początek + koniec + M)"),
        (Plus, "zwrotnica na plus"),
        (Minus, "zwrotnica na minus"),
        (Stop, "zamknięcie zwrotnicy albo sygnalizatora"),
        (Zw, "zwolnienie: zamknięcia, Ln, samoczynności, przebiegu manewrowego (sygnalizator końcowy)"),
        (Zcz, "zwolnienie czasowe przebiegu pociągowego – sygnalizator końcowy, 120 s"),
        (Sz, "sygnał zastępczy – trzymać przycisk"),
        (NSz, "sygnał zastępczy ze wskaźnikiem W24 – trzymać przycisk"),
        (S, "samoczynność przejazdu (semafor początkowy)"),
        (ZwS, "wyłączenie samoczynności przejazdu (semafor początkowy)"),
        (IZ, "przestawienie zwrotnicy na odcinku zajętym (adres + IZ, potem + albo −)"),
        (RZ, "kasowanie rozprucia po doprowadzeniu iglic"),
        (Ln, "zwrotnica do obsługi lokalnej"),
        (PZ, "podświetlenie położenia wszystkich zwrotnic (przycisk stabilny)"),
        (DN, "przełącznik Dzień / Noc – jasność lampek i szczelin"),
        (FunkcjeBlokady.Wbl, "blokada: włączenie – żądanie kierunku (przycisk szlaku + Wbl)"),
        (FunkcjeBlokady.oWbl, "blokada: odwołanie włączenia (przycisk szlaku + oWbl)"),
        (FunkcjeBlokady.Pzk, "blokada: pozwolenie na kierunek (przycisk szlaku + Pzk)"),
        (FunkcjeBlokady.Zwbl, "blokada: zwolnienie kierunku (przycisk szlaku + Zwbl)"),
        (FunkcjeBlokady.Aw, "blokada: awaryjna zmiana kierunku – plombowany (przycisk szlaku + Aw)"),
        (FunkcjeBlokady.Stop, "blokada: zamknięcie toru szlakowego (przycisk szlaku + STOP bl)"),
        (FunkcjeBlokady.Zer, "blokada: zerowanie liczników osi (przycisk szlaku + Zer)"),
    };

    public static readonly (string Kod, string Opis)[] Lampy = { (Uziemienie, "zwarcie doziemne w obwodach zwrotnic – alarm zbiorczy") };
    public static readonly (string Kod, string Opis)[] Liczniki = { (Sz, "licznik sygnałów zastępczych"), (NSz, "licznik sygnałów zastępczych z W24"), (Zcz, "licznik zwolnień czasowych"),
        (IZ, "licznik przestawień zwrotnic na odcinku zajętym"), (RZ, "licznik skasowanych rozpruć"),
        (FunkcjeBlokady.dPo, "licznik dPo blokady szlaku"), (FunkcjeBlokady.dKo, "licznik dKo blokady szlaku"),
        (FunkcjeBlokady.Zwbl, "licznik zwolnień blokady szlaku"), (FunkcjeBlokady.Aw, "licznik awaryjnych zmian kierunku szlaku"),
        (FunkcjeBlokady.Zer, "licznik zerowań liczników osi szlaku") };

    /// <summary>Klucz licznika: rozkaz, a licznik jednego semafora (Nazwa kostki) – rozkaz i nazwa.</summary>
    public static string KluczLicznika(string rozkaz, string semafor) => string.IsNullOrWhiteSpace(semafor) ? rozkaz : $"{rozkaz} {semafor.Trim()}";

    public static string Napis(string kod) => kod == Minus ? "−" : kod == FunkcjeBlokady.Stop ? "STOP bl" : kod;

    /// <summary>
    /// Kolor przycisku wymagany wytycznymi. Ie-10 (E18) § 21 ust. 7 pkt 3: przycisk grupowy „sygnał zastępczy”
    /// dla jazdy po torze w kierunku zasadniczym – czarny (Sz), w kierunku przeciwnym (z W24) – czerwony (NSz).
    /// Dla innych przycisków wytyczne koloru nie podają – null.
    /// </summary>
    public static (string Hex, string Opis)? KolorWgWytycznych(string kod) => kod switch
    {
        Sz => ("#161616", "czarny – Ie-10 § 21 ust. 7 pkt 3 (jazda w kierunku zasadniczym)"),
        NSz => ("#C42A22", "czerwony – Ie-10 § 21 ust. 7 pkt 3 (jazda w kierunku przeciwnym do zasadniczego)"),
        _ => null,
    };
}

/// <summary>
/// Wariant zasadniczy przebiegu pociągowego, zaznaczony przez projektanta w tablicy przebiegów: która z kilku dróg między
/// początkiem a końcem jest wybierana, gdy żadna zwrotnica nie wymusza innej.
/// </summary>
public sealed class WariantZasadniczy
{
    public string Pocz { get; set; }
    public string Koniec { get; set; }
    /// <summary>Położenia wszystkich zwrotnic drogi, np. „1+”, „3-”.</summary>
    public List<string> Zwrotnice { get; set; } = new();

    public bool Dla(string pocz, string koniec) => Rowne(Pocz, pocz) && Rowne(Koniec, koniec);
    public bool Pasuje(IEnumerable<string> zwrotnice) => new HashSet<string>(Zwrotnice, StringComparer.OrdinalIgnoreCase).SetEquals(zwrotnice);
    internal static bool Rowne(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>Projekt pulpitu (zobrazowanie): siatka kostek. Plik *.jzh.json.</summary>
public sealed class JzhProjekt
{
    public int Wersja { get; set; } = 1;
    public string Nazwa { get; set; } = "Nowa stacja";
    public int Kolumny { get; set; } = 40;
    public int Wiersze { get; set; } = 16;
    public List<Kostka> Kostki { get; set; } = new();
    /// <summary>Odcinek izolowany → obwody torowe gry SimRail (nazwy rozdzielone przecinkiem, np. „l1_zw_it13”). Odcinek zajęty, gdy zajęty którykolwiek.</summary>
    public SortedDictionary<string, string> OdcinkiGry { get; set; }
    /// <summary>Blokady liniowe szlaków. Szlak bez wpisu – bez blokady.</summary>
    public List<BlokadaSzlaku> Blokady { get; set; }
    /// <summary>Warianty zasadnicze przebiegów pociągowych z tablicy przebiegów. Przebieg bez wpisu – wg ustawień zwrotnic.</summary>
    public List<WariantZasadniczy> WariantyZasadnicze { get; set; }

    public WariantZasadniczy WariantDla(string pocz, string koniec) => WariantyZasadnicze?.FirstOrDefault(w => w.Dla(pocz, koniec));

    /// <summary>Ustawia wariant zasadniczy przebiegu; <paramref name="zwrotnice"/> null – kasuje wpis.</summary>
    public void UstawWariant(string pocz, string koniec, IEnumerable<string> zwrotnice)
    {
        WariantyZasadnicze?.RemoveAll(w => w.Dla(pocz, koniec));
        if (zwrotnice != null) (WariantyZasadnicze ??= new()).Add(new() { Pocz = pocz.Trim(), Koniec = koniec.Trim(), Zwrotnice = zwrotnice.ToList() });
        if (WariantyZasadnicze is { Count: 0 }) WariantyZasadnicze = null;
    }

    /// <summary>Zmienia zapis zwrotnicy w wariantach: nowa nazwa albo zamiana plus ↔ minus.</summary>
    public void ZmienZwrotniceWariantow(string stara, string nowa, bool odwroc)
    {
        foreach (var w in WariantyZasadnicze ?? new())
            for (int i = 0; i < w.Zwrotnice.Count; i++)
                if (Uklad.ParsujOchrone(w.Zwrotnice[i], out var n, out var minus) && WariantZasadniczy.Rowne(n, stara))
                    w.Zwrotnice[i] = nowa.Trim() + (minus != odwroc ? "-" : "+");
    }

    public BlokadaSzlaku BlokadaDla(string szlak) => szlak == null ? null : Blokady?.FirstOrDefault(b => string.Equals(b.Szlak, szlak, StringComparison.OrdinalIgnoreCase));

    /// <summary>Kolor wszystkich kostek pulpitu, „#RRGGBB”; null – domyślny jasny.</summary>
    public string KolorPulpitu { get; set; }
    /// <summary>Kolory pojedynczych kostek, także pustych: „X,Y” → „#RRGGBB”. Kostka bez wpisu – kolor pulpitu.</summary>
    public SortedDictionary<string, string> KoloryKostek { get; set; }

    /// <summary>Kolory szczelin świetlnych, „#RRGGBB”: zgaszonej, białej (utwierdzenie) i czerwonej (zajętość); null – domyślne.</summary>
    public string SzczelinaZgaszona { get; set; }
    public string SzczelinaBiala { get; set; }
    public string SzczelinaCzerwona { get; set; }
    /// <summary>Zabrudzenie szczelin: 0 – brak, 1 – lekkie, 2 – średnie, 3 – mocne.</summary>
    public int ZabrudzenieSzczelin { get; set; }

    /// <summary>Własny kolor kostki; null – jak cały pulpit.</summary>
    public string KolorKostki(int x, int y) => KoloryKostek != null && KoloryKostek.TryGetValue($"{x},{y}", out var h) ? h : null;

    /// <summary>Ustawia kolor kostki; <paramref name="hex"/> pusty – jak cały pulpit.</summary>
    public void UstawKolorKostki(int x, int y, string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) KoloryKostek?.Remove($"{x},{y}");
        else (KoloryKostek ??= new())[$"{x},{y}"] = hex;
        if (KoloryKostek is { Count: 0 }) KoloryKostek = null;
    }

    public Kostka At(int x, int y) => Kostki.FirstOrDefault(k => k.X == x && k.Y == y);

    /// <summary>Kostka na polu albo amperomierz, który je zakrywa.</summary>
    public Kostka Zakrywa(int x, int y) => At(x, y) ?? Kostki.FirstOrDefault(k => k.Typ == TypKostki.Amperomierz && k.Pola().Contains((x, y)));

    public void Ustaw(Kostka k)
    {
        Kostki.RemoveAll(o => o.X == k.X && o.Y == k.Y);
        Kostki.Add(k);
    }

    public bool Usun(int x, int y) => Kostki.RemoveAll(o => o.X == x && o.Y == y) > 0;

    public static readonly JsonSerializerOptions Opcje = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public string DoJson()
    {
        // stała kolejność: wiersz, kolumna – plik łatwiej porównywać
        Kostki = Kostki.OrderBy(k => k.Y).ThenBy(k => k.X).ToList();
        if (Blokady is { Count: 0 }) Blokady = null;
        if (WariantyZasadnicze is { Count: 0 }) WariantyZasadnicze = null;
        return JsonSerializer.Serialize(this, Opcje);
    }

    public static JzhProjekt ZJson(string json)
    {
        var p = JsonSerializer.Deserialize<JzhProjekt>(json, Opcje) ?? new JzhProjekt();
        p.Kostki ??= new();
        if (p.OdcinkiGry is { Count: 0 }) p.OdcinkiGry = null;
        foreach (var k in p.Kostki) k.Pary ??= new();
        return p;
    }

    public static JzhProjekt Wczytaj(string sciezka) => ZJson(File.ReadAllText(sciezka));

    public void Zapisz(string sciezka)
    {
        var tmp = sciezka + ".tmp";
        File.WriteAllText(tmp, DoJson());
        File.Move(tmp, sciezka, true);
    }
}
