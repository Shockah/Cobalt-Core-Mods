using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Kokoro;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class ModEntry : SimpleMod
{
	internal static ModEntry Instance { get; private set; } = null!;
	internal readonly IHarmony Harmony;
	internal readonly IKokoroApi.IV2 KokoroApi;
	internal readonly ILocalizationProvider<IReadOnlyList<string>> AnyLocalizations;
	internal readonly ILocaleBoundNonNullLocalizationProvider<IReadOnlyList<string>> Localizations;

	internal readonly IDeckEntry GuardianDeck;
	internal readonly INonPlayableCharacterEntryV2 GhostCharacter;
	
	private static readonly IEnumerable<Type> SpecialCardTypes = [
		typeof(AbilitiesCard),
	];
	
	private static readonly IEnumerable<Type> GuardianCardTypes = [
		typeof(AhamkarasWishCard),
		typeof(AmmoBrickCard),
		typeof(ExoticEngramCard),
		typeof(EyesUpGuardianCard),
		typeof(HowsYourSisterCard),
		typeof(LegendaryEngramCard),
		typeof(MakeYourOwnFateCard),
		typeof(NeverFeltBetterCard),
		typeof(RallyBannerCard),
		typeof(TheArchitectsCard),
	];
	
	private static readonly IEnumerable<Type> AbilityTypes = [
		// movement
		typeof(BurstGlideCard),
		typeof(CatapultLiftCard),
		typeof(TripleJumpCard),
		
		// utility
		typeof(EmpoweringRiftCard),
		typeof(GamblersDodgeCard),
		typeof(HealingRiftCard),
		typeof(MarksmansDodgeCard),
		typeof(RallyBarricadeCard),
		typeof(ToweringBarricadeCard),
		
		// melee
		typeof(CombinationBlowCard),
		typeof(PenumbralBlastCard),
		typeof(ShieldThrowCard),
		typeof(ThreadedSpikeCard),
		typeof(ThrowingHammerCard),
		
		// super
		typeof(BladefuryCard),
		typeof(GlacialQuakeCard),
		typeof(GoldenGunCard),
		typeof(NovaBombCard),
		typeof(ThundercrashCard),
		typeof(WardOfDawnCard),
	];
	
	private static readonly IEnumerable<Type> LegendaryWeaponTypes = [
		typeof(AdaptiveGrenadeLauncherCard),
		typeof(AdaptivePulseRifleCard),
		typeof(AdaptiveSidearmCard),
		typeof(AggressivePulseRifleCard),
		typeof(AutoRifleCard),
		typeof(BurstSidearmCard),
		typeof(CombatBowCard),
		typeof(FusionRifleCard),
		typeof(GlaiveCard),
		typeof(HandCannonCard),
		typeof(HighImpactMachineGunCard),
		typeof(LightweightGrenadeLauncherCard),
		typeof(LinearFusionRifleCard),
		typeof(MissilePulseRifleCard),
		typeof(RapidFireMachineGunCard),
		typeof(RocketLauncherCard),
		typeof(ScoutRifleCard),
		typeof(ShotgunCard),
		typeof(SniperRifleCard),
		typeof(SpreadHandCannonCard),
		typeof(SubmachineGunCard),
		typeof(SwordCard),
		typeof(TraceRifleCard),
		typeof(WaveGrenadeLauncherCard),
	];
	
	private static readonly IEnumerable<Type> ExoticWeaponTypes = [
		typeof(ChoirOfOneCard),
		typeof(ColdheartCard),
		typeof(DeadMansTaleCard),
		typeof(FafnirCard),
		typeof(FourthHorsemanCard),
		typeof(IzanagisBurdenCard),
		typeof(LeMonarqueCard),
		typeof(OutbreakPerfectedCard),
		typeof(SalvationsGripCard),
		typeof(ThunderlordCard),
		typeof(TravelersChosenCard),
		typeof(TrespasserCard),
		typeof(VexMythoclastCard),
		typeof(WishKeeperCard),
	];
	
	private static readonly IEnumerable<Type> WeaponPerkTypes = [
		typeof(ArmorPiercingRoundsWeaponPerk),
		typeof(AutoLoadingHolsterWeaponPerk),
		typeof(BeaconRoundsWeaponPerk),
		typeof(BewilderingBurstWeaponPerk),
		typeof(BurningAmbitionWeaponPerk),
		typeof(ClownCartridgeWeaponPerk),
		typeof(CompulsiveReloaderWeaponPerk),
		typeof(DemoralizeWeaponPerk),
		typeof(DestabilizingRoundsWeaponPerk),
		typeof(DisorientingGrenadesWeaponPerk),
		typeof(EnviousArsenalWeaponPerk),
		typeof(ExplosivePayloadWeaponPerk),
		typeof(FrenzyWeaponPerk),
		typeof(GutshotStraightWeaponPerk),
		typeof(HeadstoneWeaponPerk),
		typeof(HealClipWeaponPerk),
		typeof(HighCaliberRoundsWeaponPerk),
		typeof(MovingTargetWeaponPerk),
		typeof(PugilistWeaponPerk),
		typeof(QuickdrawWeaponPerk),
		typeof(RampageWeaponPerk),
		typeof(ReconstructionWeaponPerk),
		typeof(RepulsorBraceWeaponPerk),
		typeof(RimestealerWeaponPerk),
		typeof(RollingStormWeaponPerk),
		typeof(ShootToLootWeaponPerk),
		typeof(SliceWeaponPerk),
		typeof(StoppingPowerWeaponPerk),
		typeof(StrategistWeaponPerk),
		typeof(SurroundedWeaponPerk),
		typeof(TearWeaponPerk),
		typeof(ThreatDetectorWeaponPerk),
		typeof(UnrelentingWeaponPerk),
		typeof(VoltshotWeaponPerk),
		typeof(VorpalWeaponWeaponPerk),
		typeof(WellspringWeaponPerk),
	];
	
	private static readonly IEnumerable<Type> FeatureTypes = [
		typeof(Abilities),
		typeof(Ammo),
		typeof(AttackOnHitEffects),
		typeof(BaseStory),
		typeof(BlastAction),
		typeof(BoltCharge),
		typeof(Crits),
		typeof(CustomPartTraits),
		typeof(EmptyMidrowAttacks),
		typeof(Fieldrow),
		typeof(FixedActionTimers),
		typeof(FullAutoCardTrait),
		typeof(Jolted),
		typeof(NegativeHermesBoots),
		typeof(OffsetAttacks),
		typeof(PrecisionCardTrait),
		typeof(Restoration),
		typeof(RicochetAttacks),
		typeof(ScatterAttacks),
		typeof(Scorch),
		typeof(Severed),
		typeof(SplitAttacks),
		typeof(Suspended),
		typeof(TensionCardTrait),
		typeof(Volatile),
		typeof(VolleyAttacks),
		typeof(WeaponCard),
		typeof(WeaponPerkCodex),
		.. WeaponPerkTypes,
		// last for dependency purposes
		typeof(LegendaryWeaponCard),
		typeof(ExoticWeaponCard),
	];

	private static readonly IEnumerable<Type> StoryTypes = [
		typeof(GuardianEventStory),
		typeof(IntroStory),
	];
	
	private static readonly IEnumerable<Type> RegisterableTypes = [
		typeof(GhostArtifact),
		typeof(PowerLevelArtifact),
		.. FeatureTypes,
		.. LegendaryWeaponTypes,
		.. ExoticWeaponTypes,
		.. AbilityTypes,
		.. GuardianCardTypes,
		.. SpecialCardTypes,
		.. StoryTypes,
	];
	
	public ModEntry(IPluginPackage<IModManifest> package, IModHelper helper, ILogger logger) : base(package, helper, logger)
	{
		Instance = this;
#if DEBUG
		Harmony = helper.Utilities.Harmony;
#else
		Harmony = new BatchedHarmony(new Harmony(package.Manifest.UniqueName));
#endif
		KokoroApi = helper.ModRegistry.GetApi<IKokoroApi>("Shockah.Kokoro")!.V2;

		this.AnyLocalizations = new JsonLocalizationProvider(
			tokenExtractor: new SimpleLocalizationTokenExtractor(),
			localeStreamFunction: locale => package.PackageRoot.GetRelativeFile($"i18n/{locale}.json").OpenRead()
		);
		this.Localizations = new MissingPlaceholderLocalizationProvider<IReadOnlyList<string>>(
			new CurrentLocaleOrEnglishLocalizationProvider<IReadOnlyList<string>>(this.AnyLocalizations)
		);
		
		GuardianDeck = helper.Content.Decks.RegisterDeck("Guardian", new()
		{
			Definition = new() { color = new("FFFFFF"), titleColor = Colors.white },
			DefaultCardArt = StableSpr.cards_colorless,
			// BorderSprite = helper.Content.Sprites.RegisterSprite(package.PackageRoot.GetRelativeFile("assets/CardFrame.png")).Sprite,
			BorderSprite = StableSpr.cardShared_border_ephemeral,
			Name = this.AnyLocalizations.Bind(["Deck", "Guardian", "Name"]).Localize,
			ShineColorOverride = args => DB.decks[args.Card.GetMeta().deck].color.normalize().gain(0.5),
			CardFrameOverride = args =>
			{
				if (args.Card is WeaponCard weapon)
					return weapon.OverrideCardFrame(args);
				return args.DefaultFrameSprite;
			},
		});

		GhostCharacter = helper.Content.Characters.V2.RegisterNonPlayableCharacter("Ghost", new()
		{
			CharacterType = $"{package.Manifest.UniqueName}::Ghost",
			Name = this.AnyLocalizations.Bind(["Character", "Ghost", "Name"]).Localize,
		});

		helper.Content.Characters.V2.RegisterCharacterAnimation(new()
		{
			CharacterType = GhostCharacter.CharacterType,
			LoopTag = "neutral",
			Frames = package.PackageRoot.GetRelativeDirectory("assets/Characters/Ghost/Neutral")
				.GetSequentialFiles(i => $"{i}.png")
				.Select(file => helper.Content.Sprites.RegisterSprite(file).Sprite)
				.ToList(),
		});

		foreach (var type in RegisterableTypes)
			AccessTools.DeclaredMethod(type, nameof(IRegisterable.Register))?.Invoke(null, [package, helper]);
		if (Harmony is BatchedHarmony batchedHarmony)
			batchedHarmony.ApplyBatch();
	}
}