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

public enum AttackOnHitEffectTarget
{
	Attacker, Target, Player, Enemy
}

public enum AttackOnHitEffectMidrowCondition
{
	OnlyShip, OnlyMidrow, Either
}

public enum AttackOnHitTarget
{
	Player, Enemy, Midrow
}

public static class AttackOnHitEffectsExt
{
	extension(AttackOnHitEffectTarget target)
	{
		public bool GetTargetPlayer(AAttack attack)
			=> target switch
			{
				AttackOnHitEffectTarget.Attacker => !attack.targetPlayer,
				AttackOnHitEffectTarget.Target => attack.targetPlayer,
				AttackOnHitEffectTarget.Player => true,
				AttackOnHitEffectTarget.Enemy => false,
				_ => throw new ArgumentOutOfRangeException(nameof(target), target, null)
			};
	}
	
	extension(AAttack attack)
	{
		public AttackOnHitEffectTarget OnHitTarget
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<AttackOnHitEffectTarget>(attack, "OnHitTarget");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "OnHitTarget", value);
		}
		
		public AttackOnHitEffectMidrowCondition OnHitMidrowCondition
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<AttackOnHitEffectMidrowCondition>(attack, "OnHitMidrowCondition");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "OnHitMidrowCondition", value);
		}
		
		public Status? OnHitStatus
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<Status>(attack, "OnHitStatus");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "OnHitStatus", value);
		}
		
		public int OnHitStatusAmount
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(attack, "OnHitStatusAmount");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "OnHitStatusAmount", value);
		}
		
		public AStatusMode OnHitStatusMode
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<AStatusMode>(attack, "OnHitStatusMode");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "OnHitStatusMode", value);
		}
		
		public AttackOnHitCustomAction? OnHitCustomAction
		{
			get => ModEntry.Instance.Helper.ModData.GetOptionalModData<AttackOnHitCustomAction>(attack, "OnHitCustomAction");
			set => ModEntry.Instance.Helper.ModData.SetOptionalModData(attack, "OnHitCustomAction", value);
		}
	}
}

public class AttackOnHitCustomAction : CardAction
{
	public AttackOnHitTarget OnHitTarget;
	public StuffBase? OnHitObjectCopy;
	public int OnHitWorldX;
}

internal sealed class AttackOnHitEffects : IRegisterable
{
	private static AAttack? AttackContext;

	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix)),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer)),
			transpiler: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.NormalDamage)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Prefix)), priority: Priority.Low)
		);
	}

	private static void AAttack_Begin_Prefix(AAttack __instance)
		=> AttackContext = __instance;

	private static void AAttack_Begin_Finalizer()
		=> AttackContext = null;
	
	private static void TriggerOnHitIfNeeded(Combat combat, int worldX, bool hitMidrow)
	{
		if (AttackContext is null)
			return;

		switch (AttackContext.OnHitMidrowCondition)
		{
			case AttackOnHitEffectMidrowCondition.OnlyShip:
				if (hitMidrow)
					return;
				break;
			case AttackOnHitEffectMidrowCondition.OnlyMidrow:
				if (!hitMidrow)
					return;
				break;
		}

		var onHitTargetPlayer = AttackContext.OnHitTarget.GetTargetPlayer(AttackContext);

		if (AttackContext.OnHitStatus is { } onHitStatus)
		{
			var amount = AttackContext.OnHitStatusAmount;
			var mode = AttackContext.OnHitStatusMode;

			if (amount != 0 || mode == AStatusMode.Set)
				combat.QueueImmediate(new AStatus { targetPlayer = onHitTargetPlayer, status = onHitStatus, statusAmount = amount, mode = mode });
		}

		if (AttackContext.OnHitCustomAction is { } onHitCustomAction)
		{
			AttackContext.OnHitCustomAction = null;
			onHitCustomAction.OnHitTarget = hitMidrow ? AttackOnHitTarget.Midrow : (AttackContext.targetPlayer ? AttackOnHitTarget.Player : AttackOnHitTarget.Enemy);
			onHitCustomAction.OnHitWorldX = worldX;
			onHitCustomAction.OnHitObjectCopy = combat.stuff.TryGetValue(worldX, out var realObject) ? Mutil.DeepCopy(realObject) : null;
			combat.QueueImmediate(onHitCustomAction);
		}
	}

	[SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
	private static IEnumerable<CodeInstruction> AAttack_Begin_Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase originalMethod)
	{
		try
		{
			return new SequenceBlockMatcher<CodeInstruction>(instructions)
				.Find([
					ILMatches.Ldloc<RaycastResult>(originalMethod).CreateLdlocInstruction(out var ldlocRaycastResult),
					ILMatches.Ldfld(nameof(RaycastResult.hitDrone)),
					ILMatches.Brfalse.GetBranchTarget(out var branchTarget),
				])
				.PointerMatcher(branchTarget)
				.ExtractLabels(out var labels)
				.Insert(SequenceMatcherPastBoundsDirection.Before, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_3).WithLabels(labels),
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

	private static void AAttack_Begin_Transpiler_AfterDroneHitCheck(Combat combat, RaycastResult raycastResult)
	{
		if (raycastResult.fromDrone || raycastResult.hitShip || !raycastResult.hitDrone)
			return;
		if (AttackContext is null)
			return;
		TriggerOnHitIfNeeded(combat, raycastResult.worldX, hitMidrow: true);
	}

	private static void Ship_NormalDamage_Prefix(Combat c, int? maybeWorldGridX)
	{
		if (maybeWorldGridX is not { } worldX)
			return;
		TriggerOnHitIfNeeded(c, worldX, hitMidrow: false);
	}
}