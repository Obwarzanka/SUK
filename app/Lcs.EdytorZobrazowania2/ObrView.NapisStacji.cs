// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Lcs.Model;
using LcsWidzew.UI;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Napis z nazwą stacji i wiersz „Dyżurny ruchu” – rysuje je pulpit, edytor pokazuje je w tym samym miejscu, żeby było widać, czy nie
/// nachodzą na tory (uwaga właściciela 2026-12-08). Narzędzie Wskaż: przeciągnięcie napisu zmienia jego miejsce (<see cref="ObrObraz.NapisStacji"/>).
/// </summary>
public partial class ObrView
{
    /// <summary>Napis przesunięty – nowy środek [j.].</summary>
    public event Action<int, int> NapisStacjiPrzesuniety;
    (Point Od, int X0, int Y0, int Dx, int Dy)? napisDrag;
    static readonly Brush NapisRamka = Zamrozony(Color.FromRgb(0x60, 0x90, 0xc0));
    const double DyzurnyOdstep = 30;

    double NapisSize => Rys.RozmiarNazwy;
    double DyzurnySize => Rys.RozmiarDyzurnego;

    static Brush Zamrozony(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    FormattedText NapisTekst(string s, double size, Brush b) => new(s ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, size, b, 1.0);

    /// <summary>Środek napisu [j.] – w trakcie przeciągania przesunięty.</summary>
    (int X, int Y) NapisP()
    {
        var (x, y) = Obraz.NapisStacjiP;
        return napisDrag is var (_, x0, y0, dx, dy) ? (x0 + dx, y0 + dy) : (x, y);
    }

    /// <summary>Obszar napisu (nazwa i wiersz dyżurnego) [j.].</summary>
    Rect NapisRect()
    {
        var (x, y) = NapisP();
        var n = NapisTekst(Pulpit.NazwaObrazu(Obraz.Nazwa), NapisSize, Rys.NazwaStacji);
        if (DyzurnySize <= 0) return new Rect(x - n.Width / 2 - 4, y - n.Height / 2 - 2, n.Width + 8, n.Height + 4);
        double w = Math.Max(n.Width, 160);
        return new Rect(x - w / 2 - 4, y - DyzurnyOdstep - DyzurnySize, w + 8, DyzurnyOdstep + DyzurnySize + n.Height / 2 + 4);
    }

    bool NapisDown(Point p)
    {
        if (Obraz == null || Tool != ObrTool.Wskaz) return false;
        var (x, y) = ToImage(p);
        if (!NapisRect().Contains(x, y)) return false;
        var (cx, cy) = Obraz.NapisStacjiP;
        napisDrag = (p, cx, cy, 0, 0);
        InvalidateVisual();
        return true;
    }

    void NapisMove(Point p)
    {
        if (napisDrag is not var (od, x0, y0, _, _)) return;
        int g = Math.Max(1, Siatka);
        int dx = (int)Math.Round((p.X - od.X) / Zoom / g) * g, dy = (int)Math.Round((p.Y - od.Y) / Zoom / g) * g;
        napisDrag = (od, x0, y0, dx, dy);
        InvalidateVisual();
    }

    void NapisUp()
    {
        if (napisDrag is not var (_, x0, y0, dx, dy)) return;
        napisDrag = null;
        if (dx != 0 || dy != 0) NapisStacjiPrzesuniety?.Invoke(x0 + dx, y0 + dy);
        InvalidateVisual();
    }

    void DrawNapisStacji(DrawingContext dc)
    {
        if (Obraz == null) return;
        var (x, y) = NapisP();
        void T(string s, double size, Brush b, double cy)
        {
            var ft = NapisTekst(s, size, b);
            dc.PushTransform(new ScaleTransform(Zoom, Zoom, 0, 0));
            dc.DrawText(ft, new Point(Off.X / Zoom + x - ft.Width / 2, Off.Y / Zoom + cy - ft.Height / 2));
            dc.Pop();
        }
        if (DyzurnySize > 0) T("Dyżurny ruchu: …", DyzurnySize, Pulpit.Grey, y - DyzurnyOdstep);
        T(Pulpit.NazwaObrazu(Obraz.Nazwa), NapisSize, Rys.NazwaStacji, y);
        if (Czysty) return;
        var r = NapisRect();
        var pen = new Pen(NapisRamka, 1) { DashStyle = DashStyles.Dash };
        dc.DrawRectangle(null, napisDrag != null ? new Pen(NapisRamka, 1.5) : pen, new Rect(ToScreen(r.X, r.Y), ToScreen(r.Right, r.Bottom)));
    }
}
