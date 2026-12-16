// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using LcsWidzew.Model;

using Cfg = LcsWidzew.Sim.Simulator.Cfg;

namespace LcsWidzew.Sim;

/// <summary>
/// Elektroniczna blokada samoczynna dwukierunkowa (Ie-20 § 20, Ie-104 § 8 pkt 17, § 12 pkt 3–4).
/// Polecenia: Wbl (żądanie kierunku WYJAZD), oWbl, Pzk (pozwolenie – kierunek PRZYJAZD), Zwbl (zwolnienie kierunku),
/// Stop / oStop (zamknięcie wyjazdu na szlak), AZK (awaryjna zmiana kierunku – polecenie specjalne).
/// </summary>
public partial class KomputerZaleznosci
{
    /// <summary>Koniec blokady obsługiwany z danego obrazu (dla szlaków wewnętrznych – ten po stronie wyświetlanego posterunku).</summary>
    public int EndIdx(BlockDef b, string page)
    {
        var pg = L.Pages.FirstOrDefault(p => p.Id == page);
        for (int i = 0; i < b.Ends.Count; i++) if (pg != null && pg.Posts.Contains(b.Ends[i].Post)) return i;
        return 0;
    }
    /// <summary>Kierunek blokady słownie: „wyjazd z X” (koniec o tym kierunku na zewnątrz) albo „przyjazd do X” (szlak jednostronny).</summary>
    public string DirText(BlockDef b, int dir)
    {
        if (dir == 0) return "neutralny";
        var i = EndIdxForDir(b, dir); if (i >= 0) return "wyjazd z " + (L.Posts.GetValueOrDefault(b.Ends[i].Post) ?? b.Ends[i].Post);
        var j = EndIdxForDir(b, -dir); return j >= 0 ? "przyjazd do " + (L.Posts.GetValueOrDefault(b.Ends[j].Post) ?? b.Ends[j].Post) : (dir > 0 ? "A→B" : "B→A");
    }
    public int EndIdxForDir(BlockDef b, int dir) { for (int i = 0; i < b.Ends.Count; i++) if (b.Ends[i].Outward == dir) return i; return -1; }

    /// <summary>Szczelina kontrolna kTor (SBL): czerwona, gdy przy ustawionym kierunku dowolny odstęp zajęty albo semafor odstępowy nie zezwala.</summary>
    public bool KTor(BlockDef b)
    {
        var bs = Blocks[b.Id];
        if (b.NoBlock || b.SemiAuto || b.SecsWE.Count < 2 || bs.Dir == 0) return false;
        return b.SecsWE.Any(SecOcc) || L.Signals.Values.Any(s => s.Szlak == b.Id && s.Type == "odstepowy" && s.Dir == bs.Dir && Sigs[s.Name].Aspect != Aspect.Train);
    }

    /// <summary>Półsamoczynna: blok końcowy możliwy na końcu e (pociąg przybył w całości, wjazd stwierdzony).</summary>
    public bool KoReady(BlockDef b, int e)
    {
        if (!b.SemiAuto || e >= b.Ends.Count) return false;
        var bs = Blocks[b.Id];
        if (bs.AwaitEnd != e || b.SecsWE.Any(SecOcc) || bs.FreeSince == 0) return false;
        // typ C: semafor wjazdowy zmienił obraz na „Stój” (Ie-20 § 20 ust. 7 pkt 3, ust. 8 pkt 5)
        if (b.TypC && !WjazdowyStoj(b, e)) return false;
        // semafor wjazdowy wrócił do „Stój” po najechaniu pociągu (samoczynnie) – warunek spełniony przez przejazd
        return bs.EntryOk[e] || bs.DKo[e];
    }

    bool WjazdowyStoj(BlockDef b, int e) => !Sigs.TryGetValue(b.Ends[e].EntrySig ?? "", out var es) || es.Aspect == Aspect.Stop;

