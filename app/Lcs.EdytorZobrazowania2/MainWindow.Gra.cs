// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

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
        // tory w zaznaczeniu – pole główne to izolacja odcinków, nawet gdy zaznaczony jest też numer zwrotnicy (ta dostaje własne pole niżej;
        // uwaga właściciela 2026-12-02: ID izolacji trafiało na zwrotnicę)
        if (View.SelE.Count == 0 && View.SelEl.Count == 1 && o.Elementy.FirstOrDefault(x => x.Id == View.SelEl.First()) is { } el && ObrMapaGry.RodzajElementu(el.Typ) != null)
            return (ObrMapaGry.Elementy, new() { el.Id });
        if (View.SelEl.Count == 0 && View.SelE.Count == 0 && View.SelW.Count == 1 && ObrSymbole.ZwrotnicaW(o, View.SelW.First()) is { } z)
            return (ObrMapaGry.Elementy, new() { z.Id });
        if (View.SelE.Count > 0) return (ObrMapaGry.Odcinki, View.SelE.ToList());
        return (null, new());
    }

    string OpisGra(string rodzaj, string id) =>
        rodzaj == ObrMapaGry.Odcinki ? $"odcinek {id}" : ObrSprawdz.Opis(Obraz, id);

    internal void RefreshGra()
    {
        GraPanel.Children.Clear();
        graZbudowana = true;
        var o = Obraz;
        if (MapaGry == null || o == null) { GraPanel.Children.Add(Note("Zobrazowanie bez mapy obiektów gry (SimRail).")); return; }
        GraPanel.Children.Add(Header("Gra (SimRail)"));
        GraPanel.Children.Add(Note($"Posterunek gry: {MapaGry.Posterunek} ({MapaGry.Kod}). Mapa: {Path.GetFileName(MapaGry.Plik)} – przypięcie zapisuje się od razu."));
        var bp = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        bp.Children.Add(Btn("Przelicz (F5)", (s, e) => PrzeliczGre(), "Stan przypięć z konwertera (zob_do_suk.py --tylko-przypiecia): po numerze, położeniu, sąsiadach. Zobrazowanie zapisuje się najpierw."));
        bp.Children.Add(Btn("Przelicz podział odcinków", (s, e) => PrzeliczPodzialOdcinkow(), "Podział odcinków do przypisania od nowa, we wszystkich obrazach: Przelicz (F5), potem „Przyjmij podziały i izolacje” w każdym obrazie"));
        bp.Children.Add(Btn("Podział odcinków od nowa", (s, e) => PodzialOdcinkowOdNowa(), "Scal wszystkie dotychczasowe podziały torów na prostej (bez elementów w węźle), zdejmij przypięcia scalonych torów i podziel je od nowa wg topologii gry – wszystkie obrazy"));
        bp.Children.Add(Btn("Buduj pulpit SUK", (s, e) => BudujPulpit(), "Pulpit SUK do pulpitu zdalnego SimRail z tego zobrazowania (zob_do_suk.py) – plik <stacja>_zob.json obok folderu edytor. Zobrazowanie zapisuje się najpierw."));
        bp.Children.Add(Btn("Uruchom pulpit", (s, e) => UruchomPulpit(), "Buduj pulpit SUK i uruchom go jako pulpit zdalny SimRail (LcsWidzew --simrail)"));
        bp.Children.Add(Btn("Mapa torów gry", (s, e) => OtworzMapeTorow(), "Mapa torów i izolacji SimRail (mapa.json) w przeglądarce, połączona z edytorem: kliknij na mapie izolację, tor albo semafor i „Przypnij” – do zaznaczonego tutaj (np. obiekty sąsiedniego posterunku, jak Łazy Łc)"));
        bp.Children.Add(Btn("Plik mapy torów…", (s, e) => OtworzMapeTorow(wybierz: true), "Wybierz inny plik mapa.json (zapamiętany na następny raz)"));
        bp.Children.Add(Btn("Nazwy odcinków z gry", (s, e) => NazwyOdcinkowZGryPrzycisk(),
            "Opisy odcinków z ID gry, bez linii i skrótów posterunków (l1_lc_itz → JTZ, l1_lc_its1 → JTS1) – wszystkie odcinki tego obrazu z obiektem gry, także zamiast opisów wpisanych ręcznie. " +
            "W stylu MOR-1 brakujący opis odcinka powstaje na najdłuższym kawałku odcinka. Pola odstępów SBL – osobno, przy zaznaczonych odstępach."));
        GraPanel.Children.Add(bp);
        if (MapaTorowUrl != null) GraPanel.Children.Add(Note($"Mapa torów działa: {MapaTorowUrl}"));
        PulpitGryWybor();
        PosterunkiGra();
        if (StanGry == null) GraPanel.Children.Add(Note("Brak stanu przypięć – „Przelicz” (albo posterunek.cmd przypiecia <układ>)."));
        else
        {
            var st = StanGry.Obrazu(o.Id).ToList();
            int ile(Func<ObrStanGry.Poz, bool> f) => st.Count(x => f(x.P));
            GraPanel.Children.Add(Note($"Stan z {StanGry.Utworzono:yyyy-MM-dd HH:mm}: z mapy {ile(p => p.Stan == ObrStanGry.Mapa)}, wyliczone {ile(p => p.Stan is ObrStanGry.Numer or ObrStanGry.Polozenie or ObrStanGry.Sasiedzi or ObrStanGry.Topologia or "semafor")}, " +
                                       $"bez obiektu gry {ile(p => p.Stan == ObrStanGry.BezObiektu)}, do przypięcia {ile(ObrStanGry.DoPrzypiecia)}."));
        }

        // --- wybrane na płótnie
        var (rodzaj, ids) = WybraneGra();
        var odst = WybraneOdstepy();
        if (odst != null) PolaSblGra(odst);
        else if (ids.Count > 0 || WybranePosterunek().Count == 0)
            GraPanel.Children.Add(Label(ids.Count == 0 ? "Zaznacz na płótnie element (semafor, tarcza, zwrotnica…) albo tor." :
                                        ids.Count == 1 ? OpisGra(rodzaj, ids[0]) : $"Zaznaczone odcinki toru (izolacja): {ids.Count}"));
        if (ids.Count > 0)
        {
            PolePrzypiecia(GraPanel, GraIdBox, rodzaj, ids);
        }
        ElementyGraWZaznaczeniu(rodzaj, ids);
        PolePosterunku();

        PropozycjeTopologiiGra();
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
    /// <summary>Pulpit gry, na który pulpit SUK jest nakładką: komputerowy (EBI) albo Domino – „Buduj pulpit SUK” przenosi go do mapy pulpitu.</summary>
    internal ComboBox PulpitGryBox;

    void PulpitGryWybor()
    {
        GraPanel.Children.Add(new TextBlock { Text = "Nakładka na pulpit gry", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2) });
        var cb = new ComboBox { Margin = new Thickness(0, 0, 0, 2), ToolTip = "Jaki pulpit ma posterunek w grze – SUK dobiera do niego polecenia i odczyt stanów" };
        cb.Items.Add(new ComboBoxItem { Content = "pulpit komputerowy (EBI)", Tag = ObrMapaGry.PulpitKomputer });
        cb.Items.Add(new ComboBoxItem { Content = "pulpit Domino (przyciskowy)", Tag = ObrMapaGry.PulpitDomino });
        cb.SelectedItem = cb.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == MapaGry.PulpitGry);
        cb.SelectionChanged += (s, e) =>
        {
            if (cb.SelectedItem is not ComboBoxItem it || (string)it.Tag == MapaGry.PulpitGry) return;
            MapaGry.PulpitGry = (string)it.Tag;
            try { ZapiszMape(); Message($"Nakładka na {it.Content} – zapisane w {Path.GetFileName(MapaGry.Plik)}; pulpit SUK po „Buduj pulpit SUK”"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); }
            RefreshGra();
        };
        PulpitGryBox = cb;
        GraPanel.Children.Add(cb);
        GraPanel.Children.Add(Note(MapaGry.PulpitGry == ObrMapaGry.PulpitDomino
            ? "Domino: gra nie podaje typów blokad (wybierz je niżej w „Blokady liniowe”), nie ma ZDP, ZDPP, ZCZ ani OPS – pulpit SUK odmówi ich od razu."
            : "Pulpit komputerowy: wszystkie polecenia SUK, typy blokad z pulpitu gry."));
    }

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
        try { ZapiszMape(); }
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
        // opis szlaku ze wszystkich obrazów: strzałka blokady przypięta do „…bl” albo semafor przypięty do ID bez „bl” (np. 3928_Sl_Abl ↔ semafor 3928_Sl_A)
        var nazwy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var strzalki = new List<string>();
        foreach (var o in Doc?.P.Obrazy ?? new())
            foreach (var e in o.Elementy)
            {
                if (MapaGry.Gra(o.Id, ObrMapaGry.Elementy, e.Id) is not string g || g.Length == 0 || g == ObrMapaGry.Bez) continue;
                var opis = e.Opisy.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d.Tekst))?.Tekst?.Trim() ?? "";
                if (e.Typ == ObrSymbole.StrzalkaBlokady) { nazwy[g] = $"{o.Nazwa} – strzałka{(opis.Length > 0 ? " " + opis : "")}"; strzalki.Add(g); }
                else if (e.Typ == ObrSymbole.Semafor && !nazwy.ContainsKey(g + "bl")) nazwy[g + "bl"] = $"{o.Nazwa} – semafor {(opis.Length > 0 ? opis : g)}";
            }
        // wpisy mapy (z pulpitu EBI gry albo wybrane tu) i strzałki przypięte ręcznie do blokady bez wpisu – pulpit Domino (Będzin)
        // nie daje typów blokad, więc bez tego nie było jak wybrać typu (uwaga właściciela 2026-12-09)
        var bl = MapaGry.Blokady();
        foreach (var g in strzalki.Distinct(StringComparer.OrdinalIgnoreCase))
            if (!bl.Any(b => string.Equals(b.Gra, g, StringComparison.OrdinalIgnoreCase))) bl.Add((g, ""));
        GraPanel.Children.Add(new TextBlock { Text = $"Blokady liniowe ({bl.Count})", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
        if (bl.Count == 0) { GraPanel.Children.Add(Note("Mapa nie ma typów blokad (pole „blokady”) ani przypiętych strzałek blokady – szlaki będą SBL dwukierunkowe. Przypnij strzałkę blokady (Właściwości → Obiekt SimRail), a pojawi się tu wybór typu.")); return; }
        GraPanel.Children.Add(Note("Typ szlaku na pulpicie SUK. Wpis z gry (SHL, Eac, Eap…) albo wybrany tu typ – zapisuje się od razu, pulpit po „posterunek uruchom”."));
        string Opis(string gra)
        {
            if (nazwy.TryGetValue(gra, out var n)) return n;
            // nieprzypięte: z ID gry – posterunek_semafor + „bl”
            var cz = gra.Split('_');
            return cz.Length >= 3 && cz[^1].EndsWith("bl", StringComparison.OrdinalIgnoreCase)
                ? $"(nieprzypięte) posterunek {cz[^2]}, semafor {cz[^1][..^2]}" : "(nieprzypięte)";
        }
        foreach (var (gra, wpis) in bl.OrderBy(b => nazwy.ContainsKey(b.Gra) ? 0 : 1).ThenBy(b => Opis(b.Gra), StringComparer.CurrentCulture))
        {
            // nazwa szlaku nad listą typu (wcześniej obok – lista 270 px zabierała cały wiersz i nazwy nie było widać)
            var row = new StackPanel { Margin = new Thickness(0, 3, 0, 3) };
            var cb = new ComboBox { ToolTip = $"Typ blokady {gra} na pulpicie SUK" };
            foreach (var (kod, nazwa) in ObrMapaGry.TypyBlokadSuk) cb.Items.Add(new ComboBoxItem { Content = nazwa, Tag = kod });
            var suk = ObrMapaGry.TypSuk(wpis);
            cb.SelectedItem = cb.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == suk);
            bool bezWpisu = string.IsNullOrWhiteSpace(wpis);
            bool zGry = !bezWpisu && !ObrMapaGry.TypyBlokadSuk.Any(t => t.Kod == wpis.Trim().ToLowerInvariant());
            bool nieznany = zGry && !new[] { "shl", "eac", "ea", "e", "cbl2010", "eap", "c", "ctz", "tel" }.Contains(wpis.Trim().ToLowerInvariant());
            cb.SelectionChanged += (s, e) =>
            {
                if (cb.SelectedItem is not ComboBoxItem it) return;
                MapaGry.UstawBlokade(gra, (string)it.Tag);
                try { ZapiszMape(); Message($"Blokada {gra}: {it.Content} (zapisane w {Path.GetFileName(MapaGry.Plik)}; pulpit – posterunek uruchom)"); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); }
            };
            row.Children.Add(new TextBlock { Text = Opis(gra), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold,
                                             Foreground = nieznany ? BladFg : Brushes.Black });
            row.Children.Add(new TextBlock { Text = gra + (bezWpisu ? "   typ niewybrany – na pulpicie SBL" : zGry ? $"   gra: {(nieznany ? "nieznany typ " + wpis : wpis)}" : "   typ wybrany ręcznie"),
                                             FontSize = 11, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap });
            row.Children.Add(cb);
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
        var stare = rodzaj == ObrMapaGry.Odcinki ? ids.ToDictionary(id => id, id => GraOdcinka(o, id)) : null;
        foreach (var id in ids) { MapaGry.Ustaw(o.Id, rodzaj, id, gra); StanGry?.Ustaw(o.Id, rodzaj, id, gra); }
        try { ZapiszMape(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return false; }
        // nazwa odcinka z gry (JTZ) w opisie odcinka – MainWindow.NazwyGry.cs
        if (stare != null && ObrMapaGry.NazwaOdcinka(gra) != null) NazwyOdcinkowZGry(ids, stare);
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
        var wynik = KatalogZrzutow() is { } kz ? Python("zob_do_suk.py", Doc.Path, "--tylko-przypiecia", "--zrzuty", kz)
                                                : Python("zob_do_suk.py", Doc.Path, "--tylko-przypiecia");
        if (wynik != null && wynik.StartsWith("nie znaleziono")) { Message("Gra: " + wynik); return "brak konwertera"; }
        if (wynik != null) { Message("Gra – Przelicz: " + wynik); return wynik; }
        Message("Gra: " + OstatnieWyjscie.Split('\n').LastOrDefault());
        StanGry = ObrStanGry.Wczytaj(Doc.Path);
        ZnacznikiGry();
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
        Side.SelectedItem = TabGra;
        return null;
    }

    /// <summary>Znaczniki na płótnie: odcinki i elementy do przypięcia (bez obiektu gry, nieświadomie), proponowane podziały z topologii gry.</summary>
    void ZnacznikiGry()
    {
        View.GraBrak.Clear(); View.GraBrakPunkty.Clear(); View.GraPodzialy.Clear();
        var o = Obraz;
        if (MapaGry != null && StanGry != null && o != null)
            foreach (var (id, p, _) in PodzialyDoPrzyjecia())
            {
                var e = ObrGraf.Odcinek(o, id); var (a, b) = ObrGraf.Konce(o, e);
                foreach (var q in p.Podzial.Punkty) View.GraPodzialy.Add((new Point(q[0], q[1]), new Vector(b[0] - a[0], b[1] - a[1])));
            }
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

    /// <summary>Zapis mapy gry z pamięcią przypięć bieżącego rysunku (położenie odcinków, numery elementów – <see cref="ObrMapaGry.Pamietaj"/>).</summary>
    void ZapiszMape()
    {
        foreach (var o in Doc?.P.Obrazy ?? new()) MapaGry.Pamietaj(o);
        MapaGry.Zapisz();
    }

    // ------------------------------------------------------------------ propozycje z topologii gry (autopodział)

    /// <summary>
    /// Podziały do przyjęcia: odcinek jest, punkty leżą na nim, przypięcie z mapy (jeśli jest) to jeden z obwodów części – inaczej
    /// powód pominięcia (sprzeczność z ręcznym przypięciem człowieka zostaje do wyjaśnienia).
    /// </summary>
    public List<(string Id, ObrStanGry.Poz P, string Powod)> PodzialyDoPrzyjecia(bool zPominietymi = false)
    {
        var o = Obraz; var l = new List<(string, ObrStanGry.Poz, string)>();
        if (o == null || StanGry == null || MapaGry == null) return l;
        foreach (var (id, p) in StanGry.PropozycjeTopologii(o.Id).Where(x => x.P.Podzial != null))
        {
            var e = ObrGraf.Odcinek(o, id);
            string powod = null;
            if (e == null) powod = "odcinka już nie ma – Przelicz";
            else
            {
                var (a, b) = ObrGraf.Konce(o, e);
                if (e.Pkt.Count > 0 || p.Podzial.Punkty.Any(q => !ObrGraf.NaLinii(a, b, q) || q.SequenceEqual(a) || q.SequenceEqual(b))) powod = "rysunek zmieniony od Przelicz – Przelicz";
                else if (MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, id) is string g && g != ObrMapaGry.Bez && !p.Podzial.Zgadza(g))
                    powod = $"przypięty ręcznie do {g}, którego nie ma w propozycji – sprawdź";
                else if (MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, id) == ObrMapaGry.Bez) powod = "świadomie bez obiektu gry";
            }
            if (powod == null || zPominietymi) l.Add((id, p, powod));
        }
        return l;
    }

    /// <summary>Przypięcia całych odcinków z topologii (stan „topologia”), jeszcze nie w mapie.</summary>
    List<(string Id, string Gra)> IzolacjeDoPrzyjecia()
    {
        var o = Obraz;
        if (o == null || StanGry == null || MapaGry == null) return new();
        return StanGry.PropozycjeTopologii(o.Id).Where(x => x.P.Podzial == null && x.P.Stan == ObrStanGry.Topologia && x.P.Gra != null
                                                          && MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, x.Id) == null && ObrGraf.Odcinek(o, x.Id) != null)
                       .Select(x => (x.Id, x.P.Gra)).ToList();
    }

    /// <summary>Sekcja zakładki Gra: propozycje z topologii gry – podziały torów na granicach izolacji i izolacje całych odcinków.</summary>
    void PropozycjeTopologiiGra()
    {
        if (StanGry == null) return;
        var o = Obraz;
        var pod = PodzialyDoPrzyjecia(true); var iz = IzolacjeDoPrzyjecia();
        var inne = StanGry.Obrazu(o.Id).Where(x => x.Rodzaj == ObrMapaGry.Odcinki && x.P.Topologia != null && ObrGraf.Odcinek(o, x.Id) != null).ToList();
        GraPanel.Children.Add(new TextBlock { Text = $"Propozycje z topologii gry ({pod.Count(x => x.Powod == null)} podziałów, {iz.Count} izolacji)",
                                             FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
        if (pod.Count + iz.Count + inne.Count == 0)
        {
            GraPanel.Children.Add(Note("Brak. Propozycje są między zwrotnicami z obiektem gry (przypnij ręcznie choć kilka zwrotnic) – Przelicz (F5)."));
            return;
        }
        GraPanel.Children.Add(Note("Granice izolacji z gry (droga w grze między zwrotnicami). Podział nie zmienia wyglądu pulpitu SUK – części rysują się jedną linią; "
                                 + "różowa kreska w poprzek toru = proponowany podział (turkusowa – podział już zrobiony). Ctrl+Z cofa podziały razem z ich przypięciami."));
        if (pod.Any(x => x.Powod == null) || iz.Count > 0)
            GraPanel.Children.Add(new WrapPanel { Margin = new Thickness(0, 2, 0, 4), Children = { Btn("Przyjmij podziały i izolacje", (s, e) => PrzyjmijTopologieGry(),
                "Podziel tory w proponowanych miejscach i przypnij części do izolacji gry; przypnij odcinki z izolacją z topologii (zapis w mapie)") } });
        foreach (var (id, p, powod) in pod)
        {
            var b = new Button { Content = new TextBlock { Text = $"odcinek {id}: {string.Join(" | ", p.Podzial.Obwody)}" + (powod != null ? $" – pominięty: {powod}" : ""), TextWrapping = TextWrapping.Wrap },
                                 HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(4, 2, 4, 2), Margin = new Thickness(0, 1, 0, 1),
                                 Background = powod != null ? WyjBg : Brushes.White, ToolTip = "Zaznacz na płótnie" };
            b.Click += (s, e) => { Pokaz(id); RefreshGra(); };
            GraPanel.Children.Add(b);
        }
        if (iz.Count > 0) GraPanel.Children.Add(Note($"Izolacje całych odcinków: {iz.Count} (już działają w pulpicie SUK; „Przyjmij” zapisze je w mapie)."));
        foreach (var x in inne.Take(10))
            GraPanel.Children.Add(Note($"• odcinek {x.Id}: w mapie {MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, x.Id) ?? x.P.Gra}, topologia gry wskazuje {x.P.Topologia} – sprawdź"));
    }

    /// <summary>
    /// Podział odcinków do przypisania od nowa, we wszystkich obrazach: <see cref="PrzeliczGre"/> (stan przypięć i propozycje z topologii gry
    /// wg obecnego rysunku), potem <see cref="PrzyjmijTopologieGry"/> w każdym obrazie, i jeszcze raz Przelicz – stan po podziałach.
    /// Wcześniejszych podziałów nie scala. null – OK, inaczej opis błędu.
    /// </summary>
    public string PrzeliczPodzialOdcinkow()
    {
        if (MapaGry == null || Doc == null) { Message("Przelicz podział odcinków: zobrazowanie bez mapy obiektów gry (SimRail)"); return "brak mapy gry"; }
        var p = PrzeliczGre();
        if (p != null) return p;
        var keep = Current; int podz = 0, obr = 0; var pominiete = 0;
        foreach (var id in Doc.P.Obrazy.Select(o => o.Id).ToList())
        {
            ShowImage(id);
            pominiete += PodzialyDoPrzyjecia(true).Count(x => x.Powod != null);
            int n = PrzyjmijTopologieGry();
            if (n >= 0) { podz += n; obr++; }
        }
        ShowImage(keep);
        if (obr > 0 && (p = PrzeliczGre()) != null) return p;
        Message(obr == 0 ? "Podział odcinków: brak propozycji z topologii gry do przyjęcia (wszystko podzielone albo brak zwrotnic z obiektem gry)"
                         : $"Podział odcinków przeliczony: podzielono {podz} odcinków w {obr} obrazach" + (pominiete > 0 ? $"; pominięto {pominiete} (lista w zakładce Gra)" : "") + " – Ctrl+Z cofa podziały obrazu");
        return null;
    }

    /// <summary>
    /// Podział odcinków do przypisania od zera, we wszystkich obrazach: dotychczasowe podziały torów na prostej scalone
    /// (<see cref="ObrGraf.PolaczWszystkie"/>, bez względu na przypięcia; węzeł z elementem zostaje), przypięcia scalonych torów zdjęte,
    /// potem <see cref="PrzeliczPodzialOdcinkow"/>. Scalenie każdego obrazu – Ctrl+Z (przypięć w mapie cofnięcie nie przywraca).
    /// </summary>
    public string PodzialOdcinkowOdNowa()
    {
        if (MapaGry == null || Doc == null) { Message("Podział odcinków od nowa: zobrazowanie bez mapy obiektów gry (SimRail)"); return "brak mapy gry"; }
        if (!NoPrompt && MessageBox.Show(this, "Wszystkie dotychczasowe podziały torów na prostej (poza węzłami z elementami) zostaną scalone we wszystkich obrazach, "
                + "a przypięcia scalonych torów do obiektów gry – usunięte.\nPotem tory zostaną podzielone i przypięte od nowa wg topologii gry.\n\nKontynuować?",
                "Podział odcinków od nowa", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return "anulowano";
        var keep = Current; int scalone = 0, zostalo = 0;
        foreach (var id in Doc.P.Obrazy.Select(o => o.Id).ToList())
        {
            ShowImage(id);
            var o = Obraz;
            var ids = o.Odcinki.Select(e => e.Id).ToList();
            (int Polaczone, int Pominiete, string Powod) r = default;
            var dotkniete = new HashSet<string>();
            Ch("Scalenie podziałów odcinków", x =>
            {
                r = ObrGraf.PolaczWszystkie(x, ids);
                foreach (var (zost, znika) in x.Polaczenia) { dotkniete.Add(zost); dotkniete.Add(znika); }
            });
            scalone += r.Polaczone; zostalo += r.Pominiete;
            // przypięcia scalonych torów – od nowa z topologii
            foreach (var e in dotkniete) { MapaGry.Ustaw(id, ObrMapaGry.Odcinki, e, null); StanGry?.Ustaw(id, ObrMapaGry.Odcinki, e, null); }
        }
        try { ZapiszMape(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return ex.Message; }
        ShowImage(keep);
        var w = PrzeliczPodzialOdcinkow();
        if (w == null) Message($"Podział odcinków od nowa: scalono {scalone} podziałów" + (zostalo > 0 ? $" (zostało {zostalo} – np. element w węźle)" : "") + " – " + stMsg.Text);
        return w;
    }

    /// <summary>Cofnięcie / ponowienie podziałów z topologii: nazwa zmiany → przypięcia w mapie przed i po (mapa nie należy do cofania zobrazowania).</summary>
    readonly Dictionary<string, (Dictionary<string, string> Przed, Dictionary<string, string> Po, string Obraz, Dictionary<string, ObrStanGry.Poz> Stan)> mapaZmianTopologii = new();
    int licznikTopologii;

    /// <summary>
    /// „Przyjmij podziały i izolacje”: tory dzielone w punktach z topologii gry (jedna zmiana zobrazowania – Ctrl+Z), części przypięte do obwodów,
    /// odcinki z izolacją z topologii zapisane w mapie. Wynik: liczba podzielonych odcinków (−1 – nic do zrobienia).
    /// </summary>
    public int PrzyjmijTopologieGry()
    {
        var o = Obraz;
        Dictionary<string, ObrStanGry.Poz> po0(IEnumerable<string> ids) => ids.Distinct().ToDictionary(k => k, k => StanGry.Stan(o.Id, ObrMapaGry.Odcinki, k));
        if (MapaGry == null || StanGry == null || o == null) return -1;
        var pod = PodzialyDoPrzyjecia(); var iz = IzolacjeDoPrzyjecia();
        if (pod.Count + iz.Count == 0) { Message("Gra: brak propozycji z topologii do przyjęcia – Przelicz (F5)"); return -1; }
        var wynik = new List<(List<string> Czesci, IReadOnlyList<string> Obwody)>();
        var nazwa = $"Podziały z topologii gry ({++licznikTopologii})";
        if (pod.Count > 0)
            Ch(nazwa, x =>
            {
                foreach (var (id, p, _) in pod)
                    if (ObrGraf.Odcinek(x, id) is ObrOdcinek e && ObrGraf.PodzielKolejno(x, e, p.Podzial.Punkty) is { } cz) wynik.Add((cz, p.Podzial.Obwody));
            });
        var stanPrzed = po0(pod.Select(x => x.Id).Concat(iz.Select(x => x.Id)));
        var po = new Dictionary<string, string>();
        foreach (var (cz, ob) in wynik) for (int i = 0; i < cz.Count; i++) po[cz[i]] = ob[i];
        foreach (var (id, g) in iz) po[id] = g;
        // przed: pierwsza część miała przypięcie całego odcinka (albo brak), nowe części – brak (dziedziczenie z PodzialyDoMapyGry nie liczy się)
        var przed = po.Keys.ToDictionary(k => k, k => wynik.Any(w => w.Czesci.Skip(1).Contains(k)) ? null : MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, k));
        foreach (var (k, g) in po) { MapaGry.Ustaw(o.Id, ObrMapaGry.Odcinki, k, g); StanGry.Ustaw(o.Id, ObrMapaGry.Odcinki, k, g); }
        // przyjęte – propozycja znika (pierwsza część zostaje pod starym id); pominięte zostają na liście
        foreach (var k in po.Keys) if (StanGry.Stan(o.Id, ObrMapaGry.Odcinki, k) is { } p) StanGry.UstawPoz(o.Id, ObrMapaGry.Odcinki, k, p with { Podzial = null, Topologia = null });
        try { ZapiszMape(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return -1; }
        if (wynik.Count > 0) mapaZmianTopologii[nazwa] = (przed, po, o.Id, stanPrzed);
        Message($"Gra: podzielono {wynik.Count} odcinków na granicach izolacji, przypięto {po.Count} odcinków (zapisane w {Path.GetFileName(MapaGry.Plik)}; Ctrl+Z – cofnij podziały)"
                + (pod.Count > wynik.Count ? $"; pominięto {pod.Count - wynik.Count}" : ""));
        ZnacznikiGry(); RefreshWlasciwosci();
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
        return wynik.Count;
    }

    /// <summary>Po cofnięciu / ponowieniu zmiany zobrazowania: przypięcia z mapy do stanu sprzed / po podziałach z topologii.</summary>
    void MapaPoCofnieciu(string nazwa, bool cofniete)
    {
        if (nazwa == null || MapaGry == null || !mapaZmianTopologii.TryGetValue(nazwa, out var z)) return;
        foreach (var (k, g) in cofniete ? z.Przed : z.Po) { MapaGry.Ustaw(z.Obraz, ObrMapaGry.Odcinki, k, g); StanGry?.Ustaw(z.Obraz, ObrMapaGry.Odcinki, k, g); }
        // stan (propozycje) jak przed przyjęciem / po nim
        if (StanGry != null)
            foreach (var (k, p) in z.Stan)
                StanGry.UstawPoz(z.Obraz, ObrMapaGry.Odcinki, k, cofniete ? p : StanGry.Stan(z.Obraz, ObrMapaGry.Odcinki, k) is { } s ? s with { Podzial = null, Topologia = null } : null);
        try { ZapiszMape(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); return; }
        ZnacznikiGry();
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
    }
}
