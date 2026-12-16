// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace LcsWidzew.SimRail;

/// <summary>
/// Usterki z serwera SRK gry (BreakableCode): pole deviceState urządzenia (kody 2 / 21) i stan posterunku (kod 38).
/// Same nazwy i podział na utratę kontroli / ograniczenie działania – skutki ruchowe liczy gra.
/// </summary>
public static class UsterkiSrk
{
    public const int BrakKontroli = 1, BrakKontroliZaj = 2, BrakKontroliPolozenia = 4, ZarowkaZezwalajaca = 8, ZarowkaZabraniajaca = 16, Zwrotnica = 32,
                     StalaZajetosc = 64, Naped = 128, LicznikOsi = 256, Rogatki = 512, BlokPozwolenia = 4096, BlokPoczatkowy = 8192, BlokKoncowy = 16384,
                     Napiecie = 0x8000, Sterowanie = 0x10000, Komp1Rezerwa = 0x20000, Komp2Rezerwa = 0x40000, Komp1Odlaczony = 0x80000, Komp2Odlaczony = 0x100000,
                     SystemNiedostepny = 0x200000, ObwodyStacji = 0x400000, SygnalyStacji = 0x800000, ZwrotniceStacji = 0x1000000, Rbc = 0x4000000;

    /// <summary>Kody całego posterunku, które SRK powtarza przy każdym urządzeniu – w Zdarzeniach tylko raz, przy posterunku.</summary>
    public const int ZPosterunku = SystemNiedostepny | ObwodyStacji | SygnalyStacji | ZwrotniceStacji;
    /// <summary>Zwrotnica / wykolejnica bez kontroli położenia (SRK zeruje wtedy położenie, zostaje tylko ostatnie znane).</summary>
    public const int BezPolozenia = BrakKontroli | BrakKontroliPolozenia | Zwrotnica | SystemNiedostepny | ZwrotniceStacji;
    /// <summary>Obwód bez pewnej informacji o niezajętości.</summary>
    public const int OdcinekUszkodzony = BrakKontroli | StalaZajetosc | LicznikOsi | SystemNiedostepny | ObwodyStacji;
    /// <summary>Sygnalizator, którego system nie może obsłużyć.</summary>
    public const int SygnalizatorUszkodzony = BrakKontroli | SystemNiedostepny | SygnalyStacji;
    /// <summary>Blokada liniowa bez informacji o stanie.</summary>
    public const int BlokadaBezStanu = BrakKontroli | SystemNiedostepny;
    public const int BlokadaBloki = BlokPozwolenia | BlokPoczatkowy | BlokKoncowy;

    static readonly (int Kod, string Opis)[] Nazwy =
    {
        (BrakKontroli, "brak kontroli"), (BrakKontroliZaj, "brak kontroli niezajętości"), (BrakKontroliPolozenia, "brak kontroli położenia"),
        (ZarowkaZezwalajaca, "uszkodzona żarówka światła zezwalającego"), (ZarowkaZabraniajaca, "uszkodzona żarówka światła zabraniającego"),
        (Zwrotnica, "uszkodzona zwrotnica"), (StalaZajetosc, "stała zajętość"), (Naped, "uszkodzony napęd"), (LicznikOsi, "błąd licznika osi"),
        (Rogatki, "uszkodzone rogatki"), (1024, "wyłączone czujniki toru 1"), (2048, "wyłączone czujniki toru 2"),
        (BlokPozwolenia, "usterka bloku pozwolenia"), (BlokPoczatkowy, "usterka bloku początkowego"), (BlokKoncowy, "usterka bloku końcowego"),
        (Napiecie, "brak napięcia zasilania"), (Sterowanie, "brak sterowania urządzeniami"),
        (Komp1Odlaczony, "komputer zależności 1 odłączony"), (Komp2Odlaczony, "komputer zależności 2 odłączony"),
        (SystemNiedostepny, "system zależnościowy niedostępny"), (ObwodyStacji, "usterka wszystkich obwodów torowych"),
        (SygnalyStacji, "usterka wszystkich sygnalizatorów"), (ZwrotniceStacji, "brak kontroli położenia wszystkich zwrotnic"), (Rbc, "brak połączenia z RBC"),
    };

    /// <summary>Usterki słownie; null – żadnej. Praca komputera w rezerwie to stan zwykły, nie usterka.</summary>
    public static string Opis(int kody)
    {
        if (kody <= 0) return null;
        var n = Nazwy.Where(x => (kody & x.Kod) != 0).Select(x => x.Opis).ToList();
        return n.Count > 0 ? string.Join(", ", n) : null;
    }

    /// <summary>Bity, które są usterkami (bez stanów zwykłych i nieznanych).</summary>
    public static int Znane(int kody) => kody <= 0 ? 0 : kody & Nazwy.Aggregate(0, (a, x) => a | x.Kod);

    static readonly (int Kod, string Napis)[] Napisy =
    {
        (Napiecie, "BRAK NAPIĘCIA"), (Sterowanie, "BRAK STEROWANIA"), (SystemNiedostepny, "BRAK SYSTEMU"), (Komp1Odlaczony, "KOMP. 1 ODŁ."), (Komp2Odlaczony, "KOMP. 2 ODŁ."),
        (ObwodyStacji, "OBWODY TOR."), (SygnalyStacji, "SYGNALIZATORY"), (ZwrotniceStacji, "ZWROTNICE"), (Rbc, "BRAK RBC"),
    };

    /// <summary>Stan posterunku na pulpit: napisy stanów awaryjnych i czy posterunek nie przyjmuje poleceń (SRK: BrakSterowania, odłączone oba komputery).</summary>
    public static Sim.PostInd Posterunek(int kody)
    {
        kody = Znane(kody);
        if (kody == 0) return null;
        const int oba = Komp1Odlaczony | Komp2Odlaczony;
        var napisy = Napisy.Where(x => (kody & x.Kod) != 0).Select(x => x.Napis).ToList();
        if (napisy.Count == 0) napisy.Add("USTERKA");
        return new Sim.PostInd { BrakPolecen = (kody & (Sterowanie | SystemNiedostepny)) != 0 || (kody & oba) == oba, Napisy = napisy, Opis = Opis(kody) };
    }
}
