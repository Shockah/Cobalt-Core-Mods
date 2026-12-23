using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FSPRO;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class ThrowingHammerCard : GuardianCard, IRegisterable
{
	private static ISpriteEntry TooltipIcon = null!;
	private static ISpriteEntry ObjectSprite = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		TooltipIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Objects/ThrownHammerIcon.png"));
		ObjectSprite = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Objects/ThrownHammer.png"));
		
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

	private sealed class PlaceThrownHammerAction : CardAction
	{
		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);

			c.PlayerFieldrow.RemoveAll(o => o is ThrownHammerObject);

			var possibleSpots = Enumerable.Range(0, s.ship.parts.Count)
				.Where(localX => s.ship.parts[localX].type == PType.empty)
				.Select(localX => localX + s.ship.x)
				.Append(s.ship.x - 1)
				.Append(s.ship.x + s.ship.parts.Count)
				.ToList();

			var spot = possibleSpots.Random(s.rngActions);
			c.PlayerFieldrow.Add(new ThrownHammerObject { X = spot });
			Audio.Play(Event.Plink);
		}
	}

	private sealed class ThrownHammerObject : FieldrowObject
	{
		public override IEnumerable<Tooltip> GetTooltips(G g, int x)
			=> [
				new GlossaryTooltip($"fieldrow.{ModEntry.Instance.Package.Manifest.UniqueName}::ThrownHammer")
				{
					Icon = TooltipIcon.Sprite,
					TitleColor = Fieldrow.Color,
					Title = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ThrowingHammer", "Object", "Name"]),
					Description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ThrowingHammer", "Object", "Description"]),
				},
				.. Fieldrow.GetTooltips(),
			];

		public override void RenderBackground(G g, Rect rect, int x)
			=> Glow.Draw(rect.Center(), Mutil.Remap(-1, 1, 32, 40, Math.Sin(g.time * Math.PI)), new Color("ff7f00").fadeAlpha(0.3));

		public override void RenderObject(G g, Rect rect, int x)
			=> Draw.Sprite(ObjectSprite.Sprite, rect.x - 1, rect.y);

		public override bool OnPickup(G g, State state, Combat combat, Ship ship)
		{
			combat.QueueImmediate(new ReduceAbilityCooldownsAction { AbilityType = Abilities.MELEE_ABILITY, Amount = int.MaxValue });
			return true;
		}
	}
}