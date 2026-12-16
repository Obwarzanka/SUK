// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zakładka Obraz (uwagi właściciela 2026-12-08): miejsce napisu z nazwą stacji na pulpicie (pole x, y albo przeciągnięcie na płótnie)
/// i automatyczne rozszerzanie obrazu, gdy rysunek wychodzi poza jego prawą albo dolną krawędź.
/// </summary>
public partial class MainWindow
{
    /// <summary>Margines [j.] między rysunkiem a krawędzią obrazu przy automatycznym rozszerzaniu.</summary>
    const int AutoMargines = 48;
    public TextBox NapisBox;
    public CheckBox AutoRozmiarBox;

    void InitNapisStacji()
    {
        View.NapisStacjiPrzesuniety += (x, y) =>
        {
            Ch("Przesunięcie napisu stacji", o => o.NapisStacji = new[] { x, y });
            Message($"Napis stacji: środek {x}, {y} j. (Ctrl+Z cofa)");
        };
    }

    void BudujNapisStacjiPanel()
    {
        var o = Obraz;
        ImgPanel.Children.Add(Label("Napis nazwy stacji – środek x, y [j.]"));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
        NapisBox = new TextBox { Width = 90, Margin = new Thickness(0, 0, 6, 0), Text = o.NapisStacji is { Length: 2 } p ? $"{p[0]}, {p[1]}" : "",
            ToolTip = $"Puste – na środku obrazu, y = {ObrObraz.NapisStacjiY}. Wiersz „Dyżurny ruchu” jest 30 j. wyżej." };
        NapisBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) CommitNapis(); };
        NapisBox.LostFocus += (s, e) => CommitNapis();
        row.Children.Add(NapisBox);
        row.Children.Add(Btn("Domyślnie", (s, e) => { if (Obraz?.NapisStacji != null) Ch("Napis stacji – domyślne miejsce", q => q.NapisStacji = null); }, "Napis na środku u góry obrazu"));
        ImgPanel.Children.Add(row);
        ImgPanel.Children.Add(Note("Albo przeciągnij napis na płótnie (narzędzie Wskaż) – ramka przerywana pokazuje, gdzie pulpit go narysuje."));

        AutoRozmiarBox = new CheckBox { Content = "Rozszerzaj obraz automatycznie", IsChecked = o.AutoRozmiar, Margin = new Thickness(0, 2, 0, 2),
            ToolTip = $"Gdy rysunek wyjdzie poza prawą albo dolną krawędź, obraz rośnie (z zapasem {AutoMargines} j.)" };
        AutoRozmiarBox.Click += (s, e) =>
        {
            bool on = AutoRozmiarBox.IsChecked == true;
            Ch(on ? "Automatyczne rozszerzanie obrazu" : "Bez automatycznego rozszerzania", q => q.AutoRozmiar = on);
            if (on) Message($"Obraz rośnie sam, gdy rysunek wychodzi poza krawędź – teraz {Obraz.Szer} × {Obraz.Wys} j.");
        };
        var dop = Btn("Dopasuj teraz", (s, e) => DopasujObraz(), "Jednorazowo: obraz obejmuje cały rysunek z zapasem (może też zmniejszyć)");
        var r2 = new StackPanel { Orientation = Orientation.Horizontal };
        r2.Children.Add(AutoRozmiarBox); r2.Children.Add(new Border { Width = 8 }); r2.Children.Add(dop);
        ImgPanel.Children.Add(r2);
    }

    void CommitNapis()
    {
        if (refreshing || Obraz == null || NapisBox == null) return;
        var t = NapisBox.Text.Trim();
        if (t.Length == 0) { if (Obraz.NapisStacji != null) Ch("Napis stacji – domyślne miejsce", q => q.NapisStacji = null); return; }
        var l = Liczby(t);
        if (l == null || l.Count != 2 || l[0] < 0 || l[1] < 0)
        {
            Message("Napis stacji: dwie liczby x, y [j.] (puste – na środku u góry)");
            NapisBox.Text = Obraz.NapisStacji is { Length: 2 } p ? $"{p[0]}, {p[1]}" : "";
            return;
        }
        var n = new[] { l[0], l[1] };
        if (!n.SequenceEqual(Obraz.NapisStacji ?? Array.Empty<int>())) Ch("Napis stacji", q => q.NapisStacji = n);
    }

    /// <summary>Prawa i dolna granica rysunku [j.] (węzły, załamania, elementy wolne, perony, ramki blokady, napis stacji); null – pusty.</summary>
    static (int X, int Y)? GraniceRysunku(ObrObraz o)
    {
        int mx = int.MinValue, my = int.MinValue;
        void P(int x, int y) { mx = Math.Max(mx, x); my = Math.Max(my, y); }
        foreach (var w in o.Wezly) if (w.P is { Length: 2 }) P(w.P[0], w.P[1]);
        foreach (var e in o.Odcinki) foreach (var p in e.Pkt) if (p is { Length: >= 2 }) P(p[0], p[1]);
        foreach (var e in o.Elementy.Where(e => e.P is { Length: 2 }))
        {
            P(e.P[0], e.P[1]);
            if (e.Rozm is { Length: 2 } && e.Typ == ObrSymbole.Peron) P(e.P[0] + e.Rozm[0], e.P[1] + e.Rozm[1]);
            foreach (var d in e.Opisy.Where(d => d.D is { Length: 2 })) P(e.P[0] + d.D[0], e.P[1] + d.D[1]);
        }
        foreach (var r in o.RamkiBs ?? new()) if (r.P is { Length: 2 }) P(r.P[0] + 80, r.P[1] + 20);
        if (o.NapisStacji is { Length: 2 } ns) P(ns[0] + Math.Max(80, (o.Nazwa?.Length ?? 0) * 6), ns[1] + 12);
        return mx == int.MinValue ? null : (mx, my);
    }

    static int ZaokrGore(int v, int g) => (int)Math.Ceiling((double)v / g) * g;

    /// <summary>Obraz rośnie (nigdy nie maleje), żeby objąć rysunek z zapasem – wołane w każdej zmianie obrazu przy włączonej opcji.</summary>
    void RozszerzObraz(ObrObraz o)
    {
        if (GraniceRysunku(o) is not var (mx, my)) return;
        int g = Math.Max(1, Doc.P.Siatka);
        int w = Math.Min(20000, ZaokrGore(mx + AutoMargines, g)), h = Math.Min(20000, ZaokrGore(my + AutoMargines, g));
        if (w > o.Szer) o.Szer = w;
        if (h > o.Wys) o.Wys = h;
    }

    /// <summary>„Dopasuj teraz”: wymiary obrazu = rysunek z zapasem (co najmniej 200 j.), także zmniejszenie.</summary>
    public void DopasujObraz()
    {
        if (Obraz == null) return;
        if (GraniceRysunku(Obraz) is not var (mx, my)) { Message("Obraz jest pusty – nie ma czego dopasować"); return; }
        int g = Math.Max(1, Doc.P.Siatka);
        int w = Math.Clamp(ZaokrGore(mx + AutoMargines, g), 200, 20000), h = Math.Clamp(ZaokrGore(my + AutoMargines, g), 200, 20000);
        // wycinki (zakładki pulpitu) zostają w obrębie obrazu
        if (Obraz.Wycinki?.Count > 0) w = Math.Max(w, Obraz.Wycinki.Max(x => x.X1));
        if (w == Obraz.Szer && h == Obraz.Wys) { Message($"Obraz już pasuje do rysunku: {w} × {h} j."); return; }
        Ch("Dopasowanie obrazu do rysunku", q => { q.Szer = w; q.Wys = h; });
        Message($"Obraz dopasowany do rysunku: {w} × {h} j. (Ctrl+Z cofa)");
    }
}
