using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Nanoray.Pintail;
using Nanoray.PluginManager;
using Newtonsoft.Json;
using Nickel;
using Shockah.Kokoro;

namespace Shockah.NewLight;

internal sealed class Shiprow : IRegisterable
{
	private static readonly UK PlayerShiprowUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();
	private static readonly UK EnemyShiprowUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();

	private static readonly OrderedList<int, int> ShiprowObjectsXCache = [];
	private static readonly Dictionary<int, List<ShiprowObject>> PlayerShiprowObjectsAtXCache = [];
	private static readonly Dictionary<int, List<ShiprowObject>> EnemyShiprowObjectsAtXCache = [];
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.RenderShipsUnder)),
			prefix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_RenderShipsUnder_Prefix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Ship), nameof(Ship.RenderPartUI)),
			postfix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Ship_RenderPartUI_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AMove), nameof(AMove.Begin)),
			prefix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AMove_Begin_Prefix)),
			postfix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AMove_Begin_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.AllAssemblies()
				.First(a => (a.GetName().Name ?? a.GetName().FullName) == "Kokoro")
				.GetType("Shockah.Kokoro.DefaultDroneShiftAction")!
				.GetMethod("CanDoDroneShiftAction", AccessTools.all)!,
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Kokoro_DefaultDroneShiftAction_CanDoDroneShiftAction_Postfix))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(ADroneMove), nameof(ADroneMove.Begin)),
			postfix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(ADroneMove_Begin_Postfix))
		);
	}

	private static void Combat_RenderShipsUnder_Prefix(Combat __instance, G g)
	{
		g.Push(null, default(Rect) + Combat.arenaPos + __instance.GetCamOffset());
		RenderShiprow(__instance.PlayerShiprow, PlayerShiprowObjectsAtXCache, PlayerShiprowUk, g.state.ship);
		RenderShiprow(__instance.EnemyShiprow, EnemyShiprowObjectsAtXCache, EnemyShiprowUk, __instance.otherShip);
		g.Pop();

		void RenderShiprow(List<ShiprowObject> objects, Dictionary<int, List<ShiprowObject>> objectsAtXCache, UK uiKey, Ship ship)
		{
			ShiprowObjectsXCache.Clear();
			foreach (var cacheList in objectsAtXCache.Values)
				cacheList.Clear();

			foreach (var @object in objects)
			{
				var minX = Math.Min(@object.X1, @object.X2);
				var maxX = Math.Max(@object.X1, @object.X2);

				for (var x = minX; x <= maxX; x++)
				{
					ref var objectsAtX = ref CollectionsMarshal.GetValueRefOrAddDefault(objectsAtXCache, x, out var objectsAtXExists);
					if (objectsAtXExists)
						objectsAtX!.Clear();
					else
						objectsAtX = [];
					objectsAtX.Add(@object);
					ShiprowObjectsXCache.Add(x, x);
				}
			}

			foreach (var x in ShiprowObjectsXCache)
			{
				if (!objectsAtXCache.TryGetValue(x, out var objectsAtX))
					continue;
				
				var box = g.Push(rect: new Rect(x * 16, ship.isPlayerShip ? 85 : 11, 16, 34));
				foreach (var @object in objectsAtX)
					@object.RenderBackground(g, box.rect, x);
				g.Pop();
			}

			foreach (var x in ShiprowObjectsXCache)
			{
				if (!objectsAtXCache.TryGetValue(x, out var objectsAtX))
					continue;
				
				var box = g.Push(new UIKey(uiKey, x), new Rect(x * 16, ship.isPlayerShip ? 85 : 11, 16, 34));
				if (box.rect.x is > 60 and < 464 && ship.GetPartAtWorldX(x) is null && box.IsHover())
					g.tooltips.Add(box.rect.xy + new Vec(16, 24), objectsAtX.SelectMany(o => o.GetTooltips(g, x)));
				foreach (var @object in objectsAtX)
					@object.RenderObject(g, box.rect, x);
				g.Pop();
			}
		}
	}

	private static void Ship_RenderPartUI_Postfix(Ship __instance, G g, Combat? combat, int localX, string keyPrefix)
	{
		if (combat is null)
			return;
		if (g.boxes.LastOrDefault(b => b.key?.k == StableUK.part && b.key?.v == localX && b.key?.str == keyPrefix) is not { } box)
			return;
		if (!box.IsHover())
			return;

		var worldX = __instance.x + localX;
		var shiprow = __instance.isPlayerShip ? combat.PlayerShiprow : combat.EnemyShiprow;
		var tooltips = shiprow
			.Where(@object =>
			{
				var minX = Math.Min(@object.X1, @object.X2);
				var maxX = Math.Max(@object.X1, @object.X2);
				return worldX >= minX && worldX <= maxX;
			})
			.SelectMany(o => o.GetTooltips(g, worldX));
		
		g.tooltips.Add(g.tooltips.pos, tooltips);
	}

	private static void AMove_Begin_Prefix(AMove __instance, State s, Combat c, out int __state)
	{
		var target = __instance.targetPlayer ? s.ship : c.otherShip;
		__state = target.x;
	}

	private static void AMove_Begin_Postfix(AMove __instance, G g, State s, Combat c, in int __state)
	{
		var target = __instance.targetPlayer ? s.ship : c.otherShip;
		if (__state == target.x)
			return;

		var shiprow = __instance.targetPlayer ? c.PlayerShiprow : c.EnemyShiprow;
		ShiprowObjectsXCache.Clear();

		foreach (var @object in shiprow)
		{
			var minX = Math.Min(@object.X1, @object.X2);
			var maxX = Math.Max(@object.X1, @object.X2);
			
			for (var x = minX; x <= maxX; x++)
				ShiprowObjectsXCache.Add(x, x);
		}

		HandlePickupDuringMove(__state);

		void HandlePickupDuringMove(int oldX)
		{
			if (__instance.isTeleport)
				HandleCollisionAt(target.x);

			var direction = Math.Sign(target.x - oldX);
			for (var midMoveX = oldX + direction; midMoveX <= target.x; midMoveX++)
				HandleCollisionAt(midMoveX);
		}

		void HandleCollisionAt(int shipWorldX)
		{
			for (var partIndex = 0; partIndex < target.parts.Count; partIndex++)
			{
				var part = target.parts[partIndex];
				if (part.type == PType.empty)
					continue;

				var worldX = shipWorldX + partIndex;

				for (var objectIndex = 0; objectIndex < shiprow.Count; objectIndex++)
				{
					var @object = shiprow[objectIndex];
					var minX = Math.Min(@object.X1, @object.X2);
					var maxX = Math.Max(@object.X1, @object.X2);
					if (worldX < minX || worldX > maxX)
						continue;
					if (!@object.OnPickup(g, s, c, target))
						continue;

					shiprow.RemoveAt(objectIndex--);
				}
			}
		}
	}

	private static void Kokoro_DefaultDroneShiftAction_CanDoDroneShiftAction_Postfix(object args, ref bool __result)
	{
		if (__result)
			return;
		if (!ModEntry.Instance.Helper.Utilities.ProxyManager.TryProxy<string, IKokoroApi.IV2.IDroneShiftHookApi.IDroneShiftAction.ICanDoDroneShiftArgs>(args, "AnyMod", ModEntry.Instance.Package.Manifest.UniqueName, out var proxiedArgs))
			return;
		if (proxiedArgs.Combat.PlayerShiprow.Count == 0 && proxiedArgs.Combat.EnemyShiprow.Count == 0)
			return;

		__result = true;
	}

	private static void ADroneMove_Begin_Postfix(ADroneMove __instance, G g, State s, Combat c)
	{
		if (__instance.dir == 0)
			return;

		var direction = Math.Sign(__instance.dir);
		for (var i = 0; i != __instance.dir; i += direction)
		{
			MoveShiprowByOne(c.PlayerShiprow, s.ship);
			MoveShiprowByOne(c.EnemyShiprow, c.otherShip);
		}

		void MoveShiprowByOne(List<ShiprowObject> shiprow, Ship ship)
		{
			for (var objectIndex = 0; objectIndex < shiprow.Count; objectIndex++)
			{
				var @object = shiprow[objectIndex];
				@object.X1 += direction;
				@object.X2 += direction;
				
				var minX = Math.Min(@object.X1, @object.X2);
				var maxX = Math.Max(@object.X1, @object.X2);

				for (var x = minX; x <= maxX; x++)
				{
					if (!ship.HasNonEmptyPartAtWorldX(x))
						continue;
					if (!@object.OnPickup(g, s, c, ship))
						continue;
					
					shiprow.RemoveAt(objectIndex--);
					break;
				}
			}
		}
	}
}

public class ShiprowObject
{
	public int Id = Mutil.NextRandInt();
	public int X1;
	public int X2;

	[JsonIgnore]
	public int X
	{
		get => X1;
		set => X1 = X2 = value;
	}

	public virtual IEnumerable<Tooltip> GetTooltips(G g, int x) => Array.Empty<Tooltip>();
	public virtual bool OnPickup(G g, State state, Combat combat, Ship ship) => false;
	public virtual void RenderBackground(G g, Rect rect, int x) { }
	public virtual void RenderObject(G g, Rect rect, int x) { }

	public ShiprowObject CopyWithNewId()
	{
		var copy = Mutil.DeepCopy(this);
		copy.Id = Mutil.NextRandInt();
		return copy;
	}
}

public static class ShiprowExt
{
	extension(Combat combat)
	{
		public List<ShiprowObject> PlayerShiprow
			=> ModEntry.Instance.Helper.ModData.ObtainModData<List<ShiprowObject>>(combat, "PlayerShiprow");
		
		public List<ShiprowObject> EnemyShiprow
			=> ModEntry.Instance.Helper.ModData.ObtainModData<List<ShiprowObject>>(combat, "EnemyShiprow");
	}
}