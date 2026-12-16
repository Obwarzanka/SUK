// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Media;

namespace LcsWidzew.UI;

/// <summary>
/// Styl MOR-1 (Kombud): barwy wg <c>Zrodla/SPE_notatki.md</c> § 3, kształty zmierzone na zrzutach SPE (PLAN_EDYTOR_MOR.md § 1).
/// Etapy EM2–EM4: tory, rozjazdy, sygnalizatory, chlebek, wykolejnica, koniec toru, perony, przejazdy, strzałka blokady, nastawnia i wskaźniki stacji.
/// Symbole bez wzoru (okna pociągu, powtórzenia stanu) rysują <see cref="PulpitStyl.Nieznany"/> – nigdy kształt z innego stylu.
/// </summary>
public sealed class PulpitStylMor1 : PulpitStyl
{
    static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

    public override string Wyglad => "mor1";
    public override ObudowaPulpitu Obudowa => ObudowaPulpitu.Mor1;

    public override Brush Bg { get; } = B(0, 0, 0);
    public override Brush Grey { get; } = B(128, 128, 128);
    public override Brush SwLabel { get; } = B(191, 191, 191);
    public override Brush PlatformLine { get; } = B(128, 128, 128);
    public override Brush SigName { get; } = B(255, 220, 0);
    public override Brush TmName { get; } = B(0, 255, 255);
    public override Brush CrossPink { get; } = B(255, 0, 255);
    public override Brush Label { get; } = B(191, 191, 191);
    public override Brush White { get; } = B(255, 255, 255);
    public override Brush Dim2 { get; } = B(128, 128, 128);
    /// <summary>Tło, gdy program czeka na cel jazdy na sygnał zastępczy.</summary>
    public override Brush BgSz { get; } = B(32, 32, 32);
    public override Brush Red { get; } = B(255, 0, 0);
    public override Brush Green { get; } = B(0, 255, 0);
    public override Brush Yellow { get; } = B(255, 220, 0);
    public override Brush Magenta { get; } = B(255, 0, 255);
    public override Brush DarkRed { get; } = B(128, 0, 0);
    public override Brush Cyan { get; } = B(0, 255, 255);
    public override Brush PaleCyan { get; } = B(0, 255, 255);
    public override Brush Brown { get; } = B(192, 128, 0);
    public override Brush Szary { get; } = B(191, 191, 191);
    public override Brush Azure { get; } = B(0, 255, 255);
    /// <summary>Podświetlenie obiektu, którego dotyczy polecenie.</summary>
    public override Brush Orange { get; } = B(192, 128, 0);
    public override Brush Dim { get; } = B(64, 64, 64);
    public override Brush SetFrame { get; } = B(0, 255, 255);
    // wzór SPE: różowa ramka 1 punkt; przy zwrotnicy 17 × 25 j. od punktu rozjazdu w stronę odgałęzienia (16 j. po stronie odgałęzienia,
    // 8 j. po drugiej stronie toru), na torze 33 × 17 j.
    public override Brush RamkaObiektu { get; } = B(255, 0, 255);
    public override Rect? RamkaZwrotnicy(double x, double y, bool minusWDol, bool minusWPrawo) => new Rect(minusWPrawo ? x - 0.5 : x - 16.5, minusWDol ? y - 8.5 : y - 16.5, 17, 25);
    public override double GruboscRamki => 1;
    public override bool PolecenieNaTorze => false;
    public override bool ZnacznikWariantu => false;
    public override bool SprzecznyCiemnoczerwony => true;
    public override double RogRamki => 0;
    public override Brush TargetSym { get; } = B(64, 64, 64);
    public override Brush PolePociagu { get; } = B(128, 128, 128);

