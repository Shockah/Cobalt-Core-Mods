using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

public static class EmptyMidrowAttacksExt
{
	extension(AAttack attack)
	{
		public bool AllowFromEmptyMidrow
		{
			get => ModEntry.Instance.Helper.ModData.GetModDataOrDefault<bool>(attack, "AllowFromEmptyMidrow");
			set => ModEntry.Instance.Helper.ModData.SetModData(attack, "AllowFromEmptyMidrow", value);
		}
	}
}

internal sealed class EmptyMidrowAttacks : IRegisterable
{
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AAttack), nameof(AAttack.Begin)),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Prefix_High)), priority: Priority.High),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AAttack_Begin_Finalizer))
		);
	}
	
	private static void AAttack_Begin_Prefix_High(AAttack __instance, Combat c)
	{
		if (__instance.fromDroneX is not { } fromDroneX)
			return;

		ref var @object = ref CollectionsMarshal.GetValueRefOrAddDefault(c.stuff, fromDroneX, out var objectExists);
		if (!objectExists)
			@object = new FakeObject();
	}

	private static void AAttack_Begin_Finalizer(AAttack __instance, Combat c)
	{
		if (__instance.fromDroneX is not { } fromDroneX)
			return;
		if (c.stuff.GetValueOrDefault(fromDroneX) is not FakeObject)
			return;

		c.stuff.Remove(fromDroneX);
	}
	
	private sealed class FakeObject : StuffBase;
}