    /// <summary>
    /// Blokada typu C: sygnał zezwalający na semaforze wjazdowym z szlaku tylko przy odblokowanym bloku końcowym, tj. po bloku
    /// początkowym posterunku wyprawiającego (Poradnik dla inspektorów UTK t. I, opis rys. 350: „blok końcowy … od którego zależą
    /// wskazania semafora wjazdowego”). DO POTWIERDZENIA z właścicielem – Ie-20 nie mówi tego wprost dla typu C (§ 20 ust. 9 pkt 2
    /// dotyczy innej odmiany). Zwraca przeszkodę albo null.
    /// </summary>
    public string WjazdBezBlokuKoncowego(string sig)
    {
        foreach (var b in L.Blocks.Values)
        {
            if (!b.TypC) continue;
            for (int e = 0; e < b.Ends.Count; e++)
                if (b.Ends[e].EntrySig == sig && Blocks[b.Id].AwaitEnd != e)
                    return $"blokada typu C {b.Id}: blok końcowy zablokowany – sygnał zezwalający na wjazd dopiero po bloku początkowym (Po) posterunku wyprawiającego";
        }
        return null;
    }

    /// <summary>Przeciwwtórność liniowa: po sygnale zezwalającym na wyjazd kolejny sygnał dopiero po bloku początkowym (Po).</summary>
    public bool PwlBlocks(string sz, int dir)
    {
        var b = L.Blocks[sz]; if (!b.SemiAuto) return false;
        int e = EndIdxForDir(b, dir);
        return e >= 0 && Blocks[sz].Pwl[e];
    }

    public bool BlockAllowsExit(string sz, int dir)
    {
        var b = L.Blocks[sz]; var bs = Blocks[sz];
        int e = EndIdxForDir(b, dir);
        if (e < 0) return false;
        if (b.NoBlock) return !bs.StopEnd[e] && !b.SecsWE.Any(SecOcc);                  // telefoniczne zapowiadanie – szlak wolny (zapowiedź telefoniczna)
        if (bs.AwaitEnd != null) return false;                                          // półsamoczynna – brak bloku końcowego
        return bs.Dir == dir && !bs.Busy && !bs.StopEnd[e] && !(b.Internal ? bs.StopEnd[1 - e] : bs.NbrStop) && !PierwszyOdstep(b, e).Any(SecOcc);
    }

    /// <summary>
    /// Tory od granicy posterunku (semafora wjazdowego w węźle <paramref name="node"/>) w kierunku <paramref name="dir"/> do wskaźnika W5
    /// tego kierunku – zasięg manewru na szlak. Granica przetaczania to W5, a bez niego semafor wjazdowy (wtedy null – manewru na szlak nie ma).
    /// Przed W5 nie może stać semafor tego kierunku ani rozjazd.
    /// </summary>
    public List<string> DoW5(string node, int dir)
    {
        var res = new List<string>(); string from = null;
        for (int k = 0; k < 200; k++)
        {
            var nx = Forward(node, dir, from); if (nx.Count != 1 || L.Nodes[node].Switch != null) return null;
            res.Add(nx[0].Edge); node = L.Other(nx[0].Edge, node); from = nx[0].Edge;
            if (L.W5.TryGetValue(node, out var w) && w.Dir == dir) return res;
            if (L.Nodes[node].Signals.Any(x => L.Signals[x].Dir == dir) || L.FarEnds.ContainsKey(node) || L.Boundaries.ContainsKey(node)) return null;
        }
        return null;
    }

