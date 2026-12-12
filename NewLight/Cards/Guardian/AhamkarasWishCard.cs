using System.Collections.Generic;
using System.Reflection;
using FSPRO;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class AhamkarasWishCard : GuardianCard, IRegisterable, IHasCustomCardTraits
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Guardian", "AhamkarasWish", "Name"]).Localize,
		});
	}

	public override CardData GetData(State state)
	{
		var data = base.GetData(state) with { description = ModEntry.Instance.Localizations.Localize(["Card", "Guardian", "AhamkarasWish", "Description"]) };
		return upgrade switch
		{
			Upgrade.B => data with { cost = 1 },
			Upgrade.A => data with { cost = 0, exhaust = true },
			_ => data with { cost = 1, exhaust = true },
		};
	}

	public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
		=> upgrade switch
		{
			Upgrade.B => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Fleeting.Trait },
			_ => new HashSet<ICardTraitEntry>(),
		};

	public override List<CardAction> GetActions(State s, Combat c)
		=> [
			new ACardSelect { browseSource = CardBrowse.Source.Hand, browseAction = new BrowseAction() },
			new TooltipAction(),
		];

	private sealed class TooltipAction : CardAction
	{
		public TooltipAction()
		{
			timer = 0;
		}

		public override List<Tooltip> GetTooltips(State s)
			=> [
				.. ModEntry.Instance.Helper.Content.Cards.TemporaryCardTrait.Configuration.Tooltips?.Invoke(s, null) ?? [],
				.. ModEntry.Instance.KokoroApi.Fleeting.Trait.Configuration.Tooltips?.Invoke(s, null) ?? [],
			];
	}

	private sealed class BrowseAction : CardAction
	{
		public override string GetCardSelectText(State s)
			=> ModEntry.Instance.Localizations.Localize(["Card", "Guardian", "AhamkarasWish", "CardSelectText"]);

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			if (selectedCard is null)
				return;
			if (s.FindCard(selectedCard.uuid) is not { } card)
				return;
			
			card.ExhaustFX();
			s.RemoveCardFromWhereverItIs(card.uuid);
			c.SendCardToExhaust(s, card);
			Audio.Play(Event.CardHandling);

			var copyCard = card.CopyWithNewId();
			ModEntry.Instance.Helper.Content.Cards.SetCardTraitOverride(s, copyCard, ModEntry.Instance.Helper.Content.Cards.TemporaryCardTrait, true, true);
			ModEntry.Instance.Helper.Content.Cards.SetCardTraitOverride(s, copyCard, ModEntry.Instance.KokoroApi.Fleeting.Trait, true, false);
			c.QueueImmediate(new AAddCard { card = copyCard, amount = 2, destination = CardDestination.Hand });
		}
	}
}