using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zakładka „Gra” (PLAN_POSTERUNKI_SIMRAIL.md, P3) – tylko dla zobrazowań z pulpitu SimRail (obok jest mapa <c>&lt;układ&gt;.simrail.json</c>).
/// Przypięcie elementów i odcinków rysunku do obiektów gry widać i poprawia się w edytorze: stan z konwertera (<see cref="ObrStanGry"/>,
/// „Przelicz” – <c>zob_do_suk.py --tylko-przypiecia</c>, jedno źródło reguł), wybór ręczny ID gry albo „bez obiektu gry”, lista do przypięcia,
/// obiekty gry nieumieszczone na rysunku, na płótnie – znaczniki pozycji bez obiektu gry. Przypięcie zapisuje się od razu w mapie
/// (osobny plik, nie w zobrazowaniu; poprzednia wersja w .bak) – cofnij / ponów zobrazowania go nie dotyczy.
/// </summary>
public partial class MainWindow
{
    public readonly TabItem TabGra = new() { Header = "Gra" };
    public readonly StackPanel GraPanel = new() { Margin = new Thickness(10) };
    /// <summary>Pole ID gry (edytowalne, z kandydatami) i przyciski – dla testu.</summary>
    public readonly ComboBox GraIdBox = new() { IsEditable = true, Margin = new Thickness(0, 2, 0, 6) };
    public ObrMapaGry MapaGry { get; private set; }
    public ObrStanGry StanGry { get; private set; }
    bool graZbudowana;
    /// <summary>Tło pozycji listy „Do przypięcia” (test).</summary>
    public static Brush GraListaTlo => WyjBg;

    void InitGra()
    {
        TabGra.Content = new ScrollViewer { Content = GraPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        View.SelectionChanged += () => { if (Side.SelectedItem == TabGra) RefreshGra(); };
    }

    /// <summary>Po otwarciu zobrazowania: mapa gry i stan przypięć obok pliku; zakładka Gra tylko przy mapie.</summary>
    void WczytajGre()
    {
        MapaGry = null; StanGry = null;
        try { MapaGry = ObrMapaGry.Wczytaj(Doc?.Path); StanGry = MapaGry == null ? null : ObrStanGry.Wczytaj(Doc.Path); }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidOperationException) { Message("Mapa gry: " + ex.Message); }
        if (MapaGry != null && !Side.Items.Contains(TabGra)) Side.Items.Insert(Side.Items.IndexOf(TabUt) + 1, TabGra);
        if (MapaGry == null && Side.Items.Contains(TabGra)) { if (Side.SelectedItem == TabGra) Side.SelectedItem = TabObraz; Side.Items.Remove(TabGra); }
        ZnacznikiGry();
    }

    /// <summary>Wybrane do przypięcia: jeden element z obiektem gry (zwrotnica także po kliknięciu rozjazdu) albo odcinki toru.</summary>
    (string Rodzaj, List<string> Ids) WybraneGra()
    {
        var o = Obraz; if (o == null) return (null, new());
        if (View.SelEl.Count == 1 && o.Elementy.FirstOrDefault(x => x.Id == View.SelEl.First()) is { } el && ObrMapaGry.RodzajElementu(el.Typ) != null)
            return (ObrMapaGry.Elementy, new() { el.Id });
        if (View.SelEl.Count == 0 && View.SelE.Count == 0 && View.SelW.Count == 1 && ObrSymbole.ZwrotnicaW(o, View.SelW.First()) is { } z)
            return (ObrMapaGry.Elementy, new() { z.Id });
        if (View.SelE.Count > 0) return (ObrMapaGry.Odcinki, View.SelE.ToList());
        return (null, new());
    }

    string OpisGra(string rodzaj, string id) =>
        rodzaj == ObrMapaGry.Odcinki ? $"odcinek {id}" : ObrSprawdz.Opis(Obraz, id);

