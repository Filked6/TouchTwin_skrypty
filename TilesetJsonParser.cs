using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

public static class TilesetJsonParser
{
    // Wzorzec regex do znajdowania odwołań do plików .json w polach "uri" lub "url" w pliku tileset.json.
    private static readonly Regex JsonRefRegex = new Regex(
        "\"(?:uri|url)\"\\s*:\\s*\"([^\"]+?\\.json)\"",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Przeszukuje główny plik tileset (jeśli istnieje) i zwraca podtilesety, a jeśli ich nie ma to jeden główny jako pojedynczy model.
    public static List<string> ExpandToSubTilesets(string masterFileUrl)
    {
        var results = new List<string>();

        string masterLocalPath = StripFileScheme(masterFileUrl);

        if (!File.Exists(masterLocalPath))
        {
            Debug.LogError($"[TilesetJsonParser] Nie znaleziono pliku: {masterLocalPath}");
            results.Add(ToFileUrl(masterLocalPath));
            return results;
        }

        string json;
        try
        {
            json = File.ReadAllText(masterLocalPath);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[TilesetJsonParser] Błąd odczytu {masterLocalPath}: {ex.Message}.");
            results.Add(ToFileUrl(masterLocalPath));
            return results;
        }

        string baseDir = Path.GetDirectoryName(masterLocalPath);
        string masterFull = NormalizeFull(masterLocalPath);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in JsonRefRegex.Matches(json))
        {
            string rawRef = m.Groups[1].Value.Trim();
            if (string.IsNullOrEmpty(rawRef)) continue;

            string resolvedFull = ResolveReference(baseDir, rawRef);
            if (resolvedFull == null) continue;

            if (string.Equals(resolvedFull, masterFull, StringComparison.OrdinalIgnoreCase)) continue;

            if (!seen.Add(resolvedFull)) continue;

            if (File.Exists(resolvedFull))
                results.Add(ToFileUrl(resolvedFull));
            else
                Debug.LogWarning($"[TilesetJsonParser] Odwołanie do nieistniejącego pliku: {resolvedFull}");
        }

        if (results.Count == 0)
        {
            Debug.Log("[TilesetJsonParser] Brak pod-tilesetów w masterze .");
            results.Add(ToFileUrl(masterLocalPath));
        }
        else
        {
            Debug.Log($"[TilesetJsonParser] Znaleziono {results.Count} pod-tilesetów w '{Path.GetFileName(masterLocalPath)}'.");
        }

        return results;
    }

    // Wzorce regex do znajdowania transformacji, sphere i box w pliku tileset.json.
    private static readonly Regex TransformRegex = new Regex(
        "\"transform\"\\s*:\\s*\\[([^\\]]+)\\]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SphereRegex = new Regex(
        "\"sphere\"\\s*:\\s*\\[([^\\]]+)\\]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BoxRegex = new Regex(
        "\"box\"\\s*:\\s*\\[([^\\]]+)\\]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RootKeyRegex = new Regex(
        "\"root\"\\s*:\\s*\\{", RegexOptions.Compiled);
    private static readonly Regex ChildrenKeyRegex = new Regex(
        "\"children\"\\s*:", RegexOptions.Compiled);

    // wycina fragment json z sekcji "root" dla najbliższego dziecka
    private static string ExtractRootNodeSection(string json)
    {
        Match rootMatch = RootKeyRegex.Match(json);
        if (!rootMatch.Success) return null;

        int startIdx = rootMatch.Index + rootMatch.Length; 
        if (startIdx >= json.Length) return null;

        Match childrenMatch = ChildrenKeyRegex.Match(json, startIdx);
        int endIdx = childrenMatch.Success ? childrenMatch.Index : json.Length;

        if (endIdx <= startIdx) return null;
        return json.Substring(startIdx, endIdx - startIdx);
    }

