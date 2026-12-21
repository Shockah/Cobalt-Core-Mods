using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

internal sealed class DestabilizingRoundsWeaponPerk : IRegisterable
{
	public static ICardTraitEntry Trait { get; private set; } = null!;

	private static AAttack? AttackContext;

	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		var icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/CardTraits/WeaponPerks/DestabilizingRounds.png"));

		Trait = ModEntry.Instance.Helper.Content.Cards.RegisterTrait("DestabilizingRounds", new()
		{
			Icon = (_, _) => icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["CardTrait", "WeaponPerk", "DestabilizingRounds", "Name"]).Localize,
			Tooltips = (_, _) =>
			[
				new GlossaryTooltip($"cardtrait.{ModEntry.Instance.Package.Manifest.UniqueName}::DestabilizingRounds")
				{
					Icon = icon.Sprite,
					TitleColor = Colors.cardtrait,
					Title = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "DestabilizingRounds", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["CardTrait", "WeaponPerk", "DestabilizingRounds", "Description"]),
				},
				.. Volatile.GetTooltips(true),
			]
		});

		// not adding it as a real weapon perk yet, but i do need it for Choir of One
		// LegendaryWeaponCard.WeaponPerkConditions[Trait.UniqueName] = _ => true;
		// LegendaryWeaponCard.WeaponPerkElementAssignments[Trait.UniqueName] = WeaponElement.Void;
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(Card.GetActionsOverridden)),
			postfix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_GetActionsOverridden_Postfix_VeryHigh)), priority: Priority.VeryHigh)
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix)),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.NormalDamage)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Prefix))
		);
	}

	private static void Card_GetActionsOverridden_Postfix_VeryHigh(Card __instance, State s, Combat c, ref List<CardAction> __result)
	{
		if (!ModEntry.Instance.Helper.Content.Cards.IsCardTraitActive(s, __instance, Trait))
			return;

		foreach (var baseAction in __result)
		{
			foreach (var wrappedAction in ModEntry.Instance.KokoroApi.WrappedActions.GetWrappedCardActionsRecursively(baseAction))
			{
				if (wrappedAction is not AAttack attack)
					continue;

				attack.DestabilizingRounds = true;
			}
		}
	}
	
	private static void AAttack_Begin_Prefix(AAttack __instance)
		=> AttackContext = __instance;

	private static void AAttack_Begin_Finalizer()
		=> AttackContext = null;

	private static void Ship_NormalDamage_Prefix(Ship __instance, State s, int? maybeWorldGridX)
	{
		if (AttackContext is null)
			return;
		if (__instance == s.ship)
			return;
		if (maybeWorldGridX is not { } worldX)
			return;
		if (__instance.GetPartAtWorldX(worldX) is null)
			return;
		if (!AttackContext.DestabilizingRounds)
			return;

		if (__instance.GetPartAtWorldX(worldX - 1) is { } neighbor1 && neighbor1.type != PType.empty)
			neighbor1.Volatile = true;
		if (__instance.GetPartAtWorldX(worldX + 1) is { } neighbor2 && neighbor2.type != PType.empty)
			neighbor2.Volatile = true;
	}
}

file static class DestabilizingRoundsWeaponPerkExt
{
	extension(AAttack attack)
	{
		public bool DestabilizingRounds
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<bool>(attack, "DestabilizingRounds");
			set
			{
				if (value)
					ModEntry.Instance.Helper.ModData.SetModData(attack, "DestabilizingRounds", true);
				else
					ModEntry.Instance.Helper.ModData.RemoveModData(attack, "DestabilizingRounds");
			}
		}
	}
}