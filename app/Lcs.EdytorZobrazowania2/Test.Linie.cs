// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows.Input;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Linie i chlebki (prośba właściciela 2026-12-11, wzory: ramki okręgów „GDYNIA PORT OKRĘG P2”, „300k” przy semaforze 300):
/// linia narysowana klikami (L), dwuklik kończy, odmiana ciągła, przeciągnięcie, Ctrl+Z; chlebek na torze (H) z opisem, spacja – pod torem;
/// F8 bez uwag; eksport do symulatora („lines”, „domes”) i model pulpitu w podglądzie.
/// </summary>
public static partial class Test
{
    static async Task RunLinie(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_linie"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka_testowa.ut.json"); var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), ut);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob), "mijanka_testowa do linii i chlebków");
        w.View.Fit(); await Settle(w);
        var o = w.Obraz; int g = w.Doc.P.Siatka;
        int y0 = ZobTory.Grid(o.Wys - 200, g), x0 = 200;

        // 1) linia: L, cztery kliki (ramka „[”), dwuklik w ostatnim punkcie kończy
        Key(w, System.Windows.Input.Key.L); await Settle(w);
        Ok(w.View.Tool == ObrTool.Symbol && w.View.SymbolTyp == ObrSymbole.Linia, "klawisz L – narzędzie Symbol: linia");
        var pkt = new[] { new[] { x0 + 160, y0 }, new[] { x0, y0 }, new[] { x0, y0 + 120 }, new[] { x0 + 160, y0 + 120 } };
        foreach (var q in pkt.Take(3)) w.View.SimClick(w.View.ToScreen(q[0], q[1]));
        w.View.SimClick(w.View.ToScreen(pkt[3][0], pkt[3][1]));
        w.View.SimClick(w.View.ToScreen(pkt[3][0], pkt[3][1]), clicks: 2); await Settle(w);
        var ln = w.Obraz.Elementy.FirstOrDefault(e => e.Typ == ObrSymbole.Linia);
        var lp = ln == null ? new() : ObrSymbole.PunktyLinii(ln);
        Ok(ln != null && lp.Count == 4 && lp.Zip(pkt).All(z => z.First[0] == z.Second[0] && z.First[1] == z.Second[1]) && ln.Styl == null,
            $"linia z 4 punktów, przerywana ({string.Join(" ", lp.Select(q => $"{q[0]},{q[1]}"))})");

        // 2) Esc przerywa rysowanie następnej linii (jeden punkt – bez elementu)
        w.View.SimClick(w.View.ToScreen(x0 + 400, y0)); Key(w, System.Windows.Input.Key.Escape); await Settle(w);
        Ok(w.Obraz.Elementy.Count(e => e.Typ == ObrSymbole.Linia) == 1 && w.View.Draft.Count == 0, "Esc – rysowanie przerwane, bez nowej linii");

        // 3) odmiana ciągła, przeciągnięcie za odcinek linii, Ctrl+Z
        w.SetTool(ObrTool.Wskaz);
        w.UstawStylEl(ln.Id, ObrSymbole.LiniaCiagla); await Settle(w);
        w.View.SimDrag(w.View.ToScreen(x0, y0 + 60), w.View.ToScreen(x0 + 3 * g, y0 + 60 + 2 * g)); await Settle(w);
        ln = w.Obraz.Elementy.First(e => e.Id == ln.Id); lp = ObrSymbole.PunktyLinii(ln);
        Ok(ln.Styl == ObrSymbole.LiniaCiagla && lp[1][0] == x0 + 3 * g && lp[1][1] == y0 + 2 * g && lp[3][0] == x0 + 160 + 3 * g, $"linia ciągła przeciągnięta o (3, 2) kratki ({lp[1][0]}, {lp[1][1]})");
        w.DoUndo(); await Settle(w);
        lp = ObrSymbole.PunktyLinii(w.Obraz.Elementy.First(e => e.Id == ln.Id));
        Ok(lp[1][0] == x0 && lp[1][1] == y0, "Ctrl+Z – linia wraca");

        // 4) chlebek na torze (H) z opisem „300k”, potem spacja – półkole pod torem (opis nad torem)
        var tor = w.Obraz.Odcinki.Select(e => (e, k: ObrGraf.Konce(w.Obraz, e))).First(z => z.k.Item1[1] == z.k.Item2[1] && Math.Abs(z.k.Item2[0] - z.k.Item1[0]) >= 6 * g);
        int cx = ZobTory.Grid((tor.k.Item1[0] + tor.k.Item2[0]) / 2.0, g), cy = tor.k.Item1[1];
        Key(w, System.Windows.Input.Key.H); await Settle(w);
        w.View.SimClick(w.View.ToScreen(cx, cy + 3)); await Settle(w);
        Wpisz(w, "300k"); await Settle(w);
        var ch = w.Obraz.Elementy.FirstOrDefault(e => e.Typ == ObrSymbole.Chlebek);
        Ok(ch != null && ch.P[0] == cx && ch.P[1] == cy && ch.Kier == 1 && ch.Opisy[0].Tekst == "300k" && ch.Opisy[0].D[1] == 12, $"chlebek „300k” na torze w ({ch?.P[0]}, {ch?.P[1]})");
        Key(w, System.Windows.Input.Key.Space); await Settle(w);
        ch = w.Obraz.Elementy.First(e => e.Id == ch.Id);
        Ok(ch.Kier == -1 && ch.Opisy[0].D[1] == -12, $"spacja – półkole pod torem, opis nad torem ({ch.Opisy[0].D[1]})");
        Key(w, System.Windows.Input.Key.Space); await Settle(w);
        w.SetTool(ObrTool.Wskaz);

        // 5) F8 – linia i chlebek bez przypięcia i bez uwag
        w.Przypnij(); await Settle(w);
        var stan = w.Obraz.Przypiecia.Where(p => p.El == ln.Id || p.El == ch.Id).ToList();
        Ok(stan.Count == 2 && stan.All(p => p.Stan == ObrPrzypiecie.Brak), $"F8: linia i chlebek „bez przypięcia” ({string.Join(", ", stan.Select(p => p.Stan))})");

        // 6) eksport do symulatora i model pulpitu
        var j = DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test").Json;
        System.Text.Json.Nodes.JsonArray lines = null, domes = null;
        void Zbierz(System.Text.Json.Nodes.JsonNode n)
        {
            if (n is System.Text.Json.Nodes.JsonObject ob) foreach (var (k, v) in ob) { if (k == "lines") lines = v as System.Text.Json.Nodes.JsonArray; else if (k == "domes") domes = v as System.Text.Json.Nodes.JsonArray; else Zbierz(v); }
            else if (n is System.Text.Json.Nodes.JsonArray ar) foreach (var v in ar) Zbierz(v);
        }
        Zbierz(j);
        Ok(lines?.Count == 1 && lines[0]["pts"]?.AsArray().Count == 4 && lines[0]["dashed"] == null, $"eksport: lines – 1 linia ciągła z 4 punktów ({lines?.ToJsonString()})");
        Ok(domes?.Count == 1 && (string)domes[0]["text"] == "300k" && domes[0]["dir"]?.GetValue<int>() == 1, $"eksport: domes – chlebek „300k” ({domes?.ToJsonString()})");
        w.UstawStylEl(ln.Id, null); await Settle(w);
        var pw = w.Podglad();
        Ok(pw?.Station.View.Lines.Count == 1 && pw.Station.View.Lines[0].Dashed && pw.Station.View.Domes.Count == 1 && pw.Station.View.Domes[0].Text == "300k",
            $"podgląd pulpitu: linia przerywana i chlebek w modelu pulpitu ({pw?.Station.View.Lines.Count}, {pw?.Station.View.Domes.Count})");
        if (shot != null && pw != null) { OffScreen(pw); pw.Show(); await Settle(pw); Save(pw, Path.ChangeExtension(shot, null) + "_podglad.png"); }
        pw?.Close();

        if (shot != null) { w.View.ClearSelection(); w.View.Fit(); await Settle(w); Save(w, shot); }
    }
}
