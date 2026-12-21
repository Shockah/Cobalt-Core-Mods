using Nanoray.PluginManager;
using Nickel;
using Shockah.Kokoro;

namespace Shockah.NewLight;

internal sealed class UnrelentingWeaponPerk : IRegisterable
{
	public static ICardTraitEntry Trait { get; private set; } = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		var icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/WeaponPerks/Unrelenting.png"));
		
		Trait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("Unrelenting", new()
		{
			Icon = (_, _) => icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "WeaponPerk", "Unrelenting", "Name"]).Localize,
			Tooltips = (_, _) =>
			[
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::Unrelenting")
				{
					Icon = icon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "Unrelenting", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "Unrelenting", "Description"]),
				},
				.. StatusMeta.GetTooltips(Restoration.Status.Status, 2),
			]
		});

		LegendaryWeaponCard.WeaponPerkConditions[Trait.UniqueName] = _ => true;
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnPlayerPlayCard), (Card card, State state, Combat combat) =>
		{
			if (ModEntry.Instance.KokoroApi.TimesPlayed.GetTimesPlayed(card, IKokoroApi.IV2.ITimesPlayedApi.Interval.Combat) != 2)
				return;
			if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(state, card, Trait))
				return;
			combat.Queue(new AStatus { targetPlayer = true, status = Restoration.Status.Status, statusAmount = 2 });
		});
	}
}