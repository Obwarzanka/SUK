// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using static Lcs.Model.ObrSymbole;

namespace Lcs.Model;

/// <summary>
/// Zasady stylu MOR-1 (Kombud) – wymiary zmierzone na zrzutach SPE (PLAN_EDYTOR_MOR.md § 1, <c>Zrodla/SPE_notatki.md</c>). Pliki w wersji 3, <c>wyglad</c> = „mor1”.
/// Etapy EM2–EM4: tory, skosy, rozjazdy, sygnalizatory, chlebek, wykolejnica, koniec toru, perony, przejazdy, strzałka blokady, ikona nastawni
/// i wskaźniki stacji; odstępy SBL wg wzorów Będzina i Sosnowca Głównego (2026-12-15). Powtarzacz i tarcza ostrzegawcza – „&gt;&lt;” wg zrzutu SPE (2026-12-15). Okien pociągu styl nie zna (brak wzoru – F7, znak błędu na obrazie).
/// </summary>
public sealed class ObrStylMor1 : ObrStyl
{
    public override string Wyglad => "mor1";
    public override string Nazwa => "MOR-1";
    public override int Siatka => 8;
    /// <summary>Poziomo, pionowo, stromy skos 1 : 2 (zwykły) i 45°.</summary>
    public override IReadOnlyList<(int X, int Y)> Kierunki { get; } = new[]
        { (1, 0), (1, 1), (1, 2), (0, 1), (-1, 2), (-1, 1), (-1, 0), (-1, -1), (-1, -2), (0, -1), (1, -2), (1, -1) };
    /// <summary>45° tylko przy wyraźnie płaskim ruchu myszy – do ok. 49° od poziomu, wyżej 1 : 2.</summary>
    protected override double Waga(int x, int y) => Math.Abs(x) == Math.Abs(y) ? 0.97 : 1;
    public override string KierunkiOpis => "w kierunku stylu (poziomo, pionowo, skos 1 : 2 albo 45°)";
    public override string Katy => "torów";
    public override (int X, int Y) Skos => (1, 2);
    /// <summary>Skos 1 : 2 zajmuje w siatce 8 j. po 16 j. w pionie.</summary>
    public override int SiatkaRzedow(int g) => 2 * g;

    public override IReadOnlyList<Pozycja> Paleta { get; } = new Pozycja[]
    {
        new(Semafor, "1"), new(Tarcza, "2"), new(Powtarzacz, "3"), new(Pk, "4", Wlasna: "chlebek (PK)"), new(Przerwa, "5"), new(Wykolejnica, "6"), new(Koziol, "7", Wlasna: "koniec toru"),
        new(Przejazd, "8"), new(Peron, "9"),
        new(NumerToru, "N", "Opisy"), new(OpisOdcinka, "O"), new(Napis, "X"), new(IkonaNastawni, "Y"),
        new(WskaznikStacji, "W", "Stacja"),
    };
    /// <summary>Litery jak w pozostałych opisach – znak 8 × 16 j.</summary>
    public override double? WysNapisu => 14.5;
    /// <summary>Znak PK stoi po stronie swojego opisu, więc położenie opisu musi dojść na pulpit.</summary>
    public override bool OpisyNaPulpit => true;
    public override bool RodzajePrzejazdow => true;
    /// <summary>Rozwidlenie 48 j. nad torem i pod nim – jak na wzorze.</summary>
    public override int ZasiegPrzejazdu => 48;
    /// <summary>Wzór Blaszki: opis odcinka szlaku 80 j. od końca toru, strzałka 136 j., semafor wjazdowy 24 j. za nią.</summary>
    public override (int Strzalka, int Semafor, int OpisOdcinka) KoniecSzlakuOdl => (136, 24, 80);
    public override IReadOnlyList<(string Styl, string Nazwa)> Odmiany(string typ) => typ switch
    {
        Semafor => new[] { (SemManewrowy, "semafor z sygnałem manewrowym"), (SemPociagowy, "semafor tylko pociągowy"), (SemWjazdowy, "semafor wjazdowy") },
        Powtarzacz => new[] { (PowtSemafora, "powtarzacz semafora (Sp)"), (PowtTarcza, "tarcza ostrzegawcza (To)") },
        Peron => new[] { ((string)null, "krawędź u góry"), (PeronDol, "krawędź u dołu"), (PeronObie, "krawędzie z obu stron") },
        Zwrotnica => new[] { ((string)null, "„+” na wprost"), (PlusBok, "„+” na bok") },
        NumerToru => new[] { ((string)null, "numer toru widoczny na pulpicie"), (NumerUkryty, "numer toru niewidoczny – tylko do przypięcia toru") },
        Napis => new[] { ((string)null, "napis dowolny"), (ZobNapis.Sasiad, "nazwa posterunku sąsiedniego") },
        Przejazd => new[] { ((string)null, "przejazd obsługiwany (stacyjny)"), (PrzejazdSsp, "przejazd z samoczynną sygnalizacją (SSP)"), (PrzejazdBezZal, "przejazd bez zależności") },
        WskaznikStacji => new[] { ((string)null, "nazwa stacji z kreską życia"), (WskNapiecie, "napięcie nastawcze (A, V)"), (WskStZal, "komputer zależności (StZal)"),
            (WskLicznik, "licznik poleceń specjalnych"), (WskWzorzec, "wzorzec barw (RGB) – jeden na obraz") },
        _ => Array.Empty<(string, string)>(),
    };

