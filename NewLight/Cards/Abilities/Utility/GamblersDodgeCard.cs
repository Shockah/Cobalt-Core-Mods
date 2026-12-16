using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class GamblersDodgeCard : GuardianCard, IRegisterable
{
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		var entry = helper.Content.Cards.RegisterCard(MethodBase.GetCurrentMethod()!.DeclaringType!.Name, new()
		{
			CardType = MethodBase.GetCurrentMethod()!.DeclaringType!,
			Meta = new()
			{
				deck = ModEntry.Instance.GuardianDeck.Deck,
				rarity = RARITY,
				upgradesTo = [Upgrade.A, Upgrade.B],
			},
			Art = helper.Content.Sprites.RegisterSpriteOrDefault(package.PackageRoot.GetRelativeFile("assets/Cards/Ability.png"), StableSpr.cards_riggs).Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "GamblersDodge", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.UTILITY_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, 4);
	}

	public override CardData GetData(State state)
	{
		var data = base.GetData(state);
		return upgrade switch
		{
			Upgrade.A => data with { cost = 0, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "GamblersDodge", "Description", upgrade.ToString()]) },
			_ => data with { cost = 0, flippable = true, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "GamblersDodge", "Description", upgrade.ToString(), flipped ? "Left" : "Right"]) },
		};
	}

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new AMove { targetPlayer = true, dir = 2 },
				new ReduceAbilityCooldownsAction { AbilityType = Abilities.MELEE_ABILITY, Amount = int.MaxValue },
			],
			Upgrade.A => [
				new AStatus { targetPlayer = true, status = Status.evade, statusAmount = 1 },
				new ReduceAbilityCooldownsAction { AbilityType = Abilities.MELEE_ABILITY, Amount = int.MaxValue },
			],
			_ => [
				new AMove { targetPlayer = true, dir = 1 },
				new ReduceAbilityCooldownsAction { AbilityType = Abilities.MELEE_ABILITY, Amount = int.MaxValue },
			],
		};
}