// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace Lcs.Jzh;

/// <summary>
/// Łącze z grą SimRail przez mod MelonLoadera „SimRailMost” (protokół „simrail-most” v1, datagramy JSON po UDP) –
/// ten sam, którego używa pulpit LCS (<c>LcsWidzew/SimRail/SimRailOdbiornik.cs</c>): stany obiektów posterunku na porcie
/// 47130 („stan” – migawka, „zmiana” – zajęcie / zwolnienie, „odp” – odpowiedź na polecenie), polecenia na porcie 47131
/// (IndividualOrder, RouteOrder, RouteSpecial). Pulpit JZH bierze tylko to, czego potrzebuje: zajętość, położenie zwrotnic,
/// sygnał w grze.
/// </summary>
public sealed class MostGry : IDisposable
{
    public const int PortStanow = 47130, PortPolecen = 47131;

    /// <summary>Obiekt gry. Pn – RouteState (bity), Lb – LineBlockState blokady liniowej (bity); −1 gdy mod ich nie podał.</summary>
    public sealed record Obiekt(string Nazwa, string Rodzaj, bool Zajety, string Zwrotnica, string Basic, string Przebieg, int Pn, string Pociagi, string Stacja, int Lb = -1);

    readonly object blokada = new();
    readonly Dictionary<string, Obiekt> obiekty = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentDictionary<long, TaskCompletionSource<(bool, string)>> odpowiedzi = new();
    UdpClient udp, nadawca;
    Thread watek;
    volatile bool praca;
    long nr = DateTime.UtcNow.Ticks / 10_000;
    readonly int portPolecen;

    public long Pakiety { get; private set; }
    public long Bledy { get; private set; }
    public string OstatniBlad { get; private set; } = "";
    public DateTime OstatniPakiet { get; private set; } = DateTime.MinValue;
    public string Stacja { get; private set; } = "";
    public bool Dziala => praca;

    public MostGry(int portPolecen = PortPolecen) { this.portPolecen = portPolecen; }

    /// <summary>Nasłuch stanów. Wyjątek, gdy port zajęty (np. otwarty pulpit LCS z oknem SimRail).</summary>
    public void Start(int port = PortStanow)
    {
        Stop();
        udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
        praca = true;
        watek = new Thread(Petla) { IsBackground = true, Name = "MostGry JZH" };
        watek.Start();
    }

    public void Stop()
    {
        praca = false;
        try { udp?.Dispose(); } catch { }
        udp = null;
        watek = null;
    }

    public void Dispose() { Stop(); try { nadawca?.Dispose(); } catch { } nadawca = null; }

    void Petla()
    {
        var u = udp;
        while (praca && u != null)
        {
            try
            {
                IPEndPoint od = null;
                Przyjmij(u.Receive(ref od));
            }
            catch (SocketException) { if (!praca) break; }
            catch (ObjectDisposedException) { break; }
            catch (Exception ex) { lock (blokada) { Bledy++; OstatniBlad = ex.Message; } }
        }
    }

    /// <summary>Jeden datagram moda (publiczne dla testów).</summary>
    public void Przyjmij(byte[] dane)
    {
        using var doc = JsonDocument.Parse(dane);
        var k = doc.RootElement;
        if (Liczba(k, "v") != 1) throw new InvalidDataException("nieznana wersja protokołu");
        var typ = Tekst(k, "typ");
        if (typ == "odp")
        {
            long id = k.TryGetProperty("id", out var iv) && iv.TryGetInt64(out var ii) ? ii : 0;
            if (odpowiedzi.TryRemove(id, out var tcs)) tcs.TrySetResult((Logiczna(k, "ok"), Tekst(k, "msg")));
            return;
        }
        lock (blokada)
        {
            Pakiety++;
            OstatniPakiet = DateTime.Now;
            var st = Tekst(k, "stacja");
            if (typ == "stan")
            {
                if (st.Length > 0) Stacja = st;
                if (k.TryGetProperty("obiekty", out var lista) && lista.ValueKind == JsonValueKind.Array)
                    foreach (var o in lista.EnumerateArray())
                    {
                        var n = Tekst(o, "n");
                        if (n.Length == 0) continue;
                        obiekty[n] = new Obiekt(n, Tekst(o, "r"), Logiczna(o, "z"), Tekst(o, "zw"), Tekst(o, "b"), Tekst(o, "p"), Liczba(o, "pn"), Tekst(o, "po"), Tekst(o, "st"), Liczba(o, "lb"));
                    }
            }
            else if (typ == "zmiana")
            {
                var n = Tekst(k, "n");
                if (n.Length == 0) return;
                bool z = Logiczna(k, "z");
                var po = Tekst(k, "po");
                obiekty[n] = obiekty.TryGetValue(n, out var stary)
                    ? stary with { Zajety = z, Pociagi = po.Length > 0 || !z ? po : stary.Pociagi }
                    : new Obiekt(n, Tekst(k, "r"), z, "", "", "", -1, po, st);
            }
            // „historia” i inne – pulpit JZH ich nie używa
        }
    }

