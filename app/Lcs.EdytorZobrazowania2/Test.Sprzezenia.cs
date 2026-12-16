// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using Lcs.Model;
using LcsWidzew.Sim;
using Stacja = LcsWidzew.Model.Station;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zwrotnice sprzężone: menu PPM rozjazdu „Sprzęż ze zwrotnicą ▸”, cofanie, położenia przeciwne, rozłączenie, eksport („sprz”, „sprzOdwr”)
/// i komputer zależności – jedno polecenie przestawia obie, przebieg bierze zwrotnicę sprzężoną do ochrony bocznej.
/// </summary>
public static partial class Test
{
    static MenuItem Pozycja(ItemsControl m, string start) =>
        m.Items.OfType<MenuItem>().FirstOrDefault(x => (x.Header as string)?.StartsWith(start) == true);
    static void Klik(MenuItem m) => m.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    static async Task RunSprzezenia(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_sprzezenia"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka_testowa.ut.json"); var v1 = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), ut);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), v1);
        Ok(w.OpenPath(v1) && w.SaveDoc(false), "mijanka_testowa otwarta");
        await Settle(w);
        var o = w.Doc.P.Obrazy.First(x => x.Wezly.Count(n => ObrGraf.RodzajWezla(x, n.Id) == ObrGraf.Rodzaj.Rozjazd && ObrSprzezenia.ZwrotnicaUt(x, n.Id) != null) >= 2);
        w.ShowImage(o.Id); await Settle(w);
        var rz = o.Wezly.Where(n => ObrGraf.RodzajWezla(o, n.Id) == ObrGraf.Rodzaj.Rozjazd && ObrSprzezenia.ZwrotnicaUt(o, n.Id) != null).ToList();
        var (wa, wb) = (rz[0], rz[1]);
        string ua = ObrSprzezenia.ZwrotnicaUt(o, wa.Id), ub = ObrSprzezenia.ZwrotnicaUt(o, wb.Id);
        string na = ObrSprzezenia.Numer(w.Doc.Ut, ua), nb = ObrSprzezenia.Numer(w.Doc.Ut, ub);

        // --- menu PPM: Sprzęż ze zwrotnicą ▸ nb
        var m = w.Menu(wa.P, wa.Id, null);
        var sub = Pozycja(m, "Sprzęż ze zwrotnicą");
        var it = sub == null ? null : Pozycja(sub, nb);
        Ok(it != null, $"PPM rozjazdu {na}: „Sprzęż ze zwrotnicą ▸ {nb}”");
        if (it == null) return;
        Klik(it);
        var sp = w.Doc.P.Sprzezenia?.SingleOrDefault();
        Ok(sp != null && new[] { sp.A, sp.B }.OrderBy(x => x).SequenceEqual(new[] { ua, ub }.OrderBy(x => x)) && !sp.Odwrotne, $"sprzężenie {na} i {nb} w projekcie, położenia zgodne ({w.LastMessage})");
        Ok(w.View.SprzezeniaNaObrazie(o).Count == 1, "oznaczenie pary na płótnie");
        w.Doc.Undo(); Ok(w.Doc.P.Sprzezenia == null, "Ctrl+Z: bez sprzężenia");
        w.Doc.Redo(); Ok(w.Doc.P.Sprzezenia?.Count == 1, "Ctrl+Y: sprzężenie wraca");
        var m2 = w.Menu(wb.P, wb.Id, null);
        Ok(m2.Items.OfType<MenuItem>().Any(x => (x.Header as string) == $"Sprzężona ze zwrotnicą {na}") && Pozycja(m2, $"Rozłącz sprzężenie z {na}") != null,
            $"PPM rozjazdu {nb}: „Sprzężona ze zwrotnicą {na}”, „Rozłącz sprzężenie”");
        if (shot != null) { double cx = (wa.P[0] + wb.P[0]) / 2.0, cy = (wa.P[1] + wb.P[1]) / 2.0; w.View.SetView(2, new Point(w.View.ActualWidth / 2 - cx * 2, w.View.ActualHeight / 2 - cy * 2)); await Settle(w); Save(w, shot); }

        // --- eksport i komputer zależności: jedno polecenie przestawia obie
        var sim1 = Path.Combine(dir, "sprz.json");
        w.DoSymulatora(sim1);
        var sws = JsonNode.Parse(File.ReadAllText(sim1))!["switches"]!.AsObject();
        var ka = sws.First(x => (string)x.Value!["label"] == na).Key; var kb = sws.First(x => (string)x.Value!["label"] == nb).Key;
        Ok((string)sws[ka]!["sprz"] == kb && (string)sws[kb]!["sprz"] == ka && sws[ka]!["sprzOdwr"] == null, $"eksport: {ka} „sprz” {kb} i odwrotnie");
        var st = Stacja.Load(sim1);
        var sim = new Simulator(st) { User = new User { Name = "test", Role = "dyżurny ruchu" } };
        string PageOf(string key) => st.Pages.FirstOrDefault(x => x.Posts.Contains(Stacja.PostOf(key)))?.Id ?? sim.Page;
        void Czekaj(double s) { for (double t = 0; t < s; t += 0.5) sim.Tick(0.5); }
        string p0 = sim.Sws[ka].Pos, p1 = p0 == "+" ? "-" : "+";
        Ok(sim.Sws[kb].Pos == p0, $"start: {ka}{p0}, {kb}{sim.Sws[kb].Pos}");
        sim.Page = PageOf(ka);
        var r1 = sim.Exec($"{ka} {(p1 == "+" ? "Plus" : "Minus")}");
        Czekaj(Simulator.Cfg.SwTime + 1);
        Ok(r1.Ok && sim.Sws[ka].Pos == p1 && sim.Sws[kb].Pos == p1, $"polecenie {(p1 == "+" ? "Plus" : "Minus")} na {ka}: {ka}{sim.Sws[ka].Pos}, {kb}{sim.Sws[kb].Pos} ({r1.Msg})");
        var r2 = sim.Exec($"{kb} {(p0 == "+" ? "Plus" : "Minus")}");
        Czekaj(Simulator.Cfg.SwTime + 1);
        Ok(r2.Ok && sim.Sws[ka].Pos == p0 && sim.Sws[kb].Pos == p0, $"polecenie na {kb}: obie wracają do {p0}");
        // przebieg przez jedną zwrotnicę pary – druga w ochronie bocznej w położeniu ze sprzężenia, polecenie na niej odrzucone
        var rd = sim.RouteTable.Values.SelectMany(v => v).Where(r => r.Variant == 0 && r.Type == "P").FirstOrDefault(r => r.Sw.Any(q => q.Num == ka) && !r.Sw.Any(q => q.Num == kb));
        if (rd != null)
        {
            var poz = rd.Sw.First(q => q.Num == ka).Pos;
            Ok(rd.Flank.Any(f => f.Kind == "sw" && f.Id == kb && f.Pos == poz), $"przebieg {rd.Id}: {ka}{poz}, {kb}{poz} w ochronie bocznej");
            sim.Page = PageOf(rd.Start);
            var rs = sim.Exec($"{rd.Start} {rd.End} {(rd.Type == "M" ? "Manewr" : "Pociąg")}");
            Czekaj(Simulator.Cfg.SwTime + 1);
            sim.Page = PageOf(kb);
            var rr = sim.Exec($"{kb} {(poz == "+" ? "Minus" : "Plus")}");
            Ok(rs.Ok && sim.Sws[kb].Pos == poz && sim.Sws[kb].Flank.Count > 0 && !rr.Ok, $"przebieg nastawiony ({rs.Msg}); {kb} utwierdzona, polecenie odrzucone: {rr.Msg}");
        }
        else Ok(false, $"brak przebiegu przez {ka} bez {kb}");

        // --- położenia przeciwne i rozłączenie
        Klik(Pozycja(w.Menu(wa.P, wa.Id, null), "Położenia przeciwne"));
        Ok(w.Doc.P.Sprzezenia?.Single().Odwrotne == true, "położenia przeciwne z menu");
        var sim2 = Path.Combine(dir, "sprz_odwr.json");
        w.DoSymulatora(sim2);
        var stO = Stacja.Load(sim2);
        Ok(stO.Switches[ka].Sprz == kb && stO.Switches[ka].SprzOdwr && stO.Switches[ka].SprzPos("+") == "-", $"eksport: „sprzOdwr” – {ka}+ to {kb}-");
        var simO = new Simulator(stO) { User = new User { Name = "test", Role = "dyżurny ruchu" } };
        simO.Page = stO.Pages.FirstOrDefault(x => x.Posts.Contains(Stacja.PostOf(ka)))?.Id ?? simO.Page;
        var q0 = simO.Sws[ka].Pos; var q1 = q0 == "+" ? "-" : "+";
        // w pliku stan początkowy obu „+” – pierwsze polecenie wyrównuje parę
        simO.Exec($"{ka} {(q1 == "+" ? "Plus" : "Minus")}");
        for (double t = 0; t < Simulator.Cfg.SwTime + 1; t += 0.5) simO.Tick(0.5);
        Ok(simO.Sws[ka].Pos == q1 && simO.Sws[kb].Pos == (q1 == "+" ? "-" : "+"), $"położenia przeciwne: {ka}{simO.Sws[ka].Pos}, {kb}{simO.Sws[kb].Pos}");
        Klik(Pozycja(w.Menu(wb.P, wb.Id, null), "Rozłącz sprzężenie"));
        Ok(w.Doc.P.Sprzezenia == null && w.View.SprzezeniaNaObrazie(o).Count == 0, "Rozłącz sprzężenie: brak pary");
        var sim3 = Path.Combine(dir, "bez.json"); w.DoSymulatora(sim3);
        Ok(Stacja.Load(sim3).Switches.Values.All(s => s.Sprz == null), "eksport bez sprzężeń");

        // --- „Dołącz zob…” (ten sam UT): sprzężenia dołączanego zobrazowania przechodzą do bieżącego
        Ok(w.Sprzez(wa.Id, wb.Id, true) == null, "sprzężenie przeciwne do pliku dołączanego");
        var zobS = Path.Combine(dir, "sprz_zrodlo.zob.json");
        Ok(w.SaveDoc(false, zobS), "zapis zobrazowania ze sprzężeniem");
        var zobCel = Path.Combine(dir, "sprz_cel.zob.json");
        Ok(w.OpenPath(v1) && w.SaveDoc(false, zobCel) && w.Doc.P.Sprzezenia == null, "nowe zobrazowanie tego samego UT – bez sprzężeń");
        var rd1 = w.DolaczZob(zobS); await Settle(w);
        var sd = w.Doc.P.Sprzezenia?.SingleOrDefault();
        Ok(rd1 == null && sd != null && sd.Odwrotne && new[] { sd.A, sd.B }.OrderBy(x => x).SequenceEqual(new[] { ua, ub }.OrderBy(x => x)),
            $"Dołącz zob…: sprzężenie {na} i {nb} (położenia przeciwne) przeniesione");
        Ok(w.View.SprzezeniaNaObrazie(w.Doc.P.Obrazy[^1]).Count == 1, "dołączony obraz: oznaczenie pary na płótnie");
        w.Doc.Undo(); Ok(w.Doc.P.Sprzezenia == null, "Ctrl+Z: dołączenie i sprzężenie cofnięte");
        w.Doc.Redo();
        w.DolaczZob(zobS); await Settle(w);
        Ok(w.Doc.P.Sprzezenia?.Count == 1, "drugie dołączenie tego samego pliku – para nie powtarza się");
        var simD = Path.Combine(dir, "dolaczone.json"); w.DoSymulatora(simD);
        var stD = Stacja.Load(simD);
        Ok(stD.Switches[ka].Sprz == kb && stD.Switches[ka].SprzOdwr, $"eksport po dołączeniu: {ka} sprzężona z {kb}");
    }
}
