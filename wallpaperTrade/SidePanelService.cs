using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Hardware.Camera2;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;

namespace wallpaperTrade;

// Barra lateral própria: uma "alça" fina na borda da tela que, ao ser deslizada, abre um painel com atalhos
// (apps, jogos e funções). É desenhada por cima das outras telas (permissão "Exibir sobre outros apps").
[Service(Enabled = true, Exported = false, ForegroundServiceType = Android.Content.PM.ForegroundService.TypeSpecialUse)]
public class SidePanelService : Service
{
    public const string ShowAction = "wallpaperTrade.ACTION_SHOW_PANEL";
    public const string StopAction = "wallpaperTrade.ACTION_STOP_PANEL";
    private const string ChannelId = "side_panel_service";
    private const int NotificationId = 3;
    private static bool torchOn;

    private IWindowManager? windowManager;
    private View? handle;
    private View? panel;

    public static bool IsRunning { get; private set; }

    public static void Start(Context context, string? action = null)
    {
        var intent = new Intent(context, typeof(SidePanelService));

        if (action != null)
            intent.SetAction(action);

        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            context.StartForegroundService(intent);
        else
            context.StartService(intent);
    }

    public static void Stop(Context context)
    {
        context.StartService(new Intent(context, typeof(SidePanelService)).SetAction(StopAction));
    }

    // Reconstrói a barra com as configurações novas (se estiver ligada).
    public static void Refresh(Context context)
    {
        if (IsRunning)
            Start(context);
    }

    public override void OnCreate()
    {
        base.OnCreate();
        IsRunning = true;
        windowManager = GetSystemService(WindowService) as IWindowManager;
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent?.Action == StopAction)
        {
            RemoveAll();
            StopForeground(StopForegroundFlags.Remove);
            StopSelf();
            return StartCommandResult.NotSticky;
        }

        EnsureForeground();

        if (!Settings.CanDrawOverlays(this))
        {
            Toast.MakeText(this, "Permita \"Exibir sobre outros apps\" para a barra lateral.", ToastLength.Long)!.Show();
            StopForeground(StopForegroundFlags.Remove);
            StopSelf();
            return StartCommandResult.NotSticky;
        }

        RemoveAll();
        BuildHandle();

        if (intent?.Action == ShowAction)
            ShowPanel();

