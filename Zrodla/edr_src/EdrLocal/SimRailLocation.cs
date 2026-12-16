// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace EdrLocal;

public class SimRailLocation
{
	public string SceneName { get; set; }

	public string SceneId { get; set; }

	public string Id { get; set; }

	public string Name { get; set; }

	public override string ToString()
	{
		return (string.IsNullOrEmpty(SceneName) ? Name : (SceneName + " / " + Name)) + " [" + Id + "]";
	}
}
