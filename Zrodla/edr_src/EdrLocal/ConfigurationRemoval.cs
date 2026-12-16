// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.Generic;

namespace EdrLocal;

public sealed class ConfigurationRemoval
{
	public string Caption { get; set; }

	public List<string> UnitIds { get; set; }

	public List<string> StationKeys { get; set; }

	public int SectionCount { get; set; }

	public int StationCount { get; set; }
}
