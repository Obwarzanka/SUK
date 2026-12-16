// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Lcs.Powtarzacz;

namespace Lcs.Manipulator;

/// <summary>Test: logika skrzynki, plomby, usterki, odmiany MR, klikanie płyty, polecenia i stan przez UDP na portach testowych.</summary>
static class Test
{
    public static int Uruchom(string wynik, string zrzut)
    {
        var log = new StringBuilder(); int bledy = 0;
        void Ok(bool w, string t) { log.AppendLine((w ? "OK    " : "BŁĄD  ") + t); if (!w) bledy++; }
        void Czas(Skrzynka s, double sek) { for (int i = 0; i < Math.Round(sek * 20); i++) s.Krok(0.05); }
        try
        {
            // --- zamknięcie i otwarcie
            var s = new Skrzynka(new Konfiguracja());
            Ok(s.K.Typ == "MR 1121" && s.LampaO(0) && !s.LampaZ(0) && s.LampaAz(0) && s.LampaKS(false) && !s.Swiatla, "stan zasadniczy: O, Az i KS świecą, Z i S ciemne");
            s.Zamknij(0); Czas(s, 12.5);
            Ok(s.Swiatla && s.LampaO(0) && s.LampaS(0, true) && !s.LampaS(1, true) && s.LampaS(1, false), "ostrzeganie wstępne: S1 i S2 migają na przemian, drąg w górze");
            Czas(s, 4); Ok(!s.LampaO(0) && !s.LampaZ(0), "drąg w ruchu: O i Z ciemne");
            Czas(s, 6); Ok(s.LampaZ(0) && s.Swiatla, "po 13 + 8 s: rogatki zamknięte, światła migają");
            s.Otworz(0); Czas(s, 3); Ok(!s.LampaZ(0) && s.Swiatla, "otwieranie: światła jeszcze migają");
            s.Zamknij(0); Czas(s, 4); Ok(s.LampaZ(0), "Z w czasie otwierania – drąg wraca od razu, bez nowego ostrzegania");
            s.Otworz(0); Czas(s, 7.2); Ok(s.LampaO(0) && !s.Swiatla, "otwarty: światła gasną");
            s.Zamknij(0); Czas(s, 5); s.Otworz(0); Czas(s, 1); Ok(s.LampaO(0) && !s.Swiatla, "O w czasie ostrzegania – odwołanie zamknięcia");

            // --- Az, GS / WS, usterki
            Ok(!s.WcisnijAz(0) && s.LampaAz(0) && !s.PrzelaczGsWs(1), "zaplombowane Az i GS / WS nie działają");
            s.ZerwijAz(0); s.UsterkaSterowania = true; s.Zamknij(0); Czas(s, 25); Ok(s.LampaO(0), "usterka sterowania: Z nie działa");
            Ok(s.WcisnijAz(0) && !s.LampaAz(0), "Az wciśnięty: lampka Az gaśnie"); s.PuscAz(); Czas(s, 8.2);
            Ok(s.LampaZ(0) && s.LampaAz(0), "Az opuszcza drągi mimo usterki, bez ostrzegania wstępnego");
            s.Otworz(0); Czas(s, 10); Ok(s.LampaZ(0), "przy usterce sterowania O nie podnosi drągów");
            s.UsterkaSterowania = false; s.Otworz(0); Czas(s, 8); Ok(s.LampaO(0), "po usunięciu usterki O podnosi drągi");
            s.UsterkaAz = true; s.WcisnijAz(0); s.PuscAz(); Czas(s, 10); Ok(!s.LampaAz(0) && s.LampaO(0), "usterka obwodu Az: lampka ciemna, Az nie działa"); s.UsterkaAz = false;
            s.ZerwijGsWs(); s.PrzelaczGsWs(1); Ok(s.Swiatla, "WS włącza światła przy otwartych rogatkach");
            s.PrzelaczGsWs(-1); s.PrzelaczGsWs(-1); s.Zamknij(0); Czas(s, 25); Ok(s.GsWs == PolozenieGsWs.Gs && !s.Swiatla && s.LampaZ(0), "GS wyłącza światła, rogatki zamykają się");
            s.ZalozPlomby(); Ok(s.PlombaAz(0) && s.PlombaGsWs && s.GsWs == PolozenieGsWs.Srodek && s.Swiatla, "plomby założone, GS / WS w środku");
            s.Przepalone.Add(0); Ok(!s.LampaS(0, true) && s.LampaS(1, false), "przepalona żarówka S1: powtarzacz ciemny");
            s.BrakSieci = true; Ok(s.LampaKS(true) && !s.LampaKS(false), "zanik sieci: KS miga");

            // --- dwie grupy
            var d = new Skrzynka(new Konfiguracja { Grupy = 2, Sygnalizatory = 4 });
            d.Zamknij(0); Czas(d, 21.2); Ok(d.K.Typ == "MR 1241" && d.LampaZ(0) && d.LampaO(1), "dwie grupy: ZI zamyka tylko grupę I");
            d.Zamknij(1); Czas(d, 8.2); d.Otworz(0); Czas(d, 7.2); Ok(d.LampaO(0) && d.LampaZ(1) && d.Swiatla, "grupa II zamknięta: światła migają mimo otwartej grupy I");

            // --- gra: polecenie w czasie ruchu w przeciwną stronę (gra je pomija)
            var wysl = new List<string>();
            var z = new Skrzynka(new Konfiguracja { Gra = "L9_1.234_A" }) { Wyslij = (_, o) => { wysl.Add(o); return null; } };
            const int Ot = Przejazd.CsOpen, Za = Przejazd.CsClose, Ru = Przejazd.CsSwitch;
            void Gra(int o, int wj, int wy) => z.StanZGry(new Przejazd { Nazwa = "L9_1.234_A", NaPulpicie = true, O = o, S = Za, Wj = wj, Wy = wy }, false);
            Gra(Ot, Ot, Ot); z.Zamknij(0); z.Zamknij(0); Czas(z, 1); Ok(wysl.Count == 1, "gra: powtórne Z przed reakcją – jedno polecenie");
            z.Otworz(0); Ok(wysl.Count == 2, "gra: O tuż po Z, stan jeszcze stary – wysłane");
            Czas(z, 1); Gra(Za, Za | Ru, Ot); Czas(z, 8); Ok(wysl.Count == 2, "gra: w czasie zamykania O czeka");
            Gra(Za, Za, Za); Czas(z, 0.2); Ok(wysl.Count == 3 && wysl[2] == "OpenCrossing", "gra: po zamknięciu O idzie samo");
            Gra(Ot, Za, Ot | Ru); Czas(z, 4); z.Zamknij(0); Ok(wysl.Count == 3, "gra: Z w czasie otwierania czeka");
            z.Otworz(0); Czas(z, 1); Gra(Ot, Ot, Ot); Czas(z, 10); Ok(wysl.Count == 3 || wysl[^1] == "OpenCrossing", "gra: O odwołuje czekające Z");
            int ile = wysl.Count; z.Zamknij(0); Czas(z, 20); Ok(wysl.Count == ile + 1 && !z.Stan.Contains("polecenie"), "gra: bez reakcji – koniec po 8 s, bez ponawiania");
            Gra(Ot, Za, Ot | Ru); z.Zamknij(0); z.StanZGry(null, true); Gra(Ot, Ot, Ot); Czas(z, 5); Ok(wysl.Count == ile + 1, "gra: utrata danych odwołuje czekające polecenie");

            Okno(Ok, zrzut);
        }
        catch (Exception ex) { bledy++; log.AppendLine("BŁĄD  wyjątek: " + ex); }
        log.AppendLine($"błędów: {bledy}");
        File.WriteAllText(wynik, log.ToString());
        return bledy == 0 ? 0 : 1;
    }

