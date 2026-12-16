// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Media;

namespace LcsWidzew.UI;

/// <summary>
/// Styl EbiScreen: kształty, barwy i czcionki pulpitu wg Ie-104 § 8 (wzory EbiScreen / SimRail) – jedno miejsce dla pulpitu symulatora (<see cref="PanelView"/>)
/// i edytora zobrazowania (EdytorZobrazowania2, PLAN_EDYTOR_ZOBRAZOWANIA_V2.md: „symbole rysuj tym samym kodem, nie kopią”).
/// Jednostki obrazu (1 j. = 1 px przy powiększeniu 1); symbol w osi toru poziomego, <c>d</c> = +1 / −1 – ostrze w prawo / w lewo
/// (edytor obraca układ współrzędnych dla torów ukośnych). Barwę stanu podaje wywołujący.
/// </summary>
public sealed class PulpitStylEbiScreen : PulpitStyl
{
    static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    static Typeface Arial() => new(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public override string Wyglad => null;
    public override ObudowaPulpitu Obudowa => ObudowaPulpitu.EbiScreen;

    // barwy wg Ie-104 § 4 ust. 12 tabela 1: stan podstawowy i opisy – ciemny szary 128/128/128; oznaczenia sygnalizatorów pociągowych
    // – żółty 255/255/0, tarcz manewrowych – turkusowy 0/255/255 (§ 8 pkt 3 ust. 3); przejazd otwarty – różowy 255/0/255 (§ 8 pkt 13)
    public override Brush Bg { get; } = B(0, 0, 0);
    public override Brush Grey { get; } = B(128, 128, 128);
    public override Brush SwLabel { get; } = B(128, 128, 128);
    public override Brush PlatformLine { get; } = B(0xb0, 0xb0, 0xb0);
    public override Brush SigName { get; } = B(255, 255, 0);
    public override Brush TmName { get; } = B(0, 255, 255);
    public override Brush CrossPink { get; } = B(255, 0, 255);
    public override Brush Label { get; } = B(0xd0, 0xd0, 0xd0);
    public override Brush White { get; } = B(255, 255, 255);
    public override Brush Dim2 { get; } = B(0x80, 0x80, 0x80);
    // barwy stanów wg Ie-104 § 4 ust. 12, tabela 1 (składowe RGB 0–255): czerwony 255/0/0, żółty 255/255/0, zielony 0/255/0, turkusowy 0/255/255,
    // różowy 255/0/255, szary 191/191/191, ciemny szary 128/128/128, pomarańczowy 255/191/0, odcień brązowego 204/89/0,
    // bladoturkusowy 0/191/191, lazurowy 0/191/255, ciemnoczerwony 128/0/0
    public override Brush BgSz { get; } = B(0x10, 0x18, 0x40);
    public override Brush Red { get; } = B(255, 0, 0);
    public override Brush Green { get; } = B(0, 255, 0);
    public override Brush Yellow { get; } = B(255, 255, 0);
    public override Brush Magenta { get; } = B(255, 0, 255);
    public override Brush DarkRed { get; } = B(128, 0, 0);
    public override Brush Cyan { get; } = B(0, 255, 255);
    public override Brush PaleCyan { get; } = B(0, 191, 191);
    public override Brush Brown { get; } = B(204, 89, 0);
    public override Brush Szary { get; } = B(191, 191, 191);
    public override Brush Azure { get; } = B(0, 191, 255);
    public override Brush Orange { get; } = B(255, 191, 0);
    public override Brush Dim { get; } = B(0x40, 0x40, 0x40);
    public override Brush SetFrame { get; } = B(0x20, 0xe0, 0xc0);
    public override Brush TargetSym { get; } = B(0x3a, 0x3a, 0x3a);
    public override Brush PolePociagu { get; } = B(0xa0, 0xa0, 0xa0);
    public override Typeface Mono { get; } = new("Consolas");
    public override Typeface MonoB { get; } = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    public override Typeface BlokadaFont { get; } = Arial();

    /// <summary>Połowa wysokości symbolu sygnalizatora [j.].</summary>
    const double H = 6.2;
    /// <summary>
    /// Grubość toru w stanie zasadniczym [j.]: jak w EbiScreen – GrM ok. 7 px przy odstępie torów 128 px na ekranie 2560 px, po przeliczeniu
    /// na jednostki obrazu gry (szer. 1920) ok. 5,3 j. (było 4,6 – uwaga właściciela 2026-12-08: „tory za cienkie”). Pulpit przy pomniejszeniu
    /// pogrubia tor, żeby na ekranie nie był cieńszy niż <c>PanelView.MinTorPx</c>.
    /// </summary>
    public override double Tor => 5.4;
    public override double TorPrzerywany => 4.5;
    public override double TorBezKontroli(double g) => g;
    public override DashStyle KreskiBezKontroli { get; } = new(new double[] { 2.2, 1.6 }, 0);
    public override double PolStyku => 1.8;
    public override double PrzerwaIglicy => 4;
    public override void PrzerwyRozjazdu(DrawingContext dc, Point wezel, IEnumerable<Vector> ramiona, Brush bg, double g) { }
    public override double StanNaTorze => 0;
    public override bool OknaPociagow => true;
    public override double PrzerwaZnaku(Znak z) => z is Znak.Wykolejnica or Znak.KoniecToru ? 0 : 9;
    public override Rect PoleZnaku(double cx, double cy, double d, Znak z)
    {
        double tipX = Ostrze(cx, d), x0 = Math.Min(tipX, tipX - d * 22);
        return new Rect(x0 - 3, cy - H - 4, 28, 2 * H + 8);
    }
    public override double RozmiarZwrotnicy => 9.5;
    public override double RozmiarToru => 9.5;
    public override double RozmiarOdcinka => 9;
    public override Brush NumerZwrotnicy => Grey;            // Ie-104 § 8 pkt 8 ust. 3 – stan podstawowy ciemny szary
    public override Vector OpisZnaku(Znak z, double d) => new(0, z switch
    {
        Znak.Pk => d > 0 ? 13 : -12,
        Znak.Powtarzacz => d > 0 ? 15 : -14,
        Znak.Wykolejnica => 17,
        Znak.KoniecToru => 15,
        _ => d > 0 ? 17 : -16,
    });
    public override double RozmiarZnaku(Znak z) => z switch { Znak.Pk or Znak.Powtarzacz => 8, Znak.Wykolejnica or Znak.KoniecToru => 9, _ => 10 };
    public override string TekstPk(string nazwa) => string.IsNullOrEmpty(nazwa) ? "PK" : nazwa.StartsWith("PK") ? nazwa : "PK " + nazwa;
    public override Brush BarwaOpisuPk(Brush symbol) => symbol;
    public override Brush BarwaPk => SwLabel;
    public override Point OpisPeronu(Rect r, string odmiana) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
    public override double RozmiarPeronu => 10;
    public override double RozmiarChlebka => 8;
    public override Brush BarwaNapisu => Grey;
    public override bool PlusPrzyNumerze => true;
    public override string NazwaObrazu(string nazwa) => (nazwa ?? "").ToUpperInvariant();
    public override double RozmiarNazwy => 20;
    public override Brush BarwaNazwy => SwLabel;
    public override double RozmiarDyzurnego => 10;

    /// <summary>Ostrze sygnalizatora pociągowego / tarczy (x) dla symbolu w punkcie <paramref name="cx"/>.</summary>
    static double Ostrze(double cx, double d) => cx + d * 8;

    /// <summary>Semafor: pełny trójkąt; z funkcją tarczy manewrowej (sygnały Ms2) – otwarty grot za nim (Ie-104, symbol 52.6).</summary>
    public override void Semafor(DrawingContext dc, double cx, double cy, double d, Brush c, bool manewrowy)
    {
        double tipX = Ostrze(cx, d);
        dc.DrawGeometry(c, null, PulpitGeometria.Tri(tipX, cy, d, H + 1, true));
        if (manewrowy) dc.DrawGeometry(null, new Pen(c, 2.4) { LineJoin = PenLineJoin.Miter }, PulpitGeometria.Chevron(tipX - d * 11.5, cy, d, H + 1, 9));
    }

    /// <summary>
    /// Semafor wjazdowy: pełny trójkąt i przerwa w torze pod trójkątem końca przebiegu wyjazdowego (rysowanym osobno – <see cref="KoniecWyjazdu"/>);
    /// <paramref name="koniec"/> = false – semafor bez końca przebiegu wyjazdowego (decyzja właściciela 2026-10-22: do wyboru przy semaforze), bez przerwy.
    /// </summary>
    public override void Wjazdowy(DrawingContext dc, double cx, double cy, double d, Brush c, Brush bg, bool koniec = true)
    {
        dc.DrawGeometry(c, null, PulpitGeometria.Tri(Ostrze(cx, d), cy, d, H + 1, true));
        if (koniec) dc.DrawRectangle(bg, null, new Rect(cx + d * 15 - 6, cy - 4, 12, 8));
    }

    public override bool ZnakKoncaWyjazdu => true;
    public override bool NumeryOdstepowych => true;
    /// <summary>Funkcja końca przebiegu wyjazdowego (Ie-104 § 8 pkt 3 lit. f) – mały trójkąt za semaforem wjazdowym, skierowany w stronę szlaku.</summary>
    public override void KoniecWyjazdu(DrawingContext dc, double cx, double cy, double d, Brush c) => dc.DrawGeometry(c, null, PulpitGeometria.Tri(cx + d * 18, cy, -d, 5, true));

    /// <summary>Tarcza manewrowa: pojedynczy otwarty grot.</summary>
    public override void Tarcza(DrawingContext dc, double cx, double cy, double d, Brush c) =>
        dc.DrawGeometry(null, new Pen(c, 2.4) { LineJoin = PenLineJoin.Miter }, PulpitGeometria.Chevron(Ostrze(cx, d), cy, d, H, 10));

    /// <summary>Powtarzacz: semafora (<paramref name="sp"/> – trójkąt obrysowany) albo tarcza ostrzegawcza (grot z kropką).</summary>
    public override void Powtarzacz(DrawingContext dc, double cx, double cy, double d, Brush c, bool sp)
    {
        if (sp) dc.DrawGeometry(null, new Pen(c, 1.6), PulpitGeometria.Tri(cx + d * 6, cy, d, H * 0.8, false));
        else { dc.DrawGeometry(null, new Pen(c, 1.8), PulpitGeometria.Chevron(cx + d * 6, cy, d, H * 0.8, 9)); dc.DrawEllipse(c, null, new Point(cx - d * 1, cy), 1.8, 1.8); }
    }

    /// <summary>PK – punkt końcowy przebiegu: mały trójkąt w osi toru.</summary>
    public override void Pk(DrawingContext dc, double cx, double cy, double d, Brush c, double strona) => dc.DrawGeometry(null, new Pen(c, 1.6), PulpitGeometria.Tri(cx + d * 5, cy, d, 4.5, false));

    /// <summary>Kozioł oporowy: nawias zamykający koniec toru, otwarty w stronę toru (<paramref name="od"/> – na zewnątrz toru).</summary>
    public override void Koziol(DrawingContext dc, double x, double y, int od, Brush c, bool bezKontroli)
    {
        double bx = x + od * 1, t = -od * 6;
        var pen = new Pen(c, 2.4) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square };
        dc.DrawLine(pen, new Point(bx, y - 8), new Point(bx, y + 8));
        dc.DrawLine(pen, new Point(bx, y - 8), new Point(bx + t, y - 8));
        dc.DrawLine(pen, new Point(bx, y + 8), new Point(bx + t, y + 8));
    }

