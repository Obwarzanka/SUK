// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Media;

namespace Lcs.EdytorZobrazowania2;

/// <summary>Znaczniki zakładki „Gra” (SimRail): odcinki i elementy bez obiektu gry – pomarańczowa przerywana obwiednia / kółko, proponowane podziały toru
/// z topologii gry – kreska w poprzek toru (tylko w edytorze).</summary>
public partial class ObrView
{
    /// <summary>Łamane odcinków do przypięcia [j.].</summary>
    public readonly List<List<Point>> GraBrak = new();
    /// <summary>Miejsca elementów do przypięcia [j.].</summary>
    public readonly List<Point> GraBrakPunkty = new();
    static readonly Brush GraBrush = B(0xff, 0x8c, 0x00, 0xd0);
    /// <summary>Proponowane miejsca podziału toru z topologii gry [j.] – kreska w poprzek toru (kierunek toru w punkcie).</summary>
    public readonly List<(Point P, Vector Kier)> GraPodzialy = new();
    static readonly Brush GraPodzialBrush = B(0xff, 0x30, 0xd0, 0xff);

    void DrawGra(DrawingContext dc)
    {
        if (GraPodzialy.Count > 0)
        {
            var pp = P(GraPodzialBrush, Math.Max(2, 2.5 * Zoom));
            double h = Math.Max(7, 10 * Zoom);
            foreach (var (p, k) in GraPodzialy)
            {
                var c = ToScreen(p.X, p.Y); var n = k.Length > 0 ? new Vector(-k.Y / k.Length, k.X / k.Length) : new Vector(0, 1);
                dc.DrawLine(pp, c - n * h, c + n * h);
            }
        }
        if (GraBrak.Count == 0 && GraBrakPunkty.Count == 0) return;
        var pen = P(GraBrush, Math.Max(2, 3 * Zoom), new double[] { 1.5, 1.5 });
        foreach (var l in GraBrak.Where(l => l.Count >= 2))
            for (int i = 1; i < l.Count; i++) dc.DrawLine(pen, ToScreen(l[i - 1].X, l[i - 1].Y), ToScreen(l[i].X, l[i].Y));
        var ring = P(GraBrush, 2);
        double r = Math.Max(6, 9 * Zoom);
        foreach (var p in GraBrakPunkty) dc.DrawEllipse(null, ring, ToScreen(p.X, p.Y), r, r);
    }
}
