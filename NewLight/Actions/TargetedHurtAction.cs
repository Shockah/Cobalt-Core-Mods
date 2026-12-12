using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class TargetedHurtAction : CardAction
{
	public required bool TargetPlayer;
	public required int WorldX;
	public required int Damage;

	public override void Begin(G g, State s, Combat c)
	{
		var target = TargetPlayer ? s.ship : c.otherShip;
		
		var damageDone = target.NormalDamage(s, c, Damage, WorldX);
		var raycastResult = new RaycastResult
		{
			hitShip = true,
			worldX = WorldX,
		};
		EffectSpawnerExt.HitEffect(g, TargetPlayer, raycastResult, damageDone);
		
		if (!TargetPlayer)
		{
			var part = target.GetPartAtWorldX(WorldX);
			foreach (var artifact in s.EnumerateAllArtifacts())
				artifact.OnEnemyGetHit(s, c, part);
		}
	}
}