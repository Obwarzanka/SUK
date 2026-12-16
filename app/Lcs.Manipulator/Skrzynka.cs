// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lcs.Powtarzacz;

namespace Lcs.Manipulator;

/// <summary>Jeden przejazd: odmiana manipulatora MR, nazwa w grze i czasy symulacji (zapis w ustawieniach).</summary>
public sealed class Konfiguracja
{
    public string Nazwa { get; set; } = "";
    /// <summary>Nazwa przejazdu w grze, np. „L1_103.742_A”; puste – własna symulacja.</summary>
    public string Gra { get; set; } = "";
    /// <summary>1. cyfra oznaczenia MR: lampki położenia drągów i sieci oraz przełącznik Az.</summary>
    public bool Kontrola { get; set; } = true;
    /// <summary>2. cyfra: pary napędów (1 albo 2).</summary>
    public int Grupy { get; set; } = 1;
    /// <summary>3. cyfra: sygnalizatory drogowe (0, 2, 3, 4).</summary>
    public int Sygnalizatory { get; set; } = 2;
    /// <summary>Wstępny czas ostrzegania [s] – karta MONAT UP-1: 0–30 s, standardowo 13 s.</summary>
    public double Ostrzeganie { get; set; } = 13;
    /// <summary>Opuszczanie i podnoszenie drągów [s] – z pomiaru w grze (PLAN_PRZEJAZDY_SSP_UZK.md § 2a).</summary>
    public double Zamykanie { get; set; } = 8;
    public double Otwieranie { get; set; } = 7;
    public List<int> ZerwaneAz { get; set; } = new();
    public bool ZerwanaGsWs { get; set; }

    [JsonIgnore] public bool ZGry => !string.IsNullOrWhiteSpace(Gra);
    [JsonIgnore] public string Typ => $"MR {(Kontrola ? 1 : 0)}{Grupy}{Sygnalizatory}1";

    public void Popraw()
    {
        Nazwa ??= ""; Gra ??= ""; ZerwaneAz ??= new();
        Grupy = ZGry ? 1 : Math.Clamp(Grupy, 1, 2);   // gra ma jedno polecenie dla wszystkich rogatek przejazdu
        if (Sygnalizatory is not (0 or 2 or 3 or 4)) Sygnalizatory = 2;
        Ostrzeganie = Math.Clamp(Ostrzeganie, 0, 30); Zamykanie = Math.Clamp(Zamykanie, 1, 60); Otwieranie = Math.Clamp(Otwieranie, 1, 60);
    }
}

public enum PolozenieGsWs { Gs = -1, Srodek = 0, Ws = 1 }

/// <summary>
/// Działanie manipulatora i rogatek. Lampki, przyciski i plomby – karta MONAT „Manipulator sterowania rogatkami typu MR (dla SPR, SPM)”.
/// Bez gry rogatki liczy <see cref="Krok"/>; z grą stan podaje <see cref="StanZGry"/>, a przyciski wysyłają polecenia.
/// DOMYSŁY: Z i O działają po jednym naciśnięciu; S1 / S3 i S2 / S4 migają na przemian.
/// </summary>
public sealed class Skrzynka
{
    public sealed class Grupa
    {
        /// <summary>0 – drąg w górze, 1 – w dole.</summary>
        public double Polozenie;
        public bool Zamykaj, Awaryjnie;
    }

    public readonly Konfiguracja K;
    public readonly Grupa[] G;
    /// <summary>Wysłanie polecenia gry (nazwa, polecenie); null – wysłano, inaczej opis błędu.</summary>
    public Func<string, string, string> Wyslij = (_, _) => "brak połączenia z grą";
    /// <summary>Wpis do dziennika (tekst, ważny).</summary>
    public Action<string, bool> Wpis = (_, _) => { };

    public PolozenieGsWs GsWs { get; private set; }
    public bool BrakSieci, UsterkaAz, UsterkaSterowania;
    public readonly HashSet<int> Przepalone = new();
    double _ostrzega = -1;            // czas od włączenia ostrzegania [s]; < 0 – wyłączone
    int _wcisnietyAz = -1;

    Przejazd _p;
    bool _brak = true;
    /// <summary>
    /// Ostatni naciśnięty przycisk, jeszcze niewykonany przez grę. Gra pomija polecenie w przeciwną stronę, gdy rogatki są w ruchu
    /// (dziennik moda 2026-12-14: OTW w czasie zamykania, ZAMK w czasie otwierania) – wysyła się je ponownie po zatrzymaniu.
    /// </summary>
    sealed class Cel { public bool Zamkniecie, BylRuch; public string Order; public double Od; public int Proby; }
    Cel _cel;
    const double CzasReakcji = 3, CzasBrakuReakcji = 8;   // gra reaguje po 1–2 s, stan przychodzi co 1 s

