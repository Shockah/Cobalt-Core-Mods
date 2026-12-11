using System.Collections.Generic;
using Shockah.Kokoro;

namespace Shockah.NewLight;

internal sealed class ProgressStatusInfoRenderer : IKokoroApi.IV2.IStatusRenderingApi.IStatusInfoRenderer
{
	public int SegmentWidth = 2;
	public int HorizontalSpacing = 1;
	
	public IList<Color> Segments = [];
	public IList<Color> ProgressSegments = [];
		
	public int Render(IKokoroApi.IV2.IStatusRenderingApi.IStatusInfoRenderer.IRenderArgs args)
	{
		if (Segments.Count == 0)
			return -1;
		
		const int xOffset = 2;
		
		var totalWidth = Segments.Count * SegmentWidth + (Segments.Count - 1) * HorizontalSpacing;

		if (!args.DontRender)
		{
			var height = ProgressSegments.Count == 0 ? 5 : 3;
			for (var i = 0; i < Segments.Count; i++)
				Draw.Rect(args.Position.x + xOffset + (SegmentWidth + HorizontalSpacing) * i, args.Position.y, SegmentWidth, height, Segments[i]);

			if (ProgressSegments.Count != 0)
			{
				var totalProgressWidthWithoutSeparators = totalWidth - ProgressSegments.Count + 1;
				var spreadProgressWidth = totalProgressWidthWithoutSeparators / ProgressSegments.Count;
				var longerProgressSegments = totalProgressWidthWithoutSeparators % ProgressSegments.Count;

				var progressSegmentOffset = 0;
				for (var i = 0; i < ProgressSegments.Count; i++)
				{
					var progressSegmentWidth = spreadProgressWidth;
					if (longerProgressSegments > i)
						progressSegmentWidth++;
					
					Draw.Rect(args.Position.x + xOffset + progressSegmentOffset, args.Position.y + 4, progressSegmentWidth, 1, ProgressSegments[i]);
					progressSegmentOffset += progressSegmentWidth + 1;
				}
			}
		}
		
		return xOffset + totalWidth;
	}
}