// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Lcs.Model;
using K = System.Windows.Input.Key;

namespace Lcs.EdytorZobrazowania2;

/// <summary>Styl MOR-1, etap EM2 (PLAN_EDYTOR_MOR.md § 7): plik, pióro 1 : 2, rozjazdy w trzech położeniach, rozdzielenie od EbiScreen.</summary>
public static partial class Test
{
    /// <summary>Piksel pulpitu / obrazu w jednostkach rysunku jest barwy <paramref name="c"/> (z dokładnością do wygładzania).</summary>
    static bool Barwa(BitmapSource b, double x, double y, Color c)
    {
        var px = new byte[4]; b.CopyPixels(new Int32Rect((int)Math.Round(x), (int)Math.Round(y), 1, 1), px, 4, 0);
        return Math.Abs(px[2] - c.R) < 40 && Math.Abs(px[1] - c.G) < 40 && Math.Abs(px[0] - c.B) < 40;
    }
    static byte[] Piksele(BitmapSource b) { var px = new byte[b.PixelWidth * b.PixelHeight * 4]; b.CopyPixels(px, b.PixelWidth * 4, 0); return px; }

    /// <summary>Etap EM3: sygnalizatory, chlebek, wykolejnica, koniec toru i perony – kształt, przerwa w torze, opisy, odmiany.</summary>
    static async Task SymboleMor1(MainWindow w, string dir, string ut, ObrStyl mor, Func<string, string> Shot, bool zrzuty)
    {
        var d3 = Path.Combine(dir, "symbole"); Directory.CreateDirectory(d3); var ut3 = Path.Combine(d3, "mijanka.ut.json"); File.Copy(ut, ut3);
        Ok(w.NewFromUt(ut3, mor), "nowe MOR-1 do symboli"); await Settle(w); w.View.Fit();
        Key(w, K.T);
        foreach (var y in new[] { 320, 448, 576 })
        {
            w.View.SimClick(S(w, 97, y + 2)); w.View.SimClick(S(w, 801, y + 2)); Key(w, K.Enter); await Settle(w);
        }
        Key(w, K.Escape);
        ObrElement Na(int y, int x, string typ, int kier, string tekst, string styl = null)
        {
            string id = null;
            w.Ch("Symbol", o =>
            {
                var e = o.Odcinki.First(q => ObrGraf.Konce(o, q) is var (a, b) && a[1] == y && b[1] == y && Math.Min(a[0], b[0]) <= x && Math.Max(a[0], b[0]) >= x);
                var (p, r) = ObrGraf.Konce(o, e);
                var el = ObrSymbole.Nowy(o, typ, e.Id, (x - p[0]) / (double)(r[0] - p[0]), kier * Math.Sign(r[0] - p[0])); id = el.Id;
                if (styl != null) { el.Styl = styl; el.Opisy[0].D = ObrSymbole.OpisDomyslny(o, el); }
                if (el.Opisy.Count > 0) el.Opisy[0].Tekst = tekst;
            });
            return w.Obraz.Elementy.First(q => q.Id == id);
        }
        Na(320, 200, ObrSymbole.Semafor, 1, "G"); Na(320, 296, ObrSymbole.Semafor, -1, "W"); Na(320, 392, ObrSymbole.Semafor, 1, "X", ObrSymbole.SemWjazdowy);
        Na(320, 488, ObrSymbole.Semafor, -1, "Y", ObrSymbole.SemPociagowy); Na(320, 584, ObrSymbole.Tarcza, 1, "1"); Na(320, 680, ObrSymbole.Tarcza, -1, "13");
        var pk = Na(448, 200, ObrSymbole.Pk, 1, "13k"); Na(448, 296, ObrSymbole.Pk, -1, "1k"); Na(448, 488, ObrSymbole.Wykolejnica, 1, "Wk1"); Na(448, 392, ObrSymbole.Tarcza, -1, "3");
        Na(448, 584, ObrSymbole.Powtarzacz, 1, "ISpX2"); Na(448, 744, ObrSymbole.Powtarzacz, -1, "ToY", ObrSymbole.PowtTarcza);
        w.Ch("Tory", o =>
        {
            ObrOdcinek Tor(int y) => o.Odcinki.First(q => ObrGraf.Konce(o, q).A[1] == y && ObrGraf.Konce(o, q).B[1] == y);
            Tor(576).Styl = ObrOdcinek.BezKontroli;
            foreach (var (y, t) in new[] { (448, "3c"), (576, "12") }) ObrSymbole.Nowy(o, ObrSymbole.NumerToru, Tor(y).Id, 0.8, 1).Opisy[0].Tekst = t;
            foreach (var (x, y) in new[] { (800, 448), (800, 576), (96, 576) }) ObrSymbole.Nowy(o, ObrSymbole.Koziol, o.Wezly.First(q => q.P[0] == x && q.P[1] == y).Id, 0, 1);
            int i = 0;
            foreach (var (x, y, h, st) in new[] { (120, 360, 32, (string)null), (328, 360, 32, ObrSymbole.PeronDol), (536, 360, 40, ObrSymbole.PeronObie) })
            {
                var el = ObrSymbole.Nowy(o, ObrSymbole.Peron, null, 0, 1, new[] { x, y }); el.Rozm = new[] { 184, h }; el.Styl = st;
                el.Opisy[0].Tekst = $"Peron {++i}"; el.Opisy[0].D = ObrSymbole.OpisDomyslny(o, el);
            }
            ObrSymbole.Nowy(o, ObrSymbole.Napis, null, 0, 1, new[] { 296, 536 }).Opisy[0].Tekst = "napis";
        });
        Ok(ObrSymbole.Uwagi(w.Obraz).Count == 0, $"symbole EM3 bez uwag ({string.Join("; ", ObrSymbole.Uwagi(w.Obraz).Select(x => x.Tekst))})");
        Ok(w.Obraz.Elementy.First(x => x.Typ == ObrSymbole.Napis).Wys == 14.5, "nowy napis MOR-1 – litery jak w opisach");

        var b = w.RenderObraz(w.Obraz); var s = Color.FromRgb(128, 128, 128); var c = Colors.Black;
        bool Sz(double x, double y) => Barwa(b, x, y, s); bool Cz(double x, double y) => Barwa(b, x, y, c);
        Ok(Sz(202, 315) && Sz(206, 320) && Sz(192.5, 314) && Cz(194, 320) && Cz(190, 314) && Sz(189, 320) && Sz(211, 320), "semafor z sygnałem manewrowym: trójkąt, grot za nim, 17 j. przerwy w torze");
        Ok(Sz(389, 316) && Sz(394, 320) && Cz(397, 316) && Cz(386, 316) && Sz(386, 320) && Sz(399, 320), "wjazdowy: sam trójkąt na jednym polu, bez drugiego znaku");
        Ok(Cz(581, 320) && Sz(581, 314) && Cz(683, 320), "tarcza: sam grot");
        Ok(Sz(200, 448) && Sz(200, 455) && Cz(200, 441) && Sz(296, 448) && Sz(296, 440) && Cz(296, 455), "chlebek po stronie opisu, tor pod nim ciągły");
        Ok(Sz(488, 442) && Cz(484, 448) && Cz(492, 448) && Sz(478, 448), "wykolejnica: kreska w przerwie 16 j.");
        Ok(Sz(800, 442) && Sz(796, 441) && Cz(796, 452), "koniec toru z kontrolą – klamra w stronę toru");
        Ok(Sz(576, 448) && Sz(591, 448) && Sz(584, 438) && Sz(584, 457) && Cz(584, 436) && Cz(578, 448) && Cz(582, 448) && Sz(585, 448) && Cz(589, 448) && Sz(570, 448) && Sz(597, 448), "powtarzacz: szara ramka 16 × 20 j., w środku grot ostrzem jak semafor, tor do ramki");
        Ok(Sz(736, 448) && Sz(751, 448) && Cz(740, 448) && Sz(742, 448) && Cz(746, 448), "tarcza ostrzegawcza: jak powtarzacz, grot w drugą stronę");
        Ok(Sz(200, 360) && Sz(200, 364) && Cz(200, 391) && Sz(400, 391) && Cz(400, 360) && Sz(600, 360) && Sz(600, 399), "perony: krawędź u góry, u dołu, z obu stron");

        // strona chlebka idzie za opisem, odmiana peronu przenosi opis
        w.Ch("Opis", o => o.Elementy.First(x => x.Id == pk.Id).Opisy[0].D = new[] { 0, -24 }); b = w.RenderObraz(w.Obraz);
        Ok(Sz(200, 440) && Cz(200, 455), "opis nad torem – chlebek przechodzi nad tor");
        w.Doc.Undo();
        var per = w.Obraz.Elementy.First(x => x.Typ == ObrSymbole.Peron && x.Styl == null);
        w.UstawStylEl(per.Id, ObrSymbole.PeronDol); Ok(w.Obraz.Elementy.First(x => x.Id == per.Id).Opisy[0].D[1] == 8, "odmiana „krawędź u dołu” – opis przy stronie otwartej"); w.Doc.Undo();
        Ok(w.SaveDoc(false) && ObrDocument.Load(w.Doc.Path).P.Obrazy[0].Elementy.Count(x => x.Styl == ObrSymbole.PeronObie) == 1, "odmiana peronu w pliku");
        // nazwa odcinka z gry: przypięcie toru bez opisu odcinka – w MOR-1 opis powstaje sam (JTS2), drugie przypięcie tego samego nie dubluje
        if (w.UtworzMapeGry("Testowo", "tt"))
        {
            var t576 = w.Obraz.Odcinki.Where(q => ObrGraf.Konce(w.Obraz, q) is var (a, c) && a[1] == 576 && c[1] == 576).Select(q => q.Id).ToList();
            w.PrzypnijGra("l1_tt_its2", (ObrMapaGry.Odcinki, t576));
            w.PrzypnijGra("l1_tt_its2", (ObrMapaGry.Odcinki, t576));
            var op = w.Obraz.Elementy.Where(x => x.Typ == ObrSymbole.OpisOdcinka && t576.Contains(x.Na)).ToList();
            Ok(op.Count == 1 && op[0].Opisy[0].Tekst == "JTS2", $"MOR-1: przypięcie toru do l1_tt_its2 – nowy opis odcinka „{string.Join(",", op.Select(x => x.Opisy[0].Tekst))}”");
        }
        else Ok(false, "MOR-1: mapa gry do nazw odcinków");
        if (zrzuty) { w.View.ClearSelection(); w.SavePng(Shot("_symbole"));w.View.Fit(); await Settle(w); Save(w, Shot("_symbole_edytor")); }
    }

