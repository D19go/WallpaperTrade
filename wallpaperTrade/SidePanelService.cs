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

    // Estado mostrado no diagnóstico da tela de configuração.
    public static bool HandleShown { get; private set; }
    public static string LastError { get; private set; } = "";
    public static string LastTouch { get; private set; } = "nenhum toque recebido ainda";
    private static int touchCount;

    private void Fail(string what, Exception ex)
    {
        LastError = $"{what}: {ex.GetType().Name} - {ex.Message}";
        Toast.MakeText(this, LastError, ToastLength.Long)!.Show();
    }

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
        try
        {
            if (intent?.Action == StopAction)
            {
                RemoveAll();
                StopForeground(StopForegroundFlags.Remove);
                StopSelf();
                return StartCommandResult.NotSticky;
            }

            LastError = "";
            EnsureForeground();

            if (!Settings.CanDrawOverlays(this))
            {
                LastError = "Falta a permissão \"Exibir sobre outros apps\".";
                Toast.MakeText(this, LastError, ToastLength.Long)!.Show();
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
        catch (Exception ex)
        {
            Fail("Erro ao iniciar a barra", ex);
            return StartCommandResult.NotSticky;
        }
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
        var container = new FrameLayout(this);
        container.AddView(PanelRenderer.BuildHandleVisual(this, handleWidth, handleHeight, right));

        float startX = 0;
        bool opened = false;

        container.Touch += (_, e) =>
        {
            var ev = e.Event!;
            touchCount++;
            LastTouch = $"{DateTime.Now:HH:mm:ss} - {ev.Action} (nº {touchCount})";

            switch (ev.Action)
            {
                case MotionEventActions.Down:
                    startX = ev.RawX;
                    opened = false;
                    break;

                case MotionEventActions.Move:
                    float inward = right ? startX - ev.RawX : ev.RawX - startX;

                    if (!opened && inward > Px(10))
                    {
                        opened = true;
                        ShowPanel();
                    }

                    break;

                case MotionEventActions.Up:
                    if (!opened && Math.Abs(ev.RawX - startX) < Px(12))
                        ShowPanel();

                    break;

                case MotionEventActions.Cancel:
                    // O gesto de voltar do sistema costuma "roubar" o deslize que começa na borda:
                    // se o toque foi cancelado, abre o painel mesmo assim.
                    if (!opened)
                        ShowPanel();

                    break;
            }

            e.Handled = true;
        };

        var layout = new WindowManagerLayoutParams(touchWidth, handleHeight, OverlayType(), WindowManagerFlags.NotFocusable | WindowManagerFlags.NotTouchModal | WindowManagerFlags.LayoutNoLimits, Format.Translucent)
        {
            Gravity = (right ? GravityFlags.Right : GravityFlags.Left) | GravityFlags.Top,
            X = 0,
            Y = Math.Max(0, (int)(screenHeight * PanelSettings.HandleYPercent(this) / 100f) - handleHeight / 2),
        };

        try
        {
            windowManager?.AddView(container, layout);
            handle = container;
            HandleShown = true;
        }
        catch (Exception ex)
        {
            HandleShown = false;
            Fail("Não foi possível mostrar a alça", ex);
        }
    }

    private void ShowPanel()
    {
        if (panel != null)
            return;

        bool right = PanelSettings.Right(this);
        var items = PanelSettings.Items(this);
        int screenHeight = Resources!.DisplayMetrics!.HeightPixels;

        var root = new FrameLayout(this);

        // Fundo escurecido: tocar nele fecha o painel.
        var scrim = new View(this);
        scrim.SetBackgroundColor(Color.Argb(90, 0, 0, 0));
        scrim.Click += (_, _) => ClosePanel();
        root.AddView(scrim, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

        var box = PanelRenderer.BuildPanel(this, items, (int)(screenHeight * 0.8f), Run, out int panelWidth, out int panelHeight);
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
            Fail("Não foi possível abrir o painel", ex);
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
            HandleShown = false;
        }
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

        // Tocar na notificação abre o painel (plano B caso a alça na borda não responda).
        var showIntent = new Intent(this, typeof(SidePanelService)).SetAction(ShowAction);
        var pending = Build.VERSION.SdkInt >= BuildVersionCodes.O
            ? PendingIntent.GetForegroundService(this, 0, showIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)
            : PendingIntent.GetService(this, 0, showIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        var notification = new Notification.Builder(this, ChannelId)
            .SetContentTitle("Wallpaper Trade")!
            .SetContentText("Barra lateral ligada. Toque aqui para abrir o painel.")!
            .SetContentIntent(pending)!
            .SetSmallIcon(Android.Resource.Drawable.IcMenuGallery)!
            .SetOngoing(true)!
            .Build()!;

        StartForeground(NotificationId, notification, Android.Content.PM.ForegroundService.TypeSpecialUse);
    }

    public override void OnDestroy()
    {
        RemoveAll();
        IsRunning = false;
        HandleShown = false;
        base.OnDestroy();
    }

    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }
}
