// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Lcs.Manipulator;

/// <summary>Płyta czołowa manipulatora MR (rozmieszczenie wg zestawienia typów na karcie MONAT, str. 2) i obsługa myszą. Rysunek płaski.</summary>
public sealed class SkrzynkaView : FrameworkElement
{
    public const double Szer = 320, Wys = 330;
    const double R = 24, RPlomby = 9;
    static readonly double[] YPrzyciskow = { 124, 196, 268 };   // Az, Z, O
    static readonly Point PrzelacznikGsWs = new(160, 204);

    static Brush B(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
    static readonly Brush Plyta = B("#B8B8AC"), Napis = B("#1E1E1C"), Czarny = B("#262626"), Galka = B("#5A5A58"), Ciemna = B("#3A3A38"),
        Czerwony = B("#B02A2A"), Zielony = B("#4E9A35"), Plomba = B("#D9A441"), Metal = B("#8C8C88"),
        SwCzerwona = B("#FF4A3D"), SwZielona = B("#5BE36A"), SwZolta = B("#FFD23C");
    static Pen P(string hex, double g) { var p = new Pen(B(hex), g); p.Freeze(); return p; }
    static readonly Pen Kreska = P("#55554F", 1), Pierscien = P("#E2E2DC", 4), Oprawa = P("#1A1A1A", 4), Podswietlenie = P("#2F6FB5", 2);
    static readonly Typeface Kroj = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public readonly Skrzynka S;
    public bool Miga;
    /// <summary>Zmiana trwała (plomby) – do zapisu ustawień.</summary>
    public event Action Zmieniono;

    (string Co, int Nr) _wcisniety = ("", 0), _pod = ("", 0);

    public SkrzynkaView(Skrzynka s)
    {
        S = s; Width = Szer; Height = Wys;
        ToolTipService.SetInitialShowDelay(this, 600);
    }

    static double X(int g) => g == 0 ? 70 : 250;
    static Point PlombaAz(int g) => new(g == 0 ? 32 : 288, YPrzyciskow[0]);
    static Point PlombaS => new(PrzelacznikGsWs.X, PrzelacznikGsWs.Y - 38);

    /// <summary>Element pod punktem: „z”, „o”, „az”, „plAz” (numer grupy), „gsws” (−1 / +1 – połowa przełącznika), „plGs”.</summary>
    public (string Co, int Nr) Trafienie(Point p)
    {
        bool W(Point c, double r) => (p - c).Length <= r;
        for (int g = 0; g < S.G.Length; g++)
        {
            if (S.K.Kontrola)
            {
                if (S.PlombaAz(g) && W(PlombaAz(g), RPlomby + 3)) return ("plAz", g);
                if (W(new(X(g), YPrzyciskow[0]), R)) return ("az", g);
            }
            if (W(new(X(g), YPrzyciskow[1]), R)) return ("z", g);
            if (W(new(X(g), YPrzyciskow[2]), R)) return ("o", g);
        }
        if (S.K.Sygnalizatory > 0)
        {
            if (S.PlombaGsWs && W(PlombaS, RPlomby + 3)) return ("plGs", 0);
            if (W(PrzelacznikGsWs, R)) return ("gsws", p.X < PrzelacznikGsWs.X ? -1 : 1);
        }
        return ("", 0);
    }

    public void Nacisnij(Point p)
    {
        var t = _wcisniety = Trafienie(p);
        switch (t.Co)
        {
            case "z": S.Zamknij(t.Nr); break;
            case "o": S.Otworz(t.Nr); break;
            case "az": S.WcisnijAz(t.Nr); break;
            case "gsws": S.PrzelaczGsWs(t.Nr); break;
            case "plAz": S.ZerwijAz(t.Nr); Zmieniono?.Invoke(); break;
            case "plGs": S.ZerwijGsWs(); Zmieniono?.Invoke(); break;
        }
        InvalidateVisual();
    }
    public void Pusc() { _wcisniety = ("", 0); S.PuscAz(); InvalidateVisual(); }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { CaptureMouse(); Nacisnij(e.GetPosition(this)); e.Handled = true; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); Pusc(); e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) { Pusc(); base.OnLostMouseCapture(e); }
    protected override void OnMouseLeave(MouseEventArgs e) { _pod = ("", 0); InvalidateVisual(); base.OnMouseLeave(e); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var t = Trafienie(e.GetPosition(this));
        if (t != _pod)
        {
            _pod = t; Cursor = t.Co.Length > 0 ? Cursors.Hand : Cursors.Arrow;
            ToolTip = t.Co switch
            {
                "z" => "Z – zamykanie rogatek", "o" => "O – otwieranie rogatek",
                "az" => "Az – awaryjne opuszczenie drągów (niestabilny, plombowany)",
                "gsws" => "GS – awaryjne wyłączenie świateł, WS – włączenie (stabilny, plombowany)",
                "plAz" => "Plomba Az – kliknij, aby zerwać", "plGs" => "Plomba GS / WS – kliknij, aby zerwać", _ => null,
            };
            InvalidateVisual();
        }
        base.OnMouseMove(e);
    }

