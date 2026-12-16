// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace Lcs.Powtarzacz;

/// <summary>
/// Odbiór stanu przejazdów od moda SimRailMost (≥ 0.12, PowtarzaczUdp.cs): UDP 127.0.0.1:47134, datagramy
/// {"v":1,"typ":"przejazdy","posterunek":"…","seria":5,"czesc":0,"czesci":4,"p":[…]}. Wątek tła; okno pobiera <see cref="Migawka"/>.
/// Mod wysyła na jeden port, a stanu potrzebują dwa programy (Powtarzacz i Manipulator – wspólny kod): pierwszy otwarty zajmuje port
/// i przekazuje datagramy na następny (47135), drugi słucha tam, a po zamknięciu pierwszego przejmuje port moda.
/// </summary>
public sealed class Odbiornik : IDisposable
{
    UdpClient _udp;
    readonly UdpClient _przekaz = new();   // osobne gniazdo: błąd „nikt nie słucha” nie może trafić do odbioru
    readonly Thread _watek;
    readonly ConcurrentDictionary<string, Przejazd> _stan = new(StringComparer.OrdinalIgnoreCase);
    volatile bool _koniec, _zapasowy;
    public string Blad { get; private set; }
    public string Posterunek { get; private set; } = "";
    public DateTime Ostatni { get; private set; } = DateTime.MinValue;
    public int Port { get; }
    /// <summary>Port moda ma drugi program – stan przychodzi od niego.</summary>
    public bool PrzezDrugiProgram => _zapasowy;

    public Odbiornik(int port)
    {
        Port = port;
        try
        {
            try { _udp = Otworz(port); }
            catch (SocketException) { _udp = Otworz(port + 1); _zapasowy = true; }
            _watek = new Thread(Petla) { IsBackground = true, Name = "Stan przejazdów UDP" };
            _watek.Start();
        }
        catch (Exception ex) { Blad = $"Nie można otworzyć portu UDP {port}: {ex.Message}"; }
    }

    static UdpClient Otworz(int port)
    {
        var u = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
        u.Client.ReceiveTimeout = 2000;
        return u;
    }

    void PrzejmijPort()
    {
        try
        {
            var u = Otworz(Port);
            var stary = _udp; _udp = u; _zapasowy = false;
            stary.Close();
        }
        catch (SocketException) { /* pierwszy program nadal działa */ }
    }

    void Petla()
    {
        var ep = new IPEndPoint(IPAddress.Any, 0);
        while (!_koniec)
        {
            try
            {
                var dane = _udp.Receive(ref ep);
                if (!_zapasowy) try { _przekaz.Send(dane, dane.Length, new IPEndPoint(IPAddress.Loopback, Port + 1)); } catch { }
                using var doc = JsonDocument.Parse(dane);
                var r = doc.RootElement;
                if (!r.TryGetProperty("typ", out var typ) || typ.GetString() != "przejazdy") continue;
                if (r.TryGetProperty("posterunek", out var po) && po.GetString() is string s) Posterunek = s;
                if (r.TryGetProperty("p", out var lista) && lista.ValueKind == JsonValueKind.Array)
                    foreach (var e in lista.EnumerateArray())
                    {
                        var p = Przejazd.ZJson(e);
                        if (p.Nazwa.Length > 0) _stan[p.Nazwa] = p;
                    }
                Ostatni = DateTime.Now;
            }
            catch (SocketException) when (_koniec) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut) { if (_zapasowy) PrzejmijPort(); }
            catch { /* uszkodzony datagram albo reset gniazda – dalej */ }
        }
    }

    public List<Przejazd> Migawka() => _stan.Values.ToList();

    public void Dispose() { _koniec = true; try { _udp?.Close(); } catch { } try { _przekaz.Close(); } catch { } }
}
