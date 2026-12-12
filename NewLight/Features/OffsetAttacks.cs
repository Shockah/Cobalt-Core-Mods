using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

public static class OffsetAttacksExt
{
	extension(AAttack attack)
	{
		public int AttackOffset
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(attack, "AttackOffset");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "AttackOffset", value);
		}
		
		public bool IsAttackOffsetRandom
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<bool>(attack, "IsAttackOffsetRandom");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "IsAttackOffsetRandom", value);
		}
	}
}

internal sealed class OffsetAttacks : IRegisterable
{
	private static ISpriteEntry RecoilIcon = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		RecoilIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/Actions/Recoil.png"));
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.GetFromX)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_GetFromX_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix_VeryHigh)), priority: Priority.VeryHigh),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.GetTooltips)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_GetTooltips_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(Card.RenderAction)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_RenderAction_Prefix))
		);
	}

	private static void AAttack_GetFromX_Postfix(AAttack __instance, ref int? __result)
		=> __result += __instance.AttackOffset;
	
	private static void AAttack_Begin_Prefix_VeryHigh(AAttack __instance, State s, Combat c, out (int? Old, int? New) __state)
	{
		__state = (__instance.fromDroneX, null);
		var attackOffset = __instance.AttackOffset;
		if (attackOffset == 0)
			return;
		
		var ship = __instance.targetPlayer ? c.otherShip : s.ship;
		if (!__instance.multiCannonVolley && ship.GetPartTypeCount(PType.cannon) > 1 && __instance.fromX is null)
			return;

		if (__instance.IsAttackOffsetRandom)
		{
			attackOffset = Math.Abs(attackOffset);
			attackOffset = s.rngActions.NextInt() % (attackOffset * 2 + 1) - attackOffset;
			__instance.AttackOffset = attackOffset;
			__instance.IsAttackOffsetRandom = false;
		}
		
		if (__instance.fromDroneX is not { } fromDroneX)
			return;

		var newFromDroneX = fromDroneX + attackOffset;
		__state = (__instance.fromDroneX, newFromDroneX);
		__instance.fromDroneX = newFromDroneX;
		if (!c.stuff.ContainsKey(newFromDroneX))
			c.stuff[newFromDroneX] = new FakeObject();
	}

	private static void AAttack_Begin_Finalizer(AAttack __instance, Combat c, in (int? Old, int? New) __state)
	{
		if (__state.New is null)
			return;
		if (!c.stuff.TryGetValue(__state.New.Value, out var @object))
			return;
		if (@object is not FakeObject)
			return;

		c.stuff.Remove(__state.New.Value);
		__instance.fromDroneX = __state.Old;
	}
	
	private static void AAttack_GetTooltips_Postfix(AAttack __instance, ref List<Tooltip> __result)
	{
		// TODO: maybe implement this for others? idk
		if (!__instance.IsAttackOffsetRandom)
			return;
		
		var attackOffset = __instance.AttackOffset;
		if (attackOffset == 0)
			return;
		attackOffset = Math.Abs(attackOffset);

		__result.Add(new GlossaryTooltip($"action.{ModEntry.Instance.Package.Manifest.UniqueName}::Recoil")
		{
			Icon = RecoilIcon.Sprite,
			TitleColor = Colors.action,
			Title = ModEntry.Instance.Localizations.Localize(["Action", "Recoil", "Name"]),
			Description = ModEntry.Instance.Localizations.Localize(["Action", "Recoil", "Description"], new { Range = attackOffset }),
		});
	}

	private static bool Card_RenderAction_Prefix(G g, State state, CardAction action, bool dontDraw, int shardAvailable, int stunChargeAvailable, int bubbleJuiceAvailable, ref int __result)
	{
		if (action is not AAttack attack)
			return true;

		// TODO: maybe implement this for others? idk
		if (!attack.IsAttackOffsetRandom)
			return true;

		var attackOffset = attack.AttackOffset;
		if (attackOffset == 0)
			return true;
		var absAttackOffset = Math.Abs(attackOffset);

		var position = g.Push(rect: new()).rect.xy;
		var initialX = (int)position.x;

		if (!dontDraw)
			Draw.Sprite(RecoilIcon.Sprite, position.x, position.y, color: action.disabled ? Colors.disabledIconTint : Colors.white);
		position.x += 9;

		var attackOffsetString = DB.IntStringCache(absAttackOffset);
		if (!dontDraw)
			BigNumbers.Render(absAttackOffset, position.x, position.y, action.disabled ? Colors.disabledText : Colors.redd);
		position.x += attackOffsetString.Length * 6;

		position.x += 2;

		attack.AttackOffset = 0;
		g.Push(rect: new(position.x - initialX, 0));
		position.x += Card.RenderAction(g, state, attack, dontDraw, shardAvailable, stunChargeAvailable, bubbleJuiceAvailable);
		g.Pop();
		attack.AttackOffset = attackOffset;

		__result = (int)position.x - initialX;
		g.Pop();

		return false;
	}
	
	private sealed class FakeObject : StuffBase;
}