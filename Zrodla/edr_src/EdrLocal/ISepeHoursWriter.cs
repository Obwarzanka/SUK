// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System;
using System.Threading.Tasks;

namespace EdrLocal;

public interface ISepeHoursWriter : IDisposable
{
	bool SubmissionAttempted { get; }

	Task Send(SepeWriteRequest request);
}
