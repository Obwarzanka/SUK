// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows.Controls;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// „Przeskaluj rysunek” (prośba właściciela 2026-12-07): mniejszy / większy pulpit, tylko geometria; kilka obrazów jednego obszaru tą samą skalą
/// nadal do siebie pasuje (krawędź obrazu i końce torów na krawędzi), ukosy 45° zostają, Ctrl+Z / Ctrl+Y, eksport do symulatora.
/// </summary>
public static partial class Test
{
    static async Task RunSkala(MainWindow w, string shot)
    {
        // 1) model: skosy rozjazdów (ukosy 8 i 16 j., odstępy 16 / 40 / 96 j.) – po 50 / 75 / 150 % bez nowych uwag rysunku
        var plik = Path.Combine(AppContext.BaseDirectory, "Testy", "skosy_rozjazdow.zob.json");
        foreach (var s in new[] { 0.5, 0.75, 1.5, 2.0 })
        {
            var p = ObrDocument.Deserialize(File.ReadAllText(plik));
            var o = p.Obrazy[0];
            int uw0 = ObrGraf.Uwagi(o).Count, nW = o.Wezly.Count;
            var symW = o.Elementy.Select(e => e.Opisy.Select(d => $"{d.D[0]},{d.D[1]}")).SelectMany(x => x).ToList();
            var r = ObrSkala.Skaluj(o, s, p.Siatka);
            Ok(ObrGraf.Uwagi(o).Count <= uw0 && r.Czysty && o.Wezly.Count == nW && o.Wezly.All(x => x.P[0] % p.Siatka == 0 && x.P[1] % p.Siatka == 0)
               && symW.SequenceEqual(o.Elementy.Select(e => e.Opisy.Select(d => $"{d.D[0]},{d.D[1]}")).SelectMany(x => x)),
                $"skosy rozjazdów ×{s}: uwag {ObrGraf.Uwagi(o).Count} (przed {uw0}), na siatce, opisy bez zmian ({r.Opis()})");
        }

        // 1a) obszar na dwóch obrazach: tor 1 wychodzi z obrazu A na prawej krawędzi i wchodzi na obraz B na lewej, na tej samej wysokości;
        //     na A gęsto (ukos 8 j. przy krawędzi), na B rzadko – jedna funkcja osi daje na obu tę samą wysokość toru
        ObrObraz Obr(int szer, params (int X, int Y)[] pkt)
        {
            var o = new ObrObraz { Styl = ObrStyl.Nowego, Szer = szer, Wys = 1080 };
            foreach (var (x, y) in pkt) o.Wezly.Add(new ObrWezel { P = new[] { x, y } });
            for (int i = 0; i + 1 < o.Wezly.Count; i++) o.Odcinki.Add(new ObrOdcinek { A = o.Wezly[i].Id, B = o.Wezly[i + 1].Id });
            return o;
        }
        var A = Obr(1920, (0, 400), (1896, 400), (1904, 408), (1912, 408), (1920, 408));
        var B = Obr(1600, (0, 408), (800, 408), (1000, 608), (1600, 608));
        var rAB = ObrSkala.Skaluj(new[] { A, B }, 0.5, 8);
        Ok(rAB.Czysty && A.Wezly[^1].P[0] == A.Szer && B.Wezly[0].P[0] == 0 && A.Wezly[^1].P[1] == B.Wezly[0].P[1]
           && ObrGraf.Uwagi(A).Count == 0 && ObrGraf.Uwagi(B).Count == 0,
            $"dwa obrazy obszaru ×0,5: tor na krawędzi A ({A.Wezly[^1].P[0]}, {A.Wezly[^1].P[1]}) i B (0, {B.Wezly[0].P[1]}) – ta sama wysokość, ukosy co 45° ({rAB.Opis()})");

        // 1b) sama szerokość / sama wysokość: druga oś bez zmian, ukosy co 45° jak były (rozciągają się proste odcinki)
        foreach (var (sx, sy) in new[] { (1.5, 1.0), (0.75, 1.0), (1.0, 1.5), (1.0, 0.75) })
        {
            var p = ObrDocument.Deserialize(File.ReadAllText(plik));
            var o = p.Obrazy[0];
            int uw0 = ObrGraf.Uwagi(o).Count, szerA = o.Szer, wysA = o.Wys;
            var ys0 = o.Wezly.Select(x => x.P[1]).ToList(); var xs0 = o.Wezly.Select(x => x.P[0]).ToList();
            var r = ObrSkala.Skaluj(new[] { o }, sx, sy, p.Siatka);
            bool druga = sy == 1 ? o.Wys == wysA && o.Wezly.Select(x => x.P[1]).SequenceEqual(ys0) : o.Szer == szerA && o.Wezly.Select(x => x.P[0]).SequenceEqual(xs0);
            Ok(r.Czysty && druga && ObrGraf.Uwagi(o).Count <= uw0 && (sy == 1 ? Math.Sign(o.Szer - szerA) == Math.Sign(sx - 1) : Math.Sign(o.Wys - wysA) == Math.Sign(sy - 1)),
                $"skosy rozjazdów szer. ×{sx}, wys. ×{sy}: {o.Szer} × {o.Wys} j., druga oś bez zmian, uwag {ObrGraf.Uwagi(o).Count} (przed {uw0}) ({r.Opis()})");
        }

        // 2) w oknie: mijanka_testowa + kopia obrazu (obszar na dwóch obrazach), skala 50 % wszystkich
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_skala"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka_testowa.ut.json"); var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), ut);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob) && w.SaveDoc(false), "mijanka_testowa do skalowania");
        w.Side.SelectedItem = w.TabObraz; await Settle(w);
        Click(Btn(w.ImgPanel, "Kopiuj obraz")); await Settle(w);
        Ok(w.Doc.P.Obrazy.Count == 2, "kopia obrazu – obszar na dwóch obrazach");
        string Js() => ObrDocument.Serialize(w.Doc.P);
        var j0 = Js();
        var o1 = w.Doc.P.Obrazy[0]; int szer0 = o1.Szer, wys0 = o1.Wys;
        var naKrawedzi = o1.Wezly.Where(x => x.P[0] == szer0).Select(x => x.Id).ToList();
        int uw = w.Doc.P.Obrazy.Sum(o => ObrGraf.Uwagi(o).Count);

        // przez kontrolki zakładki Obraz: 50 %, wszystkie obrazy (domyślnie zaznaczone przy kilku)
        var box = All<TextBox>(w.ImgPanel).First(t => t.Text == "100");
        var wsz = All<CheckBox>(w.ImgPanel).First(c => (c.Content as string)?.StartsWith("wszystkie obrazy") == true);
        Ok(wsz.IsChecked == true, "„wszystkie obrazy” zaznaczone przy dwóch obrazach");
        box.Text = "50"; Click(Btn(w.ImgPanel, "Przeskaluj")); await Settle(w);
        var oa = w.Doc.P.Obrazy[0]; var ob = w.Doc.P.Obrazy[1];
        Ok(oa.Szer == ObrSkala.Wart(szer0, 0.5, 8) && ob.Szer == oa.Szer && oa.Wys == ObrSkala.Wart(wys0, 0.5, 8),
            $"Przeskaluj 50 % – oba obrazy {oa.Szer} × {oa.Wys} j. (było {szer0} × {wys0}) ({w.LastMessage})");
        Ok(naKrawedzi.All(id => ObrGraf.Wezel(oa, id).P[0] == oa.Szer), $"końce torów na prawej krawędzi ({naKrawedzi.Count}) – nadal na krawędzi");
        Ok(w.Doc.P.Obrazy.Sum(o => ObrGraf.Uwagi(o).Count) <= uw, "bez nowych uwag rysunku (co 45°)");
        var ex = DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test").Json;
        var pages = ex["pages"]?.AsArray();
        Ok(pages != null && pages.Count == 2 && (int)pages[0]["x1"] == oa.Szer && (int)pages[1]["x0"] == oa.Szer && (int)pages[1]["x1"] == 2 * oa.Szer,
            "eksport: dwie strony obok siebie w nowej szerokości");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }

        // Ctrl+Z – rysunek jak przed; Ctrl+Y – znów 50 %
        var j50 = Js();
        w.DoUndo(); await Settle(w);
        Ok(Js() == j0, $"Ctrl+Z – rysunek identyczny jak przed skalą ({w.LastMessage})");
        w.DoRedo(); await Settle(w);
        Ok(Js() == j50, "Ctrl+Y – znów 50 %");

        // sam bieżący obraz 150 % – drugi bez zmian; skala poza zakresem – odmowa
        int ib = w.Doc.P.Obrazy.FindIndex(o => o.Id == w.Current), inny = 1 - ib;
        var drugi = ObrDocument.Serialize(new ObrProject { Obrazy = { w.Doc.P.Obrazy[inny] } });
        Ok(w.Przeskaluj(1.5, false) != null && w.Doc.P.Obrazy[ib].Szer == ObrSkala.Wart(oa.Szer, 1.5, 8)
           && ObrDocument.Serialize(new ObrProject { Obrazy = { w.Doc.P.Obrazy[inny] } }) == drugi, $"150 % tylko bieżącego obrazu – drugi bez zmian ({w.LastMessage})");
        var j150 = Js();
        Ok(w.Przeskaluj(5, true) == null && w.Przeskaluj(1, true) == null && Js() == j150, $"skala 500 % i 100 % – odmowa, bez zmian ({w.LastMessage})");
        w.DoUndo(); w.DoUndo(); await Settle(w);
        Ok(Js() == j0, "dwa razy Ctrl+Z – jak przed skalowaniem");
    }
}
