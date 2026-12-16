// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text;
using LcsWidzew.Model;

namespace LcsWidzew.Sim;

/// <summary>Test bez interfejsu: LcsWidzew.exe --selftest [plik_wyjściowy]</summary>
public static class SelfTest
{
    public static void Run(string stationPath, string outPath, SimulatorOptions options = null)
    {
        var sb = new StringBuilder();
        var sw0 = System.Diagnostics.Stopwatch.StartNew();
        void Prog(string m) => File.AppendAllText(outPath + ".postep", $"{sw0.Elapsed.TotalSeconds:0.0}s {m}{(char)10}");
        Prog("start");
        var st = Station.Load(stationPath); Prog("wczytano");
        var sim = new Simulator(st, options: options); Prog("tablica przebiegów");
        var tr = new Trains(sim);
        sb.AppendLine($"Węzły {st.Nodes.Count}, krawędzie {st.Edges.Count}, zwrotnice {st.Switches.Count}, semafory {st.Signals.Count}, odcinki {st.Sections.Count}");
        foreach (var e in st.Edges.Values) if (Math.Abs(st.Nodes[e.A].X - st.Nodes[e.B].X) < 0.5) sb.AppendLine("UWAGA krawędź pionowa: " + e.Id + " " + e.Sec);
        int n = 0;
        foreach (var (k, v) in sim.RouteTable.OrderBy(x => x.Key))
        {
            n += v.Count;
            sb.AppendLine($"{k,-10} " + string.Join(", ", v.Select(r => r.Type + "→" + r.End + "[" + string.Join(" ", r.Sw.Select(q => q.Num + q.Pos)) + "]")));
        }
        sb.AppendLine("Przebiegów: " + n);

        sim.User = new User { Name = "test", Role = "dyżurny ruchu" };
        tr.Load("podstawowy");
        // Scenariusz z tablicy przebiegów wczytanego układu (bez nazw konkretnej stacji):
        // dla każdego szlaku jeden przebieg wyjazdowy (z Wbl / Pzk), dla każdego semafora wjazdowego jeden wjazd, jeden manewr.
        string PageOf(string key) { var p = Station.PostOf(key); return st.Pages.FirstOrDefault(x => x.Posts.Contains(p))?.Id ?? sim.Page; }
        CmdResult Ex(string page, string c, bool log = true)
        {
            sim.Page = page; var r = sim.Exec(c);
            if (log) sb.AppendLine($"{sim.Clock()} [{page}] > {c}: {(r.Ok ? "OK" : "ODRZ")} {r.Msg}");
            return r;
        }
        string Cmd(RouteDef r) => $"{r.Start} {r.End} {(r.Type == "M" ? "Manewr" : "Pociąg")}";
        var basic = sim.RouteTable.Values.SelectMany(v => v).Where(r => r.Variant == 0).ToList();
        var todo = new List<RouteDef>();
        foreach (var g in basic.Where(r => r.Type == "P" && r.EndKind == "szlak").GroupBy(r => r.End).OrderBy(g => g.Key)) todo.Add(g.OrderBy(r => r.Start).First());
        foreach (var g in basic.Where(r => r.Type == "P" && r.EndKind != "szlak" && st.Signals.TryGetValue(r.Start, out var s) && s.Type == "wjazdowy").GroupBy(r => r.Start).OrderBy(g => g.Key)) todo.Add(g.OrderBy(r => r.End).First());
        var man = basic.Where(r => r.Type == "M" && st.Signals.TryGetValue(r.Start, out var s) && s.Type != "wjazdowy").OrderBy(r => r.Id).FirstOrDefault(); if (man != null) todo.Add(man);
        sb.AppendLine($"Scenariusz: {todo.Count} przebiegów do nastawienia (szlaki {todo.Count(r => r.EndKind == "szlak")}, wjazdy {todo.Count(r => r.Type == "P" && r.EndKind != "szlak")}, manewry {(man != null ? 1 : 0)})");
        var done = new HashSet<RouteDef>(); var ok = new HashSet<string>(); var failed = new Dictionary<RouteDef, string>(); var lastWbl = new Dictionary<string, double>();
        bool conflictChecked = false; int conflictOk = 0, conflictTotal = 0;
        var naruszenia = new Dictionary<string, string>(); int kontroli = 0;
        int pipOk = 0, pipTot = 0, pipObce = 0; var pipBledy = new List<string>();
        for (int i = 0; i < 4 * 900; i++)
        {
            sim.Tick(0.25);
            if (i % 8 == 0)
            {
                // kontrola zależności na żywo (niezmienniki KZ) – co 2 s scenariusza
                kontroli++; foreach (var k in KzPodglad.Kontrola(sim, out _).Where(k => k.Poziom == "naruszenie")) naruszenia.TryAdd(k.Tekst, sim.Clock());
                // PIP (system nadrzędny, po zajętościach) a położenie pociągów w terenie
                var okna = sim.Nadrzedny.Pip.Okna();
                foreach (var t in tr.List.Where(t => t.Window != null))
                {
                    pipTot++;
                    if (okna.GetValueOrDefault(t.Window)?.Contains(t.Num) == true) pipOk++;
                    else if (pipBledy.Count < 12) pipBledy.Add($"{sim.Clock()} {t.Num}: pociąg na {t.Window}, PIP {string.Join(", ", sim.Nadrzedny.Pip.Numery.Where(x => x.Nr == t.Num).Select(x => $"czoło {x.Czolo}, okno {x.Okno ?? "–"}").DefaultIfEmpty("brak numeru"))}");
                }
                pipObce += okna.Values.SelectMany(x => x).Count(n => !tr.List.Any(t => t.Num == n && t.Window != null));
            }
            if (i % 20 != 0) continue;
            // posterunki sąsiednie i drugi koniec szlaku wewnętrznego dają pozwolenie
            foreach (var (id, bs) in sim.Blocks)
            {
                if (bs.Req == null) continue;
                var b = st.Blocks[id];
                if (bs.Req.EndIdx == -1) Ex(PageOf(b.Ends[0].Post + ":"), id + (b.Eap ? " Poz" : " Pzk"));
                else if (b.Internal) Ex(PageOf(b.Ends[1 - bs.Req.EndIdx].Post + ":"), id + (b.Eap ? " Poz" : " Pzk"));
            }
            // przebieg nastawiony (sygnał zezwalający) – sprawdzony, zwolnij go, żeby zrobić miejsce kolejnym
            foreach (var ru in sim.Routes.Values.Where(x => x.State == "set" && todo.Any(r => r.Id == x.Id) && !ok.Contains(x.Id)).ToList())
            {
                ok.Add(ru.Id);
                sb.AppendLine($"{sim.Clock()} nastawiony {ru.Id}, sygnał {sim.Sigs[ru.Start].Aspect}");
                sim.Page = PageOf(ru.Start);
                var rr = sim.Exec($"{ru.Start} {(ru.Type == "M" ? "ZDM" : "ZDP")}", true);
                if (!rr.Ok) sb.AppendLine($"   zwolnienie {ru.Id}: ODRZ {rr.Msg}");
            }
            foreach (var r in todo.Where(r => !done.Contains(r)).ToList())
            {
                if (failed.ContainsKey(r) || sim.Sigs[r.Start].Route != null) continue;
                var page = PageOf(r.Start);
                if (r.EndKind == "szlak" && !sim.BlockAllowsExit(r.End, st.Signals[r.Start].Dir))
                {
                    if (sim.T - lastWbl.GetValueOrDefault(r.End, -1e9) > 60)
                    {
                        lastWbl[r.End] = sim.T;
                        var w = Ex(page, $"{r.End} Wbl {(st.Signals[r.Start].Dir > 0 ? "E" : "W")}");
                        if (!w.Ok && (w.Msg.StartsWith("Nieznan") || st.Blocks[r.End].Ends.Count == 1 && st.Blocks[r.End].Type is "sbl1" or "pol1")) failed[r] = "Wbl: " + w.Msg;
                    }
                    continue;
                }
                if (sim.WhyNot(r).Count > 0) continue;   // poczekaj, aż droga się zwolni
                var res = Ex(page, Cmd(r));
                if (res.Ok) done.Add(r); else if (res.Msg.StartsWith("Nieznan")) failed[r] = res.Msg;
            }
            // kontrola zależności: drugi przebieg z sygnalizatora będącego już początkiem przebiegu musi zostać odrzucony
            if (!conflictChecked && done.Count > 0)
            {
                conflictChecked = true;
                foreach (var d in done.ToList())
                {
                    var other = basic.FirstOrDefault(x => x.Start == d.Start && x.Id != d.Id && x.Type == d.Type);
                    if (other == null) continue;
                    conflictTotal++;
                    var r = Ex(PageOf(other.Start), Cmd(other), false);
                    sb.AppendLine($"{sim.Clock()} kontrola: {Cmd(other)} przy nastawionym {d.Id}: {(r.Ok ? "PRZYJĘTE – BŁĄD" : "odrzucone (dobrze)")} {r.Msg}");
                    if (!r.Ok) conflictOk++;
                }
            }
            if (i % 200 == 0) Prog($"krok {i} T={sim.T:0} pociągi {tr.List.Count} nastawione {done.Count}/{todo.Count}");
        }
        Prog("koniec pętli");
        sb.AppendLine($"WYNIK: nastawione {ok.Count} z {todo.Count} przebiegów; kontrola zależności {conflictOk} z {conflictTotal}");
        sb.AppendLine($"KONTROLA KZ NA ŻYWO: {kontroli} kontroli w trakcie scenariusza, naruszeń: {naruszenia.Count}");
        foreach (var (t, c) in naruszenia) sb.AppendLine($"   naruszenie {c}: {t}");
        sb.AppendLine($"PIP: numer w oknie pociągu {pipOk} z {pipTot} kontroli, numery bez pociągu w oknie: {pipObce}");
        foreach (var x in pipBledy) sb.AppendLine("   PIP " + x);
        {
            // kontrola musi wykrywać naruszenia: celowo zepsuty stan KZ (osobny symulator)
            var ns = new Simulator(st, options: options) { User = sim.User }; int wyk = 0;
            var sg = st.Signals.Values.First(x => x.Type == "wyjazdowy").Name;
            ns.Sigs[sg].Aspect = Aspect.Train;
            if (KzPodglad.Kontrola(ns, out _).Any(k => k.Poziom == "naruszenie" && k.Tekst.Contains("bez nastawionego przebiegu"))) wyk++;
            ns.Sigs[sg].Aspect = Aspect.Stop;
            var pr = ns.RouteTable.Values.SelectMany(v => v).FirstOrDefault(r => r.Type == "P" && r.Sw.Count > 0 && ns.WhyNot(r).Count == 0);
            if (pr != null)
            {
                ns.Page = PageOf(pr.Start); ns.Exec(Cmd(pr), false);
                for (int k = 0; k < 160 && !ns.Routes.Values.Any(x => x.Id == pr.Id && x.State == "set"); k++) ns.Tick(0.25);
                var (num, pos) = pr.Sw[0]; ns.Sws[num].Pos = pos == "+" ? "-" : "+";     // „zgubione” położenie zwrotnicy w KZ
                if (KzPodglad.Kontrola(ns, out _).Any(k => k.Poziom == "naruszenie" && k.Tekst.Contains(Station.Lbl(num)))) wyk++;
            }
            sb.AppendLine($"KONTROLA KZ – wykrywanie celowych naruszeń: {wyk} z 2");
        }
        // ochrona boczna (poradnik UTK 1.5.8, Tabela 22) – osobny symulator bez pociągów
        {
            var fs = new Simulator(st, options: options) { User = sim.User };
            var all = fs.RouteTable.Values.SelectMany(v => v).ToList();
            int withFlank = all.Count(r => r.Flank.Count > 0), fOk = 0, fTot = 0;
            void F(bool c, string m) { fTot++; if (c) fOk++; sb.AppendLine($"ochrona boczna: {(c ? "OK  " : "BŁĄD")} {m}"); }
            var fr = all.Where(r => r.Variant == 0 && r.Type == "P" && r.EndKind == "sig" && r.Flank.Any(f => f.Kind == "sw")).FirstOrDefault(r => fs.WhyNot(r).Count == 0);
            if (fr != null)
            {
                var f = fr.Flank.First(x => x.Kind == "sw");
                fs.Page = PageOf(fr.Start); var res = fs.Exec(Cmd(fr));
                for (int k = 0; k < 160 && !fs.Routes.Values.Any(x => x.Id == fr.Id && x.State == "set"); k++) fs.Tick(0.25);
                sb.AppendLine($"ochrona boczna: przebieg {fr.Id}: {(res.Ok ? "OK" : "ODRZ " + res.Msg)}, ochrona: {fr.FlankText}");
                F(fs.Sws[f.Id].Pos == f.Pos && fs.Sws[f.Id].Flank.Count == 1 && fs.Routes.Values.Any(x => x.Id == fr.Id && x.State == "set"), $"zwr. {Station.Lbl(f.Id)} przestawiona do „{f.Pos}” i utwierdzona w ochronie, sygnał zezwalający");
                fs.Page = PageOf(f.Id); var mv = fs.Exec($"{f.Id} {(f.Pos == "+" ? "Minus" : "Plus")}");
                F(!mv.Ok, $"przestawienie zwrotnicy ochronnej odrzucone: {mv.Msg}");
                var r2 = all.FirstOrDefault(r => r.Sw.Any(q => q.Num == f.Id && q.Pos != f.Pos));
                if (r2 != null) F(fs.WhyNot(r2).Any(x => x.Contains("ochronie bocznej")), $"przebieg {r2.Id} (zwr. {Station.Lbl(f.Id)} w drugim położeniu) zablokowany ochroną boczną");
                fs.Page = PageOf(fr.Start); fs.Exec($"{fr.Start} ZDP", true); fs.Tick(0.25);
                F(fs.Sws[f.Id].Flank.Count == 0, "po zwolnieniu przebiegu zwrotnica ochronna wolna");
            }
            sb.AppendLine($"OCHRONA BOCZNA: przebiegi z ochroną {withFlank} z {all.Count}; kontrola {fOk} z {fTot}");
        }
        // pierwszy odstęp za stacją (Dz.U. 2015 poz. 360): zezwolenie na wyjazd sprawdza wszystkie jego odcinki – do pierwszego semafora odstępowego
        {
            var os = new Simulator(st, options: options) { User = sim.User }; int oOk = 0, oTot = 0;
            void O(bool c, string m) { oTot++; if (c) oOk++; else sb.AppendLine($"pierwszy odstęp: BŁĄD {m}"); }
            foreach (var b in st.Blocks.Values.Where(x => !x.NoBlock && x.SecsWE.Count > 0))
                for (int e = 0; e < b.Ends.Count; e++)
                {
                    int dir = b.Ends[e].Outward; var po = os.Kz.PierwszyOdstep(b, e);
                    var dalsze = st.Signals.Values.Where(s => s.Szlak == b.Id && s.Type == "odstepowy" && s.Dir == dir).SelectMany(s => os.Kz.OdstepSecs(s.Name)).ToHashSet();
                    O(po.Count > 0 && !po.Any(dalsze.Contains), $"szlak {b.Id} koniec {b.Ends[e].Label}: odcinki {string.Join(",", po)} – nie zachodzą na odstępy semaforów odstępowych");
                    var bs = os.Blocks[b.Id]; int dawny = bs.Dir; bs.Dir = dir;
                    if (os.BlockAllowsExit(b.Id, dir))
                    {
                        var sc = os.Secs[po[^1]]; sc.Fault = "occ";
                        O(!os.BlockAllowsExit(b.Id, dir), $"szlak {b.Id} koniec {b.Ends[e].Label}: zajęty {po[^1]} (ostatni odcinek pierwszego odstępu) – wyjazd zabroniony");
                        sc.Fault = null;
                    }
                    bs.Dir = dawny;
                }
            sb.AppendLine($"PIERWSZY ODSTĘP: kontrola {oOk} z {oTot}");
        }
        // blokada typu C (Ie-104 § 8 pkt 19 i zał. pkt 7, Ie-20 § 20 ust. 7–8): szlak zewnętrzny układu na próbę jako c1 / c (tylko w pamięci)
        {
            int cOk = 0, cTot = 0;
            void C(bool c, string m) { cTot++; if (c) cOk++; sb.AppendLine($"typ C: {(c ? "OK  " : "BŁĄD")} {m}"); }
            var p0 = sim.RouteTable.Values.SelectMany(v => v).Where(r => r.Variant == 0 && r.Type == "P").ToList();
            var kand = st.Blocks.Values.Where(b => !b.Internal && b.Ends.Count == 1 && b.SecsWE.Count > 0).OrderBy(b => b.Id)
                .Select(b => (B: b, Wy: p0.Where(r => r.EndKind == "szlak" && r.End == b.Id).OrderBy(r => r.Id).FirstOrDefault(),
                                    Wj: p0.Where(r => r.Start == b.Ends[0].EntrySig && r.EndKind != "szlak").OrderBy(r => r.Id).FirstOrDefault()))
                .FirstOrDefault(x => x.Wy != null && x.Wj != null);
            if (kand.B != null)
            {
                var b = kand.B; var typ0 = b.Type; int dir0 = b.DefDir, outw = b.Ends[0].Outward; var id = b.Id;
                sb.AppendLine($"typ C: szlak {id} na próbę (wyjazd {kand.Wy.Id}, wjazd {kand.Wj.Id})");
                Simulator Nowy(string typ, int defDir) { b.Type = typ; b.DefDir = defDir; return new Simulator(st, options: options) { User = sim.User }; }
                CmdResult X(Simulator s, string c, bool conf = false) { s.Page = PageOf(b.Ends[0].EntrySig); var r = s.Exec(c, conf); sb.AppendLine($"typ C:   > {c}: {(r.Ok ? "OK" : "ODRZ")} {r.Msg}"); return r; }
                void Czekaj(Simulator s, double sek) { for (double t = 0; t < sek; t += 0.25) s.Tick(0.25); }
                bool Nastaw(Simulator s, RouteDef r) { X(s, Cmd(r)); for (int k = 0; k < 240 && s.Sigs[r.Start].Aspect != Aspect.Train; k++) s.Tick(0.25); return s.Sigs[r.Start].Aspect == Aspect.Train; }
                void Zwolnij(Simulator s, RouteDef r) { X(s, $"{r.Start} ZDP", true); Czekaj(s, 1); }
                void Zajmij(Simulator s, bool z) { foreach (var sc in b.SecsWE) s.Secs[sc].Fault = z ? "occ" : null; Czekaj(s, 0.5); }
                try
                {
                    // jednokierunkowa, wyjazd od tej stacji: Pwl → Po → szlak zablokowany → Ko sąsiada
                    var s1 = Nowy("c1", outw);
                    C(!X(s1, $"{id} Wbl").Ok & !X(s1, $"{id} Pzk").Ok & !X(s1, $"{id} Poz").Ok, "jednokierunkowa: Wbl, Pzk, Poz odrzucone");
                    C(!X(s1, $"{id} Zwbl").Ok & !X(s1, $"{id} Stop").Ok, "typ C: bez Zwbl i Stop (Ie-104 zał. pkt 7)");
                    C(!X(s1, $"{id} Po").Ok, "Po przed wyprawieniem pociągu odrzucony");
                    C(Nastaw(s1, kand.Wy), $"wyjazd {kand.Wy.Id}: sygnał zezwalający");
                    Czekaj(s1, 0.5);
                    C(s1.Blocks[id].Pwl[0], "Pwl po sygnale zezwalającym na wyjazd");
                    C(!X(s1, $"{id} Po").Ok, "Po przy wyświetlonym sygnale odrzucony");
                    Zwolnij(s1, kand.Wy);
                    C(X(s1, $"{id} Po").Ok && s1.Blocks[id].AwaitEnd == -1, "Po po wygaszeniu sygnału – szlak zablokowany do Ko sąsiada");
                    C(s1.WhyNot(kand.Wy).Count > 0, "kolejny wyjazd zablokowany do bloku końcowego");
                    Czekaj(s1, Simulator.Cfg.NbrDelay + 2);
                    C(s1.Blocks[id].AwaitEnd == null, "Ko sąsiada – szlak wolny, blok początkowy odblokowany");
                    // jednokierunkowa, wjazd do tej stacji (Ko tutaj): Po sąsiada → wjazd → przyjazd w całości → „Stój” → Ko
                    var s2 = Nowy("c1", -outw);
                    C(s2.WhyNot(kand.Wj).Any(x => x.Contains("blok końcowy zablokowany")), "wjazd przed Po sąsiada – blok końcowy zablokowany");
                    C(!X(s2, $"{id} Ko").Ok, "Ko bez bloku początkowego sąsiada odrzucony");
                    Zajmij(s2, true);
                    C(s2.Blocks[id].AwaitEnd == 0, "Po sąsiada (pociąg na szlaku) – blok końcowy odblokowany");
                    C(!X(s2, $"{id} Ko").Ok, "Ko przed przybyciem pociągu odrzucony");
                    C(Nastaw(s2, kand.Wj), $"wjazd {kand.Wj.Id}: sygnał zezwalający po Po sąsiada");
                    Zajmij(s2, false);
                    C(!X(s2, $"{id} Ko").Ok, "Ko przy sygnale zezwalającym na semaforze wjazdowym odrzucony");
                    Zwolnij(s2, kand.Wj);
                    C(s2.KoReady(b, 0), "wjazd stwierdzony, semafor na „Stój” – Ko możliwy");
                    C(X(s2, $"{id} Ko").Ok && s2.Blocks[id].AwaitEnd == null, "Ko – szlak wolny");
                    // dKo – wjazd na sygnał zastępczy / rozkaz pisemny
                    var s3 = Nowy("c1", -outw);
                    Zajmij(s3, true);
                    C(X(s3, $"{id} dKo", true).Ok && s3.Blocks[id].DKo[0], "dKo przed wjazdem na sygnał zastępczy");
                    Zajmij(s3, false);
                    C(X(s3, $"{id} Ko").Ok, "Ko po wjeździe na sygnał zastępczy (dKo zamiast sygnału zezwalającego)");
                    var s3b = Nowy("c1", -outw);
                    Zajmij(s3b, true); Zajmij(s3b, false);
                    C(!X(s3b, $"{id} Ko").Ok, "Ko bez sygnału zezwalającego i bez dKo odrzucony");
                    // dwukierunkowa: Pzk (blok pozwolenia) tylko przy wolnym szlaku i odblokowanej blokadzie, u strony mającej pozwolenie
                    var s4 = Nowy("c", outw);
                    C(!X(s4, $"{id} Zwbl").Ok & !X(s4, $"{id} AZK", true).Ok, "dwukierunkowa: Zwbl, AZK odrzucone");
                    Zajmij(s4, true);
                    C(!X(s4, $"{id} Pzk").Ok, "Pzk przy zajętym szlaku odrzucony");
                    Zajmij(s4, false);
                    C(X(s4, $"{id} Pzk").Ok && s4.Blocks[id].Dir == -outw, "Pzk – pozwolenie oddane, kierunek PRZYJAZD");
                    C(!X(s4, $"{id} Pzk").Ok & !X(s4, $"{id} Po").Ok, "bez pozwolenia: Pzk i Po odrzucone");
                    Czekaj(s4, 1);
                    C(s4.Blocks[id].Dir == outw, "sąsiad nieuprzywilejowany bez pociągów zwraca blok pozwolenia");
                }
                finally { b.Type = typ0; b.DefDir = dir0; }
                sb.AppendLine($"BLOKADA TYPU C: kontrola {cOk} z {cTot}");
                // blokada półsamoczynna Eap (BSK „Przekaźnikowe blokady liniowe”): ten sam szlak na próbę jako „pol”
                int eOk = 0, eTot = 0;
                void E(bool c, string m) { eTot++; if (c) eOk++; sb.AppendLine($"Eap: {(c ? "OK  " : "BŁĄD")} {m}"); }
                try
                {
                    var e1 = Nowy("pol", outw); var k1 = e1.Blocks[id];
                    E(k1.Dir == 0, "stan zasadniczy neutralny");
                    E(!X(e1, $"{id} Po").Ok & !X(e1, $"{id} Pzk").Ok & !X(e1, $"{id} Zwbl").Ok & !X(e1, $"{id} AZK", true).Ok & !X(e1, $"{id} Stop").Ok, "Po, Pzk, Zwbl, AZK, Stop odrzucone");
                    E(!X(e1, $"{id} dPo", true).Ok & !X(e1, $"{id} Poz").Ok, "bez kierunku: dPo i Poz (bez żądania) odrzucone");
                    E(X(e1, $"{id} Wbl").Ok && k1.Req != null, "Wbl – żądanie pozwolenia");
                    E(X(e1, $"{id} oWbl").Ok && k1.Req == null, "oWbl przed Poz – żądanie odwołane");
                    X(e1, $"{id} Wbl"); Czekaj(e1, Simulator.Cfg.NbrDelay + 1);
                    E(k1.Dir == outw, "Poz sąsiada – kierunek WYJAZD");
                    E(X(e1, $"{id} oWbl").Ok, "oWbl – rezygnacja z niewykorzystanego kierunku");
                    Czekaj(e1, Simulator.Cfg.BlockRelease + 1);
                    E(k1.Dir == 0, "po rezygnacji stan neutralny");
                    X(e1, $"{id} Wbl"); Czekaj(e1, Simulator.Cfg.NbrDelay + 1);
                    E(Nastaw(e1, kand.Wy), $"wyjazd {kand.Wy.Id}: sygnał zezwalający");
                    Czekaj(e1, 0.5);
                    E(k1.Pwl[0] && k1.AwaitEnd == null, "Pwl przy sygnale, szlak jeszcze niezablokowany");
                    Zwolnij(e1, kand.Wy);
                    E(k1.AwaitEnd == -1 && !k1.Pwl[0], "po „Stój” szlak zablokowany samoczynnie (bez Po)");
                    E(!X(e1, $"{id} oWbl").Ok, "oWbl po wykorzystaniu kierunku odrzucone");
                    Czekaj(e1, Simulator.Cfg.NbrDelay + Simulator.Cfg.BlockRelease + 2);
                    E(k1.AwaitEnd == null && k1.Dir == 0, "Ko sąsiada – stan neutralny");
                    // przyjazd od sąsiada: żądanie → Poz → pociąg na szlaku → wjazd → Ko → stan neutralny
                    var e2 = Nowy("pol", outw); var k2 = e2.Blocks[id];
                    k2.Req = new BlockReq { EndIdx = -1, At = e2.T };
                    E(X(e2, $"{id} Poz").Ok && k2.Dir == -outw, "Poz na żądanie sąsiada – kierunek PRZYJAZD");
                    Zajmij(e2, true);
                    E(k2.AwaitEnd == 0, "pociąg sąsiada na szlaku – czeka na Ko");
                    E(Nastaw(e2, kand.Wj), $"wjazd {kand.Wj.Id}: sygnał zezwalający");
                    Zajmij(e2, false); Zwolnij(e2, kand.Wj);
                    E(X(e2, $"{id} Ko").Ok && k2.AwaitEnd == null, "Ko – szlak wolny");
                    Czekaj(e2, Simulator.Cfg.BlockRelease + 1);
                    E(k2.Dir == 0, "po Ko stan neutralny");
                    // dPo – wyjazd na sygnał zastępczy / rozkaz pisemny: szlak zablokowany od razu
                    var e3 = Nowy("pol", outw); var k3 = e3.Blocks[id];
                    X(e3, $"{id} Wbl"); Czekaj(e3, Simulator.Cfg.NbrDelay + 1);
                    E(X(e3, $"{id} dPo", true).Ok && k3.AwaitEnd == -1 && k3.DPoCount == 1, "dPo przy ustalonym kierunku – szlak zablokowany, licznik 1");
                }
                finally { b.Type = typ0; b.DefDir = dir0; }
                sb.AppendLine($"BLOKADA EAP: kontrola {eOk} z {eTot}");
            }
            else sb.AppendLine("BLOKADA TYPU C: brak szlaku zewnętrznego z wyjazdem i wjazdem – pominięto");
        }
        Prog("blokada stacyjna");
        // blokada stacyjna (Ie-20 § 19, Ie-104 § 8 pkt 20 i zał. – polecenia pkt 8): bloki na próbę w pamięci – nastawnia wykonawcza to posterunek
        // przebiegu z tablicy, dysponująca – inny posterunek układu; stanowiska jak przez LAN (każde steruje swoją nastawnią)
        {
            int bOk = 0, bTot = 0;
            void B(bool c, string m) { bTot++; if (c) bOk++; sb.AppendLine($"bl. stacyjna: {(c ? "OK  " : "BŁĄD")} {m}"); }
            var wolne = sim.RouteTable.Values.SelectMany(v => v).Where(r => r.Variant == 0 && r.Type == "P" && r.EndKind == "sig" && sim.WhyNot(r).Count == 0).OrderBy(r => r.Id).ToList();
            var rp = wolne.FirstOrDefault(r => r.Sw.Count > 0);
            var rq = rp == null ? null : wolne.FirstOrDefault(r => st.Signals[r.Start].Post != st.Signals[rp.Start].Post && !r.Secs.Intersect(rp.Secs).Any());
            if (rp != null && rq != null)
            {
                string wyk = st.Signals[rp.Start].Post, dysp = st.Signals[rq.Start].Post;
                var (zw, zp) = rp.Sw[0];
                var nk = new BlokStacyjnyDef { Id = "BS:DnT", Label = "DnT", Rodzaj = "nakaz", Dysp = dysp, Wyk = wyk, Sygnaly = { rp.Start }, Konce = { rp.End }, Zwrotnice = { (zw, zp) } };
                var zg = new BlokStacyjnyDef { Id = "BS:OzT", Label = "Oz", Rodzaj = "zgoda", Dysp = dysp, Wyk = wyk, Sygnaly = { rq.Start } };
                var sz = new BlokStacyjnyDef { Id = "BS:DnSzT", Label = "DnSzT", Rodzaj = "nakazSz", Dysp = dysp, Wyk = wyk, Sygnaly = { rp.Start } };
                sb.AppendLine($"bl. stacyjna: na próbę – dysponująca {dysp}, wykonawcza {wyk}; nakaz {rp.Id} (zwr. {zw}{zp}), zgoda {rq.Id}");
                Simulator Nowy(bool samoczynny) { nk.ZwrotSamoczynny = samoczynny; return new Simulator(st, options: options) { User = sim.User }; }
                CmdResult X(Simulator s, string c, bool conf = false) { s.Page = PageOf(rp.Start); var r = s.Exec(c, conf); sb.AppendLine($"bl. stacyjna:   > {c}: {(r.Ok ? "OK" : "ODRZ")} {r.Msg}"); return r; }
                CmdResult Xd(Simulator s, Desk d, string c) { var r = s.ExecAs(d, c); sb.AppendLine($"bl. stacyjna:   > [{d.Name}] {c}: {(r.Ok ? "OK" : "ODRZ")} {r.Msg}"); return r; }
                void Czekaj(Simulator s, double sek) { for (double t = 0; t < sek; t += 0.25) s.Tick(0.25); }
                bool Nastaw(Simulator s, RouteDef r) { X(s, Cmd(r)); for (int k = 0; k < 240 && s.Sigs[r.Start].Aspect != Aspect.Train; k++) s.Tick(0.25); return s.Sigs[r.Start].Aspect == Aspect.Train; }
                StanBs Stan(Simulator s, string id) => s.Kz.BlokiSt[id].Stan;
                string inna = zp == "+" ? "-" : "+";
                foreach (var x in new[] { nk, zg, sz }) st.BlokiStacyjne[x.Id] = x;
                try
                {
                // samoczynny zwrot
                var s1 = Nowy(true);
                C0(s1);
                void C0(Simulator s)
                {
                    B(s.WhyNot(rp).Any(x => x.Contains("brak nakazu")), "przebieg nastawni wykonawczej bez nakazu odrzucony");
                    B(!X(s, "BS:DnT ZZ").Ok, "ZZ na bloku nakazu odrzucone");
                    if (s.Sws[zw].Pos != zp) { X(s, $"{zw} {(zp == "+" ? "Plus" : "Minus")}"); Czekaj(s, Simulator.Cfg.SwTime + 1); }
                    B(X(s, "BS:DnT Dn").Ok && Stan(s, nk.Id) == StanBs.Przeblok, "Dn – przeblokowywanie (stan przejściowy)");
                    B(s.WhyNot(rp).Any(x => x.Contains("brak nakazu")), "w czasie przeblokowywania przebieg dalej zablokowany");
                    Czekaj(s, Simulator.Cfg.BsPrzeblok + 0.5);
                    B(Stan(s, nk.Id) == StanBs.Dany, "po przeblokowaniu – nakaz (On)");
                    B(!X(s, $"{zw} {(inna == "+" ? "Plus" : "Minus")}").Ok, "zwrotnica warunku zamknięta blokiem");
                    B(Nastaw(s, rp), $"przebieg {rp.Id} po nakazie – sygnał zezwalający");
                    B(Stan(s, nk.Id) == StanBs.Wykorzystany, "nakaz wykorzystany (czerwony)");
                    B(!X(s, "BS:DnT Dn").Ok, "ponowny Dn przy wykorzystanym nakazie odrzucony");
                }
                X(s1, $"{rp.Start} ZDP", true); Czekaj(s1, 0.5);
                Czekaj(s1, Simulator.Cfg.BsPrzeblok + 0.5);
                B(Stan(s1, nk.Id) == StanBs.Brak, "zwrot samoczynny po zwolnieniu przebiegu");
                B(s1.WhyNot(rp).Any(x => x.Contains("brak nakazu")), "kolejny przebieg znów wymaga nakazu (jednorazowość)");
                // zwrot ręczny i oDn niewykorzystanego
                var s2 = Nowy(false);
                C0(s2);
                X(s2, $"{rp.Start} ZDP", true); Czekaj(s2, Simulator.Cfg.BsPrzeblok + 1);
                B(Stan(s2, nk.Id) == StanBs.Wykorzystany && s2.Kz.BlokiSt[nk.Id].UzycieZakonczone, "zwrot ręczny: blok wykorzystany do polecenia");
                B(X(s2, "BS:DnT oDn").Ok, "oDn – zwrot po zwolnieniu przebiegu");
                Czekaj(s2, Simulator.Cfg.BsPrzeblok + 0.5);
                B(Stan(s2, nk.Id) == StanBs.Brak, "blok w stanie podstawowym");
                X(s2, "BS:DnT Dn"); Czekaj(s2, Simulator.Cfg.BsPrzeblok + 0.5);
                B(X(s2, "BS:DnT oDn").Ok && Stan(s2, nk.Id) == StanBs.Przeblok, "oDn niewykorzystanego nakazu");
                Czekaj(s2, Simulator.Cfg.BsPrzeblok + 0.5);
                B(Stan(s2, nk.Id) == StanBs.Brak, "po odwołaniu – stan podstawowy");
                // doraźne cofnięcie (aDn) – sygnał zezwalający gaśnie
                var s3 = Nowy(true);
                if (s3.Sws[zw].Pos != zp) { X(s3, $"{zw} {(zp == "+" ? "Plus" : "Minus")}"); Czekaj(s3, Simulator.Cfg.SwTime + 1); }
                X(s3, "BS:DnT Dn"); Czekaj(s3, Simulator.Cfg.BsPrzeblok + 0.5); Nastaw(s3, rp);
                B(X(s3, "BS:DnT aDn", true).Ok && Stan(s3, nk.Id) == StanBs.Awaryjny, "aDn – nakaz awaryjnie odwołany");
                Czekaj(s3, 1);
                B(s3.Sigs[rp.Start].Aspect == Aspect.Stop, "sygnał zezwalający wygaszony po aDn");
                // nakaz na Sz
                B(!X(s3, $"{rp.Start} SZ", true).Ok, "SZ bez nakazu na Sz odrzucony");
                // zgoda: daje nastawnia wykonawcza, wykorzystuje dysponująca; stanowiska z różnymi obszarami sterowania (jak przez LAN)
                var s4 = Nowy(true);
                var dW = s4.AddDesk("BSW", "Nastawnia wykonawcza", true); var dD = s4.AddDesk("BSD", "Nastawnia dysponująca", false);
                dW.User = sim.User; dD.User = sim.User; s4.Control[dysp] = dD.Id; dW.Page = PageOf(rp.Start); dD.Page = PageOf(rq.Start);
                B(s4.WhyNot(rq).Any(x => x.Contains("brak zgody")), "przebieg nastawni dysponującej bez zgody odrzucony");
                B(!Xd(s4, dD, "BS:OzT ZZ").Ok, "ZZ ze stanowiska nastawni dysponującej odrzucone");
                B(!Xd(s4, dW, "BS:DnT Dn").Ok, "Dn ze stanowiska nastawni wykonawczej odrzucony");
                B(Xd(s4, dW, "BS:OzT ZZ").Ok, "ZZ – nastawnia wykonawcza daje zgodę");
                Czekaj(s4, Simulator.Cfg.BsPrzeblok + 0.5);
                B(Stan(s4, zg.Id) == StanBs.Dany && s4.WhyNot(rq).Count == 0, "Oz – zgoda otrzymana, przebieg możliwy");
                B(Xd(s4, dD, "BS:OzT zOz").Ok, "zOz – zwrot niewykorzystanej zgody przez dysponującą");
                Czekaj(s4, Simulator.Cfg.BsPrzeblok + 0.5);
                B(Stan(s4, zg.Id) == StanBs.Brak, "zgoda zwrócona");
                B(BlokadaStacyjnaJson.Uwagi(st).Count == 0, "kontrola danych blokady stacyjnej bez uwag" + string.Concat(BlokadaStacyjnaJson.Uwagi(st).Select(u => "; " + u)));
                }
                finally { foreach (var x in new[] { nk, zg, sz }) st.BlokiStacyjne.Remove(x.Id); }
                // dwie nastawnie dysponujące (Ie-20 § 19 ust. 2): tylko zgody – para Dz-Oz w każdą stronę; zgody przeciwne wzajemnie się wykluczają
                var zA = new BlokStacyjnyDef { Id = "BS:OzA", Label = "OzA", Rodzaj = "zgoda", Dysp = dysp, Wyk = wyk, Sygnaly = { rq.Start } };
                var zB = new BlokStacyjnyDef { Id = "BS:OzB", Label = "OzB", Rodzaj = "zgoda", Dysp = wyk, Wyk = dysp, Sygnaly = { rp.Start }, Przeciwne = { zA.Id } };
                foreach (var x in new[] { zA, zB }) st.BlokiStacyjne[x.Id] = x;
                try
                {
                    sb.AppendLine($"bl. stacyjna: dwie dysponujące {wyk} i {dysp} – zgody {zA.Label} ({wyk} → {dysp}, {rq.Id}) i {zB.Label} ({dysp} → {wyk}, {rp.Id})");
                    B(BlokadaStacyjnaJson.DwieDysponujace(st, wyk, dysp) && BlokadaStacyjnaJson.Uwagi(st).Count == 0, "para zgód przeciwnych – kontrola danych bez uwag" + string.Concat(BlokadaStacyjnaJson.Uwagi(st).Select(u => "; " + u)));
                    var s6 = new Simulator(st, options: options) { User = sim.User };
                    var dA = s6.AddDesk("BSA", "Nastawnia dysponująca A", true); var dB = s6.AddDesk("BSB", "Nastawnia dysponująca B", false);
                    dA.User = sim.User; dB.User = sim.User; s6.Control[dysp] = dB.Id; dA.Page = PageOf(rp.Start); dB.Page = PageOf(rq.Start);
                    B(s6.WhyNot(rp).Any(x => x.Contains("brak zgody")) && s6.WhyNot(rq).Any(x => x.Contains("brak zgody")), "przebiegi obu nastawni bez zgody drugiej odrzucone");
                    B(!Xd(s6, dB, "BS:OzA ZZ").Ok, "ZZ zgody A → B ze stanowiska B (otrzymującej) odrzucone");
                    B(Xd(s6, dA, "BS:OzA ZZ").Ok, "ZZ – A daje zgodę B");
                    B(!Xd(s6, dB, "BS:OzB ZZ").Ok, "w czasie przeblokowywania B nie da zgody przeciwnej");
                    Czekaj(s6, Simulator.Cfg.BsPrzeblok + 0.5);
                    B(Stan(s6, zA.Id) == StanBs.Dany && s6.WhyNot(rq).Count == 0, "Oz w B – przebieg B możliwy");
                    var odm = Xd(s6, dB, "BS:OzB ZZ");
                    B(!odm.Ok && odm.Msg.Contains("przeciwna"), "B nie da zgody przeciwnej, póki ma zgodę A");
                    Xd(s6, dB, Cmd(rq)); for (int k = 0; k < 240 && s6.Sigs[rq.Start].Aspect != Aspect.Train; k++) s6.Tick(0.25);
                    B(s6.Sigs[rq.Start].Aspect == Aspect.Train && Stan(s6, zA.Id) == StanBs.Wykorzystany, $"przebieg {rq.Id} B – zgoda A wykorzystana");
                    B(!Xd(s6, dB, "BS:OzB ZZ").Ok, "wykorzystana zgoda dalej wyklucza przeciwną");
                    s6.ExecAs(dB, $"{rq.Start} ZDP", true); Czekaj(s6, 0.5); Czekaj(s6, Simulator.Cfg.BsPrzeblok + 0.5);
                    B(Stan(s6, zA.Id) == StanBs.Brak, "zwrot samoczynny zgody A po zwolnieniu przebiegu");
                    B(Xd(s6, dB, "BS:OzB ZZ").Ok, "teraz B daje zgodę A");
                    Czekaj(s6, Simulator.Cfg.BsPrzeblok + 0.5);
                    B(Stan(s6, zB.Id) == StanBs.Dany && s6.WhyNot(rp).Count(x => x.Contains("blokada stacyjna")) == 0, "Oz w A – przebieg A bez przeszkód blokady stacyjnej");
                    B(!Xd(s6, dA, "BS:OzA ZZ").Ok, "A nie da zgody przeciwnej, póki ma zgodę B");
                    B(Xd(s6, dA, "BS:OzB zOz").Ok, "zOz – A zwraca niewykorzystaną zgodę B");
                    Czekaj(s6, Simulator.Cfg.BsPrzeblok + 0.5);
                    B(Stan(s6, zB.Id) == StanBs.Brak && Xd(s6, dA, "BS:OzA ZZ").Ok, "po zwrocie A znów może dać zgodę");
                    // nakaz między dwiema dysponującymi – uwaga w kontroli danych
                    st.BlokiStacyjne[nk.Id] = nk;
                    B(BlokadaStacyjnaJson.Uwagi(st).Any(u => u.Contains("tylko zgody")), "nakaz między dwiema dysponującymi – uwaga w kontroli danych");
                }
                finally { foreach (var x in new[] { zA, zB, nk }) st.BlokiStacyjne.Remove(x.Id); }
            }
            else sb.AppendLine("bl. stacyjna: brak dwóch wolnych przebiegów pociągowych różnych posterunków – pominięto");
            sb.AppendLine($"BLOKADA STACYJNA: kontrola {bOk} z {bTot}");
            Prog("blokada stacyjna – koniec");
        }
        // przekazywanie prawa obsługi obszaru (Ie-104 zał. – polecenia pkt 14, § 8 ust. 22): ZPO, oZPO, OPO, APO między dwoma stanowiskami
        {
            int pOk = 0, pTot = 0;
            void P(bool c, string m) { pTot++; if (c) pOk++; sb.AppendLine($"prawo obsługi: {(c ? "OK  " : "BŁĄD")} {m}"); }
            var s5 = new Simulator(st, options: options) { User = sim.User };
            var dA = s5.AddDesk("PA", "Stanowisko A", true); var dB = s5.AddDesk("PB", "Stanowisko B", false);
            dA.User = sim.User; dB.User = sim.User;
            var post = st.Posts.Keys.First(); var ps = Simulator.PostShort(st, post);
            CmdResult Xp(Desk d, string c) { var r = s5.ExecAs(d, c); sb.AppendLine($"prawo obsługi:   > [{d.Name}] {c}: {(r.Ok ? "OK" : "ODRZ")} {r.Msg}"); return r; }
            void Czekaj5(double sek) { for (double t = 0; t < sek; t += 0.25) s5.Tick(0.25); }
            P(s5.Control.GetValueOrDefault(post) == dA.Id, $"posterunek {ps} obsługuje stanowisko główne");
            P(!Xp(dB, $"{ps} SSS").Ok, "polecenie spoza obszaru sterowania odrzucone");
            P(Xp(dB, $"{ps} ZPO").Ok && s5.Control[post] == dA.Id && s5.ControlReqs.Any(r => r.Post == post && r.From == dB.Id && r.To == dA.Id), "ZPO – żądanie czeka na zgodę");
            P(s5.Publish(dB).ControlReqs.Any(r => r.From == dB.Id) && s5.Publish(dA).ControlReqs.Any(r => r.To == dA.Id), "żądanie w meldunkach obu stanowisk");
            P(!Xp(dB, $"{ps} ZPO").Ok, "drugie ZPO odrzucone");
            P(Xp(dB, $"{ps} oZPO").Ok && !s5.ControlReqs.Any(), "oZPO – żądanie odwołane");
            P(!Xp(dB, $"{ps} oZPO").Ok, "oZPO bez żądania odrzucone");
            Xp(dB, $"{ps} ZPO");
            P(!Xp(dB, $"{ps} OPO").Ok, "OPO ze stanowiska, które nie obsługuje – odrzucone");
            P(Xp(dA, $"{ps} OPO").Ok && s5.Control[post] == dB.Id && !s5.ControlReqs.Any(), "OPO – zgoda, obsługę przejmuje stanowisko B");
            P(Xp(dB, $"{ps} SSS").Ok && Xp(dB, $"{ps} OSSS").Ok, "stanowisko B wydaje polecenia posterunku");
            P(Xp(dA, $"{ps} APO").Ok && s5.Control[post] == dB.Id, "APO – polecenie specjalne zainicjowane");
            P(!s5.ConfirmAs(dA, ps).Ok, "APO – potwierdzenie przed upływem 5 s odrzucone");
            Czekaj5(Simulator.Cfg.SpecialMinWait + 0.5);
            var rApo = s5.ConfirmAs(dA, ps); sb.AppendLine($"prawo obsługi:   > [Stanowisko A] potwierdzenie {ps}: {(rApo.Ok ? "OK" : "ODRZ")} {rApo.Msg}");
            P(rApo.Ok && s5.Control[post] == dA.Id, "APO – awaryjne przejęcie bez zgody stanowiska B");
            P(Xp(dA, $"{ps} OPO").Ok && s5.Control[post] == null, "OPO bez żądania – posterunek nieobsadzony");
            P(!Xp(dA, $"{ps} SSS").Ok, "polecenie dla posterunku nieobsadzonego odrzucone");
            P(Xp(dB, $"{ps} ZPO").Ok && s5.Control[post] == dB.Id, "ZPO na posterunku nieobsadzonym – przydział od razu");
            P(!Xp(dB, "XYZ ZPO").Ok, "ZPO z nieznanym posterunkiem odrzucone");
            P(s5.Events.Any(e => e.Zdarzenie == "Polecenie poprawne : APO – przejęto obsługę posterunku " + s5.PostName(post)), "wpisy poleceń w ZDARZENIACH");
            sb.AppendLine($"PRAWO OBSŁUGI: kontrola {pOk} z {pTot}");
        }
        // manewr na szlak: do W5 (granica przetaczania), bez W5 – tylko do semafora wjazdowego (granica posterunku)
        {
            int wOk = 0, wTot = 0;
            void Wc(bool c, string m) { wTot++; if (c) wOk++; sb.AppendLine($"manewr na szlak: {(c ? "OK  " : "BŁĄD")} {m}"); }
            List<RouteDef> Trasy(Simulator s) => s.RouteTable.Values.SelectMany(v => v).ToList();
            var bezW5 = st.Blocks.Values.SelectMany(b => b.Ends).Where(en => sim.Kz.DoW5(en.Boundary, en.Outward) == null).Select(en => en.Boundary).ToHashSet();
            Wc(!Trasy(sim).Any(r => r.EndKind == "szlakM" && bezW5.Contains(r.EndNode)), "bez W5 za semaforem wjazdowym – brak przebiegów manewrowych na szlak");
            // W5 na próbę: pierwszy węzeł za semaforem wjazdowym, przy końcu szlaku z manewrem do semafora wjazdowego
            var pr = Trasy(sim).Where(r => r.Type == "M" && r.EndKind == "gr").Select(r => (R: r, B: st.Blocks.Values.FirstOrDefault(b => b.Ends.Any(x => x.EntrySig == r.End))))
                .Where(x => x.B != null).Select(x => (x.R, x.B, En: x.B.Ends.First(e => e.EntrySig == x.R.End)))
                .Select(x => (x.R, x.B, x.En, Nx: sim.Forward(x.En.Boundary, x.En.Outward, null)))
                .FirstOrDefault(x => x.Nx.Count == 1 && st.Other(x.Nx[0].Edge, x.En.Boundary) is var nw && st.Nodes[nw].Signals.Count == 0 && st.Nodes[nw].Switch == null && !st.Boundaries.ContainsKey(nw) && !st.FarEnds.ContainsKey(nw));
            if (pr.R != null)
            {
                var e1 = pr.Nx[0].Edge; var nW5 = st.Other(e1, pr.En.Boundary);
                st.W5[nW5] = (pr.En.Outward, "W5test");
                var ws = new Simulator(st, options: options) { User = sim.User };
                var rm = Trasy(ws).FirstOrDefault(r => r.EndKind == "szlakM" && r.End == pr.B.Id && r.EndNode == pr.En.Boundary);
                Wc(rm != null && rm.Edges[^1] == e1 && rm.Secs.Contains(st.Edges[e1].Sec), $"W5 na próbę za {Station.Lbl(pr.En.EntrySig)}: przebieg {rm?.Id ?? "brak"} kończy się przy W5 (tor {e1})");
                var pow = Trasy(ws).FirstOrDefault(r => r.Type == "M" && r.Start == pr.En.EntrySig);
                if (pow != null)
                {
                    Wc(ws.WhyNot(pow).Any(x => x.Contains("tylko dla powrotu")), $"powrót {pow.Id}: tor do W5 wolny – odrzucony");
                    var sc = ws.Secs[st.Edges[e1].Sec]; sc.Fault = "occ";
                    Wc(!ws.WhyNot(pow).Any(x => x.Contains("tylko dla powrotu")), $"powrót {pow.Id}: tabor między semaforem wjazdowym a W5 – dozwolony");
                    sc.Fault = null;
                }
                st.W5.Remove(nW5);
            }
            sb.AppendLine($"MANEWR NA SZLAK: kontrola {wOk} z {wTot}");
        }
        // wskaźniki W9, W4, W17, W24 (Ie-1) – wskaźnik na próbę w pamięci, miejsce dobrane z układu (bez nazw stacji)
        {
            int iOk = 0, iTot = 0;
            void Wi(bool c, string m) { iTot++; if (c) iOk++; sb.AppendLine($"wskaźniki: {(c ? "OK  " : "BŁĄD")} {m}"); }
            var ws = new Simulator(st, options: options) { User = sim.User }; new Trains(ws);
            Train Pociag(string e, string from, double head, bool shunt = false) =>
                new() { Id = "Ttest", Num = "test", Len = Math.Min(40, head), VMax = 160 / 3.6, Head = head, Shunt = shunt, Segs = { new Seg { E = e, From = from, To = st.Other(e, from), Len = st.Edges[e].Len, Dir = st.EdgeDir(e, from) } } };
            // W9: ograniczenie 40 km/h przy jeździe od węzła A toru szlakowego (bez ograniczeń toru), w drugą stronę – bez
            var ew = st.Edges.Values.FirstOrDefault(e => e.Szlak && e.VMax == 0 && e.Len > 100);
            if (ew != null)
            {
                ew.VLim = new() { [ew.A] = 40 };
                var tAB = Pociag(ew.Id, ew.A, ew.Len / 2); var tBA = Pociag(ew.Id, ew.B, ew.Len / 2);
                Wi(Math.Abs(ws.Trains.SpeedLimit(tAB) * 3.6 - 40) < 0.01 && ws.Trains.SpeedLimit(tBA) * 3.6 > 40, $"W9 40 km/h na torze {ew.Id} od {ew.A}: pod pociągiem {ws.Trains.SpeedLimit(tAB) * 3.6:0} km/h, w przeciwną stronę {ws.Trains.SpeedLimit(tBA) * 3.6:0}");
                ew.VLimC = new() { ew.A };
                var za = Pociag(ew.Id, ew.A, ew.Len); za.Segs.Add(new Seg { E = null, From = ew.B, Len = 30, Dir = za.Segs[0].Dir }); za.Head = ew.Len + 20; za.Len = 40;
                Wi(ws.Trains.SpeedLimit(za) * 3.6 > 40 && Math.Abs(ws.Trains.SpeedLimit(tAB) * 3.6 - 40) < 0.01, "W9 z literą C: czoło za końcem ograniczenia – koniec składu jeszcze na nim, pociąg już przyspiesza");
                ew.VLim = null; ew.VLimC = null;
            }
            // W4: węzeł w środku toru peronowego (bez sygnalizatora i zwrotnicy) – pociąg z postojem staje 5 m przed nim
            var p4 = st.Edges.Values.Where(e => e.Platform && e.Len > 30).Select(e => (E: e, N: e.B)).FirstOrDefault(x => st.Nodes[x.N].Signals.Count == 0 && st.Nodes[x.N].Switch == null && st.Nodes[x.N].Edges.Count == 2
                && st.Nodes[x.N].Edges.Select(id => st.Edges[id]).All(e => e.Platform));
            if (p4.E != null)
            {
                var ahead = st.Nodes[p4.N].Edges.First(id => id != p4.E.Id);
                var t4 = Pociag(p4.E.Id, p4.E.A, 20); t4.Stop = true;
                var bez = ws.Trains.Lookahead(t4);
                st.W4[p4.N] = (ahead, "W4test");
                var z = ws.Trains.Lookahead(t4);
                Wi(z.Dwell && Math.Abs(z.D - (p4.E.Len - 20 - 5)) < 0.01 && !(bez.Dwell && Math.Abs(bez.D - z.D) < 0.01), $"W4 na torze peronowym {p4.E.Id}: postój {z.D:0.0} m przed czołem (5 m przed W4), bez W4 – {(bez.Dwell ? $"{bez.D:0.0} m" : "dalej")}");
                var t4b = Pociag(ahead, st.Other(ahead, p4.N), 20); t4b.Stop = true;
                st.W4[p4.N] = (p4.E.Id, "W4test");
                var zb = ws.Trains.Lookahead(t4);
                Wi(!(zb.Dwell && Math.Abs(zb.D - (p4.E.Len - 25)) < 0.01), "W4 zwrócony w drugą stronę – nie zatrzymuje pociągu tego kierunku");
                st.W4.Remove(p4.N);
            }
            else
            {
                // tor peronowy bez węzła w środku – podział w kopii układu (jak węzeł W4 z eksportu UT)
                var s4 = Station.Load(stationPath);
                var pe = s4.Edges.Values.Where(e => e.Platform && e.Len > 80 && s4.Nodes[e.B].Signals.Count > 0).OrderByDescending(e => e.Len).FirstOrDefault();
                if (pe != null)
                {
                    var n4 = Podziel(s4, pe.Id); var ahead = s4.Nodes[n4].Edges.First(id => id != pe.Id);
                    var w4s = new Simulator(s4, options: options) { User = sim.User }; new Trains(w4s);
                    var t4 = new Train { Id = "Ttest", Num = "test", Len = 20, VMax = 160 / 3.6, Head = 20, Stop = true, Segs = { new Seg { E = pe.Id, From = pe.A, To = n4, Len = pe.Len, Dir = s4.EdgeDir(pe.Id, pe.A) } } };
                    var bez = w4s.Trains.Lookahead(t4);
                    s4.W4[n4] = (ahead, "W4test");
                    var z = w4s.Trains.Lookahead(t4);
                    Wi(z.Dwell && Math.Abs(z.D - (pe.Len - 20 - 5)) < 0.01 && bez.Dwell && bez.D > z.D + 10,
                        $"W4 w połowie toru peronowego {pe.Track}: postój {z.D:0.0} m przed czołem (5 m przed W4), bez W4 – przy semaforze, {bez.D:0.0} m");
                    s4.W4[n4] = (pe.Id, "W4test");
                    var zb = w4s.Trains.Lookahead(t4);
                    Wi(Math.Abs(zb.D - bez.D) < 0.01, "W4 zwrócony w drugą stronę – pociąg tego kierunku staje jak bez W4");
                }
            }
            // W17: koniec drogi manewrowej za ukresem (między ukresem a zwrotnicą) – czoło staje 3 m przed ukresem
            // miejsce: tor przed zwrotnicą (do 120 m), odcinek do zwrotnicy w przebiegu manewrowym, a za zwrotnicą już nie – bez ukresu koniec drogi wypada za ukresem
            var c17 = st.Switches.Values.SelectMany(sw => st.Nodes[sw.Node].Edges.Select(e2 => (Sw: sw.Node, E2: e2, N: st.Other(e2, sw.Node))))
                .Where(x => st.Edges[x.E2].Len < 120 && st.Nodes[x.N].Edges.Count == 2 && st.Nodes[x.N].Switch == null && st.Nodes[x.N].Signals.Count == 0)
                .Select(x => (x.Sw, x.E2, x.N, E: st.Nodes[x.N].Edges.First(id => id != x.E2)))
                .Where(x => st.Edges[x.E].Len > 50 && ws.NextInTerrain(x.N, st.EdgeDir(x.E, st.Other(x.E, x.N)), x.E)?.Edge == x.E2).ToList();
            bool w17 = false;
            foreach (var p17 in c17)
            {
                var sc = ws.Secs[st.Edges[p17.E2].Sec]; var lt = sc.LockType; sc.LockType = "shunt"; ws.UniewaznijProjekcjeRuchu(0);
                var tm = Pociag(p17.E, st.Other(p17.E, p17.N), 20, shunt: true);
                var bez = ws.Trains.Lookahead(tm);
                double doUk = st.Edges[p17.E].Len - 20;
                if (bez.End && bez.D > doUk && bez.D <= doUk + st.Edges[p17.E2].Len)
                {
                    st.Ukres.Add(p17.N);
                    var z = ws.Trains.Lookahead(tm);
                    Wi(z.End && Math.Abs(z.D - (doUk - 3)) < 0.01, $"W17 przed zwrotnicą {Station.Lbl(st.Nodes[p17.Sw].Switch)}: manewr staje {z.D:0.0} m przed czołem (3 m przed ukresem), bez ukresu – {bez.D:0.0} m (za ukresem)");
                    st.Ukres.Remove(p17.N); w17 = true;
                }
                sc.LockType = lt; ws.UniewaznijProjekcjeRuchu(0);
                if (w17) break;
            }
            if (!w17)
            {
                // tor przy zwrotnicy bez węzła ukresu – podział w kopii układu (węzeł W17 z eksportu UT w połowie toru przed zwrotnicą)
                var s17 = Station.Load(stationPath);
                foreach (var sw in s17.Switches.Values)
                {
                    foreach (var e2 in s17.Nodes[sw.Node].Edges.ToList())
                    {
                        var ed = s17.Edges[e2]; if (ed.Len < 40 || ed.Len > 280) continue;
                        var far = s17.Other(e2, sw.Node); if (s17.Nodes[far].Signals.Count > 0) continue;
                        var u = Podziel(s17, e2);
                        // połowy: od far do u (tu stoi manewr) i od u do zwrotnicy
                        var doZw = s17.Nodes[u].Edges.First(id => s17.Other(id, u) == sw.Node); var odFar = s17.Nodes[u].Edges.First(id => id != doZw);
                        var ws17 = new Simulator(s17, options: options) { User = sim.User }; new Trains(ws17);
                        var sc = ws17.Secs[ed.Sec]; sc.LockType = "shunt";
                        var tm = new Train { Id = "Ttest", Num = "test", Len = 10, VMax = 25 / 3.6, Head = 10, Shunt = true, Segs = { new Seg { E = odFar, From = far, To = u, Len = s17.Edges[odFar].Len, Dir = s17.EdgeDir(odFar, far) } } };
                        var bez = ws17.Trains.Lookahead(tm);
                        double doUk = s17.Edges[odFar].Len - 10, doSw = doUk + s17.Edges[doZw].Len;
                        if (!(bez.End && bez.D > doUk && bez.D <= doSw)) { sc.LockType = null; s17 = Station.Load(stationPath); break; }
                        s17.Ukres.Add(u);
                        var z = ws17.Trains.Lookahead(tm);
                        Wi(z.End && Math.Abs(z.D - (doUk - 3)) < 0.01, $"W17 w połowie toru przed zwrotnicą {Station.Lbl(sw.Num)}: manewr staje {z.D:0.0} m przed czołem (3 m przed ukresem), bez ukresu – {bez.D:0.0} m (między ukresem a zwrotnicą)");
                        w17 = true; break;
                    }
                    if (w17) break;
                }
                if (!w17) sb.AppendLine("wskaźniki: (brak miejsca na próbę W17 w tym układzie)");
            }
            // W24: semafor z wyjazdem na tor szlaku w kierunku przeciwnym do zasadniczego – z sygnałem zezwalającym świeci W24
            var s24 = st.Signals.Keys.FirstOrDefault(ws.Kz.WyjazdPodPrad);
            if (s24 != null)
            {
                var r24 = ws.RouteTable[s24].First(r => r.Type == "P" && r.EndKind == "szlak" && st.Blocks.TryGetValue(r.End, out var b) && !b.OneWay && st.Signals[s24].Dir == -b.DefDir);
                ws.Kz.Routes["r24test"] = new Route { Id = r24.Id, Start = s24, End = r24.End, EndKind = r24.EndKind, Type = "P" };
                ws.Kz.Sigs[s24].Aspect = Aspect.Train;
                ws.Wyjscia.Zatwierdz(ws.Kz.Evaluate(KrokKz.Sygnaly)); bool bezW24 = ws.Kz.Sigs[s24].W24;
                st.Signals[s24].W24 = true; ws.Wyjscia.Zatwierdz(ws.Kz.Evaluate(KrokKz.Sygnaly)); bool zW24 = ws.Kz.Sigs[s24].W24;
                Wi(zW24 && !bezW24, $"W24 na {Station.Lbl(s24)}: z sygnałem zezwalającym na tor szlaku {r24.End} pod prąd świeci; semafor bez W24 w UT – nie");
                st.Signals[s24].W24 = false; ws.Kz.Routes.Remove("r24test");
            }
            sb.AppendLine($"WSKAŹNIKI: kontrola {iOk} z {iTot}");

            // podział toru w połowie nowym węzłem (jak węzeł urządzenia z eksportu UT): pierwsza połowa zostaje pod tym samym id
            static string Podziel(Station s, string eid)
            {
                var e = s.Edges[eid]; var b = e.B; var n = "podzial_" + eid;
                double x = (s.Nodes[e.A].X + s.Nodes[b].X) / 2, y = (s.Nodes[e.A].Y + s.Nodes[b].Y) / 2;
                s.Nodes[n] = new Node { Id = n, X = x, Y = y, Post = s.Nodes[b].Post };
                var e2 = new Edge
                {
                    Id = eid + "_2", A = n, B = b, Sec = e.Sec, Len = e.Len / 2, Track = e.Track, Line = e.Line, Szlak = e.Szlak, Cat = e.Cat, Elec = e.Elec, Grad = e.Grad,
                    PeronUt = e.PeronUt, Platform = e.Platform, VMax = e.VMax, SwLimit = e.SwLimit, Dir = e.Dir, Radius = e.Radius, Pts = new() { (x, y), (s.Nodes[b].X, s.Nodes[b].Y) },
                };
                e.Len /= 2; e.B = n; e.Pts = new() { (s.Nodes[e.A].X, s.Nodes[e.A].Y), (x, y) };
                s.Nodes[b].Edges[s.Nodes[b].Edges.IndexOf(eid)] = e2.Id;
                s.Nodes[n].Edges.Add(eid); s.Nodes[n].Edges.Add(e2.Id);
                s.Edges[e2.Id] = e2; s.Sections[e.Sec].Edges.Add(e2.Id);
                return n;
            }
        }
        // zależności specjalne (<układ>.zaleznosci.json) – wpisy testowe w pamięci, dobrane z tablicy przebiegów (bez nazw stacji)
        {
            var zalOrig = st.Zal;
            int zOk = 0, zTot = 0;
            void Z(bool c, string m) { zTot++; if (c) zOk++; sb.AppendLine($"zależności specjalne: {(c ? "OK  " : "BŁĄD")} {m}"); }
            try
            {
                st.Zal = new Zaleznosci();
                var ps = new Simulator(st, options: options) { User = sim.User };
                var all = ps.RouteTable.Values.SelectMany(v => v).Where(r => r.Variant == 0 && r.Type == "P").ToList();
                // przebieg z drogą ochronną, w której odcinku jest zwrotnica spoza przebiegu i jego ochrony bocznej
                RouteDef zr = null; string ovNum = null, ovPos = null;
                foreach (var r in all.Where(r => r.EndKind == "sig" && r.Overlap != null && ps.WhyNot(r).Count == 0))
                {
                    // zwrotnica w ochronie bocznej – położenie ochronne; inna – przestawienie do drugiego położenia
                    // najlepiej zwrotnica w odcinku drogi ochronnej; gdy takiej nie ma (kopia testowa) – zwrotnica tego posterunku spoza przebiegu
                    var w = st.Switches.Values.FirstOrDefault(x => x.Sec == r.Overlap && !r.Sw.Any(q => q.Num == x.Num))
                         ?? st.Switches.Values.FirstOrDefault(x => Station.PostOf(x.Num) == Station.PostOf(r.Start) && !r.Sw.Any(q => q.Num == x.Num) && !r.Secs.Contains(x.Sec) && x.Sec != r.Overlap && !x.Manual);
                    if (w == null) continue;
                    var fl = r.Flank.FirstOrDefault(f => f.Kind == "sw" && f.Id == w.Num);
                    zr = r; ovNum = w.Num; ovPos = fl.Id != null ? fl.Pos : ps.Sws[w.Num].Pos == "+" ? "-" : "+"; break;
                }
                if (zr == null) sb.AppendLine("zależności specjalne: brak przebiegu z drogą ochronną – bez kontroli");
                else
                {
                    var used = zr.Secs.Append(zr.Overlap).ToHashSet();
                    var free = all.Where(r => r.Start != zr.Start && r.End != zr.End && !r.Secs.Any(used.Contains) && r.Overlap != zr.Overlap && ps.WhyNot(r).Count == 0).ToList();
                    var r2 = free.FirstOrDefault();
                    var r3 = free.Skip(1).FirstOrDefault();
                    var cw = r3 == null ? null : st.Switches.Values.FirstOrDefault(x => !r3.Sw.Any(q => q.Num == x.Num) && !r3.Flank.Any(f => f.Id == x.Num) && x.Num != ovNum);
                    var z = new ZalPrzebieg { Start = zr.Start, End = zr.End, Type = "P", DrogaOchronna = { new ZalOchronna { Odcinki = { zr.Overlap }, Zwrotnice = { ovNum + ovPos } } } };
                    st.Zal.Przebiegi.Add(z);
                    if (r2 != null) st.Zal.Przebiegi.Add(new ZalPrzebieg { Start = r2.Start, End = r2.End, Type = "P", Sprzeczne = { zr.Key } });
                    if (cw != null) st.Zal.Przebiegi.Add(new ZalPrzebieg { Start = r3.Start, End = r3.End, Type = "P", Warunki = { cw.Num + (ps.Sws[cw.Num].Pos == "+" ? "-" : "+") } });
                    var uw = st.Zal.Sprawdz(st, ps.RouteTable.Values.SelectMany(v => v).Select(r => r.Key));
                    Z(uw.Count == 0, "kontrola danych bez uwag" + (uw.Count > 0 ? ": " + string.Join("; ", uw) : ""));
                    var zs = new Simulator(st, options: options) { User = sim.User };
                    var zd = zs.FindRoute(zr.Start, zr.End, "P");
                    Z(zd != null && zd.OverlapAlts.Count == 1, $"{zr.Id}: droga ochronna z zależności – {zr.Overlap}, zwr. {Station.Lbl(ovNum)}{ovPos}");
                    zs.Page = PageOf(zr.Start); var res = zs.Exec(Cmd(zr));
                    for (int k = 0; k < 160 && !zs.Routes.Values.Any(x => x.Id == zr.Id && x.State == "set"); k++) zs.Tick(0.25);
                    var act = zs.Routes.Values.FirstOrDefault(x => x.Id == zr.Id);
                    Z(res.Ok && act != null && act.State == "set" && zs.Sws[ovNum].Pos == ovPos && zs.Sws[ovNum].Ov.Contains(act.Uid), $"zwr. {Station.Lbl(ovNum)} przestawiona do „{ovPos}” i utwierdzona w drodze ochronnej, sygnał zezwalający");
                    zs.Page = PageOf(ovNum); var mv = zs.Exec($"{ovNum} {(ovPos == "+" ? "Minus" : "Plus")}");
                    Z(!mv.Ok, $"przestawienie zwrotnicy drogi ochronnej odrzucone: {mv.Msg}");
                    if (r2 != null) Z(zs.WhyNot(zs.FindRoute(r2.Start, r2.End, "P")).Any(x => x.Contains("przebieg sprzeczny")), $"{r2.Id} sprzeczny z {zr.Id} (wpis przy {r2.Id}) – odrzucony");
                    if (cw != null) Z(zs.WhyNot(zs.FindRoute(r3.Start, r3.End, "P")).Any(x => x.Contains("warunek specjalny")), $"{r3.Id}: warunek specjalny niespełniony – odrzucony");
                    // przebieg odrzucany tylko z powodu odcinka drogi ochronnej – po wpisie „dopuszczone” możliwy jednocześnie
                    var r4 = all.FirstOrDefault(r => r.Id != zr.Id && zs.WhyNot(r) is var w && w.Count > 0 && w.All(x => x.Contains(zr.Overlap) && x.Contains("utwierdzon")));
                    zs.Page = PageOf(zr.Start); zs.Exec($"{zr.Start} ZDP", true); zs.Tick(0.25);
                    Z(zs.Sws[ovNum].Ov.Count == 0 && zs.Secs[zr.Overlap].Lock == null, "po zwolnieniu przebiegu zwrotnica i odcinek drogi ochronnej wolne");
                    if (r4 != null)
                    {
                        z.Dopuszczone.Add(r4.Key);
                        var ds = new Simulator(st, options: options) { User = sim.User };
                        ds.Page = PageOf(zr.Start); ds.Exec(Cmd(zr));
                        for (int k = 0; k < 160 && !ds.Routes.Values.Any(x => x.Id == zr.Id && x.State == "set"); k++) ds.Tick(0.25);
                        var w4 = ds.WhyNot(r4);
                        Z(w4.Count == 0, $"{r4.Id} dopuszczony jednocześnie z {zr.Id} mimo wspólnego odcinka {Station.Lbl(zr.Overlap)}" + (w4.Count > 0 ? ": " + w4[0] : ""));
                    }
                    else sb.AppendLine("zależności specjalne: brak przebiegu blokowanego tylko drogą ochronną – bez kontroli „dopuszczone”");
                }
            }
            finally { st.Zal = zalOrig; }
            sb.AppendLine($"ZALEŻNOŚCI SPECJALNE: kontrola {zOk} z {zTot}");
        }
        // karty zwrotnic (PODZIAL_MODULOW krok 5): brak kontroli, rozprucie przy zajętości, KSR, nadzór czasu – osobny symulator bez pociągów
        {
            var ks = new Simulator(st, options: options) { User = sim.User };
            int kOk = 0, kTot = 0;
            void K(bool c, string m) { kTot++; if (c) kOk++; sb.AppendLine($"karty: {(c ? "OK  " : "BŁĄD")} {m}"); }
            void Run(double s) { for (double t = 0; t < s; t += 0.25) ks.Tick(0.25); }
            var sws = st.Switches.Values.Where(x => !x.Manual).Take(2).Select(x => x.Num).ToList();
            // trzecia (zamarznięcie) – w innym odcinku niż druga (jej odcinek test zajmuje)
            var swc = st.Switches.Values.FirstOrDefault(x => !x.Manual && sws.Count == 2 && !sws.Contains(x.Num) && x.Sec != st.Switches[sws[1]].Sec);
            if (swc != null) sws.Add(swc.Num);
            if (sws.Count == 3)
            {
                string a = sws[0], b = sws[1], c = sws[2]; var wa = ks.Sws[a]; var wb = ks.Sws[b]; var wc = ks.Sws[c];
                // brak kontroli przy wolnym odcinku
                ks.Instruktor.ApplyFault("swRozpr", a, false); Run(0.5);
                K(wa.NoCtrl && !wa.Rozpr, $"zwr. {Station.Lbl(a)}: uszkodzenie iglic przy wolnym odcinku – brak kontroli, bez rozprucia");
                ks.Instruktor.ApplyFault("swRozpr", a, true); Run(0.5);
                K(!wa.NoCtrl && !wa.Rozpr, $"zwr. {Station.Lbl(a)}: po naprawie kontrola położenia „{wa.Pos}”");
                // najechanie od gałęzi przy iglicach w drugim położeniu i zajętym odcinku – rozprucie, KSR, brak kontroli
                var sec = st.Switches[b].Sec; var other = wb.Pos == "+" ? "-" : "+";
                ks.Instruktor.ApplyFault("secOcc", sec, false); ks.Urzadzenia.Najazd(b, other); Run(0.5);
                K(wb.Rozpr && !wb.NoCtrl, $"zwr. {Station.Lbl(b)}: najechanie od gałęzi „{other}” przy zajętym odcinku – rozprucie");
                ks.Page = PageOf(b); var ksr = ks.Exec($"{b} KSR", true); Run(0.5);
                K(ksr.Ok && !wb.Rozpr && wb.NoCtrl, $"zwr. {Station.Lbl(b)}: po KSR – brak kontroli (iglice uszkodzone), nie rozprucie");
                ks.Instruktor.ApplyFault("swRozpr", b, true); Run(0.5);
                K(!wb.NoCtrl && wb.Pos == other && ks.Urzadzenia.Iglice(b) == other, $"zwr. {Station.Lbl(b)}: po naprawie kontrola w położeniu „{other}”, w którym zostały iglice");
                // zamarznięcie: przekroczony czas, powrót do położenia wyjściowego
                var p0 = wc.Pos; var p1 = p0 == "+" ? "-" : "+";
                ks.Instruktor.ApplyFault("swFrozen", c, false); ks.Page = PageOf(c);
                var mv = ks.Exec($"{c} {(p1 == "+" ? "Plus" : "Minus")}"); Run(Simulator.Cfg.SwTimeout + 2);
                K(mv.Ok && wc.Moving != null && wc.Frozen && ks.Alarms.Any(x => x.Obiekt == Station.Lbl(c) && x.Zdarzenie.Contains("zbyt długo")), $"zwr. {Station.Lbl(c)}: zamarznięta – przekroczony czas przekładania, alarm{(mv.Ok ? "" : " (" + mv.Msg + ")")}");
                ks.Exec($"{c} {(p0 == "+" ? "Plus" : "Minus")}"); Run(Simulator.Cfg.SwTime + 1);
                K(wc.Moving == null && wc.Pos == p0 && !wc.NoCtrl, $"zwr. {Station.Lbl(c)}: powrót do położenia wyjściowego „{p0}” z kontrolą");
                // zwykłe przestawienie: kontrola dopiero po czasie przekładania (meldunek karty)
                ks.Instruktor.ApplyFault("swFrozen", c, true); ks.Exec($"{c} {(p1 == "+" ? "Plus" : "Minus")}"); Run(Simulator.Cfg.SwTime - 1);
                bool during = wc.Moving != null && wc.Pos == p0; Run(2);
                K(during && wc.Moving == null && wc.Pos == p1, $"zwr. {Station.Lbl(c)}: przestawienie do „{p1}” – kontrola po czasie przekładania");
            }
            sb.AppendLine($"KARTY ZWROTNIC: kontrola {kOk} z {kTot}");
        }
        // zasilanie jako urządzenie (krok 7): NN0 zatrzymuje napęd, zanik sieci – alarm i samoczynny agregat, agregat uszkodzony – AGR
        {
            var zs = new Simulator(st, options: options) { User = sim.User };
            int zOk = 0, zTot = 0;
            void Z(bool c, string m) { zTot++; if (c) zOk++; sb.AppendLine($"zasilanie: {(c ? "OK  " : "BŁĄD")} {m}"); }
            void Run(double s) { for (double t = 0; t < s; t += 0.25) zs.Tick(0.25); }
            var z = zs.Urzadzenia.Zasilanie;
            var sw = st.Switches.Values.FirstOrDefault(x => !x.Manual)?.Num;
            if (sw != null)
            {
                var w = zs.Sws[sw]; var p0 = w.Pos; var p1 = p0 == "+" ? "-" : "+"; var ruch = p1 == "+" ? "Plus" : "Minus";
                zs.Page = PageOf(sw);
                var mv = zs.Exec($"{sw} {ruch}"); Run(0.5);
                var onn = zs.Exec("ONN", true); Run(Simulator.Cfg.SwTime + 1);
                Z(mv.Ok && onn.Ok && !z.NN && !zs.Power.NN && w.Moving != null && zs.Urzadzenia.Iglice(sw) == p0, $"NN0 w czasie przekładania {Station.Lbl(sw)} – napęd stoi, iglice „{p0}”{(onn.Ok ? "" : " (" + onn.Msg + ")")}");
                var odrz = zs.Exec($"{sw} {(p0 == "+" ? "Plus" : "Minus")}");
                Z(!odrz.Ok && odrz.Msg.Contains("nastawcze"), $"polecenie przestawienia przy NN0 odrzucone: {odrz.Msg}");
                var nn = zs.Exec("NN", true); Run(Simulator.Cfg.SwTime + 1);
                Z(nn.Ok && z.NN && zs.Power.NN && w.Moving == null && w.Pos == p1, $"NN – napęd kończy przekładanie, kontrola „{p1}”{(nn.Ok ? "" : " (" + nn.Msg + ")")}");
            }
            zs.Instruktor.ApplyFault("mains", null, false); Run(1);
            Z(!zs.Power.Mains && zs.Alarms.Any(a => a.Zdarzenie.Contains("praca z UPS")) && !z.Agregat, "zanik sieci – alarm, praca z UPS");
            Run(Zasilanie.CzasRozruchu + 1);
            Z(z.Agregat && zs.Power.Gen, "agregat uruchomiony samoczynnie");
            zs.Instruktor.ApplyFault("mains", null, true); Run(1);
            Z(zs.Power.Mains && !zs.Power.Gen, "powrót sieci – agregat wyłączony");
            zs.Instruktor.ApplyFault("mainsGenFail", null, false); Run(Zasilanie.CzasRozruchu + 2);
            Z(!z.Agregat && zs.Alarms.Any(a => a.Zdarzenie.Contains("nie uruchomił")), "agregat uszkodzony – nie rusza samoczynnie, alarm");
            var agr = zs.Exec("AGR", true); Run(0.5);
            Z(agr.Ok && z.Agregat && zs.Power.Gen, $"AGR – agregat uruchomiony poleceniem{(agr.Ok ? "" : " (" + agr.Msg + ")")}");
            sb.AppendLine($"ZASILANIE: kontrola {zOk} z {zTot}");
        }
        // sygnały wg Ie-1 (krok 6): uzależnienie od następnego semafora, siatka zał. 1, karta sygnalizatora
        {
            var gs = new Simulator(st, options: options) { User = sim.User };
            int sOk = 0, sTot = 0;
            void G(bool c, string m) { sTot++; if (c) sOk++; sb.AppendLine($"sygnały: {(c ? "OK  " : "BŁĄD")} {m}"); }
            void Run(double s) { for (double t = 0; t < s; t += 0.25) gs.Tick(0.25); }
            bool Set(RouteDef r) { for (int k = 0; k < 160 && !gs.Routes.Values.Any(x => x.Id == r.Id && x.State == "set"); k++) gs.Tick(0.25); Run(0.5); return gs.Routes.Values.Any(x => x.Id == r.Id && x.State == "set"); }
            string Widz(string sg) => gs.Urzadzenia.SygnalWidziany(sg);
            var all = gs.RouteTable.Values.SelectMany(v => v).Where(r => r.Variant == 0 && r.Type == "P").ToList();
            // A → B (B semafor wyjazdowy z własnym przebiegiem pociągowym, który nie koliduje z A)
            (RouteDef A, RouteDef B) para = default;
            foreach (var a in all.Where(r => r.EndKind == "sig" && st.Signals[r.End].Type == "wyjazdowy" && gs.WhyNot(r).Count == 0))
            {
                var b = all.FirstOrDefault(r => r.Start == a.End && gs.WhyNot(r).Count == 0 && !r.Secs.Intersect(a.Secs).Any() && !r.Sw.Any(q => a.Sw.Any(p => p.Num == q.Num && p.Pos != q.Pos)));
                if (b != null) { para = (a, b); break; }
            }
            if (para.A != null)
            {
                var (A, B) = para;
                int kA = Sygnaly.Klasa(gs.SignalSpeed(A)), kB = Sygnaly.Klasa(gs.SignalSpeed(B));
                gs.Page = PageOf(A.Start); var ra = gs.Exec(Cmd(A)); bool setA = ra.Ok && Set(A);
                var a1 = Widz(A.Start);
                G(setA && a1 == Sygnaly.Dobierz(kA, "Stoj") && gs.Sigs[A.Start].Sig == a1,
                    $"{A.Id} (v {gs.SignalSpeed(A):0}), B={Station.Lbl(B.Start)} „Stój” → A wyświetla {a1} ({Sygnaly.Def(a1)?.OpisSwiatel()}), oczekiwane {Sygnaly.Dobierz(kA, "Stoj")}");
                gs.Page = PageOf(B.Start); var rb = gs.Exec(Cmd(B)); bool setB = rb.Ok && Set(B);
                var b1 = Widz(B.Start); var a2 = Widz(A.Start);
                G(setB && Sygnaly.Def(b1)?.V == kB && a2 == Sygnaly.Dobierz(kA, Sygnaly.Kolumna(b1)),
                    $"po otwarciu {B.Id}: B wyświetla {b1}, A zmienia się samoczynnie na {a2} (oczekiwane {Sygnaly.Dobierz(kA, Sygnaly.Kolumna(b1))}){(rb.Ok ? "" : " – " + rb.Msg)}");
                gs.Page = PageOf(B.Start); gs.Exec($"{B.Start} ZDP", true); Run(0.75);
                G(Widz(B.Start) == "S1" && Widz(A.Start) == a1, $"po zwolnieniu {B.Id}: B {Widz(B.Start)}, A wraca do {Widz(A.Start)}");
                gs.Page = PageOf(A.Start); gs.Exec($"{A.Start} ZDP", true); Run(0.75);
                // uszkodzenie światła zezwalającego: karta nie zapala sygnału, KZ zgłasza §26
                gs.Instruktor.ApplyFault("sigLamp", A.Start, false); Run(0.5);
                gs.Page = PageOf(A.Start); gs.Exec(Cmd(A)); for (int k = 0; k < 80; k++) gs.Tick(0.25);
                G(Widz(A.Start) == "S1" && gs.Alarms.Any(x => x.Obiekt == Station.Lbl(A.Start) && x.Zdarzenie.Contains("nie wyświetlił")),
                    $"{Station.Lbl(A.Start)} z uszkodzonym światłem zezwalającym: wyświetla {Widz(A.Start)}, alarm §26");
                gs.Instruktor.ApplyFault("sigLamp", A.Start, true); Run(1);
                G(Sygnaly.Def(Widz(A.Start))?.V != null, $"po naprawie {Station.Lbl(A.Start)} wyświetla {Widz(A.Start)}");
            }
            else sb.AppendLine("sygnały: brak pary przebiegów A → B w układzie");
            // siatka zał. 1: każda para (prędkość, następny) ma dokładnie jeden sygnał
            int siatka = 0; foreach (var k in new[] { 0, 100, 60, 40 }) foreach (var c in new[] { "Vmax", "100", "40/60", "Stoj" }) if (Sygnaly.Tab.Values.Count(d => d.V == k && d.Nast == c) == 1) siatka++;
            G(siatka == 16, $"tabela Ie-1 zał. 1: {siatka} z 16 pól siatki (S2–S13a)");
            // SBL 3- i 4-stawna: ciąg odstępowych w kierunku zasadniczym szlaku (Ie-1 § 4 ust. 13 pkt 3 lit. b – S3: dwa odstępy wolne)
            var blk = st.Blocks.Values.Where(b => b.Type == "sbl").Select(b => (B: b, Sigs: st.Signals.Values.Where(s => s.Szlak == b.Id && s.Type == "odstepowy" && s.Dir == b.DefDir).ToList()))
                .Where(x => x.Sigs.Count >= 2).OrderByDescending(x => x.Sigs.Count).FirstOrDefault();
            if (blk.B != null)
            {
                int asp0 = blk.B.Aspects;
                foreach (var stawn in new[] { 3, 4 })
                {
                    blk.B.Aspects = stawn;
                    var ss = new Simulator(st, options: options) { User = sim.User };
                    for (int k = 0; k < 4; k++) ss.Tick(0.25);
                    // kolejność od początku szlaku: odstępowy, za którym jest drugi, stoi wcześniej
                    var ciag = blk.Sigs.Select(s => s.Name).ToList();
                    var nastepny = ciag.ToDictionary(n => n, n => ciag.FirstOrDefault(m => m != n && ss.Urzadzenia.SygnalWidziany(m) != null && IsNext(ss, n, m)));
                    ciag = ciag.OrderByDescending(n => Depth(n, nastepny)).ToList();
                    var w1 = string.Join(" → ", ciag.Select(n => $"{Station.Lbl(n)} {ss.Urzadzenia.SygnalWidziany(n)}"));
                    var oczek = stawn == 4 ? ciag.Select((n, i) => i == ciag.Count - 1 ? "S5" : i == ciag.Count - 2 ? "S3" : "S2").ToList() : ciag.Select((n, i) => i == ciag.Count - 1 ? "S5" : "S2").ToList();
                    G(ciag.Select(n => ss.Urzadzenia.SygnalWidziany(n)).SequenceEqual(oczek), $"szlak {blk.B.Id}, SBL {stawn}-stawna, odstępy wolne: {w1} (oczekiwane {string.Join(" ", oczek)})");
                    if (stawn == 4)
                    {
                        // zajęty odstęp za ostatnim odstępowym: ostatni S1, przedostatni S5, wcześniejszy S3
                        var ost = st.Signals[ciag[^1]]; var nx = ss.Forward(ost.Node, ost.Dir, null).FirstOrDefault();
                        if (nx != null)
                        {
                            var sec = st.Edges[nx.Edge].Sec;
                            ss.Instruktor.ApplyFault("secOcc", sec, false); for (int k = 0; k < 4; k++) ss.Tick(0.25);
                            var w2 = string.Join(" → ", ciag.Select(n => $"{Station.Lbl(n)} {ss.Urzadzenia.SygnalWidziany(n)}"));
                            var oc2 = ciag.Select((n, i) => i == ciag.Count - 1 ? "S1" : i == ciag.Count - 2 ? "S5" : i == ciag.Count - 3 ? "S3" : "S2").ToList();
                            G(ciag.Select(n => ss.Urzadzenia.SygnalWidziany(n)).SequenceEqual(oc2), $"szlak {blk.B.Id}, SBL 4-stawna, odstęp {Station.Lbl(sec)} zajęty: {w2} (oczekiwane {string.Join(" ", oc2)})");
                        }
                    }
                }
                blk.B.Aspects = asp0;
            }
            static bool IsNext(Simulator s, string a, string b)
            {
                var d = s.L.Signals[a]; string node = d.Node, from = null;
                for (int k = 0; k < 200; k++)
                {
                    var nx = s.Forward(node, d.Dir, from).FirstOrDefault(); if (nx == null) return false;
                    node = s.L.Other(nx.Edge, node); from = nx.Edge;
                    var f = s.L.Nodes[node].Signals.FirstOrDefault(x => s.L.Signals[x].Dir == d.Dir && s.L.Signals[x].Type is "odstepowy" or "wjazdowy");
                    if (f != null) return f == b;
                }
                return false;
            }
            static int Depth(string n, Dictionary<string, string> nx) { int k = 0; while (nx.TryGetValue(n, out var m) && m != null && k < 50) { n = m; k++; } return k; }
            sb.AppendLine($"SYGNAŁY: kontrola {sOk} z {sTot}");
        }
        foreach (var r in todo.Where(r => !ok.Contains(r.Id))) sb.AppendLine($"NIE NASTAWIONO {r.Id} ({Cmd(r)}): " + (failed.TryGetValue(r, out var why) ? why : done.Contains(r) ? "przyjęty, ale nie doszedł do sygnału zezwalającego" : string.Join(", ", sim.WhyNot(r).Take(3))));
        foreach (var e in sim.Events.Where(e => e.Kategoria is "Ruch" or "Alarm" or "Uwaga")) sb.AppendLine($"{e.Czas} {e.Kategoria}: {e.Zdarzenie}");
        sb.AppendLine("Pociągi: " + string.Join("; ", tr.List.Select(t => $"{t.Num} {t.State} wait={t.WaitingAt}")));
        sim.PodsumujGranice();
        File.WriteAllText(outPath, sb.ToString());
        // pełny dziennik zdarzeń – porównanie „przed / po” przy przenoszeniu kodu między modułami
        File.WriteAllLines(outPath + ".zdarzenia", sim.Events.Select(e => $"{e.Czas}|{e.Kategoria}|{e.TypObiektu}|{e.Obiekt}|{e.Stacja}|{e.Zrodlo}|{e.Zdarzenie}"));
    }