    Dictionary<(string, int), List<string>> pierwszyOdstepCache = new();
    /// <summary>
    /// Odcinki pierwszego odstępu za końcem szlaku e (Dz.U. 2015 poz. 360: od posterunku zapowiadawczego do najbliższego semafora
    /// blokady samoczynnej tego kierunku): od granicy posterunku do pierwszego semafora odstępowego albo wjazdowego w kierunku wyjazdu,
    /// a bez nich – do granicy obszaru (cały szlak jest jednym odstępem). Odstęp może mieć kilka odcinków.
    /// </summary>
    public List<string> PierwszyOdstep(BlockDef b, int e)
    {
        if (pierwszyOdstepCache.TryGetValue((b.Id, e), out var c)) return c;
        var en = b.Ends[e]; int dir = en.Outward; var res = new List<string>();
        string node = en.Boundary, from = null;
        for (int k = 0; k < 500 && node != null; k++)
        {
            var nx = Forward(node, dir, from).FirstOrDefault(); if (nx == null) break;
            var sec = L.Edges[nx.Edge].Sec;
            if (!b.SecsWE.Contains(sec)) break;                     // koniec torów szlaku
            if (!res.Contains(sec)) res.Add(sec);
            node = L.Other(nx.Edge, node); from = nx.Edge;
            if (L.Nodes[node].Signals.Any(x => L.Signals[x].Dir == dir && L.Signals[x].Type is "odstepowy" or "wjazdowy")) break;
        }
        if (res.Count == 0 && b.SecsWE.Count > 0) res.Add(b.FirstSec(dir));
        return pierwszyOdstepCache[(b.Id, e)] = res;
    }

    public string DirText(BlockDef b, int dir, int endIdx)
    {
        if (dir == 0) return "stan neutralny";
        return dir == b.Ends[endIdx].Outward ? "kierunek WYJAZD" : "kierunek PRZYJAZD";
    }

    public List<string> BlockConds(BlockDef b)
    {
        var why = new List<string>();
        foreach (var sc in b.SecsWE) if (SecOcc(sc)) why.Add($"odstęp {sc} zajęty");
        foreach (var en in b.Ends) if (Sigs.TryGetValue(en.EntrySig, out var esg) && esg.Aspect != Aspect.Stop) why.Add($"semafor {en.EntrySig} nie wskazuje „Stój”");
        if (Routes.Values.Any(r => r.End == b.Id)) why.Add("nastawiony przebieg na szlak " + b.Id);
        if ((czasObliczenia != null ? ruchObliczenia : S.Trains != null) && TrainOnBlock(b.Id)) why.Add("pociąg na szlaku " + b.Id);
        return why;
    }

    /// <summary>Lampka TOR – szlak wolny, kierunek ustawiony, wszystkie sygnały odstępowe „wolna droga”.</summary>
    /// <summary>Pociąg na szlaku: odstęp w obszarze LCS zajęty przez pojazd (karty odcinków) albo meldunek sąsiada o pociągu przed granicą.</summary>
    public bool TrainOnBlock(string id) => L.Blocks[id].SecsWE.Any(sc => Secs[sc].TrainOcc) || (szlakSasiada != null ? szlakSasiada[id] : S.Otoczenie.SzlakZajetyUSasiada(id));

    public bool TorLamp(BlockDef b)
    {
        var bs = Blocks[b.Id];
        if (!b.Permission) return false;
        if (bs.Dir == 0 || bs.Busy) return false;
        if (b.SecsWE.Any(SecOcc)) return false;
        return L.Signals.Values.Where(s => s.Szlak == b.Id && s.Type == "odstepowy" && s.Dir == bs.Dir).All(s => Sigs[s.Name].Aspect == Aspect.Train);
    }

