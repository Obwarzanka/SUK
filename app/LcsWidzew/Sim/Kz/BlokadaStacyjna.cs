// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using LcsWidzew.Model;

using Cfg = LcsWidzew.Sim.Simulator.Cfg;

namespace LcsWidzew.Sim;

/// <summary>
/// Blokada stacyjna (Ie-20 § 19, Ie-104 § 8 pkt 20 i zał. – polecenia pkt 8, KOMPUTERY.pdf Tabela 26). Nastawnia dysponująca i wykonawcza
/// to osobne posterunki; obsługują je stanowiska jednego serwera (lokalnie albo przez LAN), uprawnienia daje obszar sterowania stanowiska.
/// Między dwiema nastawniami dysponującymi tylko zgody (Ie-20 § 19 ust. 2) – para Dz-Oz w każdą stronę, zgody przeciwne wzajemnie się wykluczają.
/// Polecenia: Dn / oDn / DnSz / oDnSz / zOz (dysponująca, otrzymująca zgodę), ZZ / oZZ (wykonawcza, dająca zgodę), aDn / aZZ – doraźne cofnięcie (specjalne, Ie-20 § 19 ust. 5;
/// skróty ustalone z właścicielem 2026-11-29, Ie-104 ich nie podaje).
/// </summary>
public partial class KomputerZaleznosci
{
    public Dictionary<string, BlokStacyjnyStan> BlokiSt = new();

    void InitBlokadaStacyjna() { foreach (var b in L.BlokiStacyjne.Values) BlokiSt[b.Id] = new BlokStacyjnyStan { Id = b.Id }; }

    /// <summary>Blok czynny: zamyka zwrotnice warunku i wyklucza nakazy sprzeczne (wszystko poza stanem podstawowym i zwrotem w toku).</summary>
    bool BsCzynny(BlokStacyjnyStan s) => s.Stan is StanBs.Dany or StanBs.Wykorzystany or StanBs.Awaryjny || (s.Stan == StanBs.Przeblok && s.Cel != StanBs.Brak);

    /// <summary>Bloki uzależniające przebieg pociągowy start → end (bez nakazów na Sz).</summary>
    IEnumerable<BlokStacyjnyDef> BlokiPrzebiegu(string start, string end) =>
        L.BlokiStacyjne.Values.Where(b => !b.NaSz && b.Sygnaly.Contains(start) && (b.Konce.Count == 0 || b.Konce.Contains(end)));

    /// <summary>Przeszkoda nastawienia przebiegu pociągowego: brak nakazu (nastawnia wykonawcza) albo zgody (dysponująca).</summary>
    void BlokadaStacyjnaPrzeszkody(Route rt, bool forSetting, List<string> why)
    {
        if (rt.Type != "P" || L.BlokiStacyjne.Count == 0) return;
        if (forSetting)
            foreach (var g in BlokiPrzebiegu(rt.Start, rt.End).GroupBy(b => b.Zgoda))
                if (!g.Any(b => BlokiSt[b.Id].Stan == StanBs.Dany))
                    why.Add(g.Key ? $"blokada stacyjna: brak zgody ({string.Join(" / ", g.Select(b => b.Label))}) nastawni {PostNazwa(g.First().Wyk)}"
                                  : $"blokada stacyjna: brak nakazu ({string.Join(" / ", g.Select(b => b.Label))}) nastawni {PostNazwa(g.First().Dysp)}");
        // doraźnie cofnięty blok wykorzystany przez przebieg – sygnał zezwalający niedozwolony
        foreach (var (id, s) in BlokiSt)
            if (s.Uzycie == rt.Uid && s.Stan == StanBs.Awaryjny) why.Add($"blokada stacyjna: {L.BlokiStacyjne[id].Label} awaryjnie odwołany");
        foreach (var (num, pos) in rt.Sw) if (ZwrotnicaTrzymana(num, pos) is string bid) why.Add($"zwr. {num} zamknięta blokiem stacyjnym {L.BlokiStacyjne[bid].Label} w położeniu przeciwnym");
        foreach (var (num, pos) in rt.OvSw) if (ZwrotnicaTrzymana(num, pos) is string bid) why.Add($"droga ochronna: zwr. {num} zamknięta blokiem stacyjnym {L.BlokiStacyjne[bid].Label}");
        foreach (var (kind, id, fpos, _) in rt.Flank) if (kind == "sw" && ZwrotnicaTrzymana(id, fpos) is string bid) why.Add($"ochrona boczna: zwr. {id} zamknięta blokiem stacyjnym {L.BlokiStacyjne[bid].Label}");
    }

