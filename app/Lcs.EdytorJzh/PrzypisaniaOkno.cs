// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Lcs.Jzh;
using Microsoft.Win32;

namespace Lcs.EdytorJzh;

/// <summary>Wiersz tabeli przypisań.</summary>
public sealed class WierszOkna : INotifyPropertyChanged
{
    public readonly WierszGry W;
    readonly Action<WierszGry, string> ustaw;
    bool wybrany;
    public WierszOkna(WierszGry w, Action<WierszGry, string> ustaw) { W = w; this.ustaw = ustaw; }

    public bool Wybrany { get => wybrany; set { wybrany = value && MaPropozycje; PropertyChanged?.Invoke(this, new(nameof(Wybrany))); } }
    public bool MaPropozycje => W.Propozycja != null;
    public string Rodzaj => W.Rodzaj switch { RodzajGry.Zwrotnica => "zwrotnica", RodzajGry.Sygnalizator => "sygnalizator", RodzajGry.KoniecSzlaku => "szlak", _ => "odcinek" };
    public string Obiekt => W.Odcinek ?? W.K.Nazwa;
    public string Propozycja => W.Propozycja;
    public string Uwaga => W.Uwaga;
    /// <summary>Na czym opiera się dopasowanie (propozycja albo obecne przypisanie).</summary>
    public string Podstawa => W.Obecny == null && W.Propozycja == null ? "" : W.Pewnosc switch
    {
        Pewnosc.Tory => "tory zgodne", Pewnosc.Czesciowe => "tory częściowo", Pewnosc.Sprzeczne => "SPRZECZNE", _ => W.Rodzaj is RodzajGry.Zwrotnica or RodzajGry.Obwod ? "tylko numer" : "nazwa"
    };
    /// <summary>Propozycja do przyjęcia bez oglądania: miejsce jeszcze puste, a układ torów jej nie podważa.</summary>
    public bool Pewny => MaPropozycje && W.Obecny == null && (W.Pewnosc == Pewnosc.Tory || W.Rodzaj is RodzajGry.Sygnalizator or RodzajGry.KoniecSzlaku);
    /// <summary>Lista do wyboru: propozycja i nieprzypisane obiekty gry tego rodzaju.</summary>
    public IEnumerable<string> Wybor => (W.Propozycja == null ? Array.Empty<string>() : new[] { W.Propozycja }).Concat(W.Wolne ?? new()).Distinct();
    public string Gra
    {
        get => W.Obecny ?? "";
        set { if ((value ?? "").Trim() != (W.Obecny ?? "")) ustaw(W, value); }
    }
    public event PropertyChangedEventHandler PropertyChanged;
}

/// <summary>
/// Przypisania obiektów pulpitu do obiektów gry SimRail. Lista nazw: ze zrzutu logiki moda (zrzut_*.json – razem z układem torów gry),
/// z pliku *.stacje_gry.json albo na żywo z moda SimRailMost. Program podpowiada po numerach, a z układem torów gry też po sąsiedztwie
/// zwrotnic i obwodach na drodze między nimi – przypisuje dopiero projektant („Przyjmij zaznaczone” albo wpis w kolumnie „Obiekt gry”).
/// </summary>
public sealed class PrzypisaniaOkno : Window
{
    readonly EdytorOkno edytor;
    readonly DataGrid tabela = new()
    {
        AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HorizontalGridLinesBrush = Brushes.Gainsboro, SelectionMode = DataGridSelectionMode.Single,
    };
    readonly ComboBox posterunek = new() { Width = 200, Margin = new Thickness(4, 0, 8, 0) }, filtr = new() { Width = 140, Margin = new Thickness(4, 0, 8, 0) };
    readonly TextBlock zrodlo = new() { Margin = new Thickness(8, 4, 8, 4), Text = "Wczytaj listę nazw z gry: z pliku albo z uruchomionej gry." }, licznik = new() { Margin = new Thickness(8, 2, 8, 6), TextWrapping = TextWrapping.Wrap };
    readonly Button zGry;
    readonly DispatcherTimer zegar = new() { Interval = TimeSpan.FromSeconds(1) };
    List<ObiektListyGry> lista = new(), zPliku = new(), zModu = new();
    List<WierszOkna> wiersze = new();
    ToryGry tory;
    /// <summary>Obiekty wybranego posterunku i układ torów gry (testy).</summary>
    public IReadOnlyCollection<ObiektListyGry> Lista => edytor.NazwyGry;
    public ToryGry Tory => tory;
    MostGry most;
    int zModa;
    bool budowa, odlozone;

