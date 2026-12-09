using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Shockah.NewLight;

[JsonConverter(typeof(StringEnumConverter))]
internal enum WeaponElement
{
	Kinetic,
	Arc,
	Solar,
	Void,
	Stasis,
	Strand,
}

[Flags]
internal enum WeaponElementFlags
{
	Kinetic = 1 << 0,
	Arc = 1 << 1,
	Solar = 1 << 2,
	Void = 1 << 3,
	Stasis = 1 << 4,
	Strand = 1 << 5,
	
	NonKinetic = Arc | Solar | Void | Stasis | Strand,
	All = Kinetic | NonKinetic,
}

internal static class WeaponElementExt
{
	extension(WeaponElement element)
	{
		public WeaponElementFlags ToFlags()
			=> element switch
			{
				WeaponElement.Kinetic => WeaponElementFlags.Kinetic,
				WeaponElement.Arc => WeaponElementFlags.Arc,
				WeaponElement.Solar => WeaponElementFlags.Solar,
				WeaponElement.Void => WeaponElementFlags.Void,
				WeaponElement.Stasis => WeaponElementFlags.Stasis,
				WeaponElement.Strand => WeaponElementFlags.Strand,
				_ => throw new ArgumentOutOfRangeException(nameof(element), element, null)
			};
	}
	
	extension(WeaponElementFlags elements)
	{
		public List<WeaponElement> ToPossibleElementList()
		{
			var results = new List<WeaponElement>();
			foreach (var element in Enum.GetValues<WeaponElement>())
				if ((elements & element.ToFlags()) != 0)
					results.Add(element);
			return results;
		}
	}
}