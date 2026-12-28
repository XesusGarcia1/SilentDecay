using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Muestra una franja discreta de estilo VHS en la parte superior central con el objetivo actual
/// del capítulo (Hospital, Túneles o Depósito Industrial).
/// Se oculta automáticamente en menús, tutorial, pantallas de carga, pausas o interfaces modales.
/// </summary>
public class ObjectiveHUDManager : MonoBehaviour
{
    public static ObjectiveHUDManager Instance { get; private set; }

    private enum MapMode
    {
        None,
        Hospital,
        Tunnels,
        Depot,
        Forest
    }

    private MapMode currentMap = MapMode.None;
    private float nextRefreshTime = 0f;
    private const float RefreshInterval = 0.4f;

    // Referencias cacheadas por escena (validadas contra desactivaciones dinámicas de mapas)
    private PowerBox cachedPowerBox;
    private SubGenerator[] cachedSubGens;
    private LadderInteract[] cachedLadders;
    private LoreNoteItem[] cachedLoreNotes;
    private PlayerHealth cachedPlayerHealth;
    private ModularHospital.ModularHospitalGenerator cachedHospitalGen;
    private bool postSetupRefreshed = false;

    // Estado del texto actual y pulso sutil cuando cambia el objetivo
    private string currentObjectiveText = "";
    private bool isUrgentObjective = false;
    private float changeHighlightTimer = 0f;
    private float sceneReadyTime = 0f;
    private float sceneLoadTime = 0f;

