using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Provider;
using Android.Text;
using Android.Views;
using Android.Widget;

namespace wallpaperTrade;

[Activity(Label = "Barra lateral", Exported = false)]
public class SidePanelActivity : ScreenActivity
{
    private const int PickPanelImage = 301;
    private const int PickIconImage = 302;

    private static readonly string[] Swatches =
    {
        "#FFFFFF", "#000000", "#1E1E2E", "#3A3A55", "#E53935", "#FB8C00",
        "#FDD835", "#43A047", "#00897B", "#1E88E5", "#8E24AA", "#D81B60",
    };

    private TextView? status;
    private LinearLayout? itemsBox;
    private ScrollView? scroll;
    private List<PanelItem> items = new();

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var root = Ui.Page(this, out var content);
        scroll = root.GetChildAt(0) as ScrollView;
        ApplyInsets(root);
        SetContentView(root);
        items = PanelSettings.Items(this);

        content.AddView(Ui.Label(this, "Barra lateral própria", 22, true, 0));
        content.AddView(Ui.Label(this, "Uma alça fina na borda da tela que, ao ser deslizada, abre um painel com os seus atalhos. Funciona por cima dos outros apps e é toda personalizável.", 15));

        content.AddView(Ui.ActionButton(this, "Ligar barra lateral", TurnOn));
        content.AddView(Ui.ActionButton(this, "Desligar barra lateral", TurnOff));
        content.AddView(Ui.ActionButton(this, "Abrir o painel agora (teste)", () =>
        {
            if (EnsurePermission())
                SidePanelService.Start(this, SidePanelService.ShowAction);
        }));

        status = Ui.Label(this, "", 15, false, 14);
        content.AddView(status);

        // ----- Lado e alça -----
        Section(content, "Lado e alça");
        AddChoice(content, new[] { "Esquerda", "Direita" }, new[] { "left", "right" },
            () => PanelSettings.Right(this) ? "right" : "left", v => PanelSettings.SetRight(this, v == "right"));
        content.AddView(Ui.Label(this, "Cor da alça", 14, false, 10));
        content.AddView(ColorRow(v => PanelSettings.SetHandleColor(this, v)));
        AddSlider(content, "Transparência da alça (% visível)", 5, 100, () => PanelSettings.HandleOpacity(this), v => PanelSettings.SetHandleOpacity(this, v));
        AddSlider(content, "Espessura da alça (dp)", 3, 20, () => PanelSettings.HandleWidthDp(this), v => PanelSettings.SetHandleWidthDp(this, v));
        AddSlider(content, "Altura da alça (dp)", 60, 300, () => PanelSettings.HandleHeightDp(this), v => PanelSettings.SetHandleHeightDp(this, v));
        AddSlider(content, "Posição vertical da alça (%)", 5, 95, () => PanelSettings.HandleYPercent(this), v => PanelSettings.SetHandleYPercent(this, v));

        // ----- Painel -----
        Section(content, "Painel");
        content.AddView(Ui.Label(this, "Cor de fundo do painel", 14, false, 4));
        content.AddView(ColorRow(v => PanelSettings.SetPanelColor(this, v)));
        AddSlider(content, "Transparência do painel (% visível)", 20, 100, () => PanelSettings.PanelOpacity(this), v => PanelSettings.SetPanelOpacity(this, v));
        content.AddView(Ui.ActionButton(this, "Escolher imagem de fundo do painel", () => PickImage(PickPanelImage)));
        content.AddView(Ui.ActionButton(this, "Remover imagem de fundo do painel", () =>
        {
            PanelSettings.RemoveImage(this, "panel");
            Changed();
        }));

        // ----- Ícones -----
        Section(content, "Ícones");
        content.AddView(Ui.Label(this, "Fundo atrás de cada ícone", 14, false, 4));
        AddChoice(content, new[] { "Sem fundo", "Cor", "Imagem" }, new[] { "none", "color", "image" },
            () => PanelSettings.IconBgMode(this), v => PanelSettings.SetIconBgMode(this, v));
        content.AddView(Ui.Label(this, "Cor do fundo dos ícones", 14, false, 10));
        content.AddView(ColorRow(v => PanelSettings.SetIconBgColor(this, v)));
        content.AddView(Ui.ActionButton(this, "Escolher imagem de fundo dos ícones", () => PickImage(PickIconImage)));
        content.AddView(Ui.ActionButton(this, "Remover imagem de fundo dos ícones", () =>
        {
            PanelSettings.RemoveImage(this, "icon");
            Changed();
        }));
        content.AddView(Ui.Label(this, "Formato do fundo", 14, false, 14));
        AddChoice(content, new[] { "Círculo", "Arredondado", "Quadrado" }, new[] { "circle", "rounded", "square" },
            () => PanelSettings.IconShape(this), v => PanelSettings.SetIconShape(this, v));
        AddSlider(content, "Tamanho dos ícones (dp)", 36, 80, () => PanelSettings.IconSizeDp(this), v => PanelSettings.SetIconSizeDp(this, v));

