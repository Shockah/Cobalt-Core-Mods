using System.Collections.Generic;
using FSPRO;

namespace Shockah.NewLight;

internal sealed class DestroyObjectAction : CardAction
{
	public required int WorldX;
	public required bool PlayerDidIt;

	public override void Begin(G g, State s, Combat c)
	{
		base.Begin(g, s, c);
		if (c.stuff.GetValueOrDefault(WorldX) is null)
		{
			timer = 0;
			return;
		}
		
		c.DestroyDroneAt(s, WorldX, PlayerDidIt);
		Audio.Play(Event.Hits_HitDrone);
	}
}