    /// <summary>Znacznik końca przebiegu manewrowego (półkole, Ie-104 § 8 pkt 6).</summary>
    public override void ZnacznikKonca(DrawingContext dc, double x, double y, int od, Brush tor, Brush znak)
    {
        dc.DrawLine(new Pen(tor, 3), new Point(x, y - 7), new Point(x, y + 7));
        if (znak == null) return;
        var g = new StreamGeometry();
        using (var ctx = g.Open()) { ctx.BeginFigure(new Point(x - 6, y - 9), false, false); ctx.ArcTo(new Point(x + 6, y - 9), new Size(6, 6), 0, false, SweepDirection.Clockwise, true, false); }
        dc.DrawGeometry(null, new Pen(znak, 1.6), g);
    }

    /// <summary>Wykolejnica: prostokąt w poprzek toru.</summary>
    public override void Wykolejnica(DrawingContext dc, double x, double y, Brush c) => dc.DrawRectangle(c, null, new Rect(x - 2.5, y - 9, 5, 18));

    /// <summary>Przerwa izolacyjna w torze (jak przerwa między odcinkami na pulpicie – 1,8 j. z każdej strony styku).</summary>
    public override void Przerwa(DrawingContext dc, double x, double y, Brush bg) => dc.DrawRectangle(bg, null, new Rect(x - 1.8, y - 4, 3.6, 8));

