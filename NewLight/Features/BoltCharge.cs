using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Kokoro;

namespace Shockah.NewLight;

internal sealed class BoltCharge : IRegisterable
{
	public const int DISCHARGE_STACKS_THRESHOLD = 5;
	public const int EXTRA_STACK_THRESHOLD = 2;
	public const int DISCHARGE_DAMAGE = 3;

	private static CardAction? CurrentActionContext;

	internal static IStatusEntry Status { get; private set; } = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		Status = ModEntry.Instance.Helper.Content.Statuses.RegisterStatus("BoltCharge", new()
		{
			Definition = new()
			{
				icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Statuses/BoltCharge.png")).Sprite,
				color = new("6EE1E7"),
				isGood = true,
			},
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Status", "BoltCharge", "Name"]).Localize,
			Description = ModEntry.Instance.AnyLocalizations.Bind(["Status", "BoltCharge", "Description"]).Localize,
		});
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnTurnStart), (Combat combat) =>
		{
			combat.BoltChargeProgress = 0;
		});
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.BeginCardAction)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_BeginCardAction_Prefix)),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_BeginCardAction_Finalizer))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.NormalDamage)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AStatus), nameof(AStatus.Begin)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AStatus_Begin_Prefix)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AStatus_Begin_Postfix))
		);

		ModEntry.Instance.KokoroApi.StatusLogic.RegisterHook(new StatusLogicHook());
		ModEntry.Instance.KokoroApi.StatusRendering.RegisterHook(new StatusRenderingHook());
	}
	
	private static void Combat_BeginCardAction_Prefix(CardAction a)
		=> CurrentActionContext = a;

	private static void Combat_BeginCardAction_Finalizer()
		=> CurrentActionContext = null;

	private static void Ship_NormalDamage_Postfix(Ship __instance, State s, Combat c, int? maybeWorldGridX)
	{
		if (__instance.isPlayerShip)
			return;
		if (maybeWorldGridX is not { } worldX)
			return;

		var amount = s.ship.Get(Status.Status);
		if (amount <= 0)
			return;

		// is any hit from ability?
		if (CurrentActionContext is not null && ModEntry.Instance.KokoroApi.ActionInfo.GetSourceCard(s, CurrentActionContext) is { } card && Abilities.GetCooldown(s, c, card) > 0)
		{
			if (amount >= DISCHARGE_STACKS_THRESHOLD)
				c.QueueImmediate([
					new AStatus { targetPlayer = true, mode = AStatusMode.Set, status = Status.Status, statusAmount = 0, timer = 0 },
					new TargetedHurtAction { TargetPlayer = false, WorldX = worldX, Damage = DISCHARGE_DAMAGE },
				]);
			
			return;
		}

		if (amount >= DISCHARGE_STACKS_THRESHOLD)
			return;
		
		// is non-ability split attack?
		if (CurrentActionContext is AAttack { SplitRole: SplitAttackRole.Child })
			return;
		
		// non-ability, non-split-attack hit

		c.BoltChargeProgress++;
		if (c.BoltChargeProgress < EXTRA_STACK_THRESHOLD)
			return;

		c.BoltChargeProgress -= EXTRA_STACK_THRESHOLD;
		c.QueueImmediate(new AStatus { targetPlayer = true, status = Status.Status, statusAmount = 1 });
	}

	private static void AStatus_Begin_Prefix(AStatus __instance, State s, Combat c, out int __state)
	{
		var target = __instance.targetPlayer ? s.ship : c.otherShip;
		__state = target.Get(__instance.status);
	}

	private static void AStatus_Begin_Postfix(AStatus __instance, State s, Combat c, in int __state)
	{
		if (!__instance.targetPlayer)
			return;
		if (__instance.status != Status.Status)
			return;
		if (s.ship.Get(Status.Status) <= __state)
			return;
		
		c.QueueImmediate(new ReduceAbilityTypeCooldownAction { AbilityType = Abilities.MELEE_ABILITY });
	}

	private sealed class StatusLogicHook : IKokoroApi.IV2.IStatusLogicApi.IHook
	{
		private readonly FrozenSet<Status> StatusesToCallTurnTriggerHooksFor = new[] { Status.Status }.ToFrozenSet();
		
		public IReadOnlySet<Status> GetStatusesToCallTurnTriggerHooksFor(IKokoroApi.IV2.IStatusLogicApi.IHook.IGetStatusesToCallTurnTriggerHooksForArgs args)
			=> StatusesToCallTurnTriggerHooksFor;

		public int ModifyStatusChange(IKokoroApi.IV2.IStatusLogicApi.IHook.IModifyStatusChangeArgs args)
			=> Math.Min(args.NewAmount, DISCHARGE_STACKS_THRESHOLD);
	}

	private sealed class StatusRenderingHook : IKokoroApi.IV2.IStatusRenderingApi.IHook
	{
		private readonly ProgressStatusInfoRenderer Renderer = new();

		public IKokoroApi.IV2.IStatusRenderingApi.IStatusInfoRenderer? OverrideStatusInfoRenderer(IKokoroApi.IV2.IStatusRenderingApi.IHook.IOverrideStatusInfoRendererArgs args)
		{
			if (args.Status != Status.Status)
				return null;

			var progress = args.Combat.BoltChargeProgress;
			
			Renderer.Segments.Clear();
			for (var i = 0; i < DISCHARGE_STACKS_THRESHOLD; i++)
				Renderer.Segments.Add(args.Amount > i ? ModEntry.Instance.KokoroApi.StatusRendering.DefaultActiveStatusBarColor : ModEntry.Instance.KokoroApi.StatusRendering.DefaultInactiveStatusBarColor);
			
			Renderer.ProgressSegments.Clear();
			if (args.Amount < DISCHARGE_STACKS_THRESHOLD)
				for (var i = 0; i < EXTRA_STACK_THRESHOLD; i++)
					Renderer.ProgressSegments.Add(progress > i ? ModEntry.Instance.KokoroApi.StatusRendering.DefaultActiveStatusBarColor : ModEntry.Instance.KokoroApi.StatusRendering.DefaultInactiveStatusBarColor);

			return Renderer;
		}
	}
}

file static class AmmoExt
{
	extension(Combat combat)
	{
		public int BoltChargeProgress
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(combat, "BoltChargeProgress");
			set => ModEntry.Instance.Helper.ModData.SetModData(combat, "BoltChargeProgress", value);
		}
	}
}