    void RefreshGra()
    {
        GraPanel.Children.Clear();
        graZbudowana = true;
        var o = Obraz;
        if (MapaGry == null || o == null) { GraPanel.Children.Add(Note("Zobrazowanie bez mapy obiektów gry (SimRail).")); return; }
        GraPanel.Children.Add(Header("Gra (SimRail)"));
        GraPanel.Children.Add(Note($"Posterunek gry: {MapaGry.Posterunek} ({MapaGry.Kod}). Mapa: {Path.GetFileName(MapaGry.Plik)} – przypięcie zapisuje się od razu."));
        var bp = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        bp.Children.Add(Btn("Przelicz (F5)", (s, e) => PrzeliczGre(), "Stan przypięć z konwertera (zob_do_suk.py --tylko-przypiecia): po numerze, położeniu, sąsiadach. Zobrazowanie zapisuje się najpierw."));
        GraPanel.Children.Add(bp);
        PosterunkiGra();
        if (StanGry == null) GraPanel.Children.Add(Note("Brak stanu przypięć – „Przelicz” (albo posterunek.cmd przypiecia <układ>)."));
        else
        {
            var st = StanGry.Obrazu(o.Id).ToList();
            int ile(Func<ObrStanGry.Poz, bool> f) => st.Count(x => f(x.P));
            GraPanel.Children.Add(Note($"Stan z {StanGry.Utworzono:yyyy-MM-dd HH:mm}: z mapy {ile(p => p.Stan == ObrStanGry.Mapa)}, wyliczone {ile(p => p.Stan is ObrStanGry.Numer or ObrStanGry.Polozenie or ObrStanGry.Sasiedzi)}, " +
                                       $"bez obiektu gry {ile(p => p.Stan == ObrStanGry.BezObiektu)}, do przypięcia {ile(ObrStanGry.DoPrzypiecia)}."));
        }

        // --- wybrane na płótnie
        var (rodzaj, ids) = WybraneGra();
        if (ids.Count > 0 || WybranePosterunek().Count == 0)
            GraPanel.Children.Add(Label(ids.Count == 0 ? "Zaznacz na płótnie element (semafor, tarcza, zwrotnica…) albo tor." :
                                        ids.Count == 1 ? OpisGra(rodzaj, ids[0]) : $"Zaznaczone odcinki toru (izolacja): {ids.Count}"));
        if (ids.Count > 0)
        {
            PolePrzypiecia(GraPanel, GraIdBox, rodzaj, ids);
        }
        ElementyGraWZaznaczeniu(rodzaj, ids);
        PolePosterunku();

        BlokadyGra();

        // --- do przypięcia
        if (StanGry != null)
        {
            var dp = StanGry.Obrazu(o.Id).Where(x => ObrStanGry.DoPrzypiecia(x.P) && MapaGry.Gra(o.Id, x.Rodzaj, x.Id) == null
                                                   && (x.Rodzaj == ObrMapaGry.Odcinki ? ObrGraf.Odcinek(o, x.Id) != null : o.Elementy.Any(e => e.Id == x.Id))).ToList();
            GraPanel.Children.Add(new TextBlock { Text = $"Do przypięcia ({dp.Count})", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
            if (dp.Count == 0) GraPanel.Children.Add(Note("Wszystko przypięte albo świadomie bez obiektu gry."));
            foreach (var x in dp.OrderBy(x => x.Rodzaj).ThenBy(x => x.Id))
            {
                var (r, id) = (x.Rodzaj, x.Id);
                var b = new Button { Content = new TextBlock { Text = $"{OpisGra(r, id)} – {ObrStanGry.Opis(x.P.Stan)}" + (x.P.Kandydaci.Count > 0 ? $" ({string.Join(", ", x.P.Kandydaci.Take(3))})" : ""), TextWrapping = TextWrapping.Wrap },
                                     HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(4, 2, 4, 2), Margin = new Thickness(0, 1, 0, 1), Background = WyjBg, BorderBrush = WyjBorder,
                                     ToolTip = "Zaznacz na płótnie" };
                b.Click += (s, e) => { Pokaz(id); RefreshGra(); };
                GraPanel.Children.Add(b);
            }
            if (StanGry.Nieumieszczone.Count > 0)
            {
                GraPanel.Children.Add(new TextBlock { Text = $"Obiekty gry bez miejsca na rysunku ({StanGry.Nieumieszczone.Count})", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
                GraPanel.Children.Add(Note("Były w pulpicie gry, a ich element / odcinek usunięto w edytorze – dorysuj i przypnij albo zostaw."));
                foreach (var g in StanGry.Nieumieszczone) GraPanel.Children.Add(Note("• " + g));
            }
        }
    }

    /// <summary>Stan przypięcia pozycji: tekst i czy do przypięcia (czerwono).</summary>
    (string Tekst, bool Brak) StanPrzypiecia(string rodzaj, string id)
    {
        var o = Obraz;
        var g = MapaGry.Gra(o.Id, rodzaj, id); var p = StanGry?.Stan(o.Id, rodzaj, id);
        var tekst = g == ObrMapaGry.Bez ? "bez obiektu gry (świadomie)" : g != null ? $"{g} – przypięte w mapie"
                  : p?.Gra != null ? $"{p.Gra} – {ObrStanGry.Opis(p.Stan)}" : p != null ? ObrStanGry.Opis(p.Stan)
                  : StanGry == null ? "nieprzypięte – wpisz ID obiektu gry" : "nieprzypięte (brak w stanie przypięć – Przelicz)";
        return (tekst, g == null && (p == null || ObrStanGry.DoPrzypiecia(p)));
    }

    /// <summary>
    /// Stan przypięcia, pole ID gry (wpis ręczny; lista – kandydaci z konwertera, potem znane z mapy) i przyciski Przypnij / Bez obiektu gry / Usuń –
    /// w zakładce Gra i we Właściwościach (to samo działanie, zapis od razu w mapie).
    /// </summary>
    void PolePrzypiecia(Panel panel, ComboBox box, string rodzaj, List<string> ids)
    {
        var o = Obraz;
        foreach (var id in ids.Take(6))
        {
            var (tekst, brak) = StanPrzypiecia(rodzaj, id);
            panel.Children.Add(new TextBlock { Text = (ids.Count > 1 ? $"{id}: " : "") + tekst, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2),
                                               Foreground = brak ? BladFg : Brushes.Black });
        }
        if (ids.Count > 6) panel.Children.Add(Note($"… i {ids.Count - 6} dalszych"));
        // kandydaci: z konwertera (sąsiedzi, numery), potem wszystkie znane ID tego rodzaju
        var el = rodzaj == ObrMapaGry.Elementy ? o.Elementy.FirstOrDefault(x => x.Id == ids[0]) : null;
        var kand = ids.SelectMany(id => StanGry?.Stan(o.Id, rodzaj, id)?.Kandydaci ?? Array.Empty<string>()).Distinct().ToList();
        var znane = MapaGry.Znane(rodzaj, el == null ? null : ObrMapaGry.RodzajElementu(el.Typ));
        box.Items.Clear();
        foreach (var k in kand.Concat(znane.Except(kand))) box.Items.Add(k);
        var biez = ids.Select(id => MapaGry.Gra(o.Id, rodzaj, id) ?? StanGry?.Stan(o.Id, rodzaj, id)?.Gra).Distinct().ToList();
        box.Text = biez.Count == 1 && biez[0] != ObrMapaGry.Bez ? biez[0] ?? kand.FirstOrDefault() ?? "" : kand.FirstOrDefault() ?? "";
        box.ToolTip = (el?.Typ == ObrSymbole.StrzalkaBlokady ? "ID blokady liniowej z gry" : "ID obiektu gry (railNetworkName)")
                    + " – wpisz ręcznie albo wybierz; na liście najpierw kandydaci z konwertera, potem wszystkie znane z mapy. Enter – Przypnij";
        if (box.Parent is Panel pp) pp.Children.Remove(box);
        panel.Children.Add(box);
        var sel = (rodzaj, ids.ToList());
        box.Tag = sel;
        box.PreviewKeyDown -= PrzypnijEnter; box.PreviewKeyDown += PrzypnijEnter;
        var row = new WrapPanel();
        row.Children.Add(Btn("Przypnij", (s, e) => PrzypnijGra(box.Text, sel), "Zapisz w mapie: te elementy / odcinki = ten obiekt gry"));
        row.Children.Add(new Border { Width = 4 });
        row.Children.Add(Btn("Bez obiektu gry", (s, e) => PrzypnijGra(ObrMapaGry.Bez, sel), "Świadomie bez obiektu gry (np. tor dorysowany tylko dla wyglądu) – bez wpisu w nieprzypisane.txt"));
        row.Children.Add(new Border { Width = 4 });
        row.Children.Add(Btn("Usuń", (s, e) => PrzypnijGra(null, sel), "Usuń przypięcie z mapy – konwerter znów zaproponuje obiekt (po numerze, położeniu, sąsiadach)"));
        panel.Children.Add(row);
    }

    /// <summary>Pola ID gry zwrotnic / elementów w zaznaczeniu z torami (id elementu → pole) – dla testu.</summary>
    public readonly Dictionary<string, ComboBox> GraElBoxy = new();

    /// <summary>
    /// Zwrotnice i inne elementy z obiektem gry w zaznaczeniu, którego nie obejmuje pole główne (np. łącznik zaznaczony z rozjazdami:
    /// pole główne – ID izolacji dla odcinków toru, tu – osobne ID sterowania dla każdej zwrotnicy). Każdy element ma własne pole
    /// i „Przypnij” (Enter), zapis od razu w mapie.
    /// </summary>
    void ElementyGraWZaznaczeniu(string rodzaj, List<string> ids)
    {
        GraElBoxy.Clear();
        var o = Obraz;
        var el = WybranePosterunek().Where(x => x.Rodzaj == ObrMapaGry.Elementy && !(rodzaj == ObrMapaGry.Elementy && ids.Contains(x.Id)))
                                    .Select(x => x.Id).Distinct().ToList();
        if (el.Count == 0) return;
        GraPanel.Children.Add(new TextBlock { Text = $"Zwrotnice i elementy w zaznaczeniu ({el.Count})", TextWrapping = TextWrapping.Wrap,
                                             FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 2) });
        GraPanel.Children.Add(Note(rodzaj == ObrMapaGry.Odcinki
            ? "Pole wyżej – ID izolacji (obwodu) dla zaznaczonych odcinków toru; tu – ID sterowania, każdy element osobno."
            : "Każdy element ma własne ID gry."));
        foreach (var id in el.Take(12))
        {
            var e = o.Elementy.FirstOrDefault(x => x.Id == id); if (e == null) continue;
            var (tekst, brak) = StanPrzypiecia(ObrMapaGry.Elementy, id);
            GraPanel.Children.Add(new TextBlock { Text = $"{OpisGra(ObrMapaGry.Elementy, id)}: {tekst}", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 1),
                                                 Foreground = brak ? BladFg : Brushes.Black });
            var box = new ComboBox { IsEditable = true, Width = 200, Margin = new Thickness(0, 0, 4, 0), ToolTip = "ID obiektu gry (railNetworkName) – wpisz albo wybierz. Enter – Przypnij" };
            var kand = (StanGry?.Stan(o.Id, ObrMapaGry.Elementy, id)?.Kandydaci ?? Array.Empty<string>()).ToList();
            foreach (var k in kand.Concat(MapaGry.Znane(ObrMapaGry.Elementy, ObrMapaGry.RodzajElementu(e.Typ)).Except(kand))) box.Items.Add(k);
            var biez = MapaGry.Gra(o.Id, ObrMapaGry.Elementy, id) ?? StanGry?.Stan(o.Id, ObrMapaGry.Elementy, id)?.Gra;
            box.Text = biez != null && biez != ObrMapaGry.Bez ? biez : kand.FirstOrDefault() ?? "";
            var sel = (ObrMapaGry.Elementy, new List<string> { id });
            box.Tag = sel; box.PreviewKeyDown += PrzypnijEnter;
            GraElBoxy[id] = box;
            var row = new WrapPanel();
            row.Children.Add(box);
            row.Children.Add(Btn("Przypnij", (s, a) => PrzypnijGra(box.Text, sel), "Zapisz w mapie: ten element = ten obiekt gry"));
            row.Children.Add(new Border { Width = 4 });
            row.Children.Add(Btn("Bez", (s, a) => PrzypnijGra(ObrMapaGry.Bez, sel), "Świadomie bez obiektu gry"));
            GraPanel.Children.Add(row);
        }
        if (el.Count > 12) GraPanel.Children.Add(Note($"… i {el.Count - 12} dalszych – zaznacz mniej, żeby je przypiąć"));
    }

    void PrzypnijEnter(object s, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter || s is not ComboBox { Tag: ValueTuple<string, List<string>> sel } box) return;
        e.Handled = true; PrzypnijGra(box.Text, sel);
    }