    // ------------------------------------------------------------------ rysunek

    void Tekst(DrawingContext dc, string t, double x, double y, double wys = 12)
    {
        var f = new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Kroj, wys, Napis, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(f, new Point(x - f.Width / 2, y - f.Height / 2));
    }
    void Lampka(DrawingContext dc, string t, double x, double y, bool swieci, Brush barwa, bool podpisPod = false)
    {
        dc.DrawEllipse(swieci ? barwa : Ciemna, Oprawa, new Point(x, y), 9, 9);
        Tekst(dc, t, x, podpisPod ? y + 18 : y - 20, 11);
    }
    void Przycisk(DrawingContext dc, Point c, Brush b, (string, int) id)
    {
        double r = _wcisniety == id ? R - 3 : R;
        dc.DrawEllipse(b, Pierscien, c, r, r);
        if (_pod == id) dc.DrawEllipse(null, Podswietlenie, c, R + 3, R + 3);
    }
    static void Pokretlo(DrawingContext dc, Point c, double kat, bool podswietl)
    {
        dc.DrawEllipse(Czarny, Pierscien, c, R, R);
        dc.PushTransform(new RotateTransform(kat, c.X, c.Y));
        dc.DrawRectangle(Galka, null, new Rect(c.X - 6, c.Y - 22, 12, 44));
        dc.DrawRectangle(Brushes.White, null, new Rect(c.X - 1, c.Y - 20, 2, 12));
        dc.Pop();
        if (podswietl) dc.DrawEllipse(null, Podswietlenie, c, R + 3, R + 3);
    }
    static void RysujPlombe(DrawingContext dc, Point c, bool pod)
    {
        dc.DrawEllipse(Plomba, Kreska, c, RPlomby, RPlomby);
        dc.DrawLine(Kreska, new(c.X - 4, c.Y), new(c.X + 4, c.Y));
        if (pod) dc.DrawEllipse(null, Podswietlenie, c, RPlomby + 3, RPlomby + 3);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Plyta, Kreska, new Rect(0.5, 0.5, Szer - 1, Wys - 1));
        Tekst(dc, S.K.Typ, 36, 12, 10);
        int n = S.G.Length;
        if (S.K.Kontrola)
        {
            if (n == 1)
            {
                Lampka(dc, "Az", 50, 50, S.LampaAz(0), SwCzerwona); Lampka(dc, "O", 100, 50, S.LampaO(0), SwZielona);
                Lampka(dc, "Z", 150, 50, S.LampaZ(0), SwCzerwona); Lampka(dc, "KS", 200, 50, S.LampaKS(Miga), SwZolta);
            }
            else
            {
                const double x = 34, d = 42;
                Lampka(dc, "AzI", x, 50, S.LampaAz(0), SwCzerwona); Lampka(dc, "OI", x + d, 50, S.LampaO(0), SwZielona); Lampka(dc, "ZI", x + 2 * d, 50, S.LampaZ(0), SwCzerwona);
                Lampka(dc, "KS", x + 3 * d, 50, S.LampaKS(Miga), SwZolta);
                Lampka(dc, "OII", x + 4 * d, 50, S.LampaO(1), SwZielona); Lampka(dc, "ZII", x + 5 * d, 50, S.LampaZ(1), SwCzerwona); Lampka(dc, "AzII", x + 6 * d, 50, S.LampaAz(1), SwCzerwona);
            }
        }
        for (int g = 0; g < n; g++)
        {
            string r = n == 1 ? "" : g == 0 ? "I" : "II";
            double x = X(g), xt = x + (g == 0 ? 40 : -40);
            if (S.K.Kontrola)
            {
                Pokretlo(dc, new Point(x, YPrzyciskow[0]), (g == 0 ? 90 : -90) + (S.AzWcisniety(g) ? 45 : 0), _pod == ("az", g));
                if (S.PlombaAz(g)) RysujPlombe(dc, PlombaAz(g), _pod == ("plAz", g));
                Tekst(dc, "Az" + r, xt, YPrzyciskow[0], 13);
            }
            Przycisk(dc, new(x, YPrzyciskow[1]), Czerwony, ("z", g)); Tekst(dc, "Z" + r, xt, YPrzyciskow[1], 14);
            Przycisk(dc, new(x, YPrzyciskow[2]), Zielony, ("o", g)); Tekst(dc, "O" + r, xt, YPrzyciskow[2], 14);
            if (n > 1) Tekst(dc, r + " GR", x, 308, 11);
        }
        if (S.K.Sygnalizatory > 0)
        {
            for (int i = 0; i < S.K.Sygnalizatory; i++)
                Lampka(dc, "S" + (i + 1), i % 2 == 0 ? 140 : 180, i < 2 ? 86 : 122, S.LampaS(i, Miga), SwCzerwona, true);
            Tekst(dc, "GS", 128, PlombaS.Y + 2, 12); Tekst(dc, "WS", 192, PlombaS.Y + 2, 12);
            Pokretlo(dc, PrzelacznikGsWs, 45 * (int)S.GsWs, _pod.Co == "gsws");
            if (S.PlombaGsWs) RysujPlombe(dc, PlombaS, _pod.Co == "plGs");
        }
        // zamek obudowy – tylko rysunek
        dc.DrawEllipse(Metal, Kreska, new Point(160, 286), 13, 9);
        dc.DrawRectangle(Czarny, null, new Rect(153, 285, 14, 2));
    }
}