    /// <summary>Przebieg scenariusza z automatycznym dyżurnym (test rozkładu): LcsWidzew.exe --selftest wynik.txt ic_05</summary>
    public static string RunScenario(string stationPath, string outPath, string key, string onlyNum = null, SimulatorOptions options = null)
    {
        var sb = new StringBuilder();
        var st = Station.Load(stationPath);
        var sim = new Simulator(st, options: options);
        var tr = new Trains(sim);
        sim.User = new User { Name = "auto", Role = "dyżurny ruchu" };
        tr.Load(key);
        if (onlyNum != null) sim.Rozklad.Queue = sim.Rozklad.Queue.Where(q => q.Num == onlyNum || q.Num == onlyNum + "M" || q.Duty?.Num == onlyNum).ToList();
        sb.AppendLine($"Scenariusz {key}: start {sim.Clock()}, w kolejce {sim.Rozklad.Queue.Count}");
        foreach (var q in sim.Rozklad.Queue) sb.AppendLine($"  {sim.Clock(q.T)} {q.Num,-8} {q.Cat,-5} {(q.From ?? q.StartSec),-9} → {q.To ?? "–",-4} {q.Track}");
        string PageOf(string key2) { var p = Station.PostOf(key2); return st.Pages.FirstOrDefault(x => x.Posts.Contains(p))?.Id ?? sim.Page; }
        CmdResult Ex(string page, string c)
        {
            sim.Page = page; var r = sim.Exec(c);
            if (r.Ok) sb.AppendLine($"{sim.Clock()} [{page}] {c}: {r.Msg}");
            var bid = st.Blocks.Keys.Where(k => c.StartsWith(k + " ")).OrderByDescending(k => k.Length).FirstOrDefault();   // nazwa szlaku może mieć spację
            if (r.Ok && c.Contains("Wbl") && bid != null)
            {
                var bd = st.Blocks[bid];
                sb.AppendLine($"     dbg {bid}: odstępy {string.Join(",", bd.SecsWE.Select(x => x + (sim.SecOcc(x) ? "*" : "")))}; pociągi: {string.Join(" ", tr.List.Where(t => t.Segs.Any(q => q.E != null && bd.SecsWE.Contains(st.Edges[q.E].Sec))).Select(t => t.Num))}");
            }
            return r;
        }
        int okRoutes = 0; var lastWbl = new Dictionary<string, double>(); double maxBok = 0, maxSt = 0, maxAll = 0;
        int pipOk = 0, pipTot = 0, pipObce = 0; var pipBledy = new List<string>();
        for (int i = 0; i < 3 * 3600 * 4; i++)
        {
            sim.Tick(0.25);
            foreach (var t in tr.List)
            {
                var hs = t.Segs.LastOrDefault(x => x.E != null); if (hs == null || t.Shunt) continue;
                var ed = st.Edges[hs.E]; var v = t.V * 3.6;
                maxAll = Math.Max(maxAll, v);
                if (ed.SwLimit > 0 && t.Segs.Where(x => x.E != null).All(x => st.Edges[x.E].SwLimit > 0 || true)) maxBok = Math.Max(maxBok, ed.SwLimit > 0 ? v : 0);
                if (!ed.Szlak && ed.SwLimit <= 0 && ed.VMax <= 0) maxSt = Math.Max(maxSt, v);
            }
            if (i % 8 == 0)
            {
                // PIP (po zajętościach) a położenie pociągów w terenie
                var okna = sim.Nadrzedny.Pip.Okna();
                foreach (var t in tr.List.Where(t => t.Window != null))
                {
                    pipTot++;
                    if (okna.GetValueOrDefault(t.Window)?.Contains(t.Num) == true) pipOk++;
                    else if (pipBledy.Count < 12) pipBledy.Add($"{sim.Clock()} {t.Num}: pociąg na {t.Window}, PIP {string.Join(", ", sim.Nadrzedny.Pip.Numery.Where(x => x.Nr == t.Num).Select(x => $"czoło {x.Czolo}, okno {x.Okno ?? "–"}").DefaultIfEmpty("brak numeru"))}");
                }
                pipObce += okna.Values.SelectMany(x => x).Count(n => !tr.List.Any(t => t.Num == n && t.Window != null));
            }
            if (i % 20 != 0) continue;
            // pozwolenia dla posterunków sąsiednich i drugiego końca szlaków wewnętrznych
            foreach (var (id, bs) in sim.Blocks)
            {
                if (bs.Req == null) continue;
                var b = st.Blocks[id];
                if (bs.Req.EndIdx == -1) Ex(PageOf(b.Ends[0].Post + ":"), id + (b.Eap ? " Poz" : " Pzk"));
                else if (b.Internal) Ex(PageOf(b.Ends[1 - bs.Req.EndIdx].Post + ":"), id + (b.Eap ? " Poz" : " Pzk"));
            }
            foreach (var t in tr.List.ToList())
            {
                if (t.Shunt && t.Duty != null && t.V < 0.05 && t.WaitingAt == null && t.WaitingSince(sim.T) > 10 && !sim.Routes.Values.Any(r => r.Type == "M" && r.Secs.Contains(st.Edges[t.Segs[^1].E ?? t.Segs[0].E].Sec)))
                {
                    // koniec przebiegu manewrowego (granica przy semaforze wjazdowym) – zmiana kierunku i jazda na tor peronowy
                    foreach (var bsig in tr.SignalsBehind(t))
                    {
                        var post = Station.PostOf(bsig);
                        var ends = t.Duty.Armed
                            ? st.Signals.Values.Where(x => x.Post == post && x.Type == "wyjazdowy" && x.Dir == st.Signals[bsig].Dir && x.ApproachSec != null && x.ApproachSec.Contains(":JT") && !x.ApproachSec.EndsWith("JT102") && !x.ApproachSec.EndsWith("JT104"))
                                .OrderBy(x => t.Duty.Track != null && x.ApproachSec == post + ":JT" + t.Duty.Track ? 0 : 1)
                            : new[] { "LW:P102", "LW:P104", "LW:N102", "LW:N104" }.Where(st.Signals.ContainsKey).Select(x => st.Signals[x]).Where(x => x.Dir == st.Signals[bsig].Dir);
                        bool done = false;
                        foreach (var en in ends) if (Ex(PageOf(bsig), $"{Station.Lbl(bsig)} {Station.Lbl(en.Name)} Manewr").Ok) { okRoutes++; done = true; break; }
                        if (done) break;
                    }
                    continue;
                }
                if (t.WaitingAt == null || t.V > 0.05 || t.State == "dwell" || sim.Sigs[t.WaitingAt].Route != null) continue;
                if (t.Shunt && t.Duty == null && !t.Loco) t.Duty = new UnitDuty { Num = null, Armed = false };   // test: skład po zakończeniu biegu – do bazy
                if (t.Shunt && t.Duty == null) continue;
                if (t.Shunt && t.Duty?.Armed == true && t.Segs.Any(x => x.E != null && st.Edges[x.E].Sec.Contains(":JT") && !st.Edges[x.E].Sec.EndsWith("JT102") && !st.Edges[x.E].Sec.EndsWith("JT104")) && t.Segs[^1].E != null && st.Edges[t.Segs[^1].E].Sec.Contains(":JT")) continue;
                var sig = t.WaitingAt; var page = PageOf(sig);
                if (t.Shunt && t.Duty != null && !t.Duty.Armed)
                {
                    bool okB = false;
                    foreach (var en in new[] { "LW:P102", "LW:P104", "LW:N102", "LW:N104" }.Where(x => st.Signals.ContainsKey(x) && st.Signals[x].Dir == st.Signals[sig].Dir))
                        if (Ex(page, $"{Station.Lbl(sig)} {Station.Lbl(en)} Manewr").Ok) { okRoutes++; okB = true; break; }
                    if (!okB)
                        foreach (var en in st.Signals.Values.Where(x => x.Post == Station.PostOf(sig) && x.Type == "wjazdowy" && x.Dir == -st.Signals[sig].Dir))
                            if (Ex(page, $"{Station.Lbl(sig)} {Station.Lbl(en.Name)} Manewr").Ok) { okRoutes++; break; }
                    continue;
                }
                var routes = sim.RouteTable.GetValueOrDefault(sig, new()).Where(r => r.Type == (t.Shunt ? "M" : "P") && r.Variant == 0).ToList();
                bool Baza(RouteDef r) => r.Secs.Any(x => x.EndsWith("JT102") || x.EndsWith("JT104"));
                if (t.Shunt)
                {
                    // manewr z bazy: przebieg (także złożony) do semafora wyjazdowego toru peronowego ŁW
                    var post = Station.PostOf(sig);
                    var ends = st.Signals.Values.Where(x => x.Post == post && x.Type == "wyjazdowy" && x.Dir == st.Signals[sig].Dir && x.ApproachSec != null && x.ApproachSec.Contains(":JT") && !x.ApproachSec.EndsWith("JT102") && !x.ApproachSec.EndsWith("JT104"))
                        .OrderBy(x => t.Duty?.Track != null && x.ApproachSec == post + ":JT" + t.Duty.Track ? 0 : 1);
                    bool ok = false;
                    foreach (var en in ends) if (Ex(page, $"{Station.Lbl(sig)} {Station.Lbl(en.Name)} Manewr").Ok) { okRoutes++; ok = true; break; }
                    if (!ok)
                        foreach (var en in st.Signals.Values.Where(x => x.Post == post && x.Type == "wjazdowy" && x.Dir == -st.Signals[sig].Dir).OrderBy(x => x.Dir > 0 ? 0 : 1))
                            if (Ex(page, $"{Station.Lbl(sig)} {Station.Lbl(en.Name)} Manewr").Ok) { okRoutes++; break; }
                    continue;
                }
                // szlak wewnętrzny – gdy szlak docelowy nie zaczyna się na tym posterunku albo pociąg jedzie do ŁN / ŁF
                bool toLcs = t.StopAt != null && (t.StopAt.Contains("LF") || t.StopAt.Contains("LN")) || (t.To == null && t.Term != null)
                    || (t.To != null && st.Blocks.TryGetValue(t.To, out var tob) && !tob.Ends.Any(x => x.Post == Station.PostOf(sig)));
                var cand = routes.Where(r => !Baza(r) && (r.EndKind != "szlak" || r.End == t.To || (st.Blocks[r.End].Internal && (toLcs || t.To == null)))).OrderBy(r => r.End == t.To ? 0 : r.EndKind == "szlak" ? 2 : 1).ToList();
                if (t.WaitingSince(sim.T) > 300 && !t.LoggedStuck) { t.LoggedStuck = true; sb.AppendLine($"{sim.Clock()} UTKNĄŁ {t.Num} przed {sig}: " + string.Join(" | ", cand.Select(r => r.Id + ": " + string.Join(",", sim.WhyNot(r).Take(2))))); }
                foreach (var r in cand)
                {
                    if (r.EndKind == "szlak" && !sim.BlockAllowsExit(r.End, st.Signals[sig].Dir))
                    {
                        // bez przełączania kierunku tam i z powrotem: kolejna zmiana najwcześniej po 2 min
                        if (sim.T - lastWbl.GetValueOrDefault(r.End, -1e9) > 120 && Ex(page, $"{r.End} Wbl {(st.Signals[sig].Dir > 0 ? "E" : "W")}").Ok) lastWbl[r.End] = sim.T;
                        continue;
                    }
                    var res = Ex(page, $"{Station.Lbl(sig)} {Station.Lbl(r.End)} {(t.Shunt ? "Manewr" : "Pociąg")}");
                    if (res.Ok) { okRoutes++; break; }
                }
            }
        }
        sb.AppendLine($"Prędkość czoła: na rozjazdach na bok max {maxBok:0} km/h (limit 40), na torach stacyjnych max {maxSt:0} km/h (limit 60), ogółem max {maxAll:0} km/h");
        sb.AppendLine($"Nastawione przebiegi: {okRoutes}, wjazdy {sim.Stats.TrainsIn}, wyjazdy {sim.Stats.TrainsOut}");
        foreach (var e in sim.Events.Where(e => e.Kategoria is "Ruch" or "Alarm" or "Uwaga")) sb.AppendLine($"{e.Czas} {e.Kategoria}: {e.Zdarzenie}");
        sb.AppendLine("Pozostałe: " + string.Join("; ", tr.List.Select(t => $"{t.Num} {t.Cat} {t.State} wait={t.WaitingAt}")));
        sb.AppendLine("Niewykonane z kolejki: " + string.Join(", ", sim.Rozklad.Queue.Where(q => !q.Done).Select(q => q.Num)));
        sb.AppendLine($"PIP: numer w oknie pociągu {pipOk} z {pipTot} kontroli, numery bez pociągu w oknie: {pipObce}");
        foreach (var x in pipBledy) sb.AppendLine("   PIP " + x);
        sim.PodsumujGranice();
        if (outPath != null)
        {
            File.WriteAllText(outPath, sb.ToString());
            // Ten sam pełny dziennik co dla Run; obejmuje również odrzucenia poleceń, nie tylko podsumowanie scenariusza.
            File.WriteAllLines(outPath + ".zdarzenia", sim.Events.Select(e => $"{e.Czas}|{e.Kategoria}|{e.TypObiektu}|{e.Obiekt}|{e.Stacja}|{e.Zrodlo}|{e.Zdarzenie}"));
        }
        if (onlyNum == null) return sb.ToString();
        var evs = sim.Events.Where(e => e.Kategoria == "Ruch").Select(e => e.Zdarzenie).ToList();
        var left = evs.LastOrDefault(e => e.Contains("opuścił obszar")); var parked = evs.LastOrDefault(e => e.Contains("odstawiony"));
        var rem = tr.List.Where(t => !t.Loco).Select(t => $"{t.Num} {t.State} czeka={Station.Lbl(t.WaitingAt)} na {Station.Lbl(t.Segs.LastOrDefault(x => x.E != null)?.E is string ee ? st.Edges[ee].Sec : "")}").ToList();
        return left != null ? "OK – " + left : parked != null && rem.Count == 0 ? "OK – " + parked : rem.Count == 0 ? "OK – bieg zakończony" : "STOI: " + string.Join("; ", rem) + " | ostatnie: " + string.Join(" / ", evs.TakeLast(2));
    }

