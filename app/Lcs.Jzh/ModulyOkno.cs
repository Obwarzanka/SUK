// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Lcs.Jzh;

/// <summary>Schemat połączenia modułów: ta sama siatka co pulpit, moduły jako pola, tory jako połączenia.</summary>
public sealed class ModulyPlotno : FrameworkElement
{
    public JzhProjekt P;
    public ModulyStan M;
    public Kostka Wybrana;
    public double S = 44;
    static readonly Typeface kroj = new("Segoe UI"), krojGruby = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static readonly Pen tor = Pioro("#9A9A92", 2), torUtw = Pioro("#0F6E56", 4), torZaj = Pioro("#C62828", 4), wybor = Pioro("#111111", 2.5);

    static SolidColorBrush B(string hex) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!; b.Freeze(); return b; }
    static Pen Pioro(string hex, double g) { var p = new Pen(B(hex), g) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }

    public static readonly Dictionary<FazaModulu, (Brush Tlo, Pen Obrys, Brush Tekst, string Opis)> Barwy = new()
    {
        [FazaModulu.Spoczynek] = (B("#FFFFFF"), Pioro("#888780", 1), B("#2C2C2A"), "spoczynek"),
        [FazaModulu.Sygnal] = (B("#B5D4F4"), Pioro("#185FA5", 1), B("#042C53"), "sygnał między modułami (wciśnięte przyciski)"),
        [FazaModulu.Nastawianie] = (B("#FAC775"), Pioro("#854F0B", 1), B("#412402"), "nastawianie"),
        [FazaModulu.Utwierdzony] = (B("#9FE1CB"), Pioro("#0F6E56", 1), B("#04342C"), "utwierdzony"),
        [FazaModulu.Ochrona] = (B("#CECBF6"), Pioro("#534AB7", 1), B("#26215C"), "ochrona boczna"),
        [FazaModulu.Przeszkoda] = (B("#F7C1C1"), Pioro("#A32D2D", 1), B("#501313"), "zajęty, usterka, STOP, obsługa lokalna"),
    };

    /// <summary>Obszar torów – bez wierszy i kolumn z samymi przyciskami rozkazu.</summary>
    Size Obszar
    {
        get
        {
            var t = P?.Kostki.Where(k => k.JestTorem).ToList();
            return t is not { Count: > 0 } ? new Size(0, 0) : new Size((t.Max(k => k.X) + 1) * S, (t.Max(k => k.Y) + 1) * S);
        }
    }

    protected override Size MeasureOverride(Size dostepne) => Obszar;

    protected override void OnRender(DrawingContext dc)
    {
        if (P == null) return;
        dc.DrawRectangle(Brushes.WhiteSmoke, null, new Rect(Obszar));
        foreach (var k in P.Kostki.Where(k => k.JestTorem)) Tor(dc, k);
        foreach (var k in P.Kostki.Where(ModulyStan.JestModulem)) Modul(dc, k);
    }

    void Tor(DrawingContext dc, Kostka k)
    {
        var o = M.Z.Odc(k);
        var pen = o?.Zajety == true ? torZaj : o?.Utwierdzony == true ? torUtw : tor;
        Point Pkt(Kier x) => new((k.X + 0.5 + x.Dx() * 0.5) * S, (k.Y + 0.5 + x.Dy() * 0.5) * S);
        var sr = new Point((k.X + 0.5) * S, (k.Y + 0.5) * S);
        if (k.Typ == TypKostki.Zwrotnica)
        {
            var z = M.Z.Zwrotnice[k];
            foreach (var n in new[] { k.Wsp, k.Plus, k.Minus })
                dc.DrawLine(n == k.Wsp || z.W(n == k.Plus ? Pol.Plus : Pol.Minus) ? pen : tor, sr, Pkt(n));
        }
        else foreach (var (a, b) in k.ParyK())
        {
            if (k.DwaOdcinki) { o = M.Z.Odc(k, a); pen = o?.Zajety == true ? torZaj : o?.Utwierdzony == true ? torUtw : tor; }
            bool naprzeciw = a == b.Przeciwny();
            if (naprzeciw) dc.DrawLine(pen, Pkt(a), Pkt(b));
            else { dc.DrawLine(pen, Pkt(a), sr); dc.DrawLine(pen, sr, Pkt(b)); }
        }
    }

    void Modul(DrawingContext dc, Kostka k)
    {
        var b = Barwy[M.Stan(k).Faza];
        var r = new Rect((k.X + 0.04) * S, (k.Y + 0.17) * S, S * 0.92, S * 0.66);
        dc.DrawRoundedRectangle(b.Tlo, k == Wybrana ? wybor : b.Obrys, r, 3, 3);
        var nazwa = k.Nazwa ?? "";
        if (k.Typ == TypKostki.Zwrotnica) nazwa += M.Z.Zwrotnice[k] is var z && z.Kontrola ? Zaleznosci.Zn(z.Pol) : "?";
        Tekst(dc, nazwa, krojGruby, S * 0.27, b.Tekst, r, S * 0.02);
        Tekst(dc, M.Symbol(k), kroj, S * 0.2, b.Tekst, r, nazwa == "" ? S * 0.2 : S * 0.36);
        // sygnał zezwalający: kropka w rogu (zielona – pociągowy, biała – manewrowy albo zastępczy)
        if (k.Typ == TypKostki.Sygnalizator && M.Z.Sygnalizatory[k].Sygnal is var s && s != Syg.Stoj)
            dc.DrawEllipse(s == Syg.Pociagowy ? Brushes.LimeGreen : Brushes.White, new Pen(Brushes.Black, 1), new Point(r.Right - S * 0.02, r.Top + S * 0.02), S * 0.1, S * 0.1);
    }

    static void Tekst(DrawingContext dc, string t, Typeface f, double wys, Brush b, Rect r, double dy)
    {
        if (t == "") return;
        var ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, f, wys, b, 1.0);
        if (ft.Width > r.Width - 2) ft.SetFontSize(wys * (r.Width - 2) / ft.Width);
        dc.DrawText(ft, new Point(r.X + (r.Width - ft.Width) / 2, r.Y + dy));
    }

    public void Skala(double s)
    {
        S = Math.Clamp(Math.Round(s), 20, 90);
        InvalidateMeasure();
        InvalidateVisual();
    }
}

