// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

/// <summary>
/// Punkty połączeń na brzegu kostki: środki boków (E, N, W, S) i narożniki (NE, NW, SW, SE).
/// Ekran: N w górę (y maleje), E w prawo. Sąsiednie kostki łączą się, gdy ich punkty leżą naprzeciw siebie.
/// </summary>
public enum Kier { E, NE, N, NW, W, SW, S, SE }

public static class Kierunki
{
    public static readonly Kier[] Wszystkie = Enum.GetValues<Kier>();

    public static int Dx(this Kier k) => k switch { Kier.E or Kier.NE or Kier.SE => 1, Kier.W or Kier.NW or Kier.SW => -1, _ => 0 };
    public static int Dy(this Kier k) => k switch { Kier.N or Kier.NE or Kier.NW => -1, Kier.S or Kier.SE or Kier.SW => 1, _ => 0 };
    public static Kier Przeciwny(this Kier k) => (Kier)(((int)k + 4) % 8);
    /// <summary>Obrót o 90° przeciwnie do ruchu wskazówek zegara (na ekranie).</summary>
    public static Kier Obrot(this Kier k) => (Kier)(((int)k + 2) % 8);
    /// <summary>Odbicie lustrzane względem osi pionowej (lewo ↔ prawo).</summary>
    public static Kier Odbicie(this Kier k) => (Kier)((12 - (int)k) % 8);

    public static string Opis(this Kier k) => k switch
    {
        Kier.E => "prawo (E)", Kier.W => "lewo (W)", Kier.N => "góra (N)", Kier.S => "dół (S)",
        Kier.NE => "prawy górny róg (NE)", Kier.NW => "lewy górny róg (NW)", Kier.SE => "prawy dolny róg (SE)", Kier.SW => "lewy dolny róg (SW)",
        _ => k.ToString()
    };
}
