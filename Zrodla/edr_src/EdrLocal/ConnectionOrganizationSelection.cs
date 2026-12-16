// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace EdrLocal;

public sealed class ConnectionOrganizationSelection
{
	public readonly string DepartmentId;

	public readonly string SectionId;

	public readonly bool Existing;

	public ConnectionOrganizationSelection(string department, string section, bool existing)
	{
		DepartmentId = department;
		SectionId = section;
		Existing = existing;
	}
}