    public Skrzynka(Konfiguracja k) { k.Popraw(); K = k; G = Enumerable.Range(0, k.Grupy).Select(_ => new Grupa()).ToArray(); }

    public string Opis => K.Nazwa.Length > 0 ? K.Nazwa : K.ZGry ? K.Gra : K.Typ;
    public bool BrakDanych => K.ZGry && _brak;
    string Rz(int g) => G.Length == 1 ? "" : g == 0 ? "I" : "II";

    // ------------------------------------------------------------------ obsługa

    public void Zamknij(int g)
    {
        Wpis($"przycisk Z{Rz(g)}", false);
        if (K.ZGry) { Polecenie("CloseCrossing", true); return; }
        if (UsterkaSterowania) return;
        G[g].Zamykaj = true; G[g].Awaryjnie = false;
        if (_ostrzega < 0) _ostrzega = 0;
    }

    public void Otworz(int g)
    {
        Wpis($"przycisk O{Rz(g)}", false);
        if (K.ZGry) { Polecenie("OpenCrossing", false); return; }
        if (UsterkaSterowania) return;    // karta UP-1: przy usterce sterowania drągi nie mogą się podnieść
        G[g].Zamykaj = false; G[g].Awaryjnie = false;
    }

    public bool PlombaAz(int g) => !K.ZerwaneAz.Contains(g);
    public bool PlombaGsWs => !K.ZerwanaGsWs;

    public void ZerwijAz(int g) { if (!PlombaAz(g)) return; K.ZerwaneAz.Add(g); Wpis($"zerwana plomba Az{Rz(g)}", true); }
    public void ZerwijGsWs() { if (!PlombaGsWs) return; K.ZerwanaGsWs = true; Wpis("zerwana plomba GS / WS", true); }
    public void ZalozPlomby()
    {
        if (K.ZerwaneAz.Count == 0 && !K.ZerwanaGsWs) return;
        K.ZerwaneAz.Clear(); K.ZerwanaGsWs = false; GsWs = PolozenieGsWs.Srodek;
        Wpis("założone plomby, przełącznik GS / WS w położeniu środkowym", true);
    }

    /// <summary>Przełącznik Az (niestabilny): awaryjne opuszczenie drągów bez ostrzegania wstępnego. Zaplombowany – bez skutku.</summary>
    public bool WcisnijAz(int g)
    {
        if (PlombaAz(g)) { Wpis($"Az{Rz(g)} jest zaplombowany – najpierw zerwij plombę", false); return false; }
        _wcisnietyAz = g;
        Wpis($"przełącznik Az{Rz(g)} – awaryjne zamykanie", true);
        if (K.ZGry) { Polecenie("EmergencyCloseCrossing", true); return true; }
        if (UsterkaAz) return true;
        G[g].Zamykaj = G[g].Awaryjnie = true;
        if (_ostrzega < 0) _ostrzega = 0;
        return true;
    }
    public void PuscAz() => _wcisnietyAz = -1;
    public bool AzWcisniety(int g) => _wcisnietyAz == g;

    /// <summary>Przełącznik GS / WS o jedno położenie (−1 – w stronę GS, +1 – w stronę WS).</summary>
    public bool PrzelaczGsWs(int kierunek)
    {
        if (PlombaGsWs) { Wpis("GS / WS jest zaplombowany – najpierw zerwij plombę", false); return false; }
        var n = (PolozenieGsWs)Math.Clamp((int)GsWs + Math.Sign(kierunek), -1, 1);
        if (n == GsWs) return true;
        GsWs = n;
        Wpis(n switch { PolozenieGsWs.Gs => "GS – światła wyłączone awaryjnie", PolozenieGsWs.Ws => "WS – światła włączone awaryjnie", _ => "GS / WS – położenie środkowe" }
             + (K.ZGry ? " (brak w grze – bez skutku)" : ""), true);
        return true;
    }

    // ------------------------------------------------------------------ gra

    static bool WStrone(string stan, bool zamkniecie) => zamkniecie ? stan is "zamykanie" or "zamkniety" : stan is "otwieranie" or "otwarty";
    static string Nazwij(bool zamkniecie) => zamkniecie ? "zamknięcia" : "otwarcia";