    void UpdateBlocksCore()
    {
        BlokadaStacyjnaCykl();
        foreach (var (id, bs) in Blocks)
        {
            var b = L.Blocks[id];
            if (bs.ReleaseUntil is double ru && T >= ru) { bs.ReleaseUntil = null; bs.Dir = 0; Log("Zdarzenie", "Kierunek blokady zwolniony – stan neutralny", "Blokada liniowa", id); }
            if (bs.AzkUntil is double au && T >= au) { bs.AzkUntil = null; bs.Dir = bs.AzkDir; bs.Req = null; Log("Zdarzenie", "Awaryjna zmiana kierunku zakończona", "Blokada liniowa", id); }
            // blokada półsamoczynna: blok początkowy po wjeździe pociągu, blok końcowy po przyjeździe (posterunek przyjmujący)
            if (b.SemiAuto)
            {
                bool occ = b.SecsWE.Any(SecOcc);
                // Pwl: sygnał zezwalający na wyjazd na szlak; po jego wygaszeniu możliwy blok początkowy Po
                for (int e = 0; e < b.Ends.Count; e++)
                {
                    int outw = b.Ends[e].Outward;
                    bool exitOpen = Routes.Values.Any(r => r.End == id && r.EndKind == "szlak" && L.Signals[r.Start].Dir == outw && Sigs[r.Start].Aspect == Aspect.Train);
                    if (exitOpen && !bs.Pwl[e]) { bs.Pwl[e] = true; bs.PoReady[e] = false; Log("Zdarzenie", $"Szlak {id}: przeciwwtórność liniowa (Pwl) – " + (b.Eap ? "po „Stój” na semaforze wyjazdowym szlak zablokuje się samoczynnie" : $"po wyprawieniu pociągu daj blok początkowy ({id} Po)"), "Blokada liniowa", id); }
                    if (bs.Pwl[e] && !exitOpen && !bs.PoReady[e])
                    {
                        bs.PoReady[e] = true;
                        // Eap: po wyświetleniu „Stój” na semaforze wyjazdowym obwód liniowy przerwany – strzałki czerwone, szlak zablokowany
                        // samoczynnie, bez przycisku Po (BSK „Przekaźnikowe blokady liniowe”, Eap)
                        if (b.Eap && bs.AwaitEnd == null) BlokPoczatkowy(id, b, bs, e, "sygnał wyjazdowy wygaszony – szlak zablokowany (blok początkowy samoczynny)");
                    }
                    // semafor wjazdowy wyświetlił sygnał zezwalający dla pociągu przyjmowanego z tego szlaku
                    if (bs.AwaitEnd == e && Sigs.TryGetValue(b.Ends[e].EntrySig ?? "", out var es) && es.Aspect == Aspect.Train) bs.EntryOk[e] = true;
                }
                // pociąg od posterunku sąsiedniego spoza LCS – jego blok początkowy przychodzi samoczynnie
                BlokPoczatkowySasiada(id, b, bs, occ);
                if (b.TypC) PozwolenieSasiadaTypC(id, b, bs);
                if (bs.AwaitEnd is int ae)
                {
                    if (occ) bs.FreeSince = 0;
                    else
                    {
                        if (bs.FreeSince == 0) { bs.FreeSince = T; if (ae >= 0) Log("Zdarzenie", $"Szlak {id} wolny – pociąg przybył; daj blok końcowy ({id} Ko)", "Blokada liniowa", id); }
                        if (ae < 0) { BlokKoncowySasiada(id, b, bs); if (b.Eap && bs.AwaitEnd == null) ZwolnijKierunekEap(id, bs); }
                        else if (!bs.EndAlarmed && T - bs.FreeSince > Cfg.ReqAlarmAfter)
                        { bs.EndAlarmed = true; var b2 = bs; Alarm($"Blokada {id}: pociąg przybył, brak bloku końcowego – szlak zablokowany ({id} Ko)", "Blokada liniowa", id, "bk" + id, warunek: WarunekAlarmu.BrakBlokuKoncowego); }
                    }
                }
            }
            var rq = bs.Req;
            if (rq == null) continue;
            // odpowiedź posterunku spoza obszaru LCS na nasze żądanie (Wbl)
            if (!b.Internal && rq.EndIdx == 0) OdpowiedzSasiada(id, b, bs, rq);
            // żądanie skierowane do dyżurnego LCS – alarm dopiero po dłuższym braku reakcji (Ie-104 § 7 ust. 3)
            bool toUs = rq.EndIdx == -1 || b.Internal;
            if (toUs && !rq.Alarmed && T - rq.At > Cfg.ReqAlarmAfter)
            {
                rq.Alarmed = true;
                var from = rq.EndIdx == -1 ? b.Nbr : Station.Lbl(b.Ends[rq.EndIdx].EntrySig) + " (" + (L.Posts.GetValueOrDefault(b.Ends[rq.EndIdx].Post) ?? "") + ")";
                Alarm($"Blokada {id}: żądanie pozwolenia od {from} oczekuje od {(T - rq.At) / 60:0} min{(rq.ForTrain != null ? " (pociąg " + rq.ForTrain + ")" : "")} – Pzk {id}", "Blokada liniowa", id, "req" + id, warunek: WarunekAlarmu.AktualneZadanieBlokady, zadanie: rq.Numer);
            }
        }
    }

