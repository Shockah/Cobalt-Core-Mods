using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Shockah.Shared;

[JsonConverter(typeof(StringEnumConverter))]
public enum CardTraitAmountRenderingStyle
{
	Number, Dots, WideDots, MixedDots
}

internal static class CardTraitAmountRenderingStyleExt
{
	internal static void DrawCardTraitAmount(this CardTraitAmountRenderingStyle cardTraitAmountRenderingStyle, Rect iconRect, int amount)
	{
		if (cardTraitAmountRenderingStyle != CardTraitAmountRenderingStyle.Number)
		{
			const int baseDotWidth = 1;
			const int wideDotWidth = 2;
			const int dotHeight = 1;

			var dotWidth = cardTraitAmountRenderingStyle == CardTraitAmountRenderingStyle.Dots ? baseDotWidth : wideDotWidth;
			var maxRows = (int)((iconRect.h - 2) / (dotHeight + 1));

			if (cardTraitAmountRenderingStyle == CardTraitAmountRenderingStyle.MixedDots && amount > maxRows)
				dotWidth = baseDotWidth;
			var maxColumns = (int)((iconRect.w - 2) / (dotWidth + 1));

			var maxFitting = 0;
			for (var i = 0; i < maxColumns; i++)
				maxFitting += Math.Max(maxRows - i, 0);

			if (amount <= maxFitting)
			{
				var row = 0;
				var column = 0;
				var maxThisColumn = maxRows;

				for (var i = 0; i < amount; i++)
				{
					var dotRect = new Rect(iconRect.x2 - (column + 1) * (dotWidth + 1) - 1, iconRect.y2 - (row + 1) * (dotHeight + 1) - 1, dotWidth + 2, dotHeight + 2);
					Draw.Rect(dotRect.x, dotRect.y, dotRect.w, dotRect.h, Colors.black);
					Draw.Rect(dotRect.x + 1, dotRect.y + 1, dotRect.w - 2, dotRect.h - 2, Colors.white);

					row++;
					if (row == maxThisColumn)
					{
						row = 0;
						column++;
						maxThisColumn--;
					}
				}

				return;
			}
		}
		
		var text = amount > 9 ? "+" : amount.ToString();
		var textRect = Draw.Text(text, 0, 0, outline: Colors.black, dontDraw: true, dontSubstituteLocFont: true);
		Draw.Text(text, iconRect.x2 - textRect.w, iconRect.y2 - textRect.h - 1, color: Colors.white, outline: Colors.black, dontSubstituteLocFont: true);
	}
}