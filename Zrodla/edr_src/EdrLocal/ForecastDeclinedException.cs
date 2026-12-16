// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System;

namespace EdrLocal;

public sealed class ForecastDeclinedException : OperationCanceledException
{
	public ForecastDeclinedException()
		: base("Nie zapisano prognozy. Wybierz godzinę niepóźniejszą od bieżącej, aby zapisać sam STÓJ.")
	{
	}
}
