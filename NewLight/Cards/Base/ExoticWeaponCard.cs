using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using FSPRO;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using Nanoray.PluginManager;
using Nanoray.Shrike;
using Nanoray.Shrike.Harmony;
using Nickel;

namespace Shockah.NewLight;

file static class ExoticWeaponCardExt
{
	extension(ACardSelect action)
	{
		public Deck? FilterDeck
		{
			get => ModEntry.Instance.Helper.ModData.GetOptionalModData<Deck>(action, "FilterDeck");
			set => ModEntry.Instance.Helper.ModData.SetOptionalModData(action, "FilterDeck", value);
		}
	}
	
	extension(CardBrowse route)
	{
		public Deck? FilterDeck
		{
			get => ModEntry.Instance.Helper.ModData.GetOptionalModData<Deck>(route, "FilterDeck");
			set => ModEntry.Instance.Helper.ModData.SetOptionalModData(route, "FilterDeck", value);
		}
	}
}

internal abstract class ExoticWeaponCard : WeaponCard, IRegisterable
{
	public const Rarity RARITY = Rarity.rare;
	
	public static ICardTraitEntry ExoticTrait { get; private set; } = null!;
	
	public new static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		var traitIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/Exotic.png"));
		
		ExoticTrait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("Exotic", new()
		{
			Icon = (_, _) => traitIcon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Exotic", "Name"]).Localize,
			Tooltips = (_, _) =>
			[
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::Exotic")
				{
					Icon = traitIcon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Exotic", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "Exotic", "Description"]),
				}
			]
		});
		
		helper.Content.Cards.OnGetDynamicInnateCardTraitOverrides += (_, args) =>
		{
			if (args.Card is not ExoticWeaponCard)
				return;
			args.SetOverride(ExoticTrait, true);
		};
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(CardReward), nameof(CardReward.GetOffering)),
			transpiler: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(CardReward_GetOffering_Transpiler))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AEnvironmentTurn), nameof(AEnvironmentTurn.Begin)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AEnvironmentTurn_Begin_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(ACardSelect), nameof(ACardSelect.BeginWithRoute)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(ACardSelect_BeginWithRoute_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(CardBrowse), nameof(CardBrowse.GetCardList)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(CardBrowse_GetCardList_Postfix))
		);
	}
	
	[SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
	private static IEnumerable<CodeInstruction> CardReward_GetOffering_Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase originalMethod)
	{
		try
		{
			return new SequenceBlockMatcher<CodeInstruction>(instructions)
				.Find(ILMatches.Ldsfld(nameof(DB.releasedCards)))
				.Find(ILMatches.Stloc<List<Card>>(originalMethod))
				.Insert(SequenceMatcherPastBoundsDirection.Before, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_0),
					new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(CardReward_GetOffering_Transpiler_ModifyValidCards))),
				])
				.AllElements();
		}
		catch (Exception ex)
		{
			ModEntry.Instance.Logger.LogError("Could not patch method {DeclaringType}::{Method} - {Mod} probably won't work.\nReason: {Exception}", originalMethod.DeclaringType, originalMethod, ModEntry.Instance.Package.Manifest.GetDisplayName(@long: false), ex);
			return instructions;
		}
	}

	private static List<Card> CardReward_GetOffering_Transpiler_ModifyValidCards(List<Card> validCards, State state)
	{
		var ownedExoticWeapons = state.GetAllCards()
			.Where(card => card is ExoticWeaponCard)
			.Select(card => card.Key())
			.ToHashSet();

		validCards
			.RemoveAll(card => ownedExoticWeapons.Contains(card.Key()));
		
		return validCards;
	}
	
	private static void ACardSelect_BeginWithRoute_Postfix(ACardSelect __instance, ref Route? __result)
	{
		if (__result is not CardBrowse route)
			return;
		route.FilterDeck = __instance.FilterDeck;
	}

	private static void CardBrowse_GetCardList_Postfix(CardBrowse __instance, ref List<Card> __result)
	{
		if (__instance.FilterDeck is not { } filterDeck)
			return;

		for (var i = __result.Count - 1; i >= 0; i--)
			if (__result[i].GetMeta().deck != filterDeck)
				__result.RemoveAt(i);
	}

	private static void AEnvironmentTurn_Begin_Postfix(State s, Combat c)
	{
		if (c.turn >= 1)
			return;

		var exotics = s.GetAllCards()
			.OfType<ExoticWeaponCard>()
			.ToList();

		if (exotics.Count <= 1)
			return;
		
		c.QueueImmediate([
			new ADelay(),
			new ACardSelect
			{
				browseSource = CardBrowse.Source.Deck,
				FilterDeck = ModEntry.Instance.GuardianDeck.Deck,
				filterOutTheseRarities = [LegendaryWeaponCard.RARITY, GuardianCard.RARITY],
				browseAction = new ChooseExoticAction(),
			},
		]);
	}

	private sealed class ChooseExoticAction : CardAction
	{
		public override string GetCardSelectText(State s)
			=> ModEntry.Instance.Localizations.Localize(["CardTrait", "Exotic", "CardSelectText"]);
		
		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			if (selectedCard is null)
			{
				timer = 0;
				return;
			}
			
			var exotics = s.GetAllCards()
				.OfType<ExoticWeaponCard>()
				.ToList();

			for (var i = exotics.Count - 1; i >= 0; i--)
			{
				var exotic = exotics[i];
				if (exotic.uuid == selectedCard.uuid)
					continue;
				
				exotic.ExhaustFX();
				s.RemoveCardFromWhereverItIs(exotic.uuid);
				c.SendCardToExhaust(s, exotic);
				Audio.Play(Event.CardHandling);
			}
		}
	}
}