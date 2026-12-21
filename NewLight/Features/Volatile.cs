using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using FMOD;
using FSPRO;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using Nanoray.PluginManager;
using Nanoray.Shrike;
using Nanoray.Shrike.Harmony;
using Nickel;

namespace Shockah.NewLight;

internal sealed class Volatile : IRegisterable
{
	public const int TRIGGER_THRESHOLD = 3;
	
	public static CustomPartTraits.ITraitEntry Trait { get; private set; } = null!;
	private static ISpriteEntry Icon = null!;

	private static AAttack? AttackContext;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		Icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/PartTraits/Volatile.png"));
		
		Trait = CustomPartTraits.RegisterTrait(package.Manifest, "Volatile", new()
		{
			Icon = _ => Icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["PartTrait", "Volatile", "Name"]).Localize,
			Tooltips = _ => GetTooltips(),
		});
		
		CustomPartTraits.Instance.Register(new CustomPartTraitsHook(), 0);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.OnBeginTurn)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_OnBeginTurn_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix)),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer)),
			transpiler: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Transpiler))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.NormalDamage)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Prefix)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Postfix))
		);
	}

	public static IEnumerable<Tooltip> GetTooltips()
		=> [
			new GlossaryTooltip($"parttrait.{ModEntry.Instance.Package.Manifest.UniqueName}::Volatile")
			{
				Icon = Icon.Sprite,
				TitleColor = Colors.parttrait,
				Title = ModEntry.Instance.Localizations.Localize(["PartTrait", "Volatile", "Name"]),
				Description = ModEntry.Instance.Localizations.Localize(["PartTrait", "Volatile", "Description"]),
			}
		];

	private static void Ship_OnBeginTurn_Postfix(Ship __instance, Combat c)
	{
		foreach (var part in __instance.parts)
			part.Jolted = false;
	}
	
	private static void AAttack_Begin_Prefix(AAttack __instance)
		=> AttackContext = __instance;

	private static void AAttack_Begin_Finalizer()
		=> AttackContext = null;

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

	private static void AAttack_Begin_Transpiler_AfterDroneHitCheck(Combat combat, RaycastResult raycastResult)
	{
		if (raycastResult.fromDrone || raycastResult.hitShip || !raycastResult.hitDrone)
			return;
		if (AttackContext?.Volatile != true)
			return;
		if (AttackContext.damage < TRIGGER_THRESHOLD)
			return;
		
		combat.QueueImmediate(new TargetedMidrowHurtAction { FromPlayer = !AttackContext.targetPlayer, WorldX = raycastResult.worldX - 1 });
		combat.QueueImmediate(new TargetedMidrowHurtAction { FromPlayer = !AttackContext.targetPlayer, WorldX = raycastResult.worldX + 1 });
	}

	private static void Ship_NormalDamage_Prefix(Ship __instance, out (int Hull, int Shield, int TempShield) __state)
		=> __state = (__instance.hull, __instance.Get(Status.shield), __instance.Get(Status.tempShield));

	private static void Ship_NormalDamage_Postfix(Ship __instance, State s, Combat c, int? maybeWorldGridX, in (int Hull, int Shield, int TempShield) __state, DamageDone __result)
	{
		if (AttackContext is null)
			return;
		if (maybeWorldGridX is not { } worldGridX)
			return;
		if (__instance.GetPartAtWorldX(worldGridX) is not { } part)
			return;

		if (part.Volatile)
		{
			var totalDamage = Math.Min(__instance.hull - __state.Hull, 0) + Math.Min(__instance.Get(Status.shield) - __state.Shield, 0) + Math.Min(__instance.Get(Status.tempShield) - __state.TempShield, 0);
			if (totalDamage >= TRIGGER_THRESHOLD)
			{
				part.Volatile = false;
				c.QueueImmediate(new VolatileAction { TargetPlayer = __instance.isPlayerShip, LocalX = worldGridX - __instance.x });
			}
		}
		else if (AttackContext.Volatile)
		{
			part.Volatile = true;
		}
	}

	private sealed class VolatileAction : CardAction
	{
		public bool TargetPlayer;
		public int LocalX;
		public int Damage = 1;

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			var target = TargetPlayer ? s.ship : c.otherShip;

			var compoundDamageDone = new DamageDone();
			CompoundDamageDone(DealDamage(LocalX));
			CompoundDamageDone(DealDamage(LocalX - 1));
			CompoundDamageDone(DealDamage(LocalX + 1));

			if (!compoundDamageDone.hitShield && !compoundDamageDone.hitHull)
			{
				timer = 0;
				return;
			}
			
			GUID? sound = null;
			if (compoundDamageDone.poppedShield)
				sound = Event.Hits_ShieldPop;
			else if (compoundDamageDone.hitShield)
				sound = Event.Hits_ShieldHit;
			if (compoundDamageDone.hitHull)
				sound = TargetPlayer ? Event.Hits_HitHurt : Event.Hits_OutgoingHit;
			if (sound is not null)
				Audio.Play(sound.Value);

			DamageDone DealDamage(int localX)
			{
				if (target.GetPartAtLocalX(localX) is not { } part || part.type == PType.empty)
					return new();
				return target.NormalDamage(s, c, Damage, target.x + localX);
			}

			void CompoundDamageDone(DamageDone damageDone)
			{
				compoundDamageDone.hitShield |= damageDone.hitShield;
				compoundDamageDone.poppedShield |= damageDone.poppedShield;
				compoundDamageDone.hitHull |= damageDone.hitHull;
				compoundDamageDone.hullAmt += damageDone.hullAmt;
			}
		}
	}

	private sealed class CustomPartTraitsHook : CustomPartTraits.IHook
	{
		public void ModifyCustomPartTraits(CustomPartTraits.IHook.ModifyCustomPartTraitsArgs args)
		{
			if (!args.Part.Volatile)
				return;
			args.Traits.Add(Trait);
		}
	}
}

public static class VolatileExt
{
	extension(AAttack attack)
	{
		public bool Volatile
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<bool>(attack, "Volatile");
			set
			{
				if (value)
					ModEntry.Instance.Helper.ModData.SetModData(attack, "Volatile", true);
				else
					ModEntry.Instance.Helper.ModData.RemoveModData(attack, "Volatile");
			}
		}
	}
	
	extension(Part part)
	{
		public bool Volatile
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<bool>(part, "Volatile");
			set
			{
				if (value)
					ModEntry.Instance.Helper.ModData.SetModData(part, "Volatile", true);
				else
					ModEntry.Instance.Helper.ModData.RemoveModData(part, "Volatile");
			}
		}
	}
}