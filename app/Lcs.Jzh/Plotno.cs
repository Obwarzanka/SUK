// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lcs.Jzh;

/// <summary>Płótno pulpitu kostkowego (edytor i pulpit).</summary>
public sealed class Plotno : FrameworkElement
{
    public JzhProjekt P;
    public Zaleznosci Z;
    public readonly StanWidoku V = new();
    public double S = 34;
    /// <summary>Edytor: podgląd kostki pod kursorem.</summary>
    public Kostka Podglad;

    /// <summary>Margines ramy z numeracją kolumn i wierszy.</summary>
    public double M => Rysownik.Margines(S);

    protected override Size MeasureOverride(Size dostepne) => P == null ? new Size(0, 0) : new Size(P.Kolumny * S + 2 * M, P.Wiersze * S + 2 * M);

    protected override void OnRender(DrawingContext dc)
    {
        if (P == null) return;
        Rysownik.RysujRame(dc, P, S);
        dc.PushTransform(new TranslateTransform(M, M));
        Rysownik.Rysuj(dc, P, Z, V, S);
        if (Podglad != null)
        {
            dc.PushOpacity(0.6);
            Rysownik.RysujKostke(dc, Podglad, null, V, S);
            dc.Pop();
            dc.DrawRectangle(null, new Pen(Rysownik.Zaznaczenie, 1.5) { DashStyle = DashStyles.Dash }, new Rect(Podglad.X * S + 1, Podglad.Y * S + 1, S - 2, S - 2));
        }
        dc.Pop();
    }

    public (int X, int Y) Komorka(Point p) => ((int)Math.Floor((p.X - M) / S), (int)Math.Floor((p.Y - M) / S));

    public void Skala(double s)
    {
        S = Math.Clamp(Math.Round(s), 18, 120);
        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>Zapis widoku do PNG (sam pulpit, bez okna).</summary>
    public void ZapiszPng(string sciezka)
    {
        int w = (int)(P.Kolumny * S + 2 * M), h = (int)(P.Wiersze * S + 2 * M);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            Rysownik.RysujRame(dc, P, S);
            dc.PushTransform(new TranslateTransform(M, M));
            Rysownik.Rysuj(dc, P, Z, V, S);
            dc.Pop();
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        Png(bmp, sciezka);
    }

    public static void Png(BitmapSource bmp, string sciezka)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(sciezka))!);
        using var f = File.Create(sciezka);
        enc.Save(f);
    }

    /// <summary>Zrzut całego okna (z paskami i dziennikiem).</summary>
    public static void ZrzutOkna(Window w, string sciezka)
    {
        var el = (FrameworkElement)w.Content;
        el.UpdateLayout();
        int sw = Math.Max(1, (int)el.ActualWidth), sh = Math.Max(1, (int)el.ActualHeight);
        var bmp = new RenderTargetBitmap(sw, sh, 96, 96, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(SystemColors.WindowBrush, null, new Rect(0, 0, sw, sh));
            dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, sw, sh));
        }
        bmp.Render(dv);
        Png(bmp, sciezka);
    }
}
