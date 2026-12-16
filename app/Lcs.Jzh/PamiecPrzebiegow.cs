// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text.Json;

namespace Lcs.Jzh;

/// <summary>Przebieg wysłany do gry, zapisany na dysku – po ponownym uruchomieniu pulpitu gra dalej go trzyma.</summary>
public sealed class ZapisPrzebiegu
{
    public string Pocz { get; set; }
    public string Koniec { get; set; }
    public bool Manewrowy { get; set; }
    /// <summary>Zwrotnice drogi i ochrony bocznej: nazwa → „+” (true) / „−”; ochrona – też nazwa zwrotnicy chronionej.</summary>
    public Dictionary<string, bool> Zwr { get; set; } = new();
    public List<ZapisOchrony> Ochr { get; set; } = new();
    public bool[] Zwolniony { get; set; }
    public bool[] Przejechany { get; set; }
    public bool Samoczynny { get; set; }
    public bool Otwarty { get; set; }
    public bool Wykorzystany { get; set; }
    public double Zcz { get; set; } = -1;
    /// <summary>Sygnalizatory przebiegu (w kolejności) z sygnałem zezwalającym.</summary>
    public bool[] Sygnaly { get; set; }
    /// <summary>Odcinki przebiegu w grze: początek, koniec, rodzaj.</summary>
    public List<string[]> Gra { get; set; } = new();
}

public sealed class ZapisOchrony
{
    public string Z { get; set; }
    public bool Plus { get; set; }
    public string Dla { get; set; }
}

/// <summary>Plik z przebiegami wysłanymi do gry (obok programu).</summary>
public sealed class PamiecPrzebiegow
{
    /// <summary>Starszy zapis (pulpit nie pracował tak długo) jest pomijany.</summary>
    const double WaznoscMinut = 30;

    public string Stacja { get; set; }
    public DateTime Kiedy { get; set; }
    public List<ZapisPrzebiegu> Przebiegi { get; set; } = new();

    public static List<ZapisPrzebiegu> Wczytaj(string plik, string stacja, DateTime teraz)
    {
        try
        {
            if (plik == null || !File.Exists(plik)) return new();
            var p = JsonSerializer.Deserialize<PamiecPrzebiegow>(File.ReadAllText(plik));
            var wiek = (teraz - p.Kiedy).TotalMinutes;
            return p.Stacja == stacja && wiek is > -1 and < WaznoscMinut ? p.Przebiegi : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public static void Zapisz(string plik, string stacja, DateTime teraz, List<ZapisPrzebiegu> przebiegi)
    {
        try { File.WriteAllText(plik, JsonSerializer.Serialize(new PamiecPrzebiegow { Stacja = stacja, Kiedy = teraz, Przebiegi = przebiegi })); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
