// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;
using System.Windows.Input;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zaznaczanie toru, „Podziel tor tutaj”, „Połącz” (uwaga właściciela 2026-11-30): podział widać (kreska), klik – cały tor, drugi klik – kawałek,
/// PPM zaznacza jak LPM; podział i połączenie bez wpływu na eksport do symulatora; obiekt gry przechodzi na nową część, połączenie
/// różnych obiektów gry – odmowa.
/// </summary>
public static partial class Test
{
    static async Task RunPodzial(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_podzial"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka_testowa.ut.json"); var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), ut);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob) && w.SaveDoc(false), "mijanka_testowa (wersja 2) do podziału toru");
        w.View.Fit(); await Settle(w);
        string Eksport() => DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test").Json.ToJsonString();
        var j0 = Eksport();

        // najdłuższy odcinek poziomy z przypięciem do toru UT
        var o = w.Obraz;
        var e = o.Odcinki.Where(x => ObrGraf.Poziomy(o, x) && o.Przypiecia.Any(p => p.El == x.Id && p.Tor != null))
            .OrderByDescending(x => Math.Abs(ObrGraf.Konce(o, x).A[0] - ObrGraf.Konce(o, x).B[0])).First();
        var (a, b) = ObrGraf.Konce(o, e);
        int g = w.Doc.P.Siatka, y = a[1];
        int x1 = ZobTory.Grid(a[0] + (b[0] - a[0]) / 3.0, g), x2 = ZobTory.Grid(a[0] + 2 * (b[0] - a[0]) / 3.0, g);
        int nOdc = o.Odcinki.Count;
        w.PodzielTor(e.Id, new[] { x1, y });
        o = w.Obraz;
        var w1 = o.Wezly.FirstOrDefault(n => n.P[0] == x1 && n.P[1] == y);
        Ok(w1 != null && o.Odcinki.Count == nOdc + 1 && ObrGraf.PodzialNaProstej(o, w1.Id) && w.View.SelW.SetEquals(new[] { w1.Id }),
            $"Podziel tor tutaj – węzeł podziału na prostej, zaznaczony ({w.LastMessage})");
        Ok(Eksport() == j0, "eksport do symulatora po podziale – identyczny jak przed (podział tylko w edytorze)");
        w.PodzielTor(ObrGraf.Przy(o, w1.Id).First(x => ObrGraf.Drugi(x, w1.Id) != e.A).Id, new[] { x2, y });
        o = w.Obraz;
        var w2 = o.Wezly.FirstOrDefault(n => n.P[0] == x2 && n.P[1] == y);
        Ok(w2 != null && Eksport() == j0, "drugi podział – eksport nadal identyczny");

        // zaznaczanie: klik – cały tor, drugi klik – sam kawałek, trzeci – znów cały; PPM – jak LPM
        var srodek = ObrGraf.Przy(o, w1.Id).First(x => ObrGraf.Drugi(x, w1.Id) == w2.Id);
        var caly = ObrGraf.Tor(o, srodek).E;
        var pk = w.View.ToScreen((x1 + x2) / 2.0, y);
        w.View.ClearSelection();
        w.View.SimClick(pk);
        Ok(w.View.SelE.SetEquals(caly) && caly.Count >= 3, $"klik w tor – cały tor przez podziały ({w.View.SelE.Count} odcinków)");
        w.View.SimClick(pk);
        Ok(w.View.SelE.SetEquals(new[] { srodek.Id }), "drugi klik w zaznaczony tor – sam kawałek między podziałami");
        w.View.SimClick(pk);
        Ok(w.View.SelE.SetEquals(caly), "klik w zaznaczony kawałek – znów cały tor");
        w.View.SimClick(pk, MouseButton.Left, ModifierKeys.Alt);
        Ok(w.View.SelE.SetEquals(new[] { srodek.Id }), "Alt + klik – sam kawałek");
        w.View.ClearSelection();
        var menu = w.Menu(new[] { (x1 + x2) / 2, y }, null, srodek.Id);
        Ok(w.View.SelE.SetEquals(caly), "PPM w tor – zaznaczony cały tor jak przy LPM (Usuń / styl na cały tor)");
        Ok(menu.Items.OfType<System.Windows.Controls.MenuItem>().Any(m => (m.Header as string) == "Połącz podziały zaznaczonego toru"),
            "menu toru z podziałami – „Połącz podziały zaznaczonego toru”");
        var pd = w.View.ToScreen(x1 + 3 * g, y);
        w.View.SimDrag(pd, new Point(pd.X, pd.Y + 3 * g * w.View.Zoom));
        Ok(w.Obraz.Wezly.Any(n => n.P[0] == x1 && n.P[1] != y) || w.Obraz.Wezly.Any(n => n.P[1] == y + 3 * g), "przeciągnięcie zaznaczonego toru z podziałami – tor jedzie w całości");
        w.Doc.Undo(); w.View.PruneSelection(); await Settle(w);
        o = w.Obraz;
        Ok(o.Wezly.Any(n => n.Id == w1.Id && n.P[1] == y), "cofnięcie przeciągnięcia");

        // połączenie: w węźle i hurtem – eksport bez zmian
        w.PolaczTor(w2.Id);
        Ok(ObrGraf.Wezel(w.Obraz, w2.Id) == null && Eksport() == j0, $"Połącz tor tutaj – podział znika, eksport identyczny ({w.LastMessage})");
        w.PodzielTor(ObrGraf.Przy(w.Obraz, w1.Id)[1].Id, new[] { x2, y });
        o = w.Obraz;
        w.PolaczPodzialy(ObrGraf.Tor(o, ObrGraf.Przy(o, w1.Id)[0]).E);
        o = w.Obraz;
        Ok(o.Odcinki.Count == nOdc && !o.Wezly.Any(n => n.P[1] == y && (n.P[0] == x1 || n.P[0] == x2)) && Eksport() == j0,
            $"Połącz podziały toru – oba podziały znikają, eksport identyczny ({w.LastMessage})");

        // mapa gry: podział kopiuje obiekt gry na nową część; połączenie różnych obiektów – odmowa
        Ok(w.UtworzMapeGry("Testowo", "tt"), "mapa gry do testu podziału");
        e = o.Odcinki.First(x => x.Id == e.Id);
        w.MapaGry.Ustaw(o.Id, ObrMapaGry.Odcinki, e.Id, "t_podzial;iz1"); w.MapaGry.Zapisz();
        w.PodzielTor(e.Id, new[] { x1, y });
        o = w.Obraz;
        var wg = o.Wezly.First(n => n.P[0] == x1 && n.P[1] == y);
        var czesci = ObrGraf.Przy(o, wg.Id);
        Ok(czesci.Count == 2 && czesci.All(x => w.MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, x.Id) == "t_podzial;iz1"),
            "podział toru z obiektem gry – obie części mają ten sam obiekt gry (bez nowego obwodu na pulpicie)");
        var nowa = czesci.First(x => x.Id != e.Id);
        w.MapaGry.Ustaw(o.Id, ObrMapaGry.Odcinki, nowa.Id, "t_inny;iz2"); w.MapaGry.Zapisz();
        int nPrzed = o.Odcinki.Count;
        w.PolaczTor(wg.Id);
        Ok(w.Obraz.Odcinki.Count == nPrzed && w.LastMessage.Contains("różne obiekty gry"), $"połączenie kawałków z różnymi obiektami gry – odmowa ({w.LastMessage})");
        w.MapaGry.Ustaw(o.Id, ObrMapaGry.Odcinki, nowa.Id, null); w.MapaGry.Zapisz();
        w.PolaczTor(wg.Id);
        Ok(w.Obraz.Odcinki.Count == nPrzed - 1 && w.MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, e.Id) == "t_podzial;iz1", "ten sam / brak obiektu gry – połączone, obiekt gry zostaje");

        if (shot != null)
        {
            w.PodzielTor(e.Id, new[] { x1, y });
            var ws = w.Obraz.Wezly.First(n => n.P[0] == x1 && n.P[1] == y).Id;
            w.PodzielTor(ObrGraf.Przy(w.Obraz, ws).First(x => x.Id != e.Id).Id, new[] { x2, y });
            o = w.Obraz; w.View.Select(null, new[] { ObrGraf.Przy(o, ws).First(x => x.Id != e.Id).Id });
            w.View.ZoomAt(w.View.ToScreen((x1 + x2) / 2.0, y), 2.5 / w.View.Zoom); w.View.CenterOn((x1 + x2) / 2.0, y); await Settle(w);
            Save(w, shot);
        }
    }
}
