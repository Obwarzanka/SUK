// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Media;

namespace LcsWidzew.UI;

/// <summary>Geometria bez wyglądu, wspólna dla stylów pulpitu (<see cref="PulpitStyl"/>) – kształt i wymiary podaje wywołujący.</summary>
public static class PulpitGeometria
{
    public static Geometry Tri(double tipX, double cy, double d, double h, bool filled)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(new Point(tipX, cy), filled, true); c.LineTo(new Point(tipX - d * 1.5 * h, cy - h), true, false); c.LineTo(new Point(tipX - d * 1.5 * h, cy + h), true, false); }
        g.Freeze(); return g;
    }
    public static Geometry Chevron(double tipX, double cy, double d, double h, double len)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(new Point(tipX - d * len, cy - h), false, false); c.LineTo(new Point(tipX, cy), true, false); c.LineTo(new Point(tipX - d * len, cy + h), true, false); }
        g.Freeze(); return g;
    }

    /// <summary>Łamana linii [j.].</summary>
    public static void Linia(DrawingContext dc, IReadOnlyList<Point> pts, Pen pen)
    {
        if (pts.Count < 2) return;
        var g = new StreamGeometry();
        using (var sg = g.Open())
        {
            sg.BeginFigure(pts[0], false, false);
            for (int i = 1; i < pts.Count; i++) sg.LineTo(pts[i], true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    /// <summary>Prostokąt obejmujący punkty (obszar do <see cref="Bez"/>).</summary>
    public static Rect Obwiednia(IEnumerable<Point> pts)
    {
        var r = Rect.Empty; foreach (var q in pts) r.Union(q); return r;
    }

    /// <summary>
    /// Obszar rysowania bez podanych pasów (do <c>DrawingContext.PushClip</c>). <paramref name="obszar"/> – to, co się rysuje (np. łamana
    /// toru), z zapasem: przy rysowaniu na ekranie (karta graficzna, float) ogromny prostokąt ±1e6 psuł przycięcie – w oknie pulpitu pas
    /// nie wycinał nic, a stopka rysowała się obok całego skosu („kolce”, KGA 2026-12-03); zrzut programowy tego nie pokazywał.
    /// </summary>
    public static Geometry Bez(IEnumerable<Rect> pasy, Rect obszar)
    {
        obszar.Inflate(50, 50);
        Geometry g = new RectangleGeometry(obszar);
        foreach (var p in pasy) if (!p.IsEmpty) g = new CombinedGeometry(GeometryCombineMode.Exclude, g, new RectangleGeometry(p));
        g.Freeze(); return g;
    }
}