    void Polecenie(string order, bool zamkniecie)
    {
        // powtórne naciskanie tego samego przycisku, zanim gra zdąży zareagować
        if (_cel != null && _cel.Order == order && (_cel.BylRuch || _cel.Od < CzasReakcji)) return;
        bool przeciwnyRuch = !_brak && _p.Stan == (zamkniecie ? "otwieranie" : "zamykanie");
        var cel = new Cel { Zamkniecie = zamkniecie, Order = order, BylRuch = przeciwnyRuch };
        if (przeciwnyRuch && order != "EmergencyCloseCrossing")
        {
            if (Przeszkoda() is string b) { _cel = null; Wpis("polecenie niewysłane: " + b, true); return; }
            cel.Od = CzasReakcji; _cel = cel;
            Wpis($"rogatki w ruchu – polecenie {Nazwij(zamkniecie)} po ich zatrzymaniu", false);
            return;
        }
        _cel = cel;
        WyslijCel();
    }

    string Przeszkoda() => _brak ? "brak danych z gry"
        : !_p.NaPulpicie ? "tego przejazdu nie ma na pulpicie gry"
        : _p.Uzk ? "gra pokazuje ten przejazd bez poleceń (sam podgląd)" : null;

    void WyslijCel()
    {
        _cel.Od = 0; _cel.Proby++;
        if ((Przeszkoda() ?? Wyslij(K.Gra, _cel.Order)) is not string blad) return;
        _cel = null; Wpis("polecenie niewysłane: " + blad, true);
    }

    public void StanZGry(Przejazd p, bool brak)
    {
        if (brak != _brak) Wpis(brak ? "brak danych z gry" : "jest stan z gry", brak);
        _p = p; _brak = brak;
        if (brak && _cel != null) { Wpis($"polecenie {Nazwij(_cel.Zamkniecie)} odwołane – brak danych z gry", true); _cel = null; }
    }

    void KrokGry(double dt)
    {
        if (_cel == null) return;
        _cel.Od += dt;
        if (_cel.Od < CzasReakcji) return;
        var stan = _p.Stan;
        if (WStrone(stan, _cel.Zamkniecie)) { _cel = null; return; }
        if (stan is "zamykanie" or "otwieranie") { _cel.BylRuch = true; _cel.Od = CzasReakcji; return; }   // ruch w przeciwną stronę
        if (_cel.BylRuch && (stan is "zamkniety" or "otwarty") && _cel.Proby < 3)
        {
            _cel.BylRuch = false;
            Wpis($"rogatki stoją – wysyłam polecenie {Nazwij(_cel.Zamkniecie)}", false);
            WyslijCel();
            return;
        }
        if (_cel.Od >= CzasBrakuReakcji) { Wpis($"gra nie wykonała polecenia {Nazwij(_cel.Zamkniecie)} – naciśnij ponownie", true); _cel = null; }
    }

    // ------------------------------------------------------------------ symulacja

    public void Krok(double dt)
    {
        if (K.ZGry) { KrokGry(dt); return; }
        if (_ostrzega >= 0) _ostrzega += dt;
        foreach (var g in G)
        {
            double przed = g.Polozenie;
            if (g.Awaryjnie || g.Zamykaj && !UsterkaSterowania && _ostrzega >= K.Ostrzeganie - 1e-9) g.Polozenie = Math.Min(1, g.Polozenie + dt / K.Zamykanie);
            else if (!g.Zamykaj && !UsterkaSterowania) g.Polozenie = Math.Max(0, g.Polozenie - dt / K.Otwieranie);
            if (1 - g.Polozenie < 1e-9) g.Polozenie = 1;
            if (g.Polozenie < 1e-9) g.Polozenie = 0;
            if (przed != g.Polozenie && (g.Polozenie is 0 or 1)) Wpis($"rogatki{(G.Length > 1 ? " " + Rz(Array.IndexOf(G, g)) : "")} {(g.Polozenie == 1 ? "zamknięte" : "otwarte")}", false);
        }
        if (G.All(g => !g.Zamykaj && g.Polozenie == 0)) _ostrzega = -1;
    }

    // ------------------------------------------------------------------ stan i lampki

    static bool Ma(int st, int bit) => st > 0 && (st & bit) != 0;
    /// <summary>Rogatki wjazdowe i wyjazdowe w danym położeniu krańcowym (para bez danych pomijana).</summary>
    bool WGrze(int bit)
    {
        if (_brak || _p.Awaria) return false;
        var l = new[] { _p.Wj, _p.Wy }.Where(x => x > 0).ToArray();
        return l.Length > 0 && l.All(x => Ma(x, bit) && !Ma(x, Przejazd.CsSwitch));
    }