    CmdResult BlockCmd(string code, string id, int e)
    {
        if (e < 0) { var bb = L.Blocks[id]; return new(false, $"Szlak {id} wewnętrzny – podaj, z którego posterunku wyjazd: " + string.Join(" albo ", bb.Ends.Select(x => $"„{id} {SystemNadrzedny.Codes[code].Code} {x.Post}”")) + " (albo E / W – w prawo / w lewo na obrazie)"); }
        var b = L.Blocks[id]; var bs = Blocks[id]; var my = b.Ends[e];
        // typ C (Ie-104 zał. pkt 7, BSK): Poz, Po, Ko, dPo, dKo – bez włączania, odwołania i zwalniania kierunku ani AZK; żądanie pozwolenia telefonicznie
        if (b.TypC && code is "WBL" or "OWBL" or "ZWBL" or "AZK" or "STOP" or "OSTOP")
            return new(false, $"Szlak {id}: {b.TypeShort} – brak polecenia {SystemNadrzedny.Codes[code].Code} (typ C: Poz, Po, Ko, dPo, dKo; pozwolenie oddaje blokiem Poz posterunek, który je ma)");
        // Eap (BSK, Ie-20 zał. pkt 16): Wbl, oWbl, Poz, Ko, dKo, dPo – bez Po (blok początkowy samoczynny), Pzk, Zwbl, AZK i Stop
        if (b.Eap && code is "PO" or "PZK" or "ZWBL" or "AZK" or "STOP" or "OSTOP")
            return new(false, $"Szlak {id}: {b.TypeShort} – brak polecenia {SystemNadrzedny.Codes[code].Code} (Eap: Wbl, oWbl, Poz, Ko, dKo, dPo{(code == "PO" ? "; blok początkowy samoczynny po „Stój” na semaforze wyjazdowym" : "")})");
        if (b.Eap && code is "POZ" or "OWBL" or "DPO") return EapCmd(code, id, b, bs, e);
        if (code == "POZ" && b.OneWay)
            return new(false, $"Szlak {id}: {b.TypeShort} – bez bloku pozwolenia, kierunek stały ({DirText(b, b.DefDir)})");
        if (code is "WBL" or "OWBL" or "PZK" or "ZWBL" or "AZK" && !b.Permission)
            return new(false, b.NoBlock ? $"Szlak {id}: telefoniczne zapowiadanie – brak blokady liniowej i kierunku"
                                        : $"Szlak {id}: {b.TypeShort} – bez bloku pozwolenia, kierunek stały ({DirText(b, b.DefDir)})");
        if (code is "BKON" or "PO" or "POZ" or "DPO" or "DKO" && !b.SemiAuto)
            return new(false, $"Szlak {id}: {b.TypeShort} – przyciski Po, Ko, Poz, dPo, dKo dotyczą blokady półsamoczynnej");
        // typ C: Pzk = blok pozwolenia (Ie-104 zał. pkt 7 „Danie pozwolenia na ustawienie kierunku PRZYJAZD”) – bez żądania drugiej strony
        if (b.TypC && code == "PZK") code = "POZ";
        if (code == "BKON")
        {
            if (bs.AwaitEnd == null) return new(false, "Szlak nie jest zablokowany blokiem początkowym (Po)");
            if (bs.AwaitEnd != e) return new(false, "Blok końcowy (Ko) daje posterunek przyjmujący pociąg");
            if (b.SecsWE.Any(SecOcc)) return new(false, "Szlak zajęty – pociąg nie przybył w całości (sprawdź sygnały końca pociągu)");
            if (bs.FreeSince == 0) return new(false, "Nie stwierdzono przejazdu pociągu przez szlak");
            if (b.TypC && !WjazdowyStoj(b, e))
                return new(false, $"Semafor wjazdowy {Station.Lbl(my.EntrySig)} nie wskazuje „Stój” – Ko po zmianie obrazu na „Stój” (Ie-20 § 20 ust. 7 pkt 3)");
            if (!bs.EntryOk[e] && !bs.DKo[e]) return new(false, "Nie stwierdzono wjazdu na sygnał zezwalający – przy wjeździe na sygnał zastępczy lub rozkaz pisemny użyj dKo przed wjazdem pociągu");
            bs.AwaitEnd = null; bs.EntryOk[e] = false; bs.DKo[e] = false;
            if (b.Eap) { ZwolnijKierunekEap(id, bs); return new(true, "blok końcowy (Ko) – szlak wolny, zwalnianie kierunku (stan neutralny)"); }
            return new(true, "blok końcowy (Ko) – szlak wolny, blok początkowy sąsiada odblokowany");
        }
        if (code == "PO")
        {
            if (bs.AwaitEnd != null) return new(false, "Szlak już zablokowany blokiem początkowym");
            if (bs.Dir != my.Outward) return new(false, "Brak pozwolenia (kierunku) na wyprawienie pociągu z tej strony");
            if (!bs.PoReady[e])
                return new(false, bs.Pwl[e] ? "Sygnał zezwalający na wyjazd jeszcze wyświetlony – Po po jego wygaszeniu" : "Nie wyprawiono pociągu na sygnał zezwalający – przy wyjeździe na sygnał zastępczy lub rozkaz pisemny użyj dPo");
            int recv = BlokPoczatkowy(id, b, bs, e, null);
            return new(true, "blok początkowy (Po) – szlak zablokowany do bloku końcowego (Ko) " + (recv < 0 ? b.Nbr : "na drugim końcu"));
        }
        if (code == "DPO")
        {
            if (bs.AwaitEnd != null) return new(false, "Szlak już zablokowany blokiem początkowym");
            if (b.TypC && bs.Dir != my.Outward) return new(false, "Brak pozwolenia (kierunku) na wyprawienie pociągu z tej strony");
            bs.Pwl[e] = false; bs.PoReady[e] = true; bs.DPoCount++;
            return new(true, $"dPo – przeciwwtórność odwzbudzona, możliwy blok początkowy (licznik dPo: {bs.DPoCount})");
        }
        if (code == "DKO")
        {
            if (bs.AwaitEnd != e) return new(false, "dKo przed wjazdem pociągu, dla którego szlak zablokowano blokiem początkowym");
            bs.DKo[e] = true; bs.DKoCount++;
            return new(true, $"dKo – wjazd na sygnał zastępczy / rozkaz pisemny; po wjeździe pociągu daj Ko (licznik dKo: {bs.DKoCount})");
        }
        if (code == "POZ")
        {
            // blok pozwolenia: stacja mająca pozwolenie oddaje je sąsiedniej (odpowiedź na Wbl albo z własnej inicjatywy)
            if (bs.AwaitEnd != null) return new(false, "Szlak zablokowany – pociąg w drodze");
            if (bs.Pwl[e]) return new(false, "Przeciwwtórność liniowa (Pwl) – najpierw blok początkowy");
            // typ C: blok pozwolenia blokuje tylko posterunek, który ma pozwolenie (Poradnik UTK t. I, opis rys. 350; Ie-20 § 20 ust. 8 pkt 7)
            if (b.TypC && bs.Dir != my.Outward) return new(false, "Pozwolenie ma druga strona – blok pozwolenia (Pzk) daje posterunek, który ma pozwolenie");
            if (bs.Dir != 0 && bs.Dir != my.Outward && bs.Req == null) return new(false, "Pozwolenie ma druga strona");
            if (b.Ends.Count < 2 && !b.Internal && bs.Dir != my.Outward && bs.Req == null) return new(false, "Brak pozwolenia do oddania");
            { var why = BlockConds(b); if (why.Count > 0) return new(false, why[0]); }
            bs.Dir = -my.Outward; bs.Req = null;
            return new(true, "blok pozwolenia (Poz) – pozwolenie oddane, kierunek PRZYJAZD");
        }
        switch (code)
        {
            case "WBL":
                if (bs.Dir == my.Outward && !bs.Busy) return new(false, "Kierunek WYJAZD już ustawiony");
                if (b.Internal)
                {
                    // szlak między posterunkami LCS – oba końce obsługuje ten sam dyżurny: kierunek ustawiany jednym poleceniem
                    if (bs.Busy) return new(false, "Trwa zmiana stanu blokady");
                    { var why = BlockConds(b); if (why.Count > 0) return new(false, why[0] + " (§20 ust. 4)"); }
                    bs.Dir = my.Outward; bs.Req = null;
                    var to = b.Ends.Count > 1 ? b.Ends[1 - e].Post : "";
                    return new(true, $"kierunek: wyjazd z {L.Posts.GetValueOrDefault(my.Post) ?? my.Post} do {L.Posts.GetValueOrDefault(to) ?? to} (szlak wewnętrzny LCS)");
                }
                if (bs.Req != null) return new(false, bs.Req.EndIdx == e ? "Żądanie już wysłane" : "Oczekuje żądanie z przeciwnej strony – Pzk");
                if (bs.Busy) return new(false, "Trwa zmiana stanu blokady");
                { var why = BlockConds(b); if (why.Count > 0) return new(false, why[0] + " (§20 ust. 4)"); }
                bs.Req = new BlockReq { Numer = ++numerZadania, EndIdx = e, At = T };
                return new(true, b.Internal ? $"żądanie kierunku WYJAZD – oczekuje na pozwolenie (Pzk) od strony {Station.Lbl(b.Ends[1 - e].EntrySig)}" : "żądanie pozwolenia wysłane do " + b.Nbr);
            case "OWBL":
                if (bs.Req == null || bs.Req.EndIdx != e) return new(false, "Brak własnego żądania");
                bs.Req = null; return new(true, "żądanie odwołane");
            case "PZK":
                if (bs.Req == null || bs.Req.EndIdx == e) return new(false, "Brak żądania pozwolenia ze strony przeciwnej");
                { var why = BlockConds(b); if (why.Count > 0) return new(false, why[0] + " (§20 ust. 4)"); }
                bs.Dir = -my.Outward; bs.Req = null;
                return new(true, "dano pozwolenie – kierunek PRZYJAZD");
            case "ZWBL":
                if (bs.Dir == 0) return new(false, "Blokada w stanie neutralnym");
                { var why = BlockConds(b); if (why.Count > 0) return new(false, why[0]); }
                bs.ReleaseUntil = T + Cfg.BlockRelease; return new(true, "zwalnianie kierunku");
            case "STOP": bs.StopEnd[e] = true; return new(true, "wyjazd na szlak zamknięty (lampka STOP)");
            case "OSTOP": bs.StopEnd[e] = false; return new(true, "odwołano zamknięcie wyjazdu");
            case "AZK":
                bs.AzkUntil = T + Cfg.AzkTime; bs.AzkDir = -my.Outward; bs.Req = null;
                return new(true, "awaryjna zmiana kierunku na PRZYJAZD");
        }
        return new(false, "Nieobsługiwane polecenie blokady");
    }

