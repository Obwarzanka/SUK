// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Lcs.Jzh;

/// <summary>Stan widoku pulpitu: wciśnięte przyciski, faza migania, zaznaczenie w edytorze.</summary>
public sealed class StanWidoku
{
    public readonly HashSet<Kostka> Wcisniete = new();
    /// <summary>Wciśnięty (trzymany) przycisk rozkazu.</summary>
    public string Rozkaz;
    /// <summary>Przycisk stabilny PZ – podświetlenie położenia zwrotnic.</summary>
    public bool Podswietlenie;
    /// <summary>Faza migania (światło zapalone).</summary>
    public bool Faza = true;
    /// <summary>Edytor: zaznaczona kostka.</summary>
    public Kostka Zaznaczona;
    /// <summary>Edytor: droga przebiegu wybranego w tablicy przebiegów.</summary>
    public IReadOnlyList<Krok> Droga;
    /// <summary>Edytor: nazwy odcinków izolowanych na kostkach.</summary>
    public bool PokazOdcinki;
    /// <summary>Przełącznik Dzień / Noc w położeniu Noc – lampki i szczeliny przyciemnione.</summary>
    public bool Noc;
    /// <summary>Rysowany projekt – typy blokad szlaków dla kostek blokady.</summary>
    public JzhProjekt Projekt;
}

/// <summary>
/// Rysowanie pulpitu kostkowego JZH-111. Pulpit „ciemny”: w stanie zasadniczym szczeliny i lampki są zgaszone;
/// zajętość – czerwień, przebieg utwierdzony – biel, wybrany – miganie przy początku i końcu, powtarzacz semafora bez lampki Stój.
/// </summary>
public static class Rysownik
{
    static SolidColorBrush Br(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    // wygląd wg planu pulpitu Rzeszów Główny (JZH-111, BSK srk_izh111): jasne kostki, rama z numeracją, tory – szary pas z ciemnymi
    // szczelinami i czarną linią obok, przycisk sygnalizatora na torze, zgaszone lampki ciemne. Pulpit Zawiercia to typ E – nie wzór dla JZH.
    public static readonly SolidColorBrush Rama = Br("#A9ABA7"), RamaKontur = Br("#7C7E7A"), Otoczenie = Br("#6E706C"),
        KostkaTlo = Br("#E8E8E5"), KostkaJasna = Br("#CBCCC8"), KostkaCiemna = Br("#B4B6B2"),
        Pas = Br("#A6A7A5"), PasKontur = Br("#2E2E2C"), Zgaszona = Br("#343432"), Biala = Br("#FFFFFF"), Czerwona = Br("#EE2A1C"), Zielona = Br("#21C23D"),
        LampaZgaszona = Br("#2B2B29"), Napis = Br("#1A1A1A"), PrzyciskTlo = Br("#161616"), PrzyciskRant = Br("#3C3C3C"), Wcisniety = Br("#F2B900"),
        Zaznaczenie = Br("#FF7A00"), OdcinekNapis = Br("#1F3FA0");

    static readonly Typeface Pismo = new(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    static readonly Typeface PismoCyfr = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public static void Rysuj(DrawingContext dc, JzhProjekt p, Zaleznosci z, StanWidoku v, double S)
    {
        v.Projekt = p;
        var tlo = TloKostki(p.KolorPulpitu);
        dc.DrawRectangle(tlo, null, new Rect(0, 0, p.Kolumny * S, p.Wiersze * S));
        var siatka = new Pen(KrawedzKostki(tlo), 1);
        for (int x = 0; x <= p.Kolumny; x++) dc.DrawLine(siatka, new Point(x * S + 0.5, 0), new Point(x * S + 0.5, p.Wiersze * S));
        for (int y = 0; y <= p.Wiersze; y++) dc.DrawLine(siatka, new Point(0, y * S + 0.5), new Point(p.Kolumny * S, y * S + 0.5));
        if (p.KoloryKostek != null)
            foreach (var (pole, hex) in p.KoloryKostek)
                if (pole.Split(',') is { Length: 2 } xy && int.TryParse(xy[0], out int kx) && int.TryParse(xy[1], out int ky) && kx >= 0 && ky >= 0 && kx < p.Kolumny && ky < p.Wiersze)
                {
                    var t = TloKostki(hex);
                    dc.DrawRectangle(t, new Pen(KrawedzKostki(t), 1), new Rect(kx * S + 0.5, ky * S + 0.5, S, S));
                }
        foreach (var k in p.Kostki.Where(k => k.Typ is TypKostki.Peron or TypKostki.Amperomierz)) RysujKostke(dc, k, z, v, S, false);
        foreach (var k in p.Kostki) LinieToru(dc, k, S); // pod pasami wszystkich kostek
        foreach (var k in p.Kostki.Where(k => k.Typ is not (TypKostki.Napis or TypKostki.Peron or TypKostki.Amperomierz))) RysujKostke(dc, k, z, v, S, false);
        foreach (var k in p.Kostki.Where(k => k.Typ == TypKostki.Napis)) RysujKostke(dc, k, z, v, S, false);
        if (v.Droga != null)
        {
            var pioro = new Pen(Zaznaczenie, S * 0.16) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.PushOpacity(0.75);
            foreach (var kr in v.Droga)
            {
                var l = LiniaPary(kr.K, kr.Wej, kr.Wyj, S);
                for (int i = 1; i < l.Length; i++) dc.DrawLine(pioro, l[i - 1], l[i]);
            }
            dc.Pop();
        }
        if (v.Zaznaczona != null)
            dc.DrawRectangle(null, new Pen(Zaznaczenie, 2.5), new Rect(v.Zaznaczona.X * S + 1, v.Zaznaczona.Y * S + 1, S - 2, S - 2));
    }

    static void PustaKostka(DrawingContext dc, int x, int y, double S, JzhProjekt p)
    {
        var tlo = TloKostki(p?.KolorKostki(x, y) ?? p?.KolorPulpitu);
        dc.DrawRectangle(tlo, new Pen(KrawedzKostki(tlo), 1), new Rect(x * S + 0.5, y * S + 0.5, S - 1, S - 1));
    }

    /// <summary>Kolory kostek do wyboru w edytorze (odcienie ze zdjęć pulpitów od właściciela); można też wpisać #RRGGBB.</summary>
    public static readonly (string Hex, string Nazwa)[] KoloryKostek =
    {
        ("#E8E8E5", "jasny (domyślny)"), ("#8BA578", "zielony"), ("#A5B8A2", "szarozielony"), ("#9DC0CE", "niebieski"), ("#A9BBC0", "szaroniebieski"),
    };

    /// <summary>Płaskie tło kostki; null albo zły zapis – domyślne jasne.</summary>
    static SolidColorBrush TloKostki(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return KostkaTlo;
        try { return Br2(hex); } catch (FormatException) { return KostkaTlo; }
    }

    /// <summary>Linia podziału między kostkami – odcień tła.</summary>
    static SolidColorBrush KrawedzKostki(SolidColorBrush tlo) => tlo == KostkaTlo ? KostkaJasna : BrC(Przyciemnij(tlo.Color, 0.82));

    /// <summary>Margines ramy z numeracją kolumn i wierszy.</summary>
    public static double Margines(double S) => Math.Round(S * 0.7);

    /// <summary>Rama pulpitu z numeracją: kolumny 01… u góry i u dołu, wiersze 01… od dołu z obu stron (jak na pulpicie).</summary>
    public static void RysujRame(DrawingContext dc, JzhProjekt p, double S)
    {
        double m = Margines(S), w = p.Kolumny * S, h = p.Wiersze * S;
        dc.DrawRectangle(Rama, new Pen(RamaKontur, 1), new Rect(0.5, 0.5, w + 2 * m - 1, h + 2 * m - 1));
        dc.DrawRectangle(null, new Pen(RamaKontur, 1), new Rect(m - 0.5, m - 0.5, w + 1, h + 1));
        double r = S * 0.07;
        foreach (var (x, y) in new[] { (m / 2, m / 2), (w + 1.5 * m, m / 2), (m / 2, h + 1.5 * m), (w + 1.5 * m, h + 1.5 * m) })
            dc.DrawEllipse(KostkaCiemna, new Pen(RamaKontur, 1), new Point(x, y), r, r);
        double f = Math.Max(7, S * 0.27);
        for (int i = 0; i < p.Kolumny; i++)
        {
            var t = (i + 1).ToString("00");
            Tekst(dc, t, new Point(m + i * S + S / 2, m * 0.5), f, Napis);
            Tekst(dc, t, new Point(m + i * S + S / 2, h + m * 1.5), f, Napis);
        }
        for (int j = 0; j < p.Wiersze; j++)
        {
            var t = (p.Wiersze - j).ToString("00");
            Tekst(dc, t, new Point(m * 0.5, m + j * S + S / 2), f, Napis);
            Tekst(dc, t, new Point(w + m * 1.5, m + j * S + S / 2), f, Napis);
        }
    }

    static Point Srodek(Kostka k, double S) => new(k.X * S + S / 2, k.Y * S + S / 2);
    static Point Pkt(Kostka k, Kier d, double S, double f = 1) => new(k.X * S + S * (0.5 + 0.5 * d.Dx() * f), k.Y * S + S * (0.5 + 0.5 * d.Dy() * f));
    static Vector Wektor(Kier d) { var w = new Vector(d.Dx(), d.Dy()); w.Normalize(); return w; }
    static Point Ku(Point c, Kier d, double odl) => c + Wektor(d) * odl;

    /// <summary>
    /// Para sąsiednich boków kostki (np. lewo – dół): tor prowadzi wprost między środkami boków, pod kątem 45°, z pominięciem środka
    /// kostki – tak rozjazdy i łuki wyglądają na pulpitach JZH-111 (wzór: Rzeszów Główny, BSK).
    /// </summary>
    static bool Scieta(Kier a, Kier b) => a.Dx() * a.Dy() == 0 && b.Dx() * b.Dy() == 0 && a.Dx() * b.Dx() + a.Dy() * b.Dy() == 0;

    /// <summary>Linia toru między punktami a i b kostki; f – skrócenie końców (szczelina).</summary>
    static Point[] LiniaPary(Kostka k, Kier a, Kier b, double S, double f = 1)
    {
        if (!Scieta(a, b)) return new[] { Pkt(k, a, S, f), Srodek(k, S), Pkt(k, b, S, f) };
        Point pa = Pkt(k, a, S), pb = Pkt(k, b, S);
        var w = pb - pa;
        return new[] { pa + w * (1 - f), pb - w * (1 - f) };
    }

    /// <summary>Ramię zwrotnicy prowadzone na wprost od ostrza przez całą kostkę (naprzeciw końca wspólnego; gdy żadne – „+”).</summary>
    static Kier NaWprost(Kostka k) => k.Minus.Dx() == -k.Wsp.Dx() && k.Minus.Dy() == -k.Wsp.Dy() ? k.Minus : k.Plus;

    /// <summary>
    /// Linia ramienia zwrotnicy. Do sąsiedniego boku – wprost od ostrza, do narożnika – od środka kostki. Oba odgałęzienia idą pod 45°,
    /// więc z ukośną kostką obok tworzą jedną prostą, bez załamania na styku.
    /// </summary>
    static Point[] LiniaNogi(Kostka k, Kier n, double S) => LiniaPary(k, k.Wsp, n, S);

    static Pen PenPas(double S) => new(Pas, Math.Max(3, S * 0.16)) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Round };
    static Pen PenSzcz(Color k, double S) => new(BrC(k), Math.Max(1.6, S * 0.075)) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Round };

