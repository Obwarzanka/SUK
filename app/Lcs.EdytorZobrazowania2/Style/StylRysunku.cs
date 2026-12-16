// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Lcs.Model;
using LcsWidzew.UI;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Styl rysowania w edytorze (PLAN_EDYTOR_MOR.md § 2a): kształty i barwy pulpitu (<see cref="PulpitStyl"/>) i to, czym obraz w edytorze różni się
/// od pulpitu. Każdy styl w osobnym pliku <c>StylRysunku.*.cs</c>, bez wartości domyślnych; wybór – tylko <see cref="Dla"/>.
/// </summary>
public abstract class StylRysunku
{
    public PulpitStyl Pulpit { get; }
    public string Wyglad => Pulpit.Wyglad;
    protected StylRysunku(PulpitStyl pulpit) => Pulpit = pulpit;

    /// <summary>Barwa toru w stanie zasadniczym na obrazie edytora.</summary>
    public abstract Brush Tor { get; }
    /// <summary>Barwa napisu z nazwą stacji.</summary>
    public abstract Brush NazwaStacji { get; }
    /// <summary>Wysokość liter nazwy stacji i wiersza „Dyżurny ruchu” (0 – styl nie ma tego wiersza).</summary>
    public abstract double RozmiarNazwy { get; }
    public abstract double RozmiarDyzurnego { get; }
    /// <summary>Przerwa przy węźle rozjazdu na nieczynnym ramieniu [j.].</summary>
    public abstract double PrzerwaRozjazdu { get; }
    /// <summary>Wysokość liter i barwa opisu elementu.</summary>
    public abstract double RozmiarOpisu(string typ);
    public abstract Brush BarwaOpisu(string typ);
    /// <summary>Opis przejazdu zaczyna się w punkcie opisu (jak na pulpicie EbiScreen); false – środkiem.</summary>
    public abstract bool OpisPrzejazduOdLewej { get; }

    static readonly StylRysunku[] wszystkie = { new StylRysunkuEbiScreen(), new StylRysunkuMor1() };
    /// <summary>Styl o nazwie z pliku; nieznany – błąd, nigdy inny styl w zastępstwie.</summary>
    public static StylRysunku Dla(string wyglad) => Array.Find(wszystkie, s => s.Wyglad == wyglad) ?? throw new InvalidDataException($"Nieznany styl zobrazowania „{wyglad}”");

    /// <summary>Rodzaj symbolu elementu do przerwy w torze; null – bez przerwy stylu.</summary>
    public static Znak? ZnakEl(ObrElement el) => el.Typ switch
    {
        ObrSymbole.Semafor => el.Styl == ObrSymbole.SemPociagowy ? Znak.SemaforPociagowy : el.Styl is ObrSymbole.SemWjazdowy or ObrSymbole.SemWjazdowyBez or ObrSymbole.SemWjazdowyUkryty ? Znak.Wjazdowy : Znak.Semafor,
        ObrSymbole.Tarcza => Znak.Tarcza, ObrSymbole.Powtarzacz => Znak.Powtarzacz, ObrSymbole.Pk => Znak.Pk, ObrSymbole.Wykolejnica => Znak.Wykolejnica,
        _ => null,
    };
    /// <summary>Przerwa w torze pod symbolem w punkcie (x, y) toru poziomego.</summary>
    public void Wytnij(DrawingContext dc, ObrElement el, double x, double y)
    {
        if (ZnakEl(el) is Znak z && Pulpit.PrzerwaZnaku(z) is > 0 and var p) dc.DrawRectangle(Pulpit.Bg, null, new Rect(x - p, y - 4, 2 * p, 8));
    }