    /// <summary>Blok początkowy od końca e: szlak zablokowany do bloku końcowego drugiego końca (-1 – sąsiad spoza LCS). Zwraca koniec przyjmujący.</summary>
    int BlokPoczatkowy(string id, BlockDef b, BlockState bs, int e, string log)
    {
        int recv = b.Ends.Count > 1 ? 1 - e : -1;
        bs.Pwl[e] = false; bs.PoReady[e] = false; bs.AwaitEnd = recv; bs.FreeSince = 0; bs.EndAlarmed = false;
        if (recv >= 0) { bs.EntryOk[recv] = false; bs.DKo[recv] = false; }
        if (log != null) Log("Zdarzenie", $"Szlak {id}: {log}", "Blokada liniowa", id);
        return recv;
    }

    /// <summary>Eap: po bloku końcowym (albo rezygnacji z kierunku) proces zwalniania – strzałki migają, potem stan neutralny (BSK, Eap).</summary>
    void ZwolnijKierunekEap(string id, BlockState bs)
    {
        if (bs.ReleaseUntil != null) return;
        bs.ReleaseUntil = T + Cfg.BlockRelease; bs.Req = null;
        Log("Zdarzenie", $"Szlak {id}: zwalnianie kierunku blokady – stan neutralny", "Blokada liniowa", id);
    }

