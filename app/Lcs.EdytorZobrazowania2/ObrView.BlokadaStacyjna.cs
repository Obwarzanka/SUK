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
/// Ramki blokady stacyjnej na płótnie (Ie-104 § 8 pkt 20): szara strzałka z nazwami bloków jak na pulpicie. Stawianie – klik po
/// „Postaw ramkę” w zakładce Blokada stacyjna (<see cref="StawianieRamkiBs"/>), przesuwanie – przeciągnięcie ramki, zaznaczenie – klik.
/// </summary>
public partial class ObrView
{
    /// <summary>Oznaczenie bloku po Id (ustawia okno – bloki są w projekcie, nie w obrazie).</summary>
    public Func<string, string> EtykietaBs = id => id;
    /// <summary>Następny klik na obrazie stawia ramkę (lewy górny róg w siatce).</summary>
    public bool StawianieRamkiBs;
    public event Action<int, int> RamkaBsPostawiona;
    /// <summary>Ramka przesunięta (Id, nowy lewy górny róg).</summary>
    public event Action<string, int, int> RamkaBsPrzesunieta;
    public event Action<string> RamkaBsWybrana;
    /// <summary>Zaznaczona ramka (Id) – obwódka turkusowa.</summary>
    public string WybranaRamkaBs;
    (string Id, Point Od, int[] P0, int Dx, int Dy)? ramkaDrag;
    Typeface BsFont => Pulpit.BlokadaFont;
    const double BsSize = 11, BsPad = 5, BsOdstep = 6, BsGrot = 8;

    /// <summary>Wymiary ramki [j.]: szerokość części prostokątnej i wysokość.</summary>
    public (double W, double H) RozmiarRamkiBs(ObrRamkaBs r)
    {
        double w = 0;
        foreach (var row in r.Wiersze)
            w = Math.Max(w, row.Sum(id => Tekst(EtykietaBs(id)).Width) + BsOdstep * Math.Max(0, row.Count - 1));
        return (w + 2 * BsPad, Math.Max(r.H, Math.Max(1, r.Wiersze.Count) * BsSize * 1.35 + 4));
    }

    FormattedText Tekst(string s, Brush b = null) => new(s ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, BsFont, BsSize, b ?? Pulpit.Grey, 1.0);

    Rect ProstRamki(ObrRamkaBs r, int[] p = null)
    {
        p ??= r.P; var (w, h) = RozmiarRamkiBs(r);
        return r.Kier > 0 ? new Rect(p[0], p[1], w + BsGrot, h) : new Rect(p[0] - BsGrot, p[1], w + BsGrot, h);
    }

    public ObrRamkaBs HitRamkaBs(Point s)
    {
        if (Obraz?.RamkiBs == null) return null;
        var (x, y) = ToImage(s);
        return Obraz.RamkiBs.LastOrDefault(r => ProstRamki(r).Contains(x, y));
    }

    /// <summary>Lewy przycisk: stawianie albo chwycenie ramki. true – obsłużone.</summary>
    bool RamkaBsDown(Point p)
    {
        if (Obraz == null) return false;
        if (StawianieRamkiBs)
        {
            StawianieRamkiBs = false;
            var (gx, gy) = Snap(p);
            if (gx >= 0 && gy >= 0 && gx <= Obraz.Szer && gy <= Obraz.Wys) RamkaBsPostawiona?.Invoke(gx, gy);
            return true;
        }
        if (HitRamkaBs(p) is not ObrRamkaBs r) return false;
        WybranaRamkaBs = r.Id; RamkaBsWybrana?.Invoke(r.Id);
        ramkaDrag = (r.Id, p, r.P.ToArray(), 0, 0);
        InvalidateVisual();
        return true;
    }

    void RamkaBsMove(Point p)
    {
        if (ramkaDrag is not var (id, od, p0, _, _)) return;
        int g = Math.Max(1, Siatka);
        int dx = (int)Math.Round((p.X - od.X) / Zoom / g) * g, dy = (int)Math.Round((p.Y - od.Y) / Zoom / g) * g;
        ramkaDrag = (id, od, p0, dx, dy);
        InvalidateVisual();
    }

    void RamkaBsUp()
    {
        if (ramkaDrag is not var (id, _, p0, dx, dy)) return;
        ramkaDrag = null;
        if (dx != 0 || dy != 0) RamkaBsPrzesunieta?.Invoke(id, p0[0] + dx, p0[1] + dy);
    }

    void DrawRamkiBs(DrawingContext dc)
    {
        if (Obraz?.RamkiBs == null) return;
        foreach (var r in Obraz.RamkiBs)
        {
            var p = ramkaDrag is var (did, _, p0, dx, dy) && did == r.Id ? new[] { p0[0] + dx, p0[1] + dy } : r.P;
            var (w, h) = RozmiarRamkiBs(r);
            Point S(double x, double y) => ToScreen(x, y);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double x = p[0], y = p[1];
                c.BeginFigure(S(x, y), false, true);
                if (r.Kier > 0) c.PolyLineTo(new[] { S(x + w, y), S(x + w + BsGrot, y + h / 2), S(x + w, y + h), S(x, y + h) }, true, false);
                else c.PolyLineTo(new[] { S(x + w, y), S(x + w, y + h), S(x, y + h), S(x - BsGrot, y + h / 2) }, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, new Pen(Pulpit.Grey, Math.Max(1, 1.4 * Zoom)), g);
            double ty = p[1] + (h - r.Wiersze.Count * BsSize * 1.35) / 2;
            foreach (var row in r.Wiersze)
            {
                double tx = p[0] + BsPad;
                foreach (var id in row)
                {
                    var ft = Tekst(EtykietaBs(id));
                    dc.PushTransform(new ScaleTransform(Zoom, Zoom, 0, 0));
                    dc.DrawText(ft, new Point(Off.X / Zoom + tx, Off.Y / Zoom + ty + (BsSize * 1.35 - ft.Height) / 2));
                    dc.Pop();
                    tx += ft.Width + BsOdstep;
                }
                ty += BsSize * 1.35;
            }
            if (r.Id == WybranaRamkaBs)
            {
                var rr = ProstRamki(r, p);
                dc.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(0x20, 0xe0, 0xc0)), 1.5), new Rect(ToScreen(rr.X - 3, rr.Y - 3), ToScreen(rr.Right + 3, rr.Bottom + 3)));
            }
        }
    }
}
