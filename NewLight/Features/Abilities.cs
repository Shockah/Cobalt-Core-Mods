using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using Nanoray.PluginManager;
using Nanoray.Shrike;
using Nanoray.Shrike.Harmony;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class Abilities : IRegisterable
{
	private const CardDestination AbilitiesCardDestination = (CardDestination)2137001;
	
	public const string MOVEMENT_ABILITY = "Movement";
	public const string MELEE_ABILITY = "Melee";
	public const string UTILITY_ABILITY = "Utility";
	public const string SUPER_ABILITY = "Super";

	public static readonly Color AbilityColor = new("b66c9a");
	
	public static ICardTraitEntry AbilityTrait { get; private set; } = null!;

	private static ISpriteEntry AbilityIcon = null!;
	private static ISpriteEntry CooldownIcon = null!;
	private static readonly Dictionary<string, ICardTraitEntry> AbilityTypeTraits = [];
	private static readonly Dictionary<string, string> CardAbilityTypes = [];
	private static readonly Dictionary<string, Dictionary<Upgrade, int>> CooldownPerUpgrade = [];
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		AbilityIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/Ability.png"));
		CooldownIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/Cooldown.png"));
		
		AbilityTrait = helper.Content.Cards.RegisterTrait("Ability", new()
		{
			Icon = (_, card) => card is null || GetAbilityType(card.Key()) is null ? AbilityIcon.Sprite : null,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Ability", "Generic", "Name"]).Localize,
			Tooltips = (state, card) =>
			{
				var realState = MG.inst.g.state ?? state;
				int? cooldown = card is null ? null : GetCooldown(realState, realState.route as Combat ?? DB.fakeCombat, card);
				int? currentCooldown = card is null ? null : GetCurrentCooldown(realState, realState.route as Combat ?? DB.fakeCombat, card);

				List<Tooltip> tooltips = [
					new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::Ability")
					{
						Icon = AbilityIcon.Sprite,
						TitleColor = Colors.cardtrait,
						Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Name"]),
						Description = cooldown is null
							? ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Description", "WithoutCard"])
							: ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Description", "WithCard"], new { Amount = cooldown.Value }),
					}
				];

				if (currentCooldown is not null)
					tooltips.AddRange([
						new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::AbilityCooldown")
						{
							Icon = CooldownIcon.Sprite,
							TitleColor = Colors.cardtrait,
							Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Cooldown", "Name"], new { Amount = currentCooldown.Value }),
							Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Cooldown", "Description"]),
						},
						new TTCard { card = new AbilitiesCard { WithoutActions = true }, showCardTraitTooltips = false },
					]);

				return tooltips;
			}
		});

		{
			var icon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilityMovement.png"));
			AbilityTypeTraits[MOVEMENT_ABILITY] = helper.Content.Cards.RegisterTrait("Ability::Movement", new()
			{
				Icon = (_, _) => icon.Sprite,
				Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Ability", "Type", "Movement", "Name"]).Localize,
				Tooltips = (_, _) => [
					new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::Ability::Movement")
					{
						Icon = icon.Sprite,
						TitleColor = Colors.cardtrait,
						Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Movement", "Name"]),
						Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Movement", "Description"]),
					}
				],
			});
		}
		{
			var icon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilityUtility.png"));
			AbilityTypeTraits[UTILITY_ABILITY] = helper.Content.Cards.RegisterTrait("Ability::Utility", new()
			{
				Icon = (_, _) => icon.Sprite,
				Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Ability", "Type", "Utility", "Name"]).Localize,
				Tooltips = (_, _) => [
					new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::Ability::Utility")
					{
						Icon = icon.Sprite,
						TitleColor = Colors.cardtrait,
						Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Utility", "Name"]),
						Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Utility", "Description"]),
					}
				],
			});
		}
		{
			var icon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilityMelee.png"));
			AbilityTypeTraits[MELEE_ABILITY] = helper.Content.Cards.RegisterTrait("Ability::Melee", new()
			{
				Icon = (_, _) => icon.Sprite,
				Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Ability", "Type", "Melee", "Name"]).Localize,
				Tooltips = (_, _) => [
					new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::Ability::Melee")
					{
						Icon = icon.Sprite,
						TitleColor = Colors.cardtrait,
						Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Melee", "Name"]),
						Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Melee", "Description"]),
					}
				],
			});
		}
		{
			var icon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilitySuper.png"));
			AbilityTypeTraits[SUPER_ABILITY] = helper.Content.Cards.RegisterTrait("Ability::Super", new()
			{
				Icon = (_, _) => icon.Sprite,
				Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Ability", "Type", "Super", "Name"]).Localize,
				Tooltips = (_, _) => [
					new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::Ability::Super")
					{
						Icon = icon.Sprite,
						TitleColor = Colors.cardtrait,
						Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Super", "Name"]),
						Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Type", "Super", "Description"]),
					}
				],
			});
		}

		helper.Content.Cards.OnGetDynamicInnateCardTraitOverrides += (_, args) =>
		{
			if (!IsAbility(args.Card))
				return;

			args.SetOverride(AbilityTrait, true);
			if (GetAbilityType(args.Card.Key()) is { } abilityType && AbilityTypeTraits.TryGetValue(abilityType, out var abilityTypeTrait))
				args.SetOverride(abilityTypeTrait, true);
		};
		
		helper.Events.RegisterAfterArtifactsHook(nameof(Artifact.OnQueueEmptyDuringPlayerTurn), (State state, Combat combat) =>
		{
			if (combat.hand.Count >= 10)
				return;
			if (!combat.Abilities.Any(card => GetCurrentCooldown(state, combat, card) <= 0))
				return;
			if (combat.hand.Any(card => card is AbilitiesCard))
				return;
			
			combat.SendCardToHand(state, new AbilitiesCard());
		});
		
		helper.Events.RegisterAfterArtifactsHook(nameof(Artifact.OnTurnStart), (Combat combat) =>
		{
			var currentCooldown = combat.CurrentCooldown;
			foreach (var card in combat.Abilities)
				currentCooldown[card.uuid] = currentCooldown.GetValueOrDefault(card.uuid) + 1;
		});
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnCombatStart), (State state, Combat combat) =>
		{
			var abilities = combat.Abilities;
			
			for (var i = state.deck.Count - 1; i >= 0; i--)
			{
				var card = state.deck[i];
				if (!helper.Content.Cards.IsCardTraitActive(state, card, AbilityTrait))
					continue;
				state.deck.RemoveAt(i);
				abilities.Add(card);
			}
		}, 1_000_000);
		
		helper.Events.RegisterAfterArtifactsHook(nameof(Artifact.OnPlayerPlayCard), (Card card, State state, Combat combat) =>
		{
			if (!IsAbility(card))
				return;
			
			var abilityPlayOrder = state.AbilityPlayOrder;
			abilityPlayOrder.Remove(card.uuid);
			abilityPlayOrder.Add(card.uuid);
			combat.AbilitiesToKeepReadyOnTurnEnd.Remove(card.uuid);
		});
		
		var declaringType = MethodBase.GetCurrentMethod()!.DeclaringType!;
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(Card.Render)),
			transpiler: new HarmonyMethod(declaringType, nameof(Card_Render_Transpiler))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.PopulateRun)),
			prefix: new HarmonyMethod(declaringType, nameof(State_PopulateRun_Prefix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.ReturnCardsToDeck)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(declaringType, nameof(Combat_ReturnCardsToDeck_Prefix_AlmostFirst)), priority: Priority.First - 1)
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.OnHasCard)),
			postfix: new HarmonyMethod(declaringType, nameof(State_OnHasCard_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.SendCardToDiscard)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(declaringType, nameof(Combat_SendCardToDiscard_Postfix_AlmostLast)), priority: Priority.Last + 1)
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AEndTurn), nameof(AEndTurn.Begin)),
			prefix: new HarmonyMethod(declaringType, nameof(AEndTurn_Begin_Prefix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(CardBrowse), nameof(CardBrowse.GetMergedDeckForDisplay)),
			postfix: new HarmonyMethod(declaringType, nameof(CardBrowse_GetMergedDeckForDisplay_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(CardReward), nameof(CardReward.GetOffering)),
			transpiler: new HarmonyMethod(declaringType, nameof(CardReward_GetOffering_Transpiler))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.FindCardAndDestination)),
			postfix: new HarmonyMethod(declaringType, nameof(State_FindCardAndDestination_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.GetCardListForDestination)),
			prefix: new HarmonyMethod(declaringType, nameof(State_GetCardListForDestination_Prefix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.RemoveCardFromWhereverItIs)),
			postfix: new HarmonyMethod(declaringType, nameof(State_RemoveCardFromWhereverItIs_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.DebugSafeIdCheck)),
			postfix: new HarmonyMethod(declaringType, nameof(State_DebugSafeIdCheck_Postfix))
		);

		helper.Events.OnModLoadPhaseFinished += (_, phase) =>
		{
			if (phase != ModLoadPhase.AfterDbInit)
				return;
			if (!helper.ModRegistry.LoadedMods.ContainsKey("Shockah.UISuite"))
				return;

			var cardPileIndicatorWhenBrowsingType = AccessTools.AllAssemblies()
				.First(a => (a.GetName().Name ?? a.GetName().FullName) == "UISuite")
				.GetType("Shockah.UISuite.CardPileIndicatorWhenBrowsing")!;
			
			ModEntry.Instance.Harmony.Patch(
				original: AccessTools.DeclaredMethod(cardPileIndicatorWhenBrowsingType, "GetCardCurrentPile"),
				postfix: new HarmonyMethod(declaringType, nameof(UISuite_CardPileIndicatorWhenBrowsing_GetCardCurrentPile_Postfix))
			);
			ModEntry.Instance.Harmony.Patch(
				original: AccessTools.DeclaredMethod(cardPileIndicatorWhenBrowsingType, "GetCardDestinationIcon"),
				postfix: new HarmonyMethod(declaringType, nameof(UISuite_CardPileIndicatorWhenBrowsing_GetCardDestinationIcon_Postfix))
			);
			ModEntry.Instance.Harmony.Patch(
				original: AccessTools.DeclaredMethod(cardPileIndicatorWhenBrowsingType, "GetCardDestinationTooltip"),
				postfix: new HarmonyMethod(declaringType, nameof(UISuite_CardPileIndicatorWhenBrowsing_GetCardDestinationTooltip_Postfix))
			);
		};
	}

	public static bool IsAbility(Card card)
		=> IsAbility(card.Key(), card.upgrade);

	public static bool IsAbility(string key, Upgrade upgrade)
	{
		if (CardAbilityTypes.ContainsKey(key))
			return true;
		if (CooldownPerUpgrade.TryGetValue(key, out var perUpgrade) && perUpgrade.GetValueOrDefault(upgrade) > 0)
			return true;
		return false;
	}

	public static void SetAbilityType(string key, string? value)
	{
		if (value is null)
			CardAbilityTypes.Remove(key);
		else
			CardAbilityTypes[key] = value;
	}

	public static string? GetAbilityType(string key)
		=> CardAbilityTypes.GetValueOrDefault(key);
	
	public static void SetBaseCooldown(string key, int value)
	{
		SetBaseCooldown(key, Upgrade.None, value);
		SetBaseCooldown(key, Upgrade.A, value);
		SetBaseCooldown(key, Upgrade.B, value);
	}
	
	public static void SetBaseCooldown(string key, Upgrade upgrade, int value)
	{
		ref var perUpgrade = ref CollectionsMarshal.GetValueRefOrAddDefault(CooldownPerUpgrade, key, out var perUpgradeExists);
		if (!perUpgradeExists)
			perUpgrade = [];
		perUpgrade![upgrade] = value;
	}

	public static int GetBaseCooldown(Card card)
		=> GetBaseCooldown(card.Key(), card.upgrade);

	public static int GetBaseCooldown(string key, Upgrade upgrade)
		=> CooldownPerUpgrade.TryGetValue(key, out var perUpgrade) ? perUpgrade.GetValueOrDefault(upgrade) : 0;

	public static int GetCooldown(State state, Combat combat, Card card)
	{
		var cost = GetBaseCooldown(card);
		
		// foreach (var hook in Instance)
		// 	hook.ModifySpecialAmmoCost(state, combat, card, ref cost);

		return cost;
	}

	public static int GetCurrentCooldown(State state, Combat combat, Card card)
		=> Math.Max(GetCooldown(state, combat, card) - combat.CurrentCooldown.GetValueOrDefault(card.uuid), 0);

	public static void SetCurrentCooldown(State state, Combat combat, Card card, int value)
	{
		var cooldown = GetCooldown(state, combat, card);
		combat.CurrentCooldown[card.uuid] = cooldown - value;
	}
	
	[SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
	private static IEnumerable<CodeInstruction> Card_Render_Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase originalMethod)
	{
		try
		{
			return new SequenceBlockMatcher<CodeInstruction>(instructions)
				.Find([
					ILMatches.Ldloc<Vec>(originalMethod).GetLocalIndex(out var positionLocalIndex),
					ILMatches.Ldarg(0),
					ILMatches.Ldarg(1),
					ILMatches.Call(nameof(Card.GetShakeOffset)),
					ILMatches.Call("op_Addition"),
					ILMatches.Stloc<Vec>(originalMethod),
				])
				.Find([
					ILMatches.Ldarg(0),
					ILMatches.Isinst<YellowCardTrash>(),
					ILMatches.Brtrue.GetBranchTarget(out var pastCostRenderingLabel),
				])
				.PointerMatcher(pastCostRenderingLabel)
				.ExtractLabels(out var labels)
				.Insert(SequenceMatcherPastBoundsDirection.Before, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_0).WithLabels(labels),
					new CodeInstruction(OpCodes.Ldarg_1),
					new CodeInstruction(OpCodes.Ldarg_3),
					new CodeInstruction(OpCodes.Ldloc, positionLocalIndex.Value),
					new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_Render_Transpiler_RenderCooldown))),
				])
				.AllElements();
		}
		catch (Exception ex)
		{
			ModEntry.Instance.Logger.LogError("Could not patch method {DeclaringType}::{Method} - {Mod} probably won't work.\nReason: {Exception}", originalMethod.DeclaringType, originalMethod, ModEntry.Instance.Package.Manifest.GetDisplayName(@long: false), ex);
			return instructions;
		}
	}

	private static void Card_Render_Transpiler_RenderCooldown(Card card, G g, State? fakeState, Vec position)
	{
		const int pipWidth = 2;
		const int pipHeight = 3;
		const int separatorWidth = 1;
		const int borderWidth = 1;
		
		var state = MG.inst.g.state ?? fakeState ?? g.state;
		var maxCooldown = GetCooldown(state, (state.route as Combat) ?? DB.fakeCombat, card);
		if (maxCooldown <= 0)
			return;
		var currentCooldown = GetCurrentCooldown(state, (state.route as Combat) ?? DB.fakeCombat, card);
		if (currentCooldown == maxCooldown)
			currentCooldown = 0;

		var fullBarWidth = pipWidth * maxCooldown + (maxCooldown - 1) * separatorWidth + borderWidth * 2;
		var fullBarRect = new Rect(
			position.x + 57 - fullBarWidth,
			position.y + 16,
			fullBarWidth,
			pipHeight + borderWidth * 2
		);
		
		Draw.Rect(fullBarRect.x, fullBarRect.y, fullBarRect.w, fullBarRect.h, Colors.black);
		for (var i = 0; i < maxCooldown; i++)
		{
			var pipRect = new Rect(fullBarRect.x2 - borderWidth - pipWidth - i * (pipWidth + separatorWidth), fullBarRect.y + borderWidth, pipWidth, pipHeight);
			var isPipFilled = IsPipFilled(i, currentCooldown, maxCooldown);
			Draw.Rect(pipRect.x, pipRect.y, pipRect.w, pipRect.h, GetPipColor(isPipFilled));
			
			if (i != 0)
			{
				var isPreviousPipFilled = IsPipFilled(i - 1, currentCooldown, maxCooldown);
				Draw.Rect(pipRect.x2, pipRect.y, separatorWidth, pipRect.h, GetSeparatorColor(isPreviousPipFilled, isPipFilled, i, maxCooldown));
			}
		}
		
		static bool IsPipFilled(int pipIndex, int currentCooldown, int maxCooldown)
			=> pipIndex < (maxCooldown - currentCooldown);

		static Color GetPipColor(bool isPipFilled)
			=> Color.Lerp(AbilityColor, Colors.black, isPipFilled ? 0 : 0.75);

		static Color GetSeparatorColor(bool previousFilled, bool currentFilled, int pipIndex, int maxCooldown)
		{
			if (!previousFilled && !currentFilled)
				pipIndex = maxCooldown - pipIndex;
			if (previousFilled != currentFilled || pipIndex % 5 == 0)
				return Colors.black;
			return Color.Lerp(AbilityColor, Colors.black, previousFilled ? 0.4 : 0.8);
		}
	}

	private static void State_PopulateRun_Prefix(State __instance)
		=> __instance.AbilityPlayOrder.Clear();

	private static void Combat_ReturnCardsToDeck_Prefix_AlmostFirst(Combat __instance, State state)
	{
		foreach (var card in __instance.Abilities)
			state.SendCardToDeck(card);
		__instance.Abilities.Clear();
	}

	private static void State_OnHasCard_Postfix(State __instance, Card card)
	{
		if (!IsAbility(card))
			return;

		var abilityPlayOrder = __instance.AbilityPlayOrder;
		if (!abilityPlayOrder.Contains(card.uuid))
			abilityPlayOrder.Add(card.uuid);
		
		if (!__instance.EnumerateAllArtifacts().Any(a => a is OrbsOfPowerArtifact))
			__instance.GetCurrentQueue().Queue(new AAddArtifact { artifact = new OrbsOfPowerArtifact() });
	}

	private static void Combat_SendCardToDiscard_Postfix_AlmostLast(Combat __instance, State s, Card card)
	{
		if (!IsAbility(card))
			return;

		s.RemoveCardFromWhereverItIs(card.uuid);
		__instance.Abilities.Add(card);
		__instance.CurrentCooldown[card.uuid] = 0;
		__instance.AbilitiesToKeepReadyOnTurnEnd.Remove(card.uuid);
	}

	private static void AEndTurn_Begin_Prefix(State s, Combat c)
	{
		if (c.cardActions.Any(a => a is AEndTurn))
			return;

		for (var i = c.hand.Count - 1; i >= 0; i--)
		{
			var card = c.hand[i];
			if (!IsAbility(card))
				continue;
			if (!c.AbilitiesToKeepReadyOnTurnEnd.Remove(card.uuid))
				continue;
			
			card.ExhaustFX();
			s.RemoveCardFromWhereverItIs(card.uuid);
			c.Abilities.Add(card);
		}
	}

	private static void CardBrowse_GetMergedDeckForDisplay_Postfix(G g, bool includeTemporaryCards, ref List<Card> __result)
	{
		if (g.state.route is not Combat combat)
			return;
		__result.AddRange(combat.Abilities.Where(card => includeTemporaryCards || CardBrowse.IsNotTemporary(card)));
	}
	
	[SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
	private static IEnumerable<CodeInstruction> CardReward_GetOffering_Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase originalMethod)
	{
		try
		{
			return new SequenceBlockMatcher<CodeInstruction>(instructions)
				.Find([
					ILMatches.AnyLdloc,
					ILMatches.Ldarg(2),
					ILMatches.Stloc<Deck?>(originalMethod).GetLocalIndex(out var deckLocalIndex),
					ILMatches.Ldloca<Deck?>(originalMethod),
					ILMatches.Call("get_HasValue"),
				])
				.Find(ILMatches.Ldsfld(nameof(DB.releasedCards)))
				.Find(ILMatches.Stloc<List<Card>>(originalMethod))
				.Insert(SequenceMatcherPastBoundsDirection.Before, SequenceMatcherInsertionResultingBounds.IncludingInsertion, [
					new CodeInstruction(OpCodes.Ldarg_0),
					new CodeInstruction(OpCodes.Ldloc, deckLocalIndex.Value),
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

	private static List<Card> CardReward_GetOffering_Transpiler_ModifyValidCards(List<Card> validCards, State state, Deck? deck)
	{
		if (deck != ModEntry.Instance.GuardianDeck.Deck)
			return validCards;

		var possibleAbilitiesEnumerable = state.GetAllCards();
		if (state.route is Combat combat)
			possibleAbilitiesEnumerable = possibleAbilitiesEnumerable.Concat(combat.Abilities);

		var ownedAbilityTypes = possibleAbilitiesEnumerable
			.Select(card => GetAbilityType(card.Key()))
			.WhereNotNull()
			.ToHashSet();

		validCards
			.RemoveAll(card =>
			{
				var abilityType = GetAbilityType(card.Key());
				return abilityType is not null && ownedAbilityTypes.Contains(abilityType);
			});
		
		return validCards;
	}

	private static void State_FindCardAndDestination_Postfix(State __instance, int uuid, ref (Card Card, CardDestination Destination, List<Card> Cards)? __result)
	{
		if (__result is not null)
			return;
		if (__instance.route is not Combat combat)
			return;

		var abilities = combat.Abilities;
		foreach (var card in abilities)
		{
			if (card.uuid != uuid)
				continue;

			__result = (card, AbilitiesCardDestination, abilities);
			return;
		}
	}

	private static bool State_GetCardListForDestination_Prefix(Combat combat, CardDestination destination, ref List<Card> __result)
	{
		if (destination != AbilitiesCardDestination)
			return true;

		__result = combat.Abilities;
		return false;
	}

	private static void State_RemoveCardFromWhereverItIs_Postfix(State __instance, int uuid)
	{
		if (__instance.route is not Combat combat)
			return;
		
		var abilities = combat.Abilities;
		for (var i = 0; i < abilities.Count; i++)
		{
			if (abilities[i].uuid != uuid)
				continue;
			abilities.RemoveAt(i);
			break;
		}
	}

	private static void State_DebugSafeIdCheck_Postfix(State __instance)
	{
		if (__instance.route is not Combat combat)
			return;
		
		foreach (var card in combat.Abilities)
			if (!__instance.allIds.Add(card.uuid))
				throw new Exception($"Hey! Duplicate card id! {card.uuid}");
	}

	private static void UISuite_CardPileIndicatorWhenBrowsing_GetCardCurrentPile_Postfix(Combat? combat, Card card, ref CardDestination? __result)
	{
		if (__result is not null)
			return;
		if (combat is null)
			return;
		if (!combat.Abilities.Contains(card))
			return;
		__result = AbilitiesCardDestination;
	}

	private static void UISuite_CardPileIndicatorWhenBrowsing_GetCardDestinationIcon_Postfix(CardDestination? destination, ref Spr? __result)
	{
		if (__result is not null)
			return;
		if (destination != AbilitiesCardDestination)
			return;
		__result = AbilityIcon.Sprite;
	}

	private static void UISuite_CardPileIndicatorWhenBrowsing_GetCardDestinationTooltip_Postfix(CardDestination? destination, ref Tooltip? __result)
	{
		if (__result is not null)
			return;
		if (destination != AbilitiesCardDestination)
			return;
		
		__result = new GlossaryTooltip($"{ModEntry.Instance.Package.Manifest.UniqueName}::CurrentPile::AbilityPile")
		{
			Icon = AbilityIcon.Sprite,
			TitleColor = Colors.keyword,
			Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "UISuitePile", "Title"]),
			Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "UISuitePile", "Description"]),
		};
	}
}

internal static class AbilitiesExt
{
	extension(State state)
	{
		public List<int> AbilityPlayOrder
			=> ModEntry.Instance.Helper.ModData.ObtainModData<List<int>>(state, "AbilityPlayOrder");
	}
	
	extension(Combat combat)
	{
		public List<Card> Abilities
			=> ModEntry.Instance.Helper.ModData.ObtainModData<List<Card>>(combat, "Abilities");
		
		public Dictionary<int, int> CurrentCooldown
			=> ModEntry.Instance.Helper.ModData.ObtainModData<Dictionary<int, int>>(combat, "CurrentCooldown");
		
		public HashSet<int> AbilitiesToKeepReadyOnTurnEnd
			=> ModEntry.Instance.Helper.ModData.ObtainModData<HashSet<int>>(combat, "AbilitiesToKeepReadyOnTurnEnd");
	}
}