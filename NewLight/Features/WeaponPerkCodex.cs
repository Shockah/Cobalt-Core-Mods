using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using daisyowl.text;
using FSPRO;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using Microsoft.Xna.Framework.Graphics;
using Nanoray.PluginManager;
using Nanoray.Shrike;
using Nanoray.Shrike.Harmony;
using Nickel;
using Shockah.Shared;

namespace Shockah.NewLight;

internal sealed class WeaponPerkCodex : IRegisterable
{
	private const double MENU_ITEM_SPACING = 21;
	private static readonly UK CodexWeaponPerksUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();
	private static readonly UK CodexWeaponPerksBackUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();
	private static readonly UK LegendaryWeaponCardUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();
	private static readonly UK LegendaryWeaponPerkUk = ModEntry.Instance.Helper.Utilities.ObtainEnumCase<UK>();
	
	private static ISpriteEntry WeaponPerkComboPossibleIcon = null!;
	private static ISpriteEntry WeaponPerkComboImpossibleIcon = null!;

	private static bool RenderingCodex;
	private static Codex? LastCodexRoute;
	private static double? ArtifactsMenuItemBaseYOffset;
	
	public static void Register(IPluginPackage<IModManifest> package, IModHelper helper)
	{
		WeaponPerkComboPossibleIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/UI/WeaponPerkComboPossible.png"));
		WeaponPerkComboImpossibleIcon = ModEntry.Instance.Helper.Content.Sprites.RegisterSprite(ModEntry.Instance.Package.PackageRoot.GetRelativeFile("assets/UI/WeaponPerkComboImpossible.png"));
		
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(Codex), nameof(Codex.Render)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Codex_Render_Prefix)),
			finalizer: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Codex_Render_Finalizer)),
			transpiler: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(Codex_Render_Transpiler))
		);
		ModEntry.Instance.Harmony.Patch(
			original: AccessTools.DeclaredMethod(typeof(SharedArt), nameof(SharedArt.MenuItem)),
			prefix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(SharedArt_MenuItem_Prefix)),
			postfix: new HarmonyMethod(MethodBase.GetCurrentMethod()!.DeclaringType!, nameof(SharedArt_MenuItem_Postfix))
		);
	}

	private static void Codex_Render_Prefix(Codex __instance)
	{
		LastCodexRoute = __instance;
		RenderingCodex = true;
	}

	private static void Codex_Render_Finalizer()
		=> RenderingCodex = false;
	
	[SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
	private static IEnumerable<CodeInstruction> Codex_Render_Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase originalMethod)
	{
		try
		{
			var elements = instructions.ToList();

			var titleYOffsetInstructionIndex = new SequenceBlockMatcher<CodeInstruction>(elements)
				.Find(ILMatches.Ldstr("codex.title"))
				.Find(ILMatches.Ldsfld(nameof(DB.stapler)))
				.Find(SequenceBlockMatcherFindOccurence.Last, SequenceMatcherRelativeBounds.Before, ILMatches.Instruction(OpCodes.Ldc_R8))
				.Index();

			var titleYOffset = (double)elements[titleYOffsetInstructionIndex].operand;
			elements[titleYOffsetInstructionIndex].operand = titleYOffset - Math.Ceiling(MENU_ITEM_SPACING / 2);

			return elements;
		}
		catch (Exception ex)
		{
			ModEntry.Instance.Logger.LogError("Could not patch method {DeclaringType}::{Method} - {Mod} probably won't work.\nReason: {Exception}", originalMethod.DeclaringType, originalMethod, ModEntry.Instance.Package.Manifest.GetDisplayName(@long: false), ex);
			return instructions;
		}
	}

	private static void SharedArt_MenuItem_Prefix(ref Vec v, UIKey key)
	{
		if (!RenderingCodex)
			return;
		if (key == CodexWeaponPerksUk)
			return;

		if (key == StableUK.codex_artifacts)
			ArtifactsMenuItemBaseYOffset = v.y;

		if (ArtifactsMenuItemBaseYOffset is null)
			return;

		var isBelow = v.y > ArtifactsMenuItemBaseYOffset;
		var offset = MENU_ITEM_SPACING / 2 * (isBelow ? 1 : -1);
		v.y = Math.Floor(v.y + offset);
	}

	private static void SharedArt_MenuItem_Postfix(G g, Vec v, int width, bool isBig, UIKey key)
	{
		if (!RenderingCodex)
			return;
		if (key != StableUK.codex_artifacts)
			return;

		SharedArt.MenuItem(g, new Vec(v.x, v.y + MENU_ITEM_SPACING), width, isBig, CodexWeaponPerksUk, "WEAPON PERKS", CodexOnMouseDownHandler.Instance);
	}

	private sealed class CodexOnMouseDownHandler : OnMouseDown
	{
		public static readonly CodexOnMouseDownHandler Instance = new();
		
		public void OnMouseDown(G g, Box b)
		{
			if (LastCodexRoute is null)
				return;
			if (b.key != CodexWeaponPerksUk)
				return;

			Audio.Play(Event.Click);
			LastCodexRoute._lastSelected = Input.currentGpKey;
			LastCodexRoute.subRoute = new WeaponPerkCodexRoute();
		}
	}

	private sealed class WeaponPerkCodexRoute : Route, OnMouseDown
	{
		private const double COLUMN_WIDTH = 10;
		
		private List<LegendaryWeaponCard>? LegendaryWeaponCards;
		private List<ICardTraitEntry>? LegendaryWeaponPerks;
		private Texture2D? ColumnHeadersTexture;
		
		private double Scroll;
		private double ScrollTarget;
		private int MaxScrollLength;
		
		[MemberNotNull(nameof(LegendaryWeaponCards), nameof(LegendaryWeaponPerks), nameof(ColumnHeadersTexture))]
		private void PrepareIfNeeded(G g)
		{
			if (LegendaryWeaponCards is not null && LegendaryWeaponPerks is not null && ColumnHeadersTexture is not null)
				return;

			LegendaryWeaponCards = DB.releasedCards
				.OfType<LegendaryWeaponCard>()
				.Select(card => (Card: card, Name: card.GetFullDisplayName(), Special: Ammo.GetBaseSpecialCost(card), Heavy: Ammo.GetBaseHeavyCost(card)))
				.OrderBy(e => e.Heavy > 0)
				.ThenBy(e => e.Special > 0)
				.ThenBy(e => e.Name, StringComparer.Ordinal)
				.Select(e => (LegendaryWeaponCard)e.Card.CopyWithNewId())
				.Select(card =>
				{
					card.MaybeWeaponElement = null;
					card.PerkUniqueNames = [];
					return card;
				})
				.ToList();

			LegendaryWeaponPerks = LegendaryWeaponCard.WeaponPerkConditions.Keys
				.Select(key => ModEntry.Instance.Helper.Content.Cards.LookupTraitByUniqueName(key))
				.OfType<ICardTraitEntry>()
				.Where(trait => trait.Configuration.Icon(g.state, null) is not null)
				.Select(trait => (Trait: trait, Name: trait.Configuration.Name?.Invoke(DB.currentLocale.locale)))
				.Where(e => !string.IsNullOrEmpty(e.Name))
				.OrderBy(e => e.Trait.ModOwner != ModEntry.Instance.Helper.ModRegistry.VanillaModManifest)
				.ThenBy(e => e.Name!, StringComparer.Ordinal)
				.Select(e => e.Trait)
				.ToList();

			double textScale = DB.currentLocale.isHighRes ? g.mg.PIX_SCALE : 1;
			var maxWidth = 0;
			foreach (var card in LegendaryWeaponCards)
				maxWidth = Math.Max(maxWidth, (int)Math.Ceiling(Draw.Text(card.GetFullDisplayName(), 0, 0, color: Colors.white, outline: Colors.black, extraScale: textScale, dontDraw: true).w));
			maxWidth += 2;

			ColumnHeadersTexture = TextureUtils.CreateTexture(new((int)(maxWidth * textScale), (int)(Math.Ceiling(LegendaryWeaponCards.Count * COLUMN_WIDTH) * textScale))
			{
				Actions = _ =>
				{
					for (var i = 0; i < LegendaryWeaponCards.Count; i++)
					{
						var card = LegendaryWeaponCards[i];
						var color = Ammo.GetBaseHeavyCost(card) > 0 ? Ammo.HeavyStatus.Configuration.Definition.color
							: Ammo.GetBaseSpecialCost(card) > 0 ? Ammo.SpecialStatus.Configuration.Definition.color
							: Colors.white;

						var textToDraw = card.IsDiscovered(g.state) ? card.GetFullDisplayName() : "???";
						Draw.Text(textToDraw, 1, (2 + i * COLUMN_WIDTH) * textScale, color: color, outline: Colors.black, extraScale: textScale);
					}
				},
			});
		}
		
		public override void Render(G g)
		{
			PrepareIfNeeded(g);
			ScrollUtils.ReadScrollInputAndUpdate(g.dt, MaxScrollLength, ref Scroll, ref ScrollTarget);
			
			SharedArt.DrawEngineering(g);
			
			var y = 24 + (int)Scroll;
			
			Draw.Text("WEAPON PERKS", 240, y, DB.stapler, Colors.textMain, align: TAlign.Center);
			y += 24;
			
			double textScale = DB.currentLocale.isHighRes ? g.mg.PIX_SCALE : 1;
			Draw.Sprite(
				ColumnHeadersTexture,
				g.mg.PIX_W / 2 - ColumnHeadersTexture.Height / textScale / 2,
				y + ColumnHeadersTexture.Width / textScale / textScale,
				rotation: -Math.PI / 2,
				scale: Vec.One / textScale
			);
			for (var i = 0; i < LegendaryWeaponCards.Count; i++)
			{
				var card = LegendaryWeaponCards[i];
				if (!card.IsDiscovered(g.state))
					continue;
				
				var box = g.Push(
					new UIKey(LegendaryWeaponCardUk, i),
					new Rect(
						g.mg.PIX_W / 2 - ColumnHeadersTexture.Height / textScale / 2 + i * COLUMN_WIDTH,
						y,
						COLUMN_WIDTH,
						ColumnHeadersTexture.Width / textScale / textScale
					)
				);
				
				if (box.IsHover())
					g.tooltips.Add(new Vec(box.rect.x2 + 2, box.rect.y), new TTCard { card = card, showCardTraitTooltips = true });
				
				g.Pop();
			}
			y += (int)Math.Ceiling(ColumnHeadersTexture.Width / textScale / textScale) + 3;

			for (var i = 0; i < LegendaryWeaponPerks.Count; i++)
			{
				var trait = LegendaryWeaponPerks[i];
				var traitY = y + i * 12;
				
				if (trait.Configuration.Icon(g.state, null) is { } icon)
				{
					var box = g.Push(
						new UIKey(LegendaryWeaponPerkUk, i),
						new Rect(
							g.mg.PIX_W / 2 - ColumnHeadersTexture.Height / textScale / 2 - 13,
							traitY,
							9,
							9
						)
					);
				
					Draw.Sprite(icon, box.rect.x, box.rect.y);
				
					if (box.IsHover() && trait.Configuration.Tooltips is { } tooltipsDelegate)
						g.tooltips.Add(new Vec(box.rect.x2 + 2, box.rect.y), tooltipsDelegate(g.state, null));
				
					g.Pop();
				}

				for (var j = 0; j < LegendaryWeaponCards.Count; j++)
				{
					var card = LegendaryWeaponCards[j];
					var possible = LegendaryWeaponCard.WeaponPerkConditions.TryGetValue(trait.UniqueName, out var condition) && condition(card)
					               && (!LegendaryWeaponCard.WeaponPerkElementAssignments.TryGetValue(trait.UniqueName, out var elementAssignment) || card.PossibleWeaponElements.Contains(elementAssignment));
					var possibilityIcon = possible ? WeaponPerkComboPossibleIcon : WeaponPerkComboImpossibleIcon;
					Draw.Sprite(possibilityIcon.Sprite, g.mg.PIX_W / 2 - ColumnHeadersTexture.Height / textScale / 2 + j * COLUMN_WIDTH, traitY);
				}
			}
			y += LegendaryWeaponPerks.Count * 12;
		
			SharedArt.ButtonText(
				g,
				new Vec(413, 228),
				CodexWeaponPerksBackUk,
				Loc.T("uiShared.btnBack"),
				onMouseDown: this,
				platformButtonHint: Btn.B
			);

			MaxScrollLength = y - g.mg.PIX_H + 20 - (int)Scroll;
		}

		public void OnMouseDown(G g, Box b)
		{
			if (b.key != CodexWeaponPerksBackUk)
				return;
			
			Audio.Play(Event.Click);
			g.CloseRoute(this);
		}
	}
}