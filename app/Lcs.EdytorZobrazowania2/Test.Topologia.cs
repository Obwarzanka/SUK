// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json.Nodes;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Autopodział z topologii gry (uwaga właściciela 2026-12-07: „tor za semaforem się świeci, bo jest przypisany odcinek – opcja autodzielenia,
/// podziały niewidoczne w eksporcie SUK”): sztuczny zrzut logiki gry (dwie zwrotnice, między nimi tory w dwóch izolacjach) → Przelicz
/// (zob_do_suk.py + topologia_gry.py) → propozycja → „Przyjmij podziały i izolacje” → części przypięte; Ctrl+Z / Ctrl+Y razem z mapą;
/// propozycja sprzeczna z ręcznym przypięciem – pominięta.
/// </summary>
public static partial class Test
{
    static async Task RunTopologia(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_topologia"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), Path.Combine(dir, "mijanka_testowa.ut.json"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob) && w.SaveDoc(false), "mijanka_testowa (wersja 2) – autopodział z topologii gry");
        zob = w.Doc.Path;
        var o = w.Obraz;

        // dwie zwrotnice połączone łańcuchem odcinków (przez węzły stopnia 2), najdłuższy taki łańcuch
        List<string> Lancuch(string w0, ObrOdcinek s0, out string koniec)
        {
            var l = new List<string>(); var wz = w0; var s = s0;
            while (true)
            {
                l.Add(s.Id); wz = ObrGraf.Drugi(s, wz);
                var przy = ObrGraf.Przy(o, wz);
                if (przy.Count != 2 || ObrSymbole.ZwrotnicaW(o, wz) != null) { koniec = wz; return l; }
                s = przy.First(x => x.Id != s.Id);
            }
        }
        var zw = o.Elementy.Where(x => x.Typ == ObrSymbole.Zwrotnica && x.Na != null).ToList();
        (ObrElement A, ObrElement B, List<string> L) best = default;
        double Dl(IEnumerable<string> ids) => ids.Sum(id => { var (a, b) = ObrGraf.Konce(o, ObrGraf.Odcinek(o, id)); return Math.Abs(b[0] - a[0]) + Math.Abs(b[1] - a[1]); });
        foreach (var za in zw)
            foreach (var s in ObrGraf.Przy(o, za.Na))
            {
                var l = Lancuch(za.Na, s, out var kon);
                var zb = zw.FirstOrDefault(x => x.Na == kon && x != za);
                if (zb != null && (best.L == null || Dl(l) > Dl(best.L))) best = (za, zb, l);
            }
        Ok(best.L != null, $"łańcuch między dwiema zwrotnicami: {best.L?.Count} odcinków");
        if (best.L == null) return;

        // mapa gry: zwrotnice z obiektem gry, trzeci odcinek (spoza łańcucha) przypięty ręcznie
        File.WriteAllText(ObrMapaGry.PlikDla(zob), new JsonObject
        {
            ["posterunek"] = "Testowo", ["kod"] = "TT", ["zrodlo"] = "edytor",
            ["obrazy"] = new JsonObject { [o.Id] = new JsonObject { ["elementy"] = new JsonObject { [best.A.Id] = "z_1_TT_1", [best.B.Id] = "z_1_TT_2" }, ["odcinki"] = new JsonObject() } },
        }.ToJsonString());
        // sztuczny zrzut logiki: z_1 – t1 (iz1, 120 m) – t2 (iz1 | iz2, 10 m) – t3 (iz2, 60 m) – z_2; granica w 125 m z 190 m wnętrza drogi
        JsonObject Fiz(string n, string typ, double dl, string[] sas, params string[] obw) => new()
        {
            ["klucz"] = n, ["posterunek"] = "Testowo", ["klasa"] = "TrafficControl.Interlock.PhysicalModel." + typ,
            ["pola"] = new JsonObject { ["Type"] = typ, ["Name"] = n, ["field_Public_Double_0"] = dl },
            ["sasiedzi"] = new JsonArray(sas.Select(x => (JsonNode)x).ToArray()),
            ["obwody"] = new JsonArray(obw.Select(x => (JsonNode)new JsonObject { ["nazwa"] = x }).ToArray()),
        };
        JsonObject Log(string n) => new() { ["klucz"] = n, ["posterunek"] = "Testowo", ["pola"] = new JsonObject { ["Type"] = "LogicalIsolated", ["Name"] = n } };
        File.WriteAllText(Path.Combine(dir, "zrzut_20991231_235959.json"), new JsonObject
        {
            ["czasPc"] = "test", ["logiczne"] = new JsonArray(Log("l1_tt_iz1"), Log("l1_tt_iz2"), Log("l1_tt_izx")),
            ["fizyczne"] = new JsonArray(
                Fiz("z_1_TT_1", "PhysicalSwitch", 0.2, new[] { "t1", "tx1", "tx2" }, "l1_tt_izx"),
                Fiz("t1", "PhysicalTrack", 120, new[] { "z_1_TT_1", "t2" }, "l1_tt_iz1"),
                Fiz("t2", "PhysicalTrack", 10, new[] { "t1", "t3" }, "l1_tt_iz1", "l1_tt_iz2"),
                Fiz("t3", "PhysicalTrack", 60, new[] { "t2", "z_1_TT_2" }, "l1_tt_iz2"),
                Fiz("z_1_TT_2", "PhysicalSwitch", 0.2, new[] { "t3", "ty1", "ty2" }, "l1_tt_izx")),
        }.ToJsonString());
        Ok(w.OpenPath(zob), "zobrazowanie z mapą gry (zwrotnice z_1_TT_1, z_1_TT_2)"); await Settle(w);
        var wynik = w.PrzeliczGre();
        if (wynik is "brak konwertera" or "brak Pythona 3 (python / py)") { Ok(true, $"autopodział pominięty ({wynik})"); return; }
        o = w.Obraz;
        var props = w.StanGry?.PropozycjeTopologii(o.Id).ToList() ?? new();
        Ok(wynik == null && props.Count > 0 && props.All(p => best.L.Contains(p.Id)), $"Przelicz: propozycje z topologii na łańcuchu ({props.Count}; {wynik ?? "OK"})");
        var pod = w.PodzialyDoPrzyjecia();
        int nOdc = o.Odcinki.Count;
        Ok(pod.Count + props.Count(p => p.P.Stan == ObrStanGry.Topologia) > 0 && w.View.GraPodzialy.Count == pod.Sum(p => p.P.Podzial.Punkty.Count),
            $"podziały do przyjęcia {pod.Count}, kreski na płótnie {w.View.GraPodzialy.Count}");
        w.Side.SelectedItem = w.TabGra; await Settle(w);
        Ok(Btn(w.GraPanel, "Przyjmij podziały i izolacje") != null, "zakładka Gra – „Przyjmij podziały i izolacje”");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, Path.ChangeExtension(shot, null) + "_propozycje.png"); }
        string Eksport() => DoSymulatora.Buduj(w.Doc.Ut, w.Kompiluj().Zob, "test").Json.ToJsonString();
        var j0 = Eksport();

        Click(Btn(w.GraPanel, "Przyjmij podziały i izolacje")); await Settle(w);
        o = w.Obraz;
        var m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][o.Id]["odcinki"];
        // łańcuch po podziale: od zwrotnicy A – najpierw iz1, potem iz2 (kolejność jak w grze)
        List<string> po = null;
        foreach (var s in ObrGraf.Przy(o, best.A.Na)) { var l = Lancuch(best.A.Na, s, out var kon); if (kon == best.B.Na) { po = l; break; } }
        po ??= new();
        var ob = po.Select(id => m[id]?.GetValue<string>()).ToList();
        Ok(o.Odcinki.Count == nOdc + pod.Sum(p => p.P.Podzial.Punkty.Count) && ob.All(x => x != null) && ob.First() == "l1_tt_iz1" && ob.Last() == "l1_tt_iz2"
           && ob.SkipWhile(x => x == "l1_tt_iz1").All(x => x == "l1_tt_iz2"), $"przyjęte: części przypięte po kolei ({string.Join(", ", ob)}); {w.LastMessage}");
        Ok(w.View.GraPodzialy.Count == 0 && w.PodzialyDoPrzyjecia().Count == 0, "po przyjęciu – bez propozycji i kresek");
        Ok(Eksport() == j0, "eksport do symulatora (UT) bez zmian – podział tylko w edytorze");
        if (shot != null) Save(w, Path.ChangeExtension(shot, null) + "_przyjete.png");
        if (pod.Count > 0)
        {
            var nowe = po.Except(best.L).ToList();
            w.DoUndo(); await Settle(w);
            m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][o.Id]["odcinki"];
            Ok(w.Obraz.Odcinki.Count == nOdc && nowe.All(id => m[id] == null) && best.L.Where(id => pod.Any(p => p.Id == id)).All(id => m[id] == null),
                "Ctrl+Z – podziały cofnięte, przypięcia z nich zdjęte z mapy");
            w.DoRedo(); await Settle(w);
            m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][w.Obraz.Id]["odcinki"];
            Ok(w.Obraz.Odcinki.Count == nOdc + pod.Sum(p => p.P.Podzial.Punkty.Count) && nowe.All(id => m[id] != null), "Ctrl+Y – podziały i przypięcia wracają");

            // po podziale: semafor przeciągnięty przez kreskę podziału przechodzi na drugą część (uwaga właściciela 2026-12-07)
            o = w.Obraz; w.View.Fit(); await Settle(w);
            var czesci = ObrGraf.ProstaPrzezPodzialy(o, ObrGraf.Odcinek(o, nowe[0])).Select(x => x.Id).ToList();
            var sem = o.Elementy.FirstOrDefault(x => czesci.Contains(x.Na) && x.Typ is ObrSymbole.Semafor or ObrSymbole.Tarcza);
            if (sem != null && czesci.FirstOrDefault(c => c != sem.Na) is { } cel)
            {
                var (ca, cb) = ObrGraf.Konce(o, ObrGraf.Odcinek(o, cel));
                var poz = ObrSymbole.Pozycja(o, sem);
                int k0 = sem.Kier; string na0 = sem.Na; var dir0 = ObrGraf.Konce(o, ObrGraf.Odcinek(o, sem.Na));
                w.View.Select(null, null, new[] { sem.Id }); await Settle(w);
                w.View.SimDrag(S(w, poz.Value.X, poz.Value.Y), S(w, (ca[0] + cb[0]) / 2.0, (ca[1] + cb[1]) / 2.0)); await Settle(w);
                var sem2 = w.Obraz.Elementy.First(x => x.Id == sem.Id);
                var (na, nb) = ObrGraf.Konce(w.Obraz, ObrGraf.Odcinek(w.Obraz, cel));
                bool zgodny = (long)(dir0.B[0] - dir0.A[0]) * (nb[0] - na[0]) + (long)(dir0.B[1] - dir0.A[1]) * (nb[1] - na[1]) >= 0;
                Ok(sem2.Na == cel && sem2.Kier == (zgodny ? k0 : -k0), $"semafor przeciągnięty przez podział – na drugiej części ({sem2.Na} {sem2.T:0.00})");
                w.DoUndo(); await Settle(w);
                Ok(w.Obraz.Elementy.First(x => x.Id == sem.Id).Na == na0, "Ctrl+Z – semafor wraca na swoją część");
            }
            else Ok(true, "brak semafora na podzielonym torze – przeciąganie pominięte");

            // usunięcie części toru i narysowanie jej od nowa w tym samym miejscu – po Przelicz ta sama izolacja (pamięć położenia w mapie)
            o = w.Obraz;
            var stara = ObrGraf.Odcinek(o, nowe[0]); var (sa, sb) = ObrGraf.Konce(o, stara);
            var izSt = w.MapaGry.Gra(o.Id, ObrMapaGry.Odcinki, stara.Id);
            w.View.Select(null, new[] { stara.Id }); w.DeleteSel(); await Settle(w);
            w.Doc.Change("Tor od nowa", pp => ObrGraf.Rysuj(pp.Obrazy.First(x => x.Id == o.Id), new List<int[]> { sa, sb }));
            o = w.Obraz;
            var nowy = o.Odcinki.FirstOrDefault(x => { var (qa, qb) = ObrGraf.Konce(o, x); return qa.SequenceEqual(sa) && qb.SequenceEqual(sb) || qa.SequenceEqual(sb) && qb.SequenceEqual(sa); });
            Ok(nowy != null && nowy.Id != stara.Id, "część toru usunięta i narysowana od nowa (nowe id)");
            var wp = w.PrzeliczGre();
            var stN = nowy == null ? null : w.StanGry?.Stan(o.Id, ObrMapaGry.Odcinki, nowy.Id);
            Ok(wp == null && stN?.Gra == izSt && stN.Stan == ObrStanGry.Polozenie, $"przerysowany tor – po Przelicz ta sama izolacja ({stN?.Gra} – {stN?.Stan}; było {izSt})");
            w.DoUndo(); w.DoUndo(); await Settle(w);
        }

        // ręczne przypięcie sprzeczne z propozycją: odcinek łańcucha przypięty do innej izolacji – propozycja podziału pominięta, mapa bez zmian
        w.DoUndo(); await Settle(w);
        if (w.PodzialyDoPrzyjecia().FirstOrDefault() is { Id: { } sid })
        {
            w.View.Select(null, new[] { sid }); w.PrzypnijGra("l1_tt_reczna");
            Ok(w.PodzialyDoPrzyjecia().Count == 0 && w.PodzialyDoPrzyjecia(true).Any(x => x.Id == sid && x.Powod?.Contains("ręcznie") == true),
                "propozycja sprzeczna z ręcznym przypięciem – pominięta z powodem");
            int n0 = w.Obraz.Odcinki.Count; w.PrzyjmijTopologieGry();
            Ok(w.Obraz.Odcinki.Count == n0 && JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][o.Id]["odcinki"][sid]?.GetValue<string>() == "l1_tt_reczna",
                "Przyjmij nie dzieli odcinka przypiętego ręcznie do innej izolacji");

            // import .ebis: odcinek przypięty do toru gry (t2 leży na iz1 i iz2) – to nie sprzeczność, podział do przyjęcia, części dostają izolacje
            w.View.Select(null, new[] { sid }); w.PrzypnijGra("t2");
            var wp2 = w.PrzeliczGre();
            var p2 = w.PodzialyDoPrzyjecia().FirstOrDefault(x => x.Id == sid);
            Ok(wp2 == null && p2.P?.Podzial?.Zgodne?.Contains("t2") == true,
                $"odcinek przypięty do toru gry t2 (iz1 | iz2, jak po imporcie .ebis) – propozycja zgodna, do przyjęcia ({wp2 ?? "OK"})");
            int n1 = w.Obraz.Odcinki.Count; var ile = w.PrzyjmijTopologieGry();
            var m2 = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][o.Id]["odcinki"];
            Ok(ile > 0 && w.Obraz.Odcinki.Count > n1 && m2[sid]?.GetValue<string>() is "l1_tt_iz1" or "l1_tt_iz2",
                $"Przyjmij dzieli odcinek z torem gry – części przypięte do izolacji ({m2[sid]}); {w.LastMessage}");
            w.DoUndo(); await Settle(w);
        }
        else Ok(true, "granica obwodów w węźle rysunku – bez podziału (sprawdzenie sprzeczności pominięte)");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }
    }
    /// <summary>
    /// Tor szlaku do krawędzi rysunku (uwaga właściciela 2026-12-07: „w Będzinie szlaki SBL się nie dzielą i nie przypisują”): łańcuch od zwrotnicy
    /// z obiektem gry do wolnego końca nie ma drugiej kotwicy – ramię zwrotnicy w grze, które nie prowadzi do innej kotwicy, obwody po kolei
    /// (bez obwodu zwrotnicy), granice na przerwie i semaforze wjazdowym.
    /// </summary>
    static async Task RunTopologiaSzlak(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_topologia_szlak"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), Path.Combine(dir, "mijanka_testowa.ut.json"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob) && w.SaveDoc(false), "mijanka_testowa (wersja 2) – tor szlaku z topologii gry");
        zob = w.Doc.Path;
        var o = w.Obraz;
        List<string> Lancuch(string w0, ObrOdcinek s0, out string koniec)
        {
            var l = new List<string>(); var wz = w0; var s = s0;
            while (true)
            {
                l.Add(s.Id); wz = ObrGraf.Drugi(s, wz);
                var przy = ObrGraf.Przy(o, wz);
                if (przy.Count != 2 || ObrSymbole.ZwrotnicaW(o, wz) != null) { koniec = wz; return l; }
                s = przy.First(x => x.Id != s.Id);
            }
        }
        bool Wolny(string wz) => ObrGraf.Przy(o, wz).Count == 1 && !o.Elementy.Any(x => x.Na == wz && x.Typ == ObrSymbole.Koziol);
        // zwrotnica z jednym łańcuchem do wolnego końca, pozostałe łańcuchy – do innych zwrotnic
        ObrElement za = null; List<string> szl = null; string koniecSzl = null; var inne = new List<string>();
        foreach (var z in o.Elementy.Where(x => x.Typ == ObrSymbole.Zwrotnica && x.Na != null))
        {
            List<string> sz = null; string ks = null; var inn = new List<string>(); bool ok = true;
            foreach (var s in ObrGraf.Przy(o, z.Na))
            {
                var l = Lancuch(z.Na, s, out var kon);
                if (Wolny(kon)) { if (sz != null) ok = false; sz = l; ks = kon; }
                else if (ObrSymbole.ZwrotnicaW(o, kon) != null && kon != z.Na) inn.Add(kon);
                else ok = false;
            }
            if (ok && sz != null && inn.Count > 0) { za = z; szl = sz; koniecSzl = ks; inne = inn.Distinct().ToList(); break; }
        }
        Ok(za != null, $"zwrotnica z torem szlaku do krawędzi rysunku: {szl?.Count} odcinków");
        if (za == null) return;
        // na rysunku: przerwa w połowie skrajnego odcinka szlaku i strzałka blokady przy końcu
        var ost = ObrGraf.Odcinek(o, szl.Last());
        bool odA = ost.A == koniecSzl;
        ObrSymbole.Nowy(o, ObrSymbole.Przerwa, ost.Id, 0.5, 1);                 // Nowy dodaje element do obrazu
        ObrSymbole.Nowy(o, ObrSymbole.StrzalkaBlokady, ost.Id, odA ? 0.1 : 0.9, odA ? -1 : 1);
        Ok(w.SaveDoc(false), "przerwa i strzałka blokady na torze szlaku");
        // mapa: zwrotnica szlaku i zwrotnice na końcach pozostałych łańcuchów
        var el = new JsonObject { [za.Id] = "z_1_TT_1" };
        var zwInne = inne.Select((wz, k) => (Wz: wz, Gra: $"z_1_TT_{k + 2}")).ToList();
        foreach (var (wz, g) in zwInne) el[ObrSymbole.ZwrotnicaW(o, wz).Id] = g;
        File.WriteAllText(ObrMapaGry.PlikDla(zob), new JsonObject
        {
            ["posterunek"] = "Testowo", ["kod"] = "TT", ["zrodlo"] = "edytor",
            ["obrazy"] = new JsonObject { [o.Id] = new JsonObject { ["elementy"] = el, ["odcinki"] = new JsonObject() } },
        }.ToJsonString());
        JsonObject Fiz(string n, string typ, double dl, string[] sas, params string[] obw) => new()
        {
            ["klucz"] = n, ["posterunek"] = "Testowo", ["klasa"] = "TrafficControl.Interlock.PhysicalModel." + typ,
            ["pola"] = new JsonObject { ["Type"] = typ, ["Name"] = n, ["field_Public_Double_0"] = dl },
            ["sasiedzi"] = new JsonArray(sas.Select(x => (JsonNode)x).ToArray()),
            ["obwody"] = new JsonArray(obw.Select(x => (JsonNode)new JsonObject { ["nazwa"] = x }).ToArray()),
        };
        JsonObject Log(string n) => new() { ["klucz"] = n, ["posterunek"] = "Testowo", ["pola"] = new JsonObject { ["Type"] = "LogicalIsolated", ["Name"] = n } };
        // gra: z_1_TT_1 – s1 (obwód zwrotnicy) – s2 (its, 300 m) – s3 (it1, 1000 m) – s4 (it2, 1000 m) – koniec; pozostałe ramiona do innych zwrotnic
        var fiz = new JsonArray(
            Fiz("z_1_TT_1", "PhysicalSwitch", 20, new[] { "s1" }.Concat(zwInne.Select((_, k) => $"a{k}")).ToArray(), "l1_tt_izx"),
            Fiz("s1", "PhysicalTrack", 20, new[] { "z_1_TT_1", "s2" }, "l1_tt_izx"),
            Fiz("s2", "PhysicalTrack", 300, new[] { "s1", "s3" }, "l1_tt_its"),
            Fiz("s3", "PhysicalTrack", 1000, new[] { "s2", "s4" }, "l1_tt_it1"),
            Fiz("s4", "PhysicalTrack", 1000, new[] { "s3" }, "l1_tt_it2"));
        var log = new JsonArray(Log("l1_tt_izx"), Log("l1_tt_its"), Log("l1_tt_it1"), Log("l1_tt_it2"), Log("l1_tt_izy"));
        for (int k = 0; k < zwInne.Count; k++)
        {
            fiz.Add(Fiz($"a{k}", "PhysicalTrack", 80, new[] { "z_1_TT_1", zwInne[k].Gra }, "l1_tt_izy"));
            fiz.Add(Fiz(zwInne[k].Gra, "PhysicalSwitch", 20, new[] { $"a{k}", $"b{k}", $"c{k}" }, "l1_tt_izy"));
        }
        File.WriteAllText(Path.Combine(dir, "zrzut_20991231_235959.json"), new JsonObject { ["czasPc"] = "test", ["logiczne"] = log, ["fizyczne"] = fiz }.ToJsonString());
        Ok(w.OpenPath(zob), "zobrazowanie z mapą gry (zwrotnica szlaku i sąsiednie)"); await Settle(w);
        var wynik = w.PrzeliczGre();
        if (wynik is "brak konwertera" or "brak Pythona 3 (python / py)") { Ok(true, $"tor szlaku pominięty ({wynik})"); return; }
        o = w.Obraz;
        var props = w.StanGry?.PropozycjeTopologii(o.Id).Where(p => szl.Contains(p.Id)).ToList() ?? new();
        Ok(wynik == null && props.Count == szl.Count && props.Any(p => p.P.Podzial != null),
           $"Przelicz: propozycje na torze szlaku ({props.Count} z {szl.Count} odcinków, podziałów {props.Count(p => p.P.Podzial != null)}; {wynik ?? "OK"})");
        w.Side.SelectedItem = w.TabGra; await Settle(w);
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, Path.ChangeExtension(shot, null) + "_propozycje.png"); }
        Click(Btn(w.GraPanel, "Przyjmij podziały i izolacje")); await Settle(w);
        o = w.Obraz;
        var m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][o.Id]["odcinki"];
        List<string> po = null;
        foreach (var s in ObrGraf.Przy(o, za.Na)) { var l = Lancuch(za.Na, s, out var kon); if (kon == koniecSzl) { po = l; break; } }
        var ob = (po ?? new()).Select(id => m[id]?.GetValue<string>()).ToList();
        var kol = new[] { "l1_tt_its", "l1_tt_it1", "l1_tt_it2" };
        var idx = ob.Select(x => Array.IndexOf(kol, x)).ToList();
        Ok(ob.Count > 0 && ob.First() == "l1_tt_its" && idx.All(i => i >= 0) && idx.Zip(idx.Skip(1)).All(p => p.First <= p.Second) && ob.Contains("l1_tt_it1"),
           $"przyjęte: tor szlaku od zwrotnicy po kolei jak w grze ({string.Join(", ", ob)}); {w.LastMessage}");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }
    }
}