    /// <summary>Blok czynny, który trzyma zwrotnicę w położeniu innym niż <paramref name="pos"/> (null – brak).</summary>
    public string ZwrotnicaTrzymana(string num, string pos)
    {
        foreach (var b in L.BlokiStacyjne.Values)
            if (b.Zwrotnice.Count > 0 && BsCzynny(BlokiSt[b.Id]))
                foreach (var (z, p) in b.Zwrotnice) if (z == num && p != pos) return b.Id;
        return null;
    }

    /// <summary>Po nastawieniu przebiegu: nakaz / zgoda wykorzystane (jednorazowość – przeciwwtórność, Tabela 26).</summary>
    void BlokadaStacyjnaWykorzystaj(Route r)
    {
        if (r.Type != "P") return;
        foreach (var g in BlokiPrzebiegu(r.Start, r.End).GroupBy(b => b.Zgoda))
        {
            var b = g.FirstOrDefault(x => BlokiSt[x.Id].Stan == StanBs.Dany); if (b == null) continue;
            Wykorzystaj(b, r.Uid);
        }
    }

    void Wykorzystaj(BlokStacyjnyDef b, string uzycie)
    {
        var s = BlokiSt[b.Id]; s.Stan = StanBs.Wykorzystany; s.Uzycie = uzycie; s.UzycieZakonczone = false;
        Log("Zdarzenie", $"{b.RodzajNazwa} {b.Label} wykorzystany", "Blokada stacyjna", b.Id);
        // dodatkowa zgoda innej nastawni wykonawczej (Oz w ramce nakazów) – wykorzystana razem z nakazem
        foreach (var z in b.WymagaZgody)
            if (BlokiSt.TryGetValue(z, out var zs) && zs.Stan == StanBs.Dany) { zs.Stan = StanBs.Wykorzystany; zs.Uzycie = uzycie; zs.UzycieZakonczone = false; }
    }

    /// <summary>Sygnał zastępczy na semaforze objętym nakazem na Sz: przeszkoda (null – można).</summary>
    public string SzBezNakazu(string sig)
    {
        var bl = L.BlokiStacyjne.Values.Where(b => b.NaSz && b.Sygnaly.Contains(sig)).ToList();
        if (bl.Count == 0 || bl.Any(b => BlokiSt[b.Id].Stan == StanBs.Dany)) return null;
        return $"Blokada stacyjna: brak nakazu na sygnał zastępczy ({string.Join(" / ", bl.Select(b => b.Label))}) nastawni {PostNazwa(bl[0].Dysp)}";
    }

    void BlokadaStacyjnaSz(string sig)
    {
        var b = L.BlokiStacyjne.Values.FirstOrDefault(x => x.NaSz && x.Sygnaly.Contains(sig) && BlokiSt[x.Id].Stan == StanBs.Dany);
        if (b != null) Wykorzystaj(b, "Sz:" + sig);
    }

    string PostNazwa(string p) => L.Posts.GetValueOrDefault(p ?? "") ?? p;

    /// <summary>
    /// Przekazanie bloku do drugiej nastawni (przeblokowywanie, Ie-104 – żółty migający). Jedyne miejsce wymiany między stronami:
    /// w jednym serwerze stan dochodzi po <see cref="Cfg.BsPrzeblok"/>; łącze KZ–KZ zastąpi to telegramem sąsiada.
    /// </summary>
    void Przekaz(BlokStacyjnyStan s, StanBs cel)
    {
        s.Stan = StanBs.Przeblok; s.Cel = cel; s.PrzeblokDo = T + Cfg.BsPrzeblok;
        if (cel == StanBs.Brak) { s.Uzycie = null; s.UzycieZakonczone = false; }
    }

