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
	private sealed class AbilityType
	{
		public ISpriteEntry BaseIcon = null!;
		public readonly Dictionary<int, Spr> Icons = [];
		public Func<State, Card?, string> TooltipTitleFunction = null!;
		public Func<State, Card?, int?, string> TooltipDescriptionFunction = null!;
	}
	
	public const string MOVEMENT_ABILITY = "Movement";
	public const string MELEE_ABILITY = "Melee";
	public const string UTILITY_ABILITY = "Utility";
	public const string SUPER_ABILITY = "Super";
	
	public static ICardTraitEntry AbilityTrait { get; private set; } = null!;
	public static ICardTraitEntry CooldownTrait { get; private set; } = null!;

	private static ISpriteEntry BaseCooldownIcon = null!;
	private static AbilityType GenericAbilityType = null!;
	private static readonly Dictionary<string, AbilityType> AbilityTypes = [];
	private static readonly Dictionary<int, Spr> CooldownIcons = [];
	private static readonly Dictionary<string, string> CardAbilityTypes = [];
	private static readonly Dictionary<string, Dictionary<Upgrade, int>> CooldownPerUpgrade = [];
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		BaseCooldownIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/Cooldown.png"));

		GenericAbilityType = new()
		{
			BaseIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/Ability.png")),
			TooltipTitleFunction = (_, _) => ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Generic", "Name"]),
			TooltipDescriptionFunction = (_, _, cooldown) => cooldown is null
				? ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Generic", "Description", "WithoutCard"])
				: ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Generic", "Description", "WithCard"], new { Amount = cooldown.Value }),
		};
		AbilityTypes[MOVEMENT_ABILITY] = new()
		{
			BaseIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilityMovement.png")),
			TooltipTitleFunction = (_, _) => ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Movement", "Name"]),
			TooltipDescriptionFunction = (_, _, cooldown) => cooldown is null
				? ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Movement", "Description", "WithoutCard"])
				: ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Movement", "Description", "WithCard"], new { Amount = cooldown.Value }),
		};
		AbilityTypes[MELEE_ABILITY] = new()
		{
			BaseIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilityMelee.png")),
			TooltipTitleFunction = (_, _) => ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Melee", "Name"]),
			TooltipDescriptionFunction = (_, _, cooldown) => cooldown is null
				? ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Melee", "Description", "WithoutCard"])
				: ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Melee", "Description", "WithCard"], new { Amount = cooldown.Value }),
		};
		AbilityTypes[UTILITY_ABILITY] = new()
		{
			BaseIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilityUtility.png")),
			TooltipTitleFunction = (_, _) => ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Utility", "Name"]),
			TooltipDescriptionFunction = (_, _, cooldown) => cooldown is null
				? ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Utility", "Description", "WithoutCard"])
				: ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Utility", "Description", "WithCard"], new { Amount = cooldown.Value }),
		};
		AbilityTypes[SUPER_ABILITY] = new()
		{
			BaseIcon = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardTraits/AbilitySuper.png")),
			TooltipTitleFunction = (_, _) => ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Super", "Name"]),
			TooltipDescriptionFunction = (_, _, cooldown) => cooldown is null
				? ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Super", "Description", "WithoutCard"])
				: ModEntry.Instance.Localizations.Localize(["CardTrait", "Ability", "Super", "Description", "WithCard"], new { Amount = cooldown.Value }),
		};
		
		CooldownTrait = helper.Content.Cards.RegisterTrait("Cooldown", new()
		{
			Icon = (state, card) =>
			{
				var realState = MG.inst.g.state ?? state;
				return ObtainCooldownIcon(card is null ? 10 : GetCurrentCooldown(realState, realState.route as Combat ?? DB.fakeCombat, card));
			},
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Cooldown", "Name"]).Localize,
			Tooltips = (state, card) =>
			{
				var realState = MG.inst.g.state ?? state;
				int? cooldown = card is null ? null : GetCurrentCooldown(realState, realState.route as Combat ?? DB.fakeCombat, card);
				var description = cooldown is null
					? ModEntry.Instance.Localizations.Localize(["CardTrait", "Cooldown", "Description", "WithoutCard"])
					: ModEntry.Instance.Localizations.Localize(["CardTrait", "Cooldown", "Description", "WithCard"], new { Amount = cooldown.Value });

				return [
					new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::Cooldown")
					{
						Icon = ObtainCooldownIcon(cooldown ?? 10),
						TitleColor = Colors.cardtrait,
						Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "Cooldown", "Name"]),
						Description = description,
					}
				];
			}
		});
		AbilityTrait = helper.Content.Cards.RegisterTrait("Ability", new()
		{
			Icon = (state, card) =>
			{
				var realState = MG.inst.g.state ?? state;
				var abilityType = card is null ? null : GetAbilityType(card.Key());
				return ObtainAbilityIcon(abilityType, card is null ? 10 : GetCooldown(realState, realState.route as Combat ?? DB.fakeCombat, card));
			},
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "Ability", "Generic", "Name"]).Localize,
			Tooltips = (state, card) =>
			{
				var realState = MG.inst.g.state ?? state;
				int? cooldown = card is null ? null : GetCooldown(realState, realState.route as Combat ?? DB.fakeCombat, card);
				var abilityType = card is null ? null : GetAbilityType(card.Key());
				var abilityTypeData = abilityType is null ? GenericAbilityType : AbilityTypes.GetValueOrDefault(abilityType, GenericAbilityType);

				return [
					new GlossaryTooltip($"cardtrait.{package.Manifest.UniqueName}::Ability")
					{
						Icon = ObtainAbilityIcon(abilityType, cooldown ?? 10),
						TitleColor = Colors.cardtrait,
						Title = abilityTypeData.TooltipTitleFunction(state, card),
						Description = abilityTypeData.TooltipDescriptionFunction(state, card, cooldown),
					}
				];
			}
		});

		helper.Content.Cards.OnGetDynamicInnateCardTraitOverrides += (_, args) =>
		{
			var state = MG.inst.g.state ?? args.State;
			var combat = state.route as Combat ?? DB.fakeCombat;
			
			if (GetCooldown(state, combat, args.Card) <= 0)
				return;

			args.SetOverride(AbilityTrait, true);

			if (!combat.Abilities.Contains(args.Card))
				return;
			if (GetCurrentCooldown(state, combat, args.Card) <= 0)
				return;

			args.SetOverride(CooldownTrait, true);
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
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.PopulateRun)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(State_PopulateRun_Prefix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.ReturnCardsToDeck)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_ReturnCardsToDeck_Prefix_AlmostFirst)), priority: Priority.First - 1)
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.OnHasCard)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(State_OnHasCard_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.SendCardToDiscard)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_SendCardToDiscard_Postfix_AlmostLast)), priority: Priority.Last + 1)
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(CardBrowse), nameof(CardBrowse.GetMergedDeckForDisplay)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(CardBrowse_GetMergedDeckForDisplay_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(State), nameof(State.RemoveCardFromWhereverItIs)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(State_RemoveCardFromWhereverItIs_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(CardReward), nameof(CardReward.GetOffering)),
			transpiler: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(CardReward_GetOffering_Transpiler))
		);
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

	public static void HandleRecentAbility(State state, Card card, bool onlyIfNotPresentYet = false)
	{
		var abilityPlayOrder = state.AbilityPlayOrder;
		if (onlyIfNotPresentYet && abilityPlayOrder.Contains(card.uuid))
			return;
		if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(state, card, AbilityTrait))
			return;
		
		abilityPlayOrder.Remove(card.uuid);
		abilityPlayOrder.Add(card.uuid);
		
		if (!state.EnumerateAllArtifacts().Any(a => a is OrbsOfPowerArtifact))
			state.GetCurrentQueue().Queue(new AAddArtifact { artifact = new OrbsOfPowerArtifact() });
	}

	private static Spr ObtainAbilityIcon(string? abilityType, int amount)
	{
		var abilityTypeData = abilityType is null ? GenericAbilityType : AbilityTypes.GetValueOrDefault(abilityType, GenericAbilityType);
		
		amount = Math.Clamp(amount, 0, 10);
		if (abilityTypeData.Icons.TryGetValue(amount, out var icon))
			return icon;

		icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite($"Ability::{(abilityTypeData == GenericAbilityType ? "Generic" : abilityType)}::Amount{amount}", () =>
		{
			var baseIcon = SpriteLoader.Get(abilityTypeData.BaseIcon.Sprite)!;
			return TextureUtils.CreateTexture(new(baseIcon.Width, baseIcon.Height)
			{
				Actions = _ =>
				{
					Draw.Sprite(baseIcon, 0, 0);
					CardTraitAmountRenderingStyle.Dots.DrawCardTraitAmount(new(0, 0, baseIcon.Width, baseIcon.Height), amount);
				},
			});
		}).Sprite;

		abilityTypeData.Icons[amount] = icon;
		return icon;
	}

	private static Spr ObtainCooldownIcon(int amount)
	{
		amount = Math.Clamp(amount, 0, 10);
		if (CooldownIcons.TryGetValue(amount, out var icon))
			return icon;

		icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite($"Cooldown{amount}", () =>
		{
			var baseIcon = SpriteLoader.Get(BaseCooldownIcon.Sprite)!;
			return TextureUtils.CreateTexture(new(baseIcon.Width, baseIcon.Height)
			{
				Actions = _ =>
				{
					Draw.Sprite(baseIcon, 0, 0);
					CardTraitAmountRenderingStyle.Dots.DrawCardTraitAmount(new(0, 0, baseIcon.Width, baseIcon.Height), amount);
				},
			});
		}).Sprite;

		CooldownIcons[amount] = icon;
		return icon;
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
		=> HandleRecentAbility(__instance, card, onlyIfNotPresentYet: true);

	private static void Combat_SendCardToDiscard_Postfix_AlmostLast(Combat __instance, State s, Card card)
	{
		var cooldown = GetCooldown(s, __instance, card);
		if (cooldown <= 0)
			return;

		s.RemoveCardFromWhereverItIs(card.uuid);
		__instance.Abilities.Add(card);
		__instance.CurrentCooldown[card.uuid] = 0;
	}

	private static void CardBrowse_GetMergedDeckForDisplay_Postfix(G g, bool includeTemporaryCards, ref List<Card> __result)
	{
		if (g.state.route is not Combat combat)
			return;
		__result.AddRange(combat.Abilities.Where(card => includeTemporaryCards || CardBrowse.IsNotTemporary(card)));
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
	}
}