// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LcsWidzew.Model;
using LcsWidzew.Sim;

namespace LcsWidzew.UI;

/// <summary>
/// Obraz szczegółowy posterunku wg Ie-104 (Rozdział 2, § 4–8). Rysowany w OnRender.
/// Kółko myszy – powiększenie, przeciąganie LPM w pustym miejscu – przesuwanie.
/// </summary>
public partial class PanelView : FrameworkElement
{
    /// <summary>Klucz drogi zajętości z SimRail w <c>Ind.Routes</c> – ta sama wartość co <c>SimRailSession.ZajetoscKlucz</c>; stała tutaj, bo PanelView.cs
    /// jest dołączany też do edytora zobrazowania, który nie ma <c>LcsWidzew.Net</c>.</summary>
    public const string ZajetoscSimRail = "simrail-zajetosc";
    /// <summary>Klucz torów zaznaczanych wg wariantu przebiegu gry – <c>SimRailSession.ZnaczenieKlucz</c> (PLAN_DROGA_PRZEBIEGU.md, B4).</summary>
    public const string ZnaczenieSimRail = "simrail-znacz";
    /// <summary>Obraz poglądowy całego obszaru LCS (Ie-104 § 7 ust. 9): tory, sygnały, blokady i numery pociągów bez opisów; klik – obraz szczegółowy.</summary>
    public bool Overview;
    /// <summary>Opisy odcinków na żądanie dyżurnego (Ie-104 § 5 ust. 2) – gdy zobrazowanie ma tryb „nazadanie”.</summary>
    public bool ShowOpisy;
    /// <summary>Schowane opisy semaforów, tarcz i zwrotnic (przyciski paska MOR-1 „Sem”, „Tm”, „Zwr”); domyślnie widoczne.</summary>
    public bool BezSem, BezTm, BezZwr;
    public event Action<string> OverviewClicked;
    public double Scale => scale;
    IPulpitSource sim;
    /// <summary>Źródło meldunków (komputer zależności lokalnie albo przez sieć). Zobrazowanie korzysta tylko z układu torowego (Lay) i meldunków (I).</summary>
    public IPulpitSource Sim { get => sim; set { sim = value; I = null; } }
    /// <summary>Geometria rysowana zamiast źródła meldunków (edytor: układ torowy albo zobrazowanie).</summary>
    public Station Geometry;
    /// <summary>Geometria rysowana: edytora, a na pulpicie – widok bieżącej strony (obiekty na kilku obrazach), inaczej geometria główna.</summary>
    Station Lay => Geometry ?? (!Overview && Page != null && sim?.L is Station l && l.PageViews.TryGetValue(Page.Id, out var pv) ? pv : sim?.L);
    /// <summary>Ostatni odebrany telegram stanu.</summary>
    Indication I;
    Indication Ind => I ??= sim?.Receive();
    public PageDef Page;
    public string SelStart, SelSwitch;
    /// <summary>Wybrany koniec przebiegu (klucz jak w <see cref="Targets"/>) – turkusowa ramka; obiekt wybrany do poleceń (zwrotnica, odcinek, szlak…).</summary>
    public string SelEnd, SelObj;
    /// <summary>Polecenie przygotowane w panelu, jeszcze niewysłane – ramki początku i końca zielone (ISDR).</summary>
    public bool Prepared;
    /// <summary>Możliwy koniec przebiegu pod kursorem – kwadrat żółty (podgląd, ISDR).</summary>
    public string HoverTarget;
    /// <summary>Tryb zrzutu: podgląd najazdu ustawiony przez test, mysz go nie zmienia.</summary>
    public bool HoverFixed;
    Brush FrameBrush => Prepared ? Green : SetFrame;
    public List<string> SelVia = new();
    /// <summary>Możliwe końce przebiegu od wybranego początku: klucze sygnalizatorów, znaczników końca, „blk:węzeł granicy” szlaku.</summary>
    public HashSet<string> Targets = new();
    /// <summary>Końce oznaczane na obrazie – w stylu bez oznaczeń pusty zbiór (wybór końca kliknięciem działa dalej według <see cref="Targets"/>).</summary>
    HashSet<string> CeleNaObrazie => Rys.OznaczaCele ? Targets : BezCelow;
    static readonly HashSet<string> BezCelow = new();
    /// <summary>Krawędzie planowanej drogi (wskazany koniec, polecenie jeszcze niewydane) – rysowane tylko w stylu z <see cref="PulpitStyl.DrogaPlanowana"/>.</summary>
    public List<string> Planowana = new();
    /// <summary>Drogi przebiegów wysłanych z planowanej drogi (MOR-1): rysowane jak planowana do ułożenia, odwołania albo 30 s czasu symulacji (najwyżej 60 s rzeczywistych).</summary>
    public List<(List<string> Edges, string Start, double Od, DateTime Kiedy)> Wyslane = new();
    /// <summary>Droga jazdy na sygnał zastępczy (MOR-1) – od wskazania celu do wykonania albo rezygnacji; zaznaczanie obiektów jej nie czyści.</summary>
    public List<string> DrogaSz = new();
    /// <summary>Szare tło w czasie wyboru celu jazdy na sygnał zastępczy (MOR-1, wzór SPE).</summary>
    public bool TloSz;

    /// <summary>Planowana droga (wzór SPE): turkusowe linie przerywane po obu stronach osi toru.</summary>
    void RysujPlanowana(DrawingContext dc, Station L)
    {
        if (!Rys.DrogaPlanowana) return;
        // wzór SPE: po wydaniu polecenia droga zostaje turkusowa przerywana do ułożenia – nie tylko gdy źródło melduje zaznaczanie
        // (gra nad EBI, Łazy Łc: bity Choosed / Building przychodzą rzadko albo wcale, więc droga znikała do ułożenia)
        var S = Ind;
        if (S != null) Wyslane.RemoveAll(w => S.T - w.Od > 30 || S.T < w.Od || DateTime.UtcNow - w.Kiedy > TimeSpan.FromSeconds(60)
            || w.Start != null && S.Sigs.TryGetValue(w.Start, out var g) && g.Route != null
            || Ulozona(w.Edges, L, S));
        foreach (var id in Planowana.Concat(DrogaSz).Concat(Wyslane.SelectMany(w => w.Edges)).Distinct())
        {
            if (!L.Edges.TryGetValue(id, out var e) || e.Link || !OnPageNode(e.A) && !OnPageNode(e.B)) continue;
            if (S != null && WPrzebiegu(S, e.Sec)) continue;   // wzór SPE: tor już w przebiegu – sama zieleń, bez turkusu
            LinieDrogi(dc, e.Pts.Select(p => new Point(p.X, p.Y)).ToList());
        }
    }
    /// <summary>Odcinek utwierdzony w przebiegu pociągowym albo manewrowym (bez drogi ochronnej) – w MOR-1 bez turkusowej drogi.</summary>
    static bool WPrzebiegu(Indication S, string sec) => sec != null && S.Secs.TryGetValue(sec, out var s) && s.Lock != null && s.LockType is "train" or "shunt";
    /// <summary>Droga wysłanego przebiegu ułożona: każdy jej odcinek z danymi ma przebieg (Lock). Bez odcinków z danymi – nie.</summary>
    static bool Ulozona(List<string> edges, Station L, Indication S)
    {
        var secs = edges.Select(id => L.Edges.TryGetValue(id, out var e) ? e.Sec : null)
            .Where(s => s != null && S.Secs.TryGetValue(s, out var si) && !si.NoData).Distinct().ToList();
        return secs.Count > 0 && secs.All(s => S.Secs[s].Lock != null);
    }

