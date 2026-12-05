using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

public static class OffsetAttacksExt
{
	extension(AAttack attack)
	{
		public int AttackOffset
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<int>(attack, "AttackOffset");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "AttackOffset", value);
		}
	}
}

internal sealed class OffsetAttacks : IRegisterable
{
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.GetFromX)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_GetFromX_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix_VeryHigh)), priority: Priority.VeryHigh),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer))
		);
	}

	private static void AAttack_GetFromX_Postfix(AAttack __instance, ref int? __result)
		=> __result += __instance.AttackOffset;
	
	private static void AAttack_Begin_Prefix_VeryHigh(AAttack __instance, Combat c, out int? __state)
	{
		__state = __instance.fromDroneX;
		var attackOffset = __instance.AttackOffset;
		if (attackOffset == 0)
			return;
		if (__instance.fromDroneX is not { } fromDroneX)
			return;

		var newFromDroneX = fromDroneX + attackOffset;
		__instance.fromDroneX = newFromDroneX;
		if (!c.stuff.ContainsKey(newFromDroneX))
			c.stuff[fromDroneX] = new FakeObject();
	}

	private static void AAttack_Begin_Finalizer(AAttack __instance, Combat c, in int? __state)
	{
		if (__instance.fromDroneX is { } fromDroneX && c.stuff.GetValueOrDefault(fromDroneX) is FakeObject)
			c.stuff.Remove(fromDroneX);
		__instance.fromDroneX = __state;
	}
	
	private sealed class FakeObject : StuffBase;
}