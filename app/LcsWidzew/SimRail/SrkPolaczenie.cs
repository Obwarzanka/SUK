// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using LcsWidzew.Model;

namespace LcsWidzew.SimRail;

/// <summary>
/// Połączenie pulpitu z serwerem SRK gry – wspólne dla okna „SimRail” i startu z wiersza poleceń (<c>--srk [adres]</c>).
/// Serwer SRK przyjmuje wielu klientów, więc na jednym komputerze może działać kilka SUK naraz (po jednym na posterunek);
/// mod SimRailMost nadaje na jeden port UDP i obsługuje tylko jeden SUK.
/// </summary>
public static class SrkPolaczenie
{
    static string Katalog => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "LcsWidzew");
    /// <summary>Adres serwera SRK gry (SimRailLAN / PortSrk), zapamiętany w %LocalAppData%\SUK\LcsWidzew\srk_adres.txt.</summary>
    static string PlikAdresu => Path.Combine(Katalog, "srk_adres.txt");

    public static string ZapamietanyAdres()
    {
        try { if (File.Exists(PlikAdresu) && File.ReadAllText(PlikAdresu).Trim() is { Length: > 0 } a) return a; } catch { }
        return SrkKlient.DomyslnyAdres;
    }

    public static void ZapamietajAdres(string adres)
    {
        try { Directory.CreateDirectory(Katalog); File.WriteAllText(PlikAdresu, adres); } catch { }
    }

    /// <summary>„192.168.1.5” → „tcp://192.168.1.5:51528”.</summary>
    public static string PelnyAdres(string adres)
    {
        var a = (adres ?? "").Trim();
        if (a.Length == 0) return ZapamietanyAdres();
        if (!a.StartsWith("tcp://", StringComparison.OrdinalIgnoreCase)) a = "tcp://" + a;
        if (!a[6..].Contains(':')) a += ":51528";
        return a;
    }

    /// <summary>
    /// Przyrostek plików roboczych tego SUK (dziennik SRK, tablica przebiegów, diagnostyka drogi) – nazwa układu. Kilka SUK naraz
    /// nie nadpisuje sobie plików: wspólna tablica przebiegów mogła trafić do pulpitu innej stacji.
    /// </summary>
    public static string ZnakUkladu
    {
        get
        {
            var n = Path.GetFileNameWithoutExtension(App.StationPath ?? "");
            return n.Length == 0 ? "uklad" : string.Concat(n.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        }
    }

    /// <summary>Połączenie z serwerem SRK: obiekty z mapy układu, rodzaj wg układu SUK, posterunek obiektu z mapy. Wynik – liczba blokad liniowych.</summary>
    public static int Polacz(SimRailOdbiornik odb, Station station, SimRailMapa mapa, string adres)
    {
        if (mapa.Mapa.Count == 0) throw new InvalidOperationException($"Brak mapy nazw SimRail → SUK ({SimRailMapa.PlikDla(station?.SourcePath)}) – SRK nie wie, które obiekty zbierać.");
        var v = station?.View;
        // Obiekty blokad liniowych gry („1803_ko_t” → „1803_ko_tbl”) nie trafiają do mapy układu, a SRK podaje stan tylko
        // obiektów, o które się zapyta – bez nich pulpit zdalny nie zna blokady i odrzuca Wbl/Pzk („brak blokady w stanach z gry”).
        // Dopisujemy więc „<semafor wjazdowy szlaku>bl” dla każdego szlaku układu, którego semafor jest w mapie.
        var blokadySrk = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (v != null)
            foreach (var b in v.Blocks.Values)
                foreach (var en in b.Ends)
                {
                    if (string.IsNullOrEmpty(en.EntrySig)) continue;
                    foreach (var kv in mapa.Mapa)
                    {
                        var i = kv.Value.IndexOf('~');
                        // także gdy „…bl” jest w mapie: mapa LCS_CMK wiąże kn_bbl, wp_tbl… z powtarzaczami WY (test 2026-12-07 – blokady
                        // Włoszczowa Płn – Knapówka szare, bez kierunku, bo szły jako sygnalizatory)
                        if ((i > 0 ? kv.Value[..i] : kv.Value) == en.EntrySig) blokadySrk.Add(kv.Key + "bl");
                    }
                }
        // nazwy przychodzą w pisowni SRK (inna wielkość liter niż w mapie) – słownik bez rozróżniania wielkości liter
        var mapaBezWielkosci = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in mapa.Mapa) mapaBezWielkosci.TryAdd(kv.Key, kv.Value);
        string IdSuk(string nazwaGry)
        {
            if (!mapaBezWielkosci.TryGetValue(nazwaGry, out var id)) return null;
            var i = id.IndexOf('~'); return i > 0 ? id[..i] : id;
        }
        string Rodzaj(string nazwaGry)
        {
            if (blokadySrk.Contains(nazwaGry)) return "blokada";
            var id = v == null ? null : IdSuk(nazwaGry);
            if (id == null) return "odcinek";
            // blokada liniowa SRK „<semafor>bl” (Kn_Bbl, WP_Tbl), choć w mapie wskazuje powtarzacz – semafor bez „bl” też jest w mapie
            if (nazwaGry.Length > 2 && nazwaGry.EndsWith("bl", StringComparison.OrdinalIgnoreCase) && IdSuk(nazwaGry[..^2]) is { } sem && v.Signals.ContainsKey(sem))
                return "blokada";
            bool zw = v.Switches.ContainsKey(id), sg = v.Signals.ContainsKey(id);
            // ten sam identyfikator SUK dla zwrotnicy i tarczy (GW:1 – z_GW_1 i GW_Tm1): tarcza manewrowa po nazwie gry
            if (zw && sg) return System.Text.RegularExpressions.Regex.IsMatch(nazwaGry, @"_tm\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "sygnalizator" : "zwrotnica";
            return zw ? "zwrotnica" : sg ? "sygnalizator" : v.Blocks.ContainsKey(id) ? "blokada"
                 : v.Derailers.ContainsKey(id) ? "wykolejnica" : "odcinek";
        }
        // Posterunek obiektu (pulpit LCS z kilku stacji): kod z identyfikatora SUK („PS:12” → PS) → nazwa z „posts” układu
        // → ta sama nazwa z listy posterunków mapy (pisownia gry). Blokada „<semafor>bl” – posterunek semafora.
        var postyUkladu = station?.Posts ?? new Dictionary<string, string>();
        string Posterunek(string nazwaGry)
        {
            if (mapa.Posterunki.Count <= 1) return mapa.Posterunki.FirstOrDefault();
            if (string.IsNullOrEmpty(nazwaGry)) return null;
            // blokada „<semafor>bl” i koniec na szlak „<semafor>kps” – posterunek semafora (wp_tbl w mapie LCS wskazuje
            // powtarzacz WY na pulpicie Knapówki, a blokada należy do Włoszczowej, jak semafor wp_t)
            string id = null;
            foreach (var k in new[] { "bl", "kps" })
                if (id == null && nazwaGry.Length > k.Length && nazwaGry.EndsWith(k, StringComparison.OrdinalIgnoreCase)) mapaBezWielkosci.TryGetValue(nazwaGry[..^k.Length], out id);
            if (id == null && !mapaBezWielkosci.TryGetValue(nazwaGry, out id)) return null;
            var i = id.IndexOf(':');
            if (i <= 0 || !postyUkladu.TryGetValue(id[..i], out var nazwa)) return null;
            return mapa.Posterunki.FirstOrDefault(p => SimRailMapa.Klucz(p) == SimRailMapa.Klucz(nazwa));
        }
        odb.Wyczysc();
        odb.UzyjSrk(adres, mapa.Mapa.Keys.Concat(blokadySrk), Rodzaj, mapa.Posterunki, Posterunek);
        return blokadySrk.Count;
    }
}
