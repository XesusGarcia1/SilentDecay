using UnityEngine;

/// <summary>
/// Acceso rápido centralizado a traducciones de LocalizationManager (ES, EN, PT, RU).
/// Usar siempre Loc.Get("clave") o Loc.Format("clave", arg) en lugar de textos fijos en español.
/// </summary>
public static class Loc
{
    public static LocalizationManager.Idioma Current
        => LocalizationManager.Instance != null
            ? LocalizationManager.Instance.GetIdiomaActual()
            : LocalizationManager.Idioma.ENGLISH;

    public static string Get(string key, string fallback = null)
    {
        if (string.IsNullOrEmpty(key)) return fallback ?? "";

        var mgr = LocalizationManager.Instance;
        if (mgr != null)
        {
            string val = mgr.Get(key);
            if (val != $"[{key}]")
            {
                return val;
            }
            Debug.LogWarning($"[Loc] Clave de traducción no encontrada en Localization.csv: '{key}'");
        }

        return !string.IsNullOrEmpty(fallback) ? fallback : $"[{key}]";
    }

    public static string Format(string key, params object[] args)
    {
        string template = Get(key);
        if (args == null || args.Length == 0) return template;
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }
}
