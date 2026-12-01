using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zakładka „Gra” (PLAN_POSTERUNKI_SIMRAIL.md, P3): mapa obiektów SimRail obok zobrazowania, stan przypięć z konwertera, przypięcie ręczne,
/// „bez obiektu gry”, usunięcie, znaczniki na płótnie; „Przelicz” przez zob_do_suk.py (gdy jest Python i konwerter).
/// </summary>
public static partial class Test
{
    static async Task RunGra(MainWindow w, string shot)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_gra"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        var ut = Path.Combine(dir, "mijanka_testowa.ut.json"); var zob = Path.Combine(dir, "mijanka_testowa.zob.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.ut.json"), ut);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", "mijanka_testowa.zob.json"), zob);
        Ok(w.OpenPath(zob) && w.SaveDoc(false), "mijanka_testowa jako wersja 2 (bez mapy gry)");
        zob = w.Doc.Path;                 // wersja 2 obok: mijanka_testowa.v2.zob.json
        await Settle(w);
        Ok(!w.Side.Items.Contains(w.TabGra), "zobrazowanie bez mapy gry – bez zakładki Gra (SUK z UT)");

        // Właściwości bez mapy gry: „Utwórz mapę gry…” → pusta mapa, zakładka Gra, pole ID gry we Właściwościach
        var o0 = w.Obraz; var e0 = o0.Odcinki[0].Id;
        w.View.Select(null, new[] { e0 }); w.Side.SelectedItem = w.TabWlasciwosci; await Settle(w);
        Ok(Btn(w.PropPanel, "Utwórz mapę gry") != null, "Właściwości toru bez mapy gry – przycisk „Utwórz mapę gry…”");
        Ok(w.UtworzMapeGry("Testowo", "tt") && File.Exists(ObrMapaGry.PlikDla(zob)) && w.MapaGry?.Kod == "TT" && w.Side.Items.Contains(w.TabGra),
            "Utwórz mapę gry – plik .simrail.json (posterunek, kod TT), zakładka Gra");
        Ok(!w.UtworzMapeGry("Inny", "XX") && w.MapaGry.Kod == "TT", "druga mapa nie nadpisuje pierwszej");
        Ok(w.ZmienPosterunekGry("Testowo Gł", "lga") && w.ZmienPosterunekGry("Testowo", "tt") && w.MapaGry.Kod == "TT"
           && JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))?["kod"]?.GetValue<string>() == "TT", "Zmień posterunek – poprawka kodu zapisana w mapie");
        await Settle(w);
        Ok(All<ComboBox>(w.PropPanel).Contains(w.WlGraIdBox) && Btn(w.PropPanel, "Przypnij") != null, "Właściwości toru – pole „Obiekt SimRail” i Przypnij");
        w.WlGraIdBox.Text = "t_reczny;iz9"; Click(Btn(w.PropPanel, "Przypnij")); await Settle(w);
        var m0 = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
        Ok(m0["obrazy"][o0.Id]["odcinki"][e0]?.GetValue<string>() == "t_reczny;iz9" && m0["posterunek"]?.GetValue<string>() == "Testowo",
            "nazwa wpisana ręcznie we Właściwościach – zapis w mapie");
        Ok(All<TextBlock>(w.PropPanel).Any(t => t.Text == "t_reczny;iz9 – przypięte w mapie"), "Właściwości pokazują przypięcie");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, Path.ChangeExtension(shot, null) + "_wlasciwosci.png"); }
        var zw0 = o0.Elementy.FirstOrDefault(x => x.Typ == ObrSymbole.Zwrotnica);
        if (zw0 != null)
        {
            w.View.Select(new[] { zw0.Na }, null); await Settle(w);
            Ok(All<ComboBox>(w.PropPanel).Contains(w.WlGraIdBox), "Właściwości rozjazdu – pole „Obiekt SimRail” zwrotnicy");
            w.WlGraIdBox.Text = "z_reczna"; Click(Btn(w.PropPanel, "Przypnij")); await Settle(w);
            Ok(JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][o0.Id]["elementy"][zw0.Id]?.GetValue<string>() == "z_reczna", "zwrotnica – ID gry wpisane ręcznie");
        }
        Ok(ObrMapaGry.RodzajElementu(ObrSymbole.StrzalkaBlokady) == ObrMapaGry.Blokada && ObrMapaGry.RodzajElementu(ObrSymbole.Napis) == null,
            "strzałka blokady – przypinana (ID blokady gry), napis – nie");
        w.MapaGry.UstawBlokade("l1_bl_test", "sbl"); w.MapaGry.Zapisz();
        Ok(w.MapaGry.Znane(ObrMapaGry.Elementy, ObrMapaGry.Blokada).Contains("l1_bl_test"), "strzałka blokady – na liście ID blokad z mapy");

        // mapa gry i stan przypięć jak z pulpit_do_zob.py / zob_do_suk.py: pierwszy odcinek z mapy, drugi – brak, sygnalizator – niejednoznaczny
        var o = w.Obraz;
        var odc = o.Odcinki.Take(2).Select(e => e.Id).ToList();
        var syg = o.Elementy.First(e => ObrMapaGry.RodzajElementu(e.Typ) == "syg");
        File.WriteAllText(ObrMapaGry.PlikDla(zob), new JsonObject
        {
            ["posterunek"] = "Testowo", ["kod"] = "TT",
            ["obrazy"] = new JsonObject { [o.Id] = new JsonObject { ["elementy"] = new JsonObject(), ["odcinki"] = new JsonObject { [odc[0]] = "t100;iz1" },
                                                                    ["numery"] = new JsonObject { ["syg:A"] = new JsonArray("s_a1", "s_a2") } } },
        }.ToJsonString());
        File.WriteAllText(ObrStanGry.PlikDla(zob), new JsonObject
        {
            ["utworzono"] = "2026-11-28T12:00:00",
            ["obrazy"] = new JsonObject { [o.Id] = new JsonObject
            {
                ["elementy"] = new JsonObject { [syg.Id] = new JsonObject { ["gra"] = null, ["stan"] = "niejednoznaczny", ["kandydaci"] = new JsonArray("s_a1", "s_a2") } },
                ["odcinki"] = new JsonObject { [odc[0]] = new JsonObject { ["gra"] = "t100;iz1", ["stan"] = "mapa" },
                                               [odc[1]] = new JsonObject { ["gra"] = null, ["stan"] = "brak", ["kandydaci"] = new JsonArray("t100;iz1") } },
            } },
            ["nieumieszczone"] = new JsonArray("z_usunieta"),
        }.ToJsonString());
        Ok(w.OpenPath(zob), "zobrazowanie z mapą gry otwarte ponownie");
        await Settle(w);
        Ok(w.Side.Items.Contains(w.TabGra) && w.MapaGry?.Kod == "TT" && w.StanGry != null, "zakładka Gra, mapa (kod TT) i stan przypięć wczytane");
        Ok(w.View.GraBrak.Count == 1 && w.View.GraBrakPunkty.Count == 1, $"znaczniki na płótnie: odcinek i element do przypięcia ({w.View.GraBrak.Count}, {w.View.GraBrakPunkty.Count})");
        w.Side.SelectedItem = w.TabGra; await Settle(w);
        var lista = All<Button>(w.GraPanel).Where(b => b.Background == MainWindow.GraListaTlo).ToList();
        Ok(lista.Count == 2 && All<TextBlock>(w.GraPanel).Any(t => t.Text == "• z_usunieta"), $"Do przypięcia: 2 pozycje, obiekt gry bez miejsca na rysunku ({lista.Count})");

        // odcinek z listy → zaznaczony, kandydat z sąsiada w polu ID, Przypnij
        Click(lista.First(b => (b.Content as TextBlock)?.Text.StartsWith("odcinek " + odc[1]) == true)); await Settle(w);
        Ok(w.View.SelE.SetEquals(new[] { odc[1] }) && w.GraIdBox.Text == "t100;iz1", $"klik w liście – odcinek zaznaczony, kandydat „{w.GraIdBox.Text}”");
        Click(Btn(w.GraPanel, "Przypnij")); await Settle(w);
        var m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
        Ok(m["obrazy"][o.Id]["odcinki"][odc[1]]?.GetValue<string>() == "t100;iz1" && File.Exists(ObrMapaGry.PlikDla(zob) + ".bak"), "Przypnij – zapis w mapie od razu (poprzednia wersja .bak)");
        Ok(w.View.GraBrak.Count == 0, "znacznik odcinka zniknął");

        // sygnalizator: bez obiektu gry, potem usunięcie przypięcia
        w.View.Select(null, null, new[] { syg.Id }); await Settle(w);
        Ok(w.GraIdBox.Items.Contains("s_a1") && w.GraIdBox.Items.Contains("s_a2"), "sygnalizator: kandydaci po numerze z konwertera na liście");
        Click(Btn(w.GraPanel, "Bez obiektu gry")); await Settle(w);
        m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
        Ok(m["obrazy"][o.Id]["elementy"][syg.Id]?.GetValue<string>() == ObrMapaGry.Bez && w.View.GraBrakPunkty.Count == 0, "Bez obiektu gry – „-” w mapie, bez znacznika");
        Click(Btn(w.GraPanel, "Usuń")); await Settle(w);
        m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
        Ok(m["obrazy"][o.Id]["elementy"][syg.Id] == null && m["kod"]?.GetValue<string>() == "TT" && m["obrazy"][o.Id]["numery"] != null,
            "Usuń – przypięcie zdjęte z mapy, reszta mapy (kod, numery) bez zmian");
        Ok(w.Doc.P.Obrazy[0].Elementy.Count == o.Elementy.Count && !w.Doc.Dirty, "zakładka Gra nie zmienia zobrazowania (cofnij / zapis bez zmian)");

        // łącznik z rozjazdem w jednym zaznaczeniu: ID izolacji dla odcinków i osobne ID sterowania zwrotnicy (uwaga właściciela 2026-11-30)
        var zw = o.Elementy.FirstOrDefault(x => x.Typ == ObrSymbole.Zwrotnica);
        if (zw != null)
        {
            w.View.Select(new[] { zw.Na }, odc); await Settle(w);
            Ok(w.GraElBoxy.ContainsKey(zw.Id) && All<ComboBox>(w.GraPanel).Contains(w.GraIdBox), "tory i rozjazd zaznaczone – pole ID izolacji i osobne pole ID zwrotnicy");
            w.GraIdBox.Text = "t_lacz;iz5"; Click(Btn(w.GraPanel, "Przypnij")); await Settle(w);
            var zb = w.GraElBoxy[zw.Id]; zb.Text = "z_ster5";
            Click(((Panel)zb.Parent).Children.OfType<Button>().First()); await Settle(w);
            if (shot != null) Save(w, Path.ChangeExtension(shot, null) + "_izolacja_zwrotnica.png");
            m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
            Ok(odc.All(id => m["obrazy"][o.Id]["odcinki"][id]?.GetValue<string>() == "t_lacz;iz5") && m["obrazy"][o.Id]["elementy"][zw.Id]?.GetValue<string>() == "z_ster5"
               && w.View.SelE.SetEquals(odc), "izolacja odcinków i sterowanie zwrotnicy zapisane z jednego zaznaczenia (zaznaczenie zostaje)");
            w.GraIdBox.Text = "t100;iz1"; Click(Btn(w.GraPanel, "Przypnij")); await Settle(w);     // jak wcześniej – dla „Przelicz” niżej
        }

        // kilka posterunków gry na jednym zobrazowaniu: dodanie, posterunek zaznaczonych ręcznie, zmiana kodu, usunięcie
        Ok(w.MapaGry.Posterunki.Count == 1 && w.MapaGry.Posterunki[0] == new ObrMapaGry.PosterunekGry("Testowo", "TT"), "jeden posterunek z pól „posterunek” / „kod”");
        w.Side.SelectedItem = w.TabGra; await Settle(w);
        Ok(Btn(w.GraPanel, "Dodaj posterunek") != null, "zakładka Gra – „Dodaj posterunek…”");
        Ok(w.DodajPosterunekGry("Testowo Wschodnie", "tw") && !w.DodajPosterunekGry("Inne", "TW") && !w.DodajPosterunekGry("Złe", "A:B"),
            "drugi posterunek dodany; ten sam kod i kod z „:” – odrzucone");
        m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
        Ok(m["kod"]?.GetValue<string>() == "TT" && m["posterunkiGry"] is JsonArray pg && pg.Count == 2 && pg[1]["kod"]?.GetValue<string>() == "TW"
           && pg[1]["nazwa"]?.GetValue<string>() == "Testowo Wschodnie", "mapa: główny TT bez zmian, „posterunkiGry” z dwoma posterunkami");
        w.View.Select(null, odc, new[] { syg.Id }); await Settle(w);
        Ok(w.WybranePosterunek().Count == 3 && All<TextBlock>(w.GraPanel).Any(t => t.Text == "Posterunek zaznaczonych (3)") && Btn(w.GraPanel, "TW") != null,
            "zaznaczone 2 odcinki i sygnalizator – pole „Posterunek zaznaczonych”, przyciski posterunków");
        Click(Btn(w.GraPanel, "TW")); await Settle(w);
        m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
        Ok(m["obrazy"][o.Id]["posterunekEl"]?["odcinki"]?[odc[0]]?.GetValue<string>() == "TW" && m["obrazy"][o.Id]["posterunekEl"]?["elementy"]?[syg.Id]?.GetValue<string>() == "TW"
           && w.StanGry.Stan(o.Id, ObrMapaGry.Odcinki, odc[1])?.Post == "TW", "posterunek TW zaznaczonych – zapis w mapie („posterunekEl”) i w stanie");
        Ok(w.EdytujPosterunekGry("TW", "Testowo Wsch.", "tx") && w.MapaGry.PosterunekEl(o.Id, ObrMapaGry.Odcinki, odc[0]) == "TX"
           && w.MapaGry.Posterunki.Any(p => p.Kod == "TX" && p.Nazwa == "Testowo Wsch."), "zmiana kodu posterunku – ręczne przypisania idą za kodem");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, Path.ChangeExtension(shot, null) + "_posterunki.png"); }

        // blokada stacyjna z posterunków gry (decyzja właściciela 2026-11-30): w UT mniej niż dwa posterunki – nastawnie TT / TX z mapy gry,
        // semafory – elementy obrazów z posterunkiem z mapy; puste pole nastawni zastąpione napisem
        var zr = w.ZrodloBs();
        Ok(zr.Gra && zr.Posty.Select(p => p.Id).SequenceEqual(new[] { "TT", "TX" }), $"blokada stacyjna: nastawnie z posterunków gry ({string.Join(", ", zr.Posty.Select(p => p.Id))})");
        w.Side.SelectedItem = w.TabBs; await Settle(w);
        Click(w.BsBtns["nakaz"]); await Settle(w);
        var bsg = w.Doc.P.BlokiStacyjne?.LastOrDefault();
        Ok(bsg != null && bsg.Dysp == "TT" && bsg.Wyk == "TX" && ((ComboBox)w.BsPola["dysp"]).Items.Count == 2 && ((ComboBox)w.BsPola["dysp"]).SelectedIndex == 0,
            "Nowy nakaz – dysponująca TT, wykonawcza TX (lista nastawni z gry)");
        var sygNr = zr.Semafor(syg.Id)?.Nazwa;
        if (sygNr == null) Ok(true, "sygnalizator testowy bez numeru – wybór semafora pominięty");
        else
        {
            var cbs = w.BsPola.TryGetValue("syg:" + sygNr, out var c0) ? (CheckBox)c0 : null;
            Ok(cbs != null && zr.Semafor(syg.Id).Post == "TX", $"semafor {sygNr} (posterunek TX) na liście nastawni wykonawczej");
            if (cbs != null) { cbs.IsChecked = true; Click(cbs); await Settle(w); }
            Ok(w.Doc.P.BlokiStacyjne[^1].Sygnaly.SequenceEqual(new[] { syg.Id }) && ObrBlokadaStacyjna.Uwagi(w.ZrodloBs(), w.Doc.P.BlokiStacyjne[^1], w.Doc.P.BlokiStacyjne).Count == 0,
                "semafor z obrazu w bloku (Id elementu), blok bez uwag");
        }
        if (shot != null) Save(w, Path.ChangeExtension(shot, null) + "_blokada_stacyjna.png");
        Click(w.BsBtns["usun"]); await Settle(w);
        Ok(w.Doc.P.BlokiStacyjne == null, "blok usunięty");

        // Przelicz – konwerter z repozytorium (zob_do_suk.py --tylko-przypiecia); bez Pythona – pominięte
        var wynik = w.PrzeliczGre();
        if (wynik is "brak konwertera" or "brak Pythona 3 (python / py)") Ok(true, $"Przelicz pominięte ({wynik})");
        else
        {
            var st = w.StanGry;
            Ok(wynik == null && st != null && st.Stan(o.Id, ObrMapaGry.Odcinki, odc[1])?.Gra == "t100;iz1" && st.Stan(o.Id, ObrMapaGry.Odcinki, odc[0])?.Stan == ObrStanGry.Mapa,
                $"Przelicz (zob_do_suk.py): przypięcia z mapy w stanie ({wynik ?? "OK"})");
            var p0 = st?.Stan(o.Id, ObrMapaGry.Odcinki, odc[0]); var reszta = o.Odcinki.Select(e => st?.Stan(o.Id, ObrMapaGry.Odcinki, e.Id)?.Post).Where(x => x != null).Distinct().ToList();
            Ok(p0?.Post == "TX" && p0.PostZ == "reczny" && reszta.Contains("TT"), $"Przelicz: posterunek ręczny TX w stanie, pozostałe odcinki z posterunkami ({string.Join(", ", reszta)})");
        }
        Ok(w.UsunPosterunekGry("TX") && w.MapaGry.Posterunki.Count == 1 && w.MapaGry.PosterunekEl(o.Id, ObrMapaGry.Odcinki, odc[0]) == null
           && JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["posterunkiGry"] == null && !w.UsunPosterunekGry("TT"),
            "usunięcie posterunku – przypisania znikają, mapa znów z jednym posterunkiem; ostatniego nie da się usunąć");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }
    }
}
