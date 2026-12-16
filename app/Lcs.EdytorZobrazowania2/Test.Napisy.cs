// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Napis dowolnej wysokości, ikona nastawni w dowolnej wielkości, przesuwanie napisów i przejazdów bez toru (prośba właściciela 2026-12-09):
/// wstawienie z palety (Y), wysokość we Właściwościach i Ctrl + +, przeciągnięcie myszą, przejazd z obrazu z gry (tylko punkt) przeciągnięty,
/// eksport do symulatora (napis z „size”, nastawnia z kotwicą „nastawnia”).
/// </summary>
public static partial class Test
{
    static async Task RunNapisy(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_napisy"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka_testowa.ut.json"); var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), ut);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob), "mijanka_testowa do napisów");
        w.View.Fit(); await Settle(w);
        var o = w.Obraz; int g = w.Doc.P.Siatka;
        int y0 = ZobTory.Grid(o.Wys - 160, g), x0 = 240;

        // 1) ikona nastawni z palety (klawisz Y), skrót wpisany na płótnie
        Key(w, System.Windows.Input.Key.Y); await Settle(w);
        Ok(w.View.Tool == ObrTool.Symbol && w.View.SymbolTyp == ObrSymbole.IkonaNastawni, "klawisz Y – narzędzie Symbol: ikona nastawni");
        w.View.SimClick(w.View.ToScreen(x0, y0)); await Settle(w);
        Wpisz(w, "MT"); await Settle(w);
        var nas = w.Obraz.Elementy.FirstOrDefault(e => e.Typ == ObrSymbole.Napis && e.Styl == ZobNapis.Nastawnia);
        Ok(nas != null && nas.Opisy[0].Tekst == "MT" && nas.P[0] == x0 && nas.P[1] == y0, $"ikona nastawni „MT” w ({nas?.P[0]}, {nas?.P[1]})");

        // 2) wielkość: Właściwości – pole wysokości 20 (skala ikony 2), potem Ctrl + + (o 10 %)
        w.View.Tool = ObrTool.Wskaz; w.View.Select(null, null, new[] { nas.Id }); w.Side.SelectedItem = w.TabWlasciwosci; await Settle(w);
        var hb = All<TextBox>(w.PropPanel).FirstOrDefault(t => t.Text == "10");
        Ok(hb != null, "Właściwości ikony nastawni – pole wielkości (10)");
        if (hb != null) { Type(hb, "20"); await Settle(w); }
        nas = w.Obraz.Elementy.First(e => e.Id == nas.Id);
        Ok(nas.Wys == 20, $"wielkość ikony nastawni 20 j. ({w.LastMessage})");
        w.SkalujRozmiar(nas.Id, 1.1); await Settle(w);
        nas = w.Obraz.Elementy.First(e => e.Id == nas.Id);
        Ok(nas.Wys == 22, $"Ctrl + + – wielkość 22 j. ({w.LastMessage})");

        // 3) napis dowolny wysokości 24 j. z palety (X), przeciągnięty myszą (cały napis, nie jego opis)
        Key(w, System.Windows.Input.Key.X); await Settle(w);
        int nx = x0 + 320;
        w.View.SimClick(w.View.ToScreen(nx, y0)); await Settle(w);
        Wpisz(w, "Dowolny tekst"); await Settle(w);
        var nap = w.Obraz.Elementy.FirstOrDefault(e => e.Typ == ObrSymbole.Napis && e.Opisy[0].Tekst == "Dowolny tekst");
        Ok(nap != null, "napis dowolny wstawiony");
        w.View.Tool = ObrTool.Wskaz;
        w.UstawWysNapisu(nap.Id, 24); await Settle(w);
        w.View.SimDrag(w.View.ToScreen(nx + 20, y0), w.View.ToScreen(nx + 20 + 5 * g, y0 - 3 * g)); await Settle(w);
        nap = w.Obraz.Elementy.First(e => e.Id == nap.Id);
        Ok(nap.Wys == 24 && nap.P[0] == nx + 5 * g && nap.P[1] == y0 - 3 * g && nap.Opisy[0].D.All(v => v == 0),
            $"napis 24 j. przeciągnięty o (5, −3) kratki: ({nap.P[0]}, {nap.P[1]}), opis bez przesunięcia");

        // 4) ikona nastawni przeciągnięta za ikonę (nad punktem napisu)
        w.View.SimDrag(w.View.ToScreen(x0, y0 - 14 * 2.2), w.View.ToScreen(x0 + 4 * g, y0 - 14 * 2.2 + 2 * g)); await Settle(w);
        nas = w.Obraz.Elementy.First(e => e.Id == nas.Id);
        Ok(nas.P[0] == x0 + 4 * g && nas.P[1] == y0 + 2 * g, $"ikona nastawni przeciągnięta za ikonę: ({nas.P[0]}, {nas.P[1]})");

        // 5) przejazd z obrazu z gry – tylko punkt, bez toru: przeciąga się swobodnie
        int px = x0 + 760, py = y0 - 40;
        w.Ch("Test: przejazd bez toru", q => q.Elementy.Add(new ObrElement { Typ = ObrSymbole.Przejazd, P = new[] { px, py }, Rozm = new[] { 0, 64 }, Opisy = { new ObrOpis { Rola = ObrSymbole.Numer, Tekst = "70.225", D = new[] { 0, -16 } } } }));
        await Settle(w);
        var prz = w.Obraz.Elementy.First(e => e.Typ == ObrSymbole.Przejazd && e.Na == null);
        w.View.SimDrag(w.View.ToScreen(px, py), w.View.ToScreen(px - 6 * g, py + 2 * g)); await Settle(w);
        prz = w.Obraz.Elementy.First(e => e.Id == prz.Id);
        Ok(prz.P[0] == px - 6 * g && prz.P[1] == py + 2 * g, $"przejazd bez toru przeciągnięty: ({px}, {py}) → ({prz.P[0]}, {prz.P[1]})");
        w.DoUndo(); await Settle(w);
        prz = w.Obraz.Elementy.First(e => e.Id == prz.Id);
        Ok(prz.P[0] == px && prz.P[1] == py, "Ctrl+Z – przejazd wraca");
        w.DoRedo(); await Settle(w);

        // 6) eksport do symulatora: napis z wysokością, nastawnia z kotwicą i skalą
        var j = DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test").Json;
        var labels = new List<System.Text.Json.Nodes.JsonNode>();
        void Zbierz(System.Text.Json.Nodes.JsonNode n)
        {
            if (n is System.Text.Json.Nodes.JsonObject ob) foreach (var (k, v) in ob) { if (k == "labels" && v is System.Text.Json.Nodes.JsonArray a) labels.AddRange(a); else Zbierz(v); }
            else if (n is System.Text.Json.Nodes.JsonArray ar) foreach (var v in ar) Zbierz(v);
        }
        Zbierz(j);
        var ln = labels.FirstOrDefault(l => (string)l["text"] == "MT");
        var ld = labels.FirstOrDefault(l => (string)l["text"] == "Dowolny tekst");
        Ok(ln != null && (string)ln["anchor"] == "nastawnia" && (double)ln["size"] == 22, $"eksport: nastawnia „MT” kotwica {ln?["anchor"]}, wielkość {ln?["size"]}");
        Ok(ld != null && (double)ld["size"] == 24, $"eksport: napis dowolny wysokość {ld?["size"]}");

        w.View.Fit(); await Settle(w);
        if (shot != null) Save(w, shot);
    }
}
