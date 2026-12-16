// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Mapa torów gry (<c>tools\simrail\mapa.html</c> + <c>mapa.json</c> z sceneria / izolacji SimRail) połączona z edytorem: edytor uruchamia
/// lokalny serwer (tylko localhost), podaje stronę i plik mapy, a strona pyta o zaznaczenie w edytorze (<c>/api/stan</c>) i przypina
/// kliknięty na mapie obiekt gry (izolacja, tor, zwrotnica, semafor) do zaznaczonych elementów / odcinków (<c>/api/przypnij</c>) –
/// tak samo jak „Przypnij” w zakładce Gra (zapis od razu w <c>&lt;układ&gt;.simrail.json</c>). Przydatne dla obiektów sąsiednich
/// posterunków na jednym rysunku (np. Łazy Łc na zobrazowaniu Łaz), których nie ma w pulpicie gry.
/// </summary>
public partial class MainWindow
{
    HttpListener mapaSerwer;
    string mapaHtml, mapaJson, mapaHost;
    /// <summary>Adres mapy torów (null – serwer nie działa) – dla testu i komunikatów.</summary>
    public string MapaTorowUrl { get; private set; }

    static string ZapamietanaMapaPlik => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "mapa_gry.txt");

    /// <summary>Plik mapa.json: SUK_MAPA_GRY, ostatnio wybrany, obok mapa.html, Pobrane. null – nie znaleziono.</summary>
    static string ZnajdzMapeTorow(string html)
    {
        if (Environment.GetEnvironmentVariable("SUK_MAPA_GRY") is { Length: > 0 } env && File.Exists(env)) return env;
        try { if (File.Exists(ZapamietanaMapaPlik) && File.ReadAllText(ZapamietanaMapaPlik).Trim() is { Length: > 0 } z && File.Exists(z)) return z; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        var kand = new List<string>();
        if (html != null) kand.Add(Path.Combine(Path.GetDirectoryName(html)!, "mapa.json"));
        kand.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "mapa.json"));
        return kand.FirstOrDefault(File.Exists);
    }

    static void ZapamietajMapeTorow(string p)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(ZapamietanaMapaPlik)!); File.WriteAllText(ZapamietanaMapaPlik, p); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// „Mapa torów gry”: serwer mapy (jeśli nie działa) i strona w przeglądarce. <paramref name="json"/> – plik mapy (null – szukany,
    /// a gdy nie ma – wybór pliku). <paramref name="wybierz"/> – zawsze pytaj o plik. null – OK, inaczej opis błędu.
    /// </summary>
    public string OtworzMapeTorow(string json = null, bool wybierz = false, bool przegladarka = true)
    {
        var html = SkryptNarzedzia("mapa.html");
        if (html == null) { Message("Mapa torów: nie znaleziono mapa.html (tools\\simrail)"); return "brak mapa.html"; }
        json ??= wybierz ? null : ZnajdzMapeTorow(html);
        if (json == null)
        {
            var d = new OpenFileDialog { Title = "Plik mapy torów gry (mapa.json)", Filter = "Mapa torów (mapa.json)|*.json", FileName = "mapa.json" };
            if (d.ShowDialog(this) != true) return "anulowano";
            json = d.FileName;
        }
        if (!File.Exists(json)) { Message("Mapa torów: brak pliku " + json); return "brak pliku"; }
        ZapamietajMapeTorow(json);
        mapaHtml = html; mapaJson = json;
        if (mapaSerwer == null)
        {
            for (int port = 47815; port < 47835 && mapaSerwer == null; port++)
            {
                var l = new HttpListener();
                l.Prefixes.Add($"http://localhost:{port}/");
                try { l.Start(); mapaSerwer = l; mapaHost = $"localhost:{port}"; MapaTorowUrl = $"http://localhost:{port}/"; }
                catch (HttpListenerException) { l.Close(); }
            }
            if (mapaSerwer == null) { Message("Mapa torów: nie udało się uruchomić serwera (porty 47815–47834 zajęte)"); return "brak portu"; }
            Closed += (s, e) => ZatrzymajMapeTorow();
            _ = SluchajMapy(mapaSerwer);
        }
        if (przegladarka)
            try { Process.Start(new ProcessStartInfo(MapaTorowUrl) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Message("Mapa torów: otwórz w przeglądarce " + MapaTorowUrl); return null; }
        Message($"Mapa torów: {MapaTorowUrl} ({Path.GetFileName(json)}) – kliknij na mapie izolację, tor albo semafor i „Przypnij” do zaznaczonego tutaj");
        return null;
    }

    public void ZatrzymajMapeTorow()
    {
        try { mapaSerwer?.Close(); } catch (ObjectDisposedException) { }
        mapaSerwer = null; MapaTorowUrl = null;
    }

    async Task SluchajMapy(HttpListener l)
    {
        while (l.IsListening)
        {
            HttpListenerContext c;
            try { c = await l.GetContextAsync(); }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException) { return; }
            _ = Task.Run(() => ObsluzMape(c));
        }
    }

    void ObsluzMape(HttpListenerContext c)
    {
        var req = c.Request; var res = c.Response;
        try
        {
            // tylko strona z tego serwera: Host (przeciw podszyciu nazwy) i Origin, jeśli jest
            var origin = req.Headers["Origin"];
            if (!string.Equals(req.Headers["Host"], mapaHost, StringComparison.OrdinalIgnoreCase) || (origin != null && origin != "http://" + mapaHost))
            { res.StatusCode = 403; return; }
            var sciezka = req.Url?.AbsolutePath ?? "/";
            if (req.HttpMethod == "GET" && sciezka is "/" or "/mapa.html") WyslijPlik(res, mapaHtml, "text/html; charset=utf-8");
            else if (req.HttpMethod == "GET" && sciezka == "/mapa.json") WyslijPlik(res, mapaJson, "application/json");
            else if (req.HttpMethod == "GET" && sciezka == "/api/stan") WyslijJson(res, Dispatcher.Invoke(StanDlaMapy));
            // nagłówek X-SUK: żądanie z innej strony wymagałoby zgody CORS, której serwer nie daje
            else if (req.HttpMethod == "POST" && sciezka == "/api/przypnij" && req.Headers["X-SUK"] == "1")
            {
                string gra;
                using (var r = new StreamReader(req.InputStream, Encoding.UTF8)) gra = JsonNode.Parse(r.ReadToEnd())?["gra"]?.GetValue<string>();
                WyslijJson(res, Dispatcher.Invoke(() => PrzypnijZMapy(gra)));
            }
            else if (req.HttpMethod == "POST" && sciezka == "/api/pole" && req.Headers["X-SUK"] == "1")
            {
                int i;
                using (var r = new StreamReader(req.InputStream, Encoding.UTF8)) i = JsonNode.Parse(r.ReadToEnd())?["pole"]?.GetValue<int>() ?? 0;
                Dispatcher.Invoke(() => UstawPoleMapy(i));
                WyslijJson(res, Dispatcher.Invoke(StanDlaMapy));
            }
            else if (req.HttpMethod == "POST" && sciezka == "/api/przelicz" && req.Headers["X-SUK"] == "1")
                WyslijJson(res, Dispatcher.Invoke(PrzeliczZMapy));
            else res.StatusCode = 404;
        }
        catch (Exception ex) when (ex is HttpListenerException or IOException or ObjectDisposedException or InvalidOperationException
                                      or JsonException or OperationCanceledException or UnauthorizedAccessException)
        { try { res.StatusCode = 500; } catch (Exception e2) when (e2 is InvalidOperationException or ObjectDisposedException) { } }
        finally { try { res.Close(); } catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException) { } }
    }

    static void WyslijPlik(HttpListenerResponse res, string plik, string typ)
    {
        if (plik == null || !File.Exists(plik)) { res.StatusCode = 404; return; }
        res.ContentType = typ;
        res.Headers["Cache-Control"] = "no-cache";
        using var f = File.OpenRead(plik);
        res.ContentLength64 = f.Length;
        f.CopyTo(res.OutputStream);
    }

    static void WyslijJson(HttpListenerResponse res, JsonNode j)
    {
        var b = Encoding.UTF8.GetBytes(j.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        res.ContentType = "application/json; charset=utf-8";
        res.Headers["Cache-Control"] = "no-store";
        res.ContentLength64 = b.Length;
        res.OutputStream.Write(b);
    }

    /// <summary>Stan dla mapy: zobrazowanie, zaznaczenie i jego przypięcia, wszystkie obiekty gry przypięte na obrazie (gra → mapa / wyliczone).</summary>
    public JsonObject StanDlaMapy()
    {
        var o = Obraz;
        var j = new JsonObject
        {
            ["plik"] = Doc?.Path is { } p ? Path.GetFileName(p) : null, ["obraz"] = o?.Nazwa,
            ["mapaGry"] = MapaGry != null, ["posterunek"] = MapaGry?.Posterunek,
        };
        if (MapaGry == null || o == null) return j;
        var prz = new JsonObject();
        if (StanGry != null) foreach (var (_, _, q) in StanGry.Obrazu(o.Id)) if (q.Gra != null) prz[q.Gra] = "wyliczone";
        foreach (var (_, _, g) in MapaGry.Przypiete(o.Id)) if (g != ObrMapaGry.Bez) prz[g] = "mapa";
        j["przypiete"] = prz;
        // odstępy SBL: pola po kolei od stacji, izolacja każdego, pole docelowe przypinania z mapy
        if (WybraneOdstepy() is { } od)
        {
            var l = MapaGry.Pola(o.Id, od.Id); int n = LiczbaPol(o, od), cel = PoleCel(od);
            j["ile"] = 1; j["typ"] = "pola"; j["opis"] = $"odstępy SBL, {OpisPola(od, cel)}";
            j["pole"] = cel;
            j["pola"] = new JsonArray(Enumerable.Range(0, n).Select(i => (JsonNode)new JsonObject { ["opis"] = OpisPola(od, i), ["gra"] = i < l.Count ? l[i] : "" }).ToArray());
            j["wybraneGra"] = new JsonArray(l.Where(x => x.Length > 0).Distinct().Select(x => (JsonNode)JsonValue.Create(x)).ToArray());
            return j;
        }
        var (rodzaj, ids) = WybraneGra();
        j["ile"] = ids.Count;
        j["opis"] = ids.Count == 0 ? null : ids.Count == 1 ? OpisGra(rodzaj, ids[0]) : $"{ids.Count} odcinków toru";
        // rodzaj obiektu gry zaznaczenia: blk (strzałka blokady), syg (semafor, tarcza, powtórzenie stanu…), zwr, wyk, tor – mapa podpowiada pasujące
        j["typ"] = ids.Count == 0 ? null : rodzaj == ObrMapaGry.Odcinki ? "tor"
                 : o.Elementy.FirstOrDefault(x => x.Id == ids[0]) is { } el ? ObrMapaGry.RodzajElementu(el.Typ) : null;
        var wg = new JsonArray();
        foreach (var id in ids)
            if ((MapaGry.Gra(o.Id, rodzaj, id) ?? StanGry?.Stan(o.Id, rodzaj, id)?.Gra) is { } g && g != ObrMapaGry.Bez && !wg.Any(x => x?.GetValue<string>() == g)) wg.Add(g);
        j["wybraneGra"] = wg;
        return j;
    }

    /// <summary>„Przelicz cały pulpit” z mapy torów – całe zobrazowanie (wszystkie obrazy): zapis, przypięcia, podział odcinków, pulpit SUK.</summary>
    public JsonObject PrzeliczZMapy()
    {
        if (MapaGry == null) return new() { ["ok"] = false, ["komunikat"] = "Zobrazowanie bez mapy gry (.simrail.json) – nie ma czego przeliczać" };
        var w = PrzeliczCalyPulpit();
        return new() { ["ok"] = w == null, ["komunikat"] = w == null ? stMsg.Text : "Przelicz cały pulpit: " + w };
    }

    /// <summary>Przypięcie z mapy torów: obiekt gry → zaznaczone w edytorze (jak „Przypnij” w zakładce Gra).</summary>
    public JsonObject PrzypnijZMapy(string gra)
    {
        JsonObject Odp(bool ok, string k) => new() { ["ok"] = ok, ["komunikat"] = k };
        if (MapaGry == null) return Odp(false, "Zobrazowanie bez mapy gry (.simrail.json) – w edytorze: zakładka Gra / „Utwórz mapę gry…”");
        if (string.IsNullOrWhiteSpace(gra)) return Odp(false, "Brak ID obiektu gry");
        // odstępy SBL: do pola docelowego, potem następne pole
        if (WybraneOdstepy() is { } od)
        {
            int cel = PoleCel(od);
            if (!PrzypnijPole(od, cel, gra)) return Odp(false, stMsg.Text);
            var k = stMsg.Text;
            if (cel + 1 < LiczbaPol(Obraz, od)) UstawPoleMapy(cel + 1);
            return Odp(true, k);
        }
        var sel = WybraneGra();
        if (sel.Ids.Count == 0) return Odp(false, "Zaznacz w edytorze element (semafor, zwrotnica…) albo odcinki toru");
        var ok = PrzypnijGra(gra.Trim(), sel);
        return Odp(ok, stMsg.Text);
    }
}