        return StartCommandResult.Sticky;
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);

        if (handle != null)
        {
            RemoveAll();
            BuildHandle();
        }
    }

    // ---------- janelas ----------

    private static WindowManagerTypes OverlayType()
    {
        return Build.VERSION.SdkInt >= BuildVersionCodes.O ? WindowManagerTypes.ApplicationOverlay : WindowManagerTypes.Phone;
    }

    private int Px(float dp) => Ui.Dp(this, dp);

    private void BuildHandle()
    {
        bool right = PanelSettings.Right(this);
        int touchWidth = Px(24);
        int handleWidth = Px(PanelSettings.HandleWidthDp(this));
        int handleHeight = Px(PanelSettings.HandleHeightDp(this));
        int screenHeight = Resources!.DisplayMetrics!.HeightPixels;
        float radius = handleWidth;

        var visual = new View(this);
        var shape = new GradientDrawable();
        shape.SetColor(PanelSettings.WithAlpha(PanelSettings.HandleColor(this), PanelSettings.HandleOpacity(this)));
        shape.SetCornerRadii(right ? new[] { radius, radius, 0f, 0f, 0f, 0f, radius, radius } : new[] { 0f, 0f, radius, radius, radius, radius, 0f, 0f });
        visual.Background = shape;

        var container = new FrameLayout(this);
        container.AddView(visual, new FrameLayout.LayoutParams(handleWidth, handleHeight, right ? GravityFlags.Right : GravityFlags.Left));

        float startX = 0;
        bool opened = false;

        container.Touch += (_, e) =>
        {
            var ev = e.Event!;

            switch (ev.Action)
            {
                case MotionEventActions.Down:
                    startX = ev.RawX;
                    opened = false;
                    break;

                case MotionEventActions.Move:
                    float inward = right ? startX - ev.RawX : ev.RawX - startX;

                    if (!opened && inward > Px(22))
                    {
                        opened = true;
                        ShowPanel();
                    }

                    break;

                case MotionEventActions.Up:
                    if (!opened && Math.Abs(ev.RawX - startX) < Px(8))
                        ShowPanel();

                    break;
            }

            e.Handled = true;
        };

        var layout = new WindowManagerLayoutParams(touchWidth, handleHeight, OverlayType(), WindowManagerFlags.NotFocusable | WindowManagerFlags.LayoutNoLimits, Format.Translucent)
        {
            Gravity = (right ? GravityFlags.Right : GravityFlags.Left) | GravityFlags.Top,
            X = 0,
            Y = Math.Max(0, (int)(screenHeight * PanelSettings.HandleYPercent(this) / 100f) - handleHeight / 2),
        };

        try
        {
            windowManager?.AddView(container, layout);
            handle = container;
        }
        catch (Exception ex)
        {
            Toast.MakeText(this, "Não foi possível mostrar a barra: " + ex.Message, ToastLength.Long)!.Show();
        }
    }

    private void ShowPanel()
    {
        if (panel != null)
            return;

        bool right = PanelSettings.Right(this);
        var items = PanelSettings.Items(this);
        int iconSize = Px(PanelSettings.IconSizeDp(this));
        int cellMargin = Px(7);
        int padding = Px(10);
        int screenHeight = Resources!.DisplayMetrics!.HeightPixels;

        var root = new FrameLayout(this);

        // Fundo escurecido: tocar nele fecha o painel.
        var scrim = new View(this);
        scrim.SetBackgroundColor(Color.Argb(90, 0, 0, 0));
        scrim.Click += (_, _) => ClosePanel();
        root.AddView(scrim, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

        int panelWidth = iconSize + 2 * cellMargin + 2 * padding;
        int contentHeight = items.Count * (iconSize + 2 * cellMargin) + 2 * padding;
        int panelHeight = Math.Clamp(contentHeight, iconSize + 2 * padding, (int)(screenHeight * 0.8f));
        float corner = Px(22);

        var box = new FrameLayout(this);

        var boxBackground = new GradientDrawable();
        boxBackground.SetCornerRadius(corner);
        boxBackground.SetColor(PanelSettings.PanelColor(this));
        box.Background = boxBackground;
        box.OutlineProvider = new RoundOutline(corner);
        box.ClipToOutline = true;
        box.Alpha = Math.Max(20, PanelSettings.PanelOpacity(this)) / 100f;

        string? panelImage = PanelSettings.ImagePath(this, "panel");

        if (panelImage != null)
        {
            var bg = new ImageView(this);
            bg.SetScaleType(ImageView.ScaleType.CenterCrop);
            bg.SetImageBitmap(ImageHelper.LoadThumbnail(panelImage, 900));
            box.AddView(bg, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        }

        var column = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
        column.SetPadding(padding, padding, padding, padding);

        if (items.Count == 0)
        {
            var empty = new TextView(this) { Text = "Sem atalhos.\nAdicione no app.", TextSize = 12, Gravity = GravityFlags.Center };
            empty.SetTextColor(Color.White);
            column.AddView(empty);
        }

        foreach (var item in items)
            column.AddView(BuildCell(item, iconSize), new LinearLayout.LayoutParams(iconSize, iconSize) { TopMargin = cellMargin, BottomMargin = cellMargin, LeftMargin = cellMargin, RightMargin = cellMargin });

        var scroll = new ScrollView(this) { VerticalScrollBarEnabled = false };
        scroll.AddView(column);
        box.AddView(scroll, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

        root.AddView(box, new FrameLayout.LayoutParams(panelWidth, panelHeight, (right ? GravityFlags.Right : GravityFlags.Left) | GravityFlags.CenterVertical));

        var layout = new WindowManagerLayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent, OverlayType(),
            WindowManagerFlags.NotFocusable | WindowManagerFlags.LayoutInScreen | WindowManagerFlags.LayoutNoLimits, Format.Translucent);

        try
        {
            windowManager?.AddView(root, layout);
            panel = root;
            box.TranslationX = right ? panelWidth : -panelWidth;
            box.Animate()!.TranslationX(0f).SetDuration(180).Start();
        }
        catch (Exception ex)
        {
            Toast.MakeText(this, "Não foi possível abrir o painel: " + ex.Message, ToastLength.Long)!.Show();
        }
    }

    private void ClosePanel()
    {
        if (panel == null)
            return;

        try { windowManager?.RemoveView(panel); } catch { }
        panel = null;
    }

    private void RemoveAll()
    {
        ClosePanel();

        if (handle != null)
        {
            try { windowManager?.RemoveView(handle); } catch { }
            handle = null;
        }
    }

    // ---------- ícones ----------

    private View BuildCell(PanelItem item, int size)
    {
        string mode = PanelSettings.IconBgMode(this);
        string shape = PanelSettings.IconShape(this);
        float radius = shape == "circle" ? size / 2f : shape == "square" ? 0f : size * 0.28f;

        var cell = new FrameLayout(this);

        if (mode == "color")
        {
            var background = new GradientDrawable();
            background.SetColor(PanelSettings.IconBgColor(this));
            background.SetCornerRadius(radius);
            cell.Background = background;
        }
        else if (mode == "image")
        {
            string? path = PanelSettings.ImagePath(this, "icon");

            if (path != null)
            {
                var image = new ImageView(this);
                image.SetScaleType(ImageView.ScaleType.CenterCrop);
                image.SetImageBitmap(ImageHelper.LoadThumbnail(path, 300));
                cell.AddView(image, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
            }
        }

        cell.OutlineProvider = new RoundOutline(radius);
        cell.ClipToOutline = true;

        int inner = (int)(size * 0.62f);
        View? icon = BuildIcon(item, inner);

        if (icon != null)
            cell.AddView(icon, new FrameLayout.LayoutParams(inner, inner, GravityFlags.Center));

        cell.ContentDescription = item.Label;
        cell.Click += (_, _) => Run(item);
        return cell;
    }

    private View? BuildIcon(PanelItem item, int size)
    {
        if (item.Type == "app")
        {
            try
            {
                var image = new ImageView(this);
                image.SetImageDrawable(PackageManager!.GetApplicationIcon(item.Value));
                return image;
            }
            catch
            {
                return Glyph("❓", size);
            }
        }

        string glyph = item.Type == "link" ? "🔗" : item.Value switch
        {
            "wallpaper" => "🖼",
            "flashlight" => "🔦",
            "settings" => "⚙",
            _ => "⭐",
        };

        return Glyph(glyph, size);
    }

    private View Glyph(string text, int size)
    {
        return new TextView(this) { Text = text, Gravity = GravityFlags.Center, TextSize = size / Resources!.DisplayMetrics!.Density * 0.62f };
    }

    // ---------- ações ----------

    private void Run(PanelItem item)
    {
        ClosePanel();

        try
        {
            switch (item.Type)
            {
                case "app":
                    var launch = PackageManager!.GetLaunchIntentForPackage(item.Value);

                    if (launch != null)
                        StartActivity(launch.AddFlags(ActivityFlags.NewTask));
                    else
                        Toast.MakeText(this, "App não encontrado: " + item.Label, ToastLength.Short)!.Show();

                    break;

                case "link":
                    StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(item.Value)).AddFlags(ActivityFlags.NewTask));
                    break;

                case "action":
                    RunAction(item.Value);
                    break;
            }
        }
        catch (Exception ex)
        {
            Toast.MakeText(this, "Não foi possível abrir: " + ex.Message, ToastLength.Long)!.Show();
        }
    }

    private void RunAction(string action)
    {
        switch (action)
        {
            case "wallpaper":
                Task.Run(() => WallpaperChangerService.ChangeReliable(this));
                Toast.MakeText(this, "Trocando o papel de parede...", ToastLength.Short)!.Show();
                break;

            case "settings":
                StartActivity(new Intent(Settings.ActionSettings).AddFlags(ActivityFlags.NewTask));
                break;

            case "flashlight":
                ToggleFlashlight();
                break;
        }
    }

    private void ToggleFlashlight()
    {
        try
        {
            var manager = (CameraManager)GetSystemService(CameraService)!;

            foreach (string id in manager.GetCameraIdList())
            {
                var hasFlash = manager.GetCameraCharacteristics(id).Get(CameraCharacteristics.FlashInfoAvailable) as Java.Lang.Boolean;

                if (hasFlash != null && hasFlash.BooleanValue())
                {
                    torchOn = !torchOn;
                    manager.SetTorchMode(id, torchOn);
                    return;
                }
            }

            Toast.MakeText(this, "Este aparelho não tem lanterna acessível.", ToastLength.Short)!.Show();
        }
        catch (Exception ex)
        {
            Toast.MakeText(this, "Lanterna: " + ex.Message, ToastLength.Short)!.Show();
        }
    }

    // ---------- serviço ----------

    private void EnsureForeground()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
        {
            var channel = new NotificationChannel(ChannelId, "Barra lateral", NotificationImportance.Low);
            (GetSystemService(NotificationService) as NotificationManager)?.CreateNotificationChannel(channel);
        }

        var notification = new Notification.Builder(this, ChannelId)
            .SetContentTitle("Wallpaper Trade")!
            .SetContentText("Barra lateral ligada")!
            .SetSmallIcon(Android.Resource.Drawable.IcMenuGallery)!
            .SetOngoing(true)!
            .Build()!;

        StartForeground(NotificationId, notification, Android.Content.PM.ForegroundService.TypeSpecialUse);
    }

    public override void OnDestroy()
    {
        RemoveAll();
        IsRunning = false;
        base.OnDestroy();
    }

    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }

    // Recorta a view em retângulo arredondado (usado no painel e nos fundos dos ícones).
    private class RoundOutline : ViewOutlineProvider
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
