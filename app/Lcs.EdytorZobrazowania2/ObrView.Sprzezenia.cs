// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Media;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zwrotnice sprzężone na płótnie (tylko w edytorze, nie na pulpicie): przerywana linia między węzłami pary, przy niej „≡” (położenia zgodne)
/// albo „⇄” (przeciwne). Pary podaje okno (<see cref="SprzezeniaNaObrazie"/>) – sprzężenia są w projekcie, nie w obrazie.
/// </summary>
public partial class ObrView
{
    /// <summary>Pary węzłów rozjazdów sprzężonych na obrazie i czy położenia są przeciwne (ustawia okno).</summary>
    public Func<ObrObraz, List<(string A, string B, bool Odwrotne)>> SprzezeniaNaObrazie = _ => new();
    static readonly Pen SprzPen = P(B(0x30, 0xc0, 0xff, 0xd0), 1.5, new[] { 3.0, 2.5 });
    static readonly Brush SprzTxt = B(0x30, 0xc0, 0xff);

    void DrawSprzezenia(DrawingContext dc, ObrObraz o)
    {
        foreach (var (a, b, odwr) in SprzezeniaNaObrazie(o))
        {
            if (o.Wezly.FirstOrDefault(w => w.Id == a) is not ObrWezel wa || o.Wezly.FirstOrDefault(w => w.Id == b) is not ObrWezel wb) continue;
            var pa = ToScreen(wa.P); var pb = ToScreen(wb.P);
            dc.DrawLine(SprzPen, pa, pb);
            foreach (var p in new[] { pa, pb }) dc.DrawEllipse(null, SprzPen, p, 6, 6);
            var ft = new FormattedText(odwr ? "⇄" : "≡", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Ui, 12, SprzTxt, 1.0);
            dc.DrawText(ft, new Point((pa.X + pb.X) / 2 + 4, (pa.Y + pb.Y) / 2 - ft.Height - 2));
        }
    }
}