    /// <summary>Oznaczenie końca linii przejazdu: „Y” – rozwidlenie, „T” – poprzeczka.</summary>
    public override void KoniecPrzejazdu(DrawingContext dc, double x, double y, int side, string kind = "Y", Brush barwa = null)
    {
        var p = new Pen(barwa ?? CrossPink, 2.6);
        dc.DrawLine(p, new Point(x, y), new Point(x, y + side * 14));
        if (kind == "T") { dc.DrawLine(p, new Point(x - 6, y), new Point(x + 6, y)); return; }
        dc.DrawLine(p, new Point(x, y + side * 10), new Point(x - 6, y + side * 16));
        dc.DrawLine(p, new Point(x, y + side * 10), new Point(x + 6, y + side * 16));
    }

    /// <summary>Linia przejazdu w poprzek torów z oznaczeniami końców (od <paramref name="y0"/> do <paramref name="y1"/>).</summary>
    /// <param name="konce">Barwa oznaczeń końców (rogatek), gdy inna niż linii – np. żółta przy utwierdzeniu w przebiegu (Ie-104 § 13 „3a”).</param>
    public override void Przejazd(DrawingContext dc, double x, double y0, double y1, string kind = "Y", Brush barwa = null, Brush konce = null, IReadOnlyList<double> tory = null)
    {
        dc.DrawLine(new Pen(barwa ?? CrossPink, 3), new Point(x, y0 + 14), new Point(x, y1 - 14));
        KoniecPrzejazdu(dc, x, y0, -1, kind, konce ?? barwa); KoniecPrzejazdu(dc, x, y1, 1, kind, konce ?? barwa);
    }

