// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Podział obrazu na zakładki pulpitu (jak w EbiScreen, decyzja właściciela 2026-12-07): równe części (linie omijają głowice),
/// linia cięcia myszą (klik, przeciągnięcie, PPM), „Podziel wg linii cięcia”, tor przecięty linią na obu wycinkach, ramka x0, x1,
/// Ctrl+Z, eksport – strona pulpitu na każdy wycinek, zwrotnice i semafory bez zmian.
/// </summary>
public static partial class Test
{
    static async Task RunWycinki(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_wycinki"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka_testowa.ut.json"); var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), ut);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob) && w.SaveDoc(false), "mijanka_testowa do podziału na zakładki");
        w.View.Fit(); await Settle(w);
        JsonObject Eksport() => DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test").Json;
        var j0 = Eksport();
        int nSw = j0["switches"].AsObject().Count, nSig = j0["signals"].AsObject().Count;
        Ok(j0["pages"].AsArray().Count == w.Doc.P.Obrazy.Count, $"bez podziału – jedna strona pulpitu na obraz ({j0["pages"].AsArray().Count})");
        int g = w.Doc.P.Siatka; var o = w.Obraz;

        // równe części: linie omijają rozjazdy i symbole
        w.CzesciBox.Text = "2"; w.RowneCzesci(); await Settle(w);
        Ok(w.View.Tool == ObrTool.Ciecie && w.View.Ciecia.Count == 1, $"Równe części 2 – jedna linia cięcia, narzędzie Linia cięcia ({w.LastMessage})");
        int c = w.View.Ciecia[0];
        bool blisko = o.Wezly.Any(n => ObrGraf.Przy(o, n.Id).Count >= 3 && Math.Abs(n.P[0] - c) < 2 * g)
            || o.Elementy.Any(e => ObrWycinki.PolozenieX(o, e) is int x && Math.Abs(x - c) < 2 * g);
        var (z0, z1) = ObrWycinki.Zakres(o);
        Ok(!blisko && c > z0 && c < z1, $"linia cięcia {c} j. w rysunku ({z0}–{z1}), z dala od rozjazdów i symboli");

        // linia cięcia myszą: przeciągnięcie, PPM – usunięcie, klik – nowa
        int c2 = ZobTory.Grid(c + 4 * g, g);
        var yS = w.View.ToScreen(0, o.Wys / 2.0).Y;
        w.View.SimDrag(new Point(w.View.ToScreen(c, 0).X, yS), new Point(w.View.ToScreen(c2, 0).X, yS));
        Ok(w.View.Ciecia.SequenceEqual(new[] { c2 }), $"przeciągnięcie linii cięcia – {c} → {string.Join(",", w.View.Ciecia)}");
        w.View.SimClick(new Point(w.View.ToScreen(c2, 0).X, yS), MouseButton.Right);
        Ok(w.View.Ciecia.Count == 0, "PPM na linii cięcia – usunięta");
        w.View.SimClick(new Point(w.View.ToScreen(c, 0).X, yS));
        Ok(w.View.Ciecia.SequenceEqual(new[] { c }), $"klik – nowa linia cięcia ({string.Join(",", w.View.Ciecia)})");

        // podział: dwa wycinki zachodzące na siebie o tory przecięte linią
        var przec = ObrWycinki.Przeciete(o, c);
        w.PodzielWgCiec(); await Settle(w);
        o = w.Obraz;
        Ok(o.Wycinki?.Count == 2 && w.View.Ciecia.Count == 0 && w.View.Tool == ObrTool.Wskaz, $"Podziel wg linii cięcia – 2 wycinki ({w.LastMessage})");
        var wy = o.Wycinki.OrderBy(x => x.X0).ToList();
        Ok(wy[0].X0 == 0 && wy[1].X1 == o.Szer && wy[0].X1 >= c && wy[1].X0 <= c, $"wycinki pokrywają cały obraz: {wy[0].X0}–{wy[0].X1}, {wy[1].X0}–{wy[1].X1}");
        bool calyNaObu = przec.All(e =>
        {
            var (a, b) = ObrGraf.Konce(o, e); int lo = Math.Min(a[0], b[0]), hi = Math.Max(a[0], b[0]);
            return hi <= wy[0].X1 && lo >= wy[1].X0;
        });
        Ok(przec.Count > 0 && calyNaObu, $"tory przecięte linią ({przec.Count}) w całości na obu wycinkach");

        var j1 = Eksport();
        var pages = j1["pages"].AsArray().Select(p => p.AsObject()).ToList();
        var obId = o.Id;
        var naszeStrony = pages.Where(p => ((string)p["id"]).StartsWith(obId + ".")).ToList();
        Ok(naszeStrony.Count == 2 && (int)naszeStrony[0]["x1"] > (int)naszeStrony[1]["x0"],
            $"eksport – dwie strony pulpitu obrazu, zachodzące na siebie ({string.Join("; ", naszeStrony.Select(p => $"{p["id"]} {p["x0"]}–{p["x1"]}"))})");
        Ok(j1["switches"].AsObject().Count == nSw && j1["signals"].AsObject().Count == nSig,
            $"zwrotnice ({nSw}) i semafory ({nSig}) – te same obiekty, bez powielania");

        // nazwa i ramka wycinka
        Ok(Btn(w.ImgPanel, "Podziel wg linii cięcia") != null && Btn(w.ImgPanel, "Usuń podział")?.IsEnabled == true, "zakładka Obraz – przyciski podziału");
        var id1 = wy[0].Id; int x0a = wy[0].X0, x1a = wy[0].X1 + 4 * g;
        Type(All<System.Windows.Controls.TextBox>(w.ImgPanel).First(t => t.ToolTip as string == "Nazwa zakładki na pulpicie"), "Głowica A"); await Settle(w);
        Type(All<System.Windows.Controls.TextBox>(w.ImgPanel).First(t => t.ToolTip as string == "Ramka wycinka: x0, x1 [j.]"), $"{x0a}, {x1a}"); await Settle(w);
        var j2 = Eksport();
        var s1 = j2["pages"].AsArray().First(p => (string)p["id"] == $"{obId}.{id1}");
        Ok((string)s1["name"] == "Głowica A" && (int)s1["x1"] - (int)s1["x0"] == x1a - x0a, $"nazwa i ramka wycinka w eksporcie ({s1["name"]} {s1["x0"]}–{s1["x1"]}, oczekiwane {x0a}–{x1a})");

        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }

        // Ctrl+Z do stanu bez podziału, Usuń podział
        w.Doc.Undo(); w.Doc.Undo(); w.Doc.Undo(); await Settle(w);
        Ok(w.Obraz.Wycinki == null && Eksport()["pages"].AsArray().Count == j0["pages"].AsArray().Count, "Ctrl+Z – obraz znów jedną zakładką");
        w.Doc.Redo(); await Settle(w);
        Ok(w.Obraz.Wycinki?.Count == 2, "Ctrl+Y – podział wraca");
        Click(Btn(w.ImgPanel, "Usuń podział")); await Settle(w);
        Ok(w.Obraz.Wycinki == null, "Usuń podział");

        // równe części 3 i wycinki po zapisie / odczycie
        w.CzesciBox.Text = "3"; w.RowneCzesci(); w.PodzielWgCiec();
        int n3 = w.Obraz.Wycinki?.Count ?? 0; bool zap = w.SaveDoc(false), odcz = w.OpenPath(w.Doc.Path);
        Ok(n3 == 3 && zap && odcz && w.Obraz.Wycinki?.Count == 3, $"trzy części – zapis i odczyt pliku zachowuje wycinki ({n3}, {zap}, {odcz}, {w.Obraz.Wycinki?.Count}; {w.LastMessage})");
        Ok(ObrWycinki.Uwagi(w.Obraz).Count == 0, "trzy części – bez uwag (bez luk)");
    }
}
