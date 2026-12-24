using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Newtonsoft.Json;
using Nickel;

namespace Shockah.NewLight;

internal sealed class PowerLevelArtifact : Artifact, IRegisterable
{
	[JsonProperty] private int CombatAmount;
	public int AdditionalAmount;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		helper.Content.Artifacts.RegisterArtifact("PowerLevel", new()
		{
			ArtifactType = MethodBase.GetCurrentMethod()!.DeclaringType!,
			Meta = new()
			{
				owner = ModEntry.Instance.GuardianDeck.Deck,
				pools = [ArtifactPool.EventOnly],
				unremovable = true,
			},
			Sprite = helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Artifacts/Special/PowerLevel.png")).Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Artifact", "Special", "PowerLevel", "Name"]).Localize,
			Description = ModEntry.Instance.AnyLocalizations.Bind(["Artifact", "Special", "PowerLevel", "Description"]).Localize
		});
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(StoryVars), nameof(StoryVars.ResetAfterRun)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(StoryVars_ResetAfterRun_Postfix))
		);
	}

	public override List<Tooltip>? GetExtraTooltips()
	{
		if (MG.inst.g.state is not { } state)
			return null;
		if (state.IsOutsideRun())
			return null;

		var abilityPlayOrder = state.AbilityPlayOrder;
		var maybeAbilities = state.GetAllCards();
		if (state.route is Combat combat)
			maybeAbilities = maybeAbilities.Concat(combat.Abilities);

		var orderedAbilities = maybeAbilities
			.Where(card => abilityPlayOrder.Contains(card.uuid))
			.OrderBy(card => abilityPlayOrder.IndexOf(card.uuid));
		var orderedAbilityLines = orderedAbilities
			.Select((card, i) => (Name: card.GetFullDisplayName(), Index: i))
			.Select(e => ModEntry.Instance.Localizations.Localize(["Artifact", "Special", "PowerLevel", "Tooltip", "ListItem"], new { Ordinal = e.Index + 1, FullName = e.Name }));
		
		var tooltipString = ModEntry.Instance.Localizations.Localize(["Artifact", "Special", "PowerLevel", "Tooltip", "Main"], new
		{
			List = string.Join(
				ModEntry.Instance.Localizations.Localize(["Artifact", "Special", "PowerLevel", "Tooltip", "ListSeparator"]),
				orderedAbilityLines
			),
		});
		return [new TTText(tooltipString)];
	}

	public override int? GetDisplayNumber(State s)
		=> CombatAmount + AdditionalAmount;

	public override void OnReceiveArtifact(State state)
		=> CombatAmount = state.storyVars.combatsThisRun;

	public override void OnCombatEnd(State state)
		=> CombatAmount = state.storyVars.combatsThisRun;

	public override void OnCombatStart(State state, Combat combat)
	{
		var amountLeft = CombatAmount + AdditionalAmount;
		if (amountLeft <= 0)
			return;
		
		var abilityPlayOrder = state.AbilityPlayOrder;
		var abilities = combat.Abilities;
		foreach (var cardId in abilityPlayOrder)
		{
			if (abilities.Find(card => card.uuid == cardId) is not { } card)
				continue;

			var currentCooldown = Abilities.GetCurrentCooldown(state, combat, card);
			var toReduce = Math.Min(amountLeft, currentCooldown);
			var newCooldown = currentCooldown - toReduce;
			
			Abilities.SetCurrentCooldown(state, combat, card, newCooldown);
			amountLeft -= toReduce;

			if (toReduce <= 0)
				break;
		}
	}

	private static void StoryVars_ResetAfterRun_Postfix(StoryVars __instance)
		=> __instance.combatsThisRun = 0;
}