using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Kokoro;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class GlacialQuakeCard : GuardianCard, IRegisterable
{
	public static IStatusEntry Status { get; private set; } = null!;
	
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "GlacialQuake", "Name"]).Localize,
		});
		
		Status = ModEntry.Instance.Helper.Content.Statuses.RegisterStatus("Quake", new()
		{
			Definition = new()
			{
				icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Statuses/Quake.png")).Sprite,
				color = new("4D87FF"),
				isGood = true,
				affectedByTimestop = true,
			},
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "GlacialQuake", "Status", "Name"]).Localize,
			Description = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "GlacialQuake", "Status", "Description"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.SUPER_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, 12);
		
		SlamCard.Register(package, helper);
		StrikeCard.Register(package, helper);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Geode), nameof(Geode.GetActionsOnDestroyed)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Geode_GetActionsOnDestroyed_Postfix))
		);
		
		ModEntry.Instance.KokoroApi.StatusLogic.RegisterHook(new StatusLogicHook());
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 0, exhaust = true, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "GlacialQuake", "Description", upgrade.ToString()]) };

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new AStatus { targetPlayer = true, status = Status.Status, statusAmount = 99 },
				new AAddCard { destination = CardDestination.Hand, card = new SlamCard() },
				new AAddCard { destination = CardDestination.Hand, card = new StrikeCard() },
			],
			Upgrade.A => [
				new AStatus { targetPlayer = true, status = Status.Status, statusAmount = 2 },
				new AAddCard { destination = CardDestination.Hand, card = new SlamCard { upgrade = Upgrade.A } },
				new AAddCard { destination = CardDestination.Hand, card = new StrikeCard { upgrade = Upgrade.A } },
			],
			_ => [
				new AStatus { targetPlayer = true, status = Status.Status, statusAmount = 2 },
				new AAddCard { destination = CardDestination.Hand, card = new SlamCard() },
				new AAddCard { destination = CardDestination.Hand, card = new StrikeCard() },
			],
		};

	private static void Geode_GetActionsOnDestroyed_Postfix(Geode __instance, State s, Combat c, ref List<CardAction>? __result)
	{
		HandleShip(s.ship, ref __result);
		HandleShip(c.otherShip, ref __result);
		
		void HandleShip(Ship ship, ref List<CardAction>? __result)
		{
			if (ship.Get(Status.Status) <= 0)
				return;

			__result ??= [];
			__result.Add(new AAttack { fromDroneX = __instance.x, damage = 1, targetPlayer = !ship.isPlayerShip, fast = true, AllowFromEmptyMidrow = true });
		}
	}
	
	private sealed class StatusLogicHook : IKokoroApi.IV2.IStatusLogicApi.IHook
	{
		private readonly FrozenSet<Status> StatusesToCallTurnTriggerHooksFor = new[] { Status.Status }.ToFrozenSet();
		
		public IReadOnlySet<Status> GetStatusesToCallTurnTriggerHooksFor(IKokoroApi.IV2.IStatusLogicApi.IHook.IGetStatusesToCallTurnTriggerHooksForArgs args)
			=> StatusesToCallTurnTriggerHooksFor;
		
		public bool HandleStatusTurnAutoStep(IKokoroApi.IV2.IStatusLogicApi.IHook.IHandleStatusTurnAutoStepArgs args)
		{
			if (args.Timing != IKokoroApi.IV2.IStatusLogicApi.StatusTurnTriggerTiming.TurnStart)
				return false;
			if (args.Amount == 0)
				return false;

			args.Amount = Math.Max(args.Amount - 1, 0);
			return false;
		}
	}
	
	private sealed class SlamCard : GuardianCard, IRegisterable, IHasCustomCardTraits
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
				Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "GlacialQuake", "Slam", "Name"]).Localize,
			});
		}

		public override CardData GetData(State state)
			=> upgrade switch
			{
				Upgrade.B => base.GetData(state) with { cost = 1, temporary = true, infinite = true, flippable = true },
				_ => base.GetData(state) with { cost = 1, temporary = true, infinite = true },
			};

		public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
			=> new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Heavy.Trait, ModEntry.Instance.KokoroApi.Fleeting.Trait };

		public override List<CardAction> GetActions(State s, Combat c)
			=> upgrade switch
			{
				Upgrade.A => [
					new ASpawn { offset = -1, thing = new Geode { yAnimation = 0 } },
					new ASpawn { offset = 0, thing = new Geode { yAnimation = 0 } },
					new ASpawn { offset = 1, thing = new Geode { yAnimation = 0 } },
				],
				Upgrade.B => [
					new ASpawn { offset = -1, thing = new Geode { yAnimation = 0 } },
					new ASpawn { offset = 0, thing = new Geode { yAnimation = 0 } },
					new ASpawn { offset = 1, thing = new Geode { yAnimation = 0 } },
					new ASpawn { offset = 2, thing = new Geode { yAnimation = 0 } },
					new AStatus { targetPlayer = true, status = global::Status.energyLessNextTurn, statusAmount = 1 },
				],
				_ => [
					new ASpawn { offset = -1, thing = new Geode { yAnimation = 0 } },
					new ASpawn { offset = 0, thing = new Geode { yAnimation = 0 } },
					new ASpawn { offset = 1, thing = new Geode { yAnimation = 0 } },
					new AStatus { targetPlayer = true, status = global::Status.energyLessNextTurn, statusAmount = 1 },
				],
			};
	}
	
	private sealed class StrikeCard : GuardianCard, IRegisterable, IHasCustomCardTraits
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
				Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "GlacialQuake", "Strike", "Name"]).Localize,
			});
		}

		public override CardData GetData(State state)
			=> base.GetData(state) with { cost = 1, temporary = true, infinite = true, flippable = true };

		public IReadOnlySet<ICardTraitEntry> GetInnateTraits(State state)
			=> new HashSet<ICardTraitEntry> { ModEntry.Instance.KokoroApi.Heavy.Trait, ModEntry.Instance.KokoroApi.Fleeting.Trait };

		public override List<CardAction> GetActions(State s, Combat c)
			=> upgrade switch
			{
				Upgrade.A => [
					new AAttack { damage = GetDmg(s, 3), VolleyDirection = flipped ? -2 : 2 },
					new AMove { targetPlayer = true, dir = 2 },
				],
				Upgrade.B => [
					new AAttack { damage = GetDmg(s, 3), VolleyDirection = flipped ? -2 : 2 },
					new AMove { targetPlayer = true, dir = 2 },
					new AAttack { damage = GetDmg(s, 0), VolleyDirection = flipped ? -1 : 1 },
					new AMove { targetPlayer = true, dir = 1 },
					new AStatus { targetPlayer = true, status = global::Status.energyLessNextTurn, statusAmount = 1 },
				],
				_ => [
					new AAttack { damage = GetDmg(s, 3), VolleyDirection = flipped ? -2 : 2 },
					new AMove { targetPlayer = true, dir = 2 },
					new AStatus { targetPlayer = true, status = global::Status.energyLessNextTurn, statusAmount = 1 },
				],
			};
	}
}