    /// <summary>Ikona palety – symbol narysowany tym samym kodem co na pulpicie (<see cref="PulpitStyl"/>), na czarnym tle.</summary>
    public ImageSource Ikona(string typ)
    {
        var dg = new DrawingGroup();
        using (var dc = dg.Open())
        {
            dc.DrawRectangle(Pulpit.Bg, null, new Rect(-20, -12, 40, 24));
            var tor = new Pen(Pulpit.Grey, Pulpit.Tor);
            var g = Pulpit.Grey; var bg = Pulpit.Bg;
            switch (typ)
            {
                case ObrSymbole.Koziol: dc.DrawLine(tor, new Point(-20, 0), new Point(2, 0)); Pulpit.Koziol(dc, 2, 0, 1, g, false); break;
                case ObrSymbole.Peron: Pulpit.Peron(dc, new Rect(-18, -7, 36, 14), null); break;
                case ObrSymbole.PolePip: dc.DrawRectangle(Pulpit.PolePociagu, new Pen(Pulpit.White, 1), new Rect(-12, -9, 24, 18)); break;
                case ObrSymbole.OdstepySbl:
                    foreach (var x0 in new[] { -19, -6, 7 }) dc.DrawLine(tor, new Point(x0, 5), new Point(x0 + 10, 5));
                    dc.DrawLine(tor, new Point(-19, -6), new Point(-9, -6));
                    break;
                case ObrSymbole.KoniecSzlaku:
                    dc.DrawLine(tor, new Point(-20, 0), new Point(-14, 0)); dc.DrawLine(tor, new Point(12, 0), new Point(20, 0));
                    Pulpit.StrzalkaNeutralna(dc, new Point(-2, 0), new Vector(1, 0), g, bg);
                    Pulpit.Wjazdowy(dc, 12, 0, 1, g, bg);
                    break;
                case ObrSymbole.Napis: break;
                case ObrSymbole.Linia:
                    PulpitGeometria.Linia(dc, new[] { new Point(-18, 8), new Point(-18, -8), new Point(18, -8) }, Pulpit.PioroLinii(true));
                    break;
                case ObrSymbole.Chlebek:
                    dc.DrawLine(new Pen(Pulpit.Grey, Pulpit.Tor) { DashStyle = new DashStyle(new double[] { 1.2, 0.8 }, 0) }, new Point(-20, 0), new Point(20, 0));
                    Pulpit.Chlebek(dc, 0, -2, 1, Pulpit.Label);
                    break;
                case ObrSymbole.PowtorzenieStanu:
                    dc.DrawLine(tor, new Point(-20, 0), new Point(-12, 0)); dc.DrawLine(tor, new Point(12, 0), new Point(20, 0));
                    Pulpit.Powtarzacz(dc, -2, 0, 1, g, true); Pulpit.Powtarzacz(dc, 2, 0, -1, g, true);
                    break;
                case ObrSymbole.IkonaNastawni: Pulpit.Nastawnia(dc, 0, Pulpit.SkrotNastawni ? 8 : 0, 0.75, Pulpit.Label); break;
                case ObrSymbole.WskaznikStacji:
                    Pulpit.WskaznikStacji(dc, PulpitStyl.WskStZal, 0, 0, new StanWskaznika("", 0, true, false, 0), (t, p, h, b, sr) =>
                    {
                        var ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Pulpit.Mono, 9, b, 1.0);
                        dc.DrawText(ft, new Point(sr ? p.X - ft.Width / 2 : p.X, p.Y - ft.Height / 2));
                    });
                    break;
                // znak obok toru (bez przerwy) – tor niżej, żeby zmieścił się w ikonie
                case ObrSymbole.Pk when Pulpit.PrzerwaZnaku(Znak.Pk) == 0: dc.DrawLine(tor, new Point(-20, 8), new Point(20, 8)); Pulpit.Pk(dc, 0, 8, 1, Pulpit.BarwaPk, -1); break;
                case ObrSymbole.Przejazd: dc.DrawLine(tor, new Point(-20, 0), new Point(20, 0)); dc.DrawLine(new Pen(Pulpit.CrossPink, 3), new Point(0, -11), new Point(0, 11)); break;
                default:
                    dc.DrawLine(tor, new Point(-20, 0), new Point(20, 0));
                    Wytnij(dc, new ObrElement { Typ = typ }, 0, 0);
                    switch (typ)
                    {
                        case ObrSymbole.Semafor: Pulpit.Semafor(dc, 0, 0, 1, g, true); break;
                        case ObrSymbole.Tarcza: Pulpit.Tarcza(dc, 0, 0, 1, g); break;
                        case ObrSymbole.Powtarzacz: Pulpit.Powtarzacz(dc, 0, 0, 1, g, true); break;
                        case ObrSymbole.Pk: Pulpit.Pk(dc, 0, 0, 1, Pulpit.BarwaPk, -1); break;
                        case ObrSymbole.Przerwa: dc.DrawRectangle(bg, null, new Rect(-2.5, -4, 5, 8)); break;
                        case ObrSymbole.Wykolejnica: Pulpit.Wykolejnica(dc, 0, 0, g); break;
                        case ObrSymbole.NumerToru: dc.DrawRectangle(bg, null, Pulpit.PoleNumeruToru(0, 0, "1")); break;
                        case ObrSymbole.OpisOdcinka: case ObrSymbole.StrzalkaBlokady: break;
                        default: PulpitStyl.Nieznany(dc, 0, 0); break;
                    }
                    break;
            }
            var tekst = typ switch { ObrSymbole.NumerToru => "1", ObrSymbole.OpisOdcinka => "13", ObrSymbole.Napis => "Abc", _ => null };
            if (tekst != null)
            {
                var ft = new FormattedText(tekst, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Pulpit.Mono, 10, Pulpit.SwLabel, 1.0);
                dc.DrawText(ft, new Point(-ft.Width / 2, typ == ObrSymbole.OpisOdcinka ? 2 : -ft.Height / 2));
            }
        }
        dg.ClipGeometry = new RectangleGeometry(new Rect(-20, -12, 40, 24));
        var img = new DrawingImage(dg); img.Freeze();
        return img;
    }
}