    /// <summary>Turkusowe linie przerywane po obu stronach osi toru (droga planowana i droga w trakcie ustawiania – wzór SPE).</summary>
    void LinieDrogi(DrawingContext dc, IList<Point> pts)
    {
        var pen = new Pen(Cyan, 1) { DashStyle = new DashStyle(new double[] { 3, 2 }, 0) };
        double od = torW / 2 + 2.5;
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            var v = pts[i + 1] - pts[i]; if (v.Length < 0.01) continue;
            v.Normalize(); var nrm = new Vector(-v.Y, v.X) * od;
            dc.DrawLine(pen, pts[i] + nrm, pts[i + 1] + nrm);
            dc.DrawLine(pen, pts[i] - nrm, pts[i + 1] - nrm);
        }
    }

    /// <summary>Możliwy koniec przebiegu – turkusowe kółko i wypełniony kwadrat pod symbolem (jak na pulpicie).</summary>
    void TargetMark(DrawingContext dc, Rect r, string key = null)
    {
        var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        dc.DrawEllipse(null, new Pen(SetFrame, 1.4), c, Math.Max(r.Width, r.Height) / 2 + 5, Math.Max(r.Width, r.Height) / 2 + 5);
        dc.DrawRoundedRectangle(key != null && key == HoverTarget ? Yellow : SetFrame, null, r, 3, 3);
    }
    /// <summary>Ramka wybranego końca przebiegu (turkusowa, po wybraniu polecenia zielona).</summary>
    /// <summary>Ramka obiektu z otwartym menu albo początku przebiegu (barwa i kształt wg stylu).</summary>
    void RamkaOb(DrawingContext dc, Rect r, bool gotowe = false) => dc.DrawRoundedRectangle(null, new Pen(gotowe ? Green : Rys.RamkaObiektu, Rys.GruboscRamki <= 1 ? Rys.GruboscRamki / scale : Rys.GruboscRamki), r, Rys.RogRamki, Rys.RogRamki);
    void EndFrame(DrawingContext dc, Rect r) => dc.DrawRoundedRectangle(null, new Pen(FrameBrush, 2), r, 3, 3);
    public event Action<string, MouseButtonEventArgs> SignalClicked, SwitchClicked, SectionClicked, BlockClicked, TrackEndClicked, DerailerClicked, LinkClicked, PostClicked, CrossingClicked;
    /// <summary>Klik w puste miejsce obrazu (bez przeciągania).</summary>
    public event Action<MouseButtonEventArgs> EmptyClicked;
    public event Action<string> Hover;

    double scale = 0.7, offX = 20, offY = 10;
    Point? dragFrom; Point dragOff; bool dragged;

    static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    /// <summary>Styl rysowania z układu („display” → „wyglad”): barwy, czcionki i kształty. Nieznany styl – błąd.</summary>
    PulpitStyl Rys
    {
        get
        {
            var w = (Geometry ?? sim?.L)?.Wyglad;
            return rys != null && rys.Wyglad == w ? rys : rys = PulpitStyl.Dla(w);
        }
    }
    PulpitStyl rys;
    Brush Bg => Rys.Bg; Brush Grey => Rys.Grey; Brush SwLabel => Rys.SwLabel; Brush SigName => Rys.SigName; Brush TmName => Rys.TmName; Brush CrossPink => Rys.CrossPink;
    Brush Label => Rys.Label; Brush White => Rys.White; Brush Dim2 => Rys.Dim2; Brush BgSz => Rys.BgSz; Brush Red => Rys.Red; Brush Green => Rys.Green;
    Brush Yellow => Rys.Yellow; Brush Magenta => Rys.Magenta; Brush DarkRed => Rys.DarkRed; Brush Cyan => Rys.Cyan; Brush Szary => Rys.Szary; Brush Azure => Rys.Azure;
    Brush Orange => Rys.Orange; Brush Dim => Rys.Dim; Brush SetFrame => Rys.SetFrame; Brush TargetSym => Rys.TargetSym;
    Typeface Mono => Rys.Mono; Typeface MonoB => Rys.MonoB;

    public PanelView()
    {
        ClipToBounds = true; Focusable = true;
        MouseWheel += OnWheel; MouseLeftButtonDown += OnLeftDown; MouseLeftButtonUp += OnLeftUp; MouseMove += OnMove;
        // przesuwanie widoku: środkowy przycisk myszy (albo Spacja + LPM)
        MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle) { StartPan(e.GetPosition(this)); e.Handled = true; } };
        MouseUp += (s, e) => { if (e.ChangedButton == MouseButton.Middle && panFrom != null) { panFrom = null; ReleaseMouseCapture(); Cursor = null; e.Handled = true; } };
        MouseRightButtonUp += (s, e) => HitAndRaise(e);
    }

    bool OnPage(double x) => Page == null || (x >= Page.X0 - 1 && x <= Page.X1 + 1);
    bool OnPageNode(string nid) => OnPage(Lay.Nodes[nid].X);

    /// <summary>Stały stopień obrazu szczegółowego wybrany przez dyżurnego: 1 – 100 %, czyli 1 j. obrazu na 1 piksel monitora
    /// (obrazy projektuje się w pikselach ekranu, np. 1920 × 1080 j.), niezależnie od skalowania Windows i skali interfejsu (Ctrl +/−).
    /// null – obraz dopasowany do okna. Obraz poglądowy zawsze dopasowany. Kółko myszy zmienia widok doraźnie; zmiana strony,
    /// okna albo skali interfejsu wraca do wybranego stopnia.</summary>
    public double? StalaSkala;
    /// <summary>Zmieniło się powiększenie widoku (kółko, dopasowanie, stały stopień) – do napisu z procentem.</summary>
    public event Action SkalaZmieniona;
    /// <summary>Wielkość widoku, do której odnoszą się offX/offY – środek widoku po zmianie rozmiaru liczony od niej.</summary>
    double widokW, widokH;

    /// <summary>Piksele monitora na jednostkę rysowania tego widoku: skala interfejsu (LayoutTransform okna) × skalowanie Windows.</summary>
    double PxEkranu()
    {
        try
        {
            if (PresentationSource.FromVisual(this) is not { RootVisual: Visual root } src || root == this) return 1;
            var r = TransformToAncestor(root).TransformBounds(new Rect(0, 0, 100, 100));
            double k = r.Width / 100 * src.CompositionTarget.TransformToDevice.M11;
            return k > 0.01 ? k : 1;
        }
        catch (InvalidOperationException) { return 1; }
    }

    /// <summary>Powiększenie w procentach pikseli monitora (100 % – obraz w wielkości, w jakiej go zaprojektowano).</summary>
    public double ProcentEkranu => scale * PxEkranu() * 100;

    /// <summary>Ramka bieżącej strony [j.]: szerokość strony, w pionie od tytułu do najniższego toru z zapasem.</summary>
    (double x0, double x1, double y0, double y1) RamkaStrony()
    {
        var ys = Lay.Nodes.Values.Where(n => n.X >= Page.X0 && n.X < Page.X1).Select(n => n.Y).ToList();
        if (ys.Count == 0) ys = new() { 300, 900 };
        return (Page.X0, Page.X1, Math.Min(70, ys.Min() - 60), ys.Max() + 70);
    }

    /// <summary>Środek rysunku strony [j.] – tory strony i tytuł; strona bywa dużo szersza od rysunku, więc przy stałym stopniu
    /// na środku widoku staje rysunek, a nie róg strony.</summary>
    Point SrodekRysunku()
    {
        var (x0, x1, y0, y1) = RamkaStrony();
        var xs = Lay.Nodes.Values.Where(n => n.X >= Page.X0 && n.X < Page.X1).Select(n => n.X).ToList();
        return xs.Count == 0 ? new Point((x0 + x1) / 2, (y0 + y1) / 2) : new Point((xs.Min() + xs.Max()) / 2, (y0 + y1) / 2);
    }

    /// <summary>Nowa strona albo „Dopasuj”: cała strona w oknie, a przy stałym stopniu – ten stopień i środek rysunku strony na środku widoku.</summary>
    public void FitPage()
    {
        if (sim == null || Page == null || ActualWidth < 10) return;
        var (x0, x1, y0, y1) = RamkaStrony();
        if (StalaSkala is double k && !Overview)
        {
            scale = k / PxEkranu();
            var c = SrodekRysunku();
            offX = ActualWidth / 2 - c.X * scale; offY = ActualHeight / 2 - c.Y * scale;
        }
        else
        {
            scale = Math.Min(ActualWidth / (x1 - x0), ActualHeight / (y1 - y0));
            offX = (ActualWidth - (x1 - x0) * scale) / 2 - x0 * scale; offY = (ActualHeight - (y1 - y0) * scale) / 2 - y0 * scale;
        }
        widokW = ActualWidth; widokH = ActualHeight;
        InvalidateVisual(); SkalaZmieniona?.Invoke();
    }

    /// <summary>Wybór stopnia przez dyżurnego (null – dopasowany do okna). Powiększenie względem środka widoku; w osi, w której rysunek
    /// strony mieści się cały, rysunek wyśrodkowany (pomniejszenie nie zostawia obrazu przy krawędzi).</summary>
    public void UstawStalaSkale(double? k)
    {
        StalaSkala = k;
        if (k is not double kk || Overview || sim == null || Page == null || ActualWidth < 10 || scale <= 0) { FitPage(); return; }
        var (_, _, y0, y1) = RamkaStrony();
        var xs = Lay.Nodes.Values.Where(n => n.X >= Page.X0 && n.X < Page.X1).Select(n => n.X).DefaultIfEmpty(Page.X0).ToList();
        double x0 = xs.Min() - 40, x1 = xs.Max() + 40;
        var c = new Point((ActualWidth / 2 - offX) / scale, (ActualHeight / 2 - offY) / scale);
        var r = SrodekRysunku();
        scale = kk / PxEkranu();
        offX = ActualWidth / 2 - ((x1 - x0) * scale <= ActualWidth ? r.X : c.X) * scale;
        offY = ActualHeight / 2 - ((y1 - y0) * scale <= ActualHeight ? r.Y : c.Y) * scale;
        widokW = ActualWidth; widokH = ActualHeight;
        InvalidateVisual(); SkalaZmieniona?.Invoke();
    }

    /// <summary>Po zmianie wielkości okna, schowaniu dzienników albo zmianie skali interfejsu: bez stałego stopnia – dopasowanie jak dotąd;
    /// ze stałym – ten sam stopień w pikselach monitora, w środku widoku to samo miejsce obrazu (przesunięcie dyżurnego zostaje).</summary>
    public void OdswiezWidok()
    {
        if (StalaSkala is not double k || Overview || widokW < 10 || ActualWidth < 10) { FitPage(); return; }
        var c = new Point((widokW / 2 - offX) / scale, (widokH / 2 - offY) / scale);
        scale = k / PxEkranu();
        offX = ActualWidth / 2 - c.X * scale; offY = ActualHeight / 2 - c.Y * scale;
        widokW = ActualWidth; widokH = ActualHeight;
        InvalidateVisual(); SkalaZmieniona?.Invoke();
    }

    /// <summary>Cały plan (wszystkie węzły) w oknie – po autoukładzie planu.</summary>
    public void FitAll()
    {
        if (Lay == null || Lay.Nodes.Count == 0 || ActualWidth < 10) return;
        var ns = Lay.Nodes.Values.Where(n => n.X > Station.Hidden + 1).ToList(); if (ns.Count == 0) return;
        double x0 = ns.Min(n => n.X) - 40, x1 = ns.Max(n => n.X) + 40, y0 = ns.Min(n => n.Y) - 60, y1 = ns.Max(n => n.Y) + 60;
        scale = Math.Min(ActualWidth / (x1 - x0), ActualHeight / (y1 - y0));
        offX = (ActualWidth - (x1 - x0) * scale) / 2 - x0 * scale; offY = (ActualHeight - (y1 - y0) * scale) / 2 - y0 * scale;
        InvalidateVisual();
    }

    /// <summary>Najmniejsza skala: 0,2 albo mniej, gdy obraz (np. pulpit gry na kilka monitorów) nie mieści się w widoku przy 0,2 –
    /// zawsze da się pomniejszyć tak, żeby był widoczny cały obraz z zapasem.</summary>
    double MinSkala()
    {
        if (Page == null || ActualWidth < 10 || ActualHeight < 10) return 0.2;
        var ys = Lay?.Nodes.Values.Where(n => n.X >= Page.X0 && n.X < Page.X1).Select(n => n.Y).ToList();
        double h = ys is { Count: > 0 } ? Math.Max(ys.Max() + 70, 70) - Math.Min(70, ys.Min() - 60) : 1000;
        double cal = Math.Min(ActualWidth / Math.Max(1, Page.X1 - Page.X0), ActualHeight / Math.Max(1, h));
        return Math.Clamp(cal * 0.8, 0.02, 0.2);
    }

    Point S2W(Point p) => new((p.X - offX) / scale, (p.Y - offY) / scale);
    /// <summary>Punkt ekranu [jednostki kontrolki] → punkt rysunku (np. położenie tabliczki MOR).</summary>
    public Point NaRysunek(Point ekran) => S2W(ekran);
    /// <summary>Punkt rysunku → punkt ekranu; null – poza bieżącym obrazem albo obraz poglądowy.</summary>
    public Point? NaEkran(Point rys) => Page == null || !OnPage(rys.X) ? null : new Point(rys.X * scale + offX, rys.Y * scale + offY);
    /// <summary>Obraz przerysowany (także po przesunięciu i powiększeniu widoku) – do warstw nad obrazem.</summary>
    public event Action Narysowano;
    /// <summary>Widoczny fragment obrazu we współrzędnych układu.</summary>
    public Rect ViewWorld => new(S2W(new Point(0, 0)), S2W(new Point(ActualWidth, ActualHeight)));
    public void SetZoom(double s) { scale = s; }
    public void CenterOn(double x, double y) { offX = ActualWidth / 2 - x * scale; offY = ActualHeight / 2 - y * scale; widokW = ActualWidth; widokH = ActualHeight; InvalidateVisual(); }

    // ------------------------------------------------------------------ mysz
    Point? panFrom; Point panOff;
    void StartPan(Point p) { Focus(); panFrom = p; panOff = new Point(offX, offY); CaptureMouse(); Cursor = Cursors.SizeAll; }
    void OnWheel(object s, MouseWheelEventArgs e)
    {
        var p = e.GetPosition(this); var w = S2W(p);
        scale = Math.Clamp(scale * (e.Delta > 0 ? 1.15 : 1 / 1.15), MinSkala(), 6);
        offX = p.X - w.X * scale; offY = p.Y - w.Y * scale;
        widokW = ActualWidth; widokH = ActualHeight;
        InvalidateVisual(); SkalaZmieniona?.Invoke();
    }
    void OnLeftDown(object s, MouseButtonEventArgs e)
    {
        Focus();
        if (Keyboard.IsKeyDown(Key.Space)) { StartPan(e.GetPosition(this)); e.Handled = true; return; }
        dragFrom = e.GetPosition(this); dragOff = new Point(offX, offY); dragged = false; CaptureMouse();
    }
    void OnLeftUp(object s, MouseButtonEventArgs e)
    {
        ReleaseMouseCapture();
        if (panFrom != null) { panFrom = null; Cursor = null; return; }
        var was = dragged; dragFrom = null;
        if (!was && Overview) { var w = S2W(e.GetPosition(this)); var pg = Lay?.PageOfX(w.X); if (pg != null) OverviewClicked?.Invoke(pg.Id); return; }
        if (!was) HitAndRaise(e);
    }
    void OnMove(object s, MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (panFrom is Point pf)
        {
            if (e.MiddleButton == MouseButtonState.Pressed || e.LeftButton == MouseButtonState.Pressed) { offX = panOff.X + (p.X - pf.X); offY = panOff.Y + (p.Y - pf.Y); InvalidateVisual(); return; }
            panFrom = null; ReleaseMouseCapture(); Cursor = null;
        }
        if (dragFrom is Point f && e.LeftButton == MouseButtonState.Pressed)
        {
            if ((p - f).Length > 4) dragged = true;
            if (dragged) { offX = dragOff.X + (p.X - f.X); offY = dragOff.Y + (p.Y - f.Y); InvalidateVisual(); }
            return;
        }
        var hit = HitTest(S2W(p));
        var ht = TargetKey(hit.kind, hit.id);
        if (ht != HoverTarget && !HoverFixed) { HoverTarget = ht; InvalidateVisual(); }
        Hover?.Invoke(hit.kind == null ? "" : Describe(hit.kind, hit.id));
        Cursor = hit.kind == null ? Cursors.Arrow : Cursors.Hand;
    }

    /// <summary>Klucz możliwego końca przebiegu dla trafionego obiektu (semafor, trójkąt semafora wjazdowego, szlak, znacznik końca) albo null.</summary>
    public string TargetKey(string kind, string id)
    {
        if (kind == null || Targets.Count == 0 || Lay == null) return null;
        if (kind is "sig" or "te" && Targets.Contains(id)) return id;
        if (kind == "sig" && Lay.Signals.TryGetValue(id, out var sg) && Targets.Contains("blk:" + sg.Node)) return "blk:" + sg.Node;
        if (kind == "blk" && Lay.Blocks.TryGetValue(id, out var b))
            foreach (var en in b.Ends) if (en.EntrySig != null && Lay.Signals.TryGetValue(en.EntrySig, out var es) && Targets.Contains("blk:" + es.Node)) return "blk:" + es.Node;
        return null;
    }

    void HitAndRaise(MouseButtonEventArgs e)
    {
        var (kind, id) = HitTest(S2W(e.GetPosition(this)));
        switch (kind)
        {
            case null: EmptyClicked?.Invoke(e); break;
            case "post": PostClicked?.Invoke(id, e); break;
            case "prz": CrossingClicked?.Invoke(id, e); break;
            case "sig": SignalClicked?.Invoke(id, e); break;
            case "sw": SwitchClicked?.Invoke(id, e); break;
            case "sec": SectionClicked?.Invoke(id, e); break;
            case "blk": BlockClicked?.Invoke(id, e); break;
            case "bst": BlokStacyjnyClicked?.Invoke(id, e); break;
            case "wsk": WskaznikClicked?.Invoke(id, e); break;
            case "te": TrackEndClicked?.Invoke(id, e); break;
            case "der": DerailerClicked?.Invoke(id, e); break;
            case "link": LinkClicked?.Invoke(id, e); break;
        }
    }

    /// <summary>
    /// Miejsce obiektu na obrazie [jednostki kontrolki] – przy nim otwiera się menu obiektu MOR-1. Obiekt bez jednego punktu (odcinek,
    /// blokada stacyjna) – miejsce kliknięcia <paramref name="klik"/>, a gdy kliknięcia nad nim nie było, środek odcinka; null – nieznane.
    /// </summary>
    /// <summary>Ramka zaznaczonej zwrotnicy na ekranie [jednostki kontrolki] – menu MOR-1 przylega do jej rogu; null – styl bez własnej ramki.</summary>
    public Rect? RamkaZwrotnicyEkran(string num)
    {
        if (Lay is not Station L || num == null || !L.Switches.TryGetValue(num, out var sw) || !L.Nodes.TryGetValue(sw.Node, out var n) || !OnPage(n.X)) return null;
        bool minusDown = L.Edges[sw.Minus].Pts.Any(p => p.Y > n.Y + 1);
        if (Rys.RamkaZwrotnicy(n.X, n.Y, minusDown, L.Edges[sw.Minus].Pts.Any(p => p.X > n.X + 1)) is not Rect r) return null;
        return new Rect(r.X * scale + offX, r.Y * scale + offY, r.Width * scale, r.Height * scale);
    }
    /// <summary>Pole wskaźnika stacji na ekranie [jednostki kontrolki] – menu MOR-1 przylega do jego prawego dolnego rogu; null – poza obrazem.</summary>
    public Rect? PoleWskaznikaEkran(string id)
    {
        if (Lay is not Station L || !int.TryParse(id, out var i) || i < 0 || i >= L.Indicators.Count || !OnPage(L.Indicators[i].X)) return null;
        var w = L.Indicators[i]; var r = Rys.PoleWskaznika(w.Kind, w.X, w.Y, null);
        return new Rect(r.X * scale + offX, r.Y * scale + offY, r.Width * scale, r.Height * scale);
    }
    /// <summary>Indeks pierwszego wskaźnika danego rodzaju na bieżącym obrazie albo null.</summary>
    public string Wskaznik(string rodzaj) => Lay is Station L ? Enumerable.Range(0, L.Indicators.Count).Where(i => L.Indicators[i].Kind == rodzaj && OnPage(L.Indicators[i].X)).Select(i => i.ToString()).FirstOrDefault() : null;
    /// <summary>Skala obrazu [jednostki kontrolki na jednostkę rysunku].</summary>
    public double Skala => scale;
    public Point? Miejsce(string kind, string id, Point klik)
    {
        if (Lay is not Station L || id == null) return null;
        Point Ekran(double x, double y) => new(x * scale + offX, y * scale + offY);
        Point? Wezel(string n) => n != null && L.Nodes.TryGetValue(n, out var w) && OnPage(w.X) ? Ekran(w.X, w.Y) : null;
        var wk = S2W(klik);
        if (HitTest(wk) == (kind, id) && kind is not ("sig" or "sw" or "der"))
        {
            if (kind != "sec") return klik;
            // na osi toru: najbliższy punkt odcinka (ramka i menu nie zależą od tego, jak wysoko trafił kursor)
            Point? best = null; double bd = double.MaxValue;
            foreach (var ed in L.Edges.Values.Where(x => x.Sec == id && !x.Link))
                for (int i = 1; i < ed.Pts.Count; i++)
                {
                    var a = new Point(ed.Pts[i - 1].X, ed.Pts[i - 1].Y); var v = new Point(ed.Pts[i].X, ed.Pts[i].Y) - a;
                    double t = v.LengthSquared < 1e-9 ? 0 : Math.Clamp(((wk - a) * v) / v.LengthSquared, 0, 1);
                    var c = a + v * t; double dd = (c - wk).LengthSquared;
                    if (dd < bd) { bd = dd; best = c; }
                }
            return best is Point bp ? Ekran(bp.X, bp.Y) : klik;
        }
        switch (kind)
        {
            case "sig": return L.Signals.TryGetValue(id, out var s) ? Wezel(s.Node) : null;
            case "sw": return L.Switches.TryGetValue(id, out var z) ? Wezel(z.Node) : null;
            case "der": return L.Derailers.TryGetValue(id, out var d) ? Wezel(d.Node) : null;
            case "blk": return L.Blocks.TryGetValue(id, out var b) ? b.Ends.Select(x => Wezel(x.Boundary)).FirstOrDefault(x => x != null) : null;
            case "post": return L.Labels.Where(l => l.Anchor == "nastawnia" && l.Text == id && OnPage(l.X)).Select(l => (Point?)Ekran(l.X, l.Y)).FirstOrDefault();
            case "wsk": return int.TryParse(id, out var wi) && wi < L.Indicators.Count && OnPage(L.Indicators[wi].X) ? Ekran(L.Indicators[wi].X, L.Indicators[wi].Y) : null;
            case "prz": return L.Crossings.Where(c => c.Name == id && OnPage(c.X)).Select(c => (Point?)Ekran(c.X, c.Y0)).FirstOrDefault();
            case "sec":
                var e = L.Edges.Values.Where(x => x.Sec == id && !x.Link).OrderByDescending(x => x.Len).FirstOrDefault(); if (e == null) return null;
                var p = e.Pts[0]; var q = e.Pts[^1]; return OnPage((p.X + q.X) / 2) ? Ekran((p.X + q.X) / 2, (p.Y + q.Y) / 2) : null;
            default: return null;
        }
    }

    public (string kind, string id) HitTest(Point w)
    {
        if (sim == null || !OnPage(w.X)) return (null, null);
        var L = Lay; double r = 9;
        foreach (var s in L.Signals.Values)
        {
            if (s.Type is "odstepowy" or "to" or "sp" || L.HiddenSyms.Contains(s.Name)) continue;
            var n = L.Nodes[s.Node];
            if (!s.NoSignalMark && Math.Abs(w.X - (n.X - s.VDir * 4)) < 13 && Math.Abs(w.Y - n.Y) < 9) return ("sig", s.Name);
            if (s.Type == "wjazdowy" && Math.Abs(w.X - (n.X + s.VDir * 16)) < 8 && Math.Abs(w.Y - n.Y) < 9) return ("sig", s.Name);   // trójkąt końca przebiegu wyjazdowego
        }
        foreach (var sw in L.Switches.Values) { var n = L.Nodes[sw.Node]; if (Math.Abs(w.X - n.X) < r && Math.Abs(w.Y - n.Y) < r + 4) return ("sw", sw.Num); }
        foreach (var d in L.Derailers.Values) { var n = L.Nodes[d.Node]; if (L.HiddenSyms.Contains(d.Name)) continue; if (Math.Abs(w.X - n.X) < r && Math.Abs(w.Y - n.Y) < r + 4) return ("der", d.Name); }
        foreach (var b in L.Blocks.Values)
        {
            if (MidBlock(b)) { if (MidRect(b).Contains(w)) return ("blk", b.Id); continue; }
            for (int i = 0; i < b.Ends.Count; i++) if (OnPageNode(b.Ends[i].Boundary) && BlockRect(b, i).Contains(w)) return ("blk", b.Id);
        }
        if (TrafBlokStacyjny(w) is string bst) return ("bst", bst);
        foreach (var (nid, te) in L.TrackEnds) { var n = L.Nodes[nid]; if (L.HiddenSyms.Contains(nid)) continue; if (Math.Abs(w.X - n.X) < 14 && Math.Abs(w.Y - n.Y) < 16) return ("te", te.Id); }
        // ikona nastawni (polecenia stacji: SSS, OSSS, ZSS, OZSS, OSZ)
        foreach (var l in L.Labels) { double k = l.Size / 10; if (l.Anchor == "nastawnia" && OnPage(l.X) && Math.Abs(w.X - l.X) < 16 * k && w.Y > l.Y - 25 * k && w.Y < l.Y + 10 * k) return ("post", l.Text); }
        // wskaźniki stacji z menu (MOR-1): A / V – NN, oNN; StZal – Stój
        for (int i = 0; i < L.Indicators.Count; i++)
        {
            var wi = L.Indicators[i];
            if (wi.Kind is PulpitStyl.WskNapiecie or PulpitStyl.WskStZal && OnPage(wi.X) && Rys.PoleWskaznika(wi.Kind, wi.X, wi.Y, null).Contains(w)) return ("wsk", i.ToString());
        }
        // przejazd ze stanem (pulpit zdalny SimRail): linia przejazdu i jego kilometr
        if (Ind?.Crossings.Count > 0)
            foreach (var c in L.Crossings)
                if (OnPage(c.X) && Ind.Crossings.ContainsKey(c.Name ?? "") &&
                    (Math.Abs(w.X - c.X) < 6 && w.Y > c.Y0 - 16 && w.Y < c.Y1 + 16 || w.X > c.X && w.X < c.X + 8 + 6 * (c.Name?.Length ?? 0) && w.Y > c.Y0 - 14 && w.Y < c.Y0 + 2))
                    return ("prz", c.Name);
        foreach (var e in L.Edges.Values)
        {
            if (e.Link) continue;
            for (int i = 0; i < e.Pts.Count - 1; i++)
                if (DistSeg(w, e.Pts[i], e.Pts[i + 1]) < 5) return ("sec", e.Sec);
        }
        return (null, null);
    }
    static double DistSeg(Point p, (double X, double Y) a, (double X, double Y) b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
        double t = l2 == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2, 0, 1);
        return Math.Sqrt(Math.Pow(p.X - a.X - t * dx, 2) + Math.Pow(p.Y - a.Y - t * dy, 2));
    }

    /// <summary>Stan przejazdu słownie (pulpit zdalny SimRail).</summary>
    public static string StanPrzejazdu(string stan) => stan switch
    {
        "zamkniety" => "ZAMKNIĘTY", "zamykanie" => "zamykanie", "otwieranie" => "otwieranie", "otwarty" => "otwarty",
        "uszkodzony" => "USZKODZENIE", "nieznany" => "stan z gry nieznany (podgląd symbolu)", _ => "brak danych",
    };

    /// <summary>Usterki urządzenia w podpowiedzi (serwer SRK gry); bez usterki – nic.</summary>
    static string OpisUsterki(string u) => u == null ? "" : $", USTERKA: {u}";

    /// <summary>Ramka uszkodzenia wokół symbolu (Ie-104 § 9): system urządzenia uszkodzony – czerwona, ograniczone działanie – żółta.</summary>
    void RamkaUsterki(DrawingContext dc, string usterka, bool uszkodzony, Rect r)
    {
        if (usterka != null) dc.DrawRectangle(null, new Pen(uszkodzony ? Red : Yellow, 1.6), r);
    }

    /// <summary>
    /// Stan awaryjny posterunku (brak napięcia, sterowania, odłączony komputer zależności …): migające napisy w ramkach, jeden pod drugim.
    /// Wynik – miejsce następnego napisu.
    /// </summary>
    double StanAwaryjny(DrawingContext dc, double x, double y, IEnumerable<string> napisy, double dpi)
    {
        foreach (var n in napisy)
        {
            double w = n.Length * 5.5 * fontK + 12, h = 13 * fontK;                  // czcionka stałej szerokości, wielkość 9,5 × fontK
            var r = new Rect(x - w / 2, y - h / 2, w, h);
            dc.DrawRectangle(BlinkOn ? Red : Bg, new Pen(Red, 1.4), r);
            Text(dc, n, x, y, 9.5, White, true, dpi, MonoB);
            y += h + 4;
        }
        return y;
    }

    string Describe(string kind, string id)
    {
        var S = Ind; var L = Lay; if (S == null) return ""; var lbl = Station.Lbl(id);
        switch (kind)
        {
            case "sig":
            {
                var s = S.Sigs[id]; var d = L.Signals[id];
                var asp = s.Aspect switch { Aspect.Train => "zezwalający dla pociągu", Aspect.Shunt => "zezwalający dla manewru", Aspect.Sz => $"zastępczy ({Math.Max(0, s.SzLeft):0} s)", _ => "„Stój”" };
                var t = d.Type == "tm" ? "Tarcza manewrowa" : d.Type == "wjazdowy" ? "Semafor wjazdowy" : "Semafor";
                return $"{t} {lbl}: {asp}{(s.Closed ? ", zastopowany" : "")}{OpisUsterki(s.Usterka)}   ·  LPM: początek / koniec przebiegu i polecenia w panelu, Ctrl+LPM: punkt pośredni";
            }
            case "sw":
            {
                var w = S.Sws[id];
                return $"Zwrotnica {L.Switches[id].Label} (na bok {L.Switches[id].VBok:0} km/h{(L.Switches[id].VProsto > 0 ? $", na wprost {L.Switches[id].VProsto:0} km/h" : "")}): „{w.Pos}”{(w.Moving != null ? ", przestawianie" : "")}{(w.Lock != null ? ", utwierdzona" : "")}{(w.Flank ? ", zamknięta w ochronie bocznej" : "")}{(w.Stopped ? ", ZASTOPOWANA" : "")}{(w.Rozpr ? ", ROZPRUCIE" : "")}{(w.NoCtrl ? ", BRAK KONTROLI" : "")}   ·  LPM: polecenia w panelu, przy wybranym początku – punkt pośredni";
            }
            case "sec":
            {
                var s = S.Secs[id];
                var st = s.Fault switch { "usterka" => "zajęty (usterka)", "reset" => "wymagane potwierdzenie zerowania", "await" => "oczekiwanie na pierwszy przejazd", "occ" => "zajęty (usterka?)", _ => s.TrainOcc ? "zajęty" : "wolny" };
                var vs = L.Sections[id].Edges.Select(x => L.Edges[x]).Select(x => x.VMax > 0 ? x.VMax : 0).Where(x => x > 0).Distinct().ToList();
                return $"Odcinek {lbl} – {L.Sections[id].DetectionName}, posterunek {L.Posts.GetValueOrDefault((id.Contains(':') ? id[..id.IndexOf(':')] : "")) ?? "?"} ({L.Sections[id].Edges.Sum(x => L.Edges[x].Len):0} m{(vs.Count > 0 ? ", V " + string.Join("/", vs) + " km/h" : "")}): {st}{(s.LockType != null ? ", utwierdzony" : "")}{(s.Closed ? ", ZAMKNIĘTY" : "")}{OpisUsterki(s.Usterka)}   ·  LPM: polecenia w panelu";
            }
            case "blk":
            {
                var b = L.Blocks[id]; var bs = S.Blocks[id]; int e = EndIdxOnPage(b);
                var req = (bs.Req == null ? "" : bs.Req.EndIdx == e ? ", wysłano żądanie pozwolenia" : ", ŻĄDANIE POZWOLENIA od strony przeciwnej")
                          + (b.SemiAuto && bs.Pwl.Length > e && bs.Pwl[e] ? (b.Eap ? ", Pwl – po „Stój” na semaforze wyjazdowym szlak zablokuje się samoczynnie" : ", Pwl – po wyprawieniu pociągu daj Po") : "")
                          + (b.SemiAuto && bs.AwaitEnd == e ? (bs.KoReady.Length > e && bs.KoReady[e] ? ", wjazd stwierdzony – można dać Ko" : bs.DKo.Length > e && bs.DKo[e] ? ", dKo – przygotowany wjazd na Sz / rozkaz" : ", oczekuje na Ko") : "")
                          + OpisUsterki(bs.Usterka) + (bs.Info != null ? $" [{bs.Info}]" : "");
                return $"Szlak {id} – {b.TypeName} (LK{b.Line}, tor {b.Tor}, {b.Nbr}): {(b.NoBlock ? "bez blokady" : bs.NoData ? "brak danych" + (bs.Info?.StartsWith("gra", StringComparison.Ordinal) == true ? " – " + bs.Info : "") : bs.Dir == 0 ? "stan neutralny" : bs.Dir == b.Ends[e].Outward ? "kierunek WYJAZD" : "kierunek PRZYJAZD")}{req}{(bs.AwaitEnd != null ? ", ZABLOKOWANY – brak bloku końcowego" : "")}{(bs.StopEnd[e] ? ", wyjazd zamknięty" : "")}   ·  LPM: koniec przebiegu albo polecenia w panelu";
            }
            case "bst": return OpisBlokuStacyjnego(id);
            case "te": return $"Znacznik końca przebiegu manewrowego {Station.Lbl(id)}";
            case "der": return $"Wykolejnica {L.Derailers[id].Label}: {(S.Ders[id].On ? "założona" : "zdjęta")}{OpisUsterki(S.Ders[id].Usterka)}";
            case "prz":
            {
                var c = S.Crossings.GetValueOrDefault(id);
                return $"Przejazd {id}: {StanPrzejazdu(c?.Stan)}{(c?.Utwierdzony == true ? ", utwierdzony w przebiegu" : "")}{(c?.Info != null ? $" [{c.Info}]" : "")}   ·  LPM: polecenia w panelu (ZAMK, OTW)";
            }
        }
        return "";
    }

    /// <summary>Rzędne torów poziomych przecinanych przez linię przejazdu (przerwy w linii w stylach, które je mają).</summary>
    List<double> ToryPrzejazdu(CrossingDef c)
    {
        var r = new List<double>();
        foreach (var e in Lay.Edges.Values)
            for (int i = 0; i + 1 < e.Pts.Count; i++)
            {
                var a = e.Pts[i]; var b = e.Pts[i + 1];
                if (Math.Abs(a.Y - b.Y) < 0.5 && Math.Min(a.X, b.X) <= c.X && Math.Max(a.X, b.X) >= c.X && a.Y > c.Y0 && a.Y < c.Y1 && !r.Any(y => Math.Abs(y - a.Y) < 1)) r.Add(a.Y);
            }
        return r;
    }

    /// <summary>Koniec szlaku po stronie posterunku wyświetlanego obrazu.</summary>
    int EndIdxOnPage(BlockDef b)
    {
        for (int i = 0; i < b.Ends.Count; i++) if (Page != null && Page.Posts.Contains(b.Ends[i].Post)) return i;
        return 0;
    }

    /// <summary>Kierunek toru szlakowego od granicy (semafora wjazdowego) na zewnątrz stacji – wektor jednostkowy.</summary>
    Vector BlockAxis(BlockDef b, int endIdx)
    {
        var en = b.Ends[endIdx]; var L = Lay; var n = L.Nodes[en.Boundary];
        // najpierw tor szlaku wychodzący na zewnątrz (przed semaforem wjazdowym bywa ten sam obwód co za nim – wtedy strzałka trafiała na stronę stacji)
        var e = n.Edges.Select(x => L.Edges[x]).FirstOrDefault(x => b.SecsWE.Contains(x.Sec) && L.GeoX(x.Id, n.Id) == en.VOut)
            ?? n.Edges.Select(x => L.Edges[x]).FirstOrDefault(x => b.SecsWE.Contains(x.Sec)) ?? n.Edges.Select(x => L.Edges[x]).FirstOrDefault(x => L.GeoX(x.Id, n.Id) == en.VOut);
        return e != null ? Tangent(e, n.Id) : new Vector(en.VOut, 0);
    }

    /// <summary>Szlak wewnętrzny z obu końcami na wyświetlanym obrazie – jeden symbol blokady w połowie szlaku.</summary>
    // szlak wewnętrzny jak w SimRail / EbiScreen: strzałka przy każdym końcu (własne oznaczenie), obie wskazują ten sam kierunek
    public bool MidBlock(BlockDef b) => false;

    /// <summary>Środek szlaku (połowa długości torów szlakowych) i kierunek „na wschód” w tym miejscu.</summary>
    (Point P, Vector U) BlockMid(BlockDef b)
    {
        // łamana szlaku od granicy jednego posterunku do drugiego, punkt w połowie jej długości (na odcinku poziomym, jeśli to możliwe)
        var L = Lay; var pts = new List<Point>();
        string node = b.Ends[0].Boundary, from = null;
        for (int k = 0; k < 200; k++)
        {
            var next = L.Nodes[node].Edges.FirstOrDefault(x => x != from && b.SecsWE.Contains(L.Edges[x].Sec));
            if (next == null) break;
            var e = L.Edges[next]; var ep = e.Pts.Select(q => new Point(q.X, q.Y)).ToList(); if (e.A != node) ep.Reverse();
            if (pts.Count > 0) ep.RemoveAt(0);
            pts.AddRange(ep); from = next; node = L.Other(next, node);
        }
        if (pts.Count < 2) { var n0 = L.Nodes[b.Ends[0].Boundary]; return (new Point(n0.X, n0.Y), new Vector(1, 0)); }
        double total = 0; for (int i = 0; i < pts.Count - 1; i++) total += (pts[i + 1] - pts[i]).Length;
        // najdłuższy odcinek poziomy najbliżej połowy łamanej
        double acc = 0, best = double.MaxValue; Point bp = pts[0]; Vector bu = new(1, 0);
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var v = pts[i + 1] - pts[i]; var len = v.Length;
            if (len > 40 && Math.Abs(v.Y) < 0.5)
            {
                // punkt możliwie blisko połowy szlaku, z dala od styków (granica odstępów – opis sygnalizatora SBL)
                double m = Math.Min(45, len / 2), t = Math.Clamp(total / 2 - acc, m, len - m), dist = Math.Abs(acc + t - total / 2);
                if (dist < best - 0.5) { best = dist; bp = pts[i] + v * (t / len); bu = v / len; }
            }
            acc += len;
        }
        if (best == double.MaxValue) { bp = pts[pts.Count / 2]; bu = new Vector(1, 0); }
        if (bu.X < 0) bu = -bu;
        return (bp, bu);
    }

    Rect MidRect(BlockDef b) { var (p, u) = BlockMid(b); var r = new Rect(p - u * 18, p + u * 18); r.Inflate(6, 8); r.Union(new Point(r.X, p.Y - 22)); return r; }

    /// <summary>Symbol blokady szlaku wewnętrznego: jedna strzałka w osi toru w połowie szlaku, grot w kierunku jazdy.</summary>
    void DrawBlockMid(DrawingContext dc, BlockDef b, double dpi)
    {
        var S = Ind; var bs = S.Blocks[b.Id]; var (mp, u) = BlockMid(b);
        Brush sa = Grey, sb = Grey; int arrowDir;
        bool closed = bs.StopEnd[0] || bs.StopEnd[1];
        if (bs.AzkUntil != null) { arrowDir = bs.AzkDir; sa = sb = BlinkOn ? Red : Bg; }
        else if (bs.Req != null) { arrowDir = b.Ends[bs.Req.EndIdx >= 0 ? bs.Req.EndIdx : 0].Outward; sa = BlinkOn ? Yellow : Bg; sb = Yellow; }
        else if (bs.Dir == 0) arrowDir = 0;
        else { arrowDir = bs.Dir; sa = sb = Yellow; if (bs.ReleaseUntil != null) sb = BlinkOn ? Yellow : Bg; if (closed) sa = sb = Magenta; }
        // pulpit zdalny SimRail: czerwień grota / trzonu jak w grze (pociąg na szlaku, zajęty odstęp …)
        if (arrowDir != 0 && bs.AzkUntil == null) { if (bs.TrzonGry == "e50000") sb = Red; if (bs.GrotGry == "e50000" && sa != Dim) sa = Red; }
        if (bs.NoData) { arrowDir = 0; sa = sb = White; }
        else if (b.NoBlock) { arrowDir = 0; sa = sb = Dim; }
        else if (b.OneWay && bs.AzkUntil == null) { arrowDir = b.DefDir; if (sa == Grey) sa = sb = White; }
        if (b.SemiAuto && !bs.NoData) TypCBarwy(b, bs, arrowDir, ref sa, ref sb);
        else if (bs.AwaitEnd != null) { sb = Red; if (!b.SecsWE.Any(S.SecOcc) && !BlinkOn) sb = Dim; if (sa == Grey || sa == White) sa = Red; }
        // kierunek blokady (wg toru A→B) → zwrot strzałki na rysunku (oś u w prawo)
        if (b.Ends.Count > 0) arrowDir *= b.Ends[0].VOut * b.Ends[0].Outward;
        Point P(double d) => mp + u * d;
        dc.DrawLine(new Pen(Bg, 9), P(-18), P(18));
        void Head(double at, int toward, Brush c)
        {
            var tip = P(at); var back = P(at - toward * 10); var nrm = new Vector(-u.Y, u.X) * 6.5;
            var g = new StreamGeometry();
            using (var ctx = g.Open()) { ctx.BeginFigure(tip, true, true); ctx.LineTo(back + nrm, true, false); ctx.LineTo(back - nrm, true, false); }
            g.Freeze(); dc.DrawGeometry(c, null, g);
        }
        var shaft = new Pen(sb, 6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        // grot „a” i trzon „b” rozdzielone przerwą 2 j. (Ie-104 § 8 pkt 16–19, rysunki Ie-20 zał.)
        if (arrowDir == 0) { var nc = bs.NoData ? White : Grey; dc.DrawLine(new Pen(nc, 6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, P(-4), P(4)); Head(16, 1, nc); Head(-16, -1, nc); }
        else if (arrowDir > 0) { dc.DrawLine(shaft, P(-16), P(4)); Head(16, 1, sa); }
        else { dc.DrawLine(shaft, P(-4), P(16)); Head(-16, -1, sa); }
        // pulpit LCS (lcs_polacz.py): szlak „WPN:szB” – na rysunku sam napis szlaku („szB”)
        Text(dc, string.IsNullOrEmpty(b.Label) ? Station.Lbl(b.Id) : b.Label, mp.X, mp.Y - 14, 10, SigName, true, dpi, Mono);
        if (LampkaTor(b)) { var gp = P(arrowDir * 10); dc.DrawRectangle(Green, null, new Rect(gp.X - 6, mp.Y - 25, 12, 3)); }   // nad grotem
        if (closed && BlinkOn) { dc.DrawRectangle(Red, null, new Rect(mp.X + 16, mp.Y + 8, 24, 9)); Text(dc, "STOP", mp.X + 28, mp.Y + 12.5, 6.5, White, true, dpi, MonoB); }
        var rc = MidRect(b);
        if (S.Pending?.Targets.Contains(b.Id) == true) dc.DrawRectangle(null, new Pen(Orange, 2), rc);
    }

    /// <summary>Obszar symbolu blokady przy danym końcu (strzałka w osi toru za semaforem wjazdowym i oznaczenie szlaku nad nią).</summary>
    Rect BlockRect(BlockDef b, int endIdx)
    {
        var bn = BlockBase(b, endIdx); var u = BlockAxis(b, endIdx);
        if (Rys.StrzalkaNadTorem) return Rys.PoleStrzalki(new Point(bn.X + u.X * 30, bn.Y + u.Y * 30));
        var p0 = new Point(bn.X + u.X * 14, bn.Y + u.Y * 14); var p1 = new Point(bn.X + u.X * 46, bn.Y + u.Y * 46);
        var r = new Rect(p0, p1); r.Inflate(4, 6); r.Union(new Point(r.X, bn.Y - 22));
        return r;
    }

    /// <summary>Punkt odniesienia strzałki blokady: granica (węzeł semafora wjazdowego) albo – gdy strzałkę postawiono w edytorze
    /// zobrazowania – punkt 30 j. przed jej środkiem (środek strzałki leży 30 j. od granicy, d0..d1 = 14..46).</summary>
    Point BlockBase(BlockDef b, int endIdx)
    {
        var en = b.Ends[endIdx]; var u = BlockAxis(b, endIdx);
        if (en.MarkX is double mx && en.MarkY is double my) return new Point(mx - u.X * 30, my - u.Y * 30);
        var n = Lay.Nodes[en.Boundary]; return new Point(n.X, n.Y);
    }

    /// <summary>Napisy łączników obrazów widoczne na bieżącym obrazie: prostokąt przy końcu toru i identyfikator obrazu docelowego.</summary>
    List<(Rect R, string Page)> LinkTags() => LinkTagsDir().Select(x => (x.R, x.Page)).ToList();
    List<(Rect R, string Page, int D)> LinkTagsDir()
    {
        var res = new List<(Rect, string, int)>();
        if (sim == null || Page == null) return res;
        var L = Lay;
        foreach (var e in L.Edges.Values.Where(x => x.Link))
            foreach (var (here, there) in new[] { (e.A, e.B), (e.B, e.A) })
            {
                if (!OnPageNode(here) || OnPageNode(there)) continue;
                var n = L.Nodes[here]; var tp = L.PageOfNode(there);
                int d = Math.Sign(L.Nodes[there].X - n.X); if (d == 0) d = 1;
                double w = Math.Max(60, (tp.Name.Length + 2) * 5.6);
                // nad końcem toru, od strony obrazu (żeby nie wychodził poza jego krawędź)
                res.Add((new Rect(d > 0 ? n.X - w : n.X, n.Y - 24, w, 14), tp.Id, d));
            }
        return res;
    }

    /// <summary>
    /// Okno numeru pociągu dla szlaku (wzór GrM, decyzja właściciela 2026-10-22): pociąg w odstępie szlaku – czerwone pole „odstęp-numer pociągu”
    /// (numer odstępu – nazwa semafora odstępowego przy tym odstępie); szlak wolny – szare puste pole. Tylko gdy posterunek ma PIP.
    /// </summary>
    void DrawTrainField(DrawingContext dc, (string Block, double X, double Y, double W, double H) tf, double dpi)
    {
        if (!Lay.Blocks.TryGetValue(tf.Block, out var b) || b.SecsWE.Count == 0 || !b.SecsWE.Any(Lay.Pip)) return;
        var S = Ind; var r = new Rect(tf.X, tf.Y, tf.W, tf.H);
        var sec = b.SecsWE.FirstOrDefault(S.SecOcc);
        if (sec == null) { dc.DrawRectangle(Rys.PolePociagu, new Pen(White, 1.2), r); return; }
        var nodes = Lay.Edges.Values.Where(e => e.Sec == sec).SelectMany(e => new[] { e.A, e.B }).ToHashSet();
        var lab = Lay.Signals.Values.Where(s => s.Type == "odstepowy" && s.Szlak == b.Id && nodes.Contains(s.Node) && !string.IsNullOrEmpty(s.Label)).Select(s => s.Label).FirstOrDefault();
        var tr = S.Windows.TryGetValue(sec, out var trs) && trs.Count > 0 ? trs[0] : null;
        dc.DrawRectangle(Red, null, r);
        Text(dc, lab != null && tr != null ? $"{lab}-{tr}" : tr ?? lab ?? "", r.X + r.Width / 2, r.Y + r.Height / 2, 11, White, true, dpi, MonoB);
    }

    /// <summary>
    /// Powtórzenie stanu urządzenia (prośba właściciela 2026-12-09): symbol obiektu w barwie jego stanu – sygnalizator (np. semafor wjazdowy
    /// stacji sąsiedniej – pusty trójkąt jak WJ / WY na pulpicie z gry), zwrotnica (znak położenia), odcinek i szlak (kreska w barwie zajętości),
    /// wykolejnica; nie przyjmuje poleceń. Brak danych o obiekcie – biały.
    /// </summary>
    void DrawRepeater(DrawingContext dc, RepeaterDef r, double dpi)
    {
        var S = Ind; double cx = r.X, cy = r.Y; int d = r.Dir;
        var bg = Bg;
        switch (r.Kind)
        {
            case "signal":
                {
                    // obiekt układu albo obiekt gry „gra:ID” (pulpit zdalny SimRail – bez definicji sygnalizatora w układzie)
                    var s = Lay.Signals.GetValueOrDefault(r.Obj); var st = S.Sigs.GetValueOrDefault(r.Obj);
                    if (s == null && !r.Obj.StartsWith(RepeaterDef.Gra, StringComparison.Ordinal)) break;
                    // jak powtarzacze WJ / WY na pulpicie z gry (Łazy): pusty trójkąt; zielony – sygnał zezwalający, żółty – manewrowy,
                    // czerwony – przebieg od / do semafora bez sygnału zezwalającego, szary – spoczynek, biały – brak danych
                    if (st != null && s?.Type is "to" or "sp" && s.Repeats != null && S.Sigs.TryGetValue(s.Repeats, out var m)) st = m;
                    Brush pc = st == null || st.NoData ? White : st.Aspect == Aspect.Train ? Green : st.Aspect == Aspect.Shunt ? Yellow
                        : st.Aspect == Aspect.Sz ? (BlinkOn ? White : Grey) : st.Route != null || st.RouteEnd != null ? Red : Grey;
                    // barwa symbolu z pulpitu gry (szary / czerwony – przebieg do semafora bez sygnału / zielony) – jak powtarzacz WJ / WY
                    if (st != null && !st.NoData && st.Aspect != Aspect.Train && st.BarwaGry is { Length: 6 } bg6 && int.TryParse(bg6, System.Globalization.NumberStyles.HexNumber, null, out var bv))
                    {
                        int br = bv >> 16 & 0xff, bgn = bv >> 8 & 0xff;
                        pc = bgn >= 0x80 && br < 0x60 ? Green : br >= 0xa0 && bgn < 0x60 ? Red : Grey;
                    }
                    dc.DrawRectangle(bg, null, new Rect(cx - 9, cy - 4, 18, 8));     // przerwa w torze pod symbolem (powtórzenie na torze)
                    Rys.Powtarzacz(dc, cx, cy, d, pc, true);
                    break;
                }
            case "switch":
                {
                    // położenie „+” / „−” w barwie stanu (Ie-104 § 8 pkt 2): brak danych – biały, przekładanie – miga, rozprucie – czerwony migający,
                    // brak kontroli – biały migający, utwierdzona / w ochronie – żółty, zastopowana – różowy, miejscowa – turkusowy
                    var w = S.Sws.GetValueOrDefault(r.Obj);
                    Brush c = w == null || w.NoData ? White : w.Rozpr ? (BlinkOn ? Red : null) : w.NoCtrl ? (BlinkOn ? White : null) : w.Moving != null ? (BlinkOn ? Grey : null)
                        : w.Lock != null || w.Flank ? Yellow : w.Stopped ? Magenta : w.Local ? Cyan : Grey;
                    if (c != null) Text(dc, w == null || w.NoData ? "?" : w.Moving != null ? (w.Moving.Target == "-" ? "−" : "+") : w.Pos == "-" ? "−" : "+", cx, cy, 13, c, true, dpi, Mono);
                    break;
                }
            case "derailer":
                {
                    var st = S.Ders.GetValueOrDefault(r.Obj);
                    Brush c = st == null || st.NoData ? White : st.Rozpr ? (BlinkOn ? Red : null) : st.NoCtrl ? (BlinkOn ? White : null) : st.MovingTo != null ? null
                        : st.Lock != null || st.Flank ? Yellow : st.Stopped ? Magenta : st.Local ? Cyan : st.On ? Grey : Dim;
                    if (c != null) Rys.Wykolejnica(dc, cx, cy, c);
                    break;
                }
            case "section":
                {
                    var c = S.Secs.ContainsKey(r.Obj) ? SecBrush(r.Obj) : White;
                    dc.DrawLine(new Pen(c, Rys.Tor), new Point(cx - 11, cy), new Point(cx + 11, cy));
                    break;
                }
            case "block":
                {
                    // szlak: zajęty – czerwony, wolny – szary; kierunek blokady – grot w stronę pociągu na powtórzeniu (Dir zgodny z zwrotem powtórzenia)
                    var b = S.Blocks.GetValueOrDefault(r.Obj);
                    var c = b == null || b.NoData ? White : b.TrainOn ? Red : Grey;
                    dc.DrawLine(new Pen(c, Rys.Tor), new Point(cx - 11, cy), new Point(cx + 11, cy));
                    break;
                }
        }
        if (!string.IsNullOrEmpty(r.Label)) Text(dc, r.Label, r.Lx, r.Ly, 8, SigName, true, dpi, Mono);
    }


    /// <summary>
    /// Lampka TOR (Ie-104 § 8 pkt 16–17 lit. d, Ie-20 zał. pkt 14–15 rys. 4): tylko blokada samoczynna; zielona, gdy kierunek jest ustawiony,
    /// szlak niezajęty, sygnalizatory odstępowe „wolna droga” (brak przebiegu na szlak) – można zmienić kierunek. W stanie neutralnym,
    /// przy żądaniu, AZK i zwalnianiu – ciemna. Półsamoczynne (Eap, C) lampki TOR nie mają – ich zielony prostokąt to Ko (<see cref="KoBarwa"/>).
    /// Gaśnie też przy przebiegu wyjazdowym na szlak ze stacji sąsiedniej (właściciel 2026-12-16): szlak wewnętrzny – przebieg drugiej
    /// stacji LCS kończy się na tym szlaku; gra – „sygnał wyjazdowy u sąsiada”; sąsiad spoza LCS – pociąg na jego części szlaku (TrainOn).
    /// </summary>
    bool LampkaTor(BlockDef b)
    {
        var bs = Ind.Blocks[b.Id];
        return !b.NoBlock && !b.SemiAuto && !Ind.NoLink && !bs.NoData && !bs.BezStanu && bs.Dir != 0 && bs.Req == null && bs.AzkUntil == null
            && bs.ReleaseUntil == null && bs.AwaitEnd == null && !bs.TrainOn && !bs.WyjazdSasiada
            && !b.SecsWE.Any(Ind.SecOcc) && !Ind.Routes.Values.Any(r => r.End == b.Id);
    }

    /// <summary>
    /// Symbol Ko/dKo blokady półsamoczynnej (Ie-104 § 8 pkt 18–19 lit. d) na końcu <paramref name="ei"/>: w stanie podstawowym niewidoczny (null);
    /// zielony – stwierdzony wjazd pociągu (ZPG, można dać Ko); żółty migający – przygotowany wjazd na sygnał zastępczy / rozkaz pisemny (dKo).
    /// </summary>
    Brush KoBarwa(BlockInd bs, int ei) => bs.AwaitEnd != ei ? null
        : bs.KoReady.Length > ei && bs.KoReady[ei] ? Green
        : bs.DKo.Length > ei && bs.DKo[ei] ? (BlinkOn ? Yellow : null) : null;

    bool BlinkOn => (Environment.TickCount64 / 500) % 2 == 0;

    /// <summary>Stanowisko, na którym rysowany jest obraz (status obsługi posterunku).</summary>
    public string DeskId;

    /// <summary>
    /// Status obsługi posterunku – barwa nazwy (Ie-104 § 8 ust. 22): brak informacji – biały, nieobsadzony – czerwony migający,
    /// obsługiwany przez inne stanowisko – szary (po ZPO – szary migający), obsługiwany z tego stanowiska – żółty
    /// (żądanie przejęcia innego stanowiska – żółty migający). Bez obszarów sterowania (pulpit zdalny SimRail) – jak dotąd.
    /// </summary>
    Brush StatusObslugi(string etykieta)
    {
        var I = Ind; var L = sim?.L;
        if (I == null || L == null || Geometry != null || I.Control.Count == 0) return Dim2;
        var post = PosterunekEtykiety(etykieta);
        if (post == null) return Dim2;
        if (I.NoLink || I.PostyBezDanych.Contains(post)) return White;
        if (I.Posty.GetValueOrDefault(post)?.BrakPolecen == true) return Szary;                        // § 8 pkt 26 – pełna informacja, poleceń nie można wydać
        var owner = I.Control.GetValueOrDefault(post);
        if (owner == null || !I.Desks.Any(d => d.Id == owner)) return BlinkOn ? Red : Bg;
        if (owner == DeskId) return I.ControlReqs.Any(r => r.Post == post && r.To == DeskId) && !BlinkOn ? Bg : Yellow;
        return I.ControlReqs.Any(r => r.Post == post && r.From == DeskId) && !BlinkOn ? Bg : Szary;   // § 8 pkt 26 lit. c, d – szary (191)
    }

    /// <summary>Posterunek z napisu przy ikonie nastawni (kod, nazwa albo skrót); jeden posterunek na obrazie – ten.</summary>
    string PosterunekEtykiety(string etykieta)
    {
        var L = sim?.L; if (L == null) return null;
        var f = SystemNadrzedny.Fold(etykieta ?? "");
        return L.Posts.Keys.FirstOrDefault(k => SystemNadrzedny.Fold(k) == f || SystemNadrzedny.Fold(L.Posts[k] ?? "") == f || SystemNadrzedny.Fold(Simulator.PostShort(L, k)) == f)
            ?? (Page?.Posts.Count == 1 ? Page.Posts[0] : null);
    }

    // ------------------------------------------------------------------ rysowanie
    protected override void OnRender(DrawingContext dc)
    {
        I = sim?.Receive();                                    // telegram stanu z komputera zależności
        Narysowano?.Invoke();
        var bgBrush = TloSz || I?.Pending?.Code == "SZ" ? BgSz : Bg;   // Ie-104 § 4 ust. 18 – przekolorowanie tła przed sygnałem zastępczym
        dc.DrawRectangle(bgBrush, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (sim == null || Page == null || I == null || Lay == null) return;
        var S = I; var L = Lay;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, offX, offY));
        // przycięcie do strony w poziomie; w pionie cała wysokość obrazu (pulpit gry na kilka monitorów ma kilka tysięcy j.)
        dc.PushClip(new RectangleGeometry(new Rect(Page.X0, -100, Page.X1 - Page.X0, Math.Max(1400, L.Height + 300))));
        fontK = Rys.LiteryZObrazem ? 1 : Math.Clamp(0.95 / scale, 0.9, 1.7) * TekstK;
        torW = Math.Max(Rys.Tor, MinTorPx / scale);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double cxPage = (Page.X0 + Page.X1) / 2;
        try
        {

        // napis stacji – miejsce z edytora zobrazowania („title”), domyślnie na środku u góry; wiersz dyżurnego 30 j. wyżej
        double tx = Page.TitleX ?? cxPage, ty = Page.TitleY ?? 118;
        if (Rys.RozmiarDyzurnego > 0) Text(dc, $"Dyżurny ruchu: {S.User?.Name ?? "–"}", tx, ty - 30, Rys.RozmiarDyzurnego, Dim2, true, dpi, Mono);
        // nazwę pokazuje wskaźnik stacji z kreską życia (MOR-1) – wtedy bez drugiego napisu
        if (!L.Indicators.Any(w => w.Kind == "nazwa" && OnPage(w.X)))
            Text(dc, Rys.NazwaObrazu(Page.Name), tx, ty, Rys.RozmiarNazwy, Rys.BarwaNazwy, true, dpi, Mono);
        if (Rys.OknaPociagow) DrawControlSymbol(dc, Page.X1 - 120, 80);

        foreach (var p in L.Platforms.Where(p => OnPage(p.X)))
        {
            var pr = new Rect(p.X, p.Y, p.W, p.H); var po = Rys.OpisPeronu(pr, p.Odmiana);
            Rys.Peron(dc, pr, p.Odmiana);
            Text(dc, p.Name, po.X, po.Y, Rys.RozmiarPeronu, Label, true, dpi, Mono);
        }
        var postyZIkona = new HashSet<string>();
        foreach (var l in L.Labels.Where(l => OnPage(l.X)))
        {
            if (l.Anchor == "nastawnia")
            {
                // nastawnia: ikona i skrót posterunku w cudzysłowie, w skali z edytora zobrazowania (wysokość liter / 10)
                double k = l.Size / 10;
                Rys.Nastawnia(dc, l.X, l.Y, k, Dim2);
                if (Rys.SkrotNastawni) Text(dc, "„" + l.Text + "”", l.X, l.Y + 3 * k, l.Size, StatusObslugi(l.Text), true, dpi, Mono);
                if (SelObj == "post:" + l.Text) RamkaOb(dc, Rys.SkrotNastawni ? new Rect(l.X - 17 * k, l.Y - 26 * k, 34 * k, 41 * k) : Rys.NastawniaObrys(l.X, l.Y, k, 0));
                if (S.Posty.Count > 0 && PosterunekEtykiety(l.Text) is string pn && postyZIkona.Add(pn) && S.Posty.TryGetValue(pn, out var awaria))
                    StanAwaryjny(dc, l.X, l.Y + 3 * k + (l.Size * 0.6 + 8) * fontK, awaria.Napisy, dpi);
                continue;
            }
            Text(dc, l.Text, l.X, l.Y, l.Size, Rys.BarwaNapisu, l.Anchor == "middle", dpi, Mono, l.Anchor == "end");
        }
        // wskaźniki stacji z edytora zobrazowania (nazwa z kreską życia, A / V, StZal, licznik, wzorzec barw)
        foreach (var w in L.Indicators.Where(w => OnPage(w.X)))
        {
            var post = w.Post ?? Page.Posts.FirstOrDefault();
            bool bezDanych = S.NoLink || S.Zycie < 0 || post != null && S.PostyBezDanych.Contains(post);
            int przest = S.Sws.Count(kv => kv.Value.Moving != null && L.Switches.TryGetValue(kv.Key, out var sd) && L.Nodes.TryGetValue(sd.Node, out var sn) && (post == null || sn.Post == post));
            var stw = new StanWskaznika(post == null ? "" : L.Posts.GetValueOrDefault(post) ?? post, bezDanych ? -1 : (int)(S.Zycie % 4), S.Power.NN, przest > 0, S.LicznikSpecjalnych, w.Max > 0 && przest >= w.Max);
            Rys.WskaznikStacji(dc, w.Kind, w.X, w.Y, stw, (tt, tp, th, tb, ts) => Text(dc, tt, tp.X, tp.Y, th / fontK, tb, ts, dpi, Mono));     // napis w ramce wskaźnika – bez powiększania opisów (fontK), rośnie z obrazem
        }
        // posterunek bez ikony nastawni na tym obrazie – stan awaryjny pod napisem stacji
        double yAw = ty + 24;
        foreach (var (pk, aw) in S.Posty.Where(kv => Geometry == null && Page.Posts.Contains(kv.Key) && !postyZIkona.Contains(kv.Key)))
        {
            yAw = StanAwaryjny(dc, tx, yAw, aw.Napisy.Select(n => Page.Posts.Count > 1 ? $"{sim.L.Posts.GetValueOrDefault(pk) ?? pk}: {n}" : n), dpi);
        }
        // linie i chlebki z edytora zobrazowania (bez znaczenia ruchowego)
        foreach (var ln in L.Lines.Where(l => l.Pts.Any(q => OnPage(q.X))))
            PulpitGeometria.Linia(dc, ln.Pts.Select(q => new Point(q.X, q.Y)).ToList(), Rys.PioroLinii(ln.Dashed));
        foreach (var cb in L.Domes.Where(c => OnPage(c.X)))
        {
            Rys.Chlebek(dc, cb.X, cb.Y, cb.Dir, Rys.Label);
            if (cb.Text.Length > 0) Text(dc, cb.Text, cb.Tx, cb.Ty, Rys.RozmiarChlebka, Rys.TmName, true, dpi, Mono);
        }
        var dash = new Pen(Grey, Rys.TorPrzerywany) { DashStyle = Rys.KreskiBezKontroli };
        foreach (var d in L.Dashed.Where(d => OnPage(d.X0))) dc.DrawLine(dash, new Point(d.X0, d.Y), new Point(d.X1, d.Y));
        foreach (var c in L.Crossings.Where(c => OnPage(c.X)))
        {
            // stan przejazdu ze źródła wg Ie-104 § 13 (i jak pulpit gry, P0 2026-11-21): brak danych – biały, otwarty – różowy,
            // stan pośredni rogatek – różowy migający (gra: różowy ⇄ zgaszony), zamknięty – szary, utwierdzony w przebiegu – rogatki
            // („3a”) żółte przy szarej linii; uszkodzony – czerwony na przemian z białym (§ 14, awaria SSP); bez stanu – barwa rysunku
            var ci = S.Crossings.GetValueOrDefault(c.Name ?? "");
            Brush cb = Rys.BarwaPrzejazdu(c.Kind, ci?.Stan, ci != null, BlinkOn);
            Brush konce = ci is { Utwierdzony: true, Stan: "zamkniety" } ? Yellow : null;
            Rys.Przejazd(dc, c.X, c.Y0, c.Y1, c.Kind, cb, konce, ToryPrzejazdu(c));
            foreach (var (tt, tp, tr, ts) in Rys.NapisyPrzejazdu(c.X, c.Y0, c.Name, c.Km, c.Kind)) Text(dc, tt, tp.X, tp.Y, tr, Rys.BarwaNapisuPrzejazdu(ci != null, cb), ts, dpi, Mono);
            if (SelObj == "prz:" + c.Name) RamkaOb(dc, new Rect(c.X - 9, c.Y0 - 18, 18 + 6 * (c.Name?.Length ?? 0), c.Y1 - c.Y0 + 36));
        }

        // tory
        var secCache = new Dictionary<string, Brush>();
        var pend = S.Pending?.Targets ?? new List<string>();
        var znaczone = ZnaczoneTory();
        // nieczynne odgałęzienie zwrotnicy – szare na całej długości łącznika (ukos – pion – ukos), do następnej zwrotnicy
        var deadLeg = new HashSet<string>();
        foreach (var (sw, def) in L.Switches)
            {
                var w = S.Sws[sw]; if (w.Moving != null || w.NoCtrl) continue;
                var leg = w.Pos == "+" ? def.Minus : def.Plus; if (leg == null) continue;
                string cur = def.Node, eid = leg;
                for (int g = 0; g < 40 && eid != null; g++)
                {
                    if (!L.Edges.TryGetValue(eid, out var ce) || ce.Link) break;
                    if (g > 0) deadLeg.Add(eid);
                    var o = L.Other(eid, cur); var on = L.Nodes[o];
                    if (on.Switch != null || on.Edges.Count != 2 || on.Signals.Count > 0) break;
                    eid = on.Edges.FirstOrDefault(x => x != eid); cur = o;
                }
            }
        // ułożone odgałęzienie zwrotnicy (pulpit zdalny SimRail: przebieg z gry biegnie przez iglicę i to odgałęzienie – położenie wynika
        // z przebiegu, nawet gdy gra podaje dla zwrotnicy NoDir albo położenie wg własnej geometrii, Koluszki 127 przy przebiegu 97 → L1)
        bool Czynne(string swn, string eid)
        {
            var def = L.Switches[swn]; var w = S.Sws[swn];
            bool a = w.Moving == null && !w.NoCtrl && w.Pos == (def.Plus == eid ? "+" : "-");
            // droga z gry dociąga ramię tylko przy zwrotnicy w spoczynku – w trakcie przestawiania (2026-12-07) obie gałęzie odcięte
            if (!a && w.Moving == null && S.Routes.TryGetValue("simrail", out var dg) && dg.Edges.Contains(eid) && dg.Edges.Contains(def.Tip)
                && !dg.Edges.Contains(def.Plus == eid ? def.Minus : def.Plus)) a = true;
            return a;
        }
        // tor, w który ten tor przechodzi w węźle bez przerwy (na rozjeździe: iglica ↔ ułożone odgałęzienie)
        string Sasiad(Edge e, string node)
        {
            var n = L.Nodes[node];
            if (n.Switch != null)
            {
                var def = L.Switches[n.Switch];
                if (e.Id == def.Tip) return Czynne(n.Switch, def.Plus) ? def.Plus : Czynne(n.Switch, def.Minus) ? def.Minus : null;
                return (e.Id == def.Plus || e.Id == def.Minus) && Czynne(n.Switch, e.Id) ? def.Tip : null;
            }
            var o = n.Edges.Where(x => x != e.Id && !L.Edges[x].Link).ToList();
            return o.Count == 1 ? o[0] : null;
        }
        // nieczynne ramię wychodzące ukosem – jak w EbiScreen: cięcie poziome w stałej odległości od osi toru, stopka 45° do rozjazdu.
        // Liczone po całym ramieniu do następnego rozjazdu: łącznik „[” bywa kilkoma torami (krótki ukos – pion – ukos, KGA),
        // a cięcie wypada zwykle na pionie; pas cięcia obejmuje wtedy wszystkie tory ramienia, stopka rysuje się przy pierwszym.
        var pasyT = new Dictionary<string, List<Rect>>(); var stopkiT = new Dictionary<string, List<(List<Point> P, Rect Pas)>>();
        var ucieteKonce = new HashSet<(string E, string N)>();
        foreach (var (swn, def) in L.Switches)
        {
            if (!OnPageNode(def.Node)) continue;
            foreach (var leg in new[] { def.Plus, def.Minus })
            {
                if (leg == null || Czynne(swn, leg)) continue;
                var lan = new List<string>(); var lp = new List<Point>(); string cur = def.Node, eid = leg; int ciec = 1;
                for (int g = 0; g < 50 && eid != null; g++)
                {
                    if (!L.Edges.TryGetValue(eid, out var ce) || ce.Link) break;
                    lan.Add(eid);
                    var p = ce.Pts.Select(q => new Point(q.X, q.Y)).ToList(); if (ce.A != cur) p.Reverse();
                    lp.AddRange(lp.Count > 0 ? p.Skip(1) : p);
                    var o = L.Other(eid, cur); var on = L.Nodes[o];
                    if (on.Switch != null)
                    {
                        var d2 = L.Switches[on.Switch];
                        if ((d2.Plus == eid || d2.Minus == eid) && !Czynne(on.Switch, eid)) ciec = 2;   // łącznik ucięty z obu stron
                        break;
                    }
                    var dalej = on.Edges.Where(x => x != eid && !L.Edges[x].Link).ToList();
                    if (dalej.Count != 1) break;
                    eid = dalej[0]; cur = o;
                }
                if (lp.Count < 2) continue;
                double odst = Rys.OdstCiecia(lp.Max(q => q.Y) - lp.Min(q => q.Y), ciec, torW);
                if (Rys.Ciecie(lp, odst, torW) is not { } ct) continue;
                ucieteKonce.Add((leg, def.Node));
                foreach (var x in lan) { if (!pasyT.TryGetValue(x, out var l)) pasyT[x] = l = new(); l.Add(ct.Pas); }
                if (ct.Stopka != null) { if (!stopkiT.TryGetValue(leg, out var l)) stopkiT[leg] = l = new(); l.Add((ct.Stopka, ct.PasStopki)); }
            }
        }
        foreach (var e in L.Edges.Values)
        {
            if (e.Link) continue;                                   // łącznik obrazów – tylko logiczny
            if (!OnPageNode(e.A) && !OnPageNode(e.B)) continue;
            if (!secCache.TryGetValue(e.Sec, out var col)) secCache[e.Sec] = col = SecBrush(e.Sec);
            if (e.Szlak && L.SzlakGaps != null && OdstepZajety(L, e) is string zs) col = secCache.TryGetValue(zs, out var zc) ? zc : secCache[zs] = SecBrush(zs);
            var pts = e.Pts.Select(p => new Point(p.X, p.Y)).ToList();
            double gapA = EndGap(e, e.A), gapB = EndGap(e, e.B); Brush c = deadLeg.Contains(e.Id) ? Grey : LockedEdge(e, col);
            foreach (var n in new[] { e.A, e.B })
            {
                var sw = L.Nodes[n].Switch; if (sw == null) continue;
                var def = L.Switches[sw]; var w = S.Sws[sw];
                bool moving = w.Moving != null || w.NoCtrl;
                if (def.Plus != e.Id && def.Minus != e.Id)
                {
                    // iglica: w trakcie przekładania (albo bez kontroli położenia) odcięta od obu odgałęzień
                    bool tipWDrodze = S.Routes.TryGetValue("simrail", out var dt) && dt.Edges.Contains(e.Id) && (dt.Edges.Contains(def.Plus) || dt.Edges.Contains(def.Minus));
                    if (moving && def.Tip == e.Id && (w.Moving != null || !tipWDrodze)) { if (n == e.A) gapA = Math.Max(gapA, Rys.PrzerwaIglicy); else gapB = Math.Max(gapB, Rys.PrzerwaIglicy); }
                    continue;
                }
                // nieczynne odgałęzienie: wyraźna przerwa przy zwrotnicy – ramię wychodzące ukosem ucięte poziomo ze stopką (niżej)
                if (!Czynne(sw, e.Id)) { c = w.NoData ? White : Grey; if (n == e.A) gapA = 9; else gapB = 9; }
            }
            // ramię nieczynne ucięte poziomo (pasy policzone wyżej po całym ramieniu) – bez przerwy wzdłuż toru
            var pasy = pasyT.GetValueOrDefault(e.Id) ?? new List<Rect>(); var stopki = stopkiT.GetValueOrDefault(e.Id) ?? new();
            if (gapA == 9 && ucieteKonce.Contains((e.Id, e.A))) gapA = 0;
            if (gapB == 9 && ucieteKonce.Contains((e.Id, e.B))) gapB = 0;
            Shorten(pts, gapA, gapB);
            // bez przerwy tor przechodzi w sąsiedni ostrym narożnikiem (fazka 45° jak w EbiScreen): koniec przedłużony do linii fazki
            foreach (var n in new[] { e.A, e.B })
            {
                if ((n == e.A ? gapA : gapB) != 0 || Sasiad(e, n) is not string sid) continue;
                var t1 = Tangent(e, n); double ext = Rys.Naroznik(t1, Tangent(L.Edges[sid], n), torW);
                if (ext <= 0) continue;
                if (n == e.A) pts[0] -= t1 * ext; else pts[^1] -= t1 * ext;
            }
            if (pasy.Count > 0) dc.PushClip(PulpitGeometria.Bez(pasy, PulpitGeometria.Obwiednia(pts)));
            if (pend.Contains(e.Sec) && Rys.PolecenieNaTorze) DrawPoly(dc, new Pen(Orange, torW + 6.4), pts);
            if (S.Secs[e.Sec].Mark is string mk && !S.Secs[e.Sec].NoData && znaczone.Contains(e.Id))
            {
                // Ie-104 § 8 pkt 1 lit. f i ust. 2 lit. m: równoległe linie nad i pod odcinkiem (wysokość i odstęp ok. 0,25 grubości toru),
                // zielone – przebieg pociągowy, żółte – manewrowy
                // MOR-1 (wzór SPE, Zrodla/SPE_notatki.md § 8): droga do ułożenia – turkusowe linie przerywane po obu stronach toru
                // gra potrafi podawać zaznaczanie (Choosed / Building) przy przebiegu już utwierdzonym – wtedy sama zieleń, jak w SPE
                if (Rys.DrogaPlanowana) { if (!WPrzebiegu(S, e.Sec)) LinieDrogi(dc, pts); }
                else
                {
                    DrawPoly(dc, new Pen(mk == "M" ? Yellow : Green, torW + 4 * 1.2) { LineJoin = PenLineJoin.Miter }, pts);
                    DrawPoly(dc, new Pen(bgBrush, torW + 2 * 1.2) { LineJoin = PenLineJoin.Miter }, pts);
                }
            }
            bool closed = S.Secs[e.Sec].Closed;
            // zamknięty dla ruchu – linia podwójna (Ie-104 § 8 pkt 1 ust. 1, symbole 52.3/52.4): dwie cienkie linie z wyraźną szczeliną
            var pen = new Pen(c, closed ? ZamkSzer : torW) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter };
            if (e.Dismantled) pen = new Pen(Dim2, torW) { DashStyle = new DashStyle(new double[] { 2.2, 1.4 }, 0), LineJoin = PenLineJoin.Miter };
            else if (e.NoDetect || S.Secs[e.Sec].BezKontroli) { pen.DashStyle = Rys.KreskiBezKontroli; if (!closed) pen.Thickness = Rys.TorBezKontroli(torW); }       // Ie-104 § 8 ust. 1 – bez kontroli niezajętości
            // odstęp blokowy wolny przy nieustawionym kierunku – szary migający (Ie-104 § 8 pkt 17 ust. 2 lit. d)
            if (e.Szlak && !S.NoLink && S.Blocks.TryGetValue(e.Sec.Split('-')[0], out var bsz) && bsz.Dir == 0 && !S.SecOcc(e.Sec) && !BlinkOn) pen = new Pen(Dim, torW) { LineJoin = PenLineJoin.Miter };
            DrawPoly(dc, pen, pts);
            if (closed) DrawPoly(dc, new Pen(bgBrush, ZamkSzczel) { LineJoin = PenLineJoin.Miter }, pts);
            if (pasy.Count > 0) dc.Pop();
            foreach (var (sp, sPas) in stopki)
            {
                dc.PushClip(PulpitGeometria.Bez(new[] { sPas }, PulpitGeometria.Obwiednia(sp)));
                DrawPoly(dc, new Pen(pen.Brush, pen.Thickness) { LineJoin = PenLineJoin.Miter }, sp);
                dc.Pop();
            }
        }
        // stałe przerwy w osi rozjazdu (styl, który je ma)
        foreach (var def in L.Switches.Values)
        {
            var n = L.Nodes[def.Node]; if (!OnPage(n.X)) continue;
            var p = new Point(n.X, n.Y);
            Rys.PrzerwyRozjazdu(dc, p, new[] { def.Plus, def.Minus }.Where(x => x != null).Select(x => { var q = L.Edges[x]; var r = q.A == def.Node ? q.Pts[1] : q.Pts[^2]; return new Point(r.X, r.Y) - p; }), bgBrush, torW);
        }

        // oznaczenia torów stacyjnych i wyświetlacze numerów pociągów (Ie-104 § 8 pkt 26)
        var winTrains = S.Windows;
        // okna z numerami pociągów rysowane NA KOŃCU – żaden numer toru ani opis odcinka nie może na nie wejść
        // (wcześniej numer toru wchodził w środek numeru pociągu: „40|1|15”, „629|4|0”)
        var oknaPoc = new List<(Rect R, FormattedText Ft, bool Occ)>();
        var etykToru = new List<(string Txt, double X, double Y)>();
        foreach (var (sec, sd) in L.Sections)
        {
            bool track = sd.StationTrack, szl = sd.Kind == "szlak";
            if (!track && !szl) continue;
            var e = sd.Edges.Select(x => L.Edges[x]).Where(x => !x.Link).OrderByDescending(x => x.Len).FirstOrDefault();
            if (e == null) continue;
            var a = e.Pts[0]; var b = e.Pts[^1];
            var mx = (a.X + b.X) / 2; var my = e.Pts.Count > 2 ? e.Pts[e.Pts.Count / 2].Y : (a.Y + b.Y) / 2;
            if (!OnPage(mx)) continue;
            // posterunek bez PIP – symbol odcinka i numer toru, bez numerów pociągów
            if (L.Pip(sec) && winTrains.TryGetValue(sec, out var trs) && trs.Count > 0)
            {
                int ti = trs.Count == 1 ? 0 : (int)(Environment.TickCount64 / 1000 % trs.Count);
                var txt = trs.Count > 1 ? (ti == 0 ? trs[ti] + "*" : "*" + trs[ti]) : trs[0];
                bool occ = S.Secs[sec].TrainOcc && PokazZaj(sec);
                var ft = new FormattedText(txt, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, MonoB, 10 * fontK, occ ? White : SecBrush(sec), dpi);
                oknaPoc.Add((new Rect(mx - ft.Width / 2 - 3, my - ft.Height / 2, ft.Width + 6, ft.Height), ft, occ));
            }
            else if (track && sd.NumerToru && !L.TrackLabels.Any(t => t.Text == e.Track))
                etykToru.Add((e.Track, mx, my));
        }
        bool podOknem(Rect pole) => oknaPoc.Any(o => o.R.IntersectsWith(pole));
        foreach (var (txt, x, y) in etykToru)
        {
            var pole = Rys.PoleNumeruToru(x, y, txt);
            if (podOknem(pole)) continue;
            dc.DrawRectangle(bgBrush, null, pole);
            Text(dc, txt, x, y, Rys.RozmiarToru, SwLabel, true, dpi, Mono);
        }
        // numery torów i opisy odcinków postawione w edytorze zobrazowania
        foreach (var t in L.TrackLabels.Where(t => OnPage(t.X)))
        {
            var pole = Rys.PoleNumeruToru(t.X, t.Y, t.Text);
            if (podOknem(pole)) continue;
            dc.DrawRectangle(bgBrush, null, pole);
            Text(dc, t.Text, t.X, t.Y, Rys.RozmiarToru, SwLabel, true, dpi, Mono);
        }
        if (L.SecLabelsMode == "zawsze" || L.SecLabelsMode == "nazadanie" && ShowOpisy)
            foreach (var (sec, sx, sy) in L.SecLabels.Where(t => OnPage(t.X)))
            {
                var opis = sec.Contains(':') ? sec[(sec.IndexOf(':') + 1)..] : sec;
                if (podOknem(new Rect(sx - opis.Length * 3, sy - 6, opis.Length * 6, 12))) continue;
                Text(dc, opis, sx, sy, Rys.RozmiarOdcinka, SwLabel, true, dpi, Mono);
            }
        foreach (var (rr, ft, occ) in oknaPoc)
        {
            dc.DrawRectangle(occ ? Red : Bg, null, rr);
            dc.DrawText(ft, new Point(rr.X + 3, rr.Y));
        }

        // zwrotnice
        foreach (var sw in L.Switches.Values)
        {
            var n = L.Nodes[sw.Node]; if (!OnPage(n.X)) continue;
            var w = S.Sws[sw.Num];
            Brush mark = null;
            if (w.NoData) mark = White;
            else if (w.Rozpr) mark = BlinkOn ? Red : null;
            else if (w.NoCtrl || (w.Moving != null && w.Frozen && S.T - w.Moving.Started > Simulator.Cfg.SwTimeout)) mark = BlinkOn ? White : null;   // Ie-104 § 8 pkt 8 ust. 2 lit. a – biały migający
            else if (w.Stopped && w.Lock == null) mark = Magenta;     // zastopowana w przebiegu – barwa przebiegu (właściciel 2026-12-16)
            else if (w.Local) mark = Cyan;
            if (S.Secs.TryGetValue(sw.Sec, out var zsec) && zsec.Closed && w.Moving == null && !w.NoCtrl && !w.NoData)
            {
                // indywidualne zamknięcie ruchowe rozjazdu (Ie-104 § 8 pkt 8 ust. 2 lit. g, symbol 61.3): ramiona a, b, c linią podwójną,
                // pole „Z” (iglica i początek ułożonej gałęzi) zostaje pojedyncze
                var act = w.Pos == "+" ? sw.Plus : sw.Minus;
                var zp = Along(L, sw.Tip, sw.Node, 10); zp.Reverse(); zp.AddRange(Along(L, act, sw.Node, 10).Skip(1));
                DrawPoly(dc, new Pen(bgBrush, ZamkSzer + 1) { LineJoin = PenLineJoin.Miter }, zp);
                DrawPoly(dc, new Pen(LockedEdge(L.Edges[sw.Tip], SecBrush(sw.Sec)), torW) { LineJoin = PenLineJoin.Miter }, zp);
            }
            if (w.Flank && w.Lock == null && w.Moving == null && !w.NoCtrl && !w.NoData)
            {
                // zamknięta w ochronie bocznej (film ISDR 2026-10-27): krótka żółta kreska na torze – iglica i ułożona gałąź przy zwrotnicy
                var act = w.Pos == "+" ? sw.Plus : sw.Minus;
                var fp = Along(L, sw.Tip, sw.Node, 7); fp.Reverse(); fp.AddRange(Along(L, act, sw.Node, 7).Skip(1));
                DrawPoly(dc, new Pen(Yellow, torW) { LineJoin = PenLineJoin.Miter }, fp);
            }
            if (mark == Magenta && w.Moving == null && w.Pos is "+" or "-")
            {
                // zastopowana zwrotnica (jak w pulpicie gry): różowy odcinek na ułożonej gałęzi przy rozjeździe zamiast kwadratu
                var act = w.Pos == "+" ? sw.Plus : sw.Minus;
                DrawPoly(dc, new Pen(Magenta, torW) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter }, Along(L, act, sw.Node, 14));
                mark = null;
            }
            bool minusDown = L.Edges[sw.Minus].Pts.Any(p => p.Y > n.Y + 1);
            double ly = minusDown ? n.Y - 12 : n.Y + 13, lx = n.X + (sw.TipDir < 0 ? 8 : -8);
            if (sw.Lbl != null) { lx = n.X + sw.Lbl[0]; ly = n.Y + sw.Lbl[1]; }     // położenie z edytora zobrazowania
            if (pend.Contains(sw.Num)) dc.DrawRectangle(Orange, null, Rys.PolecenieNaTorze ? new Rect(lx - 14, ly - 7, 28, 14) : new Rect(n.X - 9, n.Y - 9, 18, 18));
            if (Rys.StanNaTorze > 0)
            {
                // stan na torze rozjazdu: dojazd do iglicy i – gdy zwrotnica jest ułożona – ramię; w przerwie migania barwa tła
                var stan = mark ?? (w.Rozpr || w.NoCtrl || w.Moving != null && w.Frozen && S.T - w.Moving.Started > Simulator.Cfg.SwTimeout ? bgBrush : null);
                if (stan != null)
                {
                    var sp = Along(L, sw.Tip, sw.Node, Rys.StanNaTorze);
                    if (w.Moving == null && !w.NoCtrl) { sp.Reverse(); sp.AddRange(Along(L, w.Pos == "+" ? sw.Plus : sw.Minus, sw.Node, Rys.StanNaTorze).Skip(1)); }
                    DrawPoly(dc, new Pen(stan, torW) { LineJoin = PenLineJoin.Miter }, sp);
                }
            }
            else if (mark != null) dc.DrawRectangle(mark, null, new Rect(n.X - 4, n.Y - 4, 8, 8));
            RamkaUsterki(dc, w.Usterka, w.Uszkodzony, new Rect(n.X - 8, n.Y - 8, 16, 16));
            if (!BezZwr) Text(dc, sw.Label, lx, ly, Rys.RozmiarZwrotnicy, Rys.NumerZwrotnicy, true, dpi, Mono);         // Ie-104 § 8 pkt 8 ust. 3 – stan podstawowy ciemny szary
            // „+” – położenie zasadnicze, od strony odgałęzienia zasadniczego
            int pd = L.EdgeDir(sw.Plus, sw.Node); if (pd == 0) pd = -sw.TipDir;
            if (Rys.PlusPrzyNumerze && !BezZwr) Text(dc, "+", lx + pd * (5 + sw.Label.Length * 3.2), ly - 2, 8, Grey, true, dpi, Mono);
            if (SelVia.Contains(sw.Num) || SelVia.Contains(sw.Num + "+") || SelVia.Contains(sw.Num + "-"))
            {
                if (Rys.ZnacznikWariantu)
                {
                    // wariant przebiegu przez tę zwrotnicę – turkusowy prostokąt na torze
                    dc.DrawRoundedRectangle(SetFrame, null, new Rect(n.X - 11, n.Y - 10, 22, 20), 2.5, 2.5);
                    dc.DrawLine(new Pen(TargetSym, 3), new Point(n.X - 8, n.Y), new Point(n.X + 8, n.Y));
                }
            }
            else if (SelSwitch == sw.Num || SelSwitch != null && sw.Sprz != null && L.Switches.TryGetValue(SelSwitch, out var selSw) && selSw.Sprz == sw.Num)
            {
                // zaznaczona zwrotnica – ramka wokół jej zobrazowania na torze (iglica i początki obu odgałęzień);
                // turkusowa, po wybraniu polecenia (do „Wyślij”) zielona – jak na filmie ISDR. Zwrotnica sprzężona z zaznaczoną
                // dostaje taką samą ramkę – polecenie przestawia obie
                double fx = n.X - sw.TipDir * 6;
                RamkaOb(dc, Rys.RamkaZwrotnicy(n.X, n.Y, minusDown, L.Edges[sw.Minus].Pts.Any(p => p.X > n.X + 1)) ?? new Rect(fx - 15, n.Y - 9 + (minusDown ? 3 : -3), 30, 18), Prepared);
            }
        }
        foreach (var d in L.Derailers.Values)
        {
            var n = L.Nodes[d.Node]; if (!OnPage(n.X) || L.HiddenSyms.Contains(d.Name)) continue;
            var st = S.Ders[d.Name];
            // Ie-104 § 8 pkt 10 (jak pole „Z” zwrotnicy): brak danych – biały, rozprucie – czerwony migający, niespodziewany brak kontroli
            // – biały migający, przekładanie – niewidoczna, utwierdzona / w ochronie – żółty, zastopowana – różowy, miejscowa – turkusowy
            Brush c = st.NoData ? White : st.Rozpr ? (BlinkOn ? Red : null) : st.NoCtrl ? (BlinkOn ? White : null) : st.MovingTo != null ? null
                    : st.Lock != null || st.Flank ? Yellow : st.Stopped ? Magenta : st.Local ? Cyan : st.On ? Grey : Dim;
            if (c != null) Rys.Wykolejnica(dc, n.X, n.Y, c);
            RamkaUsterki(dc, st.Usterka, st.Uszkodzony, new Rect(n.X - 9, n.Y - 9, 18, 18));
            var dop = d.Lbl != null ? new Vector(d.Lbl[0], d.Lbl[1]) : Rys.OpisZnaku(Znak.Wykolejnica, 1);
            if (!BezZwr) Text(dc, d.Label, n.X + dop.X, n.Y + dop.Y, Rys.RozmiarZnaku(Znak.Wykolejnica), SwLabel, true, dpi, Mono);
        }
        // kozły oporowe – sam symbol: nawias zamykający koniec toru, otwarty w stronę toru
        foreach (var nid in L.Bumpers)
        {
            if (!L.Nodes.TryGetValue(nid, out var n) || !OnPage(n.X) || n.Edges.Count != 1) continue;
            int od = -L.EdgeDir(n.Edges[0], nid); if (od == 0) od = 1;                 // na zewnątrz toru
            Rys.Koziol(dc, n.X, n.Y, od, Grey, L.Edges[n.Edges[0]] is var ke && (ke.NoDetect || S.Secs.TryGetValue(ke.Sec ?? "", out var ks) && ks.BezKontroli));
        }
        // znaczniki końca przebiegu manewrowego (półkole, Ie-104 § 8 pkt 6) i kozły
        foreach (var (nid, te) in L.TrackEnds)
        {
            var n = L.Nodes[nid]; if (!OnPage(n.X) || L.HiddenSyms.Contains(nid)) continue;
            if (CeleNaObrazie.Contains(te.Id)) TargetMark(dc, new Rect(n.X - 10, n.Y - 19, 20, 14), te.Id);
            if (SelEnd == te.Id) EndFrame(dc, new Rect(n.X - 12, n.Y - 21, 24, 40));
            int od = n.Edges.Count == 0 ? 1 : -L.EdgeDir(n.Edges[0], nid); if (od == 0) od = 1;
            bool end = S.Routes.Values.Any(r => r.End == te.Id && r.State != "setting");
            Rys.ZnacznikKonca(dc, n.X, n.Y, od, Grey, !te.Marker ? null : end ? Red : Grey);
            if (!te.Marker) continue;
            var top = Rys.OpisZnaku(Znak.KoniecToru, 1);
            if (!BezTm) Text(dc, te.Disp, n.X + top.X, n.Y + top.Y, Rys.RozmiarZnaku(Znak.KoniecToru), TmName, true, dpi, Mono);
        }

        RysujPlanowana(dc, L);
        foreach (var s in L.Signals.Values) if (OnPageNode(s.Node) && !L.HiddenSyms.Contains(s.Name)) DrawSignal(dc, s, dpi);
        foreach (var b in L.Blocks.Values)
        {
            if (MidBlock(b)) { DrawBlockMid(dc, b, dpi); continue; }
            for (int i = 0; i < b.Ends.Count; i++) if (OnPageNode(b.Ends[i].Boundary)) DrawBlock(dc, b, i, dpi);
        }
        if (!Rys.OknaPociagow)
        {
            // styl w budowie: urządzenia, których rysunku jeszcze nie ma, jako znak błędu – bez kształtów z innego stylu
            foreach (var tf in L.TrainFields.Where(t => OnPage(t.X))) PulpitStyl.Nieznany(dc, tf.X, tf.Y);
            foreach (var rp in L.Repeaters.Where(r => OnPage(r.X))) PulpitStyl.Nieznany(dc, rp.X, rp.Y);
        }
        else
        {
            foreach (var tf in L.TrainFields.Where(t => OnPage(t.X))) DrawTrainField(dc, tf, dpi);
            foreach (var rp in L.Repeaters.Where(r => OnPage(r.X))) DrawRepeater(dc, rp, dpi);
            RysujBlokadeStacyjna(dc, dpi);
        }

        if (Overview)
        {
            // nazwy posterunków nad ich układem torowym, ramka obrazu szczegółowego
            foreach (var (pid, pname) in L.Posts)
            {
                var ns = L.Nodes.Values.Where(n => n.Post == pid && n.Edges.Count > 1).ToList(); if (ns.Count == 0) continue;
                double x0 = ns.Min(n => n.X), x1 = ns.Max(n => n.X), y0 = ns.Min(n => n.Y);
                Text(dc, pname.ToUpperInvariant(), (x0 + x1) / 2, y0 - 40, 26, SwLabel, true, dpi, Mono);
            }
            foreach (var p in L.Pages) dc.DrawRectangle(null, new Pen(Dim, 2) { DashStyle = DashStyles.Dash }, new Rect(p.X0 + 4, 20, p.X1 - p.X0 - 8, 1240));
        }
        RenderError = null;
        }
        catch (Exception ex) { RenderError = ex.Message; }
        finally { dc.Pop(); dc.Pop(); }
        if (RenderError != null)
            dc.DrawText(new FormattedText("Błąd rysowania: " + RenderError, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, 13, Red, VisualTreeHelper.GetDpi(this).PixelsPerDip), new Point(10, 10));
    }
    public string RenderError;
    /// <summary>Linia podwójna toru zamkniętego: szerokość całkowita i szczelina (dwie linie po ok. 2,8 px – wg symbolu 52.4 Ie-104).</summary>
    /// <summary>Tor zamknięty – linia podwójna: cała szerokość i szczelina (przy torze 4,6 j. było 8,6 i 3,0).</summary>
    double ZamkSzer => torW + 4;
    double ZamkSzczel => torW * 0.65;
    /// <summary>Grubość toru w tym rysowaniu [j.]: <see cref="PulpitStyl.Tor"/>, przy pomniejszeniu nie mniej niż <see cref="MinTorPx"/> na ekranie.</summary>
    double torW;
    /// <summary>Najmniejsza grubość toru na ekranie [px, DIP] – duże stacje dopasowane do okna (Koluszki ok. 0,45) miały tor 2 px (uwaga właściciela 2026-12-08).</summary>
    const double MinTorPx = 3;

    /// <summary>Symbol kontrolny (Ie-104 § 4 ust. 16): wzorzec barw, biały na szarym, symbol migania.</summary>
    void DrawControlSymbol(DrawingContext dc, double x, double y)
    {
        dc.DrawRectangle(B(0xff, 0, 0), null, new Rect(x, y, 12, 12)); dc.DrawRectangle(B(0, 0xff, 0), null, new Rect(x + 14, y, 12, 12));
        dc.DrawRectangle(B(0, 0, 0xff), null, new Rect(x + 28, y, 12, 12));
        dc.DrawRectangle(Grey, null, new Rect(x + 44, y, 14, 12)); dc.DrawRectangle(White, null, new Rect(x + 48, y + 3, 6, 6));
        // element odświeżania (Ie-104 § 4 ust. 16): zmienia się w takt danych z nastawnicy (licznik Zycie), bez danych – nie zmienia się
        var zy = Ind?.Zycie ?? -1;
        dc.DrawEllipse(Ind?.NoLink == true ? Dim : zy >= 0 ? (zy % 2 == 0 ? White : Dim) : BlinkOn ? White : Bg, null, new Point(x + 68, y + 6), 4, 4);
    }

    /// <summary>
    /// Blokada liniowa – wzór EbiScreen / Ie-104 § 8 pkt 17: strzałka kierunku w osi toru szlakowego tuż za semaforem wjazdowym
    /// (żółta – kierunek ustawiony, grot wskazuje kierunek jazdy; szara dwustronna – stan neutralny; migający grot – żądanie pozwolenia;
    /// migający trzon – zwalnianie kierunku; czerwona – AZK; różowa – wyjazd zamknięty), oznaczenie szlaku nad strzałką,
    /// lampki TOR / STOP (małe, tylko w stanie czynnym).
    /// </summary>
    void DrawBlock(DrawingContext dc, BlockDef b, int ei, double dpi)
    {
        var S = Ind; var bs = S.Blocks[b.Id]; var en = b.Ends[ei];
        var bn = BlockBase(b, ei); var u = BlockAxis(b, ei);
        int outward = en.Outward;
        Brush sa = Grey, sb = Grey; int arrowDir;
        bool closedHere = bs.StopEnd[ei], closedThere = b.Internal ? bs.StopEnd[1 - ei] : bs.NbrStop;
        if (bs.AzkUntil != null) { arrowDir = bs.AzkDir; sa = sb = BlinkOn ? Red : Bg; }
        else if (bs.Req != null) { arrowDir = bs.Req.EndIdx == ei ? outward : -outward; sa = BlinkOn ? Yellow : Bg; sb = Yellow; }
        else if (bs.Dir == 0) arrowDir = 0;
        else
        {
            arrowDir = bs.Dir; sa = sb = Yellow;
            if (bs.ReleaseUntil != null) sb = BlinkOn ? Yellow : Bg;
            if (closedHere || closedThere) { sa = sb = Magenta; }
        }
        // pulpit zdalny SimRail: czerwień grota / trzonu jak w grze (pociąg na szlaku, zajęty odstęp …)
        if (arrowDir != 0 && bs.AzkUntil == null) { if (bs.TrzonGry == "e50000") sb = Red; if (bs.GrotGry == "e50000" && sa != Dim) sa = Red; }
        if (bs.NoData) { arrowDir = 0; sa = sb = White; }
        else if (b.NoBlock) { arrowDir = 0; sa = sb = Dim; }
        else if (b.OneWay && bs.AzkUntil == null) { arrowDir = b.DefDir; if (sa == Grey) sa = sb = White; }
        if (b.SemiAuto && !bs.NoData) TypCBarwy(b, bs, arrowDir, ref sa, ref sb);
        else if (bs.AwaitEnd != null) { sb = Red; if (!b.SecsWE.Any(S.SecOcc) && !BlinkOn) sb = Dim; if (sa == Grey || sa == White) sa = Red; }
        // uszkodzone urządzenia blokady (Ie-104 § 8 pkt 19): symbol neutralny, biały na przemian z czerwonym
        bool bezStanu = bs.BezStanu && !bs.NoData;
        if (bezStanu) arrowDir = 0;
        Point P(double d) => new(bn.X + u.X * d, bn.Y + u.Y * d);
        double d0 = 14, d1 = 46;                                  // od granicy na zewnątrz
        if (Rys.StrzalkaNadTorem)
        {
            // strzałka nad torem (wzór MOR): bez wycięcia toru i oznaczenia szlaku – opis odcinka szlaku stawia człowiek na obrazie
            var nk = bs.NoData ? White : bezStanu ? (BlinkOn ? White : Red) : Grey;
            int zw = arrowDir == 0 ? 0 : arrowDir == outward ? 1 : -1;
            Rys.StrzalkaBlokady(dc, P(30), u, zw, zw == 0 ? nk : sa, zw == 0 ? nk : sb);
            var pole = Rys.PoleStrzalki(P(30));
            if (!bezStanu && bs.Usterka != null) RamkaUsterki(dc, bs.Usterka, true, pole);
            // lampki nad strzałką (rysunki Ie-104 § 8 pkt 16–19): TOR i Ko/dKo nad grotem, STOP nad nimi
            // zielony prostokąt (TOR, Ko) zawsze nad grotem – na końcu strzałki (decyzja właściciela 2026-12-16)
            int kg = Math.Sign(Math.Abs(u.X) > 1e-6 ? u.X : u.Y) * zw;   // grot na ekranie: + w prawo
            double cx = pole.X + pole.Width / 2, cy = pole.Top - 4;
            if (LampkaTor(b)) dc.DrawRectangle(Green, null, new Rect(cx + kg * 7 - 6, cy - 2, 12, 4));
            if (b.SemiAuto && KoBarwa(bs, ei) is Brush kob) dc.DrawRectangle(kob, null, new Rect(cx + kg * 7 - 7, cy - 3, 14, 6));
            if (closedHere || (closedThere && BlinkOn)) { dc.DrawRectangle(Red, null, new Rect(cx - 12, cy - 15, 24, 9)); Text(dc, "STOP", cx, cy - 10.5, 6.5, White, true, dpi, MonoB); }
            if (S.Pending?.Targets.Contains(b.Id) == true) dc.DrawRectangle(null, new Pen(Orange, 2), BlockRect(b, ei));
            return;
        }
        var bg = new Pen(Bg, 9) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        dc.DrawLine(bg, P(d0 - 2), P(d1 + 2));                     // wycięcie toru pod strzałką
        void Head(double at, double toward, Brush c) => Rys.GrotBlokady(dc, P(at), u, toward, c);
        var shaft = new Pen(sb, 6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        if (arrowDir == 0)
        {
            var nc = bs.NoData ? White : bezStanu ? (BlinkOn ? White : Red) : Grey;
            dc.DrawLine(new Pen(nc, 6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, P(d0 + 12), P(d1 - 12));
            Head(d1, 1, nc); Head(d0, -1, nc);
        }
        // grot „a” (10 j.) i trzon „b” rozdzielone przerwą 2 j. (Ie-104 § 8 pkt 16–19, rysunki Ie-20 zał.)
        else if (arrowDir == outward) { dc.DrawLine(shaft, P(d0), P(d1 - 12)); Head(d1, 1, sa); }
        else { dc.DrawLine(shaft, P(d0 + 12), P(d1)); Head(d0, -1, sa); }
        if (!bezStanu && bs.Usterka != null)
        {
            var ru = new Rect(P(d0), P(d1)); ru.Inflate(3, 9);
            RamkaUsterki(dc, bs.Usterka, true, ru);
        }
        // oznaczenie szlaku (jedno, gdy oba końce szlaku wewnętrznego są tuż obok siebie)
        var lp = P((d0 + d1) / 2);
        var nazwaSzlaku = string.IsNullOrEmpty(b.Label) ? Station.Lbl(b.Id) : b.Label;   // LCS: „WPN:szB” → „szB”
        var name = string.IsNullOrEmpty(en.Label) ? nazwaSzlaku : en.Label;
        bool dup = ei == 1 && b.Ends.Count == 2 && (b.Ends[0].Label ?? nazwaSzlaku) == name && (new Point(Lay.Nodes[b.Ends[0].Boundary].X, Lay.Nodes[b.Ends[0].Boundary].Y) - new Point(bn.X, bn.Y)).Length < 110;
        if (!dup) Text(dc, name, lp.X + (en.Lbl?[0] ?? 0), lp.Y + (en.Lbl?[1] ?? -14), 10, SigName, true, dpi, Mono);     // położenie z edytora (Lbl)
        // lampki TOR / STOP – małe, obok oznaczenia; zielony prostokąt (TOR, Ko) zawsze nad grotem – na końcu strzałki (decyzja właściciela 2026-12-16)
        double lx = lp.X + (en.VOut > 0 ? 18 : -42);
        var nadGrotem = P(arrowDir == outward ? d1 - 6 : d0 + 6);
        if (LampkaTor(b)) dc.DrawRectangle(Green, null, new Rect(nadGrotem.X - 6, lp.Y - 25, 12, 3));
        // oznaczenie szlaku (np. it1Z, 1ŁF) – nad torem szlakowym, za strzałką (szlak zewnętrzny, jak w SimRail)
        if (!b.Internal && b.SecsWE.Count == 1 && !string.IsNullOrEmpty(b.Label) && b.Label != name) { var ip = P(d1 + 26); Text(dc, b.Label, ip.X, ip.Y - 13, 8.5, SwLabel, true, dpi, Mono); }
        if (closedHere || (closedThere && BlinkOn)) { dc.DrawRectangle(Red, null, new Rect(lx, lp.Y + 8, 24, 9)); Text(dc, "STOP", lx + 12, lp.Y + 12.5, 6.5, White, true, dpi, MonoB); }
        // półsamoczynna (Eap, C): Ko/dKo – obok oznaczenia szlaku, od strony stacji (rysunek Ie-104: nad strzałką, przy głowicy);
        // sygnał zezwalający na wyjazd (Pwl) pokazuje czerwony trzon (TypCBarwy), nie osobna lampka. SBL: kTor (czerwona)
        double ly2 = lp.Y + 19;
        if (b.SemiAuto)
        {
            if (KoBarwa(bs, ei) is Brush ko) dc.DrawRectangle(ko, null, new Rect(nadGrotem.X - 7, lp.Y - 26, 14, 5));
        }
        else if (bs.KTor) { dc.DrawRectangle(Red, null, new Rect(lx, ly2, 24, 9)); Text(dc, "kTor", lx + 12, ly2 + 4.5, 6.5, White, true, dpi, MonoB); }
        var rc = BlockRect(b, ei);
        if (S.Pending?.Targets.Contains(b.Id) == true) dc.DrawRectangle(null, new Pen(Orange, 2), rc);

    }

    /// <summary>
    /// Blokada typu C – barwy segmentów strzałki (Ie-104 § 8 pkt 19 ust. 2 lit. b–c; Ie-20 zał. pkt 17): a – grot, b – trzon.
    /// Kierunek ustawiony – żółty / żółty; sygnał zezwalający na wyjazd (Pwl) – grot żółty, trzon czerwony; wykorzystany kierunek
    /// (blok początkowy zablokowany, do bloku końcowego) – czerwony / czerwony, światłem ciągłym na obu posterunkach.
    /// Eap (Ie-104 § 8 pkt 18 tabele b–c, Ie-20 zał. pkt 16) – te same barwy, a po bloku końcowym zwalnianie kierunku: grot żółty,
    /// trzon żółty migający (ustawia to już DrawBlock przy ReleaseUntil).
    /// </summary>
    void TypCBarwy(BlockDef b, BlockInd bs, int arrowDir, ref Brush sa, ref Brush sb)
    {
        if (arrowDir == 0 || bs.AzkUntil != null) return;
        if (bs.ReleaseUntil != null && bs.AwaitEnd == null) return;
        if (sa == White) sa = sb = Yellow;                         // jednokierunkowa: kierunek stały – ustawiony
        if (bs.AwaitEnd != null) { sa = sb = Red; return; }
        int e = EndIdxDlaKierunku(b, arrowDir);
        if (e >= 0 && bs.Pwl.Length > e && bs.Pwl[e]) sb = Red;
    }
    static int EndIdxDlaKierunku(BlockDef b, int dir) { for (int i = 0; i < b.Ends.Count; i++) if (b.Ends[i].Outward == dir) return i; return -1; }

    static void DrawArrowHead(DrawingContext dc, double tipX, double cy, int d, Brush c)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open()) { ctx.BeginFigure(new Point(tipX, cy), true, true); ctx.LineTo(new Point(tipX - d * 10, cy - 7.5), true, false); ctx.LineTo(new Point(tipX - d * 10, cy + 7.5), true, false); }
        dc.DrawGeometry(c, null, g);
    }


    double EndGap(Edge e, string node)
    {
        var n = Lay.Nodes[node];
        double pod = n.Signals.Select(x => Lay.Signals[x]).Where(x => x.Type != "odstepowy").Select(x => Rys.PrzerwaZnaku(ZnakSyg(x))).DefaultIfEmpty(0).Max();
        if (pod == 0 && Rys.PrzerwaZnaku(Znak.Wykolejnica) is > 0 and var pw && Lay.Derailers.Values.Any(x => x.Node == node)) pod = pw;
        if (pod > 0) return pod;
        bool odst = n.Signals.Any(x => Lay.Signals[x].Type == "odstepowy");
        // szlak z edytora zobrazowania: przerwa tylko tam, gdzie postawił ją człowiek (granice odstępów jak na obrazie)
        if (e.Szlak && Lay.SzlakGaps != null && n.Switch == null)
            return !Lay.SzlakGaps.Contains(node) || n.Edges.Count < 2 ? 0 : odst ? 3 : Rys.PolStyku;
        // układ z zob_do_suk.py (pulpit zdalny SimRail): przerwa tylko tam, gdzie postawiono ją w edytorze – jak na obrazie i w EBI gry
        if (Lay.Gaps != null && n.Switch == null)
            return !Lay.Gaps.Contains(node) || n.Edges.Count < 2 ? 0 : odst ? 3 : Rys.PolStyku;
        if (odst) return 3;
        if (n.Switch != null || n.Edges.Count < 2) return 0;
        // przerwa izolacyjna tylko na prostym przejściu toru; na załamaniu łącznika (ukos → pion) tor rysowany jest w sposób ciągły
        var other = n.Edges.Where(x => x != e.Id && Lay.Edges[x].Sec != e.Sec).ToList();
        if (other.Count == 0) return 0;
        var t1 = Tangent(e, node);
        return other.Any(x => { var t2 = Tangent(Lay.Edges[x], node); return t1.X * t2.X + t1.Y * t2.Y < -0.96; }) ? Rys.PolStyku : 0;
    }

    /// <summary>
    /// Szlak z edytora zobrazowania: zajęty odcinek w tym samym kawałku szlaku między przerwami z obrazu (null – żaden albo zajęty jest
    /// odcinek tego toru). Kawałek szlaku bez przerwy pulpit pokazuje jako całość – zajęcie jednego odcinka zajmuje cały kawałek.
    /// </summary>
    string OdstepZajety(Station L, Edge e)
    {
        var S = Ind; if (S.SecOcc(e.Sec)) return null;
        var seen = new HashSet<string> { e.Id }; var todo = new Stack<Edge>(); todo.Push(e);
        while (todo.Count > 0)
        {
            var c = todo.Pop();
            if (c.Sec != e.Sec && S.SecOcc(c.Sec)) return c.Sec;
            foreach (var nid in new[] { c.A, c.B })
            {
                var n = L.Nodes[nid];
                if (L.SzlakGaps.Contains(nid) || n.Switch != null || n.Signals.Any(x => L.Signals[x].Type != "odstepowy")) continue;
                foreach (var x in n.Edges)
                    if (L.Edges[x] is { Szlak: true, Link: false } xe && seen.Add(x)) todo.Push(xe);
            }
        }
        return null;
    }

    /// <summary>
    /// Tory do zaznaczania (Ie-104 § 8 pkt 1 ust. 2 lit. m). Gra melduje zaznaczanie per obwód, a w odcinku zwrotnicowym obwód
    /// obejmuje też odgałęzienia, którymi przebieg nie biegnie. Zaznaczane są więc tylko tory drogi jazdy: tory zaznaczanych
    /// odcinków połączone przez zwrotnice (zaznaczone odgałęzienie, przy obu – położenie docelowe); część, która dzieli odcinek
    /// z większą częścią, odpada.
    /// </summary>
    HashSet<string> ZnaczoneTory()
    {
        var L = Lay; var S = Ind;
        var tory = L.Edges.Values.Where(e => e.Sec != null && S.Secs.TryGetValue(e.Sec, out var s) && s.Mark != null).Select(e => e.Id).ToHashSet();
        if (tory.Count == 0) return tory;
        // tory drogi podane w meldunku: przebieg w trakcie nastawiania z własnego komputera zależności (Simulator.Publish) albo
        // droga wariantu z pulpitu zdalnego SimRail (SimRailSession, klucz ZnaczenieSimRail); heurystyka tylko dla odcinków zaznaczanych spoza wariantów (rezerwa)
        var zWariantu = new HashSet<string>(StringComparer.Ordinal);
        var zMeldunku = S.Routes.Where(kv => kv.Key == ZnaczenieSimRail || kv.Value.State == "setting").SelectMany(kv => kv.Value.Edges).ToHashSet(StringComparer.Ordinal);
        if (zMeldunku.Count > 0)
        {
            zWariantu.UnionWith(zMeldunku.Where(tory.Contains));
            var objete = zMeldunku.Select(e => L.Edges.TryGetValue(e, out var ed) ? ed.Sec : null).Where(x => x != null).ToHashSet();
            tory.RemoveWhere(t => objete.Contains(L.Edges[t].Sec));
            if (tory.Count == 0) return zWariantu;
        }
        var droga = DrogaZnaczona(tory);
        var wynik = droga.Count > 0 ? droga : ZnaczoneCzesci(tory);
        wynik.UnionWith(zWariantu);
        return wynik;
    }

    /// <summary>
    /// Droga zaznaczania od semafora początkowego (SigInd.Setting): przejście w kierunku jazdy po torach, na zwrotnicy z ostrza
    /// na odgałęzienie (z odgałęzienia tylko na ostrze), w węźle bez zwrotnicy tylko na wprost (nie skręca na skrzyżowaniu).
    /// Wybierana jest kontynuacja z największą liczbą zaznaczonych torów (równe – zgodna z położeniem / celem przekładania);
    /// przez najwyżej 8 kolejnych torów niezaznaczonych (tory bez obwodu w grze) droga przechodzi, kończy się na ostatnim
    /// zaznaczonym. Odgałęzienia odcinków zwrotnicowych i ochrona boczna nie leżą na takim przejściu.
    /// </summary>
    HashSet<string> DrogaZnaczona(HashSet<string> znacz)
    {
        var L = Lay; var S = Ind;
        var wynik = new HashSet<string>(StringComparer.Ordinal);
        string Wezel(string id) => id.EndsWith("_r", StringComparison.Ordinal) && L.Nodes.ContainsKey(id[..^2]) ? id[..^2] : id;
        IEnumerable<string> TorWezla(string id) => L.Nodes[id].Edges.Concat(L.Nodes.TryGetValue(id + "_r", out var nr) ? nr.Edges : Enumerable.Empty<string>()).Distinct();
        List<string> Dalej(string eid, string wezel)
        {
            var w = Wezel(wezel); var n = L.Nodes[w];
            if (n.Switch != null && L.Switches.TryGetValue(n.Switch, out var sw) && (eid == sw.Tip || eid == sw.Plus || eid == sw.Minus))
            {
                if (eid != sw.Tip) return sw.Tip != null ? new List<string> { sw.Tip } : new();
                var pos = S.Sws.TryGetValue(sw.Num, out var sv) ? sv.Moving?.Target ?? sv.Pos : "+";
                var kol = pos == "-" ? new[] { sw.Minus, sw.Plus } : new[] { sw.Plus, sw.Minus };
                return kol.Where(x => x != null).ToList();
            }
            var t1 = Tangent(L.Edges[eid], L.Edges[eid].A == wezel ? L.Edges[eid].A : L.Edges[eid].B);
            var inne = TorWezla(w).Where(x => x != eid).ToList();
            if (inne.Count <= 1) return inne;
            return inne.Where(x => { var e = L.Edges[x]; var t2 = Tangent(e, Wezel(e.A) == w ? e.A : e.B); return t1.X * t2.X + t1.Y * t2.Y < -0.5; }).ToList();
        }
        int kroki = 0;
        // najlepsza kontynuacja za torem eid wjeżdżającym do węzła: (liczba zaznaczonych, tory do ostatniego zaznaczonego)
        (int Ile, List<string> Tory) Szukaj(string eid, string wezel, int przerwa, HashSet<string> byly)
        {
            var best = (Ile: 0, Tory: new List<string>());
            if (++kroki > 20000) return best;
            foreach (var nx in Dalej(eid, wezel))
            {
                if (!L.Edges.TryGetValue(nx, out var e) || byly.Contains(nx)) continue;
                bool z = znacz.Contains(nx);
                int p = z ? 0 : przerwa + 1;
                if (p > 8) continue;
                var w = Wezel(wezel);
                var drugi = Wezel(e.A) == w ? e.B : e.A;
                byly.Add(nx);
                var (ile, tory) = Szukaj(nx, drugi, p, byly);
                byly.Remove(nx);
                if (z) ile++;
                if (ile == 0) continue;                                  // za tym torem nic zaznaczonego
                if (ile > best.Ile) best = (ile, new List<string> { nx }.Concat(tory).ToList());
            }
            return best;
        }
        foreach (var (nazwa, sd) in L.Signals)
        {
            if (!S.Sigs.TryGetValue(nazwa, out var g) || !g.Setting || sd.Ahead == null || !L.Edges.TryGetValue(sd.Ahead, out var ea) || sd.Node == null) continue;
            var drugi = Wezel(ea.A) == Wezel(sd.Node) ? ea.B : ea.A;
            var byly = new HashSet<string> { sd.Ahead };
            var (ile, tory) = Szukaj(sd.Ahead, drugi, znacz.Contains(sd.Ahead) ? 0 : 1, byly);
            if (ile == 0 && !znacz.Contains(sd.Ahead)) continue;
            wynik.Add(sd.Ahead); wynik.UnionWith(tory);
        }
        return wynik;
    }

    /// <summary>Zaznaczanie bez semafora początkowego: części połączone przez zwrotnice, bez odgałęzień odcinków drogi.</summary>
    HashSet<string> ZnaczoneCzesci(HashSet<string> zbiorTorow)
    {
        var L = Lay; var S = Ind;
        var tory = zbiorTorow.ToList();
        var wynik = new HashSet<string>(StringComparer.Ordinal);
        if (tory.Count == 0) return wynik;
        var zbior = tory.ToHashSet();
        var rodzic = tory.ToDictionary(t => t, t => t);
        string Korzen(string t) { while (rodzic[t] != t) t = rodzic[t] = rodzic[rodzic[t]]; return t; }
        string Wezel(string id) => id.EndsWith("_r", StringComparison.Ordinal) && L.Nodes.ContainsKey(id[..^2]) ? id[..^2] : id;
        foreach (var n in L.Nodes.Values)
        {
            if (Wezel(n.Id) != n.Id) continue;
            var przy = n.Edges.Concat(L.Nodes.TryGetValue(n.Id + "_r", out var nr) ? nr.Edges : Enumerable.Empty<string>()).Where(zbior.Contains).Distinct().ToList();
            if (przy.Count < 2) continue;
            var sw = n.Switch != null ? L.Switches.GetValueOrDefault(n.Switch) : null;
            string czynne = null;
            // w trakcie nastawiania zwrotnica bywa jeszcze w starym położeniu (Żabieniec 33, 34 przy przebiegu K → S): zaznaczone
            // tylko jedno odgałęzienie – to ono; oba zaznaczone (ochrona boczna, Koluszki 67b) – rozstrzyga położenie (cel przekładania)
            if (sw != null)
            {
                bool p = sw.Plus != null && zbior.Contains(sw.Plus), m = sw.Minus != null && zbior.Contains(sw.Minus);
                if (p != m) czynne = p ? sw.Plus : sw.Minus;
                else if (S.Sws.TryGetValue(sw.Num, out var w)) czynne = (w.Moving?.Target ?? w.Pos) == "-" ? sw.Minus : sw.Plus;
            }
            for (int i = 0; i < przy.Count; i++)
                for (int j = i + 1; j < przy.Count; j++)
                {
                    string a = przy[i], b = przy[j];
                    if (sw != null)
                    {
                        bool zwA = a == sw.Tip || a == sw.Plus || a == sw.Minus, zwB = b == sw.Tip || b == sw.Plus || b == sw.Minus;
                        if (zwA && zwB && !(a == sw.Tip && b == czynne || b == sw.Tip && a == czynne)) continue;
                    }
                    rodzic[Korzen(a)] = Korzen(b);
                }
        }
        // części od największej (liczba odcinków, potem długość); część odpada, gdy dzieli odcinek z częścią już przyjętą – to
        // odgałęzienie odcinka zwrotnicowego, przez który biegnie droga. Gra zaznacza też tory ochrony bocznej (Koluszki: łącznik
        // t40235 67a → 67b przy przebiegu przez 67b na wprost), które z kawałkiem iz67 przy 67a tworzą osobną część. Część
        // z własnymi odcinkami zostaje (Koluszki iz116/119/121 przy J2 – odcięta przez położenie 116 z gry)
        var czesci = tory.GroupBy(Korzen).Select(g => (Tory: g.ToList(), Odc: g.Select(t => L.Edges[t].Sec).ToHashSet()))
                         .OrderByDescending(c => c.Odc.Count).ThenByDescending(c => c.Tory.Sum(t => L.Edges[t].Len)).ToList();
        var zajete = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in czesci)
        {
            if (c.Odc.Overlaps(zajete)) continue;
            wynik.UnionWith(c.Tory); zajete.UnionWith(c.Odc);
        }
        return wynik;
    }

    /// <summary>Kierunek toru wychodzącego z węzła (wektor jednostkowy od węzła).</summary>
    static Vector Tangent(Edge e, string node)
    {
        var p = e.A == node ? (e.Pts[0], e.Pts[1]) : (e.Pts[^1], e.Pts[^2]);
        var v = new Vector(p.Item2.X - p.Item1.X, p.Item2.Y - p.Item1.Y);
        return v.Length > 0 ? v / v.Length : v;
    }

    static void Shorten(List<Point> pts, double a, double b)
    {
        if (pts.Count < 2) return;
        if (a > 0) { var v = pts[1] - pts[0]; if (v.Length > a + 1) pts[0] = pts[0] + v / v.Length * a; }
        if (b > 0) { var v = pts[^2] - pts[^1]; if (v.Length > b + 1) pts[^1] = pts[^1] + v / v.Length * b; }
    }
    /// <summary>Punkty toru od węzła <paramref name="node"/> wzdłuż toru na długości <paramref name="len"/> (pierwszy – węzeł).</summary>
    static List<Point> Along(Station L, string edge, string node, double len)
    {
        var e = L.Edges[edge];
        var pts = e.Pts.Select(p => new Point(p.X, p.Y)).ToList();
        if (e.B == node) pts.Reverse();
        var res = new List<Point> { pts[0] };
        for (int i = 1; i < pts.Count && len > 0; i++)
        {
            var v = pts[i] - pts[i - 1]; if (v.Length < 1e-6) continue;
            if (v.Length >= len) { res.Add(pts[i - 1] + v / v.Length * len); break; }
            res.Add(pts[i]); len -= v.Length;
        }
        return res;
    }

    static void DrawPoly(DrawingContext dc, Pen pen, List<Point> pts)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open()) { ctx.BeginFigure(pts[0], false, false); ctx.PolyLineTo(pts.Skip(1).ToList(), true, true); }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    /// <summary>
    /// Barwa toru w odcinku utwierdzonym: tylko na drodze jazdy i drodze ochronnej przebiegu, który odcinek utwierdza – pozostałe
    /// tory odcinka (np. drugi tor w odcinku zwrotnicowym grupy rozjazdów) szare (Ie-104 § 8 pkt 8 ust. 2 lit. c). Przy dwóch
    /// przebiegach dopuszczonych zależnością specjalną każdy tor ma barwę swojego przebiegu. Zajętość – na całym odcinku.
    /// </summary>
    Brush LockedEdge(Edge e, Brush col)
    {
        var s = Ind.Secs[e.Sec];
        bool zaj = s.TrainOcc && PokazZaj(e.Sec);
        // zajętość – na całym odcinku (licznik osi nie mówi, na którym torze grupy jest pojazd); z SimRail – tylko na torach
        // połączonych z resztą zajętości (SimRailSession.DrogaZGry), pozostałe tory odcinka jak bez zajętości
        if (zaj && Ind.Routes.TryGetValue(ZajetoscSimRail, out var zr) && zr.Edges.Count > 0 && !zr.Edges.Contains(e.Id))
            col = s.LockType == "train" ? Green : s.LockType is "shunt" or "overlap" ? Yellow : Grey;
        else if (zaj) return col;
        // tor odcinka bez obwodu gry między częściami drogi / zajętości z SimRail (most) – barwa drogi
        if (s.Lock == null && !s.TrainOcc && s.Fault == null && !s.NoData)
        {
            if (PokazZaj(e.Sec) && Ind.Routes.TryGetValue(ZajetoscSimRail, out var zm) && zm.Edges.Contains(e.Id)) return Red;
            if (Ind.Routes.TryGetValue("simrail", out var dm) && dm.Edges.Contains(e.Id)) return Green;
        }
        if (s.NoData || s.Lock == null || s.Fault != null) return col;
        foreach (var uid in new[] { s.Lock }.Concat(s.Shared ?? new()))
        {
            if (!Ind.Routes.TryGetValue(uid, out var r) || r.Edges.Count == 0) return col;     // brak drogi w meldunku – jak dawniej
            bool own = uid == s.Lock;
            if (r.Edges.Contains(e.Id)) return own ? col : r.Type == "P" ? Green : Yellow;
            if (r.OverlapEdges.Contains(e.Id)) return own ? col : Yellow;
        }
        return Grey;
    }

    /// <summary>Czy zajętość odcinka ma być widoczna na pulpicie (opcja odcinka w edytorze UT, domyślnie tak).</summary>
    bool PokazZaj(string sec) => !(Lay.Sections.TryGetValue(sec, out var sd) && sd.BezZajetosci);

    Brush SecBrush(string sec)
    {
        var s = Ind.Secs[sec];
        if (s.NoData) return White;
        if (s.Fault == "usterka") return BlinkOn ? White : Red;      // uszkodzone urządzenie kontroli niezajętości (Ie-104 § 8 pkt 1 ust. 2 lit. b)
        if (s.Fault == "reset") return BlinkOn ? Red : Grey;
        if (s.Fault == "await") return DarkRed;
        if ((s.TrainOcc || s.Fault == "occ") && PokazZaj(sec)) return Red;
        if (s.TimeRel != null) return Magenta;
        if (s.LockType == "train") return Green;
        if (s.LockType is "shunt" or "overlap") return Yellow;
        return Grey;
    }

    /// <summary>
    /// Sygnalizatory w osi toru, ostrzem w kierunku, dla którego podają sygnały (Ie-104 § 8 pkt 3–5).
    /// Opis z prawej strony patrząc w kierunku wskazanym (w prawo – pod torem, w lewo – nad torem); pociągowe żółte, tarcze turkusowe (sam numer).
    /// </summary>
    /// <summary>Miejsce nazwy sygnalizatora: z edytora zobrazowania (<see cref="SignalDef.Lbl"/>) albo domyślne – nad / pod symbolem.</summary>
    (double X, double Y) OpisSyg(SignalDef s, double cx, double cy)
    {
        var v = s.Lbl != null ? new Vector(s.Lbl[0], s.Lbl[1]) : Rys.OpisZnaku(ZnakSyg(s), s.VDir);
        return (cx + v.X, cy + v.Y);
    }

    /// <summary>Rodzaj symbolu sygnalizatora na pulpicie (odstępowe nie mają symbolu).</summary>
    static Znak ZnakSyg(SignalDef s) => s.Type switch
    {
        "pk" => Znak.Pk, "to" or "sp" => Znak.Powtarzacz, "tm" => Znak.Tarcza, "wjazdowy" => Znak.Wjazdowy,
        _ => s.NoShunt ? Znak.SemaforPociagowy : Znak.Semafor,
    };

    /// <summary>Barwa symbolu sygnalizatora wg stanu (Ie-104 § 8 pkt 3) – na torze i w powtórzeniu stanu.</summary>
    Brush SigBrush(SigInd st)
    {
        if (st.NoData) return White;
        if (st.Aspect == Aspect.Sz) return BlinkOn ? White : Bg;
        if (st.Aspect == Aspect.Train) return Green;
        if (st.Aspect == Aspect.Shunt) return Yellow;
        if (st.Route != null || st.RouteEnd != null) return Red;                  // e) początkowy / końcowy utwierdzonego przebiegu
        if (st.Flank) return DarkRed;                                             // f) utwierdzony ochronnie w ochronie bocznej
        if (st.LampFault && st.FailAlarm || st.Dark) return BlinkOn ? Red : Bg;   // g) uszkodzona żarówka światła zabraniającego / ciemny
        if (st.Closed) return Magenta;                                            // h) zamknięty indywidualnie
        if (st.Local) return Cyan;                                                // j) nastawianie miejscowe
        return Grey;
    }

    void DrawSignal(DrawingContext dc, SignalDef s, double dpi)
    {
        var S = Ind; var st = S.Sigs[s.Name]; var n = Lay.Nodes[s.Node];
        double d = s.VDir, cx = n.X, cy = n.Y;     // zwrot na rysunku pulpitu (kierunek obowiązywania – s.Dir)
        if (s.Type == "odstepowy")
        {
            // szlak jak na pulpicie: odstępy rozdzielone przerwami, nad torem numer sygnalizatora odstępowego dla kierunku
            // ustawionego (w stanie neutralnym – zasadniczego); bez symboli sygnalizatorów
            var bs = S.Blocks.GetValueOrDefault(s.Szlak); var bd = Lay.Blocks.GetValueOrDefault(s.Szlak);
            int show = bs != null && bs.Dir != 0 ? bs.Dir : bd != null && bd.DefDir != 0 ? bd.DefDir : 1;
            if (!Rys.NumeryOdstepowych || s.Dir != show || string.IsNullOrEmpty(s.Label)) return;
            Text(dc, s.Label, cx + d * 14, cy - 11, 8, SwLabel, true, dpi, Mono);
            return;
        }
        if (s.Type == "pk")
        {
            // PK – punkt końcowy przebiegu: mały trójkąt w osi toru; czerwony, gdy kończy się w nim nastawiony przebieg
            bool endHere = S.Routes.Values.Any(r => r.End == s.Name && r.State != "setting");
            var pc = endHere ? Red : Rys.BarwaPk;
            var (pkx, pky) = OpisSyg(s, cx, cy);
            Rys.Pk(dc, cx, cy, d, pc, pky < cy ? -1 : 1);
            if (!BezTm) Text(dc, Rys.TekstPk(s.Label), pkx, pky, Rys.RozmiarZnaku(Znak.Pk), Rys.BarwaOpisuPk(pc), true, dpi, Mono);
            return;
        }
        if (s.Type is "to" or "sp")
        {
            // powtarzacz: semafora (także SBL) albo informacji z sąsiedniej stacji – szlak: zielony, gdy jedzie pociąg w kierunku powtarzacza
            var main = s.Repeats != null && S.Sigs.TryGetValue(s.Repeats, out var m) ? m : null;
            Brush rc = main == null ? White : main.Aspect == Aspect.Train ? Green : Grey;
            if (main == null && s.Repeats != null && S.Blocks.TryGetValue(s.Repeats, out var rb))
                rc = rb.Dir == s.Dir && rb.TrainOn ? Green : Grey;
            // pulpit zdalny SimRail: powtarzacz, któremu gra sama podaje sygnał zezwalający – zielony jak w grze
            if (st.Aspect == Aspect.Train && !st.NoData) rc = Green;
            // barwa symbolu z pulpitu gry (WJ / WY): zieleń, czerwień (przebieg do powtarzacza bez sygnału) albo szary w spoczynku
            else if (!st.NoData && st.BarwaGry is { Length: 6 } bg && int.TryParse(bg, System.Globalization.NumberStyles.HexNumber, null, out var bv))
            {
                int br = bv >> 16 & 0xff, bgn = bv >> 8 & 0xff;
                rc = bgn >= 0x80 && br < 0x60 ? Green : br >= 0xa0 && bgn < 0x60 ? Red : Grey;
            }
            Rys.Powtarzacz(dc, cx, cy, d, rc, s.Type == "sp");
            var (rx, ry) = OpisSyg(s, cx, cy);
            if (!BezSem) Text(dc, s.Label, rx, ry, Rys.RozmiarZnaku(Znak.Powtarzacz), SigName, true, dpi, Mono);
            return;
        }
        if (s.Type == "wjazdowy" && s.NoSignalMark)
        {
            // blokada bez semafora wjazdowego: tylko trójkąt końca przebiegu wyjazdowego (z przerwą w torze), bez symbolu semafora i nazwy
            bool endR = S.Routes.Values.Any(r => r.EndNode == s.Node && r.State != "setting" && r.EndKind is "szlak" or "szlakM" or "gr");
            bool tgt = CeleNaObrazie.Contains("blk:" + s.Node);
            if (Rys.ZnakKoncaWyjazdu) dc.DrawRectangle(Bg, null, new Rect(cx + d * 15 - 6, cy - 4, 12, 8));
            if (tgt) TargetMark(dc, new Rect(cx + d * 15 - 7, cy - 8, 14, 16), "blk:" + s.Node);
            Rys.KoniecWyjazdu(dc, cx, cy, d, endR ? Red : tgt ? TargetSym : Grey);
            if (SelEnd == "blk:" + s.Node) EndFrame(dc, new Rect(cx + d * 15 - 8, cy - 9, 16, 18));
            return;
        }
        Brush c = SigBrush(st);
        // MOR-1 (wzór SPE): semafor, od którego każdy przebieg byłby sprzeczny z ułożonym – pierwszy odcinek przed nim
        // zamknięty w przebiegu albo w drodze ochronnej – ciemnoczerwony; tarcze manewrowe bez zmian
        if (c == Grey && Rys.SprzecznyCiemnoczerwony && s.Type is "wjazdowy" or "wyjazdowy" && !st.NoData
            && s.Ahead != null && Lay.Edges.TryGetValue(s.Ahead, out var przed) && przed.Sec != null
            && S.Secs.TryGetValue(przed.Sec, out var sp) && !sp.NoData && (sp.LockType != null || sp.Lock != null)) c = DarkRed;
        if (c == Grey && CeleNaObrazie.Contains(s.Name) && !CeleNaObrazie.Contains("blk:" + s.Node)) c = TargetSym;      // symbol na turkusowym polu – ciemny
        var pole = Rys.PoleZnaku(cx, cy, d, ZnakSyg(s)); var ramka = Rect.Inflate(pole, 1, 1);
        if (S.Pending?.Targets.Contains(s.Name) == true) dc.DrawRectangle(Orange, null, pole);
        else if (CeleNaObrazie.Contains(s.Name) && !CeleNaObrazie.Contains("blk:" + s.Node)) TargetMark(dc, pole, s.Name);
        if (s.Type == "tm")
            Rys.Tarcza(dc, cx, cy, d, c);
        else if (s.Type == "wjazdowy")
        {
            // funkcja końca przebiegu wyjazdowego (Ie-104 § 8 pkt 3 lit. f) – mały trójkąt skierowany przeciwnie
            bool endR = S.Routes.Values.Any(r => r.EndNode == s.Node && r.State != "setting" && r.EndKind is "szlak" or "szlakM" or "gr");
            // po stronie stacji, za semaforem, skierowany w stronę szlaku (jak na pulpicie); przerwa w torze pod trójkątem
            // możliwy koniec przebiegu na szlak: turkusowe kółko z kwadratem na trójkącie (najazd – kwadrat żółty), wybrany – ramka;
            // semafor bez trójkąta końca przebiegu (zobrazowanie: noEndMark) – trójkąt tylko przy wyborze końca i przy nastawionym przebiegu
            bool tgt = CeleNaObrazie.Contains("blk:" + s.Node);
            bool znak = !s.NoEndMark || tgt || endR || SelEnd == "blk:" + s.Node;
            Rys.Wjazdowy(dc, cx, cy, d, c, Bg, znak);
            if (tgt) TargetMark(dc, new Rect(cx + d * 15 - 7, cy - 8, 14, 16), "blk:" + s.Node);
            if (znak) Rys.KoniecWyjazdu(dc, cx, cy, d, endR ? Red : tgt ? TargetSym : Grey);
            if (SelEnd == "blk:" + s.Node) EndFrame(dc, new Rect(cx + d * 15 - 8, cy - 9, 16, 18));
        }
        else
        {
            // semafor z funkcją tarczy manewrowej (sygnały Ms2): pełny trójkąt na czele i otwarty grot za nim (Ie-104, symbol 52.6)
            Rys.Semafor(dc, cx, cy, d, c, !s.NoShunt);
        }
        if (SelStart == s.Name || SelObj == s.Name || SelEnd == s.Name)
        {
            if (SelObj == s.Name || SelStart == s.Name) RamkaOb(dc, ramka, SelObj != s.Name && Prepared); else EndFrame(dc, ramka);
        }
        else if (SelVia.Contains(s.Name)) dc.DrawRectangle(null, new Pen(Azure, 1.6), pole);
        // przebieg od tego sygnalizatora w trakcie nastawiania – turkusowa ramka (jak na pulpicie), droga jeszcze nie wyświetlona
        if (st.Setting && !Rys.DrogaPlanowana) dc.DrawRoundedRectangle(null, new Pen(SetFrame, 1.8), ramka, 3, 3);   // MOR-1: bez ramki, drogę pokazują linie przerywane
        RamkaUsterki(dc, st.Uszkodzony || !st.LampFault ? st.Usterka : null, st.Uszkodzony, pole);   // żarówka światła zabraniającego – czerwony migający, bez ramki
        var (sx0, sy0) = OpisSyg(s, cx, cy);
        if (!(s.Type == "tm" ? BezTm : BezSem)) Text(dc, s.Label, sx0, sy0, Rys.RozmiarZnaku(ZnakSyg(s)), s.Type == "tm" ? TmName : SigName, true, dpi, Mono);
    }


    double fontK = 1;
    /// <summary>Mnożnik opisów na planie (Ctrl+Shift +/−), niezależny od powiększenia obrazu.</summary>
    public double TekstK { get; set; } = 1;
    void Text(DrawingContext dc, string s, double x, double y, double size, Brush b, bool center, double dpi, Typeface tf, bool alignRight = false)
    {
        if (string.IsNullOrEmpty(s)) return;
        if (Overview && size < 14) return;                         // obraz poglądowy – bez drobnych opisów
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, Math.Max(1, size * fontK), b, dpi);
        double dx = center ? -ft.Width / 2 : alignRight ? -ft.Width : 0;
        dc.DrawText(ft, new Point(x + dx, y - ft.Height / 2));
    }
}

