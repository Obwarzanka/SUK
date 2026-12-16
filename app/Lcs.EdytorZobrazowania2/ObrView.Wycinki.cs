// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Wycinki obrazu na płótnie (podział stacji na zakładki pulpitu jak w EbiScreen): ramki wycinków nad obrazem z nazwami, i narzędzie
/// Linia cięcia (K) – klik stawia pionową linię cięcia w kolumnie siatki, przeciągnięcie ją przesuwa (poza obraz – usuwa), PPM usuwa.
/// Linie są robocze (nie w pliku); „Podziel wg linii cięcia” w zakładce Obraz robi z nich wycinki.
/// </summary>
public partial class ObrView
{
    /// <summary>Robocze linie cięcia x [j.] (rosnąco).</summary>
    public readonly List<int> Ciecia = new();
    public event Action CieciaZmienione;
    (int From, int Now)? ciecieDrag;

    static readonly Pen CiecieP = P(B(0xff, 0x40, 0xc0), 1.5, new double[] { 6, 4 }), CiecieHotP = P(B(0xff, 0x80, 0xe0), 2.5, new double[] { 6, 3 });
    static readonly Brush CiecieText = B(0xff, 0x80, 0xe0);
    static readonly Brush[] WycFill = { B(0x30, 0xa0, 0xff, 0x50), B(0xff, 0xb0, 0x30, 0x50), B(0x40, 0xd0, 0x80, 0x50), B(0xd0, 0x60, 0xff, 0x50) };
    static readonly Brush[] WycText = { B(0x70, 0xc0, 0xff), B(0xff, 0xc8, 0x70), B(0x80, 0xe8, 0xa8), B(0xe0, 0x98, 0xff) };

    /// <summary>Linia cięcia pod punktem ekranu (do 5 px); null – brak.</summary>
    public int? HitCiecie(Point s)
    {
        var hit = Ciecia.Select(x => (x, d: Math.Abs(ToScreen(x, 0).X - s.X))).Where(z => z.d <= 5).OrderBy(z => z.d).ToList();
        return hit.Count > 0 ? hit[0].x : null;
    }

    public void UstawCiecia(IEnumerable<int> xs)
    {
        Ciecia.Clear(); Ciecia.AddRange(xs.Distinct().OrderBy(x => x));
        CieciaZmienione?.Invoke(); InvalidateVisual();
    }

    void CiecieDown(Point p)
    {
        if (HitCiecie(p) is int x) { ciecieDrag = (x, x); CaptureMouse(); return; }
        var (gx, _) = Snap(p);
        if (gx > 0 && gx < Obraz.Szer && !Ciecia.Contains(gx)) { Ciecia.Add(gx); Ciecia.Sort(); CieciaZmienione?.Invoke(); InvalidateVisual(); }
    }

    bool CiecieMove(Point p)
    {
        if (ciecieDrag is not var (from, was)) return false;
        int now = Snap(p).X; if (now == was) return false;
        ciecieDrag = (from, now); return true;
    }

    void CiecieUp()
    {
        if (ciecieDrag is not var (from, now)) return;
        ciecieDrag = null; ReleaseMouseCapture();
        Ciecia.Remove(from);
        if (now > 0 && now < Obraz.Szer && !Ciecia.Contains(now)) Ciecia.Add(now);   // poza obraz – usunięta
        Ciecia.Sort(); CieciaZmienione?.Invoke(); InvalidateVisual();
    }

    void CiecieRight(Point p)
    {
        if (HitCiecie(p) is int x) { Ciecia.Remove(x); CieciaZmienione?.Invoke(); InvalidateVisual(); }
    }

    /// <summary>Ramki wycinków nad obrazem (pasek z nazwą i zakresem) i ich granice na obrazie; linie cięcia narzędzia.</summary>
    void DrawWycinki(DrawingContext dc, Rect img)
    {
        var w = (Obraz.Wycinki ?? new()).Where(x => x.X1 > x.X0).OrderBy(x => x.X0).ToList();
        for (int i = 0; i < w.Count; i++)
        {
            var x = w[i];
            double l = ToScreen(x.X0, 0).X, r = ToScreen(x.X1, 0).X;
            // pasek nad obrazem – kolejne wycinki na zmianę wyżej i niżej, żeby zakładki (części wspólne) było widać
            double h = 16, top = img.Top - 4 - h * (i % 2 == 0 ? 1 : 2) - (i % 2 == 0 ? 0 : 2);
            var rr = new Rect(l, top, Math.Max(1, r - l), h);
            dc.DrawRectangle(WycFill[i % WycFill.Length], P(WycText[i % WycText.Length], 1), rr);
            var ft = new FormattedText($"{i + 1}. {x.Nazwa}  ({x.X0}–{x.X1})", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Ui, 11, WycText[i % WycText.Length], 1.0)
            { MaxTextWidth = Math.Max(10, rr.Width - 6), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            dc.DrawText(ft, new Point(rr.Left + 3, rr.Top + (h - ft.Height) / 2));
            var pen = P(WycText[i % WycText.Length], 1, new double[] { 2, 4 });
            if (x.X0 > 0) dc.DrawLine(pen, new Point(Math.Round(l) + 0.5, img.Top), new Point(Math.Round(l) + 0.5, img.Bottom));
            if (x.X1 < Obraz.Szer) dc.DrawLine(pen, new Point(Math.Round(r) + 0.5, img.Top), new Point(Math.Round(r) + 0.5, img.Bottom));
        }
        if (Tool != ObrTool.Ciecie && Ciecia.Count == 0) return;
        var xs = Ciecia.Where(x => ciecieDrag is not var (f, _) || x != f).ToList();
        if (ciecieDrag is var (_, n)) xs.Add(n);
        int? hot = Tool == ObrTool.Ciecie && CursorPt is var (cx, _) ? Ciecia.Cast<int?>().FirstOrDefault(x => Math.Abs(ToScreen(x.Value, 0).X - ToScreen(cx, 0).X) <= 5) : null;
        foreach (var x in xs)
        {
            double sx = Math.Round(ToScreen(x, 0).X) + 0.5;
            bool on = x == hot || ciecieDrag is var (_, m) && m == x;
            dc.DrawLine(on ? CiecieHotP : CiecieP, new Point(sx, img.Top - 2), new Point(sx, img.Bottom + 2));
            var ft = new FormattedText($"✂ {x}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ui, 10, CiecieText, 1.0);
            dc.DrawText(ft, new Point(sx - ft.Width / 2, img.Bottom + 4));
        }
    }

    /// <summary>Zakres x0–x1 obrazu (wycinek) na całą szerokość okna, z paskiem wycinków nad obrazem.</summary>
    public void FitX(int x0, int x1)
    {
        if (Obraz == null || ActualWidth < 10 || ActualHeight < 10 || x1 <= x0) return;
        double z = Math.Clamp(Math.Min((ActualWidth - 40) / (x1 - x0), (ActualHeight - 80) / Obraz.Wys), MinZoom, MaxZoom);
        Zoom = z; Off = new Point((ActualWidth - (x1 - x0) * z) / 2 - x0 * z, (ActualHeight - Obraz.Wys * z + 40) / 2);
        ViewChanged?.Invoke(); InvalidateVisual();
    }

    Cursor CiecieKursor(Point p) => ciecieDrag != null || HitCiecie(p) != null ? Cursors.SizeWE : Cursors.Cross;
}