    // Szuka najlepszego wczesnego wyśrodkowania. Przeszukuje transform, sphere i box po kolei, jeśli nie znajdzie to przeszukuje całego jsona.
    public static bool TryGetApproximateEcefCenter(string tilesetFileUrl, out double x, out double y, out double z)
    {
        x = y = z = 0;
        string localPath = StripFileScheme(tilesetFileUrl);
        if (!File.Exists(localPath)) return false;

        string json;
        try { json = File.ReadAllText(localPath); }
        catch { return false; }

        string rootSection = ExtractRootNodeSection(json);
        string searchIn = rootSection ?? json;
        bool scoped = rootSection != null;

        Match tm = TransformRegex.Match(searchIn);
        if (tm.Success)
        {
            string[] parts = tm.Groups[1].Value.Split(',');
            if (parts.Length >= 16 &&
                double.TryParse(parts[12].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tx) &&
                double.TryParse(parts[13].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ty) &&
                double.TryParse(parts[14].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tz))
            {
                x = tx; y = ty; z = tz;
                return true;
            }
        }

        Match sm = SphereRegex.Match(searchIn);
        if (sm.Success)
        {
            string[] parts = sm.Groups[1].Value.Split(',');
            if (parts.Length >= 3 &&
                double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sx) &&
                double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sy) &&
                double.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sz))
            {
                x = sx; y = sy; z = sz;
                return true;
            }
        }

        Match bm = BoxRegex.Match(searchIn);
        if (bm.Success)
        {
            string[] parts = bm.Groups[1].Value.Split(',');
            if (parts.Length >= 3 &&
                double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double bx) &&
                double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double by) &&
                double.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double bz))
            {
                x = bx; y = by; z = bz;
                return true;
            }
        }

        if (scoped)
        {
            return TryGetApproximateEcefCenterUnscoped(json, out x, out y, out z);
        }

        return false;
    }

    // Szuka najlepszego wczesnego wyśrodkowania w całym jsonie, jeśli nie znajdzie w sekcji root.
    private static bool TryGetApproximateEcefCenterUnscoped(string json, out double x, out double y, out double z)
    {
        x = y = z = 0;

        Match tm = TransformRegex.Match(json);
        if (tm.Success)
        {
            string[] parts = tm.Groups[1].Value.Split(',');
            if (parts.Length >= 16 &&
                double.TryParse(parts[12].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tx) &&
                double.TryParse(parts[13].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ty) &&
                double.TryParse(parts[14].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tz))
            {
                x = tx; y = ty; z = tz;
                return true;
            }
        }

        Match sm = SphereRegex.Match(json);
        if (sm.Success)
        {
            string[] parts = sm.Groups[1].Value.Split(',');
            if (parts.Length >= 3 &&
                double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sx) &&
                double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sy) &&
                double.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sz))
            {
                x = sx; y = sy; z = sz;
                return true;
            }
        }

        return false;
    }

    // pomocnik, który zmienia ścieżke na pełną jeśli jest podana wzlgędnie
    private static string ResolveReference(string baseDir, string rawRef)
    {
        if (rawRef.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            rawRef.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return rawRef;
        }

        if (rawRef.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            rawRef = StripFileScheme(rawRef);

        try
        {
            if (Path.IsPathRooted(rawRef))
                return NormalizeFull(rawRef);

            return NormalizeFull(Path.Combine(baseDir, rawRef));
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Zamiana ukośników
    private static string NormalizeFull(string path)
    {
        return Path.GetFullPath(path).Replace("\\", "/");
    }

    // Usuwa schemat "file://"
    private static string StripFileScheme(string url)
    {
        if (string.IsNullOrEmpty(url)) return url;
        if (url.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            return url.Substring("file:///".Length);
        if (url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            return url.Substring("file://".Length);
        return url;
    }

    // dokleja schemat "file:///", jeśli go nie ma
    private static string ToFileUrl(string localPath)
    {
        if (localPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            localPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return localPath;

        return "file:///" + localPath.Replace("\\", "/");
    }
}