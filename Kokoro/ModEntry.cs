using System.Collections.Generic;
using System.IO;
using CobaltCoreModding.Definitions;
using CobaltCoreModding.Definitions.ModContactPoints;
using CobaltCoreModding.Definitions.ModManifests;
using Microsoft.Extensions.Logging;
using Nanoray.PluginManager;
using Newtonsoft.Json.Serialization;
using Nickel;
using Nickel.Legacy;
using Nickel.ModSettings;
using IModManifest = CobaltCoreModding.Definitions.ModManifests.IModManifest;

namespace Shockah.Kokoro;

public sealed class ModEntry : IModManifest, IApiProviderManifest, ISpriteManifest, IStatusManifest, INickelManifest, IPrelaunchManifest
{
	internal const string ExtensionDataJsonKey = "KokoroModData";

	public static ModEntry Instance { get; private set; } = null!;
	internal IModHelper Helper { get; private set; } = null!;
	internal IPluginPackage<Nickel.IModManifest> Package { get; private set; } = null!;
	internal ApiImplementation Api { get; private set; } = null!;
	internal IHarmony Harmony { get; private set; } = null!;
	internal MultiPool ArgsPool { get; private set; } = new();

	public string Name { get; init; } = typeof(ModEntry).Namespace!;

	public IEnumerable<DependencyEntry> Dependencies => [];

	public DirectoryInfo? GameRootFolder { get; set; }
	public DirectoryInfo? ModRootFolder { get; set; }
	public ILogger? Logger { get; set; }

	internal readonly Content Content = new();
	internal readonly ExtensionDataManager ExtensionDataManager = new();

	internal ILocalizationProvider<IReadOnlyList<string>> AnyLocalizations { get; private set; } = null!;
	internal ILocaleBoundNonNullLocalizationProvider<IReadOnlyList<string>> Localizations { get; private set; } = null!;

	internal Settings Settings { get; private set; } = new();

	public void BootMod(IModLoaderContact contact)
	{
		Instance = this;
		Api = new(this);
	}

