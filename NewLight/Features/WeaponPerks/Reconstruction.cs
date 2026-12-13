using System.Collections.Generic;
using System.Reflection;
using FSPRO;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

internal sealed class ReconstructionWeaponPerk : IRegisterable
{
	public static ICardTraitEntry Trait { get; private set; } = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		var icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/WeaponPerks/Reconstruction.png"));
		
		Trait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("Reconstruction", new()
		{
			Icon = (_, _) => icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "WeaponPerk", "Reconstruction", "Name"]).Localize,
			Tooltips = (_, _) =>
			[
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::Reconstruction")
				{
					Icon = icon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "Reconstruction", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "Reconstruction", "Description"]),
				},
				new TTGlossary("cardtrait.discount", 1),
			]
		});

		LegendaryWeaponCard.WeaponPerkConditions[Trait.UniqueName] = weapon => weapon is not WeaponCard.IEnergyFree;
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(Card.GetActionsOverridden)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_GetActionsOverridden_Postfix_VeryHigh)), priority: Priority.VeryHigh)
		);
	}

	private static void Card_GetActionsOverridden_Postfix_VeryHigh(Card __instance, State s, ref List<CardAction> __result)
	{
		if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(s, __instance, Trait))
			return;

		__result.Add(
			ModEntry.Instance.KokoroApi.HiddenActions.MakeAction(
				ModEntry.Instance.KokoroApi.OnDiscard.MakeAction(
					new DiscountAction { CardId = __instance.uuid }
				).AsCardAction
			).AsCardAction
		);
		__result.Add(
			ModEntry.Instance.KokoroApi.HiddenActions.MakeAction(
				ModEntry.Instance.KokoroApi.OnTurnEnd.MakeAction(
					new DiscountAction { CardId = __instance.uuid }
				).AsCardAction
			).AsCardAction
		);
	}

	private sealed class DiscountAction : CardAction
	{
		public required int CardId;

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			if (s.FindCard(CardId) is not { } card)
			{
				timer = 0;
				return;
			}

			card.discount--;
			Audio.Play(Event.Status_PowerUp);
		}
	}
}