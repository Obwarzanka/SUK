using System.Windows;
using System.Windows.Media;

namespace LcsWidzew.UI;

/// <summary>
/// Styl MOR-1 (Kombud): barwy wg <c>Zrodla/SPE_notatki.md</c> § 3, kształty zmierzone na zrzutach SPE (PLAN_EDYTOR_MOR.md § 1).
/// Etap EM2: tory i rozjazdy w trzech położeniach. Symbole następnych etapów rysują <see cref="PulpitStyl.Nieznany"/> – nigdy kształt z innego stylu.
/// </summary>
public sealed class PulpitStylMor1 : PulpitStyl
{
    static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

    public override string Wyglad => "mor1";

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
    public override Brush TargetSym { get; } = B(64, 64, 64);
    public override Brush PolePociagu { get; } = B(128, 128, 128);

    // litery 8 × 16 j. – krój znakowy o stałej szerokości; właściwy krój (Fixedsys) po sprawdzeniu licencji
    static Typeface Kroj(FontWeight w) => new(new FontFamily("Consolas"), FontStyles.Normal, w, FontStretches.Normal);
    public override Typeface Mono { get; } = Kroj(FontWeights.Bold);
    public override Typeface MonoB { get; } = Kroj(FontWeights.Bold);
    public override Typeface BlokadaFont { get; } = Kroj(FontWeights.Bold);

    // ---- tory i rozjazdy ----
    /// <summary>Długość przerwy przy rozjeździe od osi toru / od węzła i odległość drugiej przerwy w osi [j.].</summary>
    const double Pole = 16;
    public override double Tor => 3;
    public override double TorPrzerywany => 1;
    public override double TorBezKontroli(double g) => g / 3;
    public override DashStyle KreskiBezKontroli { get; } = Kreski();
    static DashStyle Kreski() { var d = new DashStyle(new double[] { 3, 1 }, 0); d.Freeze(); return d; }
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

    // ---- następne etapy (EM3, EM4) ----
    public override bool Urzadzenia => false;
    public override double Ostrze(double cx, double d) => cx + d * 8;
    public override void Semafor(DrawingContext dc, double cx, double cy, double d, Brush c, bool manewrowy) => Nieznany(dc, cx, cy);
    public override void Wjazdowy(DrawingContext dc, double cx, double cy, double d, Brush c, Brush bg, bool koniec = true) => Nieznany(dc, cx, cy);
    public override void KoniecWyjazdu(DrawingContext dc, double cx, double cy, double d, Brush c) => Nieznany(dc, cx, cy);
    public override void Tarcza(DrawingContext dc, double cx, double cy, double d, Brush c) => Nieznany(dc, cx, cy);
    public override void Powtarzacz(DrawingContext dc, double cx, double cy, double d, Brush c, bool sp) => Nieznany(dc, cx, cy);
    public override void Pk(DrawingContext dc, double cx, double cy, double d, Brush c) => Nieznany(dc, cx, cy);
    public override void Koziol(DrawingContext dc, double x, double y, int od, Brush c) => Nieznany(dc, x, y);
    public override void Wykolejnica(DrawingContext dc, double x, double y, Brush c) => Nieznany(dc, x, y);
    public override void KoniecPrzejazdu(DrawingContext dc, double x, double y, int side, string kind = "Y", Brush barwa = null) => Nieznany(dc, x, y);
    public override void Przejazd(DrawingContext dc, double x, double y0, double y1, string kind = "Y", Brush barwa = null, Brush konce = null) => Nieznany(dc, x, (y0 + y1) / 2);
    public override void Nastawnia(DrawingContext dc, double x, double y, double k, Brush c) => Nieznany(dc, x, y);
    public override Rect NastawniaObrys(double x, double y, double k, double szer) => new(x - 16, y - 16, 32, 32);
    public override void Chlebek(DrawingContext dc, double x, double y, int dir, Brush c) => Nieznany(dc, x, y);
    public override Pen PioroLinii(bool przerywana, Brush c = null) => new(Brushes.Red, 2);
    public override void Peron(DrawingContext dc, Rect r) => Nieznany(dc, r.X + r.Width / 2, r.Y + r.Height / 2);
    public override void GrotBlokady(DrawingContext dc, Point tip, Vector u, double toward, Brush c) => Nieznany(dc, tip.X, tip.Y);
    public override void StrzalkaNeutralna(DrawingContext dc, Point srodek, Vector u, Brush c, Brush bg) => Nieznany(dc, srodek.X, srodek.Y);
}