    /// <summary>
    /// Ikona nastawni nad punktem napisu (<paramref name="x"/>, <paramref name="y"/> – środek skrótu posterunku) w skali <paramref name="k"/>
    /// (1 – 22 × 15 j. jak dotąd); skrót w cudzysłowie rysuje wywołujący, środek 3·k j. pod punktem.
    /// </summary>
    public override void Nastawnia(DrawingContext dc, double x, double y, double k, Brush c)
    {
        var ip = new Pen(c, 1.4 * k);
        dc.DrawRectangle(null, ip, new Rect(x - 11 * k, y - 22 * k, 22 * k, 15 * k));
        dc.DrawRectangle(null, ip, new Rect(x - 7 * k, y - 19 * k, 14 * k, 6 * k));
        dc.DrawEllipse(c, null, new Point(x, y - 10 * k), 1.6 * k, 1.6 * k);
    }

    /// <summary>Obrys ikony nastawni ze skrótem (zaznaczenie, trafienie) – <paramref name="szer"/> – szerokość skrótu [j.].</summary>
    /// <summary>Stan przejazdu ze źródła wg Ie-104 § 13: brak danych – biały, otwarty – różowy, rogatki w ruchu – różowy migający, zamknięty – szary,
    /// uszkodzony – czerwony na przemian z białym; bez stanu w symulatorze – barwa rysunku.</summary>
    public override Brush BarwaPrzejazdu(string rodzaj, string stan, bool znany, bool miga) => !znany ? CrossPink : stan switch
    {
        "zamkniety" => Grey,
        "zamykanie" or "otwieranie" => miga ? CrossPink : Bg,
        "uszkodzony" => miga ? Red : White,
        null => White,
        _ => CrossPink,
    };
    /// <summary>Nazwa obok górnego końca linii, od lewej.</summary>
    public override IReadOnlyList<(string Tekst, Point P, double Rozm, bool Srodek)> NapisyPrzejazdu(double x, double y0, string nazwa, string km, string rodzaj) =>
        new[] { (nazwa, new Point(x + 8, y0 - 4), 8.0, false) };
    public override Brush BarwaNapisuPrzejazdu(bool znany, Brush linia) => znany ? Grey : linia;
    public override bool SkrotNastawni => true;
    /// <summary>Wskaźników stacji EbiScreen nie ma – znak błędu.</summary>
    public override void WskaznikStacji(DrawingContext dc, string rodzaj, double x, double y, StanWskaznika s, Action<string, Point, double, Brush, bool> tekst) => Nieznany(dc, x, y);
    public override Rect PoleWskaznika(string rodzaj, double x, double y, string nazwa) => new(x - 8, y - 8, 16, 16);
    public override Rect NastawniaObrys(double x, double y, double k, double szer) { double w = Math.Max(34 * k, szer + 6); return new Rect(x - w / 2, y - 26 * k, w, 41 * k); }

