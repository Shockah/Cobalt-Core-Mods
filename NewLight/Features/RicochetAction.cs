using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using Nanoray.PluginManager;
using Nanoray.Shrike;
using Nanoray.Shrike.Harmony;
using Nickel;

namespace Shockah.NewLight;

public static class RicochetActionExt
{
	extension(AAttack attack)
	{
		public int RicochetDirection
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(attack, "RicochetDirection");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "RicochetDirection", value);
		}
	}
}

internal sealed class RicochetAction : IRegisterable
{
	private static AAttack? AttackContext;

	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix_VeryHigh)), priority: Priority.VeryHigh),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer)),
			transpiler: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.NormalDamage)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Prefix_HigherThanNormal)), priority: Priority.HigherThanNormal)
		);
	}

	private static void AAttack_Begin_Prefix_VeryHigh(AAttack __instance, Combat c)
	{
		AttackContext = __instance;

		if (__instance.RicochetDirection == 0)
			return;

		if (__instance.fromDroneX is { } fromDroneX && !c.stuff.ContainsKey(fromDroneX))
			c.stuff[fromDroneX] = new FakeObject();
	}

	private static void AAttack_Begin_Finalizer(AAttack __instance, Combat c)
	{
		AttackContext = null;
		
		if (__instance.fromDroneX is { } fromDroneX && c.stuff.GetValueOrDefault(fromDroneX) is FakeObject)
			c.stuff.Remove(fromDroneX);
	}
	
	private static void TriggerRicochetIfNeeded(State state, Combat combat, int worldX, bool targetPlayer, bool hitMidrow)
	{
		var ricochetDirection = AttackContext?.RicochetDirection ?? 0;
		if (ricochetDirection == 0)
			return;

		var copySourceShip = targetPlayer ? state.ship : combat.otherShip;
		var copy = Mutil.DeepCopy(AttackContext!);
		copy.targetPlayer = !copySourceShip.isPlayerShip;

		if (hitMidrow)
		{
			copy.fromX = null;
			copy.fromDroneX = worldX + ricochetDirection;
		}
		else
		{
			copy.fromX = worldX + ricochetDirection - copySourceShip.x;
			copy.fromDroneX = null;
		}
		
		combat.QueueImmediate(copy);
	}

	[SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
	private static IEnumerable<CodeInstruction> AAttack_Begin_Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase originalMethod)
	{
		try
		{
			return new SequenceBlockMatcher<CodeInstruction>(instructions)
				.Find([
					ILMatches.Ldloc<RaycastResult>(originalMethod).CreateLdlocInstruction(out var ldlocRaycastResult),
					ILMatches.Ldfld("hitDrone"),
					ILMatches.Brfalse.GetBranchTarget(out var branchTarget),
				])
				.PointerMatcher(branchTarget)
				.ExtractLabels(out var labels)
				.Insert(SequenceMatcherPastBoundsDirection.Before, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_2).WithLabels(labels),
					new CodeInstruction(OpCodes.Ldarg_3),
					ldlocRaycastResult,
					new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler_AfterDroneHitCheck))),
				])
				.AllElements();
		}
		catch (Exception ex)
		{
			ModEntry.Instance.Logger.LogError("Could not patch method {DeclaringType}::{Method} - {Mod} probably won't work.\nReason: {Exception}", originalMethod.DeclaringType, originalMethod, ModEntry.Instance.Package.Manifest.GetDisplayName(@long: false), ex);
			return instructions;
		}
	}

	private static void AAttack_Begin_Transpiler_AfterDroneHitCheck(State state, Combat combat, RaycastResult raycastResult)
	{
		if (raycastResult.fromDrone || raycastResult.hitShip || !raycastResult.hitDrone)
			return;
		if (AttackContext is not { } attack)
			return;
		TriggerRicochetIfNeeded(state, combat, raycastResult.worldX, attack.targetPlayer, hitMidrow: true);
	}

	private static void Ship_NormalDamage_Prefix_HigherThanNormal(Ship __instance, State s, Combat c, int? maybeWorldGridX)
	{
		if (maybeWorldGridX is not { } worldGridX)
			return;
		TriggerRicochetIfNeeded(s, c, worldGridX, targetPlayer: __instance.isPlayerShip, hitMidrow: false);
	}

	private sealed class FakeObject : StuffBase;
}