    public PrzypisaniaOkno(EdytorOkno edytor)
    {
        this.edytor = edytor;
        Title = "Przypisania do gry SimRail";
        Width = 1150; Height = 720;

        var pasek = new WrapPanel { Margin = new Thickness(4) };
        Button Btn(Panel gdzie, string t, Action a, string tip)
        {
            var b = new Button { Content = t, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = tip };
            b.Click += (s, e) => a();
            gdzie.Children.Add(b);
            return b;
        }
        Btn(pasek, "Układ torów gry", ZNajnowszegoZrzutu, "Najnowszy zrzut logiki moda SimRailMost (zrzut_*.json w katalogu gry): nazwy, obwody i układ torów – najlepsze propozycje");
        Btn(pasek, "Lista z pliku…", ZPliku, "Zrzut logiki moda (zrzut_*.json) albo same nazwy (*.stacje_gry.json, folder projekty_ut)");
        zGry = Btn(pasek, "Lista z gry", PrzelaczGre, "Nazwy na żywo z moda SimRailMost – zamknij pulpit połączony z grą (ten sam port)");
        pasek.Children.Add(new TextBlock { Text = "  Posterunek gry:", VerticalAlignment = VerticalAlignment.Center });
        pasek.Children.Add(posterunek);
        pasek.Children.Add(new TextBlock { Text = "Pokaż:", VerticalAlignment = VerticalAlignment.Center });
        foreach (var f in new[] { "wszystkie", "bez przypisania", "z propozycją", "przypisane", "do sprawdzenia" }) filtr.Items.Add(f);
        filtr.SelectedIndex = 0;
        pasek.Children.Add(filtr);

        var dol = new WrapPanel { Margin = new Thickness(4) };
        Btn(dol, "Zaznacz pewne", () => ZaznaczPewne(), "Zaznacza widoczne propozycje na pustych miejscach, które potwierdza układ torów gry (sygnalizatory i szlaki – po nazwie)");
        Btn(dol, "Zaznacz wszystkie propozycje", () => { foreach (var w in Widoczne()) w.Wybrany = true; }, "Zaznacza widoczne wiersze z propozycją");
        Btn(dol, "Odznacz", () => { foreach (var w in wiersze) w.Wybrany = false; }, null);
        Btn(dol, "Przyjmij zaznaczone", () => PrzyjmijZaznaczone(), "Wpisuje propozycje z zaznaczonych wierszy (cofnięcie: Ctrl+Z w edytorze)");

        tabela.Columns.Add(new DataGridTemplateColumn { Header = "✓", Width = 30, CellTemplate = Ptaszek() });
        void Kol(string n, string pole, double szer, bool edycja = false) => tabela.Columns.Add(new DataGridTextColumn
        {
            Header = n, Width = szer > 0 ? new DataGridLength(szer) : new DataGridLength(1, DataGridLengthUnitType.Star), IsReadOnly = !edycja,
            Binding = new Binding(pole) { Mode = edycja ? BindingMode.TwoWay : BindingMode.OneWay }
        });
        Kol("Rodzaj", nameof(WierszOkna.Rodzaj), 85);
        Kol("Na pulpicie", nameof(WierszOkna.Obiekt), 90);
        tabela.Columns.Add(new DataGridTemplateColumn { Header = "Obiekt gry (wybierz albo wpisz)", Width = 190, CellTemplate = Opis(), CellEditingTemplate = ListaWyboru(), SortMemberPath = nameof(WierszOkna.Gra) });
        Kol("Propozycja", nameof(WierszOkna.Propozycja), 150);
        Kol("Podstawa", nameof(WierszOkna.Podstawa), 95);
        Kol("Uwagi", nameof(WierszOkna.Uwaga), 0);
        var zawijanie = new Style(typeof(TextBlock));
        zawijanie.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        ((DataGridTextColumn)tabela.Columns[^1]).ElementStyle = zawijanie;

        var dp = new DockPanel();
        foreach (var (el, d) in new (UIElement, Dock)[] { (pasek, Dock.Top), (zrodlo, Dock.Top), (licznik, Dock.Bottom), (dol, Dock.Bottom) })
        {
            DockPanel.SetDock(el, d);
            dp.Children.Add(el);
        }
        dp.Children.Add(tabela);
        Content = dp;

        posterunek.SelectionChanged += (s, e) => { if (!budowa) Przelicz(); };
        filtr.SelectionChanged += (s, e) => Pokaz();
        tabela.CellEditEnding += KoniecEdycji;
        tabela.SelectionChanged += (s, e) => { if (tabela.SelectedItem is WierszOkna w) edytor.Zaznacz(edytor.P.At(w.W.K.X, w.W.K.Y)); };
        edytor.ProjektZmieniony += Odloz;
        zegar.Tick += (s, e) => OdswiezZModa();
        Closed += (s, e) => { edytor.ProjektZmieniony -= Odloz; WylaczGre(); };
        Przelicz();
    }

