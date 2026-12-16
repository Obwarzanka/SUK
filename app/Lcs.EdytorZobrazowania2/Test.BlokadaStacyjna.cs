// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Blokada stacyjna w edytorze (Ie-104 § 8 pkt 20): na lcs_testowe (dwa posterunki) zakładka „Blokada stacyjna” – nakaz i zgoda klikami,
/// semafory, zwrotnica warunku, ramki postawione klikiem na obrazie, przeciągnięcie, grot, cofnij; eksport do symulatora (sekcja „blokadaStacyjna”
/// i „display.blokadaStacyjnaRamki”) i odczyt przez model symulatora. Plik symulatora: <c>%TEMP%/edytor_zob2_test_bs/lcs_bs.json</c>.
/// </summary>
public static partial class Test
{
    static async Task RunBlokadaStacyjna(MainWindow w, string shot)
    {
        string src = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null && src == null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "projekty_ut", "lcs_testowe", "lcs_testowe.zob.json"))) src = Path.Combine(d.FullName, "projekty_ut", "lcs_testowe");
        if (src == null) { Ok(true, "lcs_testowe – brak w repozytorium, pominięte"); return; }
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_bs"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        foreach (var f in new[] { "lcs_testowe.ut.json", "lcs_testowe.zob.json" }) File.Copy(Path.Combine(src, f), Path.Combine(dir, f));
        Ok(w.OpenPath(Path.Combine(dir, "lcs_testowe.zob.json")), "lcs_testowe otwarte");
        var u = w.Doc.Ut;
        await Settle(w); w.View.Fit();
        w.Side.SelectedItem = w.TabBs; await Settle(w);
        Ok(w.Side.Items.Contains(w.TabBs) && u.Posts.Count >= 2, $"zakładka Blokada stacyjna, posterunki UT: {string.Join(", ", u.Posts.Select(p => p.Kod))}");

        // --- nakaz: oznaczenie, semafor wykonawczej, zwrotnica warunku
        Click(w.BsBtns["nakaz"]); await Settle(w);
        var nk = w.Doc.P.BlokiStacyjne?.LastOrDefault();
        Ok(nk != null && nk.Rodzaj == ObrBlokStacyjny.Nakaz && nk.Dysp == u.Posts[0].Id && nk.Wyk == u.Posts[1].Id, "Nowy nakaz – dysponująca i wykonawcza z posterunków UT");
        Type((TextBox)w.BsPola["label"], "DnX1"); await Settle(w);
        Ok(w.Doc.P.BlokiStacyjne[0].Label == "DnX1", "oznaczenie DnX1");
        var syg = w.BsPola.Where(p => p.Key.StartsWith("syg:")).Select(p => (CheckBox)p.Value).FirstOrDefault();
        Ok(syg != null, $"semafory nastawni wykonawczej na liście ({w.BsPola.Count(p => p.Key.StartsWith("syg:"))})");
        if (syg == null) return;
        string sygNazwa = (string)syg.Content;
        syg.IsChecked = true; Click(syg); await Settle(w);
        Ok(w.Doc.P.BlokiStacyjne[0].Sygnaly.Count == 1, $"semafor {sygNazwa} w bloku");
        var zw = w.BsPola.Where(p => p.Key.StartsWith("zw:")).Select(p => (p.Key[3..], (ComboBox)p.Value)).FirstOrDefault();
        if (zw.Item2 != null) { zw.Item2.SelectedIndex = 1; await Settle(w); }
        Ok(zw.Item2 == null || w.Doc.P.BlokiStacyjne[0].Zwrotnice.Count == 1, zw.Item2 == null ? "brak zwrotnic dysponującej – warunek pominięty" : $"zwrotnica warunku {zw.Item1}+");
        Ok(ObrBlokadaStacyjna.Uwagi(u, w.Doc.P.BlokiStacyjne[0], w.Doc.P.BlokiStacyjne).Count == 0, "nakaz bez uwag");

        // --- zgoda: semafor dysponującej
        Click(w.BsBtns["zgoda"]); await Settle(w);
        var zg = w.Doc.P.BlokiStacyjne[^1];
        Ok(zg.Rodzaj == ObrBlokStacyjny.Zgoda && zg.Label == "Oz" && w.WybranyBs == zg.Id, "Nowa zgoda Oz – wybrana");
        var sygD = w.BsPola.Where(p => p.Key.StartsWith("syg:")).Select(p => (CheckBox)p.Value).FirstOrDefault();
        if (sygD != null) { sygD.IsChecked = true; Click(sygD); await Settle(w); }
        Ok(w.Doc.P.BlokiStacyjne[^1].Sygnaly.Count == 1, "semafor nastawni dysponującej w zgodzie");

        // --- ramki: Postaw ramkę + klik, druga ramka, przeciągnięcie, grot
        Click(w.BsBtns["postaw"]); w.View.SimClick(S(w, 64, 304)); await Settle(w);
        Ok(w.Obraz.RamkiBs?.Count == 1 && w.Obraz.RamkiBs[0].P[0] == 64 && w.Obraz.RamkiBs[0].P[1] == 304 && w.Obraz.RamkiBs[0].Kier == 1, "ramka Oz postawiona klikiem (64, 304), grot w prawo");
        ((ListBox)w.BsPola["lista"]).SelectedIndex = 0; await Settle(w);
        Ok(w.WybranyBs == nk.Id, "wybrany nakaz z listy");
        Click(w.BsBtns["postaw"]); w.View.SimClick(S(w, 112, 304)); await Settle(w);
        var r2 = w.Obraz.RamkiBs?.LastOrDefault();
        Ok(w.Obraz.RamkiBs?.Count == 2 && r2.Kier == -1 && r2.Wiersze[0][0] == nk.Id, "ramka DnX1 – grot w lewo (nakaz)");
        var srodek = w.View.ToScreen(r2.P[0] + 10, r2.P[1] + 6);
        w.View.SimDrag(srodek, new System.Windows.Point(srodek.X + 32 * w.View.Zoom, srodek.Y + 16 * w.View.Zoom)); await Settle(w);
        r2 = w.Obraz.RamkiBs[^1];
        Ok(r2.P[0] == 144 && r2.P[1] == 320, $"przeciągnięcie ramki o (32, 16) → ({r2.P[0]}, {r2.P[1]})");
        Ok(w.View.WybranaRamkaBs == r2.Id && w.BsBtns["grot"].IsEnabled, "ramka wybrana kliknięciem");
        Click(w.BsBtns["grot"]); await Settle(w);
        Ok(w.Obraz.RamkiBs[^1].Kier == 1, "Grot ↔ – grot w prawo");
        w.DoUndo(); await Settle(w);
        Ok(w.Obraz.RamkiBs[^1].Kier == -1, "Ctrl+Z – grot wrócił");

        // --- eksport do symulatora i odczyt modelem pulpitu
        var wyn = DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test");
        var bl = wyn.Json["blokadaStacyjna"]?["bloki"] as JsonObject;
        Ok(bl?.Count == 2, $"eksport: sekcja blokadaStacyjna, bloków {bl?.Count}");
        var kNk = bl?.FirstOrDefault(x => (string)x.Value["label"] == "DnX1");
        Ok(kNk?.Value is JsonObject jn && (string)jn["dysp"] == u.Posts[0].Kod && (string)jn["wyk"] == u.Posts[1].Kod && jn["sygnaly"].AsArray().Count == 1,
            $"eksport: {kNk?.Key} – {(string)kNk?.Value?["dysp"]} → {(string)kNk?.Value?["wyk"]}, semafor {(string)kNk?.Value?["sygnaly"]?[0]}");
        var ramki = wyn.Json["display"]?["blokadaStacyjnaRamki"] as JsonArray;
        Ok(ramki?.Count == 2, $"eksport: ramek na pulpicie {ramki?.Count}");
        var plik = Path.Combine(dir, "lcs_bs.json");
        File.WriteAllText(plik, wyn.Json.ToJsonString());
        var st = LcsWidzew.Model.Station.Load(plik);
        Ok(st.BlokiStacyjne.Count == 2 && st.View.RamkiBs.Count == 2 && LcsWidzew.Model.BlokadaStacyjnaJson.Uwagi(st).Count == 0,
            $"model pulpitu: bloki {st.BlokiStacyjne.Count}, ramki {st.View.RamkiBs.Count}, uwagi: {string.Join("; ", LcsWidzew.Model.BlokadaStacyjnaJson.Uwagi(st))}");

        // --- dwie nastawnie dysponujące (Ie-20 § 19 ust. 2): „Para zgód” – Dz-Oz w obie strony, przeciwne; nakaz między nimi – uwaga
        Click(w.BsBtns["para"]); await Settle(w);
        var pa = w.Doc.P.BlokiStacyjne[^2]; var pb = w.Doc.P.BlokiStacyjne[^1];
        Ok(pa.Rodzaj == ObrBlokStacyjny.Zgoda && pb.Rodzaj == ObrBlokStacyjny.Zgoda && pa.Dysp == pb.Wyk && pa.Wyk == pb.Dysp && pa.Przeciwne.Contains(pb.Id) && pb.Przeciwne.Contains(pa.Id) && w.WybranyBs == pa.Id,
            "Para zgód – dwie zgody w przeciwne strony, powiązane");
        Ok(ObrBlokadaStacyjna.DwieDysponujace(w.Doc.P.BlokiStacyjne, u.Posts[0].Id, u.Posts[1].Id), "nastawnie z parą zgód – dwie dysponujące");
        Ok(ObrBlokadaStacyjna.Uwagi(u, nk, w.Doc.P.BlokiStacyjne).Any(x => x.Contains("tylko zgody")), "nakaz między dwiema dysponującymi – uwaga");
        var cbp = w.BsPola.TryGetValue("przec:" + pb.Id, out var cpo) ? (CheckBox)cpo : null;
        Ok(cbp?.IsChecked == true, "formularz zgody – zgoda przeciwna zaznaczona");
        if (cbp != null) { cbp.IsChecked = false; Click(cbp); await Settle(w); }
        ObrBlokStacyjny Bl(string bid) => w.Doc.P.BlokiStacyjne.First(q => q.Id == bid);
        Ok(Bl(pa.Id).Przeciwne.Count == 0 && Bl(pb.Id).Przeciwne.Count == 0, "odznaczenie zgody przeciwnej – w obu blokach");
        w.DoUndo(); await Settle(w);
        Ok(Bl(pa.Id).Przeciwne.Contains(pb.Id) && Bl(pb.Id).Przeciwne.Contains(pa.Id), "Ctrl+Z – para znów powiązana");
        foreach (var bx in new[] { Bl(pa.Id), Bl(pb.Id) }) { w.Doc.Change("test", p => p.BlokiStacyjne.First(q => q.Id == bx.Id).Sygnaly.Add(u.Devices.First(d => d.Kind == UtDevice.Semafor && Posterunki.Of(u, d.Track)?.Id == bx.Dysp && d.Funkcja is not (UtDevice.FOdstepowy or UtDevice.FPowtarzacz)).Id)); }
        var wyn2 = DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test");
        var bl2 = wyn2.Json["blokadaStacyjna"]?["bloki"] as JsonObject;
        Ok(bl2?.Count(x => x.Value["przeciwne"]?.AsArray().Count == 1) == 2, $"eksport: para zgód z polem „przeciwne” ({string.Join(", ", bl2?.Where(x => x.Value["przeciwne"]?.AsArray().Count > 0).Select(x => x.Key) ?? new string[0])})");
        var plik2 = Path.Combine(dir, "lcs_bs_para.json");
        File.WriteAllText(plik2, wyn2.Json.ToJsonString());
        var st2 = LcsWidzew.Model.Station.Load(plik2);
        var zA = st2.BlokiStacyjne.Values.First(b => b.Zgoda && b.Przeciwne.Count > 0);
        Ok(LcsWidzew.Model.BlokadaStacyjnaJson.Przeciwne(st2, zA).Count() == 1 && LcsWidzew.Model.BlokadaStacyjnaJson.DwieDysponujace(st2, zA.Dysp, zA.Wyk)
           && LcsWidzew.Model.BlokadaStacyjnaJson.Uwagi(st2).Count(x => x.Contains("tylko zgody")) == 1,
            $"model pulpitu: para zgód, uwagi: {string.Join("; ", LcsWidzew.Model.BlokadaStacyjnaJson.Uwagi(st2))}");
        foreach (var x in new[] { pa.Id, pb.Id }) w.Doc.Change("test", p => p.BlokiStacyjne.RemoveAll(q => q.Id == x));
        await Settle(w);
        w.Doc.Save(); await Settle(w);
        var json = File.ReadAllText(w.Doc.Path);
        Ok(json.Contains("\"BlokiStacyjne\"") && json.Contains("\"RamkiBs\"") || json.Contains("\"blokiStacyjne\"") && json.Contains("\"ramkiBs\""), "zapis zobrazowania – bloki i ramki w pliku");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }
    }
}
