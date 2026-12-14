using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class GlaiveCard : LegendaryWeaponCard, WeaponCard.ISingleHit, WeaponCard.IUsesAmmo.IOnlyOne, IRegisterable
{
	protected internal override WeaponElementFlags PossibleWeaponElements
		=> WeaponElementFlags.NonKinetic;
	
	public new static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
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
			Art = helper.Content.Sprites.RegisterSpriteOrDefault(package.PackageRoot.GetRelativeFile("assets/Cards/Weapon.png"), StableSpr.cards_Cannon).Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Legendary", "Glaive", "BaseName"]).Localize,
		});
		
		Ammo.SetBaseSpecialCost(entry.UniqueName, 1);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 1 };

	public override List<CardAction> GetActions(State s, Combat c)
		=> [
			new AAttack { damage = GetDmg(s, 3) },
			ModEntry.Instance.KokoroApi.OnTurnEnd.MakeAction(
				new AStatus { targetPlayer = true, status = Status.tempShield, statusAmount = 2 }
			).AsCardAction,
			ModEntry.Instance.KokoroApi.OnTurnEnd.MakeAction(
				new AStatus { targetPlayer = true, status = Status.drawLessNextTurn, statusAmount = 1 }
			).AsCardAction,
		];
}