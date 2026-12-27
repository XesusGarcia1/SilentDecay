#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Herramienta de auditoría rápida de traducciones para Silent Decay.
/// Ejecutar desde: Tools > Silent Decay > Auditar Traducciones
/// Verifica:
/// 1) Claves duplicadas, celdas vacías o comillas rotas en Assets/Resources/Localization.csv
/// 2) Claves usadas en código (Loc.Get / LocalizationManager.Get / ShowLocalized) que falten en el CSV
/// 3) Diálogos o alertas escritos en texto fijo (ShowDialogue / ShowMessage) sin localizar
/// </summary>
public static class LocalizationAuditTool
{
    private const string CSV_PATH = "Assets/Resources/Localization.csv";
    private const string SCRIPTS_DIR = "Assets/Scripts";

    [MenuItem("Tools/Silent Decay/Auditar Traducciones")]
    public static void RunAudit()
    {
        int errors = 0;
        int warnings = 0;
        var csvKeys = new HashSet<string>();

        if (!File.Exists(CSV_PATH))
        {
            Debug.LogError($"[LocalizationAudit] No se encontró {CSV_PATH}");
            return;
        }

        string[] lines = File.ReadAllLines(CSV_PATH);
        var csvParser = new Regex(",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)");

        // 1. Validar estructura y contenido de Localization.csv
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("sep=") || line.StartsWith("Key,"))
                continue;

            if (line.Contains("\\\""))
            {
                Debug.LogError($"[LocalizationAudit] CSV línea {i + 1}: contiene comillas escapadas rotas (\\\"). Usa comillas dobles CSV (\"\").");
                errors++;
            }

            string[] cols = csvParser.Split(line);
            if (cols.Length < 5)
            {
                Debug.LogError($"[LocalizationAudit] CSV línea {i + 1}: faltan columnas ({cols.Length}/5). Línea: {line}");
                errors++;
                continue;
            }

            string key = cols[0].Trim('\uFEFF', '"', ' ');
            if (string.IsNullOrEmpty(key)) continue;

            if (!csvKeys.Add(key))
            {
                Debug.LogError($"[LocalizationAudit] CSV línea {i + 1}: clave DUPLICADA '{key}'.");
                errors++;
            }

            string[] langNames = { "ES", "EN", "PT", "RU" };
            for (int c = 1; c <= 4; c++)
            {
                if (string.IsNullOrWhiteSpace(cols[c].Trim('"')))
                {
                    Debug.LogWarning($"[LocalizationAudit] CSV línea {i + 1}: clave '{key}' tiene vacío el idioma {langNames[c - 1]}.");
                    warnings++;
                }
            }
        }

        // 2. Auditar todos los scripts en Assets/Scripts
        if (Directory.Exists(SCRIPTS_DIR))
        {
            var keyCallRegex = new Regex(@"(?:Loc\.(?:Get|Format)|LocalizationManager\.Instance\.Get(?:Format)?|ShowLocalized(?:Message)?)\(\s*""([a-zA-Z0-9_]+)""");
            var rawDialogueRegex = new Regex(@"(?:ShowDialogue|ShowMessage)\(\s*\$?""([^""]+)""");

            string[] csFiles = Directory.GetFiles(SCRIPTS_DIR, "*.cs", SearchOption.AllDirectories);
            foreach (string file in csFiles)
            {
                string[] fileLines = File.ReadAllLines(file);
                for (int lineIdx = 0; lineIdx < fileLines.Length; lineIdx++)
                {
                    string l = fileLines[lineIdx];
                    string trimmed = l.TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;

                    // Revisar claves usadas en código vs CSV
                    foreach (Match m in keyCallRegex.Matches(l))
                    {
                        string usedKey = m.Groups[1].Value;
                        if (!csvKeys.Contains(usedKey))
                        {
                            Debug.LogError($"[LocalizationAudit] Clave NO encontrada en CSV: '{usedKey}' en {file}:{lineIdx + 1}");
                            errors++;
                        }
                    }

                    // Alertar sobre diálogos/mensajes literales sin localizar
                    foreach (Match m in rawDialogueRegex.Matches(l))
                    {
                        string rawText = m.Groups[1].Value;
                        if (rawText.Length > 3)
                        {
                            Debug.LogWarning($"[LocalizationAudit] Texto fijo sin localizar en {file}:{lineIdx + 1} -> \"{rawText}\"");
                            warnings++;
                        }
                    }
                }
            }
        }

        string summary = $"Auditoría de Traducciones completada:\n" +
                         $"• Claves válidas en CSV: {csvKeys.Count}\n" +
                         $"• Errores críticos: {errors}\n" +
                         $"• Advertencias (textos fijos / vacíos): {warnings}\n\n" +
                         (errors == 0 && warnings == 0
                             ? "¡Todo limpio! Todas las traducciones y diálogos están sincronizados."
                             : "Revisa la Consola de Unity para ver las líneas exactas.");

        Debug.Log($"[LocalizationAudit] {summary.Replace("\n", " | ")}");
        EditorUtility.DisplayDialog("Silent Decay — Auditoría de Traducciones", summary, "OK");
    }
}
#endif
