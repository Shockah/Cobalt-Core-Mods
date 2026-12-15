using System.Linq;
using FSPRO;

namespace Shockah.NewLight;

internal sealed class ReduceAbilityCooldownsAction : CardAction
{
	public string? AbilityType;
	public string? ExcludeAbilityType;
	public int Amount;
	
	public override void Begin(G g, State s, Combat c)
	{
		base.Begin(g, s, c);

		var abilitiesToCharge = c.Abilities
			.Where(card => AbilityType is null || Abilities.GetAbilityType(card.Key()) == AbilityType)
			.Where(card => ExcludeAbilityType is null || Abilities.GetAbilityType(card.Key()) != ExcludeAbilityType)
			.Where(card => Abilities.GetCooldown(s, c, card) > 0)
			.ToList();

		if (abilitiesToCharge.Count == 0)
		{
			timer = 0;
			return;
		}

		foreach (var card in abilitiesToCharge)
		{
			if (Amount == int.MaxValue)
				Abilities.SetCurrentCooldown(s, c, card, 0);
			else
				Abilities.SetCurrentCooldown(s, c, card, Abilities.GetCurrentCooldown(s, c, card) - Amount);
		}
		Audio.Play(Event.Status_PowerUp);
	}
}