    /// <summary>
    /// Chlebek (edytor zobrazowania, wzór „300k”): półkole z podstawą tuż nad punktem toru (<paramref name="dir"/> −1 – pod torem);
    /// opis (turkusowy, <see cref="TmName"/>) rysuje wywołujący.
    /// </summary>
    public override void Chlebek(DrawingContext dc, double x, double y, int dir, Brush c)
    {
        double r = 5, yb = y - dir * 3;
        var pen = new Pen(c, 1.4) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        var g = new StreamGeometry();
        using (var sg = g.Open())
        {
            sg.BeginFigure(new Point(x - r, yb), false, true);
            sg.ArcTo(new Point(x + r, yb), new Size(r, r), 0, false, dir > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    /// <summary>Pióro linii bez znaczenia ruchowego (ramka okręgu): przerywana albo ciągła, jasnoszara.</summary>
    public override Pen PioroLinii(bool przerywana, Brush c = null)
    {
        var p = new Pen(c ?? Label, 1.6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter };
        if (przerywana) p.DashStyle = new DashStyle(new double[] { 4, 3 }, 0);
        return p;
    }

    /// <summary>Peron: prostokąt z podwójną ramką (napis rysuje wywołujący).</summary>
    public override void Peron(DrawingContext dc, Rect r, string odmiana)
    {
        dc.DrawRectangle(null, new Pen(PlatformLine, 1.4), r);
        dc.DrawRectangle(null, new Pen(PlatformLine, 0.8), new Rect(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6));
    }

    /// <summary>Grot strzałki blokady liniowej (Ie-104 § 8 pkt 17): ostrze w <paramref name="tip"/>, oś <paramref name="u"/>, zwrot <paramref name="toward"/> (±1).</summary>
    public override void GrotBlokady(DrawingContext dc, Point tip, Vector u, double toward, Brush c)
    {
        var back = tip - u * (toward * 10); var nrm = new Vector(-u.Y, u.X) * 6.5;
        var g = new StreamGeometry();
        using (var ctx = g.Open()) { ctx.BeginFigure(tip, true, true); ctx.LineTo(back + nrm, true, false); ctx.LineTo(back - nrm, true, false); }
        g.Freeze(); dc.DrawGeometry(c, null, g);
    }

    /// <summary>
    /// Strzałka blokady w stanie neutralnym (szara dwustronna) ze środkiem w <paramref name="srodek"/> – jak na pulpicie: wycięcie toru od 18 j.
    /// przed do 18 j. za środkiem, trzon ±7 j., groty ±16 j. (PanelView: d0..d1 = 14..46 od granicy, środek 30 j.).
    /// </summary>
    public override void StrzalkaNeutralna(DrawingContext dc, Point srodek, Vector u, Brush c, Brush bg)
    {
        dc.DrawLine(new Pen(bg, 9) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, srodek - u * 18, srodek + u * 18);
        dc.DrawLine(new Pen(c, 6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, srodek - u * 4, srodek + u * 4);
        GrotBlokady(dc, srodek + u * 16, u, 1, c); GrotBlokady(dc, srodek - u * 16, u, -1, c);
    }

    /// <summary>Strzałka w osi toru – rysuje ją PanelView razem z oznaczeniem szlaku i lampkami.</summary>
    public override bool StrzalkaNadTorem => false;
    /// <summary>Ten sam kształt co w PanelView.DrawBlock (od granicy: d0..d1 = 14..46, środek 30 j.); PanelView go nie woła.</summary>
    public override void StrzalkaBlokady(DrawingContext dc, Point srodek, Vector u, int zwrot, Brush grot, Brush trzon)
    {
        Point P(double d) => srodek + u * (d - 30);
        var shaft = new Pen(trzon, 6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        // grot i trzon rozdzielone przerwą 2 j. (Ie-104 § 8 pkt 16–19)
        if (zwrot == 0) { dc.DrawLine(new Pen(grot, 6) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, P(26), P(34)); GrotBlokady(dc, P(46), u, 1, grot); GrotBlokady(dc, P(14), u, -1, grot); }
        else if (zwrot > 0) { dc.DrawLine(shaft, P(14), P(34)); GrotBlokady(dc, P(46), u, 1, grot); }
        else { dc.DrawLine(shaft, P(26), P(46)); GrotBlokady(dc, P(14), u, -1, grot); }
    }
    public override Rect PoleStrzalki(Point srodek) => new(srodek.X - 18, srodek.Y - 8, 36, 16);

    /// <summary>Tło pod numerem toru w przerwie linii.</summary>
    public override Rect PoleNumeruToru(double x, double y, string tekst) => new(x - 10, y - 6, 20, 12);

    // ---- skosy rozjazdów jak w EbiScreen (zrzuty GrM SimRail, klatki ISDR Anastazów; 2026-12-03) ----

    /// <summary>Odległość cięcia nieczynnego ramienia od osi toru [j.] przy grubości <paramref name="g"/>: pół grubości toru i przerwa ok. 1,7 grubości (GrM: 3 + 10 px przy torze 6 px).</summary>
    public override double CiecieOdst(double g) => 2.2 * g;
    /// <summary>Wysokość stopki 45° na końcu uciętego ramienia [j.] przy grubości <paramref name="g"/> (GrM: ok. 5 px przy torze 6 px).</summary>
    public override double Stopka(double g) => 0.87 * g;

    /// <summary>
    /// Przedłużenie końca toru [j.] w węźle bez przerwy, gdy tor skręca. Oba tory przedłużone tak (płaski koniec) schodzą się w ostry
    /// narożnik – fazka 45° jak w EbiScreen, nie zaokrąglenie. Kierunki – od węzła w głąb każdego toru.
    /// </summary>
    public override double Naroznik(Vector odWezla, Vector sasiadOdWezla, double grubosc)
    {
        if (odWezla.Length < 1e-9 || sasiadOdWezla.Length < 1e-9) return 0;
        odWezla.Normalize(); sasiadOdWezla.Normalize();
        double skret = Math.Acos(Math.Clamp(-(odWezla * sasiadOdWezla), -1, 1));     // 0 – na wprost
        if (skret < 0.01) return 0;
        return skret > Math.PI * 0.6 ? grubosc / 2 : grubosc / 2 * Math.Tan(skret / 2);
    }

    /// <summary>
    /// Nieczynne ramię rozjazdu wychodzące ukosem – jak w EbiScreen: ucięte poziomo w odległości <see cref="CiecieOdst"/> od osi toru,
    /// z krótką stopką 45° skierowaną do rozjazdu. <paramref name="odWezla"/> – łamana ramienia od węzła rozjazdu [j.].
    /// Wynik: pas do wycięcia z rysunku ramienia, a gdy cięcie wypada na pionie (krótki ukos) – stopka do dorysowania (ta sama barwa
    /// i grubość) z własnym pasem. null – ramię wychodzi poziomo albo jest za krótkie (wtedy zwykła przerwa wzdłuż toru).
    /// </summary>
    public override (Rect Pas, List<Point> Stopka, Rect PasStopki)? Ciecie(IList<Point> odWezla, double odst, double g)
    {
        double stopkaH = Stopka(g);
        if (odWezla.Count < 2) return null;
        var p0 = odWezla[0]; var s0 = odWezla[1] - p0;
        if (s0.Length < 1e-6 || Math.Abs(s0.Y) < 0.3 * Math.Abs(s0.X)) return null;
        double v = Math.Sign(s0.Y), t = odst + stopkaH;
        Rect Pas(double h, double x) => new(Math.Min(p0.X, x) - 30, p0.Y - h, Math.Abs(p0.X - x) + 60, 2 * h);
        for (int i = 0; i + 1 < odWezla.Count; i++)
        {
            Point a = odWezla[i], b = odWezla[i + 1];
            double da = (a.Y - p0.Y) * v, db = (b.Y - p0.Y) * v;
            if (db < t || da >= t) continue;
            var s = b - a;
            var j = a + s * ((t - da) / (db - da));
            // cięcie na ukosie – stopką jest sam ukos
            if (Math.Abs(s.X) > 0.3 * Math.Abs(s.Y)) return (Pas(odst, j.X), null, Rect.Empty);
            double sx = Math.Sign(p0.X - j.X);
            if (sx == 0) return (Pas(odst, j.X), null, Rect.Empty);
            // cięcie na pionie (ukos krótszy niż przerwa): pion ucięty na wysokości stopki, stopka 45° w stronę rozjazdu
            double k = stopkaH + g;
            var stopka = new List<Point> { new(j.X + sx * k, j.Y - v * k), j, new(j.X, j.Y + v * g) };
            return (Pas(t, j.X), stopka, Pas(odst, j.X));
        }
        return null;
    }

    /// <summary>
    /// Odległość cięcia dla ramienia o zasięgu w pionie <paramref name="zasieg"/> [j.] uciętego na <paramref name="ciec"/> końcach: przy torach
    /// blisko siebie (np. 2 kroki siatki) przerwa maleje, żeby z ramienia został widoczny kawałek ukosu – inaczej łącznik znika.
    /// </summary>
    public override double OdstCiecia(double zasieg, int ciec, double g) =>
        Math.Min(CiecieOdst(g), Math.Max(g / 2 + 1.5, zasieg / Math.Max(1, ciec) - Stopka(g) - g / 2));
}
