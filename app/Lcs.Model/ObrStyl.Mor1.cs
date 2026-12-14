using static Lcs.Model.ObrSymbole;

namespace Lcs.Model;

/// <summary>
/// Zasady stylu MOR-1 (Kombud) – wymiary zmierzone na zrzutach SPE (PLAN_EDYTOR_MOR.md § 1, <c>Zrodla/SPE_notatki.md</c>). Pliki w wersji 3, <c>wyglad</c> = „mor1”.
/// Etap EM2: tory, skosy i rozjazdy z opisami. Pozostałe symbole (EM3, EM4) nie są jeszcze na palecie – styl ich nie zna (F7, znak błędu na obrazie).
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
        new(Przerwa, "5"),
        new(NumerToru, "N", "Opisy"), new(OpisOdcinka, "O"), new(Napis, "X"),
    };
    public override IReadOnlyList<string> PozaPaleta { get; } = new[] { Zwrotnica, ObrGraf.Skrzyzowanie, ObrGraf.RozjazdKrzyzowy };

    public override IReadOnlyList<(string Typ, string Nazwa, string Opis)> Klocki { get; } = new[]
    {
        (ObrKlocki.Ukos, "łącznik ukośny", "Łącznik ukośny 1 : 2 z toru w punkcie kliknięcia do następnego rzędu – rozjazdy powstają same; spacja – odbicie"),
    };
    public override ObrGraf.Fragment Klocek(string typ, int h, int wariant)
    {
        if (typ != ObrKlocki.Ukos) return new ObrGraf.Fragment();
        int n = Math.Max(1, (int)Math.Round(h / 16.0));
        return ObrKlocki.Odbij(ObrKlocki.Lamana(new[] { 0, 0 }, new[] { 8 * n, 16 * n }), wariant);
    }

    /// <summary>Pasek u góry i okno komunikatów u dołu (PLAN_EDYTOR_MOR.md § 6).</summary>
    public override List<ObrStrefa> StrefyDomyslne(int szer, int wys) => new()
    {
        new ObrStrefa { Rodzaj = ObrStrefa.Inna, Prost = new[] { 0, 0, szer, 40 } },
        new ObrStrefa { Rodzaj = ObrStrefa.Inna, Prost = new[] { 0, wys - 216, szer, 216 } },
    };
    /// <summary>Prowadnice co 64 j. między strefami.</summary>
    public override List<int> RzedyDomyslne(int wys) => Enumerable.Range(0, 100).Select(i => 256 + 64 * i).Where(y => y <= wys - 280).ToList();

    /// <summary>Opisy środkiem 16 j. nad albo pod osią toru; numer zwrotnicy – po stronie przeciwnej do odgałęzienia, nad ramionami.</summary>
    public override int[] OpisDomyslny(ObrObraz o, ObrElement el)
    {
        switch (el.Typ)
        {
            case NumerToru: case Napis: return new[] { 0, 0 };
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