    public bool WGorze(int g) => K.ZGry ? WGrze(Przejazd.CsOpen) : G[g].Polozenie == 0;
    public bool WDole(int g) => K.ZGry ? WGrze(Przejazd.CsClose) : G[g].Polozenie == 1;
    /// <summary>Położenie drąga do rysunku; null – nieznane.</summary>
    public double? Drag(int g) => !K.ZGry ? G[g].Polozenie : BrakDanych || _p.Awaria ? null : WGorze(g) ? 0 : WDole(g) ? 1 : 0.5;

    /// <summary>Sygnalizatory drogowe świecą.</summary>
    public bool Swiatla => K.ZGry ? !_brak && _p.Ostrzeganie : GsWs switch { PolozenieGsWs.Gs => false, PolozenieGsWs.Ws => true, _ => _ostrzega >= 0 };

    public bool LampaO(int g) => WGorze(g);
    public bool LampaZ(int g) => WDole(g);
    public bool LampaAz(int g) => !BrakDanych && !UsterkaAz && !AzWcisniety(g);
    public bool LampaKS(bool miga) => !BrakDanych && (!BrakSieci || miga);
    /// <summary>Powtarzacz sygnalizatora i (0…): miga przy pracy, ciemny przy przepalonej żarówce.</summary>
    public bool LampaS(int i, bool miga) => Swiatla && !Przepalone.Contains(i) && miga == (i % 2 == 0);

    public string Stan
    {
        get
        {
            if (K.ZGry)
            {
                if (_brak) return "brak danych z gry";
                var s = Przejazd.Slownie(_p.Stan);
                return s + (_cel == null ? "" : _cel.BylRuch ? $" – po zatrzymaniu polecenie {Nazwij(_cel.Zamkniecie)}" : $" – wysłano polecenie {Nazwij(_cel.Zamkniecie)}")
                     + (_p.Potwierdzony ? ", utwierdzony w przebiegu" : "");
            }
            return string.Join("   ", G.Select((g, i) => (Rz(i) is { Length: > 0 } r ? r + ": " : "") +
                (g.Polozenie == 1 ? "zamknięty" : g.Zamykaj ? (g.Awaryjnie || _ostrzega >= K.Ostrzeganie ? (UsterkaSterowania && !g.Awaryjnie ? "rogatki stoją" : "zamykanie") : $"ostrzeganie {Math.Ceiling(K.Ostrzeganie - _ostrzega):0} s")
                : g.Polozenie == 0 ? "otwarty" : UsterkaSterowania ? "rogatki stoją" : "otwieranie")));
        }
    }
}

/// <summary>Polecenia do moda SimRailMost (UDP 127.0.0.1:47131) – protokół jak w pulpicie LCS. Odpowiedź „odp” mod wysyła na port pulpitu
/// (47130), więc wykonanie poznaje się po stanie rogatek.</summary>
public sealed class Polecenia : IDisposable
{
    readonly System.Net.Sockets.UdpClient _udp = new();
    readonly int _port;
    long _nr = DateTime.UtcNow.Ticks / 10_000;
    public Polecenia(int port = 47131) { _port = port; }

    public string Wyslij(string nazwa, string order)
    {
        try
        {
            var d = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["v"] = 1, ["typ"] = "polecenie", ["id"] = ++_nr, ["kod"] = "IndividualOrder", ["nazwa"] = nazwa, ["order"] = order });
            _udp.Send(d, d.Length, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, _port));
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }
    public void Dispose() => _udp.Dispose();
}

/// <summary>Skrzynki na pulpicie (%LOCALAPPDATA%\SUK\Manipulator\ustawienia.json).</summary>
public sealed class UstawieniaMr
{
    public List<Konfiguracja> Skrzynki { get; set; } = new();
    public static string Katalog => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "Manipulator");
    static string Plik => Path.Combine(Katalog, "ustawienia.json");
    public static UstawieniaMr Domyslne() => new() { Skrzynki = { new Konfiguracja { Nazwa = "Przejazd ćwiczebny" } } };

    public static UstawieniaMr Wczytaj()
    {
        if (!File.Exists(Plik)) return Domyslne();
        try { var u = JsonSerializer.Deserialize<UstawieniaMr>(File.ReadAllText(Plik)) ?? Domyslne(); u.Skrzynki ??= new(); return u; }
        catch { try { File.Copy(Plik, Plik + ".uszkodzony", true); } catch { } return Domyslne(); }
    }
    public void Zapisz()
    {
        try { Directory.CreateDirectory(Katalog); File.WriteAllText(Plik, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); } catch { }
    }
}