    /// <summary>Pole ID gry we Właściwościach (test).</summary>
    public readonly ComboBox WlGraIdBox = new() { IsEditable = true, Margin = new Thickness(0, 2, 0, 6) };

    /// <summary>
    /// Właściwości zaznaczonego elementu / toru / rozjazdu: „Obiekt SimRail” – wpis nazwy obiektu gry ręcznie, bez przechodzenia do zakładki Gra.
    /// Zobrazowanie bez mapy gry – przycisk „Utwórz mapę gry…” (posterunek gry i kod SUK).
    /// </summary>
    void ObiektGryWlasciwosci(string rodzaj, string id)
    {
        PropPanel.Children.Add(new TextBlock { Text = "Obiekt SimRail", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 2) });
        if (MapaGry == null)
        {
            PropPanel.Children.Add(Note("Zobrazowanie bez mapy obiektów gry (<układ>.simrail.json). Utwórz ją, żeby wpisywać nazwy obiektów SimRail ręcznie."));
            PropPanel.Children.Add(Btn("Utwórz mapę gry…", (s, e) => UtworzMapeGry(), "Pusta mapa obok zobrazowania: posterunek gry i kod SUK; potem ID obiektów gry wpisuje się tutaj albo w zakładce Gra"));
            return;
        }
        PolePrzypiecia(PropPanel, WlGraIdBox, rodzaj, new List<string> { id });
        if (MapaGry.Posterunki.Count > 1)
        {
            var (k, opis) = PosterunekPozycji(rodzaj, id);
            PropPanel.Children.Add(Label($"Posterunek: {k ?? "?"} – {opis} (zmiana – zakładka Gra)"));
        }
    }

    /// <summary>Nowa mapa gry dla zobrazowania bez pulpitu SimRail (zapisanego – mapa leży obok pliku). Bez podanych wartości – pyta.</summary>
    public bool UtworzMapeGry(string posterunek = null, string kod = null)
    {
        if (Doc == null || MapaGry != null) return false;
        if (Doc.Path == null && !SaveDoc(false)) { Message("Gra: najpierw zapisz zobrazowanie – mapa leży obok pliku"); return false; }
        var post = Doc.Ut?.Posts.FirstOrDefault(p => Obraz?.Posterunki.Contains(p.Id) == true) ?? Doc.Ut?.Posts.FirstOrDefault();
        posterunek ??= NoPrompt ? null : Zapytaj("Nazwa posterunku w grze (SimRail)", post?.Nazwa ?? "");
        if (string.IsNullOrWhiteSpace(posterunek)) return false;
        kod ??= NoPrompt ? null : Zapytaj("Kod posterunku SUK (np. LW)", post?.Kod ?? "");
        if (string.IsNullOrWhiteSpace(kod)) return false;
        try
        {
            if (ObrMapaGry.Utworz(Doc.Path, posterunek, kod) == null) Message("Gra: mapa już jest – " + Path.GetFileName(ObrMapaGry.PlikDla(Doc.Path)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można utworzyć mapy gry: " + ex.Message); return false; }
        WczytajGre();
        if (MapaGry == null) return false;
        Message($"Gra: utworzono mapę {Path.GetFileName(MapaGry.Plik)} ({MapaGry.Posterunek}, {MapaGry.Kod}) – wpisz ID obiektów gry we Właściwościach albo w zakładce Gra");
        RefreshWlasciwosci();
        return true;
    }

    /// <summary>
    /// Posterunki gry zobrazowania (LCS, sąsiednie nastawnie na jednym rysunku): lista z „Zmień…” / „Usuń”, „Dodaj posterunek…”.
    /// Pierwszy – główny (kod układu SUK). Posterunek elementu / odcinka przypisuje konwerter (z gry, po prefiksie nastawni w ID, po sąsiadach);
    /// ręcznie – <see cref="PolePosterunku"/>.
    /// </summary>
    void PosterunkiGra()
    {
        var l = MapaGry.Posterunki;
        GraPanel.Children.Add(new TextBlock { Text = $"Posterunki gry ({l.Count})", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2) });
        if (l.Count > 1) GraPanel.Children.Add(Note("Pierwszy – główny. Elementy i odcinki dostają posterunek z gry, po prefiksie nastawni w ID albo po sąsiednich odcinkach (Przelicz). Inaczej – zaznacz i wybierz posterunek niżej."));
        foreach (var (p, i) in l.Select((p, i) => (p, i)))
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var bt = new StackPanel { Orientation = Orientation.Horizontal };
            var kod = p.Kod;
            bt.Children.Add(Btn("Zmień…", (s, e) => EdytujPosterunekGry(kod), "Nazwa posterunku w grze i kod SUK (np. poprawka literówki); przypięcia zostają"));
            if (l.Count > 1) { bt.Children.Add(new Border { Width = 4 }); bt.Children.Add(Btn("Usuń", (s, e) => UsunPosterunekGry(kod), "Usuń posterunek z zobrazowania (ręczne przypisania do niego znikają)")); }
            DockPanel.SetDock(bt, System.Windows.Controls.Dock.Right); row.Children.Add(bt);
            row.Children.Add(new TextBlock { Text = $"{p.Kod} – {p.Nazwa}" + (i == 0 && l.Count > 1 ? "  (główny)" : ""), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            GraPanel.Children.Add(row);
        }
        GraPanel.Children.Add(new WrapPanel { Margin = new Thickness(0, 2, 0, 6), Children = { Btn("Dodaj posterunek…", (s, e) => DodajPosterunekGry(),
            "Drugi (kolejny) posterunek gry na tym zobrazowaniu: nazwa jak w grze (np. Kraków Główny) i kod SUK (np. KG)") } });
    }

    public bool DodajPosterunekGry(string nazwa = null, string kod = null)
    {
        if (MapaGry == null) return false;
        nazwa ??= NoPrompt ? null : Zapytaj("Nazwa posterunku w grze (SimRail) – jak w grze, np. Kraków Główny", "");
        if (string.IsNullOrWhiteSpace(nazwa)) return false;
        kod ??= NoPrompt ? null : Zapytaj("Kod posterunku SUK (np. KG) – prefiks obiektów na pulpicie", "");
        if (string.IsNullOrWhiteSpace(kod)) return false;
        return ZmianaPosterunkow(() => MapaGry.DodajPosterunek(nazwa, kod), $"dodano posterunek {kod.Trim().ToUpperInvariant()} ({nazwa.Trim()}) – Przelicz (F5) przypisze mu elementy");
    }

    public bool EdytujPosterunekGry(string kodByl, string nazwa = null, string kod = null)
    {
        var p = MapaGry?.Posterunki.FirstOrDefault(x => x.Kod == kodByl);
        if (p == null) return false;
        nazwa ??= NoPrompt ? null : Zapytaj("Nazwa posterunku w grze (SimRail)", p.Nazwa);
        if (string.IsNullOrWhiteSpace(nazwa)) return false;
        kod ??= NoPrompt ? null : Zapytaj("Kod posterunku SUK", p.Kod);
        if (string.IsNullOrWhiteSpace(kod)) return false;
        return ZmianaPosterunkow(() => MapaGry.ZmienPosterunek(kodByl, nazwa, kod), $"posterunek {kod.Trim().ToUpperInvariant()} ({nazwa.Trim()}) – zapisano w mapie");
    }

    public bool UsunPosterunekGry(string kod)
    {
        if (MapaGry == null) return false;
        if (!NoPrompt && MessageBox.Show(this, $"Usunąć posterunek {kod} z zobrazowania? Ręczne przypisania elementów do niego znikną (Przelicz przypisze je od nowa).",
                                         "Posterunki gry", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return false;
        return ZmianaPosterunkow(() => MapaGry.UsunPosterunek(kod), $"usunięto posterunek {kod} – Przelicz (F5) przypisze elementy od nowa");
    }

    bool ZmianaPosterunkow(Func<string> zmiana, string ok)
    {
        string blad;
        try { blad = zmiana(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { blad = "nie można zapisać mapy gry: " + ex.Message; }
        Message("Gra: " + (blad ?? ok));
        RefreshGra();
        return blad == null;
    }

    /// <summary>Zaznaczone do wyboru posterunku: odcinki toru, elementy z obiektem gry, zwrotnice zaznaczonych rozjazdów.</summary>
    public List<(string Rodzaj, string Id)> WybranePosterunek()
    {
        var o = Obraz; var l = new List<(string Rodzaj, string Id)>();
        if (o == null) return l;
        foreach (var id in View.SelE) l.Add((ObrMapaGry.Odcinki, id));
        foreach (var el in o.Elementy.Where(e => View.SelEl.Contains(e.Id) && ObrMapaGry.RodzajElementu(e.Typ) != null)) l.Add((ObrMapaGry.Elementy, el.Id));
        foreach (var w in View.SelW)
            if (ObrSymbole.ZwrotnicaW(o, w) is { } z && !l.Contains((ObrMapaGry.Elementy, z.Id))) l.Add((ObrMapaGry.Elementy, z.Id));
        return l;
    }

    /// <summary>Posterunek elementu / odcinka: kod i skąd (ręcznie z mapy, inaczej ze stanu konwertera).</summary>
    (string Kod, string Opis) PosterunekPozycji(string rodzaj, string id)
    {
        var o = Obraz;
        if (MapaGry.PosterunekEl(o.Id, rodzaj, id) is string k) return (k, ObrStanGry.OpisPost("reczny"));
        var p = StanGry?.Stan(o.Id, rodzaj, id);
        return (p?.Post, ObrStanGry.OpisPost(p?.Post == null ? null : p.PostZ));
    }

    /// <summary>
    /// Posterunek zaznaczonych (tylko przy kilku posterunkach): stan każdej pozycji i przyciski – „Automatycznie” albo kod posterunku.
    /// Działa na całe zaznaczenie (prostokąt wokół stacji – wszystkie jej tory i elementy naraz). Zapis od razu w mapie.
    /// </summary>
    void PolePosterunku()
    {
        var posty = MapaGry.Posterunki; var sel = WybranePosterunek();
        if (posty.Count < 2 || sel.Count == 0) return;
        GraPanel.Children.Add(new TextBlock { Text = sel.Count == 1 ? "Posterunek" : $"Posterunek zaznaczonych ({sel.Count})", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 2) });
        var stany = sel.Select(x => PosterunekPozycji(x.Rodzaj, x.Id)).ToList();
        if (sel.Count == 1) GraPanel.Children.Add(Label($"{stany[0].Kod ?? "?"} – {stany[0].Opis}"));
        else
        {
            var licz = stany.GroupBy(x => x.Kod ?? "?").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
            GraPanel.Children.Add(Label(string.Join(", ", licz) + (sel.Any(x => MapaGry.PosterunekEl(Obraz.Id, x.Rodzaj, x.Id) != null) ? " (część wybrana ręcznie)" : "")));
        }
        var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        row.Children.Add(Btn("Automatycznie", (s, e) => UstawPosterunekGra(null, sel), "Posterunek z gry, po prefiksie nastawni w ID albo po sąsiadach (Przelicz)"));
        foreach (var p in posty)
        {
            var k = p.Kod; row.Children.Add(new Border { Width = 4 });
            var b = Btn(k, (s, e) => UstawPosterunekGra(k, sel), $"Zaznaczone należą do posterunku {p.Nazwa} ({k})");
            if (stany.All(x => x.Kod == k)) b.FontWeight = FontWeights.Bold;
            row.Children.Add(b);
        }
        GraPanel.Children.Add(row);
    }

    /// <summary>Ręczny posterunek zaznaczonych (kod) albo automatycznie (null). Zapis od razu w mapie.</summary>
    public bool UstawPosterunekGra(string kod) => UstawPosterunekGra(kod, WybranePosterunek());

    public bool UstawPosterunekGra(string kod, List<(string Rodzaj, string Id)> sel)
    {
        var o = Obraz;
        if (MapaGry == null || o == null || sel.Count == 0) return false;
        if (kod != null && !MapaGry.Posterunki.Any(p => p.Kod == kod)) { Message($"Gra: nie ma posterunku {kod}"); return false; }
        foreach (var (r, id) in sel) { MapaGry.UstawPosterunekEl(o.Id, r, id, kod); StanGry?.UstawPost(o.Id, r, id, kod); }
        try { MapaGry.Zapisz(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return false; }
        Message($"Gra: {(sel.Count == 1 ? OpisGra(sel[0].Rodzaj, sel[0].Id) : $"{sel.Count} pozycji")} → {(kod == null ? "posterunek automatycznie (Przelicz)" : $"posterunek {kod}")} (zapisane w {Path.GetFileName(MapaGry.Plik)})");
        RefreshWlasciwosci();
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
        return true;
    }

    /// <summary>Zmiana posterunku gry i kodu SUK w istniejącej mapie gry. Bez podanych wartości – pyta (z bieżącymi jako podpowiedź).</summary>
    public bool ZmienPosterunekGry(string posterunek = null, string kod = null)
    {
        if (MapaGry == null) return false;
        posterunek ??= NoPrompt ? null : Zapytaj("Nazwa posterunku w grze (SimRail)", MapaGry.Posterunek);
        if (string.IsNullOrWhiteSpace(posterunek)) return false;
        kod ??= NoPrompt ? null : Zapytaj("Kod posterunku SUK (np. LW)", MapaGry.Kod);
        if (string.IsNullOrWhiteSpace(kod)) return false;
        try { MapaGry.UstawPosterunek(posterunek, kod); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return false; }
        Message($"Gra: posterunek {MapaGry.Posterunek} ({MapaGry.Kod}) – zapisano w {Path.GetFileName(MapaGry.Plik)}");
        RefreshGra();
        return true;
    }

    /// <summary>
    /// Typy blokad liniowych szlaków (pole „blokady” mapy): wybór typu SUK – zapis od razu w mapie, pulpit SUK bierze go przy następnym
    /// „posterunek uruchom”. Gra nie zawsze podaje typ (Łazy 4ŁC/6ŁC: wartość 124 bez nazwy w grze) – wtedy ręcznie.
    /// </summary>
    void BlokadyGra()
    {
        var bl = MapaGry.Blokady();
        GraPanel.Children.Add(new TextBlock { Text = $"Blokady liniowe ({bl.Count})", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
        if (bl.Count == 0) { GraPanel.Children.Add(Note("Mapa nie ma typów blokad (pole „blokady”) – szlaki będą SBL dwukierunkowe.")); return; }
        GraPanel.Children.Add(Note("Typ szlaku na pulpicie SUK. Wpis z gry (SHL, Eac, Eap…) albo wybrany tu typ – zapisuje się od razu, pulpit po „posterunek uruchom”."));
        var nazwy = Obraz?.Elementy.Where(e => e.Typ == ObrSymbole.StrzalkaBlokady && MapaGry.Gra(Obraz.Id, ObrMapaGry.Elementy, e.Id) is string)
                        .ToDictionary(e => MapaGry.Gra(Obraz.Id, ObrMapaGry.Elementy, e.Id), e => e.Opisy.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d.Tekst))?.Tekst ?? "",
                                      StringComparer.OrdinalIgnoreCase) ?? new();
        foreach (var (gra, wpis) in bl)
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var cb = new ComboBox { Width = 270, ToolTip = $"Typ blokady {gra} na pulpicie SUK" };
            foreach (var (kod, nazwa) in ObrMapaGry.TypyBlokadSuk) cb.Items.Add(new ComboBoxItem { Content = nazwa, Tag = kod });
            var suk = ObrMapaGry.TypSuk(wpis);
            cb.SelectedItem = cb.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == suk);
            bool zGry = !ObrMapaGry.TypyBlokadSuk.Any(t => t.Kod == wpis.Trim().ToLowerInvariant());
            bool nieznany = zGry && !new[] { "shl", "eac", "ea", "e", "cbl2010", "eap", "c", "ctz", "tel" }.Contains(wpis.Trim().ToLowerInvariant());
            cb.SelectionChanged += (s, e) =>
            {
                if (cb.SelectedItem is not ComboBoxItem it) return;
                MapaGry.UstawBlokade(gra, (string)it.Tag);
                try { MapaGry.Zapisz(); Message($"Blokada {gra}: {it.Content} (zapisane w {Path.GetFileName(MapaGry.Plik)}; pulpit – posterunek uruchom)"); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); }
            };
            DockPanel.SetDock(cb, System.Windows.Controls.Dock.Right); row.Children.Add(cb);
            var n = nazwy.GetValueOrDefault(gra);
            row.Children.Add(new TextBlock { Text = $"{(string.IsNullOrEmpty(n) ? "" : n + "  ")}{gra}" + (zGry ? $"  (gra: {(nieznany ? "nieznany" : wpis)})" : ""),
                                             VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                                             Foreground = nieznany ? BladFg : Brushes.Black, ToolTip = wpis });
            GraPanel.Children.Add(row);
        }
    }

    /// <summary>Przypięcie zaznaczonych do obiektu gry (<paramref name="gra"/>), „bez obiektu gry” (<see cref="ObrMapaGry.Bez"/>) albo usunięcie (null).</summary>
    public bool PrzypnijGra(string gra) => PrzypnijGra(gra, WybraneGra());

    public bool PrzypnijGra(string gra, (string Rodzaj, List<string> Ids) sel)
    {
        var o = Obraz; var (rodzaj, ids) = sel;
        if (MapaGry == null || o == null || ids.Count == 0) return false;
        if (gra != null && string.IsNullOrWhiteSpace(gra)) { Message("Gra: wpisz albo wybierz ID obiektu gry"); return false; }
        foreach (var id in ids) { MapaGry.Ustaw(o.Id, rodzaj, id, gra); StanGry?.Ustaw(o.Id, rodzaj, id, gra); }
        try { MapaGry.Zapisz(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return false; }
        Message($"Gra: {(ids.Count == 1 ? OpisGra(rodzaj, ids[0]) : $"{ids.Count} odcinków")} → {(gra == null ? "przypięcie usunięte" : gra == ObrMapaGry.Bez ? "bez obiektu gry" : gra)} (zapisane w {Path.GetFileName(MapaGry.Plik)})");
        ZnacznikiGry(); RefreshWlasciwosci();
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
        return true;
    }

    /// <summary>Stan przypięć od nowa z konwertera (Python: zob_do_suk.py --tylko-przypiecia). Zobrazowanie najpierw zapisane – konwerter czyta plik.</summary>
    public string PrzeliczGre()
    {
        if (MapaGry == null || Doc?.Path == null) return "brak mapy gry";
        if (Doc.Dirty && !SaveDoc(false)) return "zobrazowanie niezapisane";
        var skrypt = SkryptKonwertera();
        if (skrypt == null) { Message("Gra: nie znaleziono zob_do_suk.py (tools\\simrail w repozytorium albo stacje\\narzedzia w paczce)"); return "brak konwertera"; }
        string wynik = null;
        foreach (var (exe, pre) in new[] { ("python", ""), ("py", "-3 ") })
        {
            try
            {
                var psi = new ProcessStartInfo(exe, $"{pre}-I \"{skrypt}\" \"{Doc.Path}\" --tylko-przypiecia")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8 };
                psi.Environment["PYTHONIOENCODING"] = "utf-8";
                using var p = Process.Start(psi);
                var outT = p.StandardOutput.ReadToEndAsync(); var errT = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(120_000)) { try { p.Kill(); } catch (InvalidOperationException) { } wynik = "przekroczony czas"; break; }
                wynik = p.ExitCode == 0 ? null : (errT.Result.Trim().Split('\n').LastOrDefault() ?? $"kod {p.ExitCode}");
                if (wynik == null) Message("Gra: " + outT.Result.Trim().Split('\n').LastOrDefault());
                break;
            }
            catch (System.ComponentModel.Win32Exception) { wynik = "brak Pythona 3 (python / py)"; }
        }
        if (wynik != null) { Message("Gra – Przelicz: " + wynik); return wynik; }
        StanGry = ObrStanGry.Wczytaj(Doc.Path);
        ZnacznikiGry();
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
        Side.SelectedItem = TabGra;
        return null;
    }

    /// <summary>zob_do_suk.py: SUK_NARZEDZIA, potem w górę od programu – tools\simrail (repozytorium) albo stacje\narzedzia (paczka wydania).</summary>
    static string SkryptKonwertera()
    {
        var env = Environment.GetEnvironmentVariable("SUK_NARZEDZIA");
        if (!string.IsNullOrEmpty(env) && File.Exists(Path.Combine(env, "zob_do_suk.py"))) return Path.Combine(env, "zob_do_suk.py");
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            foreach (var k in new[] { Path.Combine(d.FullName, "tools", "simrail", "zob_do_suk.py"), Path.Combine(d.FullName, "stacje", "narzedzia", "zob_do_suk.py") })
                if (File.Exists(k)) return k;
        return null;
    }

    /// <summary>Znaczniki na płótnie: odcinki i elementy do przypięcia (bez obiektu gry, nieświadomie).</summary>
    void ZnacznikiGry()
    {
        View.GraBrak.Clear(); View.GraBrakPunkty.Clear();
        var o = Obraz;
        if (MapaGry != null && StanGry != null && o != null)
            foreach (var (r, id, p) in StanGry.Obrazu(o.Id))
            {
                if (!ObrStanGry.DoPrzypiecia(p) || MapaGry.Gra(o.Id, r, id) != null) continue;
                if (r == ObrMapaGry.Odcinki && ObrGraf.Odcinek(o, id) is { } e)
                {
                    var (a, b) = ObrGraf.Konce(o, e);
                    View.GraBrak.Add(new[] { a }.Concat(e.Pkt).Append(b).Select(q => new Point(q[0], q[1])).ToList());
                }
                else if (o.Elementy.FirstOrDefault(x => x.Id == id) is { } el && ObrSymbole.Pozycja(o, el) is { } poz) View.GraBrakPunkty.Add(new Point(poz.X, poz.Y));
            }
        View.InvalidateVisual();
    }
}