    /// <summary>Tor: wąski pas, w którym leżą szczeliny świetlne.</summary>
    static void Tory(DrawingContext dc, double S, params Point[][] linie)
    {
        foreach (var l in linie) Linia(dc, PenPas(S), l);
    }

    /// <summary>Cienka ciemna linia równoległa do toru – pod torem poziomym i ukośnym, z lewej strony toru pionowego.</summary>
    static void LinieToru(DrawingContext dc, Kostka k, double S)
    {
        if (!k.JestTorem) return;
        var pen = new Pen(PasKontur, Math.Max(0.8, S * 0.025));
        var c = Srodek(k, S);
        Vector Odsun(Kier d)
        {
            var w = Wektor(d);
            var n = new Vector(-w.Y, w.X);
            if (n.Y < -0.01 || (Math.Abs(n.Y) <= 0.01 && n.X > 0)) n = -n;
            return n * S * 0.13;
        }
        void Para(Kier a, Kier b, double fb)
        {
            if (Scieta(a, b))
            {
                var w = Pkt(k, b, S) - Pkt(k, a, S);
                w.Normalize();
                var n = new Vector(-w.Y, w.X);
                if (n.Y < 0) n = -n;
                Linia(dc, pen, Pkt(k, a, S) + n * S * 0.12, Pkt(k, b, S) + n * S * 0.12);
                return;
            }
            Vector na = Odsun(a), nb = Odsun(b), wa = Wektor(a), wb = Wektor(b);
            Point pa = Pkt(k, a, S) + na, pb = Pkt(k, b, S, fb) + nb;
            double wyzn = wa.X * wb.Y - wa.Y * wb.X;
            if (Math.Abs(wyzn) < 0.01) { Linia(dc, pen, pa, pb); return; }
            // linia przechodzi na drugą stronę toru – bez przecięcia, dwa odcinki do środka kostki
            if (Vector.CrossProduct(-wa, na) * Vector.CrossProduct(wb, nb) < 0) { Linia(dc, pen, pa, c + na); Linia(dc, pen, c + nb, pb); return; }
            // załamanie: przecięcie obu odsuniętych linii
            var d = nb - na;
            Linia(dc, pen, pa, c + na + wa * ((d.X * wb.Y - d.Y * wb.X) / wyzn), pb);
        }
        if (k.Typ == TypKostki.Zwrotnica) 
        {
            var nw = NaWprost(k);
            Para(k.Wsp, nw, 1);
            var odg = nw == k.Plus ? k.Minus : k.Plus;
            if (Scieta(k.Wsp, odg)) Para(k.Wsp, odg, 1);
            else Linia(dc, pen, c + Odsun(odg) + Wektor(odg) * S * 0.05, Pkt(k, odg, S) + Odsun(odg)); // od linii toru zasadniczego
        }
        else if (k.Typ is TypKostki.Szlak or TypKostki.Koziol) Para(k.Tyl, k.Kierunek, 0.55);
        else foreach (var (a, b) in k.ParyK()) Para(a, b, 1);
    }

