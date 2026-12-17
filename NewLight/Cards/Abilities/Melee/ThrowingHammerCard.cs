using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FSPRO;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class ThrowingHammerCard : GuardianCard, IRegisterable
{
	private static readonly UK ThrownHammerUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();
	private static ISpriteEntry TooltipIcon = null!;
	private static ISpriteEntry ObjectSprite = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		TooltipIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/ThrownHammerIcon.png"));
		ObjectSprite = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/ThrownHammer.png"));
		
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "ThrowingHammer", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.MELEE_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.None, 5);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.A, 4);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.B, 5);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AMove), nameof(AMove.Begin)),
			prefix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AMove_Begin_Prefix)),
			postfix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AMove_Begin_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.RenderShipsUnder)),
			prefix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_RenderShipsUnder_Prefix))
		);
	}

	public override CardData GetData(State state)
	{
		return upgrade switch
		{
			Upgrade.B => base.GetData(state) with { cost = 0, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ThrowingHammer", "Description"], new { Damage = GetDmg(state, 1) }) },
			Upgrade.A => base.GetData(state) with { cost = 1, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ThrowingHammer", "Description"], new { Damage = GetDmg(state, 3) }) },
			_ => base.GetData(state) with { cost = 1, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ThrowingHammer", "Description"], new { Damage = GetDmg(state, 2) }) },
		};
	}

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new AAttack { damage = GetDmg(s, 1), Scorch = 2 },
				new PlaceThrownHammerAction(),
			],
			Upgrade.A => [
				new AAttack { damage = GetDmg(s, 3), Scorch = 2 },
				new PlaceThrownHammerAction(),
			],
			_ => [
				new AAttack { damage = GetDmg(s, 2), Scorch = 2 },
				new PlaceThrownHammerAction(),
			],
		};
	
	public static IEnumerable<Tooltip> GetTooltips()
		=> [
			new GlossaryTooltip($"midrow.{ModEntry.Instance.Package.Manifest.UniqueName}::ThrownHammer")
			{
				Icon = TooltipIcon.Sprite,
				TitleColor = Colors.midrow,
				Title = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ThrowingHammer", "Object", "Name"]),
				Description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ThrowingHammer", "Object", "Description"]),
			},
		];

	private static void AMove_Begin_Prefix(AMove __instance, State s, Combat c, out int __state)
	{
		var target = __instance.targetPlayer ? s.ship : c.otherShip;
		__state = target.x;
	}

	private static void AMove_Begin_Postfix(AMove __instance, State s, Combat c, in int __state)
	{
		var target = __instance.targetPlayer ? s.ship : c.otherShip;
		if (__state == target.x)
			return;
		if (!__instance.targetPlayer)
			return;
		if (c.ThrownHammerX is not { } thrownHammerX)
			return;
		if (!CollidedAnywhereDuringMove(__state))
			return;

		c.ThrownHammerX = null;
		c.QueueImmediate(new ReduceAbilityCooldownsAction { AbilityType = Abilities.MELEE_ABILITY, Amount = int.MaxValue });

		bool CollidedAnywhereDuringMove(int oldX)
		{
			if (__instance.isTeleport)
				return CollidesAt(target.x);

			var direction = Math.Sign(target.x - oldX);
			for (var midMoveX = oldX + direction; midMoveX <= target.x; midMoveX++)
				if (CollidesAt(midMoveX))
					return true;

			return false;
		}

		bool CollidesAt(int shipWorldX)
			=> target.GetPartAtLocalX(thrownHammerX - shipWorldX) is { } part && part.type != PType.empty;
	}

	private static void Combat_RenderShipsUnder_Prefix(Combat __instance, G g)
	{
		if (__instance.ThrownHammerX is not { } thrownHammerX)
			return;
		if (g.state.ship.GetPartAtWorldX(thrownHammerX) is not null)
			return;
		
		g.Push(null, default(Rect) + Combat.arenaPos + __instance.GetCamOffset());

		var box = g.Push(new UIKey(ThrownHammerUk, thrownHammerX), new Rect(thrownHammerX * 16, 85, 16, 34));
		if (box.rect.x is > 60 and < 464 && box.IsHover())
			g.tooltips.Add(box.rect.xy + new Vec(16, 24), GetTooltips());
		Glow.Draw(box.rect.Center(), Mutil.Remap(-1, 1, 32, 40, Math.Sin(g.time * Math.PI)), new Color("ff7f00").fadeAlpha(0.3));
		Draw.Sprite(ObjectSprite.Sprite, box.rect.x - 1, box.rect.y);
		g.Pop();
		
		g.Pop();
	}

	private sealed class PlaceThrownHammerAction : CardAction
	{
		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);

			var possibleSpots = Enumerable.Range(0, s.ship.parts.Count)
				.Where(localX => s.ship.parts[localX].type == PType.empty)
				.Select(localX => localX + s.ship.x)
				.Append(s.ship.x - 1)
				.Append(s.ship.x + s.ship.parts.Count)
				.ToList();

			var spot = possibleSpots.Random(s.rngActions);
			c.ThrownHammerX = spot;
			Audio.Play(Event.Plink);
		}
	}
}

file static class ThrowingHammerCardExt
{
	extension(Combat combat)
	{
		public int? ThrownHammerX
		{
			get => ModEntry.Instance.Helper.ModData.GetOptionalModData<int>(combat, "ThrownHammerX");
			set => ModEntry.Instance.Helper.ModData.SetOptionalModData(combat, "ThrownHammerX", value);
		}
	}
}