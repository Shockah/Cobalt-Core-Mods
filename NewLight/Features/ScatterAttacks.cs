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
		
		SplitAttacks.Instance.Register(new SplitAttacksHook(), 0);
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

	private sealed class SplitAttacksHook : SplitAttacks.IHook
	{
		public IEnumerable<AAttack>? SplitAttack(SplitAttacks.IHook.SplitAttackArgs args)
		{
			if (args.Attack.ScatterDirection is not { } scatterDirection)
				return null;
			
			var totalDamage = args.Attack.damage;
			
			if (scatterDirection == 0)
			{
				args.Attack.ScatterDirection = null;
				var midAttack = args.Attack;
				var leftAttack = Mutil.DeepCopy(midAttack);
				var rightAttack = Mutil.DeepCopy(midAttack);

				midAttack.damage = Mutil.GetCenteredSplitDamage(totalDamage, 1, 0);
				midAttack.FixedTimer = midAttack.timer * 0.5;
			
				leftAttack.damage = Mutil.GetCenteredSplitDamage(totalDamage, 1, -1);
				leftAttack.AttackOffset -= 1;
				leftAttack.FixedTimer = leftAttack.timer * 0.25;
			
				rightAttack.damage = Mutil.GetCenteredSplitDamage(totalDamage, 1, 1);
				rightAttack.AttackOffset += 1;
				rightAttack.FixedTimer = rightAttack.timer * 0.25;

				return [leftAttack, rightAttack];
			}
			else
			{
				args.Attack.ScatterDirection = null;
				var midAttack = args.Attack;
				var sideAttack = Mutil.DeepCopy(midAttack);
			
				midAttack.damage = Mutil.GetDirectionalSplitDamage(totalDamage, 1, 0);
				midAttack.FixedTimer = midAttack.timer * 0.75;
			
				sideAttack.damage = Mutil.GetDirectionalSplitDamage(totalDamage, 1, Math.Sign(scatterDirection));
				sideAttack.AttackOffset += Math.Sign(scatterDirection);
				sideAttack.FixedTimer = sideAttack.timer * 0.25;

				return [sideAttack];
			}
		}
	}
}