    /// <summary>
    /// Eap (BSK „Przekaźnikowe blokady liniowe”): Poz – pozwolenie na żądanie (Wbl) drugiej strony; oWbl – odwołanie żądania przed Poz
    /// albo rezygnacja z niewykorzystanego kierunku; dPo – po wyjeździe na sygnał zastępczy / rozkaz pisemny szlak zablokowany od razu.
    /// </summary>
    CmdResult EapCmd(string code, string id, BlockDef b, BlockState bs, int e)
    {
        var my = b.Ends[e];
        switch (code)
        {
            case "POZ":
                if (bs.AwaitEnd != null) return new(false, "Szlak zablokowany – pociąg w drodze");
                if (bs.Busy) return new(false, "Trwa zwalnianie kierunku blokady");
                if (bs.Req == null || bs.Req.EndIdx == e) return new(false, "Brak żądania pozwolenia (Wbl) ze strony przeciwnej – w Eap pozwolenie (Poz) daje się na żądanie");
                { var why = BlockConds(b); if (why.Count > 0) return new(false, why[0] + " (§20 ust. 4)"); }
                bs.Dir = -my.Outward; bs.Req = null;
                return new(true, "blok pozwolenia (Poz) – pozwolenie dane, kierunek PRZYJAZD");
            case "OWBL":
                if (bs.Req != null && bs.Req.EndIdx == e) { bs.Req = null; return new(true, "żądanie pozwolenia odwołane (oWbl)"); }
                if (bs.Busy) return new(false, "Trwa zwalnianie kierunku blokady");
                if (bs.Dir == 0) return new(false, "Brak żądania i włączonego kierunku");
                if (bs.AwaitEnd != null || bs.Pwl.Any(x => x)) return new(false, "Kierunek wykorzystany (sygnał na szlak był podany) – zwolni go blok końcowy (Ko)");
                if (bs.Dir != my.Outward && !b.Internal) return new(false, $"Kierunek zwalnia najpierw stacja, która żądała pozwolenia ({b.Nbr})");
                { var why = BlockConds(b); if (why.Count > 0) return new(false, why[0]); }
                ZwolnijKierunekEap(id, bs);
                // w Eap Wbl wyciąga się kolejno na obu stacjach; sąsiad spoza LCS potwierdza samoczynnie (UPROSZCZENIE)
                return new(true, "oWbl – rezygnacja z niewykorzystanego kierunku, zwalnianie kierunku" + (b.Internal ? "" : $" (potwierdzenie {b.Nbr})"));
            case "DPO":
                if (bs.AwaitEnd != null) return new(false, "Szlak już zablokowany");
                if (bs.Busy || bs.Dir != my.Outward) return new(false, "dPo tylko przy ustalonym kierunku na wyjazd (po Wbl i Poz sąsiada)");
                if (bs.Pwl[e]) return new(false, "dPo zbędne – sygnał zezwalający podany, szlak zablokuje się po „Stój”");
                bs.DPoCount++;
                BlokPoczatkowy(id, b, bs, e, null);
                return new(true, $"dPo – wyjazd na sygnał zastępczy / rozkaz pisemny, szlak zablokowany do bloku końcowego (licznik dPo: {bs.DPoCount})");
        }
        return new(false, "Nieobsługiwane polecenie blokady");
    }
}
