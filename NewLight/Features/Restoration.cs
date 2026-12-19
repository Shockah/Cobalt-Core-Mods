using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Kokoro;

namespace Shockah.NewLight;

internal sealed class Restoration : IRegisterable
{
	internal static IStatusEntry Status { get; private set; } = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		Status = ModEntry.Instance.Helper.Content.Statuses.RegisterStatus("Restoration", new()
		{
			Definition = new()
			{
				icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Statuses/Restoration.png")).Sprite,
				color = new("F1631F"),
				isGood = true,
			},
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Status", "Restoration", "Name"]).Localize,
			Description = ModEntry.Instance.AnyLocalizations.Bind(["Status", "Restoration", "Description", "Stateless"]).Localize,
		});
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnCombatStart), (State state, Combat combat) =>
		{
			state.ship.MissingHullAtCombatStart = state.ship.hullMax - state.ship.hull;
			combat.otherShip.MissingHullAtCombatStart = combat.otherShip.hullMax - combat.otherShip.hull;
		});

		ModEntry.Instance.KokoroApi.StatusLogic.RegisterHook(new StatusLogicHook());
		ModEntry.Instance.KokoroApi.StatusRendering.RegisterHook(new StatusRenderingHook());
	}

	private sealed class StatusLogicHook : IKokoroApi.IV2.IStatusLogicApi.IHook
	{
		private readonly FrozenSet<Status> StatusesToCallTurnTriggerHooksFor = new[] { Status.Status }.ToFrozenSet();
		
		public IReadOnlySet<Status> GetStatusesToCallTurnTriggerHooksFor(IKokoroApi.IV2.IStatusLogicApi.IHook.IGetStatusesToCallTurnTriggerHooksForArgs args)
			=> StatusesToCallTurnTriggerHooksFor;

		public void OnStatusTurnTrigger(IKokoroApi.IV2.IStatusLogicApi.IHook.IOnStatusTurnTriggerArgs args)
		{
			if (args.Timing != IKokoroApi.IV2.IStatusLogicApi.StatusTurnTriggerTiming.TurnStart)
				return;
			if (args.OldAmount <= 0)
				return;

			var missingHull = args.Ship.hullMax - args.Ship.hull;
			if (missingHull <= args.Ship.MissingHullAtCombatStart)
				return;
			
			args.Combat.QueueImmediate(new AHeal { targetPlayer = args.Ship.isPlayerShip, healAmount = 1 });
		}

		public bool HandleStatusTurnAutoStep(IKokoroApi.IV2.IStatusLogicApi.IHook.IHandleStatusTurnAutoStepArgs args)
		{
			if (args.Timing != IKokoroApi.IV2.IStatusLogicApi.StatusTurnTriggerTiming.TurnStart)
				return false;
			if (args.Amount <= 0)
				return false;

			args.Amount--;
			return false;
		}
	}

	private sealed class StatusRenderingHook : IKokoroApi.IV2.IStatusRenderingApi.IHook
	{
		public IReadOnlyList<Tooltip> OverrideStatusTooltips(IKokoroApi.IV2.IStatusRenderingApi.IHook.IOverrideStatusTooltipsArgs args)
		{
			if (args.Status != Status.Status)
				return args.Tooltips;
			if (args.Ship is null || MG.inst.g.state?.route is not Combat)
				return args.Tooltips;

			var tooltipList = args.Tooltips.ToList();
			var index = tooltipList.FindIndex(t => t is TTGlossary glossary && glossary.key == $"status.{Status.Status}");
			if (index == -1)
				return tooltipList;

			tooltipList[index] = new GlossaryTooltip($"status.{Status.Status}")
			{
				Icon = Status.Configuration.Definition.icon,
				TitleColor = Colors.status,
				Title = ModEntry.Instance.Localizations.Localize(["Status", "Restoration", "Name"]),
				Description = ModEntry.Instance.Localizations.Localize(["Status", "Restoration", "Description", "Stateful"], new { OldAmount = args.Ship.MissingHullAtCombatStart }),
			};
			return tooltipList;
		}
	}
}

file static class AmmoExt
{
	extension(Ship ship)
	{
		public int MissingHullAtCombatStart
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(ship, "MissingHullAtCombatStart");
			set => ModEntry.Instance.Helper.ModData.SetModData(ship, "MissingHullAtCombatStart", value);
		}
	}
}