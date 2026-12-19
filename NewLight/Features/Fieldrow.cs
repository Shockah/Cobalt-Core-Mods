using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Nanoray.Pintail;
using Nanoray.PluginManager;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Nickel;
using Shockah.Kokoro;

namespace Shockah.NewLight;

[JsonConverter(typeof(StringEnumConverter))]
public enum FieldrowType
{
	Player, Enemy, Mid
}

internal sealed class Fieldrow : IRegisterable
{
	public static readonly Color Color = new("B5F759");
	
	private static readonly OrderedList<int, int> FieldrowObjectsXCache = [];
	private static readonly Dictionary<int, List<FieldrowObject>> FieldrowObjectsAtXCache = [];
	private static readonly Dictionary<FieldrowType, UK> FieldrowUk = [];
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Combat), nameof(Combat.Update)),
			prefix: AccessTools.DeclaredMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Combat_Update_Prefix))
		);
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

	public static IEnumerable<Tooltip> GetTooltips()
		=> [
			new GlossaryTooltip($"fieldrow.{ModEntry.Instance.Package.Manifest.UniqueName}")
			{
				TitleColor = Color,
				Title = ModEntry.Instance.Localizations.Localize(["Feature", "Fieldrow", "Name"]),
				Description = ModEntry.Instance.Localizations.Localize(["Feature", "Fieldrow", "Description"]),
			},
		];

	private static void Combat_Update_Prefix(Combat __instance)
	{
		foreach (var fieldrowType in Enum.GetValues<FieldrowType>())
			foreach (var @object in __instance.GetFieldrow(fieldrowType))
				@object.FieldrowType = fieldrowType;
	}

	private static void Combat_RenderShipsUnder_Prefix(Combat __instance, G g)
	{
		g.Push(null, default(Rect) + Combat.arenaPos + __instance.GetCamOffset());
		foreach (var fieldrowType in Enum.GetValues<FieldrowType>())
			RenderFieldrow(fieldrowType);
		g.Pop();

		void RenderFieldrow(FieldrowType fieldrowType)
		{
			var fieldrow = __instance.GetFieldrow(fieldrowType);
			var ship = __instance.GetShipForFieldrow(g.state, fieldrowType);
			
			ref var fieldrowUk = ref CollectionsMarshal.GetValueRefOrAddDefault(FieldrowUk, fieldrowType, out var fieldrowUkExists);
			if (!fieldrowUkExists)
				fieldrowUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();
			
			FieldrowObjectsXCache.Clear();
			foreach (var cacheList in FieldrowObjectsAtXCache.Values)
				cacheList.Clear();

			foreach (var @object in fieldrow)
			{
				var minX = Math.Min(@object.X1, @object.X2);
				var maxX = Math.Max(@object.X1, @object.X2);

				for (var x = minX; x <= maxX; x++)
				{
					ref var objectsAtX = ref CollectionsMarshal.GetValueRefOrAddDefault(FieldrowObjectsAtXCache, x, out var objectsAtXExists);
					if (objectsAtXExists)
						objectsAtX!.Clear();
					else
						objectsAtX = [];
					objectsAtX.Add(@object);
					FieldrowObjectsXCache.Add(x, x);
				}
			}

			var yOffset = ship?.isPlayerShip switch
			{
				true => 85,
				false => 11,
				null => 47
			};

			foreach (var x in FieldrowObjectsXCache)
			{
				if (!FieldrowObjectsAtXCache.TryGetValue(x, out var objectsAtX))
					continue;
				
				var box = g.Push(rect: new Rect(x * 16, yOffset, 16, 34));
				foreach (var @object in objectsAtX)
					@object.RenderBackground(g, box.rect, x);
				g.Pop();
			}

			foreach (var x in FieldrowObjectsXCache)
			{
				if (!FieldrowObjectsAtXCache.TryGetValue(x, out var objectsAtX))
					continue;
				
				var box = g.Push(new UIKey(fieldrowUk, x), new Rect(x * 16, yOffset, 16, 34));
				if (box.rect.x is > 60 and < 464 && ship?.GetPartAtWorldX(x) is null && box.IsHover())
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
		var fieldrow = combat.GetFieldrow(__instance.FieldrowType);
		var tooltips = fieldrow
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

		var fieldrow = c.GetFieldrow(target.FieldrowType);
		FieldrowObjectsXCache.Clear();

		foreach (var @object in fieldrow)
		{
			var minX = Math.Min(@object.X1, @object.X2);
			var maxX = Math.Max(@object.X1, @object.X2);
			
			for (var x = minX; x <= maxX; x++)
				FieldrowObjectsXCache.Add(x, x);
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

				for (var objectIndex = 0; objectIndex < fieldrow.Count; objectIndex++)
				{
					var @object = fieldrow[objectIndex];
					var minX = Math.Min(@object.X1, @object.X2);
					var maxX = Math.Max(@object.X1, @object.X2);
					if (worldX < minX || worldX > maxX)
						continue;
					if (!@object.OnPickup(g, s, c, target))
						continue;

					fieldrow.RemoveAt(objectIndex--);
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
		if (proxiedArgs.Combat.PlayerFieldrow.Count == 0 && proxiedArgs.Combat.EnemyFieldrow.Count == 0 && proxiedArgs.Combat.MidFieldrow.Count == 0)
			return;

		__result = true;
	}

	private static void ADroneMove_Begin_Postfix(ADroneMove __instance, G g, State s, Combat c)
	{
		if (__instance.dir == 0)
			return;

		var direction = Math.Sign(__instance.dir);
		for (var i = 0; i != __instance.dir; i += direction)
			foreach (var fieldrowType in Enum.GetValues<FieldrowType>())
				MoveFieldrowByOne(fieldrowType);

		void MoveFieldrowByOne(FieldrowType type)
		{
			var fieldrow = c.GetFieldrow(type);
			var ship = c.GetShipForFieldrow(s, type);
			
			for (var objectIndex = 0; objectIndex < fieldrow.Count; objectIndex++)
			{
				var @object = fieldrow[objectIndex];
				@object.X1 += direction;
				@object.X2 += direction;
				
				if (ship is null)
					continue;
				
				var minX = Math.Min(@object.X1, @object.X2);
				var maxX = Math.Max(@object.X1, @object.X2);

				for (var x = minX; x <= maxX; x++)
				{
					if (!ship.HasNonEmptyPartAtWorldX(x))
						continue;
					if (!@object.OnPickup(g, s, c, ship))
						continue;
					
					fieldrow.RemoveAt(objectIndex--);
					break;
				}
			}
		}
	}
}

public class FieldrowObject
{
	public int Id = Mutil.NextRandInt();
	public FieldrowType FieldrowType;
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

	public FieldrowObject CopyWithNewId()
	{
		var copy = Mutil.DeepCopy(this);
		copy.Id = Mutil.NextRandInt();
		return copy;
	}
}

public static class FieldrowExt
{
	extension(Combat combat)
	{
		public List<FieldrowObject> PlayerFieldrow
			=> ModEntry.Instance.Helper.ModData.ObtainModData<List<FieldrowObject>>(combat, "PlayerFieldrow");
		
		public List<FieldrowObject> EnemyFieldrow
			=> ModEntry.Instance.Helper.ModData.ObtainModData<List<FieldrowObject>>(combat, "EnemyFieldrow");
		
		public List<FieldrowObject> MidFieldrow
			=> ModEntry.Instance.Helper.ModData.ObtainModData<List<FieldrowObject>>(combat, "MidFieldrow");

		public List<FieldrowObject> GetFieldrow(FieldrowType type)
			=> type switch
			{
				FieldrowType.Player => combat.PlayerFieldrow,
				FieldrowType.Enemy => combat.EnemyFieldrow,
				FieldrowType.Mid => combat.MidFieldrow,
				_ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
			};

		public Ship? GetShipForFieldrow(State state, FieldrowType type)
			=> type switch
			{
				FieldrowType.Player => state.ship,
				FieldrowType.Enemy => combat.otherShip,
				FieldrowType.Mid => null,
				_ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
			};
	}

	extension(Ship ship)
	{
		public FieldrowType FieldrowType
			=> ship.isPlayerShip ? FieldrowType.Player : FieldrowType.Enemy;
	}
}