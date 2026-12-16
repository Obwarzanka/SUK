// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System;
using System.Collections.Generic;

namespace EdrLocal;

public class ReportRow
{
	public List<ReportCell> Cells = new List<ReportCell>();

	public bool Previous;

	public bool Bold;

	public bool Strike;

	public bool Day;

	public DateTime Date;
}
