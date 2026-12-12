using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using Nanoray.PluginManager;
using Nanoray.Shrike;
using Nanoray.Shrike.Harmony;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Nickel;
using Shockah.Shared;
using ILMatches = Nanoray.Shrike.Harmony.ILMatches;

namespace Shockah.NewLight;

[JsonConverter(typeof(StringEnumConverter))]
internal enum SplitAttackRole
{
	Standalone, Parent, Child
}

internal static class SplitAttacksExt
{
	extension(AAttack attack)
	{
		public SplitAttackRole SplitRole
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<SplitAttackRole>(attack, "SplitRole");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "SplitRole", value);
		}
	}
}

internal sealed class SplitAttacks : HookManager<SplitAttacks.IHook>, IRegisterable
{
	public interface IHook
	{
		IEnumerable<AAttack>? SplitAttack(SplitAttackArgs args);
		
		public struct SplitAttackArgs
		{
			public required State State { get; init; }
			public required Combat Combat { get; init; }
			public required AAttack Attack { get; init; }
		}
	}
	
	internal static readonly SplitAttacks Instance = new();

	private SplitAttacks() : base(ModEntry.Instance.Package.Manifest.UniqueName)
	{
	}
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			transpiler: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler))
		);
	}
	
	[SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
	private static IEnumerable<CodeInstruction> AAttack_Begin_Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase originalMethod, ILGenerator il)
	{
		try
		{
			var afterAttackModificationsBranchTarget = il.DefineLabel();
			
			return new SequenceBlockMatcher<CodeInstruction>(instructions)
				.Find([
					ILMatches.Call(nameof(AAttack.ApplyAutododge)),
					ILMatches.Brfalse.GetBranchTarget(out var beforeAttackModificationsBranchTarget),
				])
				.PointerMatcher(beforeAttackModificationsBranchTarget)
				.ExtractLabels(out var beforeAttackModificationsLabels)
				.Insert(SequenceMatcherPastBoundsDirection.Before, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_0).WithLabels(beforeAttackModificationsLabels),
					new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler_ShouldApplyAttackModifications))),
					new CodeInstruction(OpCodes.Brfalse, afterAttackModificationsBranchTarget),
				])
				
				.Find([
					ILMatches.Ldloc<RaycastResult>(originalMethod),
					ILMatches.Ldfld(nameof(RaycastResult.hitDrone)),
					ILMatches.Brfalse,
				])
				.PointerMatcher(SequenceMatcherRelativeElement.First)
				.ExtractLabels(out var afterAttackModificationsLabels)
				.Insert(SequenceMatcherPastBoundsDirection.Before, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_0).WithLabels(afterAttackModificationsLabels).WithLabels(afterAttackModificationsBranchTarget),
					new CodeInstruction(OpCodes.Ldarg_2),
					new CodeInstruction(OpCodes.Ldarg_3),
					new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler_AfterAttackModifications))),
				])
				
				.Find([
					ILMatches.Stfld(nameof(StoryVars.playerShotWasFromPayback)),
				])
				.Find([
					ILMatches.Ldarg(0),
					ILMatches.Ldflda(nameof(AAttack.fromDroneX)),
					ILMatches.Call("get_HasValue"),
					ILMatches.Brtrue.GetBranchTarget(out var afterArtifactOnPlayerAttackCallsBranchTarget),
				])
				.Insert(SequenceMatcherPastBoundsDirection.After, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_0),
					new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler_ShouldApplyAttackModifications))),
					new CodeInstruction(OpCodes.Brfalse, afterArtifactOnPlayerAttackCallsBranchTarget.Value),
				])
				
				.AllElements();
		}
		catch (Exception ex)
		{
			ModEntry.Instance.Logger.LogError("Could not patch method {DeclaringType}::{Method} - {Mod} probably won't work.\nReason: {Exception}", originalMethod.DeclaringType, originalMethod, ModEntry.Instance.Package.Manifest.GetDisplayName(@long: false), ex);
			return instructions;
		}
	}

	private static bool AAttack_Begin_Transpiler_ShouldApplyAttackModifications(AAttack attack)
		=> attack.SplitRole != SplitAttackRole.Child;

	private static void AAttack_Begin_Transpiler_AfterAttackModifications(AAttack attack, State state, Combat combat)
	{
		if (attack.SplitRole == SplitAttackRole.Child)
			return;
		
		var splitAttackArgs = new IHook.SplitAttackArgs
		{
			State = state,
			Combat = combat,
			Attack = attack,
		};

		foreach (var hook in Instance)
		{
			if (hook.SplitAttack(splitAttackArgs) is not { } childAttacks)
				continue;
			
			attack.SplitRole = SplitAttackRole.Parent;
			combat.QueueImmediate(childAttacks.Select(a =>
			{
				a.SplitRole = SplitAttackRole.Child;
				return a;
			}));
			break;
		}
	}
}