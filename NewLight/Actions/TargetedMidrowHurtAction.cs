using FSPRO;
using Shockah.Shared;

namespace Shockah.NewLight;

public sealed class TargetedMidrowHurtAction : CardAction
{
	public bool FromPlayer = true;
	public required int WorldX;
	public int Damage = 1;
	
	public override void Begin(G g, State s, Combat c)
	{
		base.Begin(g, s, c);

		if (!c.stuff.TryGetValue(WorldX, out var @object))
		{
			timer = 0;
			return;
		}
	
		var isInvincible = @object.Invincible();
		foreach (var artifact in s.EnumerateAllArtifacts())
		{
			if (artifact.ModifyDroneInvincibility(s, c, @object) == true)
			{
				isInvincible = true;
				artifact.Pulse();
			}
		}
	
		var damageDone = new DamageDone
		{
			hitShield = @object.bubbleShield,
			hitHull = !@object.bubbleShield,
		};
		var raycastResult = new RaycastResult
		{
			hitDrone = true,
			worldX = WorldX
		};
		EffectSpawnerExt.HitEffect(g, !FromPlayer, raycastResult, damageDone);
	
		if (@object.bubbleShield)
		{
			@object.bubbleShield = false;
			Audio.Play(Event.Hits_ShieldPop);
		}
		else if (isInvincible)
		{
			c.QueueImmediate(@object.GetActionsOnShotWhileInvincible(s, c, FromPlayer, Damage));
		}
		else
		{
			c.DestroyDroneAt(s, WorldX, FromPlayer);
		}
	}
}