    /// <summary>Etap EM4: przejazdy w trzech odmianach (przerwy przy torach), strzałka blokady nad torem, wskaźniki stacji z klocka, głowica trzytorowa.</summary>
    static async Task SymboleMor4(MainWindow w, string dir, string ut, ObrStyl mor, Func<string, string> Shot, bool zrzuty)
    {
        var d4 = Path.Combine(dir, "em4"); Directory.CreateDirectory(d4); var ut4 = Path.Combine(d4, "mijanka.ut.json"); File.Copy(ut, ut4);
        Ok(w.NewFromUt(ut4, mor), "nowe MOR-1 do symboli EM4"); await Settle(w); w.View.Fit();
        Key(w, K.T);
        foreach (var y in new[] { 320, 448, 576 }) { w.View.SimClick(S(w, 97, y + 2)); w.View.SimClick(S(w, 801, y + 2)); Key(w, K.Enter); await Settle(w); }
        Key(w, K.Escape);
        ObrElement Na(int y, int x, string typ, string styl, int[] rozm = null, string tekst = null)
        {
            string id = null;
            w.Ch("Symbol", o =>
            {
                var e = o.Odcinki.First(q => ObrGraf.Konce(o, q) is var (a, b) && a[1] == y && b[1] == y && Math.Min(a[0], b[0]) <= x && Math.Max(a[0], b[0]) >= x);
                var (p, r) = ObrGraf.Konce(o, e);
                var el = ObrSymbole.Nowy(o, typ, e.Id, (x - p[0]) / (double)(r[0] - p[0]), Math.Sign(r[0] - p[0])); id = el.Id;
                el.Styl = styl; if (rozm != null) el.Rozm = rozm;
                if (el.Opisy.Count > 0) { el.Opisy[0].Tekst = tekst; el.Opisy[0].D = ObrSymbole.OpisDomyslny(o, el); }
            });
            return w.Obraz.Elementy.First(q => q.Id == id);
        }
        var lx = Na(448, 600, ObrSymbole.Przejazd, null, null, "LX2");
        Ok(lx.Rozm.SequenceEqual(new[] { 48, 48 }) && lx.Opisy[0].D.SequenceEqual(new[] { 0, -64 }), "przejazd MOR-1: rozwidlenie 48 j. od toru, nazwa nad nim środkiem");
        w.UstawRozmiar(lx.Id, new[] { 176, 176 });
        Ok(w.Obraz.Elementy.First(x => x.Id == lx.Id).Opisy[0].D.SequenceEqual(new[] { 0, -192 }), "większy zasięg – nazwa idzie za końcem linii");
        Na(320, 700, ObrSymbole.Przejazd, ObrSymbole.PrzejazdSsp, null, "ssp126");
        Na(576, 480, ObrSymbole.Przejazd, ObrSymbole.PrzejazdBezZal, null, "bz1");
        Na(320, 250, ObrSymbole.StrzalkaBlokady, null);
        w.Ch("Wskaźniki i nastawnia", o =>
        {
            ObrKlocki.Wstaw(o, mor.Klocek(ObrKlocki.Wskazniki, 64, 0), 1000, 200);
            var n = ObrSymbole.Nowy(o, ObrSymbole.Napis, null, 0, 1, new[] { 1240, 296 }); n.Styl = ZobNapis.Nastawnia; n.Opisy[0].Tekst = "MJ";
            ObrSymbole.Nowy(o, ObrSymbole.WskaznikStacji, null, 0, 1, new[] { 1240, 400 }).Styl = ObrSymbole.WskWzorzec;
        });
        Ok(w.Obraz.Elementy.Count(x => x.Typ == ObrSymbole.WskaznikStacji) == 5, "klocek „komplet wskaźników stacji” – cztery wskaźniki, piąty – wzorzec barw");
        Ok(ObrSymbole.Uwagi(w.Obraz).Count == 0, $"symbole EM4 bez uwag ({string.Join("; ", ObrSymbole.Uwagi(w.Obraz).Select(x => x.Tekst))})");

        var b = w.RenderObraz(w.Obraz); var s = Color.FromRgb(128, 128, 128); var c = Colors.Black;
        bool Sz(double x, double y) => Barwa(b, x, y, s); bool Cz(double x, double y) => Barwa(b, x, y, c); bool Kol(double x, double y) => !Cz(x, y) && !Sz(x, y);
        Ok(Kol(600, 400) && Kol(600, 300) && Cz(600, 443) && Sz(600, 448) && Cz(600, 453) && Kol(600, 470) && Cz(600, 315) && Kol(593, 273) && Kol(605, 622), "przejazd: linia z przerwą ±9 j. przy każdym torze, rozwidlenia na końcach");
        Ok(Sz(700, 300) && Cz(700, 316) && Sz(696, 336) && Sz(704, 336) && Cz(700, 330) && Sz(700, 356) && Sz(696, 272), "SSP: słupek, poprzeczka, czujniki pod torem");
        Ok(Sz(250, 304) && Sz(258, 304) && Sz(242, 304) && Sz(250, 320) && Cz(250, 312), "strzałka blokady 16 j. nad torem, dwustronna, tor pod nią ciągły");
        Ok(Barwa(b, 1092, 296, Color.FromRgb(0, 255, 0)) && Barwa(b, 976, 352, Color.FromRgb(0, 80, 160)) && Sz(976, 296) && Barwa(b, 1224, 392, Color.FromRgb(255, 0, 0)), "wskaźniki: V zielone, licznik na niebieskim tle, ramka StZal, wzorzec barw");
        Ok(Sz(1224, 296) && Sz(1255, 296) && Cz(1240, 296), "ikona nastawni MOR – podwójna ramka, bez skrótu");

        // odstępy SBL wg wzoru Będzina: pola 80 j. w osi toru, przerwa 2 j., bez kolumny, opis 16 j. nad torem; koniec szlaku – strzałka nad pierwszym polem
        {
            Ok(mor.Zna(ObrSymbole.OdstepySbl) && w.SymBtns.ContainsKey(ObrSymbole.OdstepySbl), "MOR-1 zna odstępy SBL (klocek w palecie)");
            string odId = null, wz = null;
            w.Ch("Szlak SBL", o =>
            {
                var (wzl, _) = ObrKlocki.Wstaw(o, ObrKlocki.Lamana(new[] { 0, 0 }, new[] { 640, 0 }), 160, 960);
                wz = wzl.First(id => ObrGraf.Wezel(o, id).P[0] == 160);
                var od = ObrSymbole.Nowy(o, ObrSymbole.OdstepySbl, wz, 0, 1); odId = od.Id;
                for (int i = 0; i < od.Opisy.Count; i++) od.Opisy[i].Tekst = $"it30{7 - i}1";
            });
            var od = w.Obraz.Elementy.First(x => x.Id == odId); var pola = ObrSymbole.PolaSbl(w.Obraz, od);
            Ok(pola.Count == 4 && pola.All(p => !p.Kolumna) && od.Rozm[0] == 0 && od.Opisy.Count == 4 && od.Opisy[0].D.SequenceEqual(new[] { 0, -16 })
               && Math.Abs(pola[^1].Ax - 161) < 1e-6 && Math.Abs(pola[^1].Bx - 239) < 1e-6 && Math.Abs(pola[0].Bx - 479) < 1e-6,
                $"odstępy SBL MOR-1: 4 pola po 80 j. z przerwą 2 j., bez kolumny, opis 16 j. nad ({string.Join(" ", pola.Select(p => $"{p.Ax}-{p.Bx}"))})");
            w.KlocekKoniecSzlaku(wz);
            var st = w.Obraz.Elementy.Last(x => x.Typ == ObrSymbole.StrzalkaBlokady); var sem = w.Obraz.Elementy.Last(x => x.Typ == ObrSymbole.Semafor);
            double sx = ObrSymbole.Pozycja(w.Obraz, st).Value.X, mx = ObrSymbole.Pozycja(w.Obraz, sem).Value.X;
            Ok(Math.Abs(sx - (160 + 320 + 20)) <= 8 && Math.Abs(mx - (160 + 320 + 44)) <= 8, $"koniec szlaku przy odstępach MOR-1: strzałka za polami, 24 j. przed semaforem (strzałka x {sx}, semafor x {mx})");
            var op0 = ObrView.OpisPkt(w.Obraz, od, od.Opisy[0], 0);
            Ok(op0 is var (o0x, _) && Math.Abs(o0x - (401 + (500 - 16 - 401) / 2.0)) < 1, $"nazwa pola przy stacji za strzałką blokady, nad częścią dalej od stacji (x {op0?.X})");
            var bs = w.RenderObraz(w.Obraz); var sz = Color.FromRgb(128, 128, 128);
            Ok(Barwa(bs, 200, 960, sz) && Barwa(bs, 360, 960, sz) && !Barwa(bs, 240, 960, sz) && !Barwa(bs, 400, 960, sz) && Barwa(bs, 480, 960, sz) && Barwa(bs, 481, 960, sz),
                "pola SBL szare, przerwy między polami czarne, pole przy stacji bez przerwy do toru przed semaforem");
        }

        // klocek głowicy: trzy tory, dwa rozjazdy, skosy 1 : 2
        int rz0 = Rozjazdy(w);
        w.Ch("Głowica", o => ObrKlocki.Wstaw(o, mor.Klocek(ObrKlocki.Glowica, 64, 0), 160, 704));
        Ok(Rozjazdy(w) == rz0 + 2 && ObrGraf.Uwagi(w.Obraz).Count == 0, $"klocek „głowica trzytorowa” – dwa rozjazdy, skosy 1 : 2 ({Graf(w)})");

        // odmiana przejazdu i zasięg w pliku; EbiScreen go nie zna – zostaje przy swoim (28 j., jeden rodzaj)
        Ok(w.SaveDoc(false) && ObrDocument.Load(w.Doc.Path).P.Obrazy[0].Elementy.Count(x => x.Typ == ObrSymbole.Przejazd && x.Styl != null) == 2, "odmiany przejazdów w pliku");
        Ok(!ObrStyl.Nowego.Odmiany(ObrSymbole.Przejazd).Any() && !ObrStyl.Nowego.Zna(ObrSymbole.WskaznikStacji) && ObrStyl.Nowego.ZasiegPrzejazdu == 28, "EbiScreen: przejazd bez odmian, bez wskaźników stacji");
        if (zrzuty) { w.View.ClearSelection(); w.SavePng(Shot("_em4")); w.View.Fit(); await Settle(w); Save(w, Shot("_em4_edytor")); }
    }

