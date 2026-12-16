// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using NetMQ;
using NetMQ.Sockets;

namespace Lcs.Jzh;

/// <summary>
/// Zwalnianie odcinkowe w grze: typ nastawnicy posterunku ustawiany wprost w serwerze zależności SRK własnego serwera
/// (SimRailLAN <c>SrkAdres</c> albo PortSrk w grze jednoosobowej – TCP 51528), tą samą ramką, której używa pulpit LCS
/// (<c>LcsWidzew/SimRail/SrkKlient.cs</c>): <c>[03][02][12][posterunek][01 SetInterlockType][int64 nr][typ]</c>.
/// Oficjalne serwery gry nie wystawiają SRK klientom – tam ta droga nie istnieje. Opis: PLAN_JZH111.md.
/// </summary>
public static class TypSrk
{
    public const string DomyslnyAdres = "tcp://127.0.0.1:51528";
    /// <summary>Typ, który wysyła pulpit Domino gry (cały przebieg zwalniany naraz).</summary>
    public const string Domino = "PulpitKostkowy";
    /// <summary>InterlockType.PulpitKostkowy z RozwiązywanieBlokowe (16) zamiast RozwiązywaniePrzebiegowe (1); reszta cech bez zmian.</summary>
    public const long PulpitKostkowy = 13995180295685;
    public static readonly string Odcinkowe = (PulpitKostkowy - 1 + 16).ToString();

    static string PlikAdresu => Path.Combine(AppContext.BaseDirectory, "srk_adres.txt");
    public static string ZapamietanyAdres()
    {
        try { if (File.Exists(PlikAdresu) && File.ReadAllText(PlikAdresu).Trim() is { Length: > 0 } a) return a; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return DomyslnyAdres;
    }
    public static void Zapamietaj(string adres)
    {
        try { File.WriteAllText(PlikAdresu, adres); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>„192.168.1.5” → „tcp://192.168.1.5:51528”.</summary>
    public static string PelnyAdres(string adres)
    {
        var a = (adres ?? "").Trim();
        if (a.Length == 0) return DomyslnyAdres;
        if (!a.StartsWith("tcp://", StringComparison.OrdinalIgnoreCase)) a = "tcp://" + a;
        return a[6..].Contains(':') ? a : a + ":51528";
    }

    /// <summary>Połączenie, powitanie, polecenie i czekanie na wynik (kod 26: 2 przyjęte, potem 1 wykonane / 0 odrzucone). Blokuje – wołać poza wątkiem okna.</summary>
    public static (bool Ok, string Msg) Ustaw(string adres, string posterunek, string typ, double limit = 8)
    {
        if (string.IsNullOrWhiteSpace(posterunek)) return (false, "nie wiadomo, który posterunek");
        try
        {
            using var s = new DealerSocket();
            s.Options.Linger = TimeSpan.Zero;
            s.Connect(PelnyAdres(adres));
            s.SendMultipartMessage(Wiad(B(0), B(2), Tekst("127.0.0.1"), Tekst("JZH" + Environment.ProcessId), B(0)));
            long nr = DateTime.UtcNow.Ticks;
            bool powitany = false, przyjete = false;
            var zegar = Stopwatch.StartNew();
            var m = new NetMQMessage();
            while (zegar.Elapsed.TotalSeconds < limit)
            {
                if (!s.TryReceiveMultipartMessage(TimeSpan.FromMilliseconds(100), ref m)) continue;
                if (m.FrameCount > 0 && m[0].BufferSize == 1)
                    switch (m[0].Buffer[0])
                    {
                        case 1 when !powitany:
                            powitany = true;
                            s.SendMultipartMessage(Wiad(B(3), B(2), B(0x12), Tekst(posterunek), B(1), Int64(nr), Tekst(typ)));
                            break;
                        case 6 when m.FrameCount > 1:
                            s.SendMultipartMessage(Wiad(B(6), B(1), m[m.FrameCount - 1].ToByteArray()));
                            break;
                        case 7: return (false, "serwer SRK odmówił połączenia");
                        case 26:
                            long id = 0; int st = -1;
                            for (int i = 1; i < m.FrameCount; i++)
                                if (m[i].BufferSize == 8) id = BinaryPrimitives.ReadInt64BigEndian(m[i].ToByteArray());
                                else if (m[i].BufferSize == 4) st = BinaryPrimitives.ReadInt32BigEndian(m[i].ToByteArray());
                                else if (m[i].BufferSize == 1) st = m[i].Buffer[0];
                            if (id != nr) break;
                            if (st == 1) return (true, "wykonane");
                            if (st == 0) return (false, "serwer SRK odrzucił polecenie");
                            if (st == 2) przyjete = true;
                            break;
                    }
                m = new NetMQMessage();
            }
            return przyjete ? (true, "przyjęte, bez potwierdzenia wykonania")
                 : powitany ? (false, "serwer SRK nie potwierdził polecenia")
                 : (false, $"brak odpowiedzi serwera SRK {PelnyAdres(adres)}");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    static NetMQMessage Wiad(params byte[][] ramki) { var m = new NetMQMessage(); foreach (var r in ramki) m.Append(r); return m; }
    static byte[] B(byte b) => new[] { b };
    static byte[] Tekst(string s) => Encoding.UTF8.GetBytes(s);
    static byte[] Int64(long v) { var b = new byte[8]; BinaryPrimitives.WriteInt64BigEndian(b, v); return b; }

    /// <summary>Próba na udawanym serwerze SRK: ramki polecenia, przyjęcie, odrzucenie i brak odpowiedzi.</summary>
    internal static void Test(Action<bool, string> spr)
    {
        spr((long.Parse(Odcinkowe) & 1) == 0 && (long.Parse(Odcinkowe) & 16) != 0 && (long.Parse(Odcinkowe) ^ PulpitKostkowy) == 17,
            "typ nastawnicy: zwalnianie blokowe zamiast przebiegowego, reszta cech Domino bez zmian");
        foreach (byte wynik in new byte[] { 1, 0 })
        {
            using var r = new RouterSocket();
            int port = r.BindRandomPort("tcp://127.0.0.1");
            var t = Task.Run(() => Ustaw($"127.0.0.1:{port}", "Posterunek Próbny", Odcinkowe, 5));
            var m = new NetMQMessage();
            NetMQMessage pol = null;
            if (r.TryReceiveMultipartMessage(TimeSpan.FromSeconds(3), ref m) && m[1].Buffer[0] == 0)
            {
                var kto = m[0].ToByteArray();
                r.SendMultipartMessage(Wiad(kto, B(1)));
                m = new NetMQMessage();
                if (r.TryReceiveMultipartMessage(TimeSpan.FromSeconds(3), ref m))
                {
                    pol = m;
                    foreach (var st in new byte[] { 2, wynik }) r.SendMultipartMessage(Wiad(kto, B(26), B(st), m[6].ToByteArray()));
                }
            }
            var w = t.Result;
            spr(pol is { FrameCount: 8 } && pol[1].Buffer[0] == 3 && pol[3].Buffer[0] == 0x12 && pol[4].ConvertToString(Encoding.UTF8) == "Posterunek Próbny"
                && pol[5].Buffer[0] == 1 && pol[7].ConvertToString(Encoding.UTF8) == Odcinkowe && w.Ok == (wynik == 1),
                $"typ nastawnicy: polecenie do SRK {(wynik == 1 ? "wykonane" : "odrzucone")} ({w.Msg})");
        }
        spr(!Ustaw("127.0.0.1:1", "X", Domino, 0.5).Ok, "typ nastawnicy: bez serwera SRK – odmowa, bez wyjątku");
    }
}