        // ----- Atalhos -----
        Section(content, "Atalhos do painel");
        content.AddView(Ui.Label(this, "Segure um atalho e arraste para mudar a ordem.", 14, false, 4));
        itemsBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
        content.AddView(itemsBox);
        content.AddView(Ui.ActionButton(this, "Adicionar app ou jogo", ShowAppPicker));
        content.AddView(Ui.ActionButton(this, "Adicionar função", ShowFunctionPicker));

        // ----- Guia da barra nativa e dos ícones do sistema -----
        Section(content, "Barra nativa da Samsung (Edge panel)");
        content.AddView(Ui.Label(this, "Um app não consegue mudar a aparência da barra nativa. Ela se ajusta pelo próprio sistema: Configurações > Tela > Painéis Edge > Alça. Lá dá para trocar o lado, a cor (estilo), a transparência e o tamanho da alça, e travar a posição. Em Painéis, escolha e edite quais apps aparecem no painel de apps.", 15));
        content.AddView(Ui.ActionButton(this, "Abrir os ajustes de Tela", () => OpenSystem(new Intent(Settings.ActionDisplaySettings))));

        Section(content, "Ícones e menus do celular");
        content.AddView(Ui.Label(this, "O visual dos ícones de outros apps, do teclado e do painel rápido é controlado pelo sistema. No Samsung, use o Good Lock > Theme Park (na Galaxy Store): em Ícones > Criar novo dá para escolher formato, cor e fundo, ou aplicar um pacote de ícones da Play Store. A barra lateral deste app já usa as suas próprias cores e imagens.", 15));
        content.AddView(Ui.ActionButton(this, "Abrir o Good Lock (se instalado)", () =>
        {
            var intent = PackageManager!.GetLaunchIntentForPackage("com.samsung.android.goodlock");

            if (intent != null)
                StartActivity(intent);
            else
                Toast.MakeText(this, "Good Lock não encontrado. Instale pela Galaxy Store.", ToastLength.Long)!.Show();
        }));