    static void Czekaj(double s, Func<bool> az = null)
    {
        var koniec = DateTime.Now.AddSeconds(s);
        while (DateTime.Now < koniec && az?.Invoke() != true)
        {
            var f = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => f.Continue = false);
            Dispatcher.PushFrame(f); Thread.Sleep(15);
        }
    }

    static void Okno(Action<bool, string> Ok, string zrzut)
    {
        const int Stany = 48134, Pol = 48131;
        const int O = Przejazd.CsOpen, C = Przejazd.CsClose, Sw = Przejazd.CsSwitch;
        _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var mod = new UdpClient(new IPEndPoint(IPAddress.Loopback, Pol)); mod.Client.ReceiveTimeout = 800;
        using var nad = new UdpClient();
        void Stan(int o, int sy, int wj, int wy, bool uzk = false)
        {
            var b = JsonSerializer.SerializeToUtf8Bytes(new { v = 1, typ = "przejazdy", posterunek = "Test", p = new[] { new { n = "L9_1.234_A", pul = true, uzk, o, s = sy, wj, wy, c = false } } });
            nad.Send(b, b.Length, new IPEndPoint(IPAddress.Loopback, Stany));
        }
        string Odbierz()
        {
            try { var ep = new IPEndPoint(IPAddress.Any, 0); var r = JsonDocument.Parse(mod.Receive(ref ep)).RootElement; return r.GetProperty("nazwa").GetString() + " " + r.GetProperty("order").GetString(); }
            catch (SocketException) { return null; }
        }
        static void Klik(SkrzynkaView v, double x, double y) { v.Nacisnij(new Point(x, y)); v.Pusc(); }

        var pierwszy = new Odbiornik(Stany);   // jak otwarty wcześniej Powtarzacz
        var ust = new UstawieniaMr
        {
            Skrzynki =
            {
                new Konfiguracja { Nazwa = "km 1,234 (gra)", Gra = "L9_1.234_A", Grupy = 2 },
                new Konfiguracja { Nazwa = "Ćwiczebny, dwie grupy", Grupy = 2, Sygnalizatory = 4, Ostrzeganie = 0, Zamykanie = 1 },
                new Konfiguracja { Nazwa = "Bez kontroli", Kontrola = false },
            },
        };
        var w = new MainWindow(ust, false, Stany, Pol) { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        w.Show(); Czekaj(0.3);
        var g = w.Skrzynki[0]; var v = w.Widoki[0];
        Ok(g.G.Length == 1, "przejazd z gry: jedna para napędów");
        Ok(g.BrakDanych && !g.LampaO(0) && !g.LampaKS(true), "bez danych z gry lampki ciemne");
        Klik(v, 70, 196); Ok(Odbierz() == null, "bez danych z gry polecenie nie wychodzi");
        Stan(O, O, O, O); Czekaj(2, () => !g.BrakDanych);
        Ok(g.LampaO(0) && pierwszy.Migawka().Count == 1, "stan dociera do obu programów (przekazanie na drugi port)");
        Klik(v, 70, 196); Ok(Odbierz() == "L9_1.234_A CloseCrossing", "klik Z → CloseCrossing");
        Stan(C, C, C | Sw, O); Czekaj(2, () => !g.LampaO(0)); Ok(!g.LampaO(0) && !g.LampaZ(0) && g.Swiatla, "gra: rogatki w ruchu");
        Stan(C, C, C, C); Czekaj(2, () => g.LampaZ(0)); Ok(g.LampaZ(0), "gra: zamknięte → lampka Z");
        Klik(v, 70, 268); Ok(Odbierz() == "L9_1.234_A OpenCrossing", "klik O → OpenCrossing");
        Klik(v, 70, 124); Ok(Odbierz() == null, "klik zaplombowanego Az – bez polecenia");
        Klik(v, 32, 124); Klik(v, 70, 124); Ok(Odbierz() == "L9_1.234_A EmergencyCloseCrossing", "zerwanie plomby i Az → EmergencyCloseCrossing");
        Stan(C, C, C, C, uzk: true); Czekaj(0.4); Klik(v, 70, 268); Ok(Odbierz() == null, "przejazd bez poleceń w grze – nic nie wychodzi");
        pierwszy.Dispose(); Czekaj(3); Stan(O, O, O, O); Czekaj(2, () => g.LampaO(0)); Ok(g.LampaO(0), "po zamknięciu pierwszego programu Manipulator przejmuje port");
        Stan(O | Przejazd.CsBroken, O, O, O); Czekaj(2, () => !g.LampaO(0)); Ok(!g.LampaO(0) && !g.LampaZ(0), "awaria w grze: brak kontroli położenia");
        Stan(C, C, C, C); Klik(w.Widoki[1], 70, 196); Klik(w.Widoki[2], 70, 196);
        Czekaj(1.6); Ok(w.Skrzynki[1].LampaZ(0) && w.Skrzynki[1].LampaO(1), "klik ZI w oknie zamyka grupę I");
        if (zrzut != null) Program.Zrzut(w, zrzut);
        w.Close();
    }
}
