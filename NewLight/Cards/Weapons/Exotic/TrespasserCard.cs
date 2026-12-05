using System.Collections.Generic;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Kokoro;
using Shockah.Shared;

namespace Shockah.NewLight;

internal class TrespasserCard : ExoticWeaponCard, IRegisterable
{
	protected override WeaponElement WeaponElement => WeaponElement.Arc;

	public new static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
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
			Art = helper.Content.Sprites.RegisterSpriteOrDefault(package.PackageRoot.GetRelativeFile("assets/Cards/Weapon.png"), StableSpr.cards_Cannon).Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "Trespasser", "Name"]).Localize,
		});
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 0 };

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.A => [
				new AAttack { damage = GetDmg(s, 0), fast = true },
				new AAttack { damage = GetDmg(s, 0), fast = true },
				ModEntry.Instance.KokoroApi.Sequence.MakeAction(
					uuid, IKokoroApi.IV2.ISequenceApi.Interval.Combat, 2, 2,
					new AAttack { damage = GetDmg(s, 0), fast = true }
				).AsCardAction,
				ModEntry.Instance.KokoroApi.Sequence.MakeAction(
					uuid, IKokoroApi.IV2.ISequenceApi.Interval.Combat, 2, 2,
					new AAttack { damage = GetDmg(s, 0), fast = true }
				).AsCardAction,
			],
			Upgrade.B => [
				new AAttack { damage = GetDmg(s, 0), fast = true },
				new AAttack { damage = GetDmg(s, 1), fast = true, AttackOffset = 1, IsAttackOffsetRandom = true },
				ModEntry.Instance.KokoroApi.Sequence.MakeAction(
					uuid, IKokoroApi.IV2.ISequenceApi.Interval.Combat, 2, 2,
					new AAttack { damage = GetDmg(s, 0), fast = true }
				).AsCardAction,
				ModEntry.Instance.KokoroApi.Sequence.MakeAction(
					uuid, IKokoroApi.IV2.ISequenceApi.Interval.Combat, 2, 2,
					new AAttack { damage = GetDmg(s, 1), fast = true, AttackOffset = 1, IsAttackOffsetRandom = true }
				).AsCardAction,
			],
			_ => [
				new AAttack { damage = GetDmg(s, 0), fast = true },
				new AAttack { damage = GetDmg(s, 0), fast = true, AttackOffset = 1, IsAttackOffsetRandom = true },
				ModEntry.Instance.KokoroApi.Sequence.MakeAction(
					uuid, IKokoroApi.IV2.ISequenceApi.Interval.Combat, 2, 2,
					new AAttack { damage = GetDmg(s, 0), fast = true }
				).AsCardAction,
				ModEntry.Instance.KokoroApi.Sequence.MakeAction(
					uuid, IKokoroApi.IV2.ISequenceApi.Interval.Combat, 2, 2,
					new AAttack { damage = GetDmg(s, 0), fast = true, AttackOffset = 1, IsAttackOffsetRandom = true }
				).AsCardAction,
			],
		};
}