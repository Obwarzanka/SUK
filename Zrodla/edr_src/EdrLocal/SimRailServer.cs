// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace EdrLocal;

public class SimRailServer
{
	public string ServerCode { get; set; }

	public string ServerName { get; set; }

	public bool IsActive { get; set; }

	public override string ToString()
	{
		return ServerName ?? ServerCode;
	}
}
