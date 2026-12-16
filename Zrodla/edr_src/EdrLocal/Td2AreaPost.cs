// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace EdrLocal;

public sealed class Td2AreaPost
{
	public string Id { get; set; }

	public string Name { get; set; }

	public override string ToString()
	{
		return Name + " [" + Id + "]";
	}
}
