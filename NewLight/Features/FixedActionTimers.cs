using System.Reflection;
using HarmonyLib;
using Nanoray.PluginManager;
using Nickel;

namespace Shockah.NewLight;

public static class FixedActionTimersExt
{
	extension(CardAction action)
	{
		public double? FixedTimer
		{
			get => ModEntry.Instance.Helper.ModData.GetOptionalModData<double>(action, "FixedTimer");
			set
			{
				ModEntry.Instance.Helper.ModData.SetOptionalModData(action, "FixedTimer", value);
				if (value is not null)
					action.timer = value.Value;
			}
		}
	}
}

internal sealed class FixedActionTimers : IRegisterable
{
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.BeginCardAction)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_BeginCardAction_Postfix))
		);
	}

	private static void Combat_BeginCardAction_Postfix(CardAction a)
	{
		if (a.timer <= 0)
			return;
		if (a.FixedTimer is not { } fixedTimer)
			return;
		a.timer = fixedTimer;
	}
}