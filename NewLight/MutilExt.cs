using System;

namespace Shockah.NewLight;

public static class MutilExt
{
	extension(Mutil)
	{
		public static int GetCenteredSplitDamage(int totalDamage, int range, int offset)
		{
			if (totalDamage <= 0)
				return 0;
			if (Math.Abs(offset) > range)
				return 0;

			var width = range * 2 + 1;
			var baseDamage = totalDamage / width;
			var leftoverDamage = totalDamage % width;

			if (leftoverDamage == 0)
				return baseDamage;
			if (offset == 0)
				return baseDamage + 2 - leftoverDamage % 2;
			if (Math.Abs(offset) <= (leftoverDamage - 1) / 2)
				return baseDamage + 1;
			return baseDamage;
		}
		
		public static int GetDirectionalSplitDamage(int totalDamage, int range, int offset)
		{
			if (totalDamage <= 0)
				return 0;
			if (Math.Abs(offset) > range)
				return 0;

			var width = range + 1;
			var baseDamage = totalDamage / width;
			var leftoverDamage = totalDamage % width;

			if (Math.Abs(offset) < leftoverDamage)
				return baseDamage + 1;
			return baseDamage;
		}
	}
}