    static string zrzutEm3(string shot) => shot == null ? null : Path.ChangeExtension(shot, null) + "_pulpit_przebieg.png";

    static async Task RunMor1(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_mor1"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka.ut.json"); File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka.ut.json"), ut);
        var mor = ObrStyl.Dla("mor1");
        string Shot(string s) => Path.ChangeExtension(shot, null) + s + ".png";

        // --- plik: osobna nazwa, wersja 3; zobrazowanie EbiScreen tej samej stacji zostaje
        Ok(w.NewFromUt(ut) && w.SaveDoc(false) && w.Doc.Path.EndsWith("mijanka.zob.json"), "zobrazowanie EbiScreen mijanki zapisane");
        var ebi = w.Doc.Path; var ebiT = File.ReadAllText(ebi);
        Ok(w.NewFromUt(ut, mor) && w.Obraz.Styl == mor && w.Doc.DefaultPath.EndsWith("mijanka.mor1.zob.json") && w.Obraz.Rzedy.Contains(320), $"nowe zobrazowanie MOR-1 – osobny plik {Path.GetFileName(w.Doc.DefaultPath)}, prowadnice co 64 j.");
        await Settle(w); w.View.Fit();
        Ok(w.SymBtns.Keys.All(mor.Zna) && mor.Paleta.All(p => w.SymBtns.ContainsKey(p.Typ)) && !w.SymBtns.ContainsKey(ObrSymbole.PolePip) && w.SymBtns.ContainsKey(ObrSymbole.Powtarzacz) && w.SymBtns.ContainsKey(ObrSymbole.Przejazd), "paleta MOR-1: tylko symbole tego stylu (z klockami szlaku)");