    static DataTemplate Ptaszek()
    {
        var f = new FrameworkElementFactory(typeof(CheckBox));
        f.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(nameof(WierszOkna.Wybrany)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        f.SetBinding(IsEnabledProperty, new Binding(nameof(WierszOkna.MaPropozycje)) { Mode = BindingMode.OneWay });
        f.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        return new DataTemplate { VisualTree = f };
    }

    static DataTemplate Opis()
    {
        var f = new FrameworkElementFactory(typeof(TextBlock));
        f.SetBinding(TextBlock.TextProperty, new Binding(nameof(WierszOkna.Gra)) { Mode = BindingMode.OneWay });
        return new DataTemplate { VisualTree = f };
    }

    static DataTemplate ListaWyboru()
    {
        var f = new FrameworkElementFactory(typeof(ComboBox));
        f.SetValue(ComboBox.IsEditableProperty, true);
        f.SetValue(ComboBox.MaxDropDownHeightProperty, 300.0);
        f.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(WierszOkna.Wybor)) { Mode = BindingMode.OneWay });
        f.SetBinding(ComboBox.TextProperty, new Binding(nameof(WierszOkna.Gra)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.Explicit });
        f.AddHandler(LoadedEvent, new RoutedEventHandler((s, e) => ((ComboBox)s).Focus()));
        return new DataTemplate { VisualTree = f };
    }

    /// <summary>Wpis z listy albo ręczny – dopiero po zatwierdzeniu komórki (Esc – bez zmian).</summary>
    void KoniecEdycji(object s, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not WierszOkna w || Potomek<ComboBox>(e.EditingElement) is not { } cb) return;
        w.Gra = cb.Text;
    }

    static X Potomek<X>(DependencyObject o) where X : DependencyObject
    {
        if (o is X x) return x;
        for (int i = 0; o != null && i < VisualTreeHelper.GetChildrenCount(o); i++)
            if (Potomek<X>(VisualTreeHelper.GetChild(o, i)) is { } p) return p;
        return null;
    }

    /// <summary>Odświeżenie dopiero po zakończeniu bieżącej edycji komórki.</summary>
    void Odloz()
    {
        if (odlozone) return;
        odlozone = true;
        Dispatcher.BeginInvoke(() => { odlozone = false; Przelicz(); }, DispatcherPriority.Background);
    }

    // ───────── lista nazw ─────────

    void ZPliku()
    {
        var d = new OpenFileDialog { Filter = "Zrzut logiki gry albo lista obiektów|zrzut_*.json;*.stacje_gry.json|JSON (*.json)|*.json" };
        if (d.ShowDialog(this) != true) return;
        try { WczytajPlik(d.FileName); }
        catch (Exception ex) { MessageBox.Show(this, "Nie można wczytać listy:\n" + ex.Message, Title); }
    }

    void ZNajnowszegoZrzutu()
    {
        if (ToryGry.NajnowszyZrzut() is not { } plik)
        {
            MessageBox.Show(this, "Nie znaleziono zrzutu logiki gry (zrzut_*.json). Zrób go w grze modem SimRailMost albo wskaż plik przez „Lista z pliku…”.", Title);
            return;
        }
        try { WczytajPlik(plik); }
        catch (Exception ex) { MessageBox.Show(this, "Nie można wczytać zrzutu:\n" + plik + "\n" + ex.Message, Title); }
    }

    public void WczytajPlik(string plik)
    {
        Mouse.OverrideCursor = Cursors.Wait;   // zrzut ma ok. 190 MB
        try
        {
            if (ToryGry.JestZrzutem(plik)) (zPliku, tory) = ToryGry.Wczytaj(plik);
            else (zPliku, tory) = (PrzypisaniaGry.Wczytaj(plik), null);
        }
        finally { Mouse.OverrideCursor = null; }
        opisPliku = $"{Path.GetFileName(plik)} ({File.GetLastWriteTime(plik):yyyy-MM-dd HH:mm})";
        UstawListe();
    }

    void PrzelaczGre()
    {
        if (most != null) { WylaczGre(); zrodlo.Text = $"Odbiór z gry zakończony, na liście {lista.Count} obiektów."; return; }
        try { most = new MostGry(); most.Start(); }
        catch (Exception ex)
        {
            WylaczGre();
            MessageBox.Show(this, "Nie można odbierać danych z gry (UDP 47130). Zamknij pulpit połączony z grą.\n" + ex.Message, Title);
            return;
        }
        zModa = 0;
        zGry.Content = "Zakończ odbiór";
        zrodlo.Text = "Czekam na dane z moda SimRailMost…";
        zegar.Start();
    }

    void WylaczGre()
    {
        zegar.Stop();
        most?.Dispose();
        most = null;
        zGry.Content = "Lista z gry";
    }

    void OdswiezZModa()
    {
        if (most == null) return;
        var l = PrzypisaniaGry.ZModa(most);
        if (l.Count == zModa) return;   // bez nowych obiektów – nie przerywaj edycji
        zModa = l.Count;
        zModu = l;
        UstawListe();
    }

    string opisPliku;

    /// <summary>Wspólna lista z pliku i z gry.</summary>
    void UstawListe()
    {
        var l = lista = PrzypisaniaGry.Polacz(zPliku, zModu);
        zrodlo.Text = (zPliku.Count > 0 ? $"Z pliku {opisPliku}: {zPliku.Count} obiektów{(tory != null ? ", z układem torów" : ", bez układu torów – propozycje tylko po numerach")}.  " : "Bez pliku – gra nie podaje końców szlaków (…kps), wczytaj też plik.  ") +
                      (zModu.Count > 0 ? $"Z gry: {zModu.Count} obiektów." : "");
        var bylo = posterunek.SelectedItem as string;
        budowa = true;
        posterunek.Items.Clear();
        foreach (var s in l.Select(o => o.Stacja).Where(s => s.Length > 0).Distinct().OrderBy(s => s)) posterunek.Items.Add(s);
        posterunek.SelectedItem = bylo != null && posterunek.Items.Contains(bylo) ? bylo : PrzypisaniaGry.ProponujPosterunek(edytor.P, posterunek.Items.Cast<string>());
        budowa = false;
        Przelicz();
    }

    // ───────── tabela ─────────

    void Przelicz()
    {
        // bez wybranego posterunku te same numery są na wielu stacjach – wtedy bez propozycji
        var st = posterunek.SelectedItem as string;
        var l = st != null ? lista.Where(o => o.Stacja == st).ToList() : posterunek.Items.Count == 0 ? lista : new();
        edytor.NazwyGry = l;
        var wybrane = wiersze.Where(w => w.Wybrany).Select(w => (w.Rodzaj, w.Obiekt)).ToHashSet();
        wiersze = PrzypisaniaGry.Wiersze(edytor.P, l, tory).Select(w => new WierszOkna(w, edytor.UstawObiektGry)).ToList();
        foreach (var w in wiersze) if (wybrane.Contains((w.Rodzaj, w.Obiekt))) w.Wybrany = true;
        Pokaz();
    }

    IEnumerable<WierszOkna> Widoczne() => wiersze.Where(w => filtr.SelectedIndex switch
    {
        1 => w.W.Obecny == null, 2 => w.MaPropozycje, 3 => w.W.Obecny != null,
        4 => w.W.Pewnosc is Pewnosc.Czesciowe or Pewnosc.Sprzeczne || w.W.Obecny != null && (w.MaPropozycje || w.W.Uwaga?.Contains("nie ma na liście") == true) || w.W.Uwaga?.Contains("„+”") == true,
        _ => true
    });

    void Pokaz()
    {
        tabela.ItemsSource = Widoczne().ToList();
        string L(RodzajGry r, string n) { var g = wiersze.Where(w => w.W.Rodzaj == r).ToList(); return $"{n} {g.Count(w => w.W.Obecny != null)}/{g.Count}"; }
        licznik.Text = $"Przypisane: {L(RodzajGry.Zwrotnica, "zwrotnice")}, {L(RodzajGry.Sygnalizator, "sygnalizatory")}, {L(RodzajGry.KoniecSzlaku, "szlaki")}, {L(RodzajGry.Obwod, "odcinki")}.   " +
                       $"Propozycji: {wiersze.Count(w => w.MaPropozycje)}, w tym pewnych: {wiersze.Count(w => w.Pewny)}. " +
                       (tory != null ? "Pozostałe sprawdź przed przyjęciem." : "Bez układu torów gry propozycje są tylko po numerach – sprawdź je przed przyjęciem.");
    }

    /// <summary>Zaznacza widoczne propozycje pewne.</summary>
    public int ZaznaczPewne()
    {
        foreach (var w in Widoczne()) w.Wybrany = w.Pewny;
        return wiersze.Count(w => w.Wybrany);
    }

    /// <summary>Zaznacza wszystkie propozycje (testy).</summary>
    public int ZaznaczPropozycje()
    {
        foreach (var w in wiersze) w.Wybrany = true;
        return wiersze.Count(w => w.Wybrany);
    }

    public int PrzyjmijZaznaczone()
    {
        var z = wiersze.Where(w => w.Wybrany).Select(w => (w.W, w.W.Propozycja)).ToList();
        foreach (var w in wiersze) w.Wybrany = false;
        if (z.Count > 0) edytor.UstawObiektyGry(z);
        return z.Count;
    }
}
