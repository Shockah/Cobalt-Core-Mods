using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json;
using Nickel;

namespace Shockah.Kokoro;

partial class ApiImplementation
{
	partial class V2Api
	{
		public IKokoroApi.IV2.IOnTurnEndApi OnTurnEnd { get; } = new OnTurnEndApi();
		
		public sealed class OnTurnEndApi : IKokoroApi.IV2.IOnTurnEndApi
		{
			public IKokoroApi.IV2.IOnTurnEndApi.IOnTurnEndAction? AsAction(CardAction action)
				=> action as IKokoroApi.IV2.IOnTurnEndApi.IOnTurnEndAction;

			public IKokoroApi.IV2.IOnTurnEndApi.IOnTurnEndAction MakeAction(CardAction action)
				=> new OnTurnEndManager.TriggerAction { Action = action };
		}
	}
}

internal sealed class OnTurnEndManager : IKokoroApi.IV2.IWrappedActionsApi.IHook
{
	internal static readonly OnTurnEndManager Instance = new();
	
	private static ISpriteEntry ActionIcon = null!;

	internal static void Setup(IHarmony harmony)
	{
		ActionIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/OnTurnEnd.png"));

		harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(AEndTurn), nameof(AEndTurn.Begin)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(AEndTurn_Begin_Prefix))
		);
		harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Card), nameof(Card.RenderAction)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Card_RenderAction_Prefix))
		);
	}
	
	public IEnumerable<CardAction>? GetWrappedCardActions(IKokoroApi.IV2.IWrappedActionsApi.IHook.IGetWrappedCardActionsArgs args)
		=> args.Action is TriggerAction triggerAction ? [triggerAction.Action] : null;

	private static void AEndTurn_Begin_Prefix(State s, Combat c)
	{
		if (c.cardActions.Any(a => a is AEndTurn))
			return;
		
		var actions = new List<CardAction>();
		foreach (var card in c.hand)
		{
			var meta = card.GetMeta();
			if (s.CharacterIsMissing(meta.deck))
				continue;
			
			foreach (var action in card.GetActionsOverridden(s, c))
			{
				var currentAction = action;
				if (currentAction.disabled)
					continue;

				if (currentAction is AHidden hiddenAction)
				{
					currentAction = hiddenAction.Action;
					if (currentAction.disabled)
						continue;
				}
				if (currentAction is ASpoofed spoofedAction)
				{
					currentAction = spoofedAction.RealAction;
					if (currentAction.disabled)
						continue;
				}

				if (currentAction is not TriggerAction triggerAction)
					continue;
			
				currentAction = triggerAction.Action;
				currentAction.whoDidThis = meta.deck;
				ActionInfoManager.SetSourceCardId(currentAction, card.uuid);
				actions.Add(currentAction);
			}
		}
		c.QueueImmediate(actions);
	}

	private static bool Card_RenderAction_Prefix(G g, State state, CardAction action, bool dontDraw, int shardAvailable, int stunChargeAvailable, int bubbleJuiceAvailable, ref int __result)
	{
		if (action is not TriggerAction triggerAction)
			return true;

		if (!triggerAction.ShowOnTurnEndIcon)
		{
			__result = Card.RenderAction(g, state, triggerAction.Action, dontDraw, shardAvailable, stunChargeAvailable, bubbleJuiceAvailable);
			return false;
		}

		var oldActionDisabled = triggerAction.Action.disabled;
		triggerAction.Action.disabled = triggerAction.disabled;

		var position = g.Push(rect: new()).rect.xy;
		var initialX = (int)position.x;

		if (!dontDraw)
			Draw.Sprite(ActionIcon.Sprite, position.x, position.y, color: action.disabled ? Colors.disabledIconTint : Colors.white);
		position.x += 10;

		g.Push(rect: new(position.x - initialX, 0));
		position.x += Card.RenderAction(g, state, triggerAction.Action, dontDraw, shardAvailable, stunChargeAvailable, bubbleJuiceAvailable);
		g.Pop();

		__result = (int)position.x - initialX;
		g.Pop();
		triggerAction.Action.disabled = oldActionDisabled;

		return false;
	}

	internal sealed class TriggerAction : CardAction, IKokoroApi.IV2.IOnTurnEndApi.IOnTurnEndAction
	{
		public required CardAction Action { get; set; }
		public bool ShowOnTurnEndIcon { get; set; } = true;
		public bool ShowOnTurnEndTooltip { get; set; } = true;

		[JsonIgnore]
		public CardAction AsCardAction
			=> this;

		public override Icon? GetIcon(State s)
			=> new(ActionIcon.Sprite, null, Colors.textMain);

		public override List<Tooltip> GetTooltips(State s)
			=> [
				.. ShowOnTurnEndTooltip ? [new GlossaryTooltip($"action.{GetType().Namespace!}::OnTurnEnd")
				{
					Icon = ActionIcon.Sprite,
					TitleColor = Colors.action,
					Title = ModEntry.Instance.Localizations.Localize(["onTurnEnd", "name"]),
					Description = ModEntry.Instance.Localizations.Localize(["onTurnEnd", "description"]),
				}] : new List<Tooltip>(),
				.. Action.GetTooltips(s)
			];

		public override void Begin(G g, State s, Combat c)
		{
			base.Begin(g, s, c);
			timer = 0;
		}
		
		public IKokoroApi.IV2.IOnTurnEndApi.IOnTurnEndAction SetAction(CardAction value)
		{
			this.Action = value;
			return this;
		}

		public IKokoroApi.IV2.IOnTurnEndApi.IOnTurnEndAction SetShowOnTurnEndIcon(bool value)
		{
			this.ShowOnTurnEndIcon = value;
			return this;
		}

		public IKokoroApi.IV2.IOnTurnEndApi.IOnTurnEndAction SetShowOnTurnEndTooltip(bool value)
		{
			this.ShowOnTurnEndTooltip = value;
			return this;
		}
	}
}