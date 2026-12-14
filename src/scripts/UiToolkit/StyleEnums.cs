using System.Text;

namespace HomeDockUi
{
    public enum FlexDirection { Row, Column }
    public enum Justify { FlexStart, Center, FlexEnd, SpaceBetween, SpaceAround }
    public enum Align { FlexStart, Center, FlexEnd, Stretch }

    public class StyleSheet
    {
        public FlexDirection? flexDirection;
        public Justify? justifyContent;
        public Align? alignItems;
        public int? gap;
        public int? padding;
        public int? marginTop;
        public int? marginBottom;
        public int? widthPercent;
        public int? height;
        public int? fontSize;
        public int? borderRadius;
        public string? backgroundColor;
        public string? color;
        public string? border;
        public string? customCss;

        public string ToInlineCss()
        {
            StringBuilder sb = new StringBuilder();

            if (flexDirection.HasValue)
            {
                sb.Append("display:flex;flex-direction:")
                  .Append(flexDirection.Value == FlexDirection.Row ? "row;" : "column;");
            }
            if (justifyContent.HasValue)
            {
                string val = "flex-start";
                if (justifyContent.Value == Justify.Center) val = "center";
                else if (justifyContent.Value == Justify.FlexEnd) val = "flex-end";
                else if (justifyContent.Value == Justify.SpaceBetween) val = "space-between";
                else if (justifyContent.Value == Justify.SpaceAround) val = "space-around";
                sb.Append("justify-content:").Append(val).Append(";");
            }
            if (alignItems.HasValue)
            {
                string val = "stretch";
                if (alignItems.Value == Align.FlexStart) val = "flex-start";
                else if (alignItems.Value == Align.Center) val = "center";
                else if (alignItems.Value == Align.FlexEnd) val = "flex-end";
                sb.Append("align-items:").Append(val).Append(";");
            }
            if (gap.HasValue) sb.Append("gap:").Append(gap.Value).Append("px;");
            if (padding.HasValue) sb.Append("padding:").Append(padding.Value).Append("px;");
            if (marginTop.HasValue) sb.Append("margin-top:").Append(marginTop.Value).Append("px;");
            if (marginBottom.HasValue) sb.Append("margin-bottom:").Append(marginBottom.Value).Append("px;");
            if (widthPercent.HasValue) sb.Append("width:").Append(widthPercent.Value).Append("%;");
            if (height.HasValue) sb.Append("height:").Append(height.Value).Append("px;");
            if (fontSize.HasValue) sb.Append("font-size:").Append(fontSize.Value).Append("px;");
            if (borderRadius.HasValue) sb.Append("border-radius:").Append(borderRadius.Value).Append("px;");
            if (!string.IsNullOrEmpty(backgroundColor)) sb.Append("background:").Append(backgroundColor).Append(";");
            if (!string.IsNullOrEmpty(color)) sb.Append("color:").Append(color).Append(";");
            if (!string.IsNullOrEmpty(border)) sb.Append("border:").Append(border).Append(";");
            if (!string.IsNullOrEmpty(customCss)) sb.Append(customCss);

            return sb.ToString();
        }
    }
}