    /// <summary>Stan obiektu gry; null – gra go nie podała.</summary>
    public Obiekt this[string nazwa]
    {
        get { if (string.IsNullOrEmpty(nazwa)) return null; lock (blokada) return obiekty.TryGetValue(nazwa, out var o) ? o : null; }
    }

    /// <summary>Nazwy wszystkich obiektów odebranych z gry (do propozycji przypisania).</summary>
    public List<string> Nazwy() { lock (blokada) return obiekty.Keys.OrderBy(n => n, StringComparer.Ordinal).ToList(); }

    /// <summary>Kopia wszystkich obiektów odebranych z gry.</summary>
    public List<Obiekt> Obiekty() { lock (blokada) return obiekty.Values.OrderBy(o => o.Nazwa, StringComparer.Ordinal).ToList(); }

    // ───────── polecenia ─────────

    public Task<(bool Ok, string Msg)> Pojedyncze(string nazwa, string order)
        => Wyslij(new() { ["kod"] = "IndividualOrder", ["nazwa"] = nazwa, ["order"] = order });

    /// <summary>Polecenie dwuetapowe (mod ≥ 0.9.4): <paramref name="order"/> od razu, <paramref name="potem"/> po <paramref name="zwloka"/> s.</summary>
    public Task<(bool Ok, string Msg)> Pojedyncze(string nazwa, string order, string potem, double zwloka)
        => Wyslij(new() { ["kod"] = "IndividualOrder", ["nazwa"] = nazwa, ["order"] = order, ["potem"] = potem, ["zwloka"] = zwloka });

    /// <summary>Przebieg (RouteOrder): rodzaj „P” / „M”, zwrotnice jako „z_Zw_1=Plus” (wybór wariantu z katalogu przebiegów gry).</summary>
    public Task<(bool Ok, string Msg)> Przebieg(string start, string koniec, string rodzaj, IEnumerable<string> zwrotnice)
        => Wyslij(new() { ["kod"] = "RouteOrder", ["start"] = start, ["koniec"] = koniec ?? "", ["rodzaj"] = rodzaj, ["zwrotnice"] = zwrotnice.ToList(), ["wariant"] = "" });

    /// <summary>Polecenie przebiegowe (RouteSpecial), np. ForceRelease / ForceReleaseShuntingRoute.</summary>
    public Task<(bool Ok, string Msg)> SpecjalnePrzebiegu(string start, string koniec, string rodzaj, string order)
        => Wyslij(new() { ["kod"] = "RouteSpecial", ["start"] = start, ["koniec"] = koniec ?? "", ["rodzaj"] = rodzaj ?? "", ["order"] = order });

    async Task<(bool Ok, string Msg)> Wyslij(Dictionary<string, object> pola)
    {
        var id = Interlocked.Increment(ref nr);
        var tcs = new TaskCompletionSource<(bool, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
        odpowiedzi[id] = tcs;
        pola["v"] = 1; pola["typ"] = "polecenie"; pola["id"] = id;
        var json = JsonSerializer.SerializeToUtf8Bytes(pola);
        try
        {
            nadawca ??= new UdpClient();
            await nadawca.SendAsync(json, json.Length, new IPEndPoint(IPAddress.Loopback, portPolecen));
        }
        catch (Exception ex) { odpowiedzi.TryRemove(id, out _); return (false, "nie można wysłać do gry: " + ex.Message); }
        if (!praca) { odpowiedzi.TryRemove(id, out _); return (false, "odbiór stanów z gry wyłączony – brak potwierdzenia"); }
        var gotowe = await Task.WhenAny(tcs.Task, Task.Delay(3000));
        if (gotowe == tcs.Task) return tcs.Task.Result;
        odpowiedzi.TryRemove(id, out _);
        return (false, "gra nie potwierdziła polecenia (mod SimRailMost uruchomiony?)");
    }

    static string Tekst(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    static bool Logiczna(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.True;
    static int Liczba(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : -1;
}
