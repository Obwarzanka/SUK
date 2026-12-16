// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json.Nodes;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// „Dołącz zob…” (łączenie zobrazowań, 2026-12-07): obrazy drugiego zobrazowania jako kolejne obrazy, mapa gry (posterunki, przypięcia,
/// posterunek obrazu), zrzut pulpitu gry obok, Ctrl+Z / Ctrl+Y, drugi raz – nowe id i nazwa, inny UT – bez przypięć do UT;
/// „Uruchom pulpit” z paska – pulpit SUK ze wszystkich obrazów (zob_do_suk.py: strony i posterunki), bez SimRail – układ z UT.
/// </summary>
public static partial class Test
{
    static async Task RunLaczenie(MainWindow w, string shot)
    {
        Environment.SetEnvironmentVariable("SUK_BEZ_STARTU", "1");     // „Uruchom pulpit” buduje, LcsWidzew nie startuje
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_laczenie"); if (Directory.Exists(dir)) Directory.Delete(dir, true);
        string Stacja(string nazwa)
        {
            var d = Path.Combine(dir, nazwa, "edytor"); Directory.CreateDirectory(d);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), Path.Combine(d, nazwa + ".ut.json"));
            var z = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json")).Replace("mijanka_testowa.ut.json", nazwa + ".ut.json");
            File.WriteAllText(Path.Combine(d, nazwa + ".v1.zob.json"), z);
            return Path.Combine(d, nazwa + ".zob.json");
        }
        var zobA = Stacja("Alfa"); var zobB = Stacja("Beta");
        // stacja B: wersja 2, mapa gry (posterunek Beta, kod BB), jeden tor przypięty, zrzut pulpitu gry obok
        Ok(w.OpenPath(Path.ChangeExtension(zobB, null)[..^4] + ".v1.zob.json") && w.SaveDoc(false, zobB) && w.UtworzMapeGry("Beta", "bb"), "stacja Beta: zobrazowanie v2 i mapa gry BB");
        var oB = w.Obraz; var eB = oB.Odcinki[0].Id;
        w.MapaGry.Ustaw(oB.Id, ObrMapaGry.Odcinki, eB, "t_beta;izB"); w.MapaGry.UstawBlokade("l9_bl_beta", "pol"); w.MapaGry.Zapisz();
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(zobB), "pulpit_Beta_1.json"), "{}");
        int przypB = oB.Przypiecia.Count;
        // stacja A – do niej dołączamy
        Ok(w.OpenPath(Path.ChangeExtension(zobA, null)[..^4] + ".v1.zob.json") && w.SaveDoc(false, zobA) && w.UtworzMapeGry("Alfa", "aa"), "stacja Alfa: zobrazowanie v2 i mapa gry AA");
        await Settle(w);
        var oA = w.Obraz; var nazwaA = oA.Nazwa;

        Ok(w.DolaczZob(zobA) == "to samo zobrazowanie" && w.Doc.P.Obrazy.Count == 1, "Dołącz to samo zobrazowanie – odmowa (do tego jest Kopiuj obraz)");
        var r = w.DolaczZob(zobB); await Settle(w);
        var nowy = w.Doc.P.Obrazy[^1];
        Ok(r == null && w.Doc.P.Obrazy.Count == 2 && w.Obraz == nowy && nowy.Odcinki.Count == oB.Odcinki.Count && nowy.Elementy.Count == oB.Elementy.Count,
            $"Dołącz zob: obraz stacji Beta jako drugi obraz, z rysunkiem i symbolami ({r ?? "OK"})");
        Ok(nowy.Nazwa != nazwaA && nowy.Przypiecia.Count == 0 && przypB > 0 && nowy.Posterunki.Count == 0,
            $"inny projekt UT – przypięcia do UT ({przypB}) i posterunki UT odpadają, nazwa obrazu inna niż pierwszego („{nowy.Nazwa}”)");
        var m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zobA)))!;
        Ok(w.MapaGry.Posterunki.Select(p => p.Kod).SequenceEqual(new[] { "AA", "BB" }) && m["posterunkiGry"] is JsonArray { Count: 2 },
            "mapa gry: posterunki Alfa (główny) i Beta");
        Ok(m["obrazy"]?[nowy.Id]?["odcinki"]?[eB]?.GetValue<string>() == "t_beta;izB" && w.MapaGry.PosterunekObrazu(nowy.Id) == "BB"
           && m["obrazy"]?[nowy.Id]?["zrodlo"]?.GetValue<string>() == "edytor" && m["blokady"]?["l9_bl_beta"]?.GetValue<string>() == "pol",
            "mapa gry: przypięcie toru z Beta pod nowym obrazem, posterunek obrazu BB, typ blokady");
        Ok(File.Exists(Path.Combine(Path.GetDirectoryName(zobA), "pulpit_Beta_1.json")), "zrzut pulpitu gry Beta skopiowany obok zobrazowania Alfa");
        Ok(w.Side.Items.Contains(w.TabGra), "zakładka Gra");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }

        w.DoUndo(); await Settle(w);
        Ok(w.Doc.P.Obrazy.Count == 1, "Ctrl+Z – dołączony obraz znika");
        w.DoRedo(); await Settle(w);
        Ok(w.Doc.P.Obrazy.Count == 2, "Ctrl+Y – wraca");
        r = w.DolaczZob(zobB); await Settle(w);
        var trzeci = w.Doc.P.Obrazy[^1];
        Ok(r == null && w.Doc.P.Obrazy.Count == 3 && trzeci.Id != nowy.Id && trzeci.Nazwa != nowy.Nazwa && w.Doc.P.Obrazy.Select(o => o.Id).Distinct().Count() == 3
           && w.MapaGry.Gra(trzeci.Id, ObrMapaGry.Odcinki, eB) == "t_beta;izB" && w.MapaGry.Posterunki.Count == 2,
            $"ten sam plik drugi raz – nowe id i nazwa („{trzeci.Nazwa}”), mapa pod nowym id, posterunki bez powtórki");
        Ok(w.MapaGry.ZmienPosterunek("BB", "Beta", "bc") == null && w.MapaGry.PosterunekObrazu(nowy.Id) == "BC", "zmiana kodu posterunku Beta – posterunek obrazu idzie za kodem");
        // trzecia stacja z tym samym kodem co Alfa (np. „GEN” z pulpit_do_zob.py) – nowy kod z nazwy
        var zobD = Stacja("Delta");
        var biez = w.Doc.Path;
        Ok(w.SaveDoc(false) && w.OpenPath(Path.ChangeExtension(zobD, null)[..^4] + ".v1.zob.json") && w.SaveDoc(false, zobD) && w.UtworzMapeGry("Delta", "aa") && w.OpenPath(biez),
            "stacja Delta z kodem AA jak Alfa");
        r = w.DolaczZob(zobD); await Settle(w);
        var czwarty = w.Doc.P.Obrazy[^1];
        Ok(r == null && w.MapaGry.Posterunki.Select(p => p.Kod).SequenceEqual(new[] { "AA", "BC", "DE" }) && w.MapaGry.PosterunekObrazu(czwarty.Id) == "DE",
            $"kod AA zajęty przez Alfę – Delta dostaje kod DE ({string.Join(", ", w.MapaGry.Posterunki.Select(p => p.Kod))})");
        w.DoUndo(); await Settle(w);
        Ok(w.MapaGry.UsunPosterunek("DE") == null && w.Doc.P.Obrazy.Count == 3, "Ctrl+Z i usunięcie posterunku Delta");
        Ok(w.SaveDoc(false), "zapis połączonego zobrazowania");

        // „Uruchom pulpit” z paska – zob_do_suk.py ze wszystkich obrazów; bez Pythona – pominięte
        var u = w.UruchomPulpitZEdytora();
        if (u is "brak konwertera" or "brak Pythona 3 (python / py)" || (u?.StartsWith("nie znaleziono zob_do_suk") ?? false)) Ok(true, $"Uruchom pulpit pominięte ({u})");
        else
        {
            var pulpit = MainWindow.PulpitDla(zobA);
            var pj = File.Exists(pulpit) ? JsonNode.Parse(File.ReadAllText(pulpit)) : null;
            var strony = pj?["pages"] as JsonArray;
            Ok(u is null or "brak programu" && strony?.Count == 3, $"Uruchom pulpit: {Path.GetFileName(pulpit)} – {strony?.Count} strony ({u ?? "OK"})");
            var posty = strony?.Select(s => string.Join(",", (s?["posts"] as JsonArray ?? new JsonArray()).Select(x => x?.GetValue<string>()))).ToList() ?? new();
            Ok(posty.Count == 3 && posty[0].Contains("AA") && posty[1].Contains("BC") && posty[2].Contains("BC") && !posty[1].Contains("AA"),
                $"strony pulpitu: Alfa – AA, dołączone – posterunek Beta ({string.Join(" | ", posty)})");
            var st = w.StanGry;
            Ok(st?.Stan(nowy.Id, ObrMapaGry.Odcinki, eB) is { Gra: "t_beta;izB", Post: "BC", PostZ: "obraz" },
                $"stan przypięć: tor dołączonego obrazu – ID z Beta, posterunek obrazu ({st?.Stan(nowy.Id, ObrMapaGry.Odcinki, eB)})");
        }

        // bez mapy gry: dołączenie do zobrazowania UT i „Uruchom pulpit” – układ symulatora ze wszystkimi obrazami
        var zobC = Stacja("Gamma");
        Ok(w.OpenPath(Path.ChangeExtension(zobC, null)[..^4] + ".v1.zob.json") && w.SaveDoc(false, zobC) && w.MapaGry == null, "stacja Gamma bez mapy gry");
        var utC = w.Doc.UtPath;
        var zobC2 = Path.Combine(Path.GetDirectoryName(zobC), "Gamma2.zob.json"); File.Copy(zobC, zobC2);
        r = w.DolaczZob(zobC2); await Settle(w);
        Ok(r == null && w.Doc.P.Obrazy.Count == 2 && w.Doc.P.Obrazy[1].Przypiecia.Count > 0 && w.MapaGry == null,
            "ten sam projekt UT – przypięcia do UT zostają, bez mapy gry");
        var path = w.SimPathFor();
        u = w.UruchomPulpitZEdytora();
        var sj = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) : null;
        Ok(u is null or "brak programu" && sj?["pages"] is JsonArray { Count: 2 }, $"Uruchom pulpit bez SimRail: układ {Path.GetFileName(path)} z 2 obrazami ({u ?? "OK"})");
        try { File.Delete(path); File.Delete(path + ".bak"); } catch (IOException) { }
        // prawdziwe stacje (SUK_TEST_LACZ = „a.zob.json;b.zob.json;…”, kopie – pierwsza dostaje obrazy pozostałych) – pulpit SUK ze wszystkich
        if (Environment.GetEnvironmentVariable("SUK_TEST_LACZ") is { Length: > 0 } lacz)
        {
            var pliki = lacz.Split(';', StringSplitOptions.RemoveEmptyEntries);
            Ok(w.OpenPath(pliki[0]), $"stacja {Path.GetFileName(pliki[0])}");
            foreach (var f in pliki.Skip(1)) { r = w.DolaczZob(f); Ok(r == null, $"Dołącz {Path.GetFileName(f)} ({r ?? "OK"}): {w.StMsgText}"); }
            await Settle(w);
            Ok(w.SaveDoc(false) && w.PrzeliczGre() == null, "zapis i Przelicz");
            u = w.UruchomPulpitZEdytora();
            var pulpit = MainWindow.PulpitDla(pliki[0]);
            var strony = File.Exists(pulpit) ? JsonNode.Parse(File.ReadAllText(pulpit))?["pages"] as JsonArray : null;
            Ok(u == null && strony?.Count >= pliki.Length, $"Uruchom pulpit: {Path.GetFileName(pulpit)} – strony: {string.Join(" | ", strony?.Select(x => $"{x?["name"]} [{string.Join(",", (x?["posts"] as JsonArray ?? new()).Select(y => y?.GetValue<string>()))}]") ?? [])} ({u ?? "OK"})");
            foreach (var l in w.OstatnieWyjscie.Split('\n')) log.AppendLine("     " + l.TrimEnd());
            if (shot != null) { w.ShowImage(w.Doc.P.Obrazy[^1].Id); w.View.Fit(); await Settle(w); Save(w, Path.ChangeExtension(shot, null) + "_stacje.png"); }
        }
        Environment.SetEnvironmentVariable("SUK_BEZ_STARTU", null);
    }
}
