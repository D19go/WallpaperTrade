using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace wallpaperTrade;

// Desenha a alça e o painel da barra lateral. É usado tanto pelo serviço (que mostra por cima das outras telas)
// quanto pela pré-visualização na tela de configuração, para as duas ficarem sempre iguais.
public static class PanelRenderer
{
    public static View BuildHandleVisual(Context context, int widthPx, int heightPx, bool right)
    {
        float radius = widthPx;
        var visual = new View(context);
        var shape = new GradientDrawable();
        shape.SetColor(PanelSettings.WithAlpha(PanelSettings.HandleColor(context), PanelSettings.HandleOpacity(context)));
        shape.SetCornerRadii(right ? new[] { radius, radius, 0f, 0f, 0f, 0f, radius, radius } : new[] { 0f, 0f, radius, radius, radius, radius, 0f, 0f });
        visual.Background = shape;
        visual.LayoutParameters = new FrameLayout.LayoutParams(widthPx, heightPx, right ? GravityFlags.Right : GravityFlags.Left);
        return visual;
    }

    // Caixa do painel com os atalhos. maxHeightPx limita a altura (o conteúdo rola se passar).
    public static FrameLayout BuildPanel(Context context, List<PanelItem> items, int maxHeightPx, Action<PanelItem>? onClick, out int widthPx, out int heightPx)
    {
        int iconSize = Ui.Dp(context, PanelSettings.IconSizeDp(context));
        int cellMargin = Ui.Dp(context, 7);
        int padding = Ui.Dp(context, 10);
        float corner = Ui.Dp(context, 22);

        widthPx = iconSize + 2 * cellMargin + 2 * padding;
        int contentHeight = Math.Max(1, items.Count) * (iconSize + 2 * cellMargin) + 2 * padding;
        heightPx = Math.Clamp(contentHeight, iconSize + 2 * padding, maxHeightPx);

        var box = new FrameLayout(context);

        var background = new GradientDrawable();
        background.SetCornerRadius(corner);
        background.SetColor(PanelSettings.PanelColor(context));
        box.Background = background;
        box.OutlineProvider = new RoundOutline(corner);
        box.ClipToOutline = true;
        box.Alpha = Math.Max(20, PanelSettings.PanelOpacity(context)) / 100f;

        string? panelImage = PanelSettings.ImagePath(context, "panel");

        if (panelImage != null)
        {
            var bg = new ImageView(context);
            bg.SetScaleType(ImageView.ScaleType.CenterCrop);
            bg.SetImageBitmap(ImageHelper.LoadThumbnail(panelImage, 900));
            box.AddView(bg, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        }

        var column = new LinearLayout(context) { Orientation = Android.Widget.Orientation.Vertical };
        column.SetPadding(padding, padding, padding, padding);

        if (items.Count == 0)
        {
            var empty = new TextView(context) { Text = "Sem atalhos", TextSize = 12, Gravity = GravityFlags.Center };
            empty.SetTextColor(Color.White);
            column.AddView(empty);
        }

        foreach (var item in items)
        {
            var cell = BuildCell(context, item, iconSize);

            if (onClick != null)
                cell.Click += (_, _) => onClick(item);

            column.AddView(cell, new LinearLayout.LayoutParams(iconSize, iconSize) { TopMargin = cellMargin, BottomMargin = cellMargin, LeftMargin = cellMargin, RightMargin = cellMargin });
        }

        var scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        scroll.AddView(column);
        box.AddView(scroll, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        return box;
    }

    private static FrameLayout BuildCell(Context context, PanelItem item, int size)
    {
        string mode = PanelSettings.IconBgMode(context);
        string shape = PanelSettings.IconShape(context);
        float radius = shape == "circle" ? size / 2f : shape == "square" ? 0f : size * 0.28f;

        var cell = new FrameLayout(context);

        if (mode == "color")
        {
            var background = new GradientDrawable();
            background.SetColor(PanelSettings.IconBgColor(context));
            background.SetCornerRadius(radius);
            cell.Background = background;
        }
        else if (mode == "image")
        {
            string? path = PanelSettings.ImagePath(context, "icon");

            if (path != null)
            {
                var image = new ImageView(context);
                image.SetScaleType(ImageView.ScaleType.CenterCrop);
                image.SetImageBitmap(ImageHelper.LoadThumbnail(path, 300));
                cell.AddView(image, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
            }
        }

        cell.OutlineProvider = new RoundOutline(radius);
        cell.ClipToOutline = true;

        int inner = (int)(size * 0.62f);
        var icon = BuildIcon(context, item, inner);

        if (icon != null)
            cell.AddView(icon, new FrameLayout.LayoutParams(inner, inner, GravityFlags.Center));

        cell.ContentDescription = item.Label;
        return cell;
    }

    private static View? BuildIcon(Context context, PanelItem item, int size)
    {
        if (item.Type == "app")
        {
            try
            {
                var image = new ImageView(context);
                image.SetImageDrawable(context.PackageManager!.GetApplicationIcon(item.Value));
                return image;
            }
            catch
            {
                return Glyph(context, "❓", size);
            }
        }

        string glyph = item.Type == "link" ? "🔗" : item.Value switch
        {
            "wallpaper" => "🖼",
            "flashlight" => "🔦",
            "settings" => "⚙",
            _ => "⭐",
        };

        return Glyph(context, glyph, size);
    }

    private static View Glyph(Context context, string text, int size)
    {
        return new TextView(context) { Text = text, Gravity = GravityFlags.Center, TextSize = size / context.Resources!.DisplayMetrics!.Density * 0.62f };
    }

    // Recorta a view em retângulo arredondado.
    public class RoundOutline : ViewOutlineProvider
    {
        private readonly float radius;

        public RoundOutline(float radius)
        {
            this.radius = radius;
        }

        public override void GetOutline(View? view, Outline? outline)
        {
            if (view == null || outline == null)
                return;

            outline.SetRoundRect(0, 0, view.Width, view.Height, radius);
        }
    }
}