    // litery 8 × 16 j. – krój znakowy o stałej szerokości; właściwy krój (Fixedsys) po sprawdzeniu licencji
    static Typeface Kroj(FontWeight w) => new(new FontFamily("Consolas"), FontStyles.Normal, w, FontStretches.Normal);
    public override Typeface Mono { get; } = Kroj(FontWeights.Bold);
    public override Typeface MonoB { get; } = Kroj(FontWeights.Bold);
    public override Typeface BlokadaFont { get; } = Kroj(FontWeights.Bold);
    /// <summary>Znaki 8 × 16 j. jak na wzorze – opisy w skali obrazu.</summary>
    public override bool LiteryZObrazem => true;
    /// <summary>Wzór (SPE): po kliknięciu sygnalizatora możliwe końce przebiegu nie są oznaczane (Zrodla/SPE_notatki.md § 5).</summary>
    public override bool OznaczaCele => false;
    /// <summary>Wzór (SPE, Zrodla/SPE_notatki.md § 8): planowana droga – turkusowe linie przerywane po obu stronach toru.</summary>
    public override bool DrogaPlanowana => true;

    // ---- tory i rozjazdy ----
    /// <summary>Długość przerwy przy rozjeździe od osi toru / od węzła i odległość drugiej przerwy w osi [j.].</summary>
    const double Pole = 16;
    public override double Tor => 3;
    public override double TorPrzerywany => 1;
    public override double TorBezKontroli(double g) => g / 3;
    public override DashStyle KreskiBezKontroli { get; } = Kreski();
    /// <summary>Kreska 3 j., przerwa 1 j. – końce kresek pióra (kwadratowe) dodają po pół grubości.</summary>
    static DashStyle Kreski() { var d = new DashStyle(new double[] { 2, 2 }, 0); d.Freeze(); return d; }
    public override double PolStyku => 0.5;
    /// <summary>W trakcie przestawiania odsunięte są oba ramiona, dojazd do iglicy zostaje.</summary>
    public override double PrzerwaIglicy => 0;
    public override double CiecieOdst(double g) => Pole;
    /// <summary>Końce skosów ucięte prosto – bez stopki.</summary>
    public override double Stopka(double g) => 0;

    public override double Naroznik(Vector odWezla, Vector sasiadOdWezla, double grubosc)
    {
        if (odWezla.Length < 1e-9 || sasiadOdWezla.Length < 1e-9) return 0;
        odWezla.Normalize(); sasiadOdWezla.Normalize();
        double skret = Math.Acos(Math.Clamp(-(odWezla * sasiadOdWezla), -1, 1));
        return skret < 0.01 ? 0 : grubosc / 2 * Math.Tan(Math.Min(skret, Math.PI / 2) / 2);
    }

    /// <summary>
    /// Ramię, do którego zwrotnica nie prowadzi: 16 j. bez toru – skos licząc od osi w pionie, ramię na wprost od węzła w poziomie.
    /// </summary>
    public override (Rect Pas, List<Point> Stopka, Rect PasStopki)? Ciecie(IList<Point> odWezla, double odst, double g)
    {
        if (odWezla.Count < 2) return null;
        var p = odWezla[0]; var v = odWezla[1] - p;
        if (v.Length < 1e-6) return null;
        if (Math.Abs(v.Y) < 1e-6) return (new Rect(Math.Min(p.X, p.X + Math.Sign(v.X) * odst), p.Y - 2 * g, odst, 4 * g), null, Rect.Empty);
        double x = p.X + v.X / Math.Abs(v.Y) * odst;
        return (new Rect(Math.Min(p.X, x) - 2 * g, p.Y - odst, Math.Abs(x - p.X) + 4 * g, 2 * odst), null, Rect.Empty);
    }

    /// <summary>Tory bliżej niż 48 j.: przerwa maleje, żeby ze skosu zostało w środku co najmniej 16 j. (ramię na wprost – zawsze pełna).</summary>
    public override double OdstCiecia(double zasieg, int ciec, double g) =>
        zasieg < 1 ? Pole : Math.Clamp(zasieg / Math.Max(1, ciec) - 8, 4, Pole);

    /// <summary>W osi toru dwie przerwy po 1 j.: w węźle i 16 j. dalej na ramieniu poziomym.</summary>
    public override void PrzerwyRozjazdu(DrawingContext dc, Point wezel, IEnumerable<Vector> ramiona, Brush bg, double g)
    {
        void Kreska(double x) => dc.DrawRectangle(bg, null, new Rect(x - PolStyku, wezel.Y - g, 2 * PolStyku, 2 * g));
        Kreska(wezel.X);
        foreach (var r in ramiona) if (Math.Abs(r.Y) < 1e-6 && Math.Abs(r.X) > Pole - 1e-6) Kreska(wezel.X + Math.Sign(r.X) * Pole);
    }
    /// <summary>Stan zwrotnicy widać na torze rozjazdu, bez znaku w węźle.</summary>
    public override double StanNaTorze => Pole;

