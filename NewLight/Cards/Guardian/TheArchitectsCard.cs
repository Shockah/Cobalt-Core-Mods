using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class TheArchitectsCard : GuardianCard, IRegisterable
{
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		helper.Content.Cards.RegisterCard(MethodBase.GetCurrentMethod()!.DeclaringType!.Name, new()
		{
			CardType = MethodBase.GetCurrentMethod()!.DeclaringType!,
			Meta = new()
			{
				deck = ModEntry.Instance.GuardianDeck.Deck,
				rarity = RARITY,
				upgradesTo = [Upgrade.A, Upgrade.B],
			},
			Art = helper.Content.Sprites.RegisterSpriteOrDefault(package.PackageRoot.GetRelativeFile("assets/Cards/Ability.png"), StableSpr.cards_riggs).Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Guardian", "TheArchitects", "Name"]).Localize,
		});
	}

	public override CardData GetData(State state)
	{
		var description = ModEntry.Instance.Localizations.Localize(["Card", "Guardian", "TheArchitects", "Description", upgrade.ToString(), flipped ? "Right" : "Left"]);
		return upgrade switch
		{
			Upgrade.A => base.GetData(state) with { description = description, cost = 1, exhaust = true, flippable = true, retain = true },
			_ => base.GetData(state) with { description = description, cost = 1, exhaust = true, flippable = true },
		};
	}

	public override List<CardAction> GetActions(State s, Combat c)
	{
		var actions = new List<CardAction>
		{
			new AMove { targetPlayer = true, dir = -8 },
		};

		if (s.ship.hull > 1)
			actions.Add(new AHurt { targetPlayer = true, hurtAmount = s.ship.hull - 1, cannotKillYou = true });

		if (upgrade == Upgrade.B)
			actions.Add(new AStatus { targetPlayer = true, status = Status.shield, statusAmount = 3 });
		
		return actions;
	}
}