    public override IReadOnlyList<string> PozaPaleta { get; } = new[] { Zwrotnica, ObrGraf.Skrzyzowanie, ObrGraf.RozjazdKrzyzowy, KoniecSzlaku, StrzalkaBlokady, OdstepySbl };
    /// <summary>
    /// Wzór Będzina i Sosnowca Głównego: tor za semaforem wjazdowym dzielą na pola (odstępy) krótkie przerwy, nad polem nazwa odcinka (it…);
    /// dalsze pola około 80 j., bez kolumny przy krawędzi.
    /// </summary>
    public override (int Pole, int Przerwa, bool Kolumna, bool NazwyPol, bool PoleDoSemafora) Sbl => (80, 2, false, true, true);
    /// <summary>
    /// Wzór Będzina: pierwsze pole od stacji sięga do semafora wjazdowego (ok. 120 j.), strzałka nad nim 24 j. przed semaforem – za nazwą pola,
    /// która stoi nad częścią 80 j.
    /// </summary>
    public override (double Strzalka, double Semafor) KoniecPrzyOdstepach(double dl) => (dl + 20, dl + 44);

    public override IReadOnlyList<(string Typ, string Nazwa, string Opis)> Klocki { get; } = new[]
    {
        (ObrKlocki.Ukos, "łącznik ukośny", "Łącznik ukośny 1 : 2 z toru w punkcie kliknięcia do następnego rzędu – rozjazdy powstają same; spacja – odbicie"),
        (ObrKlocki.Glowica, "głowica trzytorowa", "Głowica trzytorowa: z toru w punkcie kliknięcia odgałęzienia 1 : 2 do rzędu wyżej i niżej (o odstęp do następnego rzędu) – rozjazdy powstają same; spacja – odbicie"),
        (ObrKlocki.Wskazniki, "komplet wskaźników stacji", "Komplet wskaźników stacji: nazwa z kreską życia, StZal, A / V i licznik poleceń specjalnych – posterunek we Właściwościach każdego wskaźnika"),
    };
    public override ObrGraf.Fragment Klocek(string typ, int h, int wariant)
    {
        int n = Math.Max(1, (int)Math.Round(h / 16.0));
        switch (typ)
        {
            case ObrKlocki.Ukos: return ObrKlocki.Odbij(ObrKlocki.Lamana(new[] { 0, 0 }, new[] { 8 * n, 16 * n }), wariant);
            case ObrKlocki.Glowica:
                {
                    // tor zasadniczy od punktu kliknięcia, rozjazdy 48 i 80 j. dalej: skos 1 : 2 w górę z pierwszego i w dół z drugiego
                    int dx = 8 * n, dy = 16 * n, kon = 80 + dx + 48;
                    var f = ObrKlocki.Lamana(new[] { 0, 0 }, new[] { 48, 0 }, new[] { 80, 0 }, new[] { kon, 0 });
                    foreach (var g in new[] { ObrKlocki.Lamana(new[] { 48, 0 }, new[] { 48 + dx, -dy }, new[] { kon, -dy }), ObrKlocki.Lamana(new[] { 80, 0 }, new[] { 80 + dx, dy }, new[] { kon, dy }) })
                    { f.Wezly.AddRange(g.Wezly); f.Odcinki.AddRange(g.Odcinki); }
                    return ObrKlocki.Odbij(f, wariant);
                }
            case ObrKlocki.Wskazniki:
                {
                    // układ jak na wzorze Blaszki: nazwa nad, StZal i A / V w rzędzie, licznik pod StZal
                    var f = new ObrGraf.Fragment();
                    foreach (var (styl, x, y) in new (string, int, int)[] { (null, 0, 0), (WskStZal, 0, 96), (WskNapiecie, 80, 96), (WskLicznik, 0, 160) })
                        f.Elementy.Add(new ObrElement { Typ = WskaznikStacji, Styl = styl, P = new[] { x, y } });
                    return ObrKlocki.Odbij(f, wariant & 1);
                }
        }
        return new ObrGraf.Fragment();
    }