    // Recursos gráficos reutilizables
    private Texture2D bgTex;
    private Texture2D borderTex;
    private Texture2D accentTex;
    private Texture2D urgentAccentTex;
    private GUIStyle textStyle;
    private GUIStyle shadowStyle;
    private int lastFontSize = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (Instance == null && FindFirstObjectByType<ObjectiveHUDManager>() == null)
        {
            GameObject go = new GameObject("[ObjectiveHUDManager]");
            go.AddComponent<ObjectiveHUDManager>();
            DontDestroyOnLoad(go);
        }
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            EvaluateActiveScene(SceneManager.GetActiveScene());
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
        if (bgTex != null) Destroy(bgTex);
        if (borderTex != null) Destroy(borderTex);
        if (accentTex != null) Destroy(accentTex);
        if (urgentAccentTex != null) Destroy(urgentAccentTex);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EvaluateActiveScene(scene);
    }

    private void EvaluateActiveScene(Scene scene)
    {
        ClearCachedReferences();
        currentObjectiveText = "";
        isUrgentObjective = false;
        changeHighlightTimer = 0f;
        postSetupRefreshed = false;
        sceneLoadTime = Time.unscaledTime;
        sceneReadyTime = sceneLoadTime + 0.6f;
        nextRefreshTime = 0f;

        string sceneName = scene.name ?? "";
        if (sceneName.Equals("MainMenu", System.StringComparison.OrdinalIgnoreCase) ||
            sceneName.Equals("LoadingScene", System.StringComparison.OrdinalIgnoreCase) ||
            sceneName.IndexOf("Tutorial", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            currentMap = MapMode.None;
            return;
        }

        if (sceneName.IndexOf("Hospital", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            currentMap = MapMode.Hospital;
        }
        else if (sceneName.IndexOf("Tunnels", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            currentMap = MapMode.Tunnels;
        }
        else if (sceneName.IndexOf("Depot", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            currentMap = MapMode.Depot;
        }
        else if (sceneName.IndexOf("Forest", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 sceneName.IndexOf("Bosque", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            currentMap = MapMode.Forest;
        }
        else
        {
            currentMap = MapMode.None;
        }
    }

    private void ClearCachedReferences()
    {
        cachedPowerBox = null;
        cachedSubGens = null;
        cachedLadders = null;
        cachedLoreNotes = null;
        cachedPlayerHealth = null;
        cachedHospitalGen = null;
    }

    private static bool NeedsArrayRefresh<T>(T[] arr) where T : Component
    {
        if (arr == null || arr.Length == 0) return true;
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] == null || !arr[i].gameObject.activeInHierarchy)
                return true;
        }
        return false;
    }

    private void Update()
    {
        if (currentMap == MapMode.None) return;

        if (changeHighlightTimer > 0f)
        {
            changeHighlightTimer = Mathf.Max(0f, changeHighlightTimer - Time.unscaledDeltaTime);
        }

        if (Time.unscaledTime < nextRefreshTime) return;
        nextRefreshTime = Time.unscaledTime + RefreshInterval;

        // Re-escaneo único después de 1.0s para capturar objetos sorteados por DelayedSetupRoutine (0.2s)
        if (!postSetupRefreshed && Time.unscaledTime >= sceneLoadTime + 1.0f)
        {
            postSetupRefreshed = true;
            ClearCachedReferences();
        }

        RefreshSceneReferencesIfNeeded();
        UpdateObjectiveText();
    }

    private void RefreshSceneReferencesIfNeeded()
    {
        if (cachedPlayerHealth == null || !cachedPlayerHealth.gameObject.activeInHierarchy)
            cachedPlayerHealth = FindFirstObjectByType<PlayerHealth>();

        if (cachedLoreNotes == null)
            cachedLoreNotes = FindObjectsByType<LoreNoteItem>(FindObjectsSortMode.None);

        if (currentMap == MapMode.Hospital)
        {
            if (cachedHospitalGen == null || !cachedHospitalGen.gameObject.activeInHierarchy)
                cachedHospitalGen = FindFirstObjectByType<ModularHospital.ModularHospitalGenerator>();

            // Crítico: en el Hospital, HospitalFixedMapLogic desactiva las PowerBox/SubGenerators no elegidas a los 0.2s.
            // Un objeto desactivado NO es null en Unity, así que validamos activeInHierarchy.
            if (cachedPowerBox == null || !cachedPowerBox.gameObject.activeInHierarchy)
                cachedPowerBox = FindFirstObjectByType<PowerBox>();

            if (NeedsArrayRefresh(cachedSubGens))
                cachedSubGens = FindObjectsByType<SubGenerator>(FindObjectsSortMode.None);
        }
        else if (currentMap == MapMode.Depot)
        {
            if (NeedsArrayRefresh(cachedLadders))
                cachedLadders = FindObjectsByType<LadderInteract>(FindObjectsSortMode.None);
        }
    }

    private void UpdateObjectiveText()
    {
        string nextText = "";
        bool urgent = false;

        switch (currentMap)
        {
            case MapMode.Hospital:
                nextText = ComputeHospitalObjective(out urgent);
                break;

            case MapMode.Tunnels:
                nextText = ComputeTunnelsObjective(out urgent);
                break;

            case MapMode.Depot:
                nextText = ComputeDepotObjective(out urgent);
                break;

            case MapMode.Forest:
                nextText = ComputeForestObjective(out urgent);
                break;
        }

        if (!string.Equals(nextText, currentObjectiveText, System.StringComparison.Ordinal))
        {
            if (!string.IsNullOrEmpty(currentObjectiveText) && !string.IsNullOrEmpty(nextText))
            {
                changeHighlightTimer = 1.6f;
            }
            currentObjectiveText = nextText;
        }

        isUrgentObjective = urgent;
    }

    private string ComputeHospitalObjective(out bool urgent)
    {
        urgent = false;

        if (cachedPowerBox != null && cachedPowerBox.gameObject.activeInHierarchy && cachedPowerBox.isPowerOut)
        {
            urgent = true;
            int totalGens = 0;
            int activeGens = 0;
            if (cachedSubGens != null)
            {
                for (int i = 0; i < cachedSubGens.Length; i++)
                {
                    if (cachedSubGens[i] == null || !cachedSubGens[i].gameObject.activeInHierarchy) continue;
                    totalGens++;
                    if (cachedSubGens[i].isOn) activeGens++;
                }
            }

            if (totalGens > 0 && activeGens < totalGens)
            {
                return Loc.Format("obj_hosp_subgens", activeGens, totalGens);
            }

            bool needsSpareFuse = cachedPowerBox.repairsCount >= cachedPowerBox.maxFreeRepairs && cachedPowerBox.fusesCount <= 0;
            if (needsSpareFuse)
            {
                return Loc.Get("obj_hosp_need_fuse");
            }

            return Loc.Get("obj_hosp_fusebox");
        }

        if (ElevatorController.hasKeycard)
        {
            return Loc.Get("obj_hosp_elevator");
        }

        int foundNotesCount = 0;
        if (NotepadUIManager.foundNotes != null)
        {
            for (int i = 0; i < NotepadUIManager.foundNotes.Length; i++)
            {
                if (NotepadUIManager.foundNotes[i] >= 0) foundNotesCount++;
            }
        }

        if (foundNotesCount < 7)
        {
            return Loc.Format("obj_hosp_notes", foundNotesCount);
        }

        return Loc.Get("obj_hosp_office");
    }

    private string ComputeTunnelsObjective(out bool urgent)
    {
        urgent = false;

        // Soportar ambos controladores de Túneles: TunnelsGenerator (usado en TunnelsMap.unity) y TunnelsFixedMapLogic
        if (TunnelsGenerator.Instance != null)
        {
            if (TunnelsGenerator.escapeState != TunnelsGenerator.EscapeState.Idle)
            {
                // El panel de alarma de TunnelsGenerator ya muestra el estado urgente de drenaje / escotilla.
                return "";
            }

            if (TunnelsPowerOutageManager.isGlobalPowerOutage)
            {
                urgent = true;
                return Loc.Get("obj_tunn_blackout");
            }

            int activated = TunnelsGenerator.Instance.ActivatedSubGenCount;
            if (activated < 3)
            {
                return Loc.Format("obj_tunn_subgens", activated);
            }

            return Loc.Get("obj_tunn_console");
        }

        if (TunnelsFixedMapLogic.Instance != null)
        {
            if (TunnelsFixedMapLogic.escapeState != TunnelsFixedMapLogic.EscapeState.Idle)
            {
                return "";
            }

            if (TunnelsPowerOutageManager.isGlobalPowerOutage)
            {
                urgent = true;
                return Loc.Get("obj_tunn_blackout");
            }

            int activated = TunnelsFixedMapLogic.Instance.ActivatedSubGenCount;
            if (activated < 3)
            {
                return Loc.Format("obj_tunn_subgens", activated);
            }

            return Loc.Get("obj_tunn_console");
        }

        return "";
    }

    private static bool HasDepotExitKey()
    {
        if (MetalKeyItem.collectedKeys == null) return false;
        if (MetalKeyItem.collectedKeys.Contains("EXITKEY_01")) return true;
        foreach (string key in MetalKeyItem.collectedKeys)
        {
            if (!string.IsNullOrEmpty(key) &&
                key.IndexOf("EXITKEY", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    private string ComputeDepotObjective(out bool urgent)
    {
        urgent = false;

        if (HasDepotExitKey())
        {
            return Loc.Get("obj_depot_exit");
        }

        if (LadderPartItem.isCarryingPart)
        {
            return Loc.Get("obj_depot_ladder_carry");
        }

        if (cachedLadders != null)
        {
            for (int i = 0; i < cachedLadders.Length; i++)
            {
                LadderInteract ladder = cachedLadders[i];
                if (ladder == null || !ladder.gameObject.activeInHierarchy) continue;
                if (ladder.isBroken && !ladder.IsFullyRepaired)
                {
                    int total = Mathf.Max(1, ladder.TotalParts);
                    int installed = Mathf.Clamp(LadderInteract.installedParts, 0, total);
                    return Loc.Format("obj_depot_ladder", installed, total);
                }
            }
        }

        return Loc.Get("obj_depot_keys");
    }

    private string ComputeForestObjective(out bool urgent)
    {
        urgent = false;

        if (Monsters.ElVelado.ElVeladoAIController.Instance != null &&
            Monsters.ElVelado.ElVeladoAIController.Instance.IsHunting)
        {
            urgent = true;
            return Loc.Get("obj_forest_survive");
        }

        if (SilentDecay.Forest.ForestLoopGameLogic.Instance != null)
        {
            if (SilentDecay.Forest.ForestLoopGameLogic.Instance.IsExitUnlocked)
            {
                return Loc.Get("obj_forest_exit");
            }

            return Loc.Format(
                "obj_forest_trails",
                SilentDecay.Forest.ForestLoopGameLogic.Instance.CurrentStage,
                SilentDecay.Forest.ForestLoopGameLogic.Instance.RequiredStages
            );
        }

        return "";
    }

    private bool ShouldHideHUD()
    {
        if (HUDVisibility.ShouldHideGameplayHUD()) return true;
        if (currentMap == MapMode.None) return true;
        if (string.IsNullOrEmpty(currentObjectiveText)) return true;
        if (Time.unscaledTime < sceneReadyTime) return true;
        if (Time.timeScale == 0f) return true;
        if (PauseMenuManager.Instance != null && PauseMenuManager.Instance.IsGamePaused) return true;
        if (NotepadUIManager.IsOpen || NotepadUIManager.isReadingFullscreen) return true;
        if (GuideMapUI.isOpen) return true;
        if (KeypadController.AnyKeypadOpen) return true;
        if (GameEndingManager.isEndingTriggered) return true;
        if (cachedPlayerHealth != null && cachedPlayerHealth.IsDead) return true;
        if (cachedHospitalGen != null && cachedHospitalGen.isMenuMode) return true;

        if (TunnelsGenerator.Instance != null)
        {
            if (TunnelsGenerator.Instance.IsVictoryActive) return true;
            if (TunnelsGenerator.escapeState != TunnelsGenerator.EscapeState.Idle) return true;
        }

        if (TunnelsFixedMapLogic.Instance != null)
        {
            if (TunnelsFixedMapLogic.Instance.IsVictoryActive) return true;
            if (TunnelsFixedMapLogic.escapeState != TunnelsFixedMapLogic.EscapeState.Idle) return true;
        }

        if (cachedLoreNotes != null)
        {
            for (int i = 0; i < cachedLoreNotes.Length; i++)
            {
                if (cachedLoreNotes[i] != null && cachedLoreNotes[i].gameObject.activeInHierarchy && cachedLoreNotes[i].IsReading)
                    return true;
            }
        }

        return false;
    }

    private void EnsureResources(int fontSize)
    {
        if (bgTex == null) bgTex = MakeTex(new Color(0.03f, 0.03f, 0.045f, 0.72f));
        if (borderTex == null) borderTex = MakeTex(new Color(0.45f, 0.42f, 0.40f, 0.28f));
        if (accentTex == null) accentTex = MakeTex(new Color(0.76f, 0.22f, 0.18f, 0.90f));
        if (urgentAccentTex == null) urgentAccentTex = MakeTex(new Color(0.95f, 0.26f, 0.16f, 1.0f));

        if (textStyle == null || lastFontSize != fontSize)
        {
            lastFontSize = fontSize;
            textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = true,
                padding = new RectOffset(0, 0, 0, 0)
            };
            textStyle.normal.textColor = new Color(0.90f, 0.88f, 0.83f, 0.96f);

            shadowStyle = new GUIStyle(textStyle);
            shadowStyle.richText = true;
            shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        }
    }

    private static Texture2D MakeTex(Color col)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, col);
        t.Apply();
        return t;
    }

    private void OnGUI()
    {
        if (ShouldHideHUD()) return;

        int prevDepth = GUI.depth;
        GUI.depth = 10;

        Rect safe = PlatformUI.GetSafeAreaGUI();
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.76f, 1.32f);
        int fontSize = Mathf.Clamp(Mathf.RoundToInt((PlatformUI.IsMobile ? 21f : 18f) * scale), 13, 26);

        EnsureResources(fontSize);

        string prefix = Loc.Get("obj_prefix");
        string accentHex = isUrgentObjective ? "#FF6B57" : "#CFA18D";
        string formatted = $"<color={accentHex}><b>{prefix}:</b></color>  {currentObjectiveText}";
        string shadowFormatted = $"<color=#000000D9><b>{prefix}:</b>  {currentObjectiveText}</color>";
        string plain = $"{prefix}:  {currentObjectiveText}";

        float maxBoxWidth = Mathf.Clamp(safe.width * (PlatformUI.IsMobile ? 0.50f : 0.44f), 260f, 640f);
        float horizontalPad = Mathf.Round(18f * scale);
        float verticalPad = Mathf.Round(8f * scale);

        GUIContent measureContent = new GUIContent(plain);
        Vector2 singleLineSize = textStyle.CalcSize(measureContent);
        float contentWidth = Mathf.Min(singleLineSize.x + 12f, maxBoxWidth - horizontalPad * 2f);
        float contentHeight = textStyle.CalcHeight(new GUIContent(formatted), contentWidth);

        float boxWidth = Mathf.Clamp(contentWidth + horizontalPad * 2f, 210f, maxBoxWidth);
        float boxHeight = Mathf.Max(Mathf.Round(34f * scale), contentHeight + verticalPad * 2f);

        float boxX = safe.x + (safe.width - boxWidth) * 0.5f;
        float boxY = safe.y + Mathf.Round(14f * scale);

        Rect boxRect = new Rect(boxX, boxY, boxWidth, boxHeight);

        // Fondo oscuro VHS semitransparente
        GUI.DrawTexture(boxRect, bgTex);

        // Borde sutil
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, boxRect.width, 1f), borderTex);
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.yMax - 1f, boxRect.width, 1f), borderTex);
        GUI.DrawTexture(new Rect(boxRect.xMax - 1f, boxRect.y, 1f, boxRect.height), borderTex);

        // Franja izquierda de acento (pulsa suavemente si el objetivo acaba de actualizarse o es urgente)
        float accentWidth = Mathf.Max(3f, Mathf.Round(3.5f * scale));
        Color prevColor = GUI.color;
        if (isUrgentObjective)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5.0f);
            GUI.color = new Color(1f, 1f, 1f, pulse);
            GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, accentWidth, boxRect.height), urgentAccentTex);
        }
        else if (changeHighlightTimer > 0f)
        {
            float flash = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 10.0f);
            GUI.color = new Color(1f, 0.92f, 0.85f, flash);
            GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, accentWidth, boxRect.height), urgentAccentTex);
        }
        else
        {
            GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, accentWidth, boxRect.height), accentTex);
        }
        GUI.color = prevColor;

        Rect textRect = new Rect(
            boxRect.x + horizontalPad * 0.85f,
            boxRect.y + verticalPad * 0.5f,
            boxRect.width - horizontalPad * 1.5f,
            boxRect.height - verticalPad
        );

        // Sombra suave para legibilidad sobre cualquier fondo
        GUI.Label(new Rect(textRect.x + 1f, textRect.y + 1f, textRect.width, textRect.height), shadowFormatted, shadowStyle);
        GUI.Label(textRect, formatted, textStyle);

        GUI.depth = prevDepth;
    }
}