    public override void Przerwa(DrawingContext dc, double x, double y, Brush bg) => dc.DrawRectangle(bg, null, new Rect(x - PolStyku, y - 4, 2 * PolStyku, 8));

    // ---- opisy ----
    const double Litery = 14.5;   // Consolas 14,5 – znak szerokości 8 j.
    public override double RozmiarZwrotnicy => Litery;
    public override double RozmiarToru => Litery;
    public override double RozmiarOdcinka => Litery;
    public override Brush NumerZwrotnicy => SwLabel;
    public override bool PlusPrzyNumerze => false;
    public override Rect PoleNumeruToru(double x, double y, string tekst) { double w = 8 * Math.Max(1, tekst?.Length ?? 1) + 2; return new(x - w / 2, y - 7, w, 14); }
    public override string NazwaObrazu(string nazwa) => nazwa ?? "";
    public override double RozmiarNazwy => Litery;
    public override Brush BarwaNazwy => SigName;
    public override double RozmiarDyzurnego => 0;

    // ---- sygnalizatory ----
    /// <summary>Symbol zajmuje pola znakowe 8 j.: semafor z sygnałem manewrowym dwa, pozostałe jedno; w torze po pół jednostki odstępu.</summary>
    static double PolZnaku(Znak z) => z is Znak.Semafor or Znak.Powtarzacz ? 8 : 4;
    public override double PrzerwaZnaku(Znak z) => z switch
    {
        Znak.Pk or Znak.KoniecToru => 0,
        Znak.Wykolejnica => 8,
        _ => PolZnaku(z) + PolStyku,
    };
    public override Rect PoleZnaku(double cx, double cy, double d, Znak z) { double w = PolZnaku(z) + 2; return new(cx - w, cy - 10, 2 * w, 20); }
    /// <summary>Środek napisu w następnym rzędzie znaków: ostrze w prawo – pod torem, w lewo – nad torem; przy chlebku o pół rzędu dalej.</summary>
    public override Vector OpisZnaku(Znak z, double d)
    {
        double s = d < 0 ? -1 : 1;
        return z switch { Znak.Pk => new(0, 24 * s), Znak.KoniecToru => new(0, -24), Znak.Semafor => new(-4, 16 * s), Znak.Powtarzacz => new(0, 20 * s), _ => new(0, 16 * s) };
    }
    public override double RozmiarZnaku(Znak z) => Litery;
    public override string TekstPk(string nazwa) => nazwa ?? "";
    public override Brush BarwaOpisuPk(Brush symbol) => TmName;
    public override Brush BarwaPk => Grey;

