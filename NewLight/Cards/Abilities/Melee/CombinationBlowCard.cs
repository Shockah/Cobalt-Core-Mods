using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class CombinationBlowCard : GuardianCard, IHasCustomCardTraits, IRegisterable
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "CombinationBlow", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.MELEE_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, 5);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with
		{
			cost = 1,
			description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "CombinationBlow", "Description", upgrade.ToString()], new { Damage = GetDmg(state, 2) }),
		};

	public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
		=> upgrade switch
		{
			Upgrade.B => new HashSet<ICardTraitEntry> { RampageWeaponPerk.Trait },
			_ => new HashSet<ICardTraitEntry>(),
		};

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.A => [
				new AAttack { damage = GetDmg(s, 2), stunEnemy = true },
				new ReduceAbilityCooldownsAction { AbilityType = Abilities.UTILITY_ABILITY, Amount = int.MaxValue },
			],
			_ => [
				new AAttack { damage = GetDmg(s, 2) },
				new ReduceAbilityCooldownsAction { AbilityType = Abilities.UTILITY_ABILITY, Amount = int.MaxValue },
			],
		};
}