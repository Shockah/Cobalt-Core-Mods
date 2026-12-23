using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FSPRO;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class NovaBombCard : GuardianCard, IRegisterable
{
	private const int SEEK_RANGE = 2;
	
	private static ISpriteEntry TooltipIcon = null!;
	private static ISpriteEntry ObjectSprite = null!;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		TooltipIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Objects/NovaBombIcon.png"));
		ObjectSprite = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/Objects/NovaBomb.png"));
		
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
			Name = ModEntry.Instance.AnyLocalizations.Bind(["Card", "Ability", "NovaBomb", "Name"]).Localize,
		});
		
		Abilities.SetAbilityType(entry.UniqueName, Abilities.SUPER_ABILITY);
		Abilities.SetBaseCooldown(entry.UniqueName, 12);
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnTurnStart), (State state, Combat combat) =>
		{
			var movedAny = false;
			
			foreach (var bomb in combat.stuff.Values.OfType<NovaBombObject>().Where(o => o.Upgrade == Upgrade.A).ToList())
			{
				var target = bomb.targetPlayer ? state.ship : combat.otherShip;
				if (target.HasNonEmptyPartAtWorldX(bomb.x))
					continue;

				for (var i = 1; i <= SEEK_RANGE; i++)
				{
					if (target.HasNonEmptyPartAtWorldX(bomb.x - i))
					{
						ADroneMove.DoMoveSingleDrone(state, combat, bomb.x, -i, true);
						movedAny = true;
						break;
					}
					if (target.HasNonEmptyPartAtWorldX(bomb.x + i))
					{
						ADroneMove.DoMoveSingleDrone(state, combat, bomb.x, i, true);
						movedAny = true;
						break;
					}
				}
			}
			
			if (movedAny)
				Audio.Play(Event.Move);
		});
		
		helper.Events.RegisterBeforeArtifactsHook(nameof(Artifact.OnQueueEmptyDuringPlayerTurn), (Combat combat) =>
		{
			combat.QueueImmediate(
				combat.stuff.Values
					.OfType<NovaBombObject>()
					.SelectMany(o => new[] { o.x - 1, o.x + 1 })
					.Where(worldX => combat.stuff.GetValueOrDefault(worldX) is not null and not NovaBombObject)
					.Distinct()
					.Order()
					.Select(worldX => new DestroyObjectAction
					{
						WorldX = worldX,
						PlayerDidIt = (combat.stuff.GetValueOrDefault(worldX - 1) as NovaBombObject)?.fromPlayer == true ||
						              (combat.stuff.GetValueOrDefault(worldX + 1) as NovaBombObject)?.fromPlayer == true,
					})
			);
		});
	}

	public override CardData GetData(State state)
		=> base.GetData(state) with { cost = 1, exhaust = true };

	public override List<CardAction> GetActions(State s, Combat c)
		=> [
			new ASpawn { thing = new NovaBombObject { Upgrade = upgrade } },
		];

	private sealed class NovaBombObject : StuffBase
	{
		public Upgrade Upgrade;
		public bool Primed;

		private int Damage
			=> Upgrade switch
			{
				Upgrade.B => 6,
				_ => 9,
			};

		public override void Render(G g, Vec v)
			=> DrawWithHilight(g, ObjectSprite.Sprite, v + GetOffset(g), flipX: false, flipY: targetPlayer);

		public override Spr? GetIcon()
			=> TooltipIcon.Sprite;

		public override List<Tooltip> GetTooltips()
		{
			var description = Upgrade == Upgrade.B
				? ModEntry.Instance.Localizations.Localize(["Card", "Ability", "NovaBomb", "Object", "Description", Upgrade.ToString()])
				: ModEntry.Instance.Localizations.Localize(["Card", "Ability", "NovaBomb", "Object", "Description", Upgrade.ToString(), Primed ? "Primed" : "Unprimed"]);

			return
			[
				new GlossaryTooltip($"midrow.{ModEntry.Instance.Package.Manifest.UniqueName}::NovaBomb::{Upgrade}")
				{
					Icon = TooltipIcon.Sprite,
					TitleColor = Colors.midrow,
					Title = ModEntry.Instance.Localizations.Localize(["Card", "Ability", "NovaBomb", "Object", "Name", Upgrade.ToString()]),
					Description = description,
				},
				BlastAction.GetTooltip(Damage, 1),
				.. Volatile.GetTooltips(true),
			];
		}

		public override bool IsHostile()
			=> targetPlayer;

		public override bool Invincible()
			=> true;

		public override List<CardAction> GetActions(State s, Combat c)
		{
			var needsPriming = !Primed && Upgrade != Upgrade.B;
			
			if (needsPriming)
				return [
					new PrimeAction { WorldX = x },
				];

			return [
				new AAttack { fromDroneX = x, damage = Damage, BlastRange = 1, VolatileRounds = true },
				new DestroyObjectAction { WorldX = x, PlayerDidIt = true },
			];
		}

		private sealed class PrimeAction : CardAction
		{
			public required int WorldX;
			
			public override void Begin(G g, State s, Combat c)
			{
				base.Begin(g, s, c);
				timer = 0;

				if (c.stuff.GetValueOrDefault(WorldX) is not NovaBombObject @object)
					return;

				@object.Primed = true;
			}
		}
	}
}