    /// <summary>Każdy rodzaj biegu z rozkładu (wjazd, wyjazd, postoje, zmiany czoła, baza) osobno – jeden pociąg na pustym układzie.</summary>
    public static void RunPatterns(string stationPath, string outPath, string key, SimulatorOptions options = null)
    {
        var sb = new StringBuilder();
        var st = Station.Load(stationPath); var sim = new Simulator(st, options: options); var tr = new Trains(sim); tr.Load(key);
        string Pat(TimetableEntry q) => $"{q.Cat}|{q.From ?? q.StartSec?.Split(':')[0] + (q.Duty != null ? "-baza" : "")}|{q.To}|{string.Join(">", (q.Track ?? "").Split('→').Select(x => x.Trim().Split(' ').FirstOrDefault(y => y is "ŁW" or "ŁF" or "ŁN")))}|{(q.Term != null ? (q.Term.Reverse ? "rev" : "") + (q.Term.Odstaw ? "odst" : "") : "")}";
        var groups = sim.Rozklad.Queue.Where(q => !q.Loco || q.Duty != null).GroupBy(Pat).ToList();
        sb.AppendLine($"Rodzajów biegu: {groups.Count} (pociągów {sim.Rozklad.Queue.Count})");
        int ok = 0;
        foreach (var g in groups)
        {
            var q = g.First(); var num = q.Duty?.Num ?? q.Num;
            var res = RunScenario(stationPath, null, key, num, options);
            if (res.StartsWith("OK")) ok++;
            sb.AppendLine($"{(res.StartsWith("OK") ? "✓" : "✗")} [{g.Count(),2}×] {g.Key,-60} np. {num}: {res}");
        }
        sb.AppendLine($"Przechodzi {ok} z {groups.Count} rodzajów biegu");
        File.WriteAllText(outPath, sb.ToString());
    }
}
