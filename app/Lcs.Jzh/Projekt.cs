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
    /// <summary>Przycisk, lampka, licznik: rozkaz (Rozkazy).</summary>
    public string Rozkaz { get; set; }
    /// <summary>Napis.</summary>
    public string Tekst { get; set; }

    [JsonIgnore] public bool JestTorem => Typ is TypKostki.Tor or TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak or TypKostki.Koziol;
    [JsonIgnore] public bool MaPrzyciskAdresowy => Typ is TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak || (Typ == TypKostki.Koziol && PrzyciskAdresowy);
    [JsonIgnore] public bool JestSemaforem => Typ == TypKostki.Sygnalizator && Rodzaj != RodzajSyg.TarczaManewrowa;
    /// <summary>Nazwa do komunikatów.</summary>
    [JsonIgnore] public string Opis => Typ switch
    {
        TypKostki.Zwrotnica => $"zwrotnica {Nazwa}",
        TypKostki.Sygnalizator => (JestSemaforem ? "semafor " : "tarcza ") + Nazwa,
        TypKostki.Szlak => $"szlak {Nazwa}",
        TypKostki.Koziol => $"kozioł {Nazwa}",
        _ => $"kostka [{X},{Y}]"
    };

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
        return k;
    }

    /// <summary>Przekształca wszystkie kierunki kostki (obrót, odbicie).</summary>
    public void Przeksztalc(Func<Kier, Kier> f)
    {
        Pary = ParyK().Select(p => Para(f(p.A), f(p.B))).ToList();
        Wsp = f(Wsp); Plus = f(Plus); Minus = f(Minus); Kierunek = f(Kierunek);
    }
}

/// <summary>Rozkazy (przyciski rozkazu) pulpitu JZH-111 i ich opisy.</summary>
public static class Rozkazy
{
    public const string P = "P", M = "M", Plus = "+", Minus = "-", Stop = "STOP", Zw = "Zw", Zcz = "Zcz", Sz = "Sz", NSz = "NSz",
        S = "S", IZ = "IZ", RZ = "RZ", Ln = "Ln", PZ = "PZ";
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
        (IZ, "przestawienie zwrotnicy na odcinku zajętym (adres + IZ, potem + albo −)"),
        (RZ, "kasowanie rozprucia po doprowadzeniu iglic"),
        (Ln, "zwrotnica do obsługi lokalnej"),
        (PZ, "podświetlenie położenia wszystkich zwrotnic (przycisk stabilny)"),
    };

    public static readonly (string Kod, string Opis)[] Lampy = { (Uziemienie, "zwarcie doziemne w obwodach zwrotnic – alarm zbiorczy") };
    public static readonly (string Kod, string Opis)[] Liczniki = { (Sz, "licznik sygnałów zastępczych"), (NSz, "licznik sygnałów zastępczych z W24"), (Zcz, "licznik zwolnień czasowych") };

    public static string Napis(string kod) => kod == Minus ? "−" : kod;
}

/// <summary>Projekt pulpitu (zobrazowanie): siatka kostek. Plik *.jzh.json.</summary>
public sealed class JzhProjekt
{
    public int Wersja { get; set; } = 1;
    public string Nazwa { get; set; } = "Nowa stacja";
    public int Kolumny { get; set; } = 40;
    public int Wiersze { get; set; } = 16;
    public List<Kostka> Kostki { get; set; } = new();

    public Kostka At(int x, int y) => Kostki.FirstOrDefault(k => k.X == x && k.Y == y);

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
        return JsonSerializer.Serialize(this, Opcje);
    }

    public static JzhProjekt ZJson(string json)
    {
        var p = JsonSerializer.Deserialize<JzhProjekt>(json, Opcje) ?? new JzhProjekt();
        p.Kostki ??= new();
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
