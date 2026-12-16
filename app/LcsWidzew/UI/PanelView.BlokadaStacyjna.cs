// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LcsWidzew.Model;
using LcsWidzew.Sim;

namespace LcsWidzew.UI;

/// <summary>
/// Blokada stacyjna na obrazie szczegółowym (Ie-104 § 8 pkt 20, zał. pkt 18): ramki w kształcie strzałki (szare, grotem w kierunku,
/// dla którego otrzymywana jest zgoda lub wydawany nakaz), w nich nazwy bloków w barwie stanu. Na obrazie poglądowym – bez blokady
/// stacyjnej (§ 7 pkt 17).
/// </summary>
public partial class PanelView
{
    public event Action<string, MouseButtonEventArgs> BlokStacyjnyClicked;
    /// <summary>Wskaźnik stacji z menu (indeks w <c>Station.Indicators</c>).</summary>
    public event Action<string, MouseButtonEventArgs> WskaznikClicked;
    /// <summary>Prostokąty nazw bloków z ostatniego rysowania (współrzędne obrazu) – do trafiania myszą.</summary>
    readonly List<(Rect R, string Id)> bsTrafienia = new();
    Typeface BsFont => Rys.BlokadaFont;

    bool RamkaNaObrazie(RamkaBsDef f) => OnPage(f.X) && (string.IsNullOrEmpty(f.Post) || Page == null || Page.Posts.Count == 0 || Page.Posts.Contains(f.Post));

    void RysujBlokadeStacyjna(DrawingContext dc, double dpi)
    {
        bsTrafienia.Clear();
        var L = Lay; if (Overview || L.RamkiBs.Count == 0) return;
        foreach (var f in L.RamkiBs.Where(RamkaNaObrazie))
        {
            double size = 11 * fontK, wiersz = size * 1.35, pad = 5, odstep = 6, grot = 8;
            var teksty = f.Wiersze.Select(w => w.Select(id => (Id: id, Ft: new FormattedText(L.BlokiStacyjne.GetValueOrDefault(id)?.Label ?? id, CultureInfo.InvariantCulture,
                                                    FlowDirection.LeftToRight, BsFont, size, Grey, dpi))).ToList()).ToList();
            double szer = teksty.Max(w => w.Sum(t => t.Ft.Width) + odstep * Math.Max(0, w.Count - 1)) + 2 * pad;
            double wys = Math.Max(f.H, teksty.Count * wiersz + 4);
            double x = f.X, y = f.Y;
            // ramka – strzałka (Ie-104 pkt 20 ust. 1 lit. b)
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                if (f.Kier > 0)
                {
                    c.BeginFigure(new Point(x, y), false, true);
                    c.PolyLineTo(new[] { new Point(x + szer, y), new Point(x + szer + grot, y + wys / 2), new Point(x + szer, y + wys), new Point(x, y + wys) }, true, false);
                }
                else
                {
                    c.BeginFigure(new Point(x, y), false, true);
                    c.PolyLineTo(new[] { new Point(x + szer, y), new Point(x + szer, y + wys), new Point(x, y + wys), new Point(x - grot, y + wys / 2) }, true, false);
                }
            }
            g.Freeze();
            dc.DrawGeometry(null, new Pen(Grey, 1.4), g);
            double ty = y + (wys - teksty.Count * wiersz) / 2;
            foreach (var w in teksty)
            {
                double tx = x + pad;
                foreach (var (id, ft0) in w)
                {
                    var (barwa, krzyz) = BarwaBloku(id, f);
                    var ft = new FormattedText(ft0.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, BsFont, size, barwa ?? Brushes.Transparent, dpi);
                    var r = new Rect(tx, ty + (wiersz - ft.Height) / 2, ft.Width, ft.Height);
                    if (barwa != null) dc.DrawText(ft, r.TopLeft);
                    // awaryjnie odwołany: czerwone strzałki na skos przez nazwę (Ie-104 zał. pkt 18 ppkt 4)
                    if (krzyz && barwa != null)
                    {
                        var p = new Pen(Red, 1.2);
                        dc.DrawLine(p, new Point(r.Left - 2, r.Top - 2), new Point(r.Right + 2, r.Bottom + 2));
                        dc.DrawLine(p, new Point(r.Right + 2, r.Top - 2), new Point(r.Left - 2, r.Bottom + 2));
                    }
                    if (SelObj == "bst:" + id) dc.DrawRoundedRectangle(null, new Pen(SetFrame, 1.6), new Rect(r.X - 3, r.Y - 2, r.Width + 6, r.Height + 4), 2, 2);
                    bsTrafienia.Add((new Rect(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6), id));
                    tx += ft.Width + odstep;
                }
                ty += wiersz;
            }
        }
    }

    /// <summary>
    /// Barwa nazwy bloku wg stanu (Ie-104 pkt 20 ust. 2): szary – brak; zielony migający – danie zgody (strona dająca zgodę);
    /// żółty migający – przeblokowywanie; zielony – nakaz / zgoda; czerwony – wykorzystane; czerwony migający – awaryjnie odwołane.
    /// null – faza wygaszona migania.
    /// </summary>
    (Brush Barwa, bool Krzyz) BarwaBloku(string id, RamkaBsDef f)
    {
        var I = Ind;
        if (I == null || I.NoLink || !I.BlokiSt.TryGetValue(id, out var s) || s.NoData) return (White, false);   // brak danych – biały (Ie-104 § 4)
        var b = Lay.BlokiStacyjne.GetValueOrDefault(id);
        return s.Stan switch
        {
            StanBs.Przeblok => (BlinkOn ? Yellow : null, false),
            StanBs.Dany => b != null && b.Zgoda && f.Post == b.Wyk ? (BlinkOn ? Green : null, false) : (Green, false),
            StanBs.Wykorzystany => (Red, false),
            StanBs.Awaryjny => (BlinkOn ? Red : null, true),
            _ => (Grey, false)
        };
    }

    string TrafBlokStacyjny(Point w)
    {
        foreach (var (r, id) in bsTrafienia) if (r.Contains(w)) return id;
        return null;
    }

    string OpisBlokuStacyjnego(string id)
    {
        var L = Lay; var b = L.BlokiStacyjne.GetValueOrDefault(id); if (b == null) return id;
        var s = Ind?.BlokiSt.GetValueOrDefault(id);
        string P(string p) => L.Posts.GetValueOrDefault(p ?? "") ?? p;
        var stan = s == null || s.NoData ? "brak danych" : s.Stan switch
        {
            StanBs.Przeblok => s.Cel == StanBs.Brak ? "przeblokowywanie – zwrot" : "przeblokowywanie",
            StanBs.Dany => b.Zgoda ? "zgoda" : "nakaz", StanBs.Wykorzystany => (b.Zgoda ? "zgoda" : "nakaz") + " wykorzystan" + (b.Zgoda ? "a" : "y") + (s.UzycieZakonczone ? " – przebieg zwolniony, zwrot poleceniem" : ""),
            StanBs.Awaryjny => "awaryjnie odwołan" + (b.Zgoda ? "a" : "y"), _ => "stan podstawowy"
        };
        var sygn = string.Join(", ", b.Sygnaly.Select(Station.Lbl));
        return $"Blokada stacyjna {b.Label} – {b.RodzajNazwa} ({P(b.Dajacy)} → {P(b.Otrzymujacy)}; {sygn}): {stan}   ·  LPM: polecenia w panelu";
    }
}