    /// <summary>Szczelina świetlna toru albo blokady: kolory i zabrudzenie wg projektu.</summary>
    static void Swiec(DrawingContext dc, Brush b, double S, params Point[] pk)
    {
        var p = projekt;
        var k = ((SolidColorBrush)Jasn(b)).Color;
        var hex = b == Biala ? p?.SzczelinaBiala : b == Czerwona ? p?.SzczelinaCzerwona : b == Zgaszona ? p?.SzczelinaZgaszona : null;
        if (!string.IsNullOrWhiteSpace(hex))
        {
            k = KolorLubDomyslny(hex, k);
            if (noc && b != Zgaszona) k = Przyciemnij(k, 0.78);
        }
        int brud = Math.Clamp(p?.ZabrudzenieSzczelin ?? 0, 0, 3), nr = nrSzczeliny++;
        if (brud > 0) k = Zabrudz(k, b, brud, nr);
        Linia(dc, PenSzcz(k, S), pk);
        if (brud == 0) return;
        // smuga: krótki ciemniejszy kawałek szybki, w innym miejscu na każdej szczelinie
        if (Los(nr, 2) > 0.25 + 0.22 * brud) return;
        Point a = pk[0], c = pk[1];
        double dl = 0.08 + 0.14 * Los(nr, 3), od = Los(nr, 4) * (1 - dl);
        Linia(dc, PenSzcz(Przyciemnij(k, b == Zgaszona ? 0.75 : 0.90 - 0.04 * brud), S), a + (c - a) * od, a + (c - a) * (od + dl));
    }

    /// <summary>
    /// Odcień zabrudzonej szczeliny: biel żółknie, czerwień ciemnieje, zgaszona szybka szarzeje od kurzu. Zmiana jest ograniczona,
    /// żeby biel (utwierdzenie) i czerwień (zajętość) zawsze wyraźnie się różniły.
    /// </summary>
    static Color Zabrudz(Color k, Brush b, int brud, int nr)
    {
        double u = Los(nr, 0), w = Los(nr, 1);
        if (b == Zgaszona) return Mieszaj(k, Color.FromRgb(0x7A, 0x70, 0x60), (0.15 + 0.85 * u) * 0.17 * brud);
        if (b == Czerwona) return Przyciemnij(k, 1 - (0.2 + 0.8 * u) * 0.11 * brud);
        return Przyciemnij(Mieszaj(k, Color.FromRgb(0xF2, 0xB4, 0x5A), (0.2 + 0.8 * u) * 0.20 * brud), 1 - w * 0.05 * brud);
    }

    /// <summary>Stała liczba 0–1 dla szczeliny kostki – zabrudzenie nie zmienia się między klatkami ani po ponownym uruchomieniu.</summary>
    static double Los(int nr, int cecha)
    {
        uint h = 2166136261;
        foreach (int x in new[] { poleX, poleY, nr, cecha }) { h = (h ^ (uint)(x + 1)) * 16777619; h ^= h >> 13; }
        h *= 0x5bd1e995; h ^= h >> 15;
        return h % 10007 / 10006.0;
    }

    static Color Mieszaj(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    static Color KolorLubDomyslny(string hex, Color dom) { try { return (Color)ColorConverter.ConvertFromString(hex); } catch (FormatException) { return dom; } }

    [ThreadStatic] static JzhProjekt projekt;
    [ThreadStatic] static int poleX, poleY, nrSzczeliny;

    /// <summary>Próbki kolorów szczelin dla edytora (pierwszy – domyślny).</summary>
    public static readonly (string Hex, string Nazwa)[] SzczelinyZgaszone = { ("#343432", "ciemna (domyślna)"), ("#1E1E1C", "czarna"), ("#55554F", "szara"), ("#82857F", "jasnoszara"), ("#4A4038", "brązowa") };
    public static readonly (string Hex, string Nazwa)[] SzczelinyBiale = { ("#FFFFFF", "biała (domyślna)"), ("#FFF6D8", "ciepła biała"), ("#FFE9B0", "kremowa"), ("#FFD585", "żółtawa"), ("#E8F1F5", "zimna biała") };
    public static readonly (string Hex, string Nazwa)[] SzczelinyCzerwone = { ("#EE2A1C", "czerwona (domyślna)"), ("#FF3B2F", "jasnoczerwona"), ("#FF4F1F", "pomarańczowoczerwona"), ("#C81E14", "ciemnoczerwona"), ("#E0203A", "malinowa") };

    static void Linia(DrawingContext dc, Pen pen, params Point[] pk)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(pk[0], false, false);
            for (int i = 1; i < pk.Length; i++) c.LineTo(pk[i], true, true);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    static void Tekst(DrawingContext dc, string t, Point srodek, double rozmiar, Brush b, Typeface tf = null, bool odLewej = false)
    {
        if (string.IsNullOrEmpty(t)) return;
        var ft = new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf ?? Pismo, rozmiar, b, 1.0);
        var p = odLewej ? new Point(srodek.X, srodek.Y - ft.Height / 2) : new Point(srodek.X - ft.Width / 2, srodek.Y - ft.Height / 2);
        dc.DrawText(ft, p);
    }

    // odstęp blokady samoczynnej bez ustalonego kierunku, wolny – miga biało
    static Brush KolorOdc(OdcinekStan o) => o == null ? Zgaszona : o.Zajety ? Czerwona : o.Utwierdzony || o.Blokada is { Neutralna: true } && faza ? Biala : Zgaszona;

    /// <summary>
    /// Kolor szczeliny toru a–b kostki. Odcinek zwrotnicy obejmuje obie gałęzie, więc przy przebiegu świeci tylko ta, którą prowadzi
    /// droga (jak na pulpicie w grze), a nie cały odcinek. Odcinek bez zwrotnicy w drodze świeci w całości.
    /// </summary>
    static Brush KolorToru(Zaleznosci z, Kostka k, Kier a, Kier b)
    {
        var o = z?.Odc(k, a);
        if (o?.Przebieg is { Stan: StanPrzebiegu.Utwierdzony } r && !r.Droga.Any(kr => kr.K == k && (kr.Wej == a && kr.Wyj == b || kr.Wej == b && kr.Wyj == a))
            && (k.ParyK().Skip(1).Any() || r.Zwr.Any(x => x.Z.Odc == o))) return Zgaszona;
        return KolorOdc(o);
    }

    static Brush Miga(StanWidoku v, Brush b) => v.Faza ? b : Zgaszona;

    /// <summary>Paleta kolorów przycisków do wyboru w edytorze (kolor można też wpisać jako #RRGGBB).</summary>
    public static readonly (string Hex, string Nazwa)[] KoloryPrzyciskow =
    {
        ("#161616", "czarny"), ("#6E716D", "szary"), ("#E8E6DC", "biały"), ("#C42A22", "czerwony"), ("#E8C21E", "żółty"),
        ("#E07A1F", "pomarańczowy"), ("#2E8B3E", "zielony"), ("#2457B8", "niebieski"), ("#7A4A2A", "brązowy"), ("#7B3FA0", "fioletowy"),
    };

    /// <summary>Kolor przycisku kostki: własny, a gdy nie ustawiony – wg wytycznych (Ie-10: Sz, NSz), w końcu czarny.</summary>
    public static Color KolorPrzycisku(Kostka k)
    {
        if (!string.IsNullOrWhiteSpace(k?.KolorPrzycisku))
            try { return (Color)ColorConverter.ConvertFromString(k.KolorPrzycisku); } catch (FormatException) { }
        if (k?.Typ == TypKostki.Przycisk && Rozkazy.KolorWgWytycznych(k.Rozkaz) is { } w)
            return (Color)ColorConverter.ConvertFromString(w.Hex);
        return PrzyciskTlo.Color;
    }

