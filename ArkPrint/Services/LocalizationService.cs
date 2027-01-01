using System.Windows;
using Microsoft.Win32;

namespace ArkPrint.Services;

public static class LocalizationService
{
    private const string RegPath = @"SOFTWARE\ArkPrint";
    private const string RegValue = "Language";

    public static string CurrentLanguage { get; private set; } = "ID";
    public static bool IsEnglish => string.Equals(CurrentLanguage, "EN", StringComparison.OrdinalIgnoreCase);

    public static event Action? LanguageChanged;

    /// <summary>
    /// Helper for inline bilingual text in C# services and dialogs.
    /// </summary>
    public static string Pick(string indonesian, string english) => IsEnglish ? english : indonesian;

    public static void LoadSavedLanguage()
    {
        var saved = "ID";
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegPath, false);
            var val = key?.GetValue(RegValue)?.ToString();
            if (string.Equals(val, "EN", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(val, "ID", StringComparison.OrdinalIgnoreCase))
            {
                saved = val.ToUpperInvariant();
            }
        }
        catch { }

        SetLanguage(saved, persist: false);
    }

    public static void SetLanguage(string langCode, bool persist = true)
    {
        var normalized = string.Equals(langCode, "EN", StringComparison.OrdinalIgnoreCase) ? "EN" : "ID";
        CurrentLanguage = normalized;

        var dictUri = new Uri($"Resources/Lang.{normalized}.xaml", UriKind.Relative);
        var newDict = new ResourceDictionary { Source = dictUri };

        var merged = Application.Current.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d =>
            d.Source != null && d.Source.OriginalString.Contains("Resources/Lang.", StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            int idx = merged.IndexOf(existing);
            merged[idx] = newDict;
        }
        else
        {
            merged.Add(newDict);
        }

        if (persist)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RegPath, true);
                key?.SetValue(RegValue, normalized, RegistryValueKind.String);
            }
            catch { }
        }

        LanguageChanged?.Invoke();
    }

    public static void ToggleLanguage() => SetLanguage(IsEnglish ? "ID" : "EN", persist: true);
}
