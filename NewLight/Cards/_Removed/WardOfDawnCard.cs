using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class WardOfDawnCard : GuardianCard, IRegisterable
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
				unreleased = true,
				dontOffer = true,
			},
			Art = helper.Content.Sprites.RegisterSpriteOrDefault(package.PackageRoot.GetRelativeFile("assets/Cards/Ability.png"), StableSpr.cards_riggs).Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "WardOfDawn", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.SUPER_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, 12);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 1, exhaust = true };

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new AStatus { targetPlayer = true, status = Status.shield, statusAmount = 4 },
				new AStatus { targetPlayer = true, status = Status.tempShield, statusAmount = 4 },
				new AStatus { targetPlayer = true, status = ModEntry.Instance.KokoroApi.StatusNextTurn.TempShield, statusAmount = 4 },
				new AStatus { targetPlayer = true, status = ModEntry.Instance.KokoroApi.DriveStatus.Minidrive, statusAmount = 1 },
			],
			Upgrade.A => [
				new AStatus { targetPlayer = true, status = Status.tempShield, statusAmount = 5 },
				new AStatus { targetPlayer = true, status = ModEntry.Instance.KokoroApi.StatusNextTurn.TempShield, statusAmount = 5 },
				new AStatus { targetPlayer = true, status = ModEntry.Instance.KokoroApi.DriveStatus.Minidrive, statusAmount = 2 },
			],
			_ => [
				new AStatus { targetPlayer = true, status = Status.tempShield, statusAmount = 5 },
				new AStatus { targetPlayer = true, status = ModEntry.Instance.KokoroApi.StatusNextTurn.TempShield, statusAmount = 5 },
				new AStatus { targetPlayer = true, status = ModEntry.Instance.KokoroApi.DriveStatus.Minidrive, statusAmount = 1 },
			],
		};
}