    static double Jasnosc(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
    static Color Przyciemnij(Color c, double f) => Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));
    static SolidColorBrush BrC(Color c) => Br2(c.ToString());

    /// <summary>Promień przycisku adresowego (część boku kostki).</summary>
    const double PromienPrzycisku = 0.115;

    static void Przycisk(DrawingContext dc, Kostka k, Point c, double S, bool wcisniety)
    {
        double r = S * PromienPrzycisku;
        var kol = KolorPrzycisku(k);
        dc.DrawEllipse(BrC(wcisniety ? Przyciemnij(kol, 0.6) : kol), new Pen(wcisniety ? Wcisniety : PrzyciskRant, wcisniety ? 2.5 : 1), c, r, r);
        dc.DrawEllipse(null, new Pen(BrC(Jasnosc(kol) > 0.35 ? Przyciemnij(kol, 0.7) : Color.FromRgb(0x2A, 0x2A, 0x2A)), 1), c, r * 0.55, r * 0.55);
    }

    static readonly Dictionary<string, SolidColorBrush> cache = new();
    static SolidColorBrush Br2(string hex) { if (!cache.TryGetValue(hex, out var b)) cache[hex] = b = Br(hex); return b; }

    static void Lampka(DrawingContext dc, Point c, double r, Brush b, bool kwadrat = false)
    {
        var pen = new Pen(Br2("#3A3A3A"), 0.8);
        b = Jasn(b);
        if (kwadrat) dc.DrawRectangle(b, pen, new Rect(c.X - r, c.Y - r, 2 * r, 2 * r));
        else dc.DrawEllipse(b, pen, c, r, r);
    }

    [ThreadStatic] static bool noc, faza, kolorowa;
    static readonly SolidColorBrush BialaNoc = Br("#CFCBB8"), CzerwonaNoc = Br("#A8342A"), ZielonaNoc = Br("#2A8A3C"), ZoltaNoc = Br("#B49A2A");
    public static readonly SolidColorBrush Zolta = Br("#F5C814");

    /// <summary>Jasność światła wg przełącznika Dzień / Noc.</summary>
    static Brush Jasn(Brush b) => !noc ? b : b == Biala ? BialaNoc : b == Czerwona ? CzerwonaNoc : b == Zielona ? ZielonaNoc : b == Zolta ? ZoltaNoc : b;

    /// <summary>Rysuje jedną kostkę (z jej tłem). Zaleznosci null – edytor (wszystko zgaszone).</summary>
    public static void RysujKostke(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, bool zTlem = true)
    {
        noc = v.Noc;
        faza = v.Faza;
        (projekt, poleX, poleY, nrSzczeliny) = (v.Projekt, k.X, k.Y, 0);
        kolorowa = TloKostki(v.Projekt?.KolorKostki(k.X, k.Y) ?? v.Projekt?.KolorPulpitu) != KostkaTlo;
        if (zTlem)
        {
            PustaKostka(dc, k.X, k.Y, S, v.Projekt);
            LinieToru(dc, k, S);
        }
        var c = Srodek(k, S);
        bool wcisn = v.Wcisniete.Contains(k);
        switch (k.Typ)
        {
            case TypKostki.Tor:
            {
                Tory(dc, S, k.ParyK().Select(p => LiniaPary(k, p.A, p.B, S)).ToArray());
                if (k.DwieSzczeliny && k.ParyK().FirstOrDefault() is var (wa, wb))
                {
                    // dwa odstępy w jednej kostce – dwie krótkie szczeliny z przerwą w środku
                    Swiec(dc, KolorOdc(z?.Odc(k, wa)), S, Pkt(k, wa, S, 0.86), Pkt(k, wa, S, 0.16));
                    Swiec(dc, KolorOdc(z?.Odc(k, wb)), S, Pkt(k, wb, S, 0.16), Pkt(k, wb, S, 0.86));
                }
                else foreach (var (a, b) in k.ParyK()) Swiec(dc, KolorToru(z, k, a, b), S, LiniaPary(k, a, b, S, 0.86));
                // podpis toru (numer albo nazwa odcinka) – nad torem
                if (!string.IsNullOrWhiteSpace(k.Tekst)) Tekst(dc, k.Tekst, new Point(c.X, c.Y - S * 0.25), S * 0.20, Napis);
                break;
            }
            case TypKostki.Zwrotnica:
                RysujZwrotnice(dc, k, z, v, S, c, wcisn);
                break;
            case TypKostki.Sygnalizator:
                RysujSygnalizator(dc, k, z, v, S, c, wcisn);
                break;
            case TypKostki.Szlak:
            case TypKostki.Koziol:
                RysujKoniec(dc, k, z, v, S, c, wcisn);
                break;
            case TypKostki.Przycisk when k.Rozkaz == Rozkazy.DN:
            {
                // przełącznik obrotowy Dzień / Noc
                var cp = new Point(c.X, c.Y + S * 0.10);
                double rr = S * 0.26;
                dc.DrawEllipse(Br2("#F4F4F0"), new Pen(Br2("#151515"), S * 0.06), cp, rr, rr);
                var kat = (v.Noc ? 45 : -45) * Math.PI / 180;
                var kier = new Vector(Math.Sin(kat), -Math.Cos(kat));
                dc.DrawLine(new Pen(Br2("#151515"), S * 0.09) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, cp - kier * rr * 0.7, cp + kier * rr * 0.7);
                Tekst(dc, "Dzień", new Point(k.X * S + S * 0.26, k.Y * S + S * 0.13), S * 0.17, Napis);
                Tekst(dc, "Noc", new Point(k.X * S + S * 0.78, k.Y * S + S * 0.13), S * 0.17, Napis);
                break;
            }
            case TypKostki.Przycisk:
            {
                bool w = v.Rozkaz == k.Rozkaz || (k.Rozkaz == Rozkazy.PZ && v.Podswietlenie);
                var kol = KolorPrzycisku(k);
                var cp = new Point(c.X, c.Y + S * 0.12);
                double rr = S * 0.20;
                dc.DrawEllipse(BrC(w ? Przyciemnij(kol, 0.6) : kol), new Pen(w ? Wcisniety : PrzyciskRant, w ? 2.5 : 1.2), cp, rr, rr);
                dc.DrawEllipse(null, new Pen(BrC(Jasnosc(kol) > 0.35 ? Przyciemnij(kol, 0.7) : Color.FromRgb(0x44, 0x44, 0x44)), 1), cp, rr * 0.55, rr * 0.55);
                var t = Rozkazy.Napis(k.Rozkaz ?? "?");
                Tekst(dc, t, new Point(c.X, k.Y * S + S * 0.17), t.Length <= 3 ? S * 0.25 : S * 0.20, Napis);
                break;
            }
            case TypKostki.Lampa:
            {
                bool on = k.Rozkaz == Rozkazy.Uziemienie && z != null && z.Zwrotnice.Values.Any(x => x.Uziemienie);
                Tekst(dc, k.Tekst ?? (k.Rozkaz == Rozkazy.Uziemienie ? "Uziemien." : k.Rozkaz), new Point(c.X, k.Y * S + S * 0.17), S * 0.19, Napis);
                Lampka(dc, new Point(c.X, c.Y + S * 0.12), S * 0.13, on ? Czerwona : Br2("#B9918C"));
                break;
            }
            case TypKostki.Licznik:
            {
                int n = z != null && k.Rozkaz != null && z.Liczniki.TryGetValue(Rozkazy.KluczLicznika(k.Rozkaz, k.Nazwa), out var l) ? l : 0;
                // licznik: ciemna obudowa, okienko z cyframi, podpis pod okienkiem
                var obud = new Rect(k.X * S + S * 0.07, k.Y * S + S * 0.07, S * 0.86, S * 0.86);
                dc.DrawRoundedRectangle(Br2("#2B2D2B"), new Pen(Br2("#151515"), 1), obud, S * 0.05, S * 0.05);
                var okno = new Rect(k.X * S + S * 0.15, k.Y * S + S * 0.20, S * 0.70, S * 0.30);
                dc.DrawRectangle(Br2("#E4E4DC"), new Pen(Br2("#101010"), 0.8), okno);
                Tekst(dc, (n % 10000).ToString("0000"), new Point(c.X, okno.Top + okno.Height / 2), S * 0.22, Br2("#101010"), PismoCyfr);
                Tekst(dc, k.Tekst ?? (k.Rozkaz + k.Nazwa), new Point(c.X, k.Y * S + S * 0.70), S * 0.17, Br2("#E0E0D8"));
                break;
            }
            case TypKostki.PrzyciskBlokady:
            {
                bool w = v.Wcisniete.Contains(k);
                var kol = KolorPrzycisku(k);
                var cp = new Point(c.X - (k.ZLampka ? S * 0.16 : 0), c.Y + S * 0.12);
                double rr = S * 0.18;
                dc.DrawEllipse(BrC(w ? Przyciemnij(kol, 0.6) : kol), new Pen(w ? Wcisniety : PrzyciskRant, w ? 2.5 : 1.2), cp, rr, rr);
                dc.DrawEllipse(null, new Pen(BrC(Jasnosc(kol) > 0.35 ? Przyciemnij(kol, 0.7) : Color.FromRgb(0x44, 0x44, 0x44)), 1), cp, rr * 0.55, rr * 0.55);
                if (k.ZLampka) Lampka(dc, new Point(c.X + S * 0.27, c.Y + S * 0.12), S * 0.09, Swiatlo_(z?.Blokada(k.Szlak)?.LampaPrzycisku(k.Rozkaz), v));
                Podpis(dc, k, PodpisBlokady(k), S);
                break;
            }
            case TypKostki.LampkaBlokady:
            {
                var b = Swiatlo_(z?.Blokada(k.Szlak)?.Lampa(k.Rozkaz), v);
                var cp = new Point(c.X, c.Y + S * 0.12);
                if (k.Szczelina)
                {
                    dc.DrawRectangle(Pas, null, new Rect(cp.X - S * 0.34, cp.Y - S * 0.08, S * 0.68, S * 0.16));
                    Swiec(dc, b, S, new Point(cp.X - S * 0.28, cp.Y), new Point(cp.X + S * 0.28, cp.Y));
                }
                else Lampka(dc, cp, S * 0.12, b);
                Podpis(dc, k, PodpisBlokady(k), S);
                break;
            }
            case TypKostki.StrzalkiBlokady:
                RysujStrzalki(dc, k, z, v, S, c);
                break;
            case TypKostki.Napis:
                Tekst(dc, k.Tekst ?? "", new Point(k.X * S + S * 0.12, c.Y), S * 0.30, Napis, null, true);
                break;
            case TypKostki.Peron:
            {
                int sz = Math.Max(1, k.Szerokosc);
                var r = new Rect(k.X * S + S * 0.08, k.Y * S + S * 0.22, sz * S - S * 0.16, S * 0.56);
                dc.DrawRectangle(Br2("#F7F7F4"), new Pen(Br2("#3A3A3A"), 1), r);
                Tekst(dc, k.Tekst ?? "Peron", new Point(r.Left + r.Width / 2, r.Top + r.Height / 2), S * 0.24, Napis);
                break;
            }
            case TypKostki.Amperomierz:
                RysujAmperomierz(dc, k, z?.Amperomierz ?? 0, v, S);
                break;
            case TypKostki.Rejon:
            {
                // rejon manewrowy: przycisk adresowy, lampka żółta (rejon w obsłudze lokalnej), nazwa pod spodem
                var rs = z != null && z.Rejony.TryGetValue(k, out var rx) ? rx : null;
                var cp = new Point(c.X - S * 0.17, c.Y - S * 0.06);
                Przycisk(dc, k, cp, S, wcisn);
                Lampka(dc, new Point(c.X + S * 0.20, c.Y - S * 0.06), S * 0.10, rs?.Lokalny == true ? Zolta : Br2("#C9C08E"));
                Tekst(dc, k.Nazwa, new Point(c.X, k.Y * S + S * 0.80), S * 0.20, Napis);
                break;
            }
        }
        foreach (var p in k.Powtarzacze ?? new()) RysujPowtarzaczSasiada(dc, k, p, z, S, c);
        if (v.PokazOdcinki && k.JestTorem && !string.IsNullOrEmpty(k.Odcinek))
            Tekst(dc, k.Odcinek, new Point(k.X * S + S * 0.80, k.Y * S + S * 0.15), S * 0.17, OdcinekNapis);
    }

    /// <summary>Amperomierz prądu nastawczego (pole „A” na planie pulpitu Zawiercia): kwadratowy miernik, podziałka 0–10 A, wskazówka z dołu.</summary>
    static void RysujAmperomierz(DrawingContext dc, Kostka k, double prad, StanWidoku v, double S)
    {
        int n = Math.Max(1, k.Szerokosc);
        double bok = n * S, od = bok * (n >= 3 ? 0.13 : 0.06), w = bok - 2 * od;
        var pole = new Rect(k.X * S + 0.5, k.Y * S + 0.5, bok, bok);
        var tlo = TloKostki(v.Projekt?.KolorKostki(k.X, k.Y) ?? v.Projekt?.KolorPulpitu);
        dc.DrawRectangle(tlo, new Pen(KrawedzKostki(tlo), 1), pole); // jedna płyta zamiast siatki kostek
        var r = new Rect(pole.X + od, pole.Y + od, w, w);
        dc.DrawRectangle(Br2("#F7F7F4"), new Pen(Br2("#1E1E1C"), Math.Max(1.5, w * 0.035)), r);
        var os = new Point(r.X + w / 2, r.Y + w * 0.76);
        Vector Kat(double a) { double t = (-45 + 90 * Math.Clamp(a / Zaleznosci.SkalaAmperomierza, 0, 1)) * Math.PI / 180; return new(Math.Sin(t), -Math.Cos(t)); }
        double rs = w * 0.47;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(os + Kat(0) * rs, false, false);
            c.ArcTo(os + Kat(Zaleznosci.SkalaAmperomierza) * rs, new Size(rs, rs), 0, false, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, new Pen(Napis, Math.Max(0.8, w * 0.010)), g);
        for (int a = 0; a <= 10; a++)
        {
            bool duza = a % 2 == 0;
            dc.DrawLine(new Pen(Napis, Math.Max(0.7, w * (duza ? 0.014 : 0.008))), os + Kat(a) * rs, os + Kat(a) * (rs + w * (duza ? 0.07 : 0.045)));
            if (duza && w >= 34) Tekst(dc, a.ToString(), os + Kat(a) * (rs + w * 0.135), w * 0.085, Napis);
        }
        Tekst(dc, "A", new Point(os.X, os.Y - w * 0.23), w * 0.15, Napis);
        dc.DrawLine(new Pen(Br2("#1E1E1C"), Math.Max(1, w * 0.016)), os, os + Kat(prad) * (rs + w * 0.03));
        dc.DrawEllipse(Br2("#1E1E1C"), null, os, w * 0.04, w * 0.04);
        if (!string.IsNullOrWhiteSpace(k.Tekst)) Tekst(dc, k.Tekst, new Point(os.X, r.Y + w * 0.92), w * 0.085, Napis);
    }

    static Brush Swiatlo_(Swiatlo? s, StanWidoku v) => s switch
    {
        Swiatlo.Biale => Biala,
        Swiatlo.Czerwone => Czerwona,
        Swiatlo.BialeMiga => Miga(v, Biala),
        Swiatlo.CzerwoneMiga => Miga(v, Czerwona),
        _ => Zgaszona,
    };

    /// <summary>Podpis kostki blokady: ustawiony przez projektanta, inaczej funkcja i nazwa szlaku (np. „Po1K”).</summary>
    static string PodpisBlokady(Kostka k) => k.Tekst ?? Rozkazy.Napis(k.Rozkaz ?? "?") + k.Szlak;

    /// <summary>Podpis u góry kostki, zmniejszony tak, żeby się w niej zmieścił.</summary>
    static void Podpis(DrawingContext dc, Kostka k, string t, double S) =>
        Tekst(dc, t, new Point(k.X * S + S / 2, k.Y * S + S * 0.17), Math.Min(S * 0.23, S * 0.94 / (Math.Max(1, t.Length) * 0.56)), Napis);

    /// <summary>
    /// Stan blokady w torze szlaku, wzór: plan Rzeszowa i rysunki blokad BSK. SBL, Eap: dwie trójkątne strzałki (na szlak i ze szlaku),
    /// między nimi przycisk adresowy szlaku albo szczelina Pwl (Eap). Typ C: trzy szczeliny bloków – Po nad torem, Poz w torze, Ko pod torem.
    /// </summary>
    static void RysujStrzalki(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, Point c)
    {
        var bl = z?.Blokada(k.Szlak);
        var wpis = v.Projekt?.BlokadaDla(k.Szlak);
        var typ = wpis?.Typ ?? TypBlokady.Eac;
        var f = Wektor(k.Kierunek);
        var bok = new Vector(-f.Y, f.X);
        if (bok.Y < -0.01 || (Math.Abs(bok.Y) <= 0.01 && bok.X > 0)) bok = -bok; // pod torem (pionowy: z lewej), jak linia toru
        Tory(dc, S, new[] { Pkt(k, k.Tyl, S), c, Pkt(k, k.Kierunek, S) });
        Brush B(string n) => Swiatlo_(bl?.Lampa(n), v);
        void Szczelina(Vector od, string n, double pol)
        {
            if (od.Length > 0) Linia(dc, new Pen(Pas, S * 0.13), c + od - f * S * (pol + 0.04), c + od + f * S * (pol + 0.04));
            Swiec(dc, B(n), S, c + od - f * S * pol, c + od + f * S * pol);
        }
        if (typ is TypBlokady.C or TypBlokady.C1)
        {
            if (typ == TypBlokady.C1) Szczelina(new Vector(), wpis.Kierunek == KierBlokady.Przyjazd ? FunkcjeBlokady.Ko : FunkcjeBlokady.Po, 0.30);
            else
            {
                Szczelina(-bok * S * 0.26, FunkcjeBlokady.Po, 0.26);
                Szczelina(new Vector(), FunkcjeBlokady.Poz, 0.30);
                Szczelina(bok * S * 0.26, FunkcjeBlokady.Ko, 0.26);
            }
            return;
        }
        void Trojkat(Vector w, string n)
        {
            var g = new StreamGeometry();
            using (var cx = g.Open())
            {
                cx.BeginFigure(c + w * S * 0.44, true, true);
                cx.LineTo(c + w * S * 0.19 + bok * S * 0.14, true, false);
                cx.LineTo(c + w * S * 0.19 - bok * S * 0.14, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(Jasn(B(n)), new Pen(PasKontur, Math.Max(0.8, S * 0.025)), g);
        }
        Trojkat(f, FunkcjeBlokady.Odjazd);
        Trojkat(-f, FunkcjeBlokady.Przyjazd);
        if (k.PrzyciskAdresowy) Przycisk(dc, k, c, S, v.Wcisniete.Any(x => x.Typ == TypKostki.Szlak && x.Nazwa == k.Szlak));
        else if (typ == TypBlokady.Eap) Szczelina(new Vector(), FunkcjeBlokady.Pwl, 0.12);
        if (!string.IsNullOrWhiteSpace(k.Tekst)) Tekst(dc, k.Tekst, new Point(c.X, c.Y - S * 0.30), S * 0.20, Napis);
    }

    static readonly Dictionary<(Kier, Kier, Kier, int), (Vector Przycisk, Vector Nazwa, Vector Lampka)> miejsca = new();

    /// <summary>
    /// Miejsca przycisku, nazwy i lampki na kostce zwrotnicy (od środka kostki, w częściach jej boku) – obok toru, nigdy na nim.
    /// Tor zasadniczy poziomy: przycisk, numer i lampka w rzędzie po stronie bez odgałęzienia. W innych układach – pola najdalsze od torów.
    /// </summary>
    static (Vector Przycisk, Vector Nazwa, Vector Lampka) Miejsca(Kostka k)
    {
        int znaki = Math.Max(1, k.Nazwa?.Length ?? 0);
        var klucz = (k.Wsp, k.Plus, k.Minus, znaki);
        if (miejsca.TryGetValue(klucz, out var m)) return m;
        static Vector Kon(Kier d) => new(d.Dx() * 0.5, d.Dy() * 0.5);
        var nogi = new[] { k.Wsp, k.Plus, k.Minus }.Select(Kon).ToArray();
        // odcinki torów: od środka kostki, a noga ścięta – wprost od końca wspólnego
        var tory = new[] { k.Plus, k.Minus }.Select(d => Scieta(k.Wsp, d) ? (A: Kon(k.Wsp), B: Kon(d)) : (A: new Vector(), B: Kon(d))).Append((A: new Vector(), B: Kon(k.Wsp))).ToArray();
        double OdTorow(Vector p) => tory.Min(t => (p - t.A - (t.B - t.A) * Math.Clamp((p - t.A) * (t.B - t.A) / (t.B - t.A).LengthSquared, 0, 1)).Length);
        double pol = Math.Min(0.46, znaki * 0.052);
        bool poziomy = nogi.Count(n => n.Y == 0) == 2;
        if (poziomy)
        {
            var bok = nogi.First(n => n.Y != 0);
            // przycisk od strony ostrza, lampka po drugiej stronie, numer między nimi (dłuższy – dalej od toru)
            double y = -Math.Sign(bok.Y), x = k.Wsp.Dx() != 0 ? Math.Sign(k.Wsp.Dx()) : -Math.Sign(bok.X);
            m = (new Vector(x * 0.28, y * 0.25), new Vector(0, y * (znaki <= 2 ? 0.27 : 0.41)), new Vector(-x * 0.23, y * 0.25));
        }
        else
        {
            var siatka = (from i in Enumerable.Range(-7, 15) from j in Enumerable.Range(-7, 15) select new Vector(i * 0.05, j * 0.05)).ToArray();
            // nazwa: najpierw największe pole (prostokąt), potem przycisk i lampka z dala od niej
            Vector[] Pole(Vector s) => new[] { -1, -0.5, 0, 0.5, 1 }.SelectMany(i => new[] { new Vector(s.X + i * pol, s.Y - 0.09), new Vector(s.X + i * pol, s.Y + 0.09) }).ToArray();
            var nazwa = siatka.Where(s => Math.Abs(s.X) + pol <= 0.49).OrderByDescending(s => Math.Min(0.16, Pole(s).Min(OdTorow))).ThenByDescending(s => s.Length).First();
            double OdNazwy(Vector s) => new Vector(Math.Max(0, Math.Abs(s.X - nazwa.X) - pol), Math.Max(0, Math.Abs(s.Y - nazwa.Y) - 0.09)).Length;
            var prz = siatka.OrderByDescending(s => Math.Min(0.25, Math.Min(OdTorow(s), OdNazwy(s) + 0.05))).ThenBy(s => s.Length).First();
            var lam = siatka.OrderByDescending(s => Math.Min(0.20, Math.Min(Math.Min(OdTorow(s), OdNazwy(s) + 0.05), (s - prz).Length - 0.08))).ThenBy(s => s.Length).First();
            m = (prz, nazwa, lam);
        }
        return miejsca[klucz] = m;
    }

    static void RysujZwrotnice(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, Point c, bool wcisn)
    {
        Tory(dc, S, LiniaNogi(k, k.Plus, S), LiniaNogi(k, k.Minus, S));
        var zs = z != null && z.Zwrotnice.TryGetValue(k, out var x) ? x : null;
        // zwrotnica w odcinku przebiegu, ale poza jego drogą – ciemna
        bool pozaDroga = zs?.Odc?.Utwierdzony == true && zs.Przebieg == null;
        Brush plus = Zgaszona, minus = Zgaszona, lampa = LampaZgaszona;
        if (zs != null)
        {
            bool pokaz = wcisn || v.Podswietlenie || zs.Przebieg != null || (zs.Odc?.Zajety == true && !pozaDroga) || zs.Zablokowana || zs.Lokalna;
            if (zs.Rozpruta) plus = minus = Miga(v, Czerwona);
            else if (zs.Cel != null || zs.BrakKontroli) plus = minus = Miga(v, Biala);
            else if (pokaz)
            {
                var kol = zs.Odc?.Zajety == true ? Czerwona : Biala;
                if (zs.Pol == Pol.Plus) plus = kol; else minus = kol;
            }
            if (zs.Uziemienie) lampa = Miga(v, Czerwona);
            else if (zs.Zamknieta || zs.Lokalna) lampa = Czerwona;
        }
        // dwie szczeliny, jak na pulpicie: zasadnicza przez całą kostkę (kierunek na wprost) i krótka na odgałęzieniu, odsunięta od toru
        var naWprost = NaWprost(k);
        void Szczelina(Kier n, Brush b)
        {
            if (n == naWprost) { Swiec(dc, b, S, LiniaPary(k, k.Wsp, n, S, 0.86)); return; }
            bool scieta = Scieta(k.Wsp, n);
            Point pa = scieta ? Pkt(k, k.Wsp, S) : c, pb = Pkt(k, n, S);
            Swiec(dc, b, S, pa + (pb - pa) * (scieta ? 0.38 : 0.30), pa + (pb - pa) * (scieta ? 0.90 : 0.86));
        }
        Szczelina(k.Plus, plus);
        Szczelina(k.Minus, minus);

        // przycisk, nazwa i lampka czerwona – obok toru
        var m = Miejsca(k);
        Przycisk(dc, k, c + m.Przycisk * S, S, wcisn);
        Lampka(dc, c + m.Lampka * S, S * PromienLampki, lampa);
        ZnakPlus(dc, k, S, c);
        Tekst(dc, k.Nazwa, c + m.Nazwa * S, S * 0.19, Napis);
    }

    const double PromienLampki = 0.08;

    /// <summary>Mały znak „+” przy nodze zasadniczej zwrotnicy, przy torze poziomym po stronie przycisku, inaczej po stronie odgałęzienia.</summary>
    static void ZnakPlus(DrawingContext dc, Kostka k, double S, Point c)
    {
        Point od = Scieta(k.Wsp, k.Plus) ? Pkt(k, k.Wsp, S) : c, plus = Pkt(k, k.Plus, S), minus = Pkt(k, k.Minus, S);
        var w = plus - od;
        w.Normalize();
        var n = new Vector(-w.Y, w.X);
        if (n * (minus - plus) < 0) n = -n;
        bool poziomy = k.Wsp.Dy() == 0 && k.Plus.Dy() == 0;
        var p = poziomy ? plus - w * S * 0.06 - n * S * 0.22 : plus - w * S * 0.12 + n * S * 0.22;
        var pen = new Pen(Napis, Math.Max(1, S * 0.03));
        double r = S * 0.045;
        dc.DrawLine(pen, p - new Vector(r, 0), p + new Vector(r, 0));
        dc.DrawLine(pen, p - new Vector(0, r), p + new Vector(0, r));
    }

    /// <summary>Ciemny kontur obudowy powtarzacza – na kolorowej kostce, gdzie sama szara obudowa zlewa się z tłem.</summary>
    static void KonturObudowy(DrawingContext dc, double S, Point tyl, Point przod, Point stopa, Vector f, Vector bok)
    {
        double o = Math.Max(1.2, S * 0.04);
        Linia(dc, new Pen(PasKontur, S * 0.22 + o) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, tyl - f * 0.01, przod);
        Linia(dc, new Pen(PasKontur, S * 0.05 + o), tyl, stopa);
        Linia(dc, new Pen(PasKontur, S * 0.045 + o), stopa - bok * (S * 0.085 + o / 2), stopa + bok * (S * 0.085 + o / 2));
    }

    /// <summary>
    /// Powtarzacz JZH-111 (BSK): szara obudowa w kształcie sygnalizatora – semafor: dwie soczewki, zielona z przodu i biała;
    /// tarcza: jedna, biała. Nie ma soczewki Stój. Za sygnalizatorem osobna lampka (S, Zcz). Zgaszone soczewki są ciemne.
    /// </summary>
    static void Powtarzacz(DrawingContext dc, Point sr, Vector f, double S, bool semafor, Brush zielona, Brush biala, Brush osobna)
    {
        double r = S * PromienLampki, odst = S * 0.26;
        var szary = Br2("#A6A7A5");
        Point przod = sr + f * odst, tyl = semafor ? sr : przod, stopa = tyl - f * S * 0.16;
        var bok = new Vector(-f.Y, f.X);
        if (kolorowa) KonturObudowy(dc, S, tyl, przod, stopa, f, bok);
        Linia(dc, new Pen(szary, S * 0.22) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, tyl - f * 0.01, przod);
        Linia(dc, new Pen(szary, S * 0.05), tyl, stopa);
        Linia(dc, new Pen(szary, S * 0.045), stopa - bok * S * 0.085, stopa + bok * S * 0.085);
        Lampka(dc, przod, r, (semafor ? zielona : biala) ?? LampaZgaszona);
        if (semafor) Lampka(dc, tyl, r, biala ?? LampaZgaszona);
        Lampka(dc, sr - f * odst, r, osobna ?? LampaZgaszona);
    }

    /// <summary>
    /// Powtarzacz sygnalizatora stacji sąsiedniej (plan pulpitu Zawiercia: C1, E1…): obudowa z jedną zieloną soczewką, po prawej stronie
    /// toru w kierunku jazdy, nazwa za stopą. Świeci przy sygnale zezwalającym, przy Stój ciemny.
    /// </summary>
    static void RysujPowtarzaczSasiada(DrawingContext dc, Kostka k, PowtarzaczSasiada p, Zaleznosci z, double S, Point c)
    {
        var f = Wektor(p.Kierunek);
        var bok = new Vector(-f.Y, f.X);
        var sr = c + bok * S * 0.30;
        Point socz = sr + f * S * 0.30, stopa = socz - f * S * 0.20;
        var szary = Br2("#A6A7A5");
        if (kolorowa) KonturObudowy(dc, S, socz, socz, stopa, f, bok);
        Linia(dc, new Pen(szary, S * 0.22) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, socz - f * 0.01, socz);
        Linia(dc, new Pen(szary, S * 0.05), socz, stopa);
        Linia(dc, new Pen(szary, S * 0.045), stopa - bok * S * 0.085, stopa + bok * S * 0.085);
        Lampka(dc, socz, S * PromienLampki, z?.SygnalySasiada.Contains(p) == true ? Zielona : LampaZgaszona);
        Tekst(dc, p.Nazwa, sr - f * S * 0.18, Math.Min(S * 0.22, S * 0.52 / (Math.Max(1, p.Nazwa?.Length ?? 1) * 0.6)), Napis);
    }

    static void RysujSygnalizator(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, Point c, bool wcisn)
    {
        var tyl = k.Tyl;
        Tory(dc, S, new[] { Pkt(k, tyl, S), c, Pkt(k, k.Kierunek, S) });
        var ss = z != null && z.Sygnalizatory.TryGetValue(k, out var x) ? x : null;
        var odc = z?.Odc(k);
        Brush kTyl = KolorToru(z, k, k.Tyl, k.Kierunek), kPrzod = Zgaszona, zielona = null, biala = null, samocz = null, zcz = null;
        if (ss != null)
        {
            if (z.Przebiegi.Any(r => r.Koniec == k && r.Stan == StanPrzebiegu.Nastawianie) && odc?.Zajety != true) kTyl = Miga(v, Biala);
            foreach (var r in z.Przebiegi)
            {
                int i = r.Sygnaly.FindIndex(s => s.S == ss);
                if (i < 0) continue;
                if (r.Stan == StanPrzebiegu.Nastawianie) kPrzod = Miga(v, Biala);
                else if (!r.Zwolniony[Math.Min(r.Sygnaly[i].Od, r.Zwolniony.Length - 1)]) kPrzod = Biala;
                if (i == 0 && r.Samoczynny) samocz = Biala;
            }
            // sygnalizator przeciwnego kierunku na drodze przebiegu – droga świeci przez całą kostkę
            if (odc?.Przebieg is { Stan: StanPrzebiegu.Utwierdzony } rp && rp.Droga.Any(kr => kr.K == k && kr.Wyj == k.Tyl)) kPrzod = kTyl;
            if (ss.Zamkniety) kPrzod = Miga(v, Czerwona);
            bool sem = k.JestSemaforem;
            // zgaszona faza migania – soczewka ciemna (null)
            Brush Mig(Brush b) => v.Faza ? b : null;
            switch (ss.Sygnal)
            {
                case Syg.Pociagowy: zielona = Zielona; break;
                // tarcza na drodze przebiegu pociągowego: Ms2 zostaje, ale lampka na pulpicie ciemna (decyzja właściciela 2026-12-12)
                case Syg.Manewrowy when !sem && !z.Przebiegi.Any(r => r.Manewrowy && r.Sygnaly.Any(s => s.S == ss)) && z.Przebiegi.Any(r => !r.Manewrowy && r.Sygnaly.Any(s => s.S == ss)): break;
                case Syg.Manewrowy: biala = Biala; break;
                case Syg.Zastepczy: biala = Mig(Biala); break;
                default:
                    if (ss.ZarowkaStoj) { if (sem) zielona = Mig(Zielona); else biala = Mig(Biala); }
                    break;
            }
            if (z.Przebiegi.Any(r => r.Koniec == k && r.Zcz >= 0)) zcz = Miga(v, Biala);
        }
        Swiec(dc, kTyl, S, Pkt(k, tyl, S, 0.86), Ku(c, tyl, S * 0.16));
        Swiec(dc, kPrzod, S, Ku(c, k.Kierunek, S * 0.16), Pkt(k, k.Kierunek, S, 0.86));

        // przycisk na torze, na środku kostki; powtarzacz po prawej stronie toru (w kierunku jazdy), nazwa po lewej
        var f = Wektor(k.Kierunek);
        var prawo = new Vector(-f.Y, f.X);
        Przycisk(dc, k, c, S, wcisn);
        Powtarzacz(dc, c + prawo * S * 0.28, f, S, k.JestSemaforem, zielona, biala, zcz ?? samocz);
        // semafor z sygnałem manewrowym – małe „m” u góry za nazwą
        var pn = c - prawo * S * 0.29;
        if (Math.Abs(prawo.X) > 0.5) // tor pionowy albo ukośny – nazwa odsunięta o pół swojej długości
            pn = c - prawo * S * (0.16 + 0.06 * Math.Max(1, k.Nazwa?.Length ?? 1));
        Tekst(dc, k.Nazwa, pn, S * 0.22, Napis);
        if (k.JestSemaforem && k.Manewrowy && !string.IsNullOrEmpty(k.Nazwa))
        {
            var ft = new FormattedText(k.Nazwa, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Pismo, S * 0.22, Napis, 1.0);
            Tekst(dc, "m", new Point(pn.X + ft.Width / 2 + S * 0.01, pn.Y - S * 0.06), S * 0.16, Napis, null, true);
        }
    }

    static void RysujKoniec(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, Point c, bool wcisn)
    {
        var tyl = k.Tyl;
        bool szlak = k.Typ == TypKostki.Szlak;
        var konc = Pkt(k, k.Kierunek, S, szlak ? 0.55 : 0.62);
        Tory(dc, S, new[] { Pkt(k, tyl, S), c, konc });
        var odc = z?.Odc(k);
        Brush kol = KolorToru(z, k, k.Tyl, k.Kierunek);
        if (z != null && z.Przebiegi.Any(r => r.Koniec == k && r.Stan == StanPrzebiegu.Nastawianie) && odc?.Zajety != true) kol = Miga(v, Biala);
        bool przycisk = k.MaPrzyciskAdresowy;
        var f = Wektor(k.Kierunek);
        var prawo = new Vector(-f.Y, f.X);
        Swiec(dc, kol, S, Pkt(k, tyl, S, 0.86), c, Pkt(k, k.Kierunek, S, szlak ? 0.50 : 0.55));
        if (szlak)
        {
            // grot – wyjazd na szlak
            var g = new StreamGeometry();
            using (var cx = g.Open())
            {
                var czub = Pkt(k, k.Kierunek, S, 0.95);
                cx.BeginFigure(czub, true, true);
                cx.LineTo(konc + prawo * S * 0.15, true, false);
                cx.LineTo(konc - prawo * S * 0.15, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(Pas, new Pen(PasKontur, 0.8), g);
        }
        else dc.DrawLine(new Pen(Pas, S * 0.10), konc + prawo * S * 0.18, konc - prawo * S * 0.18);
        if (przycisk) Przycisk(dc, k, c + prawo * S * 0.25, S, wcisn);
        if (z != null && z.Przebiegi.Any(r => r.Koniec == k && r.Zcz >= 0)) Lampka(dc, c + prawo * S * 0.25 - f * S * 0.27, S * 0.06, Miga(v, Biala));
        // nazwa i kierunek szlaku – po stronie przeciwnej do przycisku, kierunek dalej od toru
        bool kier = szlak && !string.IsNullOrEmpty(k.Tekst);
        Tekst(dc, k.Nazwa, c - prawo * S * (kier ? 0.22 : 0.24), S * (kier ? 0.18 : 0.20), Napis);
        if (kier) Tekst(dc, k.Tekst, c - prawo * S * 0.40, S * 0.16, Napis);
    }
}