    /// <summary>Pasek u góry i okno komunikatów u dołu (PLAN_EDYTOR_MOR.md § 6).</summary>
    public override List<ObrStrefa> StrefyDomyslne(int szer, int wys) => new()
    {
        new ObrStrefa { Rodzaj = ObrStrefa.Inna, Prost = new[] { 0, 0, szer, 40 } },
        new ObrStrefa { Rodzaj = ObrStrefa.Inna, Prost = new[] { 0, wys - 216, szer, 216 } },
    };
    /// <summary>Prowadnice co 64 j. między strefami.</summary>
    public override List<int> RzedyDomyslne(int wys) => Enumerable.Range(0, 100).Select(i => 256 + 64 * i).Where(y => y <= wys - 280).ToList();

    /// <summary>Opisy środkiem 16 j. nad albo pod osią toru (chlebek – 24 j.), przy sygnalizatorze z prawej strony patrząc w kierunku ostrza; numer zwrotnicy – po stronie przeciwnej do odgałęzienia, nad ramionami.</summary>
    public override int[] OpisDomyslny(ObrObraz o, ObrElement el)
    {
        var poz = Pozycja(o, el);
        // prawa strona kierunku na ekranie (oś y w dół): (−uy, ux)
        int[] Prawa(double r) => new[] { (int)Math.Round(-(poz?.Uy ?? 0) * r), (int)Math.Round((poz?.Ux ?? 1) * r) };
        switch (el.Typ)
        {
            case Semafor when el.Styl is null or SemManewrowy:
                { var d = Prawa(16); if (Math.Abs(poz?.Uy ?? 0) < 1e-6) d[0] = -4; return d; }      // nad lewym z dwóch pól znakowych
            case Semafor: case Tarcza: case Powtarzacz: return Prawa(16);
            case Pk: return Prawa(24);
            case Wykolejnica: return new[] { 0, 16 };
            case Peron:
                {
                    var r = Rozmiar(el);
                    return new[] { r[0] / 2, el.Styl == PeronObie ? r[1] / 2 : el.Styl == PeronDol ? 8 : r[1] - 8 };
                }
            case NumerToru: case Napis: return new[] { 0, 0 };
            case Przejazd: return new[] { 0, -(Rozmiar(el)[0] + 16) };      // nad rozwidleniem, środkiem
            case Zwrotnica:
                {
                    var odg = ObrGraf.Odgalezienie(o, el.Na);
                    bool odgDol = odg != null && ObrGraf.Kier(o, odg, el.Na).Y > 0;
                    if (odg != null && ObrGraf.Kier(o, odg, el.Na) is { Y: 0 } hor && ObrGraf.Przy(o, el.Na).Select(e => ObrGraf.Kier(o, e, el.Na)).FirstOrDefault(k => k.Y != 0 && k.X * hor.X >= 0) is var bok)
                        return new[] { 8 * hor.X, bok.Y > 0 ? -16 : 16 };      // rozjazd na załamaniu: nad ramieniem poziomym, po stronie bez skosu
                    int ix = Iglica(o, el.Na)?.X ?? -1;
                    return new[] { ix < 0 ? 8 : ix > 0 ? -8 : 0, odgDol ? -16 : 16 };
                }
        }
        return new[] { 0, -16 };
    }
}