/// <summary>Widok na przejazd pod skrzynką: drąg każdej pary rogatek i światła drogowe.</summary>
public sealed class RogatkaView : FrameworkElement
{
    readonly Skrzynka _s;
    public bool Miga;
    static Brush B(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
    static readonly Brush Slup = B("#7C838C"), Cz = B("#D8403A"), Bi = B("#EDEDED"), Zgaszone = B("#11151A");
    static readonly Pen Jezdnia = new(B("#5C6470"), 3), PCz = new(Cz, 6), PBi = new(Bi, 6);
    public RogatkaView(Skrzynka s) { _s = s; Height = 92; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth / _s.G.Length;
        for (int g = 0; g < _s.G.Length; g++)
        {
            double x = g * w + 40, y = 70, dl = Math.Min(w - 66, 170);
            dc.DrawLine(Jezdnia, new(g * w + 6, 88), new((g + 1) * w - 6, 88));
            dc.DrawRectangle(Slup, null, new Rect(x - 7, y - 4, 14, 18));
            if (_s.Drag(g) is double d)
            {
                double skala = Math.Min(1, 62 / dl);               // drąg w górze mieści się w widoku (skrót)
                double a = (1 - d) * 85 * Math.PI / 180, l = dl * (skala + (1 - skala) * d);
                var k = new Vector(Math.Cos(a), -Math.Sin(a)) * l;
                for (int i = 0; i < 6; i++)
                    dc.DrawLine(i % 2 == 0 ? PCz : PBi, new Point(x, y) + k * (i / 6.0), new Point(x, y) + k * ((i + 1) / 6.0));
            }
            if (_s.K.Sygnalizatory > 0)
            {
                dc.DrawEllipse(_s.Swiatla && Miga ? Cz : Zgaszone, null, new Point(x - 29, 40), 6, 6);
                dc.DrawEllipse(_s.Swiatla && !Miga ? Cz : Zgaszone, null, new Point(x - 14, 40), 6, 6);
            }
        }
    }
}