        // --- pióro: tory i skosy 1 : 2
        async Task Tor(params int[][] pts)
        {
            if (w.View.Tool != ObrTool.Tor) Key(w, K.T);
            foreach (var p in pts) w.View.SimClick(S(w, p[0] + 1, p[1] + 2));
            if (w.View.Draft.Count > 0) Key(w, K.Enter);
            await Settle(w);
        }
        int[] P(int x, int y) => new[] { x, y };
        await Tor(P(96, 384), P(1000, 384));
        await Tor(P(400, 384), P(432, 320), P(1000, 320));
        Ok(Jest(w, 400, 384, 432, 320) && Jest(w, 432, 320, 1000, 320) && Rozjazdy(w) == 1, $"skos 1 : 2 między rzędami, rozjazd powstał sam ({Graf(w)})");
        await Tor(P(96, 448), P(1000, 448));
        await Tor(P(352, 384), P(384, 448));
        await Tor(P(96, 512), P(1000, 512));
        await Tor(P(432, 448), P(464, 512));
        await Tor(P(496, 512), P(528, 576), P(1000, 576));
        await Tor(P(528, 576), P(560, 640), P(1000, 640));
        Ok(Rozjazdy(w) == 7 && ObrGraf.Uwagi(w.Obraz).Count == 0, $"głowica: 7 rozjazdów (też na załamaniu toru), uwag brak ({string.Join("; ", ObrGraf.Uwagi(w.Obraz).Select(x => x.Tekst))})");
        Key(w, K.Escape);

