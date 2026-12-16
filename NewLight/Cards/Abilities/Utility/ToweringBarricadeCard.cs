using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class ToweringBarricadeCard : GuardianCard, IRegisterable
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "ToweringBarricade", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.UTILITY_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.None, 6);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.A, 4);
		Abilities.SetBaseCooldown(entry.UniqueName, Upgrade.B, 6);
	}

	public override CardData GetData(State state)
	{
		var data = base.GetData(state);
		var description = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "ToweringBarricade", "Description", upgrade.ToString()]);
		return upgrade switch
		{
			Upgrade.B => data with { cost = 2, description = description },
			_ => data with { cost = 1, description = description },
		};
	}

	public override List<CardAction> GetActions(State s, Combat c)
		=> upgrade switch
		{
			Upgrade.B => [
				new Action { Bubble = true },
			],
			_ => [
				new Action(),
			],
		};
	
	private sealed class Action : CardAction
	{
		private static readonly Asteroid BubbledTooltipObject = new() { bubbleShield = true };
		private static readonly Asteroid TooltipObject = new() { bubbleShield = true };
		
		public bool Bubble;

		public override List<Tooltip> GetTooltips(State s)
		{
			foreach (var localX in GetViableSpotsLocalX(s, s.route as Combat ?? DB.fakeCombat))
				s.ship.GetPartAtLocalX(localX)?.hilight = true;
			return (Bubble ? BubbledTooltipObject : TooltipObject).GetTooltips();
		}

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			timer = 0;

			var viableSpots = GetViableSpotsLocalX(s, c).ToList();
			if (viableSpots.Count == 0)
				return;

			timer = 0;
			c.QueueImmediate(viableSpots.Select(i => new ASpawn { fromX = i, multiBayVolley = true, thing = new Asteroid { yAnimation = 0, bubbleShield = Bubble } }));
		}

		private static IEnumerable<int> GetViableSpotsLocalX(State s, Combat c)
			=> Enumerable.Range(0, s.ship.parts.Count)
				.Where(i => s.ship.parts[i].type != PType.empty)
				.Where(i => !c.stuff.ContainsKey(s.ship.x + i));
	}
}