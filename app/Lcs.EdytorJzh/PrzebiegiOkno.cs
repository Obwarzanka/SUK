// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Lcs.Jzh;

namespace Lcs.EdytorJzh;

/// <summary>Wiersz tablicy przebiegów – jeden wariant drogi.</summary>
public sealed class WierszPrzebiegu
{
    public WariantPrzebiegu W { get; init; }
    public string Od => W.Pocz.Nazwa;
    public string Do => W.Koniec.Nazwa;
    public string Wariant => W.Ile > 1 ? $"{W.Nr} z {W.Ile}" : "jedyny";
    public bool Wybieralny => W.Ile > 1;
    public bool Zasadniczy => W.Zasadniczy;
    public string Zwrotnice => W.Polozenia.Count == 0 ? "—" : string.Join(" ", W.Polozenia);
    public string Przez => string.Join(", ", W.Przez);
    public string Odcinki => string.Join(", ", W.Droga.Select(k => k.K.OdcinekPunktu(k.Wej)).Where(o => !string.IsNullOrWhiteSpace(o)).Distinct());
    public string Podstawa => W.Ile < 2 || !W.Zasadniczy ? "" : W.ZWpisu ? "zaznaczony" : "domyślny";
    /// <summary>Co drugi przebieg na szarym tle – warianty jednego przebiegu widać razem.</summary>
    public Brush Tlo { get; init; }
}

