// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zakładka Obraz – „Podział na zakładki pulpitu” (jak w EbiScreen, decyzja właściciela 2026-12-07): jeden rysunek stacji,
/// kilka zakładek na pulpicie. Dwa sposoby: linie cięcia stawiane myszą (narzędzie Linia cięcia, K) albo równe części
/// (program stawia linie, omijając głowice – można je potem poprawić), potem „Podziel wg linii cięcia”. Tor przecięty linią jest
/// w całości na obu zakładkach. Ramka każdego wycinka (x0, x1) i nazwa – do poprawienia ręcznie.
/// </summary>
public partial class MainWindow
{
    public readonly TextBox CzesciBox = new() { Text = "2", Width = 36, Margin = new Thickness(4, 0, 4, 0), VerticalContentAlignment = VerticalAlignment.Center };
    static readonly Brush UwagaFg = new SolidColorBrush(Color.FromRgb(0xb0, 0x50, 0x00));

    void BudujWycinkiPanel()
    {
        var o = Obraz; int g = Doc.P.Siatka;
        ImgPanel.Children.Add(Label("Podział na zakładki pulpitu (jak w EbiScreen)"));
        ImgPanel.Children.Add(Note("Rysunek zostaje jeden, a każdy wycinek to osobna zakładka na pulpicie. Tor przecięty linią cięcia jest w całości na obu zakładkach; zwrotnica i semafor to wciąż jeden obiekt."));
        var r1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        r1.Children.Add(Btn("Linia cięcia (K)", (s, e) => SetTool(ObrTool.Ciecie), "Narzędzie Linia cięcia: klik na płótnie – pionowa linia cięcia; przeciągnięcie – przesunięcie (poza obraz – usunięcie); PPM – usunięcie"));
        r1.Children.Add(new TextBlock { Text = "  Równe części:", VerticalAlignment = VerticalAlignment.Center });
        (CzesciBox.Parent as Panel)?.Children.Remove(CzesciBox); r1.Children.Add(CzesciBox);
        r1.Children.Add(Btn("Wstaw linie", (s, e) => RowneCzesci(), "Linie cięcia dzielące rysunek na tyle równych części; przesunięte tam, gdzie nie ma rozjazdu ani symbolu. Popraw je myszą i „Podziel wg linii cięcia”."));
        ImgPanel.Children.Add(r1);
        var r2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        var podz = Btn($"Podziel wg linii cięcia ({View.Ciecia.Count})", (s, e) => PodzielWgCiec(), "Wycinki z linii cięcia: części między liniami, każda poszerzona o tory przecięte linią");
        podz.IsEnabled = View.Ciecia.Count > 0; r2.Children.Add(podz);
        var usun = Btn("Usuń podział", (s, e) => { Ch("Usunięcie podziału na zakładki", q => q.Wycinki = null); Message("Obraz znowu jedną zakładką pulpitu (Ctrl+Z przywraca podział)"); }, "Cały obraz jedną zakładką pulpitu");
        usun.Margin = new Thickness(6, 0, 0, 0); usun.IsEnabled = o.Wycinki?.Count > 0; r2.Children.Add(usun);
        ImgPanel.Children.Add(r2);
        if (o.Wycinki?.Count > 0)
        {
            ImgPanel.Children.Add(Note("Wycinki: nazwa zakładki na pulpicie i ramka x0, x1 [j.] (cała wysokość obrazu)."));
            int i = 0;
            foreach (var w in o.Wycinki.OrderBy(x => x.X0).ToList())
            {
                var id = w.Id; i++;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
                var del = Btn("✕", (s, e) => Ch("Usunięcie wycinka", q => { q.Wycinki.RemoveAll(x => x.Id == id); if (q.Wycinki.Count == 0) q.Wycinki = null; }), "Usuń ten wycinek");
                DockPanel.SetDock(del, System.Windows.Controls.Dock.Right); row.Children.Add(del);
                var pok = Btn("Pokaż", (s, e) => View.FitX(w.X0, w.X1), "Ten wycinek na całe okno");
                pok.Margin = new Thickness(3, 0, 3, 0); DockPanel.SetDock(pok, System.Windows.Controls.Dock.Right); row.Children.Add(pok);
                var zakres = new TextBox { Text = $"{w.X0}, {w.X1}", Width = 82, ToolTip = "Ramka wycinka: x0, x1 [j.]", VerticalContentAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(zakres, System.Windows.Controls.Dock.Right); row.Children.Add(zakres);
                var nazwa = new TextBox { Text = w.Nazwa, ToolTip = "Nazwa zakładki na pulpicie", Margin = new Thickness(0, 0, 4, 0), VerticalContentAlignment = VerticalAlignment.Center };
                row.Children.Add(new TextBlock { Text = $"{i}.", Width = 18, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(nazwa);
                void ZapiszNazwe() { var t = nazwa.Text.Trim(); if (!refreshing && t != w.Nazwa) Ch("Nazwa wycinka", q => { if (q.Wycinki?.FirstOrDefault(x => x.Id == id) is ObrWycinek x) x.Nazwa = t; }); }
                void ZapiszZakres()
                {
                    if (refreshing) return;
                    var l = Liczby(zakres.Text);
                    if (l == null || l.Count != 2 || l[0] < 0 || l[1] > o.Szer || l[1] - l[0] < 4 * g)
                    {
                        Message($"Ramka wycinka: dwie liczby x0, x1 [j.] od 0 do {o.Szer}, x1 większe od x0"); zakres.Text = $"{w.X0}, {w.X1}"; return;
                    }
                    int a = ZobTory.Grid(l[0], g), b = ZobTory.Grid(l[1], g);
                    if (a != w.X0 || b != w.X1) Ch("Ramka wycinka", q => { if (q.Wycinki?.FirstOrDefault(x => x.Id == id) is ObrWycinek x) { x.X0 = a; x.X1 = b; } });
                }
                nazwa.LostFocus += (s, e) => ZapiszNazwe(); nazwa.KeyDown += (s, e) => { if (e.Key == Key.Enter) ZapiszNazwe(); };
                zakres.LostFocus += (s, e) => ZapiszZakres(); zakres.KeyDown += (s, e) => { if (e.Key == Key.Enter) ZapiszZakres(); };
                ImgPanel.Children.Add(row);
            }
            foreach (var u in ObrWycinki.Uwagi(o))
                ImgPanel.Children.Add(new TextBlock { Text = "⚠ " + u, Foreground = UwagaFg, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) });
        }
    }

    /// <summary>Równe części: linie cięcia od programu (do poprawienia myszą), narzędzie Linia cięcia.</summary>
    public void RowneCzesci()
    {
        if (Obraz == null) return;
        if (!int.TryParse(CzesciBox.Text.Trim(), out int n) || n < 2 || n > 12) { Message("Równe części: liczba od 2 do 12"); return; }
        var c = ObrWycinki.RowneCiecia(Obraz, n, Doc.P.Siatka);
        if (c.Count == 0) { Message("Rysunek za wąski na tyle części"); return; }
        View.UstawCiecia(c);
        if (View.Tool != ObrTool.Ciecie) { View.Tool = ObrTool.Ciecie; RefreshTools(); }
        Message($"Linie cięcia na {n} części: {string.Join(", ", c)} j. – popraw myszą (przeciągnij), potem „Podziel wg linii cięcia”");
    }

    /// <summary>Wycinki z linii cięcia (jedna zmiana – Ctrl+Z); linie znikają, narzędzie Wskaż.</summary>
    public void PodzielWgCiec()
    {
        if (Obraz == null || View.Ciecia.Count == 0) { Message("Najpierw postaw linie cięcia (K) albo wstaw równe części"); return; }
        var w = ObrWycinki.ZCiec(Obraz, View.Ciecia, Doc.P.Siatka);
        Ch("Podział obrazu na zakładki pulpitu", q => q.Wycinki = w);
        View.UstawCiecia(Array.Empty<int>());
        SetTool(ObrTool.Wskaz);
        View.Fit();
        Message($"Obraz podzielony na {w.Count} zakładki pulpitu: " + string.Join("; ", w.Select(x => $"{x.Nazwa} {x.X0}–{x.X1}")) + " – tory na granicach są na obu");
    }
}
