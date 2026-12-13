using System;
using System.Collections.Generic;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

internal abstract class WeaponCard : Card, IRegisterable
{
	private static readonly Dictionary<WeaponElement, ISpriteEntry> ElementCardFrames = [];
	
	protected abstract WeaponElement WeaponElement { get; }

	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		foreach (var element in Enum.GetValues<WeaponElement>())
			ElementCardFrames[element] = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile($"assets/CardFrames/LegendaryWeapons/{Enum.GetName(element)}.png"));
	}

	internal virtual Spr OverrideCardFrame(DeckConfiguration.CardFrameOverrideArgs args)
		=> ElementCardFrames[WeaponElement].Sprite;

	public interface IZeroDamageAttacks;
	public interface ICannotCrit;
	public interface IEnergyFree;
	public interface IEnergyHalfFree;
	public interface IEnergyExpensive;
	public interface IRepeatable;
	public interface IPierces;
	public interface ISingleHit;
	public interface IGrenadeLauncher;

	public interface IUsesAmmo
	{
		public interface IOnlyOne : IUsesAmmo;
		public interface IOverHalf : IUsesAmmo;
	}
}