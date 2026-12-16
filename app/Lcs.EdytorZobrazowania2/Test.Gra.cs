// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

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

        // mapa torów gry (mapa.html + mapa.json) połączona z edytorem: stan zaznaczenia i przypięcie przez lokalny serwer
        var mj = Path.Combine(dir, "mapa.json"); File.WriteAllText(mj, "{\"tory\":[],\"obiekty\":[]}");
        Ok(w.OtworzMapeTorow(mj, przegladarka: false) == null && w.MapaTorowUrl != null, "Mapa torów gry – serwer na localhost");
        if (w.MapaTorowUrl != null)
        {
            using var http = new System.Net.Http.HttpClient { BaseAddress = new Uri(w.MapaTorowUrl) };
            var strona = await http.GetStringAsync("/");
            var stJ = JsonNode.Parse(await http.GetStringAsync("/api/stan"));
            Ok(strona.Contains("/api/przypnij") && strona.Contains("/api/przelicz") && (await http.GetStringAsync("/mapa.json")).Contains("tory")
               && stJ?["mapaGry"]?.GetValue<bool>() == true && stJ["ile"]?.GetValue<int>() == 1 && stJ["wybraneGra"]?[0]?.GetValue<string>() == "t_reczny;iz9",
                "Mapa torów – strona, mapa.json, stan: zaznaczony tor i jego przypięcie");
            var bez = await http.PostAsync("/api/przypnij", new System.Net.Http.StringContent("{\"gra\":\"l1_lc_its1\"}"));
            Ok(bez.StatusCode == System.Net.HttpStatusCode.NotFound, "Mapa torów – przypięcie bez nagłówka X-SUK odrzucone");
            var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, "/api/przypnij") { Content = new System.Net.Http.StringContent("{\"gra\":\"l1_lc_its1\"}") };
            req.Headers.Add("X-SUK", "1");
            var odp = JsonNode.Parse(await (await http.SendAsync(req)).Content.ReadAsStringAsync());
            Ok(odp?["ok"]?.GetValue<bool>() == true && JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["obrazy"][o0.Id]["odcinki"][e0]?.GetValue<string>() == "l1_lc_its1"
               && JsonNode.Parse(await http.GetStringAsync("/api/stan"))?["przypiete"]?["l1_lc_its1"]?.GetValue<string>() == "mapa",
                "Mapa torów – „Przypnij” z mapy zapisuje izolację w mapie gry (jak Łazy Łc na zobrazowaniu Łaz)");
            w.PrzypnijGra("t_reczny;iz9");
            w.ZatrzymajMapeTorow();
        }
        // pola odstępów SBL: izolacja gry każdego pola (mapa „pola”), puste pole w środku zostaje, usunięcie ostatnich – skrócenie listy
        {
            w.MapaGry.UstawPole(o0.Id, "odst_test", 0, "l1_sbl_1"); w.MapaGry.UstawPole(o0.Id, "odst_test", 2, "l1_sbl_3");
            var pl = w.MapaGry.Pola(o0.Id, "odst_test");
            w.MapaGry.UstawPole(o0.Id, "odst_test", 2, null);
            Ok(pl.SequenceEqual(new[] { "l1_sbl_1", "", "l1_sbl_3" }) && w.MapaGry.Pola(o0.Id, "odst_test").SequenceEqual(new[] { "l1_sbl_1" })
               && w.MapaGry.Przypiete(o0.Id).Any(x => x.Rodzaj == ObrMapaGry.PolaSbl && x.Id == "odst_test#0" && x.Gra == "l1_sbl_1"),
                "pola odstępów SBL – izolacje pól w mapie gry, puste pole w środku, usunięcie ostatniego");
            w.MapaGry.UstawPole(o0.Id, "odst_test", 0, null);
            Ok(w.MapaGry.Pola(o0.Id, "odst_test").Count == 0, "pola odstępów SBL – usunięcie wszystkich");
            // autonazwa odcinka z ID gry: bez linii i skrótów posterunków
            var nz = new[] { "l1_lc_itz", "l1_lc_itza", "l1_lc_its1", "l1_it2854", "l1_lc_it3ca", "l154_it_lc_pmi_1", "l154_pmi_itb", "LC_Tbl", "-" }.Select(ObrMapaGry.NazwaOdcinka).ToArray();
            Ok(nz.SequenceEqual(new[] { "JTZ", "JTZa", "JTS1", "it2854", "JT3ca", "JT1", "JTB", null, null }), "nazwa odcinka z gry: " + string.Join(" ", nz.Select(x => x ?? "∅")));
        }
        // nazwa odcinka stacyjnego z gry w opisie odcinka: pusty / z poprzedniego przypięcia – zastąpiony, ręczny zostaje, przycisk – zawsze
        if (w.Obraz.Styl.Zna(ObrSymbole.OpisOdcinka))
        {
            var stary = w.MapaGry.Gra(w.Obraz.Id, ObrMapaGry.Odcinki, e0);
            string opId = null;
            w.Ch("test opis odcinka", q => opId = ObrSymbole.Nowy(q, ObrSymbole.OpisOdcinka, e0, 0.5, 1).Id);
            string Op() => w.Obraz.Elementy.First(x => x.Id == opId).Opisy[0].Tekst;
            w.PrzypnijGra("l1_tt_itz", (ObrMapaGry.Odcinki, new() { e0 })); var t1 = Op();
            w.PrzypnijGra("l1_tt_ity", (ObrMapaGry.Odcinki, new() { e0 })); var t2 = Op();
            w.Ch("test", q => q.Elementy.First(x => x.Id == opId).Opisy[0].Tekst = "Moj");
            w.PrzypnijGra("l1_tt_its1", (ObrMapaGry.Odcinki, new() { e0 })); var t3 = Op();
            w.NazwyOdcinkowZGryPrzycisk(); var t4 = Op();
            Ok(t1 == "JTZ" && t2 == "JTY" && t3 == "Moj" && t4 == "JTS1", $"opis odcinka z gry przy przypięciu: {t1}, {t2}, ręczny {t3}, przycisk {t4}");
            w.Ch("test", q => q.Elementy.RemoveAll(x => x.Id == opId));
            w.PrzypnijGra(stary, (ObrMapaGry.Odcinki, new() { e0 }));
        }
        else Ok(false, "styl testu nie zna opisu odcinka");
        var zw0 =o0.Elementy.FirstOrDefault(x => x.Typ == ObrSymbole.Zwrotnica);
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
        // strzałka przypięta ręcznie do blokady bez wpisu w „blokady” (pulpit Domino – Będzin): na liście typów blokad, typ do wyboru
        var strT = ObrSymbole.Nowy(o0, ObrSymbole.StrzalkaBlokady, o0.Odcinki[^1].Id, 0.9, 1);
        w.MapaGry.Ustaw(o0.Id, ObrMapaGry.Elementy, strT.Id, "b_test_pbl"); w.MapaGry.Zapisz();
        w.RefreshGra(); await Settle(w);
        Ok(All<TextBlock>(w.GraPanel).Any(t => t.Text.StartsWith("b_test_pbl") && t.Text.Contains("typ niewybrany")),
            "Domino: przypięta strzałka bez wpisu blokady – na liście „Blokady liniowe”, typ niewybrany (SBL)");
        o0.Elementy.Remove(strT); w.MapaGry.Ustaw(o0.Id, ObrMapaGry.Elementy, strT.Id, null); w.MapaGry.Zapisz(); w.RefreshGra(); await Settle(w);
        // nakładka na pulpit gry: domyślnie komputerowy, wybór Domino zapisuje „pulpitGry” w mapie, powrót – usuwa wpis
        Ok(w.PulpitGryBox != null && w.MapaGry.PulpitGry == ObrMapaGry.PulpitKomputer
           && (w.PulpitGryBox.SelectedItem as ComboBoxItem)?.Tag as string == ObrMapaGry.PulpitKomputer, "nakładka na pulpit gry – domyślnie komputerowy");
        w.PulpitGryBox.SelectedIndex = 1; await Settle(w);
        Ok(w.MapaGry.PulpitGry == ObrMapaGry.PulpitDomino && File.ReadAllText(w.MapaGry.Plik).Contains("\"pulpitGry\": \"domino\"")
           && (w.PulpitGryBox.SelectedItem as ComboBoxItem)?.Tag as string == ObrMapaGry.PulpitDomino, "nakładka Domino – zapisana w mapie gry, lista po odświeżeniu");
        w.PulpitGryBox.SelectedIndex = 0; await Settle(w);
        Ok(w.MapaGry.PulpitGry == ObrMapaGry.PulpitKomputer && !File.ReadAllText(w.MapaGry.Plik).Contains("pulpitGry"), "nakładka z powrotem na pulpit komputerowy – bez wpisu w mapie");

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

        // „Zapisz jako” pod inną nazwą: mapa gry i stan przypięć idą za zobrazowaniem, zakładka Gra zostaje; nazwa „….zob” bez podwójnego .zob
        Ok(MainWindow.NazwaZob(@"C:\a\LCS Koluszki.zob.zob.json") == @"C:\a\LCS Koluszki.zob.json" && MainWindow.NazwaZob(@"C:\a\X.zob") == @"C:\a\X.zob.json"
           && MainWindow.NazwaZob(@"C:\a\X.json") == @"C:\a\X.zob.json" && MainWindow.NazwaZob(@"C:\a\X") == @"C:\a\X.zob.json", "nazwa zobrazowania bez podwójnego .zob");
        var zobJako = Path.Combine(dir, "kopia_jako.zob.zob.json");
        Ok(w.SaveDoc(false, zobJako) && w.Doc.Path.EndsWith("kopia_jako.zob.json") && File.Exists(Path.Combine(dir, "kopia_jako.simrail.json"))
           && File.Exists(Path.Combine(dir, "kopia_jako.przypiecia_gry.json")) && w.Side.Items.Contains(w.TabGra) && w.MapaGry?.Kod == "TT"
           && w.MapaGry.Plik.EndsWith("kopia_jako.simrail.json") && w.StanGry != null,
            "Zapisz jako – mapa gry i przypięcia obok nowej nazwy, zakładka Gra zostaje");
        Ok(w.OpenPath(zob), "z powrotem zobrazowanie z mapą gry");
        await Settle(w);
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
            // tory z zaznaczonym symbolem zwrotnicy (klik w numer z Shiftem): pole główne nadal – izolacja odcinków, nie zwrotnica
            w.View.Select(Array.Empty<string>(), odc, new[] { zw.Id }); await Settle(w);
            w.GraIdBox.Text = "t_lacz;iz6"; Click(Btn(w.GraPanel, "Przypnij")); await Settle(w);
            m = JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)));
            Ok(odc.All(id => m["obrazy"][o.Id]["odcinki"][id]?.GetValue<string>() == "t_lacz;iz6") && m["obrazy"][o.Id]["elementy"][zw.Id]?.GetValue<string>() == "z_ster5"
               && w.GraElBoxy.ContainsKey(zw.Id), "tory + symbol zwrotnicy – ID izolacji na odcinkach, zwrotnica bez zmian (własne pole)");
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
            // Buduj pulpit SUK – zob_do_suk.py → <stacja>_zob.json (obok zobrazowania; z folderu „edytor” – piętro wyżej)
            Ok(Btn(w.GraPanel, "Buduj pulpit SUK") != null && Btn(w.GraPanel, "Uruchom pulpit") != null, "zakładka Gra – przyciski Buduj pulpit SUK i Uruchom pulpit");
            var pulpit = MainWindow.PulpitDla(zob);
            var bud = w.BudujPulpit();
            Ok(bud == null && File.Exists(pulpit) && JsonNode.Parse(File.ReadAllText(pulpit)) is { } pj && pj["nodes"] is JsonObject { Count: > 0 } && pj["switches"] != null,
                $"Buduj pulpit SUK: {Path.GetFileName(pulpit)} ({bud ?? "OK"})");
            Ok(MainWindow.PulpitDla(@"C:\s\X\edytor\X.zob.json") == @"C:\s\X\X_zob.json" && MainWindow.PulpitDla(@"C:\s\B\B.zob.json") == @"C:\s\B\B_zob.json",
                "pulpit SUK: z folderu edytor – piętro wyżej, inaczej obok zobrazowania");
        }
        // Pusta stacja SimRail – pusty UT, zobrazowanie, pusta mapa gry; drugi raz – nie nadpisuje
        {
            var zobP = Path.Combine(dir, "pusta", "edytor", "Pusta_Wola.zob.json");
            var r = w.NowaPustaStacja(zobP, "Pusta Wola", "pw");
            Ok(r == null && File.Exists(zobP) && File.Exists(Path.Combine(dir, "pusta", "edytor", "Pusta_Wola.ut.json")) && w.Doc.Path == zobP
               && w.MapaGry?.Kod == "PW" && w.MapaGry.Posterunek == "Pusta Wola" && w.Side.SelectedItem == w.TabGra && w.Obraz != null,
                $"Pusta stacja SimRail: zobrazowanie, pusty UT, mapa gry PW, zakładka Gra ({r ?? "OK"})");
            Ok(w.NowaPustaStacja(zobP, "Inna", "XX") == "już jest", "Pusta stacja drugi raz – zobrazowanie nie nadpisane");
            Ok(w.OpenPath(zob), "powrót do zobrazowania testu"); await Settle(w);
        }
        // Z .ebis – tylko gdy podano plik pulpitu gry (SUK_TEST_EBIS; plików gry nie ma w repozytorium)
        if (Environment.GetEnvironmentVariable("SUK_TEST_EBIS") is { Length: > 0 } ebis && File.Exists(ebis))
        {
            var zobE = Path.Combine(dir, "ebis", "edytor", "S.zob.json");
            var r = w.NowaStacjaZEbis(ebis, zobE);
            Ok(r == null && File.Exists(zobE) && File.Exists(ObrMapaGry.PlikDla(zobE)) && File.Exists(Path.Combine(dir, "ebis", "edytor", "S.ut.json")) && w.Doc.Path == zobE && w.StanGry != null,
                $"Z .ebis: zobrazowanie, mapa gry, pusty UT, przypięcia przeliczone ({r ?? "OK"}; {w.Obraz?.Elementy.Count} elementów)");
            Ok(w.OstatnieZEbis.Count >= 1 && w.OstatnieZEbis.Distinct(StringComparer.OrdinalIgnoreCase).Count() == w.OstatnieZEbis.Count
               && w.OstatnieZEbis.All(z => File.Exists(z) && File.Exists(ObrMapaGry.PlikDla(z)) && File.Exists(z[..^".zob.json".Length] + ".ut.json")),
                $"Z .ebis: każdy ekran pliku jako osobne zobrazowanie ({string.Join(", ", w.OstatnieZEbis.Select(Path.GetFileName))})");
            if (shot != null) { w.View.Fit(); await Settle(w); Save(w, Path.ChangeExtension(shot, null) + "_ebis.png"); }
            Ok(w.BudujPulpit() == null && File.Exists(Path.Combine(dir, "ebis", "S_zob.json")), "Z .ebis → Buduj pulpit SUK: S_zob.json");
            Ok(w.NowaStacjaZEbis(ebis, zobE) == null && w.Doc.Path.EndsWith("S_z_gry_nowy.zob.json"), "Z .ebis drugi raz – zobrazowanie nie nadpisane, wersja z gry obok");
            {
                // wybór ekranów – wczytany tylko ostatni ekran pliku (okno wyboru pomija się podaniem numerów)
                var nEkr = w.OstatnieZEbis.Count; var zobW = Path.Combine(dir, "ebis_wybor", "W.zob.json");
                var rw = w.NowaStacjaZEbis(ebis, zobW, new[] { nEkr - 1 });
                Ok(rw == null && w.OstatnieZEbis.Count == 1 && File.Exists(zobW) && w.Doc.Path == zobW,
                    $"Z .ebis z wyborem ekranu – tylko ekran {nEkr} z {nEkr} ({rw ?? "OK"})");
                Ok(w.NowaStacjaZEbis(ebis, Path.Combine(dir, "ebis_wybor", "N.zob.json"), Array.Empty<int>()) == "nie wybrano ekranu", "Z .ebis bez wybranego ekranu – nic nie zapisano");
            }
            Ok(w.OpenPath(zob), "powrót do zobrazowania testu");
            await Settle(w);
        }
        Ok(w.UsunPosterunekGry("TX") && w.MapaGry.Posterunki.Count == 1 && w.MapaGry.PosterunekEl(o.Id, ObrMapaGry.Odcinki, odc[0]) == null
           && JsonNode.Parse(File.ReadAllText(ObrMapaGry.PlikDla(zob)))["posterunkiGry"] == null && !w.UsunPosterunekGry("TT"),
            "usunięcie posterunku – przypisania znikają, mapa znów z jednym posterunkiem; ostatniego nie da się usunąć");
        if (shot != null) { w.View.Fit(); await Settle(w); Save(w, shot); }
    }
}
