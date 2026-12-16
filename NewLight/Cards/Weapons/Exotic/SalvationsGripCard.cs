using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal class SalvationsGripCard : ExoticWeaponCard, IHasCustomCardTraits, IRegisterable
{
	public static ICardTraitEntry Trait { get; private set; } = null!;
	
	protected override WeaponElement WeaponElement => WeaponElement.Stasis;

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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "SalvationsGrip", "Name"]).Localize,
		});
		
		var traitIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/ExoticWeaponPerks/SalvationsGrip.png"));
		
		Trait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("SalvationsGrip", new()
		{
			Icon = (_, _) => traitIcon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Weapon", "Exotic", "SalvationsGrip", "CardTrait", "Name"]).Localize,
			Tooltips = (_, _) => [
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::SalvationsGrip")
				{
					Icon = traitIcon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "SalvationsGrip", "CardTrait", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["Card", "Weapon", "Exotic", "SalvationsGrip", "CardTrait", "Description"]),
				}
			]
		});
		
		Ammo.SetBaseHeavyCost(entry.UniqueName, Upgrade.None, 3);
		Ammo.SetBaseHeavyCost(entry.UniqueName, Upgrade.A, 2);
		Ammo.SetBaseHeavyCost(entry.UniqueName, Upgrade.B, 1);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(GetActionsOverridden)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_GetActionsOverridden_Postfix_VeryHigh)), priority: Priority.VeryHigh)
		);
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 0, flippable = true };

	public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
		=> new HashSet<ICardTraitEntry> { Trait };

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new AAttack { damage = GetDmg(s, 1), BlastRange = 1 },
				new AMove { targetPlayer = true, dir = 1 },
				new AAttack { damage = GetDmg(s, 1), BlastRange = 1 },
			],
			_ => [
				new AAttack { damage = GetDmg(s, 3), BlastRange = 1 },
				new AMove { targetPlayer = true, dir = 1 },
				new AAttack { damage = GetDmg(s, 3), BlastRange = 1 },
			],
		};

	private static void Card_GetActionsOverridden_Postfix_VeryHigh(Card __instance, State s, ref List<CardAction> __result)
	{
		if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(s, __instance, Trait))
			return;

		foreach (var baseAction in __result)
		{
			foreach (var wrappedAction in ModEntry.Instance.KokoroApi.WrappedActions.GetWrappedCardActionsRecursively(baseAction))
			{
				if (wrappedAction is not AAttack attack)
					continue;
				if (attack.BlastRange <= 0)
					continue;

				attack.OnHitMidrowCondition = AttackOnHitEffectMidrowCondition.OnlyShip;
				attack.OnHitCustomAction = new OnHitAction();
			}
		}
	}

	private sealed class OnHitAction : AttackOnHitCustomAction
	{
		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			c.QueueImmediate(new ASpawn { fromPlayer = false, fromX = OnHitWorldX - c.otherShip.x, thing = new Geode { yAnimation = 0 } });
		}
	}
}