    static Geometry Wielokat(params (double X, double Y)[] p)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(new Point(p[0].X, p[0].Y), true, true); for (int i = 1; i < p.Length; i++) c.LineTo(new Point(p[i].X, p[i].Y), false, false); }
        g.Freeze(); return g;
    }
    /// <summary>Pełny trójkąt 8 × 16 j. z krawędziami 45°; <paramref name="x"/> – ostrze.</summary>
    static void Trojkat(DrawingContext dc, double x, double y, double d, Brush c) => dc.DrawGeometry(c, null, Wielokat((x, y), (x - 8 * d, y - 8), (x - 8 * d, y + 8)));
    /// <summary>Otwarty grot 8 × 16 j., kreski 2 j. pod 45°, końce ucięte pionowo; <paramref name="x"/> – ostrze.</summary>
    static void Grot(DrawingContext dc, double x, double y, double d, Brush c)
    {
        const double w = 2.8;
        dc.DrawGeometry(c, null, Wielokat((x, y), (x - 8 * d, y - 8), (x - 8 * d, y - 8 + w), (x - w * d, y), (x - 8 * d, y + 8 - w), (x - 8 * d, y + 8)));
    }
    /// <summary>Trójkąt na czele, a przy sygnale manewrowym grot za nim – ostrzem przy podstawie trójkąta.</summary>
    public override void Semafor(DrawingContext dc, double cx, double cy, double d, Brush c, bool manewrowy)
    {
        Trojkat(dc, cx + d * (manewrowy ? 8 : 4), cy, d, c);
        if (manewrowy) Grot(dc, cx, cy, d, c);
    }
    /// <summary>Wjazdowy wygląda jak semafor tylko pociągowy; koniec przebiegu na szlak pokazuje strzałka blokady.</summary>
    public override void Wjazdowy(DrawingContext dc, double cx, double cy, double d, Brush c, Brush bg, bool koniec = true) => Trojkat(dc, cx + d * 4, cy, d, c);
    public override bool ZnakKoncaWyjazdu => false;
    /// <summary>Wzór Będzina: nad polami SBL nazwy odcinków (napisy z obrazu), bez numerów semaforów odstępowych.</summary>
    public override bool NumeryOdstepowych => false;
    public override void KoniecWyjazdu(DrawingContext dc, double cx, double cy, double d, Brush c) { }
    public override void Tarcza(DrawingContext dc, double cx, double cy, double d, Brush c) => Grot(dc, cx + d * 4, cy, d, c);

    /// <summary>Koniec przebiegu manewrowego – chlebek między torem a opisem; tor pod nim ciągły.</summary>
    public override void Pk(DrawingContext dc, double cx, double cy, double d, Brush c, double strona) => Chlebek(dc, cx, cy, strona > 0 ? -1 : 1, c);
    /// <summary>Zamknięte, spłaszczone półkole 13 × 7,5 j., podstawą 7 j. od osi toru (<paramref name="dir"/> −1 – pod torem).</summary>
    public override void Chlebek(DrawingContext dc, double x, double y, int dir, Brush c)
    {
        double s = dir > 0 ? -1 : 1, y0 = y + 7.5 * s, y1 = y0 + 6.5 * s;
        var k = s < 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
        var g = new StreamGeometry();
        using (var sg = g.Open())
        {
            sg.BeginFigure(new Point(x - 6, y0), false, true);
            sg.ArcTo(new Point(x - 2, y1), new Size(4, 6.5), 0, false, k, true, true);
            sg.LineTo(new Point(x + 2, y1), true, true);
            sg.ArcTo(new Point(x + 6, y0), new Size(4, 6.5), 0, false, k, true, true);
        }
        g.Freeze();
        dc.DrawGeometry(null, new Pen(c, 1.3) { LineJoin = PenLineJoin.Miter }, g);
    }
    public override double RozmiarChlebka => Litery;

    // ---- koniec toru, wykolejnica, peron ----
    /// <summary>Klamra: pion w końcu toru i ramiona w stronę toru; tor bez kontroli – cienka i kropkowana, jak on sam.</summary>
    public override void Koziol(DrawingContext dc, double x, double y, int od, Brush c, bool bezKontroli)
    {
        var g = new StreamGeometry();
        using (var sg = g.Open())
        {
            sg.BeginFigure(new Point(x - od * 5.5, y - 7), false, false);
            sg.LineTo(new Point(x, y - 7), true, false); sg.LineTo(new Point(x, y + 7), true, false); sg.LineTo(new Point(x - od * 5.5, y + 7), true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, bezKontroli ? new Pen(c, TorPrzerywany) { DashStyle = KreskiBezKontroli } : new Pen(c, 2.5) { LineJoin = PenLineJoin.Miter }, g);
    }
    public override void ZnacznikKonca(DrawingContext dc, double x, double y, int od, Brush tor, Brush znak)
    {
        Koziol(dc, x, y, od, tor, false);
        if (znak != null) Chlebek(dc, x, y, 1, znak);
    }
    /// <summary>Pionowa kreska w środku przerwy 16 j.</summary>
    public override void Wykolejnica(DrawingContext dc, double x, double y, Brush c) => dc.DrawRectangle(c, null, new Rect(x - 1.5, y - 8, 3, 16));
    /// <summary>Krawędź peronowa – dwie linie co 4 j.; strona bez krawędzi zostaje otwarta.</summary>
    public override void Peron(DrawingContext dc, Rect r, string odmiana)
    {
        var p = new Pen(PlatformLine, 1);
        double x0 = r.Left + 0.5, x1 = r.Right - 0.5, y0 = r.Top, y1 = r.Bottom;
        void Poziom(double y) => dc.DrawLine(p, new Point(x0, y), new Point(x1, y));
        dc.DrawLine(p, new Point(x0, y0), new Point(x0, y1)); dc.DrawLine(p, new Point(x1, y0), new Point(x1, y1));
        if (odmiana != PeronDol) { Poziom(y0 + 0.5); Poziom(y0 + 4.5); }
        if (odmiana is PeronDol or PeronObie) { Poziom(y1 - 0.5); Poziom(y1 - 4.5); }
    }
    /// <summary>Napis przy stronie otwartej, przy dwóch krawędziach – w środku.</summary>
    public override Point OpisPeronu(Rect r, string odmiana) => new(r.X + r.Width / 2, odmiana == PeronObie ? r.Y + r.Height / 2 : odmiana == PeronDol ? r.Top + 8 : r.Bottom - 8);
    public override double RozmiarPeronu => Litery;
    public override Brush BarwaNapisu => SwLabel;

    // ---- przejazdy (EM4) ----
    /// <summary>Przerwa w linii przejazdu po obu stronach osi toru [j.].</summary>
    const double PrzerwaPrzejazdu = 9;
    /// <summary>Kawałki linii od <paramref name="y0"/> do <paramref name="y1"/> bez miejsc przy torach (<paramref name="nad"/> j. przed osią toru, <paramref name="pod"/> za nią).</summary>
    static IEnumerable<(double A, double B)> BezTorow(double y0, double y1, IReadOnlyList<double> tory, double nad, double pod)
    {
        double a = y0;
        foreach (var t in (tory ?? Array.Empty<double>()).Where(t => t > y0 && t < y1).OrderBy(t => t))
        {
            if (t - nad > a) yield return (a, t - nad);
            a = Math.Max(a, t + pod);
        }
        if (y1 > a) yield return (a, y1);
    }
    /// <summary>Obsługiwany: otwarty różowy, rogatki w ruchu – miga, zamknięty szary; SSP: ostrzeganie wyłączone szary, włączone żółty; bez zależności – szary (SPE_notatki § 3.6).</summary>
    public override Brush BarwaPrzejazdu(string rodzaj, string stan, bool znany, bool miga)
    {
        if (rodzaj == PrzejazdBezZal) return Grey;
        if (rodzaj == PrzejazdSsp)
            return !znany ? Grey : stan switch { "zamkniety" or "zamykanie" or "otwieranie" => Yellow, "uszkodzony" => miga ? White : Red, null => White, _ => Grey };
        return !znany ? CrossPink : stan switch { "zamkniety" => Grey, "zamykanie" or "otwieranie" => miga ? CrossPink : Bg, "uszkodzony" => miga ? White : Red, null => White, _ => CrossPink };
    }
    /// <summary>Nad końcem linii, środkiem: kilometr nad nazwą (SSP – nazwa nad kilometrem, wyżej, bo nad poprzeczką jest kropka).</summary>
    public override IReadOnlyList<(string Tekst, Point P, double Rozm, bool Srodek)> NapisyPrzejazdu(double x, double y0, string nazwa, string km, string rodzaj)
    {
        var r = new List<(string, Point, double, bool)>();
        var (gora, dol) = rodzaj == PrzejazdSsp ? (nazwa, km) : (km, nazwa);
        double d = rodzaj == PrzejazdSsp ? 24 : 16;
        if (!string.IsNullOrEmpty(gora)) r.Add((gora, new Point(x, y0 - d - 16), Litery, true));
        if (!string.IsNullOrEmpty(dol)) r.Add((dol, new Point(x, y0 - d), Litery, true));
        return r;
    }
    public override Brush BarwaNapisuPrzejazdu(bool znany, Brush linia) => SwLabel;
    /// <summary>Linia 2,5 j. (bez zależności – cienka przerywana) z przerwą przy każdym torze i rozwidleniami na końcach; SSP – słupki z czujnikami.</summary>
    public override void Przejazd(DrawingContext dc, double x, double y0, double y1, string kind = "Y", Brush barwa = null, Brush konce = null, IReadOnlyList<double> tory = null)
    {
        if (kind == PrzejazdSsp) { Ssp(dc, x, y0, y1, barwa ?? Grey, tory); return; }
        bool bz = kind == PrzejazdBezZal;
        var c = bz ? Grey : barwa ?? CrossPink;
        var p = bz ? new Pen(c, TorPrzerywany) { DashStyle = KreskiBezKontroli } : new Pen(c, 2.5) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        foreach (var (a, b) in BezTorow(y0 + 8, y1 - 8, tory, PrzerwaPrzejazdu, PrzerwaPrzejazdu)) dc.DrawLine(p, new Point(x, a), new Point(x, b));
        KoniecPrzejazdu(dc, x, y0, -1, kind, bz ? c : konce ?? c); KoniecPrzejazdu(dc, x, y1, 1, kind, bz ? c : konce ?? c);
    }
    /// <summary>Rozwidlenie: z pnia 8 j. przed końcem linii dwa ramiona pod 45° do ±7 j. w końcu (<paramref name="side"/> −1 – koniec górny).</summary>
    public override void KoniecPrzejazdu(DrawingContext dc, double x, double y, int side, string kind = "Y", Brush barwa = null)
    {
        var g = new StreamGeometry();
        using (var s = g.Open()) { s.BeginFigure(new Point(x - 7, y), false, false); s.LineTo(new Point(x, y - side * 8), true, false); s.LineTo(new Point(x + 7, y), true, false); }
        g.Freeze();
        dc.DrawGeometry(null, new Pen(barwa ?? CrossPink, kind == PrzejazdBezZal ? TorPrzerywany : 2.5) { LineJoin = PenLineJoin.Miter }, g);
    }
    /// <summary>SSP: słupek z poprzeczką i kropką na każdym końcu, przerwa przy torze, czujniki – dwa kwadraty 16 j. pod każdym torem.</summary>
    void Ssp(DrawingContext dc, double x, double y0, double y1, Brush c, IReadOnlyList<double> tory)
    {
        var p = new Pen(c, 2.5) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        foreach (var (a, b) in BezTorow(y0, y1, tory, 8, 24)) dc.DrawLine(p, new Point(x, a), new Point(x, b));
        foreach (var t in (tory ?? Array.Empty<double>()).Where(t => t > y0 && t < y1))
        {
            dc.DrawRectangle(c, null, new Rect(x - 8, t + 12, 7.5, 8));
            dc.DrawRectangle(c, null, new Rect(x + 0.5, t + 12, 7.5, 8));
        }
        dc.DrawLine(p, new Point(x - 8, y0), new Point(x + 8, y0)); dc.DrawEllipse(c, null, new Point(x - 4, y0 - 4.5), 2.5, 2.5);
        dc.DrawLine(p, new Point(x - 8, y1), new Point(x + 8, y1)); dc.DrawEllipse(c, null, new Point(x + 4, y1 + 4.5), 2.5, 2.5);
    }

    // ---- strzałka blokady (EM4): nad torem, w rzędzie opisów ----
    public override bool StrzalkaNadTorem => true;
    static Point NadTorem(Point p) => new(p.X, p.Y - 16);
    /// <summary>Grot 8 × 16 j. z ostrzem w <paramref name="tip"/>, <paramref name="k"/> – w prawo (+1) / w lewo (−1).</summary>
    static Geometry GrotStrzalki(Point tip, int k) => Wielokat((tip.X, tip.Y), (tip.X - k * 8, tip.Y - 8), (tip.X - k * 8, tip.Y + 8));
    static int NaEkranie(Vector u, double zwrot) => Math.Sign((Math.Abs(u.X) > 1e-6 ? u.X : u.Y) * zwrot);
    /// <summary>Strzałka 24 × 16 j. (trzon 6 j.) 16 j. nad torem; bez kierunku – dwa groty.</summary>
    public override void StrzalkaBlokady(DrawingContext dc, Point srodek, Vector u, int zwrot, Brush grot, Brush trzon)
    {
        var s = NadTorem(srodek);
        int k = zwrot == 0 ? 0 : NaEkranie(u, zwrot);
        if (k == 0)
        {
            dc.DrawRectangle(grot, null, new Rect(s.X - 2.5, s.Y - 3, 5, 6));      // osobny środek, z przerwą od grotów (obraz „A” Ie-104)
            dc.DrawGeometry(grot, null, GrotStrzalki(new Point(s.X + 12, s.Y), 1)); dc.DrawGeometry(grot, null, GrotStrzalki(new Point(s.X - 12, s.Y), -1));
            return;
        }
        dc.DrawRectangle(trzon, null, new Rect(k > 0 ? s.X - 12 : s.X - 2, s.Y - 3, 14, 6));   // przerwa 2 j. przed grotem (Ie-104: segmenty a i b)
        dc.DrawGeometry(grot, null, GrotStrzalki(new Point(s.X + k * 12, s.Y), k));
    }
    public override Rect PoleStrzalki(Point srodek) { var s = NadTorem(srodek); return new(s.X - 14, s.Y - 10, 28, 20); }
    public override void GrotBlokady(DrawingContext dc, Point tip, Vector u, double toward, Brush c) => dc.DrawGeometry(c, null, GrotStrzalki(tip, NaEkranie(u, toward)));
    public override void StrzalkaNeutralna(DrawingContext dc, Point srodek, Vector u, Brush c, Brush bg) => StrzalkaBlokady(dc, srodek, u, 0, c, c);

    // ---- nastawnia i wskaźniki stacji (EM4) ----
    public override bool SkrotNastawni => false;
    /// <summary>Skala ikony: napis MOR ma litery 14,5 j. (k = wysokość / 10).</summary>
    static double SkalaIkony(double k) => k * 10 / Litery;
    /// <summary>Podwójna ramka 32 × 32 j. z kreską i kropką, środek w punkcie napisu (bez skrótu posterunku).</summary>
    public override void Nastawnia(DrawingContext dc, double x, double y, double k, Brush c)
    {
        double s = SkalaIkony(k);
        dc.DrawRectangle(null, new Pen(c, 1), new Rect(x - 15.5 * s, y - 15.5 * s, 31 * s, 31 * s));
        dc.DrawRectangle(null, new Pen(Dim, 1), new Rect(x - 11.5 * s, y - 11.5 * s, 23 * s, 23 * s));
        dc.DrawRectangle(c, null, new Rect(x - 7.5 * s, y - 6 * s, 15 * s, 3.5 * s));
        dc.DrawEllipse(c, null, new Point(x, y + 3 * s), 2 * s, 2 * s);
    }
    public override Rect NastawniaObrys(double x, double y, double k, double szer) { double s = SkalaIkony(k); return new(x - 16 * s, y - 16 * s, 32 * s, 32 * s); }

    static readonly Brush VRamka = B(149, 255, 146), VLitera = B(187, 255, 187), LicznikTlo = B(0, 80, 160), LicznikCyfry = B(255, 191, 0),
        WzorR = B(255, 0, 0), WzorG = B(0, 255, 0), WzorB = B(0, 0, 255);
    static readonly Pen RamkaWsk = new(B(128, 128, 128), 1);
    /// <summary>
    /// Wzór Blaszki / Ozorków: nazwa żółta z kreską życia (kreska obraca się w takt danych), A / V po 22 × 30 j. (V zielone – napięcie nastawcze załączone,
    /// A ciemnoczerwone – przestawia się zwrotnica), StZal 48 × 30 j., licznik 52 × 20 j. (pięć cyfr), wzorzec barw 48 × 32 j.
    /// </summary>
    public override void WskaznikStacji(DrawingContext dc, string rodzaj, double x, double y, StanWskaznika s, Action<string, Point, double, Brush, bool> tekst)
    {
        switch (rodzaj)
        {
            case WskNapiecie:
                {
                    var a = new Rect(x - 23.5, y - 14.5, 22, 29); var v = new Rect(x + 1.5, y - 14.5, 22, 29);      // ramki 1 j. na środkach pikseli
                    dc.DrawRectangle(s.PrzestawianieMax ? Red : s.Przestawianie ? DarkRed : null, RamkaWsk, a);     // A max – jasnoczerwone (SPE)
                    dc.DrawRectangle(s.Napiecie ? Green : null, s.Napiecie ? new Pen(VRamka, 1) : RamkaWsk, v);
                    tekst("A", new Point(a.X + a.Width / 2, y), Litery, SwLabel, true);
                    tekst("V", new Point(v.X + v.Width / 2, y), Litery, s.Napiecie ? VLitera : SwLabel, true);
                    break;
                }
            case WskStZal:
                dc.DrawRectangle(null, RamkaWsk, new Rect(x - 23.5, y - 14.5, 47, 29));
                tekst("StZal", new Point(x, y), Litery, SwLabel, true);
                break;
            case WskLicznik:
                dc.DrawRoundedRectangle(LicznikTlo, null, new Rect(x - 26, y - 10, 52, 20), 3, 3);
                tekst(Math.Clamp(s.Licznik, 0, 99999).ToString("00000"), new Point(x, y), Litery, LicznikCyfry, true);
                break;
            case WskWzorzec:
                dc.DrawRectangle(WzorR, null, new Rect(x - 24, y - 16, 16, 15)); dc.DrawRectangle(WzorG, null, new Rect(x - 8, y - 16, 16, 15)); dc.DrawRectangle(WzorB, null, new Rect(x + 8, y - 16, 16, 15));
                dc.DrawRectangle(Grey, null, new Rect(x - 24, y + 1, 48, 15));
                dc.DrawRectangle(White, null, new Rect(x - 18, y + 6.5, 36, 4));
                break;
            default:
                {
                    // kreska życia: | / — \ po kolei (w takt danych), bez danych stoi
                    var (dx, dy) = (s.Takt < 0 ? 0 : s.Takt % 4) switch { 0 => (0.0, 7.0), 1 => (5.0, -5.0), 2 => (7.0, 0.0), _ => (5.0, 5.0) };
                    dc.DrawLine(new Pen(SigName, 2), new Point(x - dx, y - dy), new Point(x + dx, y + dy));
                    tekst(s.Nazwa, new Point(x + 16, y), Litery, SigName, false);
                    break;
                }
        }
    }
    public override Rect PoleWskaznika(string rodzaj, double x, double y, string nazwa) => rodzaj switch
    {
        WskNapiecie or WskStZal => new(x - 25, y - 16, 50, 32),
        WskLicznik => new(x - 27, y - 11, 54, 22),
        WskWzorzec => new(x - 25, y - 17, 50, 34),
        _ => new(x - 9, y - 9, 26 + 8 * Math.Max(1, nazwa?.Length ?? 1), 18),
    };

    // ---- symbole bez wzoru ----
    /// <summary>Okna pociągu, powtórzenia stanu i blokada stacyjna – wzoru jeszcze nie ma.</summary>
    public override bool OknaPociagow => false;
    static readonly Pen RamkaPowt = new(B(128, 128, 128), 1);
    /// <summary>
    /// Powtarzacz (Sp) – szara ramka 16 × 20 j. (dwa pola znakowe), w środku grot „&lt;” / „&gt;” 5 × 8 j. ostrzem jak semafor, w barwie stanu;
    /// tor przerwany przy ramce (wzór SPE, właściciel 2026-12-16). Tarcza ostrzegawcza (To) – tak samo (wzoru osobnego brak); rozróżnia je opis.
    /// </summary>
    public override void Powtarzacz(DrawingContext dc, double cx, double cy, double d, Brush c, bool sp)
    {
        double k = d < 0 ? -1 : 1, x = cx + 2.5 * k;
        const double w = 2.4;
        dc.DrawRectangle(Bg, RamkaPowt, new Rect(cx - 7.5, cy - 9.5, 15, 19));
        dc.DrawGeometry(c, null, Wielokat((x, cy), (x - 4.5 * k, cy - 4), (x - 4.5 * k, cy - 4 + w), (x - w * k, cy), (x - 4.5 * k, cy + 4 - w), (x - 4.5 * k, cy + 4)));
    }
    public override Pen PioroLinii(bool przerywana, Brush c = null) => new(Brushes.Red, 2);
}
