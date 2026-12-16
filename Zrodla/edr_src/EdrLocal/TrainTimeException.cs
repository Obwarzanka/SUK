// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System;

namespace EdrLocal;

public sealed class TrainTimeException : InvalidOperationException
{
	public TrainTimeException(string message)
		: base(message)
	{
	}
}