        // --- numery i tory
        void Numer(int x, int y, string nr, string styl = null)
        {
            w.NumerZwrotnicy(W(w, x, y).Id); var el = ObrSymbole.ZwrotnicaW(w.Obraz, W(w, x, y).Id);
            w.Ch("Numer", o => { var z = ObrSymbole.ZwrotnicaW(o, W(w, x, y).Id); z.Opisy[0].Tekst = nr; z.Styl = styl; });
            Key(w, K.Escape); w.View.ClearSelection();
        }
        Numer(352, 384, "16"); Numer(400, 384, "15"); Numer(384, 448, "14cd"); Numer(432, 448, "14ab"); Numer(464, 512, "13cd"); Numer(496, 512, "13ab"); Numer(528, 576, "12", ObrSymbole.PlusBok);
        w.Ch("Numery torów", o =>
        {
            foreach (var (y, t) in new[] { (320, "3"), (384, "1"), (448, "2"), (512, "4"), (576, "6"), (640, "8") })
            {
                var e = o.Odcinki.Where(x => ObrGraf.Konce(o, x) is var (a, b) && a[1] == y && b[1] == y).MaxBy(x => Math.Abs(ObrGraf.Konce(o, x).A[0] - ObrGraf.Konce(o, x).B[0]));
                ObrSymbole.Nowy(o, ObrSymbole.NumerToru, e.Id, 0.5, 1).Opisy[0].Tekst = t;
            }
        });
        Ok(Odmawia<InvalidOperationException>(() => ObrSymbole.Nowy(w.Obraz.Kopia(), ObrSymbole.PolePip, null, 0, 1, new[] { 0, 0 }), "nie występuje"), "okno numeru pociągu w stylu MOR-1 (bez wzoru) – odmowa");
        Ok(ObrSymbole.ZwrotnicaW(w.Obraz, W(w, 528, 576).Id).Opisy[0].D.SequenceEqual(P(8, -16)), "numer rozjazdu na załamaniu – nad torem poziomym, z dala od skosu");
        Ok(ObrSymbole.Uwagi(w.Obraz).All(x => !x.Tekst.Contains("stylu")), "F7 bez uwag o stylu");

        // --- rysunek: położenie „+” jak na wzorze
        var b1 = w.RenderObraz(w.Obraz); var szary = Color.FromRgb(128, 128, 128); var czarny = Colors.Black;
        Ok(Barwa(b1, 200, 384, szary) && Barwa(b1, 200, 383, szary) && Barwa(b1, 200, 387, czarny), "tor szary, 3 j.");
        Ok(Barwa(b1, 352 + 8, 384, szary) && Barwa(b1, 352 + 4, 392, czarny) && Barwa(b1, 368, 416, szary), "położenie „+”: na wprost ciągle, odgałęzienie odsunięte o 16 j.");
        Ok(Barwa(b1, 528 + 8, 576, szary) && Barwa(b1, 528 - 4, 568, szary) && Barwa(b1, 528 + 4, 584, czarny) && Barwa(b1, 544, 608, szary), "rozjazd na załamaniu, „+” na bok: skos do węzła i tor poziomy, drugi skos odsunięty");
        if (shot != null) { w.SavePng(Shot("_glowica")); w.View.ClearSelection(); w.View.Fit(); await Settle(w); Save(w, Shot("_edytor")); }

