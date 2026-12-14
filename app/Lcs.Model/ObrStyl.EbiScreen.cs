using static Lcs.Model.ObrSymbole;

namespace Lcs.Model;

/// <summary>Zasady stylu EbiScreen (pulpity wg Ie-104, wzory SimRail) – dotychczasowy wygląd SUK, pliki w wersji 2.</summary>
public sealed class ObrStylEbiScreen : ObrStyl
{
    public override string Wyglad => null;
    public override string Nazwa => "EbiScreen";
    public override int Siatka => 8;
    public override IReadOnlyList<(int X, int Y)> Kierunki { get; } = new[] { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
    protected override double Waga(int x, int y) => 1;
    public override string KierunkiOpis => "co 45°";
    public override string Katy => "45°";
    public override (int X, int Y) Skos => (1, 1);
    public override int SiatkaRzedow(int g) => g;

    /// <summary>Paleta (decyzja właściciela 2026-10-22, plan § 11 pkt 9): klawisze 1…9 wg Ie-104, potem opisy.</summary>
    public override IReadOnlyList<Pozycja> Paleta { get; } = new Pozycja[]
    {
        new(Semafor, "1"), new(Tarcza, "2"), new(Powtarzacz, "3"), new(Pk, "4"), new(Przerwa, "5"), new(Wykolejnica, "6"), new(Koziol, "7"), new(Przejazd, "8"), new(Peron, "9"),
        new(PowtorzenieStanu, "W"),
        new(NumerToru, "N", "Opisy"), new(OpisOdcinka, "O"), new(Napis, "X"), new(IkonaNastawni, "Y"),
        new(Chlebek, "H", "Rysunek"), new(Linia, "L"),
    };

    public override IReadOnlyList<string> PozaPaleta { get; } = new[] { Zwrotnica, StrzalkaBlokady, OdstepySbl, PolePip, KoniecSzlaku, ObrGraf.Skrzyzowanie, ObrGraf.RozjazdKrzyzowy };

    public override IReadOnlyList<(string Typ, string Nazwa, string Opis)> Klocki => ObrKlocki.Wbudowane;
    public override ObrGraf.Fragment Klocek(string typ, int h, int wariant) => ObrKlocki.Klocek(typ, h, wariant);

    /// <summary>
    /// Domyślne strefy zarezerwowane (decyzja właściciela 2026-10-22, plan § 11 pkt 7): panel Polecenia / Historia 480 × 160 j.
    /// w prawym górnym rogu (jak w ISDR). Człowiek zmienia je w zakładce Obraz.
    /// </summary>
    public override List<ObrStrefa> StrefyDomyslne(int szer, int wys) => new() { new ObrStrefa { Rodzaj = ObrStrefa.Polecenia, Prost = new[] { szer - 480, 0, 480, 160 } } };

    public override List<int> RzedyDomyslne(int wys) => new();

    /// <summary>
    /// Domyślne przesunięcie opisu od elementu [j.] – jak na pulpicie (PanelView): sygnalizator – z prawej strony patrząc w kierunku ostrza
    /// (w prawo – pod torem, w lewo – nad torem), zwrotnica – po stronie przeciwnej do odgałęzienia, przesunięta od iglicy; numer toru –
    /// w osi toru; opis odcinka – pod torem; wykolejnica – pod torem; przejazd – obok linii przejazdu.
    /// </summary>
    public override int[] OpisDomyslny(ObrObraz o, ObrElement el)
    {
        var poz = Pozycja(o, el);
        double ux = poz?.Ux ?? 1, uy = poz?.Uy ?? 0;
        // prawa strona kierunku na ekranie (oś y w dół): (−uy, ux)
        int[] Prawa(double r) => new[] { (int)Math.Round(-uy * r), (int)Math.Round(ux * r) };
        switch (el.Typ)
        {
            case Semafor: case Tarcza: return Prawa(ux < 0 ? 16 : 17);
            case Powtarzacz: return Prawa(15);
            case Pk: return Prawa(13);
            case Wykolejnica: return new[] { 0, 17 };
            case Przejazd: return new[] { 8, -(Rozmiar(el)[0] + 4) };
            case NumerToru: case Napis: return new[] { 0, 0 };
            case PowtorzenieStanu: return new[] { 0, 18 };
            case Chlebek: return new[] { 0, el.Kier < 0 ? -12 : 12 };     // opis po drugiej stronie toru niż półkole
            case OpisOdcinka: return new[] { 0, 14 };
            case Peron: return new[] { (el.Rozm?[0] ?? 160) / 2, (el.Rozm?[1] ?? 24) / 2 };
            case OdstepySbl: return new[] { 0, -12 };
            case Zwrotnica:
                {
                    var odg = ObrGraf.Odgalezienie(o, el.Na);
                    bool odgDol = odg != null && ObrGraf.Kier(o, odg, el.Na).Y > 0;
                    var ig = Iglica(o, el.Na);
                    int ix = ig?.X ?? -1;
                    return new[] { ix < 0 ? 8 : ix > 0 ? -8 : 0, odgDol ? -12 : 13 };
                }
        }
        return new[] { 0, -14 };
    }
}
