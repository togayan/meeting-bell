using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// 保存する設定。パスワードは DPAPI で暗号化した文字列のみを保存する
class AppSettings
{
    public int PresentMin { get; set; } = 10;
    public int QaMin { get; set; } = 5;
    public string? MicId { get; set; }
    public string? OutId { get; set; }
    public int MicVolume { get; set; } = 100;
    public int BellVolume { get; set; } = 100;
    public string? BellFile { get; set; }
    public bool SavePassword { get; set; } = true;
    public string? ObsPasswordProtected { get; set; }
}

static class SettingsStore
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MeetingBell");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // 壊れている場合は既定値で始める
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }

    // Windows のログインユーザーに紐づけて暗号化する（アプリ内に鍵は置かない）
    public static string? Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            return null;
        byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(data);
    }

    public static string? Unprotect(string? protectedText)
    {
        if (string.IsNullOrEmpty(protectedText))
            return null;
        try
        {
            byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(protectedText), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(data);
        }
        catch
        {
            return null;
        }
    }
}
