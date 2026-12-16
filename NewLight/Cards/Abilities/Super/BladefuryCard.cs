using System.Collections.Generic;
using System.Reflection;
using FSPRO;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class BladefuryCard : GuardianCard, IRegisterable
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "Bladefury", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.SUPER_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, 12);
		
		LungeCard.Register(package, helper);
		LashCard.Register(package, helper);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 0, exhaust = true, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "Bladefury", "Description", upgrade.ToString()]) };

	public override List<CardAction> GetActions(State s, Combat c)
		=> [
			new AAddCard { destination = CardDestination.Hand, card = new LungeCard { upgrade = upgrade } },
			new AAddCard { destination = CardDestination.Hand, card = new LashCard { discount = -1 } },
		];
	
	private sealed class LungeCard : GuardianCard, IRegisterable, IHasCustomCardTraits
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
					dontOffer = true,
				},
				Art = helper.Content.Sprites.RegisterSpriteOrDefault(package.PackageRoot.GetRelativeFile("assets/Cards/Ability.png"), StableSpr.cards_riggs).Sprite,
				Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "Bladefury", "Lunge", "Name"]).Localize,
			});
		}

		public override CardData GetData(State state)
		{
			var baseDamage = upgrade switch
			{
				Upgrade.A => 2,
				_ => 1,
			};
			var description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "Bladefury", "Lunge", "Description", upgrade.ToString(), flipped ? "Left" : "Right"], new { Damage = GetDmg(state, baseDamage) });
			return base.GetData(state) with { cost = 1, temporary = true, infinite = true, flippable = true, description = description };
		}

		public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
			=> upgrade switch
			{
				Upgrade.B => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Heavy.Trait, ModEntry.Instance.KokoroApi.Fleeting.Trait, RampageWeaponPerk.Trait },
				_ => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Heavy.Trait, ModEntry.Instance.KokoroApi.Fleeting.Trait },
			};

		public override List<CardAction> GetActions(State s, Combat c)
			=> upgrade switch
			{
				Upgrade.A => [
					new AMove { targetPlayer = true, dir = 1 },
					new AAttack { damage = GetDmg(s, 2), ScatterDirection = flipped ? 1 : -1, Sever = true },
					new DiscountLashAction(),
				],
				_ => [
					new AMove { targetPlayer = true, dir = 1 },
					new AAttack { damage = GetDmg(s, 1), Sever = true },
					new DiscountLashAction(),
				],
			};

		private sealed class DiscountLashAction : CardAction
		{
			public override List<Tooltip> GetTooltips(State s)
				=> [
					new TTGlossary("cardtrait.discount", 1),
				];

			public override void Begin(G g, State s, Combat c)
			{
				base.Begin(g, s, c);

				var didAnything = false;

				foreach (var card in s.GetAllCards())
				{
					if (card is not LashCard)
						continue;
					card.discount--;
					didAnything = true;
				}

				if (didAnything)
					Audio.Play(Event.Status_PowerUp);
				else
					timer = 0;
			}
		}
	}
	
	private sealed class LashCard : GuardianCard, IRegisterable, IHasCustomCardTraits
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
					dontOffer = true,
				},
				Art = helper.Content.Sprites.RegisterSpriteOrDefault(package.PackageRoot.GetRelativeFile("assets/Cards/Ability.png"), StableSpr.cards_riggs).Sprite,
				Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "Bladefury", "Lash", "Name"]).Localize,
			});
		}

		public override CardData GetData(State state)
			=> upgrade switch
			{
				Upgrade.B => base.GetData(state) with { cost = 6, temporary = true, infinite = true, flippable = true },
				_ => base.GetData(state) with { cost = 3, temporary = true, infinite = true, flippable = true },
			};

		public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
			=> new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Heavy.Trait, ModEntry.Instance.KokoroApi.Fleeting.Trait };

		public override List<CardAction> GetActions(State s, Combat c)
			=> upgrade switch
			{
				Upgrade.B => [
					new AAttack { damage = GetDmg(s, 8), VolleyDirection = flipped ? -1 : 1, Suspend = true },
				],
				Upgrade.A => [
					new AAttack { damage = GetDmg(s, 3), VolleyDirection = flipped ? -2 : 2, Suspend = true },
				],
				_ => [
					new AAttack { damage = GetDmg(s, 2), VolleyDirection = flipped ? -1 : 1, Suspend = true },
				],
			};
	}
}