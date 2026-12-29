using Android.Content;

namespace wallpaperTrade;

// Um atalho da barra lateral. Tipos: "app" (Value = pacote), "action" (Value = wallpaper | flashlight | settings)
// e "link" (Value = endereço, para abrir um site ou jogo web).
public record PanelItem(string Type, string Value, string Label);

// Todas as configurações da barra lateral própria. Ficam em SharedPreferences; as imagens, no armazenamento privado do app.
public static class PanelSettings
{
    private const string Prefs = "side_panel";

    private static ISharedPreferences P(Context context) => context.GetSharedPreferences(Prefs, FileCreationMode.Private)!;

    private static int GetInt(Context c, string key, int def) => P(c).GetInt(key, def);
    private static void SetInt(Context c, string key, int value) => P(c).Edit()!.PutInt(key, value).Apply();
    private static string GetString(Context c, string key, string def) => P(c).GetString(key, def) ?? def;
    private static void SetString(Context c, string key, string value) => P(c).Edit()!.PutString(key, value).Apply();

    public static bool Enabled(Context c) => P(c).GetBoolean("enabled", false);
    public static void SetEnabled(Context c, bool value) => P(c).Edit()!.PutBoolean("enabled", value).Apply();

    // Lado da tela: true = direita.
    public static bool Right(Context c) => P(c).GetBoolean("right", true);
    public static void SetRight(Context c, bool value) => P(c).Edit()!.PutBoolean("right", value).Apply();

    // Alça (a faixa na borda que se desliza para abrir).
    public static int HandleColor(Context c) => GetInt(c, "handle_color", unchecked((int)0xFFFFFFFF));
    public static void SetHandleColor(Context c, int v) => SetInt(c, "handle_color", v);
    public static int HandleOpacity(Context c) => GetInt(c, "handle_opacity", 45);
    public static void SetHandleOpacity(Context c, int v) => SetInt(c, "handle_opacity", v);
    public static int HandleWidthDp(Context c) => GetInt(c, "handle_width", 6);
    public static void SetHandleWidthDp(Context c, int v) => SetInt(c, "handle_width", v);
    public static int HandleHeightDp(Context c) => GetInt(c, "handle_height", 130);
    public static void SetHandleHeightDp(Context c, int v) => SetInt(c, "handle_height", v);
    public static int HandleYPercent(Context c) => GetInt(c, "handle_y", 40);
    public static void SetHandleYPercent(Context c, int v) => SetInt(c, "handle_y", v);

    // Painel que abre.
    public static int PanelColor(Context c) => GetInt(c, "panel_color", unchecked((int)0xFF1E1E2E));
    public static void SetPanelColor(Context c, int v) => SetInt(c, "panel_color", v);
    public static int PanelOpacity(Context c) => GetInt(c, "panel_opacity", 95);
    public static void SetPanelOpacity(Context c, int v) => SetInt(c, "panel_opacity", v);

    // Fundo dos ícones: "none", "color" ou "image". Formato: "circle", "rounded" ou "square".
    public static string IconBgMode(Context c) => GetString(c, "icon_bg_mode", "color");
    public static void SetIconBgMode(Context c, string v) => SetString(c, "icon_bg_mode", v);
    public static int IconBgColor(Context c) => GetInt(c, "icon_bg_color", unchecked((int)0xFF3A3A55));
    public static void SetIconBgColor(Context c, int v) => SetInt(c, "icon_bg_color", v);
    public static string IconShape(Context c) => GetString(c, "icon_shape", "rounded");
    public static void SetIconShape(Context c, string v) => SetString(c, "icon_shape", v);
    public static int IconSizeDp(Context c) => GetInt(c, "icon_size", 52);
    public static void SetIconSizeDp(Context c, int v) => SetInt(c, "icon_size", v);

    public static int WithAlpha(int color, int percent)
    {
        uint alpha = (uint)(Math.Clamp(percent, 0, 100) * 255 / 100);
        return unchecked((int)((alpha << 24) | ((uint)color & 0x00FFFFFFu)));
    }

    // Imagens: "panel" (fundo do painel) e "icon" (fundo dos ícones).
    public static string? ImagePath(Context c, string slot)
    {
        string? name = P(c).GetString("image_" + slot, null);

        if (string.IsNullOrEmpty(name))
            return null;

        string path = System.IO.Path.Combine(c.FilesDir!.AbsolutePath, name);
        return File.Exists(path) ? path : null;
    }

    public static string? SaveImage(Context c, Android.Net.Uri uri, string slot)
    {
        try
        {
            string name = $"panel_{slot}_{Guid.NewGuid():N}.img";
            string path = System.IO.Path.Combine(c.FilesDir!.AbsolutePath, name);

            using (var input = c.ContentResolver!.OpenInputStream(uri))
            {
                if (input == null)
                    return "Não foi possível abrir a imagem.";

                using var output = File.Create(path);
                input.CopyTo(output);
            }

            string? old = ImagePath(c, slot);
            SetString(c, "image_" + slot, name);

            if (old != null)
            {
                try { File.Delete(old); } catch { }
            }

            return null;
        }
        catch (Exception ex)
        {
            return "Erro ao importar a imagem: " + ex.Message;
        }
    }

    public static void RemoveImage(Context c, string slot)
    {
        string? old = ImagePath(c, slot);
        P(c).Edit()!.Remove("image_" + slot).Apply();

        if (old != null)
        {
            try { File.Delete(old); } catch { }
        }
    }

    // Atalhos. Guardados em texto simples (um por linha, campos separados por tabulação).
    public static List<PanelItem> Items(Context c)
    {
        if (!P(c).Contains("items"))
        {
            return new List<PanelItem>
            {
                new("action", "wallpaper", "Trocar papel de parede"),
                new("action", "flashlight", "Lanterna"),
            };
        }

        var list = new List<PanelItem>();

        foreach (string line in GetString(c, "items", "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('\t');

            if (parts.Length == 3)
                list.Add(new PanelItem(parts[0], parts[1], parts[2]));
        }

        return list;
    }

    public static void SaveItems(Context c, List<PanelItem> items)
    {
        string Clean(string s) => s.Replace('\t', ' ').Replace('\n', ' ');
        SetString(c, "items", string.Join("\n", items.Select(i => $"{Clean(i.Type)}\t{Clean(i.Value)}\t{Clean(i.Label)}")));
    }
}
