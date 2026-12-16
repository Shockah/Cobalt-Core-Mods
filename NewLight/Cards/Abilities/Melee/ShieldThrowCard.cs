using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class ShieldThrowCard : GuardianCard, IRegisterable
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "ShieldThrow", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.MELEE_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.None, 6);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.A, 4);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.B, 6);
	}

	public override CardData GetData(State state)
	{
		var data = base.GetData(state);
		var description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ShieldThrow", "Description", upgrade.ToString(), flipped ? "Left" : "Right"], new { Damage = GetDmg(state, 1) });
		return upgrade switch
		{
			Upgrade.B => data with { cost = 2, flippable = true, description = description },
			_ => data with { cost = 1, flippable = true, description = description },
		};
	}

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new AAttack { fast = true, damage = GetDmg(s, 1), RicochetDirection = flipped ? -1 : 1, OnHitTarget = AttackOnHitEffectTarget.Player, OnHitStatus = Status.tempShield, OnHitStatusAmount = 1 },
			],
			_ => [
				new AAttack { fast = true, damage = GetDmg(s, 1), RicochetDirection = flipped ? -1 : 1 },
			],
		};
}