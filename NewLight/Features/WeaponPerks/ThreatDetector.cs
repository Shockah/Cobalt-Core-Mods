using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

internal sealed class ThreatDetectorWeaponPerk : IRegisterable
{
	public static ICardTraitEntry Trait { get; private set; } = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		var icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/WeaponPerks/ThreatDetector.png"));
		
		Trait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("ThreatDetector", new()
		{
			Icon = (_, _) => icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "WeaponPerk", "ThreatDetector", "Name"]).Localize,
			Tooltips = (_, _) =>
			[
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::ThreatDetector")
				{
					Icon = icon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "ThreatDetector", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "ThreatDetector", "Description"]),
				},
				.. StatusMeta.GetTooltips(Status.evade, 1),
			]
		});

		LegendaryWeaponCard.WeaponPerkConditions[Trait.UniqueName] = weapon => weapon is (not WeaponCard.IRepeatable) or WeaponCard.IUsesAmmo or (not (WeaponCard.IEnergyHalfFree or WeaponCard.IEnergyFree));
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnPlayerPlayCard), (Card card, State state, Combat combat) =>
		{
			if (state.ship.Get(Status.evade) > 0)
				return;
			if (!helper.Content.Cards.IsCardTraitActive(state, card, Trait))
				return;
			combat.Queue(new AStatus { targetPlayer = true, status = Status.evade, statusAmount = 1 });
		});
	}
}