/// <summary>Okno „Moduły”: działanie modułów JZH-111 na bieżącej stacji, razem z pulpitem. Niczego nie nastawia.</summary>
public sealed class ModulyOkno : Window
{
    public readonly ModulyPlotno Pl = new();
    readonly TextBlock przebiegi = new() { TextWrapping = TextWrapping.Wrap }, szczegoly = new() { TextWrapping = TextWrapping.Wrap }, komunikat = new() { TextWrapping = TextWrapping.Wrap };
    string podpis;

    public ModulyOkno()
    {
        Width = 1250; Height = 720;
        Background = Brushes.WhiteSmoke;

        var pasek = new WrapPanel { Margin = new Thickness(4) };
        void Btn(string t, Action a, string tip)
        {
            var b = new Button { Content = t, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = tip };
            b.Click += (s, e) => a();
            pasek.Children.Add(b);
        }
        Btn("−", () => Pl.Skala(Pl.S - 4), "Pomniejsz (Ctrl + kółko)");
        Btn("+", () => Pl.Skala(Pl.S + 4), "Powiększ (Ctrl + kółko)");
        foreach (var b in ModulyPlotno.Barwy.Values)
        {
            pasek.Children.Add(new Border { Width = 16, Height = 12, Background = b.Tlo, BorderBrush = b.Obrys.Brush, BorderThickness = new Thickness(1), Margin = new Thickness(12, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center });
            pasek.Children.Add(new TextBlock { Text = b.Opis, VerticalAlignment = VerticalAlignment.Center });
        }

        var bok = new StackPanel { Width = 310, Margin = new Thickness(10, 4, 10, 4) };
        void Dzial(string t, TextBlock tresc)
        {
            bok.Children.Add(new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 8, 0, 4) });
            bok.Children.Add(tresc);
        }
        Dzial("Ostatni komunikat", komunikat);
        Dzial("Wybrany moduł", szczegoly);
        Dzial("Przebiegi", przebiegi);

