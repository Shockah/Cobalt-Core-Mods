using System.Collections.Generic;
using System.Reflection;
using FSPRO;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class Suspended : HookManager<Suspended.IHook>, IRegisterable
{
	public interface IHook
	{
		void OnSuspend(OnSuspendArgs args);

		public struct OnSuspendArgs
		{
			public required State State { get; init; }
			public required Combat Combat { get; init; }
			public required Ship Ship { get; init; }
			public required int WorldX { get; init; }
			public required Part Part { get; init; }
		}
	}

	public const int TURN_DURATION = 2;
	
	internal static readonly Suspended Instance = new();
	
	public static CustomPartTraits.ITraitEntry Trait { get; private set; } = null!;
	private static ISpriteEntry Icon = null!;

	private static AAttack? AttackContext;

	private Suspended() : base(ModEntry.Instance.Package.Manifest.UniqueName)
	{
	}
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		Icon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/PartTraits/Suspended.png"));
		
		Trait = CustomPartTraits.RegisterTrait(package.Manifest, "Suspended", new()
		{
			Icon = _ => Icon.Sprite,
			Name = ModEntry.Instance.AnyLocalizations.Bind(["PartTrait", "Suspended", "Name"]).Localize,
			Tooltips = args => GetTooltips(args.Part.Suspended),
		});
		
		CustomPartTraits.Instance.Register(new CustomPartTraitsHook(), 0);
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.OnAfterTurn)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_OnAfterTurn_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix)),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.NormalDamage)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_NormalDamage_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.ModifyDamageDueToParts)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_ModifyDamageDueToParts_Prefix))
		);
	}

	public static IEnumerable<Tooltip> GetTooltips(int? amount = null)
		=> [
			new GlossaryTooltip($"parttrait.{ModEntry.Instance.Package.Manifest.UniqueName}::Suspended")
			{
				Icon = Icon.Sprite,
				TitleColor = Colors.parttrait,
				Title = ModEntry.Instance.Localizations.Localize(["PartTrait", "Suspended", "Name"]),
				Description = ModEntry.Instance.Localizations.Localize(["PartTrait", "Suspended", "Description"], new { Amount = amount ?? TURN_DURATION }),
			},
			new TTGlossary("action.stun"),
		];

	private static void Ship_OnAfterTurn_Postfix(Ship __instance)
	{
		foreach (var part in __instance.parts)
			if (part.Suspended > 0)
				part.Suspended--;
	}
	
	private static void AAttack_Begin_Prefix(AAttack __instance)
		=> AttackContext = __instance;

	private static void AAttack_Begin_Finalizer()
		=> AttackContext = null;

	private static void Ship_NormalDamage_Postfix(Ship __instance, State s, Combat c, int? maybeWorldGridX)
	{
		if (AttackContext is null)
			return;
		if (__instance == s.ship)
			return;
		if (maybeWorldGridX is not { } worldX)
			return;
		if (__instance.GetPartAtWorldX(worldX) is not { } part)
			return;
		if (!AttackContext.Suspend)
			return;

		part.Suspended = 2;
		if (part.stunModifier != PStunMod.unstunnable)
			AttackContext.stunEnemy = true;
		
		var args = new IHook.OnSuspendArgs
		{
			State = s,
			Combat = c,
			Ship = __instance,
			WorldX = worldX,
			Part = part,
		};

		foreach (var hook in Instance)
			hook.OnSuspend(args);
	}

	private static void Ship_ModifyDamageDueToParts_Prefix(ref int incomingDamage, Part part)
	{
		if (part.Suspended <= 0)
			return;
		incomingDamage++;
	}

	private sealed class CustomPartTraitsHook : CustomPartTraits.IHook
	{
		public void ModifyCustomPartTraits(CustomPartTraits.IHook.ModifyCustomPartTraitsArgs args)
		{
			if (args.Part.Suspended <= 0)
				return;
			args.Traits.Add(Trait);
		}
	}
}

public sealed class SuspendAction : CardAction
{
	public required bool TargetPlayer;
	public required int LocalX;

	public override void Begin(G g, State s, Combat c)
	{
		base.Begin(g, s, c);
		var target = TargetPlayer ? s.ship : c.otherShip;

		if (target.GetPartAtLocalX(LocalX) is not { } part)
		{
			timer = 0;
			return;
		}

		part.Suspended = Suspended.TURN_DURATION;
		Audio.Play(Event.Status_PowerDown);
		if (!TargetPlayer)
			c.QueueImmediate(new AStunPart { worldX = target.x + LocalX });

		var args = new Suspended.IHook.OnSuspendArgs
		{
			State = s,
			Combat = c,
			Ship = target,
			WorldX = target.x + LocalX,
			Part = part,
		};

		foreach (var hook in Suspended.Instance)
			hook.OnSuspend(args);
	}
}

public static class SuspendedExt
{
	extension(AAttack attack)
	{
		public bool Suspend
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<bool>(attack, "Suspend");
			set
			{
				if (value)
					ModEntry.Instance.Helper.ModData.SetModData(attack, "Suspend", true);
				else
					ModEntry.Instance.Helper.ModData.RemoveModData(attack, "Suspend");
			}
		}
	}
	
	extension(Part part)
	{
		public int Suspended
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(part, "Suspended");
			set => ModEntry.Instance.Helper.ModData.SetModData(part, "Suspended", value);
		}
	}
}