	public void OnNickelLoad(IPluginPackage<Nickel.IModManifest> package, IModHelper helper)
	{
		Helper = helper;
		Package = package;
		Harmony = helper.Utilities.Harmony;
		Settings = helper.Storage.LoadJson<Settings>(helper.Storage.GetMainStorageFile("json"));
		
		AnyLocalizations = new JsonLocalizationProvider(
			tokenExtractor: new SimpleLocalizationTokenExtractor(),
			localeStreamFunction: locale => package.PackageRoot.GetRelativeFile($"i18n/{locale}.json").OpenRead()
		);
		Localizations = new MissingPlaceholderLocalizationProvider<IReadOnlyList<string>>(
			new CurrentLocaleOrEnglishLocalizationProvider<IReadOnlyList<string>>(this.AnyLocalizations)
		);

		ActionCostsManager.Setup(Harmony);
		ActionInfoManager.Setup(Harmony);
		AttackLogicManager.Setup(Harmony);
		CardDestinationManager.Setup(Harmony);
		CardRenderManager.Setup(Harmony);
		ConditionalActionManager.Setup(Harmony);
		ContinueStopActionManager.Setup(Harmony);
		CustomCardBrowseSourceManager.Setup(Harmony);
		DriveStatusManager.Setup(Harmony);
		DroneShiftManager.Setup(Harmony);
		EnergyAsStatusManager.Setup(Harmony);
		EvadeManager.Setup(Harmony);
		FiniteManager.Setup(Harmony);
		FleetingManager.Setup(Harmony);
		HeavyManager.Setup(Harmony);
		HiddenActionManager.Setup(Harmony);
		IndependentManager.Setup(Harmony);
		InPlaceCardUpgradeManager.Setup(Harmony);
		LimitedManager.Setup(Harmony);
		MultiCardBrowseManager.Setup(Harmony);
		OnDiscardManager.Setup(Harmony);
		OnExhaustManager.Setup(Harmony);
		OnTurnEndManager.Setup(Harmony);
		PinchCompactFontManager.Setup(Harmony);
		PlaySpecificCardFromAnywhereManager.Setup(Harmony);
		RedrawStatusManager.Setup(Harmony);
		SequenceManager.Setup(Harmony);
		SpontaneousManager.Setup(Harmony);
		SpoofedActionManager.Setup(Harmony);
		StatusLogicManager.Setup(Harmony);
		StatusRenderManager.Setup(Harmony);
		TempHullManager.Setup(Harmony);
		TemporaryUpgradesManager.Setup(Harmony);
		TimesPlayedManager.Setup(Harmony);
		VariableHintTargetPlayerManager.Setup(Harmony);
		WrappedActionManager.Setup(Harmony);
		
		helper.ModRegistry.AwaitApi<IModSettingsApi>(
			"Nickel.ModSettings",
			api => api.RegisterModSettings(api.MakeList([
				api.MakeProfileSelector(
					() => package.Manifest.DisplayName ?? package.Manifest.UniqueName,
					Settings.ProfileBased
				),
				
				.. FiniteManager.CreateModSettings(api),
				.. LimitedManager.CreateModSettings(api),
			]).SubscribeToOnMenuClose(_ =>
			{
				helper.Storage.SaveJson(helper.Storage.GetMainStorageFile("json"), Settings);
				
				FiniteManager.OnModSettingsClosed();
				LimitedManager.OnModSettingsClosed();
			}))
		);
		
		FleetingManager.Instance.Register(HeavyManager.Instance, 0);
		
		StatusLogicManager.Instance.Register(DriveStatusManager.Instance, 0);
		StatusLogicManager.Instance.Register(OxidationStatusManager.Instance, 0);
		StatusLogicManager.Instance.Register(StatusNextTurnManager.Instance, 0);
		StatusLogicManager.Instance.Register(TempHullManager.Instance, 0);
		StatusLogicManager.Instance.Register(TempStrafeStatusManager.Instance, 0);
		
		StatusRenderManager.Instance.Register(OxidationStatusManager.Instance, 0);
		StatusRenderManager.Instance.Register(StatusNextTurnManager.Instance, 0);
		
		WrappedActionManager.Instance.Register(ActionCostsManager.Instance, 0);
		WrappedActionManager.Instance.Register(ConditionalActionManager.Instance, 0);
		WrappedActionManager.Instance.Register(ContinueStopActionManager.Instance, 0);
		WrappedActionManager.Instance.Register(HiddenActionManager.Instance, 0);
		WrappedActionManager.Instance.Register(OnDiscardManager.Instance, 0);
		WrappedActionManager.Instance.Register(OnExhaustManager.Instance, 0);
		WrappedActionManager.Instance.Register(OnTurnEndManager.Instance, 0);
		WrappedActionManager.Instance.Register(SequenceManager.Instance, 0);
		WrappedActionManager.Instance.Register(SpontaneousManager.Instance, 0);
		WrappedActionManager.Instance.Register(SpoofedActionManager.Instance, 0);

		SetupSerializationChanges();
	}

	public void FinalizePreperations(IPrelaunchContactPoint prelaunchManifest)
	{
		ActionCostsManager.SetupLate();
		TempStrafeStatusManager.SetupLate(Harmony);
	}

	public object GetApi(IManifest requestingMod)
		=> new ApiImplementation(requestingMod);

	public void LoadManifest(ISpriteRegistry registry)
		=> Content.RegisterArt(registry);

	public void LoadManifest(IStatusRegistry registry)
		=> Content.RegisterStatuses(registry);

	private void SetupSerializationChanges()
	{
		JSONSettings.indented.ContractResolver = new ConditionalWeakTableExtensionDataContractResolver(
			JSONSettings.indented.ContractResolver ?? new DefaultContractResolver(),
			ExtensionDataJsonKey,
			ExtensionDataManager
		);
		JSONSettings.serializer.ContractResolver = new ConditionalWeakTableExtensionDataContractResolver(
			JSONSettings.serializer.ContractResolver ?? new DefaultContractResolver(),
			ExtensionDataJsonKey,
			ExtensionDataManager
		);
	}
}
