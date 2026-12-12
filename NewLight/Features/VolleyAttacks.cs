using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

public static class VolleyAttacksExt
{
	extension(AAttack attack)
	{
		public int VolleyDirection
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(attack, "VolleyDirection");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "VolleyDirection", value);
		}
	}
}

internal sealed class VolleyAttacks : IRegisterable
{
	private static readonly Dictionary<(int direction, bool isShort), ISpriteEntry> Icons = [];
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		for (var direction = -1; direction <= 1; direction += 2)
		{
			var directionString = direction < 0 ? "Left" : "Right";
			Icons[(direction, true)] = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile($"assets/Actions/Volley{directionString}Short.png"));
			Icons[(direction, false)] = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile($"assets/Actions/Volley{directionString}Long.png"));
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
		var volleyDirection = __instance.VolleyDirection;
		if (volleyDirection == 0)
			return;
		
		var icon = Icons[(Math.Sign(volleyDirection), Math.Abs(volleyDirection) == 1)];
		if (__result is null)
			__result = new(icon.Sprite, __instance.damage, Colors.redd);
		else
			__result = __result.Value with { path = icon.Sprite };
	}

	private static void AAttack_GetTooltips_Postfix(AAttack __instance, ref List<Tooltip> __result)
	{
		var volleyDirection = __instance.VolleyDirection;
		if (volleyDirection == 0)
			return;
		
		var isShort = Math.Abs(volleyDirection) == 1;
		var shortOrLongString = isShort ? "Short" : "Long";
		var directionString = volleyDirection < 0 ? "Left" : "Right";
		
		for (var i = 0; i < __result.Count; i++)
		{
			if (__result[i] is not TTGlossary { key: "action.attack.name" })
				continue;
			
			var icon = Icons[(Math.Sign(volleyDirection), isShort)];
			__result[i] = new GlossaryTooltip($"action.{ModEntry.Instance.Package.Manifest.UniqueName}::Volley{directionString}{shortOrLongString}")
			{
				Icon = icon.Sprite,
				TitleColor = Colors.action,
				Title = ModEntry.Instance.Localizations.Localize(["Action", "Volley", "Name", directionString, shortOrLongString]),
				Description = ModEntry.Instance.Localizations.Localize(["Action", "Volley", "Description", directionString], new { Damage = __instance.damage, Range = Math.Abs(volleyDirection) }),
			};
			break;
		}
	}

	private sealed class SplitAttacksHook : SplitAttacks.IHook
	{
		public IEnumerable<AAttack>? SplitAttack(SplitAttacks.IHook.SplitAttackArgs args)
		{
			var volleyDirection = args.Attack.VolleyDirection;
			if (volleyDirection == 0)
				return null;
			
			var attackCount = Math.Min(Math.Abs(volleyDirection) + 1, args.Attack.damage);
			var splitDamage = args.Attack.damage / attackCount;
			var leftoverDamage = args.Attack.damage % attackCount;
			
			SetupAttack(args.Attack, 0);
			return Enumerable.Range(1, attackCount - 1)
				.Select(i => SetupAttack(Mutil.DeepCopy(args.Attack), i));

			AAttack SetupAttack(AAttack attack, int i)
			{
				attack.damage = splitDamage + ((attackCount - i - 1) < leftoverDamage ? 1 : 0);
				attack.AttackOffset += i * Math.Sign(volleyDirection);
				attack.VolleyDirection = 0;
				attack.FixedTimer = attack.timer / attackCount;
				attack.CannotCrit = true;
				return attack;
			}
		}
	}
}