    /// <summary>Cykl: koniec przeblokowywania, zwrot po wykorzystaniu (samoczynny albo oczekiwanie na polecenie).</summary>
    void BlokadaStacyjnaCykl()
    {
        foreach (var (id, s) in BlokiSt)
        {
            var b = L.BlokiStacyjne[id];
            if (s.Stan == StanBs.Przeblok && T >= s.PrzeblokDo)
            {
                s.Stan = s.Cel;
                Log("Zdarzenie", s.Stan == StanBs.Dany ? $"{(b.Zgoda ? "Otrzymano zgodę" : "Otrzymano nakaz")} {b.Label} ({PostNazwa(b.Dajacy)} → {PostNazwa(b.Otrzymujacy)})"
                                                         : $"Blok {b.Label} w stanie podstawowym", "Blokada stacyjna", id);
            }
            if (s.Stan is StanBs.Wykorzystany or StanBs.Awaryjny && s.Uzycie != null && !s.UzycieZakonczone && !UzycieTrwa(s.Uzycie))
            {
                s.UzycieZakonczone = true;
                if (s.Stan == StanBs.Wykorzystany && b.ZwrotSamoczynny) { Przekaz(s, StanBs.Brak); Log("Zdarzenie", $"Zwrot samoczynny {b.Label} po zwolnieniu przebiegu", "Blokada stacyjna", id); }
            }
        }
    }

    bool UzycieTrwa(string u) => u.StartsWith("Sz:", StringComparison.Ordinal) ? Sigs.TryGetValue(u[3..], out var g) && g.Aspect == Aspect.Sz : Routes.ContainsKey(u);

    /// <summary>Polecenia blokady stacyjnej (adres – klucz bloku; uprawnienia stanowiska sprawdził system nadrzędny).</summary>
    CmdResult BlokadaStacyjnaPolecenie(string code, string id)
    {
        if (!L.BlokiStacyjne.TryGetValue(id, out var b)) return new(false, $"Nieznany blok blokady stacyjnej {id}");
        var s = BlokiSt[id];
        switch (code)
        {
            case "DN":
            case "DNSZ":
            case "ZZ":
            {
                if (code == "ZZ" ? !b.Zgoda : !b.Nakaz) return new(false, $"{b.Label} nie jest blokiem {(code == "ZZ" ? "zgody" : "nakazu")}");
                if (code == "DN" && b.NaSz) return new(false, $"{b.Label} to nakaz na sygnał zastępczy – polecenie DnSz");
                if (code == "DNSZ" && !b.NaSz) return new(false, $"{b.Label} nie jest nakazem na sygnał zastępczy – polecenie Dn");
                if (s.Stan != StanBs.Brak) return new(false, $"Blok {b.Label} nie jest w stanie podstawowym ({Opis(s)})");
                var why = WarunkiDania(b);
                if (why.Count > 0) return new(false, string.Join("; ", why));
                Przekaz(s, StanBs.Dany);
                return new(true, code == "ZZ" ? $"danie zgody {b.Label} – przeblokowywanie" : $"danie nakazu {b.Label} – przeblokowywanie");
            }
            case "ODN":
            case "ODNSZ":
            case "OZZ":
            case "ZOZ":
            {
                if (code == "OZZ" || code == "ZOZ" ? !b.Zgoda : !b.Nakaz) return new(false, $"Polecenie nie dotyczy bloku {b.Label} ({b.RodzajNazwa})");
                if ((code == "ODNSZ") != b.NaSz && code is "ODN" or "ODNSZ") return new(false, b.NaSz ? "Nakaz na Sz odwołuje polecenie oDnSz" : "Nakaz odwołuje polecenie oDn");
                if (s.Stan == StanBs.Dany || (s.Stan == StanBs.Przeblok && s.Cel == StanBs.Dany))
                {
                    Przekaz(s, StanBs.Brak);
                    return new(true, code == "ZOZ" ? "zwrot otrzymanej zgody" : "odwołanie niewykorzystanego " + (b.Zgoda ? "dania zgody" : "nakazu"));
                }
                // zwrot ręczny po wykorzystaniu i po doraźnym cofnięciu – stroną dającą, po zwolnieniu przebiegu (DO POTWIERDZENIA z właścicielem)
                if (s.Stan is StanBs.Wykorzystany or StanBs.Awaryjny && code != "ZOZ")
                {
                    if (s.Uzycie != null && UzycieTrwa(s.Uzycie)) return new(false, $"Blok {b.Label} – przebieg, który go wykorzystał, nie jest zwolniony");
                    Przekaz(s, StanBs.Brak); return new(true, $"zwrot bloku {b.Label} do stanu podstawowego");
                }
                return new(false, $"Blok {b.Label}: {Opis(s)} – nie ma czego odwołać");
            }
            case "ADN":
            case "AZZ":
            {
                if (code == "AZZ" ? !b.Zgoda : !b.Nakaz) return new(false, $"Polecenie nie dotyczy bloku {b.Label} ({b.RodzajNazwa})");
                if (s.Stan is StanBs.Brak or StanBs.Awaryjny) return new(false, $"Blok {b.Label}: {Opis(s)} – nie ma czego cofnąć");
                s.Stan = StanBs.Awaryjny; s.PrzeblokDo = 0;
                // sygnał zezwalający z przebiegu, który wykorzystał blok – „Stój” (przebieg zostaje utwierdzony); sygnał zastępczy – wyłączony
                if (s.Uzycie != null && UzycieTrwa(s.Uzycie))
                {
                    if (s.Uzycie.StartsWith("Sz:", StringComparison.Ordinal)) { var g = Sigs[s.Uzycie[3..]]; g.Aspect = Aspect.Stop; g.SzUntil = 0; }
                    else if (Routes.TryGetValue(s.Uzycie, out var r) && Sigs[r.Start].Aspect == Aspect.Train) { Sigs[r.Start].Aspect = Aspect.Stop; r.State = "stopped"; r.ManualStop = true; }
                }
                Alarm($"Blokada stacyjna: doraźnie cofnięto {b.RodzajNazwa} {b.Label} (wpis do książki kontroli urządzeń, Ie-20 § 19 ust. 6)", "Blokada stacyjna", id);
                return new(true, $"awaryjnie odwołano {b.RodzajNazwa} {b.Label}");
            }
        }
        return new(false, $"Polecenie „{code}” nieobsługiwane");
    }

