// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace EdrLocal;

public class ConfigurationEmployee
{
	public string Id { get; set; }

	public string UnitId { get; set; }

	public string FirstName { get; set; }

	public string LastName { get; set; }

	public string Identifier { get; set; }

	public override string ToString()
	{
		return LastName + " " + FirstName + " (" + Identifier + ")";
	}
}
