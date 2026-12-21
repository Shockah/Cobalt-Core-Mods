using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FSPRO;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

internal sealed class Scorch : IRegisterable
{
	public static CustomPartTraits.ITraitEntry Trait { get; private set; } = null!;
	private static ISpriteEntry Icon = null!;
	
	private static AAttack? AttackContext;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		Icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/PartTraits/Scorch.png"));
		
		Trait = CustomPartTraits.RegisterTrait(package.Manifest, "Scorch", new()
		{
			Icon = _ => Icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["PartTrait", "Scorch", "Name"]).Localize,
			Tooltips = args => GetTooltips(args.Ship, args.Part.Scorch),
		});
		
		CustomPartTraits.Instance.Register(new CustomPartTraitsHook(), 0);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.OnBeginTurn)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_OnBeginTurn_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix)),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.NormalDamage)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Prefix)), priority: Priority.Low)
		);
	}

	public static IEnumerable<Tooltip> GetTooltips(Ship? ship, int amount)
		=> [
			new GlossaryTooltip($"parttrait.{ModEntry.Instance.Package.Manifest.UniqueName}::Scorch")
			{
				Icon = Icon.Sprite,
				TitleColor = Colors.parttrait,
				Title = ModEntry.Instance.Localizations.Localize(["PartTrait", "Scorch", "TooltipTitle"], new { Amount = Math.Max(amount, 1) }),
				Description = ModEntry.Instance.Localizations.Localize(["PartTrait", "Scorch", "Description"], new { Amount = Math.Max(amount, 1) }),
			},
			.. StatusMeta.GetTooltips(Status.heat, ship?.heatTrigger ?? 3),
		];

	private static void Ship_OnBeginTurn_Postfix(Ship __instance, Combat c)
	{
		var totalScorch = 0;
		
		foreach (var part in __instance.parts)
		{
			var scorch = part.Scorch;
			if (scorch <= 0)
				continue;
			
			totalScorch += 1;
			part.Scorch = scorch - 1;
		}

		if (totalScorch <= 0)
			return;
		c.QueueImmediate(new AStatus { targetPlayer = __instance.isPlayerShip, status = Status.heat, statusAmount = totalScorch });
	}

	private static void AAttack_Begin_Prefix(AAttack __instance)
		=> AttackContext = __instance;

	private static void AAttack_Begin_Finalizer()
		=> AttackContext = null;

	private static void Ship_NormalDamage_Prefix(Ship __instance, Combat c, int? maybeWorldGridX)
	{
		if (AttackContext is null)
			return;
		if (maybeWorldGridX is not { } worldX)
			return;
		if (__instance.GetPartAtWorldX(worldX) is not { } part || part.type == PType.empty)
			return;

		var scorch = AttackContext.Scorch;
		if (scorch <= 0)
			return;
		
		var action = new ApplyScorchAction { TargetPlayer = __instance.isPlayerShip, LocalX = worldX - __instance.x, Amount = scorch };
		ModEntry.Instance.KokoroApi.ActionInfo.SetSourceCardId(action, ModEntry.Instance.KokoroApi.ActionInfo.GetSourceCardId(AttackContext));
		c.QueueImmediate(action);
	}

	private sealed class CustomPartTraitsHook : CustomPartTraits.IHook
	{
		public void ModifyCustomPartTraits(CustomPartTraits.IHook.ModifyCustomPartTraitsArgs args)
		{
			if (args.Part.Scorch <= 0)
				return;
			args.Traits.Add(Trait);
		}
	}

	public sealed class ApplyScorchAction : CardAction
	{
		public required bool TargetPlayer;
		public required int LocalX;
		public required int Amount;

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			var target = TargetPlayer ? s.ship : c.otherShip;

			if (target.GetPartAtLocalX(LocalX) is not { } part || part.type == PType.empty)
			{
				timer = 0;
				return;
			}

			part.Scorch += Amount;
			if (part.Scorch < 3)
			{
				Audio.Play(Event.Status_PowerDown);
				return;
			}

			part.Scorch = 0;
			timer = 0;
			var sourceCardId = ModEntry.Instance.KokoroApi.ActionInfo.GetSourceCardId(this);
			c.QueueImmediate(new List<CardAction>
			{
				new AHurt { targetPlayer = TargetPlayer, hurtAmount = 1 },
				new ApplyScorchAction { TargetPlayer = TargetPlayer, LocalX = LocalX - 1, Amount = 2 },
				new ApplyScorchAction { TargetPlayer = TargetPlayer, LocalX = LocalX + 1, Amount = 2 },
			}.Select(a =>
			{
				ModEntry.Instance.KokoroApi.ActionInfo.SetSourceCardId(a, sourceCardId);
				return a;
			}));
		}
	}
}

public static class ScorchExt
{
	extension(Part part)
	{
		public int Scorch
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(part, "Scorch");
			set => ModEntry.Instance.Helper.ModData.SetModData(part, "Scorch", value);
		}
	}
	
	extension(AAttack attack)
	{
		public int Scorch
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(attack, "Scorch");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "Scorch", value);
		}
	}
}