    /// <summary>Warunki dania nakazu / zgody (Ie-20 § 19 ust. 3, Tabela 26): położenie zwrotnic, dodatkowa zgoda, brak nakazu sprzecznego.</summary>
    public List<string> WarunkiDania(BlokStacyjnyDef b)
    {
        var why = new List<string>();
        foreach (var (z, p) in b.Zwrotnice)
        {
            if (!Sws.TryGetValue(z, out var w)) continue;
            if (w.Pos != p || !SwControlled(z)) why.Add($"przestaw zwr. {Station.Lbl(z)} do „{p}” (warunek bloku {b.Label})");
            else if (ZwrotnicaTrzymana(z, p) is string inny) why.Add($"zwr. {Station.Lbl(z)} zamknięta blokiem {L.BlokiStacyjne[inny].Label} w położeniu przeciwnym");
        }
        foreach (var z in b.WymagaZgody)
            if (BlokiSt.TryGetValue(z, out var zs) && zs.Stan != StanBs.Dany) why.Add($"brak zgody {L.BlokiStacyjne[z].Label} nastawni {PostNazwa(L.BlokiStacyjne[z].Wyk)}");
        // dwie nastawnie dysponujące (Ie-20 § 19 ust. 2): czynna zgoda przeciwna wyklucza danie zgody w drugą stronę (para Dz-Oz w każdą stronę)
        foreach (var o in BlokadaStacyjnaJson.Przeciwne(L, b))
            if (BsCzynny(BlokiSt[o.Id]))
                why.Add($"czynna zgoda przeciwna {o.Label} ({PostNazwa(o.Wyk)} → {PostNazwa(o.Dysp)}, {Opis(BlokiSt[o.Id])}) – najpierw jej zwrot");
        // nakazy wzajemnie się wykluczające (Ie-104 pkt 20 ust. 3 lit. i): ten sam sygnalizator – czynny tylko jeden blok tego rodzaju
        foreach (var o in L.BlokiStacyjne.Values)
            if (o.Id != b.Id && o.Rodzaj == b.Rodzaj && o.Sygnaly.Intersect(b.Sygnaly).Any() && BsCzynny(BlokiSt[o.Id]))
                why.Add($"czynny blok sprzeczny {o.Label}");
        // przebieg w toku od sygnalizatora bloku – nakaz / zgoda dopiero po jego zwolnieniu (jednorazowość)
        if (!b.NaSz && Routes.Values.Any(r => r.Type == "P" && b.Sygnaly.Contains(r.Start) && (b.Konce.Count == 0 || b.Konce.Contains(r.End))))
            why.Add("nastawiony przebieg, którego dotyczy blok – najpierw zwolnienie");
        return why;
    }

    public static string Opis(BlokStacyjnyStan s) => s.Stan switch
    {
        StanBs.Przeblok => s.Cel == StanBs.Brak ? "przeblokowywanie (zwrot)" : "przeblokowywanie",
        StanBs.Dany => "dany", StanBs.Wykorzystany => "wykorzystany", StanBs.Awaryjny => "awaryjnie odwołany", _ => "stan podstawowy"
    };
}