/// <summary>
/// Tablica przebiegów pociągowych: wszystkie drogi wynikające z układu torów i zaznaczanie wariantu zasadniczego. Wybiera projektant;
/// bez zaznaczenia obowiązują ustawienia zwrotnic. Wybrany wiersz podświetla drogę na pulpicie w edytorze.
/// </summary>
public sealed class PrzebiegiOkno : Window
{
    readonly EdytorOkno ed;
    readonly DataGrid tabela = new()
    {
        AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HorizontalGridLinesBrush = Brushes.Gainsboro, SelectionMode = DataGridSelectionMode.Single,
    };
    readonly CheckBox tylkoWarianty = new() { Content = "tylko przebiegi z kilkoma wariantami", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    readonly CheckBox zlozone = new() { Content = "także złożone (przez pośrednie semafory)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    readonly TextBox filtr = new() { Width = 90, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Nazwa początku albo końca przebiegu" };
    readonly TextBlock info = new() { Margin = new Thickness(10, 4, 10, 8), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray };
    readonly DispatcherTimer opoznienie = new() { Interval = TimeSpan.FromMilliseconds(400) };
    List<WariantPrzebiegu> wszystkie = new();
    bool przebudowa;

    public List<WierszPrzebiegu> Wiersze { get; private set; } = new();

    public PrzebiegiOkno(EdytorOkno edytor)
    {
        ed = edytor;
        Title = "Tablica przebiegów pociągowych";
        Width = 900; Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var pasek = new WrapPanel { Margin = new Thickness(10, 8, 10, 6) };
        pasek.Children.Add(new TextBlock { Text = "Początek / koniec: ", VerticalAlignment = VerticalAlignment.Center });
        pasek.Children.Add(filtr);
        pasek.Children.Add(tylkoWarianty);
        pasek.Children.Add(zlozone);

        void Kol(string n, string pole, double szer) => tabela.Columns.Add(new DataGridTextColumn
        {
            Header = n, Binding = new Binding(pole) { Mode = BindingMode.OneWay }, Width = szer > 0 ? new DataGridLength(szer) : new DataGridLength(1, DataGridLengthUnitType.Star),
        });
        Kol("Od", nameof(WierszPrzebiegu.Od), 70);
        Kol("Do", nameof(WierszPrzebiegu.Do), 70);
        Kol("Wariant", nameof(WierszPrzebiegu.Wariant), 65);
        var pt = new FrameworkElementFactory(typeof(CheckBox));
        pt.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(nameof(WierszPrzebiegu.Zasadniczy)) { Mode = BindingMode.OneWay });
        pt.SetBinding(IsEnabledProperty, new Binding(nameof(WierszPrzebiegu.Wybieralny)) { Mode = BindingMode.OneWay });
        pt.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        pt.SetValue(ToolTipProperty, "Wariant zasadniczy przebiegu; odznaczenie – wg ustawień zwrotnic");
        pt.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
        {
            if (s is CheckBox { DataContext: WierszPrzebiegu w } c) Zaznacz(w, c.IsChecked == true);
        }));
        tabela.Columns.Add(new DataGridTemplateColumn { Header = "Zasadniczy", Width = 75, CellTemplate = new DataTemplate { VisualTree = pt }, SortMemberPath = nameof(WierszPrzebiegu.Zasadniczy) });
        Kol("Podstawa", nameof(WierszPrzebiegu.Podstawa), 80);
        Kol("Zwrotnice", nameof(WierszPrzebiegu.Zwrotnice), 0);
        Kol("Przez", nameof(WierszPrzebiegu.Przez), 80);
        Kol("Odcinki", nameof(WierszPrzebiegu.Odcinki), 0);
        tabela.RowStyle = new Style(typeof(DataGridRow)) { Setters = { new Setter(BackgroundProperty, new Binding(nameof(WierszPrzebiegu.Tlo))) } };

        var dp = new DockPanel();
        DockPanel.SetDock(pasek, Dock.Top);
        DockPanel.SetDock(info, Dock.Bottom);
        dp.Children.Add(pasek);
        dp.Children.Add(info);
        dp.Children.Add(tabela);
        Content = dp;

        tabela.SelectionChanged += (s, e) => { if (!przebudowa) ed.PokazDroge((tabela.SelectedItem as WierszPrzebiegu)?.W.Droga); };
        tylkoWarianty.Click += (s, e) => Pokaz();
        zlozone.Click += (s, e) => Odswiez();
        filtr.TextChanged += (s, e) => Pokaz();
        opoznienie.Tick += (s, e) => Odswiez();
        ed.ProjektZmieniony += Zmieniony;
        Closed += (s, e) => { opoznienie.Stop(); ed.ProjektZmieniony -= Zmieniony; ed.PokazDroge(null); };
        Odswiez();
    }

    // po zmianie na pulpicie tablica liczy się od nowa dopiero po chwili spokoju (malowanie torów)
    void Zmieniony() { opoznienie.Stop(); opoznienie.Start(); }

    /// <summary>Wyznacza tablicę od nowa z bieżącego zobrazowania.</summary>
    public void Odswiez()
    {
        opoznienie.Stop();
        wszystkie = new Zaleznosci(ed.P).PrzebiegiPociagowe(zlozone.IsChecked == true);
        Pokaz();
    }

    void Pokaz()
    {
        var f = filtr.Text.Trim();
        var wyb = (tabela.SelectedItem as WierszPrzebiegu)?.W;
        var grupy = wszystkie.GroupBy(w => (w.Pocz, w.Koniec)).ToList();
        Wiersze = grupy
            .Where(g => tylkoWarianty.IsChecked != true || g.Count() > 1)
            .Where(g => f.Length == 0 || new[] { g.Key.Pocz.Nazwa, g.Key.Koniec.Nazwa }.Any(n => n.Contains(f, StringComparison.OrdinalIgnoreCase)))
            .SelectMany((g, i) => g.Select(w => new WierszPrzebiegu { W = w, Tlo = i % 2 == 0 ? Brushes.White : Brushes.WhiteSmoke })).ToList();
        przebudowa = true;
        tabela.ItemsSource = Wiersze;
        tabela.SelectedItem = wyb == null ? null : Wiersze.FirstOrDefault(x => x.Od == wyb.Pocz.Nazwa && x.Do == wyb.Koniec.Nazwa && x.W.Polozenia.SequenceEqual(wyb.Polozenia));
        przebudowa = false;
        ed.PokazDroge((tabela.SelectedItem as WierszPrzebiegu)?.W.Droga);
        info.Text = $"Przebiegów pociągowych: {grupy.Count}, z kilkoma wariantami: {grupy.Count(g => g.Count() > 1)}, zaznaczonych: {grupy.Count(g => g.Any(w => w.ZWpisu))}. " +
            "Zaznacz „Zasadniczy” przy drodze, którą urządzenia mają wybierać same. Odznaczenie – wybór wg ustawień zwrotnic (domyślny). " +
            "Przebieg złożony bez własnego zaznaczenia bierze warianty swoich odcinków. Inny wariant na pulpicie – zwrotnicą zamkniętą rozkazem STOP. Ctrl+Z w edytorze cofa zaznaczenie.";
    }

    public void Wybierz(WierszPrzebiegu w) { tabela.SelectedItem = w; tabela.ScrollIntoView(w); }

    /// <summary>Zaznacza wariant jako zasadniczy (pozostałe warianty tego przebiegu się odznaczają) albo kasuje zaznaczenie.</summary>
    public void Zaznacz(WierszPrzebiegu w, bool zasadniczy)
    {
        if (zasadniczy || ed.P.WariantDla(w.Od, w.Do) != null) ed.UstawWariant(w.Od, w.Do, zasadniczy ? w.W.Polozenia : null);
        tabela.SelectedItem = w;
        Odswiez();
    }
}
