using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal class ChoirOfOneCard : ExoticWeaponCard, IHasCustomCardTraits, IRegisterable
{
	protected override WeaponElement WeaponElement => WeaponElement.Void;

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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "ChoirOfOne", "Name"]).Localize,
		});
		
		Ammo.SetBaseSpecialCost(entry.UniqueName, 1);
		PrecisionCardTrait.SetPrecision(entry.UniqueName, 1);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 1, floppable = true };

	public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
		=> upgrade switch
		{
			Upgrade.B => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Finite.Trait, FullAutoCardTrait.Trait },
			Upgrade.A => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Finite.Trait, DestabilizingRoundsWeaponPerk.Trait },
			_ => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Finite.Trait },
		};

	public override List<CardAction> GetActions(State s, Combat c)
		=> [
			new AAttack { damage = GetDmg(s, 2), disabled = flipped },
			new ADummyAction(),
			ModEntry.Instance.KokoroApi.ActionCosts.MakeCostAction(
				ModEntry.Instance.KokoroApi.ActionCosts.MakeResourceCost(
					ModEntry.Instance.KokoroApi.ActionCosts.MakeStatusResource(Ammo.SpecialStatus.Status), 1
				),
				new AAttack { damage = GetDmg(s, 5), BlastRange = 1 }
			).SetResourceAmountDisplayOverride(
				ModEntry.Instance.KokoroApi.ActionCosts.MakeStatusResource(Ammo.SpecialStatus.Status),
				s.ship.Get(Ammo.SpecialStatus.Status) - (Ammo.GetSpecialCost(s, c, this) ?? 0)
			).AsCardAction.Disabled(!flipped),
		];
}