        // --- zapis, odczyt, zmiana stylu pliku w tym samym oknie: te same piksele (§ 2a, dowód 3)
        Ok(w.SaveDoc(false) && ObrDocument.WersjaPliku(File.ReadAllText(w.Doc.Path)) == 3 && File.ReadAllText(w.Doc.Path).Contains("\"mor1\"") && File.ReadAllText(ebi) == ebiT, "zapis: wersja 3, styl „mor1”; plik EbiScreen bez zmian");
        var mp = w.Doc.Path; var px1 = Piksele(w.RenderObraz(w.Obraz)); int symMor = w.SymBtns.Count;
        Ok(w.OpenPath(ebi) && w.Obraz.Styl == ObrStyl.Nowego && w.SymBtns.ContainsKey(ObrSymbole.Semafor), "potem plik EbiScreen – jego paleta");
        var fr = ObrDocument.Load(mp).P.Obrazy[0]; w.SchowekTest(ObrGraf.Kopiuj(fr, fr.Wezly.Select(x => x.Id), fr.Odcinki.Select(x => x.Id))); w.Paste(false);
        Ok(w.Obraz.Odcinki.Count == 0 && w.LastMessage.Contains("mieszać") && w.DolaczZob(mp) != null, "wklejenie i dołączenie MOR-1 do EbiScreen – odmowa");
        Ok(w.OpenPath(mp) && w.SymBtns.Count == symMor && Piksele(w.RenderObraz(w.Obraz)).SequenceEqual(px1), "z powrotem MOR-1 – ta sama paleta i te same piksele");

        await SymboleMor1(w, dir, ut, mor, Shot, shot != null);
        await SymboleMor4(w, dir, ut, mor, Shot, shot != null);
        await PrzeniesZEbi(w, dir, ut, mor);
        Ok(w.OpenPath(mp), "z powrotem głowica MOR-1");

        // --- przeskalowanie: skosy zostają 1 : 2
        var kop = w.Obraz.Kopia(); var ws = ObrSkala.Skaluj(new List<ObrObraz> { kop }, 1.5, 1.5, 8);
        Ok(ObrGraf.Uwagi(kop).Count == 0, $"przeskalowanie 1,5 × – wszystkie tory w kierunkach stylu ({ws.Opis()})");

