using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Pola odstępów SBL w zakładce Gra (SimRail): każde pole elementu „odstępy SBL” przypina się do izolacji gry (mapa: „pola”,
/// <see cref="ObrMapaGry.Pola"/>). Konwerter zob_do_suk.py zastępuje tor pod rzędem pól kreskami pól z tymi izolacjami i dokłada je
/// do odstępów szlaku (jak kompilacja z UT). Pole docelowe przypinania z mapy torów (<see cref="PoleMapy"/>) przechodzi samo na następne.
/// </summary>
public partial class MainWindow
{
    /// <summary>Pole odstępów SBL, do którego przypina mapa torów (numer od 0) – dla zaznaczonego elementu.</summary>
    public int PoleMapy { get; private set; }
    string poleMapyEl;
    /// <summary>Pola izolacji pól odstępów SBL w zakładce Gra (test).</summary>
    public readonly List<ComboBox> GraPolaBoxy = new();

    /// <summary>Zaznaczony jeden element „odstępy SBL” (null – inne zaznaczenie).</summary>
    public ObrElement WybraneOdstepy()
    {
        var o = Obraz;
        if (o == null || View.SelEl.Count != 1 || View.SelE.Count > 0) return null;
        var el = o.Elementy.FirstOrDefault(x => x.Id == View.SelEl.First());
        return el?.Typ == ObrSymbole.OdstepySbl ? el : null;
    }

    static int LiczbaPol(ObrObraz o, ObrElement el) => ObrSymbole.PolaSbl(o, el).Count;

    /// <summary>Opis pola: numer od stacji, rząd / kolumna, napis z obrazu (numer odstępu).</summary>
    string OpisPola(ObrElement el, int i)
    {
        var pola = ObrSymbole.PolaSbl(Obraz, el);
        var t = i < el.Opisy.Count ? el.Opisy[i].Tekst : "";
        return $"pole {i + 1}" + (i < pola.Count && pola[i].Kolumna ? " (kolumna)" : "") + (t.Length > 0 ? $" „{t}”" : "");
    }

    /// <summary>Pole docelowe mapy torów dla elementu: po zmianie zaznaczenia – pierwsze nieprzypięte.</summary>
    int PoleCel(ObrElement el)
    {
        int n = LiczbaPol(Obraz, el);
        if (poleMapyEl != el.Id)
        {
            var l = MapaGry?.Pola(Obraz.Id, el.Id) ?? new();
            poleMapyEl = el.Id;
            PoleMapy = Enumerable.Range(0, n).FirstOrDefault(i => i >= l.Count || l[i].Length == 0);
        }
        return n == 0 ? 0 : Math.Clamp(PoleMapy, 0, n - 1);
    }

    public void UstawPoleMapy(int i)
    {
        var el = WybraneOdstepy(); if (el == null) return;
        PoleCel(el);
        PoleMapy = Math.Clamp(i, 0, Math.Max(0, LiczbaPol(Obraz, el) - 1));
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
    }

    /// <summary>Przypięcie pola <paramref name="i"/> do izolacji gry (null / "" – usunięcie). Zapis od razu w mapie.</summary>
    public bool PrzypnijPole(ObrElement el, int i, string gra)
    {
        if (MapaGry == null || Obraz == null || el == null || i < 0 || i >= LiczbaPol(Obraz, el)) return false;
        MapaGry.UstawPole(Obraz.Id, el.Id, i, gra);
        try { ZapiszMape(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return false; }
        Message($"Odstępy SBL, {OpisPola(el, i)} → {(string.IsNullOrWhiteSpace(gra) ? "przypięcie usunięte" : gra.Trim())} (zapisane w {Path.GetFileName(MapaGry.Plik)})");
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
        return true;
    }

    /// <summary>Sekcja zakładki Gra: pola zaznaczonych odstępów SBL – izolacja gry każdego pola.</summary>
    void PolaSblGra(ObrElement el)
    {
        GraPolaBoxy.Clear();
        var o = Obraz; int n = LiczbaPol(o, el);
        GraPanel.Children.Add(Label($"Odstępy SBL – {n} pól (po kolei od stacji)"));
        GraPanel.Children.Add(Note("Każde pole = jeden odstęp szlaku w grze: wpisz albo wybierz izolację (obwód) gry, np. z mapy torów – kliknij tor szlaku w miejscu odstępu. " +
                                   "Pulpit SUK zastępuje tor pod rzędem pól kreskami pól i pokazuje w nich zajętość odstępów."));
        if (n == 0) { GraPanel.Children.Add(Note("Element bez pól – liczba pól we Właściwościach.")); return; }
        var l = MapaGry.Pola(o.Id, el.Id); int cel = PoleCel(el);
        var znane = MapaGry.Znane(ObrMapaGry.Odcinki);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            var g = i < l.Count ? l[i] : "";
            var row = new WrapPanel { Margin = new Thickness(0, 1, 0, 1) };
            row.Children.Add(new TextBlock { Text = OpisPola(el, i) + (MapaTorowUrl != null && i == cel ? "  ◀ mapa" : ""), Width = 130, VerticalAlignment = VerticalAlignment.Center,
                                             Foreground = g.Length == 0 ? BladFg : Brushes.Black, ToolTip = MapaTorowUrl != null ? "Klik – do tego pola przypina mapa torów" : null });
            if (MapaTorowUrl != null) ((TextBlock)row.Children[0]).MouseLeftButtonUp += (s, e) => UstawPoleMapy(k);
            var box = new ComboBox { IsEditable = true, Width = 190, Margin = new Thickness(0, 0, 4, 0), Text = g, ToolTip = "ID izolacji gry tego odstępu. Enter – Przypnij" };
            foreach (var z in znane) box.Items.Add(z);
            box.Text = g;
            box.PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; PrzypnijPole(el, k, box.Text); } };
            GraPolaBoxy.Add(box);
            row.Children.Add(box);
            row.Children.Add(Btn("Przypnij", (s, e) => PrzypnijPole(el, k, box.Text), "Zapisz w mapie: to pole = ta izolacja gry"));
            row.Children.Add(Btn("Usuń", (s, e) => PrzypnijPole(el, k, null), "Usuń przypięcie pola"));
            GraPanel.Children.Add(row);
        }
    }
}
