using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fuente única de verdad para ocultar TODOS los elementos del HUD de juego
/// (cuaderno, pausa, objetivos, fusibles, llaves, mapa guía, REC, batería, subtítulos y controles móviles)
/// durante pantallas de carga, menús, muerte/screamer/respawn y pantallas finales de cualquier mapa.
/// </summary>
public class HUDVisibility : MonoBehaviour
{
    public static HUDVisibility Instance { get; private set; }

    private static string cachedSceneName = "";
    private static bool isNonGameplayScene = true;
    private static float loadingClearGraceUntil = 0f;
    private static ModularHospital.ModularHospitalGenerator cachedHospitalGen;

    private readonly List<Canvas> hiddenMobileCanvases = new List<Canvas>();
    private bool mobileCanvasesCurrentlyHidden = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedSceneName = "";
        isNonGameplayScene = true;
        loadingClearGraceUntil = 0f;
        cachedHospitalGen = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (Instance == null && FindFirstObjectByType<HUDVisibility>() == null)
        {
            GameObject go = new GameObject("[HUDVisibility]");
            go.AddComponent<HUDVisibility>();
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
            RefreshSceneState(SceneManager.GetActiveScene());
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
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        hiddenMobileCanvases.Clear();
        mobileCanvasesCurrentlyHidden = false;
        RefreshSceneState(scene);
    }

    private static void RefreshSceneState(Scene scene)
    {
        cachedSceneName = scene.name ?? "";
        isNonGameplayScene =
            cachedSceneName.Equals("MainMenu", System.StringComparison.OrdinalIgnoreCase) ||
            cachedSceneName.Equals("LoadingScene", System.StringComparison.OrdinalIgnoreCase);

        cachedHospitalGen = null;

        if (isNonGameplayScene)
        {
            // Al entrar a MainMenu o LoadingScene, limpiar banderas de escenas previas
            ElevatorController.IsHospitalVictoryOrEscaping = false;
            PlayerHealth.IsAnyPlayerDeadOrRespawning = false;
            if (cachedSceneName.Equals("MainMenu", System.StringComparison.OrdinalIgnoreCase))
            {
                SceneLoader.IsLoadingTransition = false;
            }
        }
        else
        {
            // Al terminar de cargar una escena de juego, dar un margen breve para evitar parpadeo en el primer frame
            loadingClearGraceUntil = Time.unscaledTime + 0.2f;
            SceneLoader.IsLoadingTransition = false;
            ElevatorController.IsHospitalVictoryOrEscaping = false;
            PlayerHealth.IsAnyPlayerDeadOrRespawning = false;
        }
    }

    /// <summary>
    /// Devuelve true cuando cualquier pantalla de carga, menú, muerte/respawn o pantalla final de mapa está activa
    /// y NO debe dibujarse ningún botón ni indicador del HUD de juego.
    /// </summary>
    public static bool ShouldHideGameplayHUD()
    {
        if (isNonGameplayScene) return true;
        if (SceneLoader.IsLoadingTransition) return true;
        if (Time.unscaledTime < loadingClearGraceUntil) return true;
        if (PlayerHealth.IsAnyPlayerDeadOrRespawning) return true;
        if (ElevatorController.IsHospitalVictoryOrEscaping) return true;
        if (GameEndingManager.isEndingTriggered) return true;

        if (TunnelsGenerator.Instance != null &&
            (TunnelsGenerator.Instance.IsVictoryActive || TunnelsGenerator.Instance.VictoryFadeAlpha > 0.01f))
            return true;

        if (TunnelsFixedMapLogic.Instance != null &&
            (TunnelsFixedMapLogic.Instance.IsVictoryActive || TunnelsFixedMapLogic.Instance.VictoryFadeAlpha > 0.01f))
            return true;

        if (TutorialMapLogic.Instance != null && TutorialMapLogic.Instance.isVictoryActive)
            return true;

        if (SilentDecay.Forest.ForestLoopGameLogic.Instance != null &&
            (SilentDecay.Forest.ForestLoopGameLogic.Instance.IsVictoryActive || SilentDecay.Forest.ForestLoopGameLogic.Instance.VictoryFadeAlpha > 0.01f))
            return true;

        if (cachedHospitalGen != null && cachedHospitalGen.isMenuMode)
            return true;

        return false;
    }

    private void Update()
    {
        if (!isNonGameplayScene && cachedHospitalGen == null &&
            cachedSceneName.IndexOf("Hospital", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            cachedHospitalGen = FindFirstObjectByType<ModularHospital.ModularHospitalGenerator>();
        }

        bool shouldHide = ShouldHideGameplayHUD();
        if (shouldHide && !mobileCanvasesCurrentlyHidden && !isNonGameplayScene)
        {
            HideMobileControlsCanvases();
        }
        else if (!shouldHide && mobileCanvasesCurrentlyHidden)
        {
            RestoreMobileControlsCanvases();
        }
    }

    private void HideMobileControlsCanvases()
    {
        hiddenMobileCanvases.Clear();
        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas c = allCanvases[i];
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;

            string n = c.gameObject.name.ToLower();
            bool isMobileControlCanvas =
                c.GetComponentInChildren<UIVirtualTouchZone>(true) != null ||
                n.Contains("joystick") ||
                n.Contains("mobile") ||
                n.Contains("starterassetsinputs");

            if (isMobileControlCanvas)
            {
                c.enabled = false;
                hiddenMobileCanvases.Add(c);
            }
        }
        mobileCanvasesCurrentlyHidden = true;
    }

    private void RestoreMobileControlsCanvases()
    {
        for (int i = 0; i < hiddenMobileCanvases.Count; i++)
        {
            if (hiddenMobileCanvases[i] != null)
            {
                hiddenMobileCanvases[i].enabled = true;
            }
        }
        hiddenMobileCanvases.Clear();
        mobileCanvasesCurrentlyHidden = false;
    }
}
