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
        Ok(!w.SymBtns.ContainsKey(ObrSymbole.Semafor) && w.SymBtns.ContainsKey(ObrSymbole.Przerwa), "paleta MOR-1: tylko symbole tego stylu");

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
        Ok(Odmawia<InvalidOperationException>(() => ObrSymbole.Nowy(w.Obraz.Kopia(), ObrSymbole.Semafor, w.Obraz.Odcinki[0].Id, 0.5, 1), "nie występuje"), "semafor w stylu MOR-1 (etap EM3) – odmowa");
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

        // --- przeskalowanie: skosy zostają 1 : 2
        var kop = w.Obraz.Kopia(); var ws = ObrSkala.Skaluj(new List<ObrObraz> { kop }, 1.5, 1.5, 8);
        Ok(ObrGraf.Uwagi(kop).Count == 0, $"przeskalowanie 1,5 × – wszystkie tory w kierunkach stylu ({ws.Opis()})");

        // --- szkic z UT i pulpit: trzy położenia zwrotnicy
        var dir2 = Path.Combine(dir, "szkic"); Directory.CreateDirectory(dir2); var ut2 = Path.Combine(dir2, "mijanka.ut.json"); File.Copy(ut, ut2);
        Ok(w.NewFromUt(ut2, mor), "nowe MOR-1 do szkicu"); await Settle(w); w.View.Fit();
        w.Side.SelectedItem = w.TabUt; await Settle(w);
        Click(All<Button>(w.UtPanel).First(b => b.Content as string == "Zaproponuj szkic…"));
        w.View.SimDrag(S(w, 96, 400), S(w, 1824, 640));
        var so = w.Obraz.Szkic == null ? null : ObrSzkic.JakoObraz(w.Obraz.Szkic, w.Obraz);
        Ok(so != null && ObrGraf.Uwagi(so).Count == 0 && ObrSymbole.Uwagi(so).All(x => !x.Tekst.Contains("stylu")) && so.Elementy.All(e => mor.Zna(e.Typ)), $"szkic z UT w MOR-1: skosy 1 : 2, bez symboli spoza stylu ({so?.Odcinki.Count} odcinków)");
        Click(All<Button>(w.SzkicBar).First(b => b.Content as string == "Przyjmij i edytuj")); Key(w, K.F8);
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
            Ok(Szare(ruch) < Szare(plus) && Szare(ruch) < Szare(minus), $"trzy położenia różnią się: „+” {Szare(plus)}, ruch {Szare(ruch)}, „-” {Szare(minus)} px toru");
            pw.Close();
        }
    }
}
