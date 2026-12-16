// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Lcs.Model;
using LcsWidzew.UI;

namespace Lcs.EdytorZobrazowania2;

/// <summary>Dowody, że style zobrazowania się nie mieszają (PLAN_EDYTOR_MOR.md § 2a). Porównanie pikseli z poprzednią wersją – osobno, opcją --png.</summary>
public static partial class Test
{
    /// <summary>Obcy styl do prób odmowy – tylko w teście, nie ma go na liście stylów.</summary>
    sealed class StylProbny : ObrStyl
    {
        public override IReadOnlyList<(string Styl, string Nazwa)> Odmiany(string typ) => Array.Empty<(string, string)>();
        public override double? WysNapisu => null;
        public override bool OpisyNaPulpit => false;
        public override bool RodzajePrzejazdow => false;
        public override int ZasiegPrzejazdu => 28;
        public override (int Strzalka, int Semafor, int OpisOdcinka) KoniecSzlakuOdl => (60, 40, 0);
        public override (int Pole, int Przerwa, bool Kolumna, bool NazwyPol, bool PoleDoSemafora) Sbl => (40, 6, false, false, false);
        public override (double Strzalka, double Semafor) KoniecPrzyOdstepach(double dl) => (dl + 18, dl + 58);
        public override string Wyglad => "proba";
        public override string Nazwa => "Próbny";
        public override int Siatka => 8;
        public override IReadOnlyList<(int X, int Y)> Kierunki { get; } = new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 2), (-1, 2), (1, -2), (-1, -2) };
        public override string KierunkiOpis => "co 1 : 2";
        public override IReadOnlyList<Pozycja> Paleta { get; } = new Pozycja[] { new(ObrSymbole.Semafor, "1") };
        public override IReadOnlyList<string> PozaPaleta { get; } = Array.Empty<string>();
        public override IReadOnlyList<(string Typ, string Nazwa, string Opis)> Klocki { get; } = Array.Empty<(string, string, string)>();
        public override ObrGraf.Fragment Klocek(string typ, int h, int wariant) => new();
        public override List<ObrStrefa> StrefyDomyslne(int szer, int wys) => new();
        public override List<int> RzedyDomyslne(int wys) => new();
        protected override double Waga(int x, int y) => 1;
        public override string Katy => "1 : 2";
        public override (int X, int Y) Skos => (1, 2);
        public override int SiatkaRzedow(int g) => 2 * g;
        public override int[] OpisDomyslny(ObrObraz o, ObrElement el) => new[] { 0, 0 };
    }

    static bool Odmawia<T>(Action a, string tekst) where T : Exception
    {
        try { a(); return false; } catch (T ex) { return ex.Message.Contains(tekst, StringComparison.OrdinalIgnoreCase); }
    }

    static async Task RunStyle(MainWindow w)
    {
        var dir = Path.Combine(Path.GetTempPath(), "edytor_zob2_test_style"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        foreach (var f in new[] { "mijanka_testowa.ut.json", "mijanka_testowa.zob.json" }) File.Copy(Path.Combine(AppContext.BaseDirectory, "Testy", f), Path.Combine(dir, f));
        var zob = Path.Combine(dir, "a.zob.json");
        Ok(w.OpenPath(Path.Combine(dir, "mijanka_testowa.zob.json")) && w.SaveDoc(false, zob), "zobrazowanie do prób stylów");
        await Settle(w);

        // plik wersji 2: bez nazwy stylu, otwarty i zapisany – ta sama treść
        var t0 = File.ReadAllText(zob);
        Ok(w.OpenPath(zob) && w.SaveDoc(false, zob) && File.ReadAllText(zob) == t0 && !t0.Contains("\"wyglad\"") && ObrDocument.WersjaPliku(t0) == 2, "plik wersji 2 otwarty i zapisany – treść bez zmian, bez pola „wyglad”");

        // wersja 3: nieznany styl, brak stylu, styl przy wersji 2 – odmowa; otwarte zobrazowanie zostaje
        string Wariant(string nazwa, int wersja, string wyglad)
        {
            var j = JsonNode.Parse(t0)!.AsObject(); j["version"] = wersja; if (wyglad != null) j["wyglad"] = wyglad;
            var p = Path.Combine(dir, nazwa); File.WriteAllText(p, j.ToJsonString()); return p;
        }
        var v3 = Wariant("obcy.zob.json", 3, "proba"); var v3t = File.ReadAllText(v3); var doc = w.Doc;
        Ok(!w.OpenPath(v3) && w.LastMessage.Contains("Nieznany styl") && w.Doc == doc && File.ReadAllText(v3) == v3t, $"plik w nieznanym stylu – odmowa ({w.LastMessage})");
        Ok(!w.OpenPath(Wariant("bez.zob.json", 3, null)) && !w.OpenPath(Wariant("stary.zob.json", 2, "proba")) && !w.OpenPath(Wariant("v4.zob.json", 4, null)) && w.Doc == doc,
            "wersja 3 bez stylu, styl w wersji 2, wersja 4 – odmowa");
        Ok(w.DolaczZob(v3) is string od && od.Contains("Nieznany styl") && w.Doc.P.Obrazy.Count == 1, "Dołącz zobrazowanie w obcym stylu – odmowa, obraz bez zmian");
        Ok(Odmawia<InvalidDataException>(() => PulpitStyl.Dla("proba"), "Nieznany styl") && Odmawia<InvalidDataException>(() => StylRysunku.Dla("proba"), "Nieznany styl"), "rysowanie: nieznany styl – odmowa na pulpicie i w edytorze");
        Ok(Odmawia<InvalidOperationException>(() => _ = new ObrObraz().Styl, "bez stylu"), "obraz bez stylu – błąd, nie styl domyślny");

        // schowek pamięta styl
        var obcy = new StylProbny(); var ob = w.Obraz;
        var fr = ObrGraf.Kopiuj(ob, ob.Wezly.Select(x => x.Id), ob.Odcinki.Select(x => x.Id)); int nOdc = ob.Odcinki.Count;
        Ok(fr.Styl == ob.Styl, "skopiowany fragment pamięta styl"); fr.Styl = obcy;
        Ok(Odmawia<InvalidOperationException>(() => ObrGraf.Wklej(ob, fr, 8, 8), "mieszać") && ob.Odcinki.Count == nOdc, "wklejenie fragmentu obcego stylu – odmowa");
        w.SchowekTest(fr); w.Paste(false);
        Ok(w.Obraz.Odcinki.Count == nOdc && w.LastMessage.Contains("mieszać"), $"Ctrl+V – odmowa z wyjaśnieniem ({w.LastMessage})");

        // własne klocki: obcego stylu nie widać na liście, ale zostaje w bibliotece
        var byly = MainWindow.KlockiPath; MainWindow.KlockiPath = Path.Combine(dir, "klocki.json");
        w.SelectAll(); w.WczytajKlocki();
        ObrKlocki.Zapisz(MainWindow.KlockiPath, new() { new() { Nazwa = "Obcy", Wyglad = "proba", Fragment = fr }, new() { Nazwa = "Dawny", Fragment = fr } });
        w.WczytajKlocki();
        Ok(w.Wlasne.Count == 2 && !w.KlocekBtns.ContainsKey("w:0") && w.KlocekBtns.ContainsKey("w:1"), "„Moje klocki”: tylko klocki tego stylu (dawne bez wpisu – jak pliki wersji 2)");
        w.SelectAll(); w.ZapiszKlocek("Nowy");
        Ok(ObrKlocki.Wczytaj(MainWindow.KlockiPath) is { Count: 3 } kl && kl[0].Wyglad == "proba" && kl[2].Wyglad == ob.Styl.Wyglad, "zapis klocka nie gubi klocków innego stylu");
        MainWindow.KlockiPath = byly; w.WczytajKlocki();

        // eksport: styl pliku wersji 2 – bez wpisu; nazwa stylu trafia do „display” i pulpit go nie podmienia
        var zp = ObrKompilacja.Kompiluj(w.Doc.Ut, w.Doc.P).Zob;
        var bez = DoSymulatora.Buduj(w.Doc.Ut, zp).Json.ToJsonString(); zp.Wyglad = "proba"; var zSt = DoSymulatora.Buduj(w.Doc.Ut, zp).Json.ToJsonString();
        Ok(!bez.Contains("\"wyglad\"") && JsonNode.Parse(zSt)?["display"]?["wyglad"]?.GetValue<string>() == "proba", "eksport: nazwa stylu w „display”, dla wersji 2 bez wpisu");
        var stacja = Path.Combine(dir, "station.json"); File.WriteAllText(stacja, zSt);
        Ok(Odmawia<InvalidDataException>(() => PulpitStyl.Dla(LcsWidzew.Model.Station.Load(stacja).Wyglad), "Nieznany styl"), "układ w nieznanym stylu – pulpit odmawia");

        // każdy styl: wszystkie symbole palety bez znaku błędu; kopia obrazu i paleta od nowa
        foreach (var st in ObrStyl.Wszystkie)
        {
            var rys = StylRysunku.Dla(st.Wyglad);
            var zle = st.Paleta.Select(p => p.Typ).Where(t => MaZnakBledu((DrawingImage)rys.Ikona(t))).ToList();
            Ok(zle.Count == 0 && MaZnakBledu((DrawingImage)rys.Ikona("nieznany")), $"{st.Nazwa}: ikony {st.Paleta.Count} symboli palety bez znaku błędu, nieznany symbol – znak błędu {string.Join(", ", zle)}");
            Ok(st.Paleta.Select(p => p.Klawisz).Distinct().Count() == st.Paleta.Count, $"{st.Nazwa}: klawisze palety bez powtórzeń");
        }
        Ok(ob.Kopia().Styl == ob.Styl, "kopia obrazu – ten sam styl");
        int nSym = w.SymBtns.Count, nKl = w.KlocekBtns.Count; w.BuildPalette();
        Ok(w.SymBtns.Count == nSym && w.KlocekBtns.Count == nKl, $"paleta zbudowana od nowa (zmiana stylu pliku): {nSym} symboli, {nKl} klocków");

        // kierunki ze stylu: dotychczasowe co 45° i próbne 1 : 2
        var s45 = ObrStyl.Nowego; int[] P(int x, int y) => new[] { x, y };
        Ok(s45.Osiowy(P(0, 0), P(16, 16)) && !s45.Osiowy(P(0, 0), P(8, 16)) && obcy.Osiowy(P(0, 0), P(8, 16)) && !obcy.Osiowy(P(0, 0), P(16, 16))
           && obcy.Kierunek(P(0, 0), 9, 15, 8).SequenceEqual(P(8, 16)) && obcy.NaOdcinku(P(0, 0), P(32, 64), 9, 17, 8).SequenceEqual(P(8, 16)), "kierunki torów ze stylu (45° i próbnie 1 : 2)");
        var ukos = new ObrObraz { Styl = obcy, Elementy = { new ObrElement { Typ = ObrSymbole.Peron, P = P(0, 0) } } };
        Ok(ObrSymbole.Uwagi(ukos).Any(u => u.Tekst.Contains("nie występuje w stylu")), "F7: uwaga o symbolu, którego styl nie ma");
    }

    /// <summary>Znak błędu (<see cref="PulpitStyl.Nieznany"/>) rysowany jest czystą czerwienią, której nie ma w ikonach.</summary>
    static bool MaZnakBledu(DrawingImage img)
    {
        var v = new DrawingVisual(); using (var dc = v.RenderOpen()) dc.DrawImage(img, new Rect(0, 0, 80, 48));
        var b = new RenderTargetBitmap(80, 48, 96, 96, PixelFormats.Pbgra32); b.Render(v);
        var px = new byte[80 * 48 * 4]; b.CopyPixels(px, 80 * 4, 0);
        for (int i = 0; i < px.Length; i += 4) if (px[i + 2] > 240 && px[i] < 10 && px[i + 1] < 10) return true;
        return false;
    }
}
