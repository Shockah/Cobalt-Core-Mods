using System.Collections.Generic;
using System.Reflection;
using FSPRO;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal class WishKeeperCard : ExoticWeaponCard, IHasCustomCardTraits, IRegisterable
{
	public static ICardTraitEntry Trait { get; private set; } = null!;
	public static ICardTraitEntry TraitB { get; private set; } = null!;
	
	protected override WeaponElement WeaponElement => WeaponElement.Strand;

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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "WishKeeper", "Name"]).Localize,
		});
		
		var traitIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/ExoticWeaponPerks/WishKeeper.png"));
		var traitBIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/ExoticWeaponPerks/WishKeeperB.png"));
		
		Trait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("WishKeeper", new()
		{
			Icon = (_, _) => traitIcon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "WishKeeper", "CardTrait", "Name"]).Localize,
			Tooltips = (_, _) => [
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::WishKeeper")
				{
					Icon = traitIcon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "WishKeeper", "CardTrait", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "WishKeeper", "CardTrait", "Description"]),
				},
				.. Suspended.GetTooltips(),
			]
		});
		
		TraitB = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("WishKeeperB", new()
		{
			Icon = (_, _) => traitBIcon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "WishKeeper", "CardTraitB", "Name"]).Localize,
			Tooltips = (_, _) => [
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::WishKeeperB")
				{
					Icon = traitBIcon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "WishKeeper", "CardTraitB", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "WishKeeper", "CardTraitB", "Description"]),
				},
				.. Suspended.GetTooltips(),
				new TTGlossary("cardtrait.discount", 1),
			]
		});
		
		TensionCardTrait.SetTension(entry.UniqueName, 1);
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnTurnStart), (Combat combat) =>
		{
			combat.WishKeeperBTriggersThisTurn.Clear();
		});
		
		Suspended.Instance.Register(new SuspendHook(), 0);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(GetActionsOverridden)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_GetActionsOverridden_Postfix_VeryHigh)), priority: Priority.VeryHigh)
		);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 2 };

	public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
		=> upgrade switch
		{
			Upgrade.B => new HashSet<ICardTraitEntry> { Trait, TraitB, ModEntry.Instance.KokoroApi.Heavy.Trait },
			Upgrade.A => new HashSet<ICardTraitEntry> { Trait, BeaconRoundsWeaponPerk.Trait, ModEntry.Instance.KokoroApi.Heavy.Trait },
			_ => new HashSet<ICardTraitEntry> { Trait, ModEntry.Instance.KokoroApi.Heavy.Trait },
		};

	public override List<CardAction> GetActions(State s, Combat c)
		=> [
			new AAttack { damage = GetDmg(s, 3) },
		];

	private static void Card_GetActionsOverridden_Postfix_VeryHigh(Card __instance, State s, Combat c, ref List<CardAction> __result)
	{
		if (!TensionCardTrait.IsTensioned(s, c, __instance))
			return;
		if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(s, __instance, Trait))
			return;

		foreach (var baseAction in __result)
		{
			foreach (var wrappedAction in ModEntry.Instance.KokoroApi.WrappedActions.GetWrappedCardActionsRecursively(baseAction))
			{
				if (wrappedAction is not AAttack attack)
					continue;

				attack.Suspend = true;
				attack.OnHitMidrowCondition = AttackOnHitEffectMidrowCondition.OnlyShip;
				attack.OnHitCustomAction = new OnHitAction();
			}
		}
	}

	private sealed class SuspendHook : Suspended.IHook
	{
		public void OnSuspend(Suspended.IHook.OnSuspendArgs args)
		{
			if (args.Ship.isPlayerShip)
				return;
			
			var triggersThisTurn = args.Combat.WishKeeperBTriggersThisTurn;
			
			foreach (var card in args.State.GetAllCards())
			{
				if (triggersThisTurn.Contains(card.uuid))
					continue;
				if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(args.State, card, TraitB))
					continue;
				
				card.discount--;
				triggersThisTurn.Add(card.uuid);
			}
		}
	}

	private sealed class OnHitAction : AttackOnHitCustomAction
	{
		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			var target = OnHitTarget == AttackOnHitTarget.Player ? s.ship : c.otherShip;
			if (target.GetPartAtWorldX(OnHitWorldX) is not { } part)
			{
				timer = 0;
				return;
			}

			var didAnything = false;
			didAnything |= ApplyToPart(OnHitWorldX + 1);
			didAnything |= ApplyToPart(OnHitWorldX - 1);

			if (didAnything)
				Audio.Play(Event.Status_PowerDown);

			bool ApplyToPart(int worldX)
			{
				if (target.GetPartAtWorldX(worldX) is null)
					return false;
				
				c.QueueImmediate(new SuspendAction { TargetPlayer = target.isPlayerShip, LocalX = worldX - target.x });
				return true;
			}
		}
	}
}

file static class WishKeeperExt
{
	extension(Combat combat)
	{
		public HashSet<int> WishKeeperBTriggersThisTurn
			=> ModEntry.Instance.Helper.ModData.ObtainModData<HashSet<int>>(combat, "WishKeeperBTriggersThisTurn");
	}
}