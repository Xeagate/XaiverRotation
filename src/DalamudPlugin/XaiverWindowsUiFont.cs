using System;
using System.IO;
using System.Linq;
using Dalamud.Interface.FontIdentifier;
using Microsoft.Win32;

namespace Xaiver.Dalamud;

/// <summary>Resolves the installed Traditional Chinese face without distributing its font file.</summary>
internal static class XaiverWindowsUiFont
{
    internal const string DisplayName = "方正准圓繁體";
    internal const string FaceName = "FZZhunYuan-M02";
    private const string FontsKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";

    internal static (string Path, int Index)? FindInstalled()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            foreach (var family in IFontFamilyId.ListSystemFonts(true))
            {
                if (!IsPreferred(family.EnglishName) && family.LocaleNames?.Values.Any(IsPreferred) != true)
                    continue;

                if (family.Fonts.Count != 0 &&
                    family.Fonts[family.FindBestMatch(weight: 400, stretch: 5, style: 0)] is SystemFontId face)
                {
                    var result = face.GetFileAndIndex();
                    if (File.Exists(result.Path)) return result;
                }
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, "Xaiver could not resolve the preferred Windows font through DirectWrite.");
        }

        // Some legacy font installers register the full face name rather than the family name.
        var windowsFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var userFonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "Windows", "Fonts");
        return ReadRegistry(Registry.CurrentUser, userFonts, windowsFonts) ??
            ReadRegistry(Registry.LocalMachine, windowsFonts, windowsFonts);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static (string Path, int Index)? ReadRegistry(RegistryKey root, string fontFolder, string windowsFonts)
    {
        try
        {
            using var fonts = root.OpenSubKey(FontsKey, writable: false);
            if (fonts is null) return null;
            foreach (var registration in fonts.GetValueNames())
            {
                var end = registration.IndexOf(" (", StringComparison.Ordinal);
                if (fonts.GetValue(registration) is not string file || string.IsNullOrWhiteSpace(file))
                    continue;
                if (!IsPreferred(end < 0 ? registration : registration[..end]) &&
                    !IsPreferred(Path.GetFileNameWithoutExtension(file)))
                    continue;

                // A standalone registered font has index zero. Collections must use the DirectWrite face index.
                if (!Path.GetExtension(file).Equals(".ttf", StringComparison.OrdinalIgnoreCase) &&
                    !Path.GetExtension(file).Equals(".otf", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (Path.IsPathFullyQualified(file))
                {
                    if (!file.StartsWith(@"\\", StringComparison.Ordinal) && File.Exists(file)) return (file, 0);
                    continue;
                }
                if (file != Path.GetFileName(file)) continue;
                foreach (var folder in new[] { fontFolder, windowsFonts })
                {
                    if (string.IsNullOrEmpty(folder)) continue;
                    var path = Path.Combine(folder, file);
                    if (File.Exists(path)) return (path, 0);
                }
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, "Xaiver could not resolve the preferred font through its Windows registration.");
        }
        return null;
    }

    private static bool IsPreferred(string name)
    {
        var key = string.Concat(name.Where(char.IsLetterOrDigit));
        return key.Equals(FaceName.Replace("-", ""), StringComparison.OrdinalIgnoreCase) ||
            key.Equals("FZZhunYuanM02T", StringComparison.OrdinalIgnoreCase) ||
            key is DisplayName or "方正準圓繁體" or "方正准圆繁体" or "方正准圆繁體";
    }
}