        RebuildItems();
    }

    protected override void OnResume()
    {
        base.OnResume();
        UpdateStatus();

        // Depois de conceder a permissão, liga a barra que o usuário já tinha pedido.
        if (PanelSettings.Enabled(this) && Settings.CanDrawOverlays(this) && !SidePanelService.IsRunning)
            SidePanelService.Start(this);
    }

    // ---------- ligar / desligar ----------

    private bool EnsurePermission()
    {
        if (Settings.CanDrawOverlays(this))
            return true;

        Toast.MakeText(this, "Permita \"Exibir sobre outros apps\" para o Wallpaper Trade e volte.", ToastLength.Long)!.Show();
        StartActivity(new Intent(Settings.ActionManageOverlayPermission, Android.Net.Uri.Parse("package:" + PackageName)));
        return false;
    }

    private void TurnOn()
    {
        PanelSettings.SetEnabled(this, true);

        if (!EnsurePermission())
            return;

        SidePanelService.Start(this);
        status?.PostDelayed(UpdateStatus, 500);
    }

    private void TurnOff()
    {
        PanelSettings.SetEnabled(this, false);
        SidePanelService.Stop(this);
        status?.PostDelayed(UpdateStatus, 500);
    }

    private void UpdateStatus()
    {
        if (status == null)
            return;

        status.Text = $"Permissão \"Exibir sobre outros apps\": {(Settings.CanDrawOverlays(this) ? "concedida" : "não concedida")}\n" +
                      $"Barra lateral: {(SidePanelService.IsRunning ? "ligada" : "desligada")}\n" +
                      $"Atalhos no painel: {items.Count}";
    }

    private void Changed()
    {
        SidePanelService.Refresh(this);
        UpdateStatus();
    }

    private void OpenSystem(Intent intent)
    {
        try
        {
            StartActivity(intent);
        }
        catch (Exception ex)
        {
            Toast.MakeText(this, "Não foi possível abrir: " + ex.Message, ToastLength.Long)!.Show();
        }
    }

    // ---------- componentes de tela ----------

    private void Section(LinearLayout content, string title)
    {
        content.AddView(Ui.Label(this, title, 19, true, 28));
    }

    private void AddSlider(LinearLayout content, string title, int min, int max, Func<int> get, Action<int> set)
    {
        var label = Ui.Label(this, "", 14, false, 12);
        content.AddView(label);

        var seek = new SeekBar(this) { Max = max - min, Progress = Math.Clamp(get(), min, max) - min };
        label.Text = $"{title}: {seek.Progress + min}";
        seek.ProgressChanged += (_, e) => label.Text = $"{title}: {e.Progress + min}";
        seek.StopTrackingTouch += (_, _) =>
        {
            set(seek.Progress + min);
            Changed();
        };
        content.AddView(seek);
    }

    private void AddChoice(LinearLayout content, string[] labels, string[] values, Func<string> get, Action<string> set)
    {
        var group = new RadioGroup(this) { Orientation = Orientation.Horizontal };
        var ids = new int[labels.Length];
        string current = get();

        for (int i = 0; i < labels.Length; i++)
        {
            var button = new RadioButton(this) { Text = labels[i], Id = View.GenerateViewId() };
            ids[i] = button.Id;
            group.AddView(button);

            if (values[i] == current)
                button.Checked = true;
        }

        group.CheckedChange += (_, e) =>
        {
            int index = Array.IndexOf(ids, e.CheckedId);

            if (index >= 0)
            {
                set(values[index]);
                Changed();
            }
        };

        var wrap = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false };
        wrap.AddView(group);
        content.AddView(wrap);
    }

    private View ColorRow(Action<int> set)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var scrollRow = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false };
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };

        foreach (string hex in Swatches)
        {
            int color = Color.ParseColor(hex).ToArgb();
            var dot = new View(this);
            var oval = new GradientDrawable();
            oval.SetShape(ShapeType.Oval);
            oval.SetColor(color);
            oval.SetStroke(Ui.Dp(this, 2), Color.Gray);
            dot.Background = oval;
            dot.Click += (_, _) =>
            {
                set(color);
                Changed();
            };
            row.AddView(dot, new LinearLayout.LayoutParams(Ui.Dp(this, 36), Ui.Dp(this, 36)) { RightMargin = Ui.Dp(this, 8), TopMargin = Ui.Dp(this, 6) });
        }

        scrollRow.AddView(row);
        box.AddView(scrollRow);

        var hexRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var input = new EditText(this) { Hint = "#RRGGBB", InputType = InputTypes.ClassText };
        input.SetSingleLine(true);
        hexRow.AddView(input, new LinearLayout.LayoutParams(Ui.Dp(this, 130), ViewGroup.LayoutParams.WrapContent));
        var apply = new Button(this) { Text = "Usar cor" };
        apply.Click += (_, _) =>
        {
            string text = (input.Text ?? "").Trim();

            if (!text.StartsWith('#'))
                text = "#" + text;

            try
            {
                set(Color.ParseColor(text).ToArgb());
                Changed();
            }
            catch
            {
                Toast.MakeText(this, "Cor inválida. Use o formato #RRGGBB.", ToastLength.Short)!.Show();
            }
        };
        hexRow.AddView(apply);
        box.AddView(hexRow);
        return box;
    }

    // ---------- imagens ----------

    private void PickImage(int requestCode)
    {
        var intent = new Intent(Intent.ActionGetContent);
        intent.SetType("image/*");
        intent.AddCategory(Intent.CategoryOpenable);
        StartActivityForResult(Intent.CreateChooser(intent, "Escolher imagem"), requestCode);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (resultCode != Result.Ok || data?.Data == null)
            return;

        if (requestCode != PickPanelImage && requestCode != PickIconImage)
            return;

        string? error = PanelSettings.SaveImage(this, data.Data, requestCode == PickPanelImage ? "panel" : "icon");

        if (error != null)
        {
            Toast.MakeText(this, error, ToastLength.Long)!.Show();
            return;
        }

        // Escolher uma imagem para os ícones já ativa esse modo.
        if (requestCode == PickIconImage)
            PanelSettings.SetIconBgMode(this, "image");

        Changed();
    }

    // ---------- atalhos ----------

    private void RebuildItems()
    {
        if (itemsBox == null)
            return;

        itemsBox.RemoveAllViews();

        if (items.Count == 0)
            itemsBox.AddView(Ui.Label(this, "Nenhum atalho. Adicione abaixo.", 15, false, 8));

        for (int i = 0; i < items.Count; i++)
            itemsBox.AddView(BuildItemRow(items[i], i));

        UpdateStatus();
    }

    private View BuildItemRow(PanelItem item, int index)
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(Ui.Dp(this, 6), Ui.Dp(this, 6), Ui.Dp(this, 6), Ui.Dp(this, 6));

        string kind = item.Type switch { "app" => "App", "link" => "Link", _ => "Função" };
        var label = new TextView(this) { Text = $"≡  {item.Label}  ({kind})", TextSize = 16 };
        row.AddView(label, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

        var remove = new Button(this) { Text = "Remover" };
        remove.Click += (_, _) =>
        {
            items.RemoveAt(index);
            SaveItems();
        };
        row.AddView(remove);

        row.LongClick += (_, _) =>
        {
            row.StartDragAndDrop(ClipData.NewPlainText("item", index.ToString()), new View.DragShadowBuilder(row), null, 0);
            row.Alpha = 0.4f;
        };

        row.Drag += (_, e) =>
        {
            var drag = e.Event!;

            switch (drag.Action)
            {
                case DragAction.Started:
                    e.Handled = true;
                    return;

                case DragAction.Entered:
                    row.SetBackgroundColor(Color.Argb(60, 120, 160, 255));
                    break;

                case DragAction.Exited:
                    row.SetBackgroundColor(Color.Transparent);
                    break;

                case DragAction.Location:
                    AutoScroll(row, drag.GetY());
                    break;

                case DragAction.Drop:
                    row.SetBackgroundColor(Color.Transparent);

                    if (int.TryParse(drag.ClipData?.GetItemAt(0)?.Text, out int from) && from >= 0 && from < items.Count && from != index)
                    {
                        var moved = items[from];
                        items.RemoveAt(from);
                        items.Insert(index, moved);
                        SaveItems();
                    }

                    break;

                case DragAction.Ended:
                    row.Alpha = 1f;
                    row.SetBackgroundColor(Color.Transparent);
                    break;
            }

            e.Handled = true;
        };

        return row;
    }

    private void AutoScroll(View row, float yInRow)
    {
        if (scroll == null)
            return;

        var rowOnScreen = new int[2];
        var scrollOnScreen = new int[2];
        row.GetLocationOnScreen(rowOnScreen);
        scroll.GetLocationOnScreen(scrollOnScreen);

        float y = rowOnScreen[1] + yInRow - scrollOnScreen[1];
        int edge = Ui.Dp(this, 110);

        if (y < edge)
            scroll.ScrollBy(0, -Ui.Dp(this, 14));
        else if (y > scroll.Height - edge)
            scroll.ScrollBy(0, Ui.Dp(this, 14));
    }

    private void SaveItems()
    {
        PanelSettings.SaveItems(this, items);
        RebuildItems();
        Changed();
    }

    private void ShowAppPicker()
    {
        var launcher = new Intent(Intent.ActionMain);
        launcher.AddCategory(Intent.CategoryLauncher);
        var pm = PackageManager!;

        var apps = (pm.QueryIntentActivities(launcher, 0) ?? new List<ResolveInfo>())
            .Where(a => a.ActivityInfo?.PackageName != null)
            .GroupBy(a => a.ActivityInfo!.PackageName!)
            .Select(g => (Package: g.Key, Name: g.First().LoadLabel(pm)?.ToString() ?? g.Key))
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var names = apps.Select(a => a.Name).ToArray();
        var picked = new bool[apps.Count];

        new AlertDialog.Builder(this)!
            .SetTitle("Adicionar apps e jogos")!
            .SetMultiChoiceItems(names, picked, (_, e) => picked[e.Which] = e.IsChecked)!
            .SetPositiveButton("Adicionar", (_, _) =>
            {
                for (int i = 0; i < apps.Count; i++)
                {
                    if (picked[i] && !items.Any(x => x.Type == "app" && x.Value == apps[i].Package))
                        items.Add(new PanelItem("app", apps[i].Package, apps[i].Name));
                }

                SaveItems();
            })!
            .SetNegativeButton("Cancelar", (EventHandler<DialogClickEventArgs>?)null)!
            .Show();
    }

    private void ShowFunctionPicker()
    {
        var options = new[]
        {
            ("Trocar o papel de parede agora", "wallpaper"),
            ("Lanterna", "flashlight"),
            ("Abrir as configurações", "settings"),
            ("Abrir um link (site ou jogo web)", "link"),
        };

        new AlertDialog.Builder(this)!
            .SetTitle("Adicionar função")!
            .SetItems(options.Select(o => o.Item1).ToArray(), (_, e) =>
            {
                string value = options[e.Which].Item2;

                if (value == "link")
                {
                    AskLink();
                    return;
                }

                if (!items.Any(x => x.Type == "action" && x.Value == value))
                {
                    items.Add(new PanelItem("action", value, options[e.Which].Item1));
                    SaveItems();
                }
            })!
            .Show();
    }

    private void AskLink()
    {
        var input = new EditText(this) { Hint = "https://..." };
        input.SetSingleLine(true);

        new AlertDialog.Builder(this)!
            .SetTitle("Endereço do link")!
            .SetView(input)!
            .SetPositiveButton("Adicionar", (_, _) =>
            {
                string url = (input.Text ?? "").Trim();

                if (url.Length == 0)
                    return;

                if (!url.Contains("://"))
                    url = "https://" + url;

                string host = Android.Net.Uri.Parse(url)?.Host ?? url;
                items.Add(new PanelItem("link", url, host));
                SaveItems();
            })!
            .SetNegativeButton("Cancelar", (EventHandler<DialogClickEventArgs>?)null)!
            .Show();
    }
}
