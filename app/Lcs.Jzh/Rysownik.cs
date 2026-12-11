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
    /// <summary>Edytor: nazwy odcinków izolowanych na kostkach.</summary>
    public bool PokazOdcinki;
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

    public static readonly SolidColorBrush Rama = Br("#3A3E3B"), KostkaTlo = Br("#A9AEA8"), KostkaJasna = Br("#C4C8C2"), KostkaCiemna = Br("#80857F"),
        Pas = Br("#1C1C1B"), Zgaszona = Br("#4A4A47"), Biala = Br("#FFF6DC"), Czerwona = Br("#FF3B2B"), Zielona = Br("#3CEB5C"),
        LampaZgaszona = Br("#2E302E"), Napis = Br("#141414"), PrzyciskTlo = Br("#161616"), PrzyciskRant = Br("#6E726E"), Wcisniety = Br("#F2C230"),
        Zaznaczenie = Br("#FFD400"), OdcinekNapis = Br("#1F3FA0");

    static readonly Typeface Pismo = new(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static readonly Typeface PismoCyfr = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public static void Rysuj(DrawingContext dc, JzhProjekt p, Zaleznosci z, StanWidoku v, double S)
    {
        dc.DrawRectangle(Rama, null, new Rect(0, 0, p.Kolumny * S, p.Wiersze * S));
        for (int y = 0; y < p.Wiersze; y++)
            for (int x = 0; x < p.Kolumny; x++)
                PustaKostka(dc, x, y, S);
        foreach (var k in p.Kostki.Where(k => k.Typ != TypKostki.Napis)) RysujKostke(dc, k, z, v, S, false);
        foreach (var k in p.Kostki.Where(k => k.Typ == TypKostki.Napis)) RysujKostke(dc, k, z, v, S, false);
        if (v.Zaznaczona != null)
            dc.DrawRectangle(null, new Pen(Zaznaczenie, 2.5), new Rect(v.Zaznaczona.X * S + 1, v.Zaznaczona.Y * S + 1, S - 2, S - 2));
    }

    static void PustaKostka(DrawingContext dc, int x, int y, double S)
    {
        var r = new Rect(x * S + 1, y * S + 1, S - 2, S - 2);
        dc.DrawRectangle(KostkaTlo, null, r);
        dc.DrawLine(new Pen(KostkaJasna, 1), r.TopLeft, r.TopRight);
        dc.DrawLine(new Pen(KostkaJasna, 1), r.TopLeft, r.BottomLeft);
        dc.DrawLine(new Pen(KostkaCiemna, 1), r.BottomLeft, r.BottomRight);
        dc.DrawLine(new Pen(KostkaCiemna, 1), r.TopRight, r.BottomRight);
    }

    static Point Srodek(Kostka k, double S) => new(k.X * S + S / 2, k.Y * S + S / 2);
    static Point Pkt(Kostka k, Kier d, double S, double f = 1) => new(k.X * S + S * (0.5 + 0.5 * d.Dx() * f), k.Y * S + S * (0.5 + 0.5 * d.Dy() * f));
    static Vector Wektor(Kier d) { var w = new Vector(d.Dx(), d.Dy()); w.Normalize(); return w; }
    static Point Ku(Point c, Kier d, double odl) => c + Wektor(d) * odl;

    static Pen PenPas(double S) => new(Pas, S * 0.30) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Round };
    static Pen PenSzcz(Brush b, double S) => new(b, Math.Max(2, S * 0.10)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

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

    static Brush KolorOdc(OdcinekStan o) => o == null ? Zgaszona : o.Zajety ? Czerwona : o.Utwierdzony ? Biala : Zgaszona;
    static Brush Miga(StanWidoku v, Brush b) => v.Faza ? b : Zgaszona;

    static void Przycisk(DrawingContext dc, Point c, double S, bool wcisniety)
    {
        double r = S * 0.19;
        dc.DrawEllipse(wcisniety ? Br2("#3A3A38") : PrzyciskTlo, new Pen(wcisniety ? Wcisniety : PrzyciskRant, wcisniety ? 2.5 : 1.5), c, r, r);
        dc.DrawEllipse(null, new Pen(Br2("#2A2A2A"), 1), c, r * 0.55, r * 0.55);
    }

    static readonly Dictionary<string, SolidColorBrush> cache = new();
    static SolidColorBrush Br2(string hex) { if (!cache.TryGetValue(hex, out var b)) cache[hex] = b = Br(hex); return b; }

    static void Lampka(DrawingContext dc, Point c, double r, Brush b, bool kwadrat = false)
    {
        var pen = new Pen(Br2("#101010"), 1);
        if (kwadrat) dc.DrawRectangle(b, pen, new Rect(c.X - r, c.Y - r, 2 * r, 2 * r));
        else dc.DrawEllipse(b, pen, c, r, r);
    }

    /// <summary>Rysuje jedną kostkę (z jej tłem). Zaleznosci null – edytor (wszystko zgaszone).</summary>
    public static void RysujKostke(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, bool zTlem = true)
    {
        if (zTlem) PustaKostka(dc, k.X, k.Y, S);
        var c = Srodek(k, S);
        double rp = S * 0.19;
        bool wcisn = v.Wcisniete.Contains(k);
        switch (k.Typ)
        {
            case TypKostki.Tor:
            {
                var kol = KolorOdc(z?.Odc(k));
                foreach (var (a, b) in k.ParyK()) Linia(dc, PenPas(S), Pkt(k, a, S), c, Pkt(k, b, S));
                foreach (var (a, b) in k.ParyK()) Linia(dc, PenSzcz(kol, S), Pkt(k, a, S, 0.80), c, Pkt(k, b, S, 0.80));
                break;
            }
            case TypKostki.Zwrotnica:
                RysujZwrotnice(dc, k, z, v, S, c, rp, wcisn);
                break;
            case TypKostki.Sygnalizator:
                RysujSygnalizator(dc, k, z, v, S, c, rp, wcisn);
                break;
            case TypKostki.Szlak:
            case TypKostki.Koziol:
                RysujKoniec(dc, k, z, v, S, c, rp, wcisn);
                break;
            case TypKostki.Przycisk:
            {
                var r = new Rect(k.X * S + S * 0.13, k.Y * S + S * 0.13, S * 0.74, S * 0.74);
                bool w = v.Rozkaz == k.Rozkaz || (k.Rozkaz == Rozkazy.PZ && v.Podswietlenie);
                dc.DrawRoundedRectangle(w ? Br2("#4A4A46") : PrzyciskTlo, new Pen(w ? Wcisniety : PrzyciskRant, w ? 2.5 : 1.5), r, S * 0.08, S * 0.08);
                var t = Rozkazy.Napis(k.Rozkaz ?? "?");
                double rozm = t.Length <= 2 ? S * 0.34 : t.Length == 3 ? S * 0.27 : S * 0.21;
                Tekst(dc, t, c, rozm, Brushes.White);
                break;
            }
            case TypKostki.Lampa:
            {
                bool on = k.Rozkaz == Rozkazy.Uziemienie && z != null && z.Zwrotnice.Values.Any(x => x.Uziemienie);
                Lampka(dc, new Point(c.X, c.Y - S * 0.10), S * 0.17, on ? Czerwona : Br2("#5A2C28"));
                Tekst(dc, k.Tekst ?? (k.Rozkaz == Rozkazy.Uziemienie ? "Uziem." : k.Rozkaz), new Point(c.X, c.Y + S * 0.30), S * 0.18, Napis);
                break;
            }
            case TypKostki.Licznik:
            {
                int n = z != null && k.Rozkaz != null && z.Liczniki.TryGetValue(k.Rozkaz, out var l) ? l : 0;
                var r = new Rect(k.X * S + S * 0.08, k.Y * S + S * 0.16, S * 0.84, S * 0.42);
                dc.DrawRectangle(Br2("#0C0C0C"), new Pen(Br2("#555"), 1), r);
                Tekst(dc, (n % 1000).ToString("000"), new Point(c.X, r.Top + r.Height / 2), S * 0.30, Br2("#E8E8E0"), PismoCyfr);
                Tekst(dc, k.Tekst ?? k.Rozkaz, new Point(c.X, c.Y + S * 0.32), S * 0.18, Napis);
                break;
            }
            case TypKostki.Napis:
                Tekst(dc, k.Tekst ?? "", new Point(k.X * S + S * 0.12, c.Y), S * 0.40, Napis, null, true);
                break;
        }
        if (v.PokazOdcinki && k.JestTorem && !string.IsNullOrEmpty(k.Odcinek))
            Tekst(dc, k.Odcinek, new Point(k.X * S + S * 0.80, k.Y * S + S * 0.15), S * 0.17, OdcinekNapis);
    }

    static void RysujZwrotnice(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, Point c, double rp, bool wcisn)
    {
        foreach (var n in new[] { k.Wsp, k.Plus, k.Minus }) Linia(dc, PenPas(S), Pkt(k, n, S), c);
        var zs = z != null && z.Zwrotnice.TryGetValue(k, out var x) ? x : null;
        Brush wsp = KolorOdc(zs?.Odc), plus = Zgaszona, minus = Zgaszona, lampa = LampaZgaszona;
        if (zs != null)
        {
            bool pokaz = wcisn || v.Podswietlenie || zs.Utwierdzona || zs.Odc?.Zajety == true || zs.Odc?.Utwierdzony == true || zs.Zamknieta;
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
        Linia(dc, PenSzcz(wsp, S), Pkt(k, k.Wsp, S, 0.80), Ku(c, k.Wsp, rp + S * 0.07));
        Linia(dc, PenSzcz(plus, S), Ku(c, k.Plus, rp + S * 0.07), Pkt(k, k.Plus, S, 0.80));
        Linia(dc, PenSzcz(minus, S), Ku(c, k.Minus, rp + S * 0.07), Pkt(k, k.Minus, S, 0.80));
        Przycisk(dc, c, S, wcisn);

        // lampka czerwona i nazwa – po stronie wolnej od torów
        var suma = Wektor(k.Wsp) + Wektor(k.Plus) + Wektor(k.Minus);
        var wolna = suma.Length < 0.01 ? new Vector(0, 1) : -suma / suma.Length;
        Lampka(dc, c + wolna * S * 0.33, S * 0.08, lampa);
        var naroznik = new[] { Kier.NW, Kier.NE, Kier.SW, Kier.SE }.FirstOrDefault(n => n != k.Wsp && n != k.Plus && n != k.Minus);
        var pn = Pkt(k, naroznik, S, 0.62);
        Tekst(dc, k.Nazwa, pn, S * 0.24, Napis);
    }

    static void RysujSygnalizator(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, Point c, double rp, bool wcisn)
    {
        var tyl = k.Tyl;
        Linia(dc, PenPas(S), Pkt(k, tyl, S), c, Pkt(k, k.Kierunek, S));
        var ss = z != null && z.Sygnalizatory.TryGetValue(k, out var x) ? x : null;
        var odc = z?.Odc(k);
        Brush kTyl = KolorOdc(odc), kPrzod = Zgaszona, lampa = LampaZgaszona, samocz = null, zcz = null;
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
            if (ss.Zamkniety) kPrzod = Miga(v, Czerwona);
            bool sem = k.JestSemaforem;
            lampa = ss.Sygnal switch
            {
                Syg.Pociagowy => Zielona,
                Syg.Manewrowy => Biala,
                Syg.Zastepczy => Miga(v, Biala),
                _ => ss.ZarowkaStoj ? Miga(v, sem ? Zielona : Biala) : LampaZgaszona
            };
            if (z.Przebiegi.Any(r => r.Koniec == k && r.Zcz >= 0)) zcz = Miga(v, Biala);
        }
        Linia(dc, PenSzcz(kTyl, S), Pkt(k, tyl, S, 0.80), Ku(c, tyl, rp + S * 0.07));
        Linia(dc, PenSzcz(kPrzod, S), Ku(c, k.Kierunek, rp + S * 0.07), Pkt(k, k.Kierunek, S, 0.80));
        Przycisk(dc, c, S, wcisn);

        var f = Wektor(k.Kierunek);
        var prawo = new Vector(-f.Y, f.X);
        var pl = c + prawo * S * 0.35 + f * S * 0.06;
        if (k.JestSemaforem)
        {
            dc.DrawLine(new Pen(Napis, 1.2), c + prawo * S * 0.22, pl - prawo * S * 0.08);
            Lampka(dc, pl, S * 0.10, lampa);
        }
        else Lampka(dc, pl, S * 0.085, lampa, true);
        if (samocz != null) Lampka(dc, pl + f * S * 0.26, S * 0.065, samocz);
        if (zcz != null) Lampka(dc, pl - f * S * 0.26, S * 0.065, zcz);
        Tekst(dc, k.Nazwa, c - prawo * S * 0.36, S * 0.24, Napis);
    }

    static void RysujKoniec(DrawingContext dc, Kostka k, Zaleznosci z, StanWidoku v, double S, Point c, double rp, bool wcisn)
    {
        var tyl = k.Tyl;
        bool szlak = k.Typ == TypKostki.Szlak;
        var konc = Pkt(k, k.Kierunek, S, szlak ? 0.55 : 0.62);
        Linia(dc, PenPas(S), Pkt(k, tyl, S), c, konc);
        var odc = z?.Odc(k);
        Brush kol = KolorOdc(odc);
        if (z != null && z.Przebiegi.Any(r => r.Koniec == k && r.Stan == StanPrzebiegu.Nastawianie) && odc?.Zajety != true) kol = Miga(v, Biala);
        bool przycisk = k.MaPrzyciskAdresowy;
        var f = Wektor(k.Kierunek);
        var prawo = new Vector(-f.Y, f.X);
        if (przycisk)
        {
            Linia(dc, PenSzcz(kol, S), Pkt(k, tyl, S, 0.80), Ku(c, tyl, rp + S * 0.07));
            Linia(dc, PenSzcz(kol, S), Ku(c, k.Kierunek, rp + S * 0.07), Pkt(k, k.Kierunek, S, szlak ? 0.50 : 0.55));
        }
        else Linia(dc, PenSzcz(kol, S), Pkt(k, tyl, S, 0.80), Pkt(k, k.Kierunek, S, 0.55));
        if (szlak)
        {
            // grot – wyjazd na szlak
            var g = new StreamGeometry();
            using (var cx = g.Open())
            {
                var czub = Pkt(k, k.Kierunek, S, 0.95);
                cx.BeginFigure(czub, true, true);
                cx.LineTo(konc + prawo * S * 0.2, true, false);
                cx.LineTo(konc - prawo * S * 0.2, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(Pas, null, g);
        }
        else dc.DrawLine(new Pen(Pas, S * 0.10), konc + prawo * S * 0.28, konc - prawo * S * 0.28);
        if (przycisk) Przycisk(dc, c, S, wcisn);
        if (z != null && z.Przebiegi.Any(r => r.Koniec == k && r.Zcz >= 0)) Lampka(dc, c + prawo * S * 0.34, S * 0.065, Miga(v, Biala));
        Tekst(dc, k.Nazwa, c - prawo * S * 0.36, S * 0.22, Napis);
    }
}
