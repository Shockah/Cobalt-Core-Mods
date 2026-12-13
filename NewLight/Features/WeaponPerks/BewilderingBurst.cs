using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

internal sealed class BewilderingBurstWeaponPerk : IRegisterable
{
	public static ICardTraitEntry Trait { get; private set; } = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		var icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/WeaponPerks/BewilderingBurst.png"));
		var primedIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/WeaponPerks/BewilderingBurstPrimed.png"));
		
		Trait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("BewilderingBurst", new()
		{
			Icon = (state, card) => card is not null && (MG.inst.g.state ?? state).route is Combat combat && combat.BewilderingBurstPrimed.Contains(card.uuid) ? primedIcon.Sprite : icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "WeaponPerk", "BewilderingBurst", "Name"]).Localize,
			Tooltips = (_, _) =>
			[
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::BewilderingBurst")
				{
					Icon = icon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "BewilderingBurst", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "BewilderingBurst", "Description"]),
				},
				new TTGlossary("action.stun"),
			]
		});

		LegendaryWeaponCard.WeaponPerkConditions[Trait.UniqueName] = _ => true;
		LegendaryWeaponCard.WeaponPerkElementAssignments[Trait.UniqueName] = WeaponElement.Kinetic;
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(Card.GetActionsOverridden)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_GetActionsOverridden_Postfix_VeryHigh)), priority: Priority.VeryHigh)
		);
	}

	private static void Card_GetActionsOverridden_Postfix_VeryHigh(Card __instance, State s, Combat c, ref List<CardAction> __result)
	{
		if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(s, __instance, Trait))
			return;

		if (c.BewilderingBurstPrimed.Contains(__instance.uuid))
		{
			foreach (var baseAction in __result)
			{
				foreach (var wrappedAction in ModEntry.Instance.KokoroApi.WrappedActions.GetWrappedCardActionsRecursively(baseAction))
				{
					if (wrappedAction is not AAttack attack)
						continue;

					attack.stunEnemy = true;
				}
			}

			__result.Add(ModEntry.Instance.KokoroApi.HiddenActions.MakeAction(new UnprimeAction { CardId = __instance.uuid }).AsCardAction);
		}
		else
		{
			__result.Add(
				ModEntry.Instance.KokoroApi.HiddenActions.MakeAction(
					ModEntry.Instance.KokoroApi.OnDiscard.MakeAction(
						new PrimeAction { CardId = __instance.uuid }
					).AsCardAction
				).AsCardAction
			);
			__result.Add(
				ModEntry.Instance.KokoroApi.HiddenActions.MakeAction(
					ModEntry.Instance.KokoroApi.OnTurnEnd.MakeAction(
						new PrimeAction { CardId = __instance.uuid }
					).AsCardAction
				).AsCardAction
			);
		}
	}

	private sealed class PrimeAction : CardAction
	{
		public required int CardId;

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			timer = 0;
			c.BewilderingBurstPrimed.Add(CardId);
		}
	}

	private sealed class UnprimeAction : CardAction
	{
		public required int CardId;

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			timer = 0;
			c.BewilderingBurstPrimed.Remove(CardId);
		}
	}
}

file static class HeadstoneWeaponPerkExt
{
	extension(Combat combat)
	{
		public HashSet<int> BewilderingBurstPrimed
			=> ModEntry.Instance.Helper.ModData.ObtainModData<HashSet<int>>(combat, "BewilderingBurstPrimed");
	}
}