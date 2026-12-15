using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Kokoro;
using Shockah.Shared;

namespace Shockah.NewLight;

internal class ColdheartCard : ExoticWeaponCard, IHasCustomCardTraits, IRegisterable
{
	public static ICardTraitEntry TraitB { get; private set; } = null!;
	
	protected override WeaponElement WeaponElement => WeaponElement.Arc;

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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "Coldheart", "Name"]).Localize,
		});
		
		var traitIconB = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/ExoticWeaponPerks/ColdheartB.png"));
		
		TraitB = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("ColdheartB", new()
		{
			Icon = (_, _) => traitIconB.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "Coldheart", "CardTraitB", "Name"]).Localize,
			Tooltips = (_, _) => [
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::ColdheartB")
				{
					Icon = traitIconB.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "Coldheart", "CardTraitB", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "Coldheart", "CardTraitB", "Description"]),
				}
			]
		});
		
		Ammo.SetBaseSpecialCost(entry.UniqueName, 1);
		ModEntry.Instance.KokoroApi.Finite.SetBaseFiniteUses(entry.UniqueName, 5);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(GetActionsOverridden)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_GetActionsOverridden_Postfix_VeryHigh)), priority: Priority.VeryHigh)
		);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 0 };
	
	public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
		=> upgrade switch
		{
			Upgrade.B => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Finite.Trait, RampageWeaponPerk.Trait, TraitB },
			_ => new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Finite.Trait, RampageWeaponPerk.Trait },
		};

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.A => [
				new AAttack { damage = GetDmg(s, 1), fast = true },
			],
			_ => [
				new AAttack { damage = GetDmg(s, 0), fast = true },
			],
		};

	private static void Card_GetActionsOverridden_Postfix_VeryHigh(Card __instance, State s, ref List<CardAction> __result)
	{
		if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(s, __instance, TraitB))
			return;

		__result.Add(
			ModEntry.Instance.KokoroApi.HiddenActions.MakeAction(
				new ConditionalAction { CardId = __instance.uuid }
			).AsCardAction
		);
	}

	private sealed class ConditionalAction : CardAction
	{
		public required int CardId;
		
		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			timer = 0;
			
			if (s.FindCard(CardId) is not { } card)
				return;
			if (ModEntry.Instance.KokoroApi.TimesPlayed.GetTimesPlayed(card, IKokoroApi.IV2.ITimesPlayedApi.Interval.Turn) < 3)
				return;
			c.QueueImmediate(new ReduceAbilityCooldownsAction());
		}
	}
}