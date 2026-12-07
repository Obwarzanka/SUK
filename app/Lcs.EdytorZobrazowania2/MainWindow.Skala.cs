using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// „Przeskaluj rysunek” w zakładce Obraz (prośba właściciela 2026-12-07): pulpit mniejszy albo większy, tylko geometria (<see cref="ObrSkala"/>).
/// Ten obraz albo wszystkie obrazy zobrazowania tą samą skalą – obszar rozdzielony na kilka obrazów nadal do siebie pasuje
/// (krawędzie i końce torów na krawędzi przeliczane tak samo). Jedna zmiana – Ctrl+Z cofa rysunek i zapamiętane położenia w mapie gry.
/// </summary>
public partial class MainWindow
{
    /// <summary>Cofnięcie / ponowienie skali: nazwa zmiany → „geom” mapy gry każdego obrazu przed i po.</summary>
    readonly Dictionary<string, Dictionary<string, (JsonObject Przed, JsonObject Po)>> mapaZmianSkali = new();
    int licznikSkali;

    void BuildSkalaPanel()
    {
        ImgPanel.Children.Add(Label("Przeskaluj rysunek [%]"));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
        var box = new TextBox { Width = 60, Text = "100", Margin = new Thickness(0, 0, 6, 0), ToolTip = $"{ObrSkala.Min * 100:0}–{ObrSkala.Max * 100:0} %, np. 50 – o połowę mniejszy, 150 – półtora raza większy" };
        int wszystkich = Doc.P.Obrazy.Count;
        var wsz = new CheckBox { Content = $"wszystkie obrazy ({wszystkich})", IsChecked = wszystkich > 1, IsEnabled = wszystkich > 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "Ta sama skala na każdym obrazie zobrazowania – obszar podzielony na kilka obrazów nadal do siebie pasuje" };
        void Wykonaj()
        {
            var t = box.Text.Trim().TrimEnd('%').Trim().Replace(',', '.');
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var pr)) { Message("Skala: wpisz liczbę procent, np. 75"); return; }
            Przeskaluj(pr / 100, wsz.IsChecked == true);
        }
        box.KeyDown += (s, e) => { if (e.Key == Key.Enter) Wykonaj(); };
        row.Children.Add(box);
        row.Children.Add(Btn("Przeskaluj", (s, e) => Wykonaj(), "Zmienia położenie torów, symboli, opisów i wymiary obrazu; wielkość symboli i napisów zostaje (Ctrl+Z cofa)"));
        row.Children.Add(wsz);
        ImgPanel.Children.Add(row);
        ImgPanel.Children.Add(Note("Tylko geometria: odstępy torów, długości, wymiary obrazu. Symbole i napisy tej samej wielkości. Zaokrąglenie do siatki, ukosy zostają co 45°."));
    }

    /// <summary>Przeskalowanie bieżącego obrazu albo wszystkich; null – odmowa (skala poza zakresem, 100 %).</summary>
    public ObrSkala.Wynik Przeskaluj(double s, bool wszystkie)
    {
        if (Doc == null || Obraz == null) return null;
        if (double.IsNaN(s) || s < ObrSkala.Min - 1e-9 || s > ObrSkala.Max + 1e-9) { Message($"Skala: od {ObrSkala.Min * 100:0} do {ObrSkala.Max * 100:0} %"); return null; }
        if (Math.Abs(s - 1) < 1e-9) { Message("Skala 100 % – bez zmian"); return null; }
        var ids = wszystkie ? Doc.P.Obrazy.Select(o => o.Id).ToList() : new List<string> { Current };
        int g = Doc.P.Siatka;
        var nazwa = $"Skala rysunku {s * 100:0.#} % ({++licznikSkali})";
        ObrSkala.Wynik wynik = null;
        // jedna funkcja osi dla wszystkich skalowanych obrazów – ta sama współrzędna na dwóch obrazach daje ten sam wynik
        Doc.Change(nazwa, p => wynik = ObrSkala.Skaluj(p.Obrazy.Where(o => ids.Contains(o.Id)).ToList(), s, g));
        // mapa gry (SimRail): zapamiętane położenia odcinków w tej samej skali – konwerter znajdzie obiekt gry po przerysowaniu
        if (MapaGry != null)
        {
            var z = new Dictionary<string, (JsonObject, JsonObject)>();
            foreach (var id in ids) { var przed = MapaGry.Geom(id); MapaGry.SkalujGeom(id, wynik.Fx, wynik.Fy); z[id] = (przed, null); }
            try
            {
                ZapiszMape();
                foreach (var id in ids) z[id] = (z[id].Item1, MapaGry.Geom(id));
                mapaZmianSkali[nazwa] = z;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); }
        }
        View.Fit();
        var o0 = Obraz;
        Message($"Przeskalowano {(ids.Count > 1 ? $"{ids.Count} obrazy" : "obraz")} do {s * 100:0.#} % – {o0.Szer} × {o0.Wys} j."
                + (wynik.Opis() is { Length: > 0 } op ? "; " + op : "")
                + (wynik.Czysty ? "" : " – popraw ręcznie albo Ctrl+Z")
                + (StanGry != null ? "; propozycje z gry – Przelicz (F5)" : ""));
        return wynik;
    }

    /// <summary>Po cofnięciu / ponowieniu skali: „geom” mapy gry jak przed / po.</summary>
    void MapaSkaliPoCofnieciu(string nazwa, bool cofniete)
    {
        if (nazwa == null || MapaGry == null || !mapaZmianSkali.TryGetValue(nazwa, out var z)) return;
        foreach (var (id, (przed, po)) in z) MapaGry.UstawGeom(id, cofniete ? przed : po);
        try { MapaGry.Zapisz(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Nie można zapisać mapy gry: " + ex.Message); }
    }
}
