using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

public static class ScatterAttacksExt
{
	extension(AAttack attack)
	{
		public int? ScatterDirection
		{
			get => ModEntry.Instance.Helper.ModData.GetOptionalModData<int>(attack, "ScatterDirection");
			set => ModEntry.Instance.Helper.ModData.SetOptionalModData(attack, "ScatterDirection", value);
		}
	}
}

internal sealed class ScatterAttacks : IRegisterable
{
	private static readonly Dictionary<int, ISpriteEntry> Icons = [];
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		for (var direction = -1; direction <= 1; direction++)
		{
			var directionString = direction switch
			{
				< 0 => "Left",
				> 0 => "Right",
				_ => "Centered"
			};
			Icons[direction] = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile($"assets/Actions/Scatter{directionString}.png"));
		}
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.GetIcon)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_GetIcon_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.GetTooltips)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_GetTooltips_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix_AlmostFirst)), priority: Priority.First - 1)
		);
	}
	
	private static void AAttack_GetIcon_Postfix(AAttack __instance, ref Icon? __result)
	{
		if (__instance.ScatterDirection is not { } scatterDirection)
			return;
		
		var icon = Icons[Math.Sign(scatterDirection)];
		if (__result is null)
			__result = new(icon.Sprite, __instance.damage, Colors.redd);
		else
			__result = __result.Value with { path = icon.Sprite };
	}

	private static void AAttack_GetTooltips_Postfix(AAttack __instance, ref List<Tooltip> __result)
	{
		if (__instance.ScatterDirection is not { } scatterDirection)
			return;
		
		var directionString = scatterDirection switch
		{
			< 0 => "Left",
			> 0 => "Right",
			_ => "Centered"
		};
		
		for (var i = 0; i < __result.Count; i++)
		{
			if (__result[i] is not TTGlossary { key: "action.attack.name" })
				continue;
			
			var icon = Icons[Math.Sign(scatterDirection)];
			__result[i] = new GlossaryTooltip($"action.{ModEntry.Instance.Package.Manifest.UniqueName}::Scatter{directionString}")
			{
				Icon = icon.Sprite,
				TitleColor = Colors.action,
				Title = ModEntry.Instance.Localizations.Localize(["Action", "Scatter", "Name", directionString]),
				Description = ModEntry.Instance.Localizations.Localize(["Action", "Scatter", "Description", directionString], new { Damage = __instance.damage }),
			};
			break;
		}
	}
	
	private static bool AAttack_Begin_Prefix_AlmostFirst(AAttack __instance, State s, Combat c, bool __runOriginal)
	{
		if (!__runOriginal)
			return false;

		if (__instance.ScatterDirection is not { } scatterDirection)
			return true;
		
		var ship = __instance.targetPlayer ? c.otherShip : s.ship;
		if (!__instance.multiCannonVolley && ship.GetPartTypeCount(PType.cannon) > 1)
			return true;
		
		if (scatterDirection == 0)
		{
			var midAttack = Mutil.DeepCopy(__instance);
			midAttack.ScatterDirection = null;
			var leftAttack = Mutil.DeepCopy(midAttack);
			var rightAttack = Mutil.DeepCopy(midAttack);

			var splitDamage = __instance.damage / 3;
			var leftoverDamage = __instance.damage % 3;

			midAttack.damage = splitDamage + leftoverDamage;
			midAttack.FixedTimer = midAttack.timer * 0.5;
			
			leftAttack.damage = splitDamage;
			leftAttack.AttackOffset -= 1;
			leftAttack.FixedTimer = leftAttack.timer * 0.25;
			
			rightAttack.damage = splitDamage;
			rightAttack.AttackOffset += 1;
			rightAttack.FixedTimer = rightAttack.timer * 0.25;
		
			c.QueueImmediate([leftAttack, rightAttack, midAttack]);
		}
		else
		{
			var midAttack = Mutil.DeepCopy(__instance);
			midAttack.ScatterDirection = null;
			var sideAttack = Mutil.DeepCopy(midAttack);
			
			var splitDamage = __instance.damage / 2;
			var leftoverDamage = __instance.damage % 2;
			
			midAttack.damage = splitDamage + leftoverDamage;
			midAttack.FixedTimer = midAttack.timer * 0.75;
			
			sideAttack.damage = splitDamage;
			sideAttack.AttackOffset += Math.Sign(scatterDirection);
			sideAttack.FixedTimer = sideAttack.timer * 0.25;
		
			c.QueueImmediate([sideAttack, midAttack]);
		}

		__instance.timer = 0;
		return false;
	}
}