        // --- szkic z UT i pulpit: trzy położenia zwrotnicy
        var dir2 = Path.Combine(dir, "szkic"); Directory.CreateDirectory(dir2); var ut2 = Path.Combine(dir2, "mijanka.ut.json");
        var u2 = UtDocument.Deserialize(File.ReadAllText(ut)); var t2 = u2.Devices.First(x => x.Name == "F").Track;
        u2.Devices.Add(new UtDevice { Kind = UtDevice.Semafor, Funkcja = UtDevice.FPk, Name = "2k", Track = t2, S = 60, Dir = -1 });
        u2.Devices.Add(new UtDevice { Kind = UtDevice.Wykolejnica, Name = "Wk1", Track = t2, S = 200 });
        u2.Devices.Add(new UtDevice { Kind = UtDevice.TarczaMan, Name = "3", Track = t2, S = 320, Dir = 1 });
        u2.Platforms.Add(new UtPlatform { Id = "per1", Name = "1", Track = t2, S0 = 500, S1 = 700 });
        u2.LevelCrossings.Add(new UtLevelCrossing { Id = "lc1", Name = "LX2", Track = t2, S = 420 });
        File.WriteAllText(ut2, UtDocument.Serialize(u2));
        Ok(w.NewFromUt(ut2, mor), "nowe MOR-1 do szkicu"); await Settle(w); w.View.Fit();
        w.Side.SelectedItem = w.TabUt; await Settle(w);
        Click(All<Button>(w.UtPanel).First(b => b.Content as string == "Zaproponuj szkic…"));
        w.View.SimDrag(S(w, 96, 400), S(w, 1824, 640));
        var so = w.Obraz.Szkic == null ? null : ObrSzkic.JakoObraz(w.Obraz.Szkic, w.Obraz);
        Ok(so != null && ObrGraf.Uwagi(so).Count == 0 && ObrSymbole.Uwagi(so).All(x => !x.Tekst.Contains("stylu")) && so.Elementy.All(e => mor.Zna(e.Typ)), $"szkic z UT w MOR-1: skosy 1 : 2, bez symboli spoza stylu ({so?.Odcinki.Count} odcinków)");
        Click(All<Button>(w.SzkicBar).First(b => b.Content as string == "Przyjmij i edytuj")); Key(w, K.F8);
        w.Ch("Peron", o =>
        {
            var el = ObrSymbole.Nowy(o, ObrSymbole.Peron, null, 0, 1, new[] { 880, 444 }); el.Rozm = new[] { 184, 40 }; el.Styl = ObrSymbole.PeronObie;
            el.Opisy[0].Tekst = "Peron 1"; el.Opisy[0].D = ObrSymbole.OpisDomyslny(o, el);
            o.Przypiecia.Add(new ObrPrzypiecie { El = el.Id, Ut = "per1", Stan = ObrPrzypiecie.Potwierdzone });
            // przejazd na torze semafora F (ten sam tor UT), wskaźniki stacji z klocka
            var f = o.Elementy.First(x => o.Przypiecia.Any(q => q.El == x.Id && q.Ut == u2.Devices.First(d => d.Name == "F").Id));
            var px = ObrSymbole.Nowy(o, ObrSymbole.Przejazd, f.Na, Math.Clamp(f.T + 0.15, 0.05, 0.95), 1); px.Opisy[0].Tekst = "LX2"; px.Opisy[0].D = ObrSymbole.OpisDomyslny(o, px);
            o.Przypiecia.Add(new ObrPrzypiecie { El = px.Id, Ut = "lc1", Stan = ObrPrzypiecie.Potwierdzone });
            ObrKlocki.Wstaw(o, mor.Klocek(ObrKlocki.Wskazniki, 64, 0), 160, 120);
            o.Elementy.First(x => x.Typ == ObrSymbole.WskaznikStacji && x.Styl == ObrSymbole.WskNapiecie).Naraz = 1;     // „A max” już przy jednej zwrotnicy
        });
        var sim = Path.Combine(dir2, "stacja.json");
        Ok(w.DoSymulatora(sim) != null && LcsWidzew.Model.Station.Load(sim).Wyglad == "mor1", $"Do symulatora: styl MOR-1 w pliku stacji ({w.LastMessage})");
        var pw = w.Podglad();
        Ok(pw != null && pw.Station.Wyglad == "mor1" && pw.Station.Switches.Count == 4, $"podgląd pulpitu w stylu MOR-1 ({w.LastMessage})");
        if (pw != null)
        {
            OffScreen(pw); pw.Show(); await Settle(pw);
            var nr = pw.Station.Switches.Keys.First(); var def = pw.Station.Switches[nr]; var n = pw.Station.Nodes[def.Node];
            BitmapSource Pulpit()
            {
                // obraz 1 : 1 w układzie rysunku
                pw.UpdateLayout(); var b = new RenderTargetBitmap((int)pw.Panel.ActualWidth, (int)pw.Panel.ActualHeight, 96, 96, PixelFormats.Pbgra32); b.Render(pw.Panel); b.Freeze(); return b;
            }
            var plus = Piksele(Pulpit()); if (shot != null) pw.Save(Shot("_pulpit_plus"));
            var r = pw.Ses.Exec($"{nr} Minus"); pw.Czas(1.5); await Settle(pw);
            Ok(pw.Sim.Sws[nr].Moving != null, $"polecenie „{nr} Minus” – przestawianie ({r.Msg})");
            var ruch = Piksele(Pulpit()); if (shot != null) pw.Save(Shot("_pulpit_ruch"));
            pw.Czas(10); await Settle(pw);
            Ok(pw.Sim.Sws[nr].Pos == "-" && pw.Sim.Sws[nr].Moving == null, "położenie „-” z kontrolą");
            var minus = Piksele(Pulpit()); if (shot != null) pw.Save(Shot("_pulpit_minus"));
            int Szare(byte[] p) { int c = 0; for (int i = 0; i < p.Length; i += 4) if (p[i] > 100 && p[i] < 150 && p[i + 1] == p[i] && p[i + 2] == p[i]) c++; return c; }
            int Czerwone(byte[] p) { int c = 0; for (int i = 0; i < p.Length; i += 4) if (p[i + 2] > 240 && p[i + 1] < 15 && p[i] < 15) c++; return c; }
            Ok(Czerwone(ruch) - Czerwone(plus) > 150 && Czerwone(minus) - Czerwone(plus) < 50, $"„A max” (granica 1 zwrotnica): A jasnoczerwone tylko w ruchu – czerwonych px: „+” {Czerwone(plus)}, ruch {Czerwone(ruch)}, „-” {Czerwone(minus)}");
            Ok(Szare(ruch) < Szare(plus) && Szare(ruch) < Szare(minus),$"trzy położenia różnią się: „+” {Szare(plus)}, ruch {Szare(ruch)}, „-” {Szare(minus)} px toru");
            var pkD = pw.Station.Signals.Values.First(x => x.Type == "pk"); var wkD = pw.Station.Derailers.Values.First();
            Ok(pkD.Lbl is { Length: 2 } && pkD.Lbl[1] == -24 && wkD.Lbl is { Length: 2 } && pw.Station.Switches.Values.All(x => x.Lbl != null), "położenie opisów z obrazu w symulatorze");
            Ok(pw.Station.Display.Platforms.Any(x => x.Odmiana == ObrSymbole.PeronObie && x.Name == "Peron 1"), "peron z odmianą na pulpicie");
            var dsp = pw.Station.Display;
            Ok(dsp.Crossings.Any(x => x.Name == "LX2" && x.Kind == "Y" && x.Km.Contains(',')) && dsp.Indicators.Count == 4 && dsp.Indicators.Any(x => x.Kind == ObrSymbole.WskLicznik && x.Post == "MJ") && dsp.Indicators.Any(x => x.Kind == ObrSymbole.WskNapiecie && x.Max == 1),
                $"przejazd z kilometrem i wskaźniki stacji na pulpicie ({string.Join(", ", dsp.Crossings.Select(x => x.Name + " " + x.Km))})");
            if (shot != null) pw.Save(Shot("_pulpit_em4"));
            pw.Ses.Exec($"{nr} Plus"); pw.Czas(12); await Settle(pw);
            int ri = pw.Routes.FindIndex(x => x.Type == "P" && x.Start.EndsWith("A")); var nast = pw.Nastaw(ri); pw.Czas(20); await Settle(pw);
            if (zrzutEm3(shot) is string z3) pw.Save(z3);
            var po = Pulpit(); var pn = new byte[po.PixelWidth * po.PixelHeight * 4]; po.CopyPixels(pn, po.PixelWidth * 4, 0);
            int Barwne(int r0, int g0, int b0) { int c = 0; for (int i = 0; i < pn.Length; i += 4) if (Math.Abs(pn[i + 2] - r0) < 20 && Math.Abs(pn[i + 1] - g0) < 20 && Math.Abs(pn[i] - b0) < 20) c++; return c; }
            Ok(nast.Ok && Barwne(0, 255, 0) > 500, $"przebieg {pw.RouteBox.Items[ri]} nastawiony – zielona droga i sygnał ({nast.Msg})");
            pw.Close();
        }
    }
    /// <summary>„Z innego stylu…” (prośba właściciela 2026-12-16): obraz EbiScreen do pustego obrazu MOR-1 – łącznik fazka–pion–fazka staje się skosem 1 : 2.</summary>
    static async Task PrzeniesZEbi(MainWindow w, string dir, string ut, ObrStyl mor)
    {
        var d = Path.Combine(dir, "przenies"); Directory.CreateDirectory(d); var utp = Path.Combine(d, "mijanka.ut.json"); File.Copy(ut, utp);
        // EbiScreen: tory w rzędach 208 i 272, łącznik z rozjazdu (400, 272) fazką 45° do (392, 264), pionem do (392, 216), fazką do (384, 208)
        var ebi = new ObrProject { Ut = utp };
        var o = new ObrObraz { Styl = ObrStyl.Nowego, Nazwa = "Mijanka EBI" };
        ObrWezel W(int x, int y) { var n = new ObrWezel { P = new[] { x, y } }; o.Wezly.Add(n); return n; }
        ObrOdcinek E(ObrWezel a, ObrWezel b) { var e = new ObrOdcinek { A = a.Id, B = b.Id }; o.Odcinki.Add(e); return e; }
        var a0 = W(96, 272); var r = W(400, 272); var a1 = W(1000, 272);
        var b0 = W(96, 208); var r2 = W(384, 208); var b1 = W(1000, 208);
        var f1 = W(392, 264); var f2 = W(392, 216);
        E(a0, r); E(r, a1); E(b0, r2); E(r2, b1);
        var e1 = E(r, f1); var e2 = E(f1, f2); var e3 = E(f2, r2);
        var zw = new ObrElement { Typ = ObrSymbole.Zwrotnica, Na = e1.Id, T = 0, Opisy = { new ObrOpis { Rola = ObrSymbole.Numer, Tekst = "1" } } };
        var pip = new ObrElement { Typ = ObrSymbole.PolePip, P = new[] { 600, 400 } };
        o.Elementy.Add(zw); o.Elementy.Add(pip);
        ebi.Obrazy.Add(o);
        var ebiPath = Path.Combine(d, "mijanka.zob.json"); File.WriteAllText(ebiPath, ObrDocument.Serialize(ebi));
        Ok(w.NewFromUt(utp, mor) && w.SaveDoc(false), "nowe puste zobrazowanie MOR-1 do przeniesienia"); await Settle(w);
        var celId = w.Obraz.Id; int r0 = w.Obraz.Rzedy[0];
        Ok(w.PrzeniesZeStylu(ebiPath) == null, $"Z innego stylu: przeniesiono ({w.LastMessage})");
        var m = w.Obraz;
        var P = m.Wezly.ToDictionary(x => x.Id, x => x.P);
        Ok(m.Id == celId && w.Doc.P.Obrazy.Count == 1 && m.Styl == mor, "pusty obraz MOR-1 zastąpiony, jeden obraz");
        Ok(m.Elementy.Any(x => x.Id == zw.Id) && !m.Elementy.Any(x => x.Typ == ObrSymbole.PolePip) && w.LastMessage.Contains("pominięto"), "zwrotnica z tym samym id, pole PIP (bez odpowiednika w MOR-1) pominięte z uwagą");
        Ok(P[b0.Id][1] == r0 && P[a0.Id][1] == r0 + 64 && m.Rzedy.Contains(r0) && m.Rzedy.Contains(r0 + 64), $"tory na prowadnicach MOR-1 ({r0}, {r0 + 64})");
        var lacz = new[] { e1, e2, e3 }.Select(e => m.Odcinki.FirstOrDefault(x => x.Id == e.Id)).Where(x => x != null).ToList();
        bool skos = lacz.All(e => { var (pa, pb) = (P[e.A], P[e.B]); var pts = new List<int[]> { pa }; pts.AddRange(e.Pkt); pts.Add(pb);
            return pts.Zip(pts.Skip(1)).All(z => Math.Abs(z.Second[1] - z.First[1]) == 2 * Math.Abs(z.Second[0] - z.First[0]) && z.Second[0] != z.First[0]); });
        Ok(skos && Math.Abs(P[r.Id][0] - P[r2.Id][0]) == 32 && P[a0.Id][0] == 96 && P[b1.Id][0] == 1000, $"łącznik – skos 1 : 2 (32 na 64), bez pionu ({lacz.Count} odcinki, rozjazdy {P[r.Id][0]} / {P[r2.Id][0]})");
        Ok(w.DoPoprawyPoPrzeniesieniu.Count == 0 && File.ReadAllText(ebiPath).Contains("392"), "nic do poprawy, plik EbiScreen bez zmian");
        Ok(w.SaveDoc(false) && ObrDocument.Load(w.Doc.Path).P.Styl == mor, "zapis w stylu MOR-1");
        w.DoUndo(); await Settle(w);
        Ok(w.Obraz.Odcinki.Count == 0, "Ctrl+Z – obraz znów pusty");
    }
}