        var dp = new DockPanel { Background = Brushes.WhiteSmoke };
        DockPanel.SetDock(pasek, Dock.Top);
        var svBok = new ScrollViewer { Content = bok, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(svBok, Dock.Right);
        dp.Children.Add(pasek);
        dp.Children.Add(svBok);
        dp.Children.Add(new ScrollViewer { Content = Pl, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = dp;

        Pl.MouseLeftButtonDown += (s, e) =>
        {
            var p = e.GetPosition(Pl);
            var k = Pl.P.At((int)(p.X / Pl.S), (int)(p.Y / Pl.S));
            Wybierz(ModulyStan.JestModulem(k) ? k : null);
        };
        PreviewMouseWheel += (s, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            Pl.Skala(Pl.S + (e.Delta > 0 ? 3 : -3));
            e.Handled = true;
        };
    }

    public void Ustaw(JzhProjekt p, Zaleznosci z)
    {
        Pl.P = p;
        Pl.M = new ModulyStan(z);
        Pl.Wybrana = null;
        podpis = null;
        Title = $"Moduły JZH-111 – {p.Nazwa}";
        Pl.InvalidateMeasure();
        Odswiez(null, null);
    }

    public void Wybierz(Kostka k)
    {
        Pl.Wybrana = k;
        Pl.InvalidateVisual();
        Teksty();
    }

    /// <summary>Wołane z każdym krokiem pulpitu; rysuje od nowa tylko po zmianie stanu.</summary>
    public void Odswiez(Kostka a, Kostka b)
    {
        Pl.M.Adresy(a, b);
        var z = Pl.M.Z;
        var h = new System.Text.StringBuilder();
        foreach (var k in Pl.P.Kostki.Where(ModulyStan.JestModulem)) h.Append((int)Pl.M.Stan(k).Faza);
        foreach (var zw in z.Zwrotnice.Values) h.Append(zw.Kontrola ? zw.Pol == Pol.Plus ? '+' : '-' : '?');
        foreach (var s in z.Sygnalizatory.Values) h.Append((int)s.Sygnal);
        foreach (var o in z.Odcinki.Values) h.Append(o.Zajety ? 'z' : o.Utwierdzony ? 'u' : '.');
        var n = h.ToString();
        if (n != podpis) { podpis = n; Pl.InvalidateVisual(); }
        Teksty();
    }

    void Teksty()
    {
        var m = Pl.M;
        var k = Pl.Wybrana;
        if (k == null) szczegoly.Text = "Kliknij moduł na schemacie.";
        else
        {
            var l = new List<string> { $"{(k.Typ == TypKostki.Tor ? "skrzyżowanie" : k.Opis)} – {Pl.M.Symbol(k)}" };
            if (m.Polozenie(k) is { } pol) l.Add(pol);
            l.AddRange(m.Stan(k).Opis);
            if (!string.IsNullOrWhiteSpace(k.Odcinek)) l.Add($"odcinek {k.Odcinek}");
            l.AddRange(ModulyStan.Gniazda(k));
            szczegoly.Text = string.Join("\n", l);
        }
        przebiegi.Text = m.Z.Przebiegi.Count == 0 ? "brak" : string.Join("\n\n", m.Z.Przebiegi.Select(r => r.Opis + "\n" + string.Join("\n", ModulyStan.Etapy(r))));
        komunikat.Text = m.Z.Dziennik.Count == 0 ? "brak" : m.Z.Dziennik[^1].Tekst;
    }
}
