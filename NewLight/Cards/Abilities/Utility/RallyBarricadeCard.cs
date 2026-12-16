using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class RallyBarricadeCard : GuardianCard, IRegisterable
{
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "RallyBarricade", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.UTILITY_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.None, 6);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.A, 4);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.B, 6);
	}

	public override CardData GetData(State state)
	{
		var data = base.GetData(state);
		return data with { cost = 1, description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "RallyBarricade", "Description", upgrade.ToString()]) };
	}

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new Action(),
				new ADrawCard { count = 3 },
			],
			_ => [
				new Action(),
				new AStatus { targetPlayer = true, status = Status.drawNextTurn, statusAmount = 2 },
			],
		};
	
	private sealed class Action : CardAction
	{
		private static readonly Asteroid TooltipObject = new() { bubbleShield = true };

		public override List<Tooltip> GetTooltips(State s)
		{
			foreach (var localX in GetViableSpotsWorldX(s, s.route as Combat ?? DB.fakeCombat))
				s.ship.GetPartAtWorldX(localX)?.hilight = true;
			return TooltipObject.GetTooltips();
		}

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			timer = 0;

			var viableSpots = GetViableSpotsWorldX(s, c).ToList();
			if (viableSpots.Count == 0)
				return;

			timer = 0;
			c.QueueImmediate(viableSpots.Select(i => new ASpawn { fromX = i - s.ship.x, multiBayVolley = true, thing = new Asteroid { yAnimation = 0 } }));
		}

		private static IEnumerable<int> GetViableSpotsWorldX(State s, Combat c)
			=> Enumerable.Range(s.ship.x - 1, s.ship.parts.Count + 2)
				.Where(worldX => !c.stuff.ContainsKey(worldX))
				.Where(worldX => s.ship.GetPartAtWorldX(worldX)?.type != PType.cannon)
				.Where(worldX => s.ship.GetPartAtWorldX(worldX - 1)?.type == PType.cannon || s.ship.GetPartAtWorldX(worldX + 1)?.type == PType.cannon);
	}
}