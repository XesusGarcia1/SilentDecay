using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Coordinador principal del menú. Inicializa sistemas y delega
/// el renderizado de cada pantalla a sus subcomponentes.
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    // ─── Estado compartido (accesible por los subcomponentes) ────────────────
    public static bool startedFromMenu = false;

    public enum MenuState { Main, LevelSelect, PlayOptions, DepotOptions, Settings }
    [HideInInspector] public MenuState currentState = MenuState.Main;

    // ─── Referencias ─────────────────────────────────────────────────────────

    [Header("Título Personalizado")]
    public string gameTitle = "SILENT DECAY";
    public Texture2D titleLogo; // NUEVA VARIABLE PARA EL LOGO
    [Range(20f, 500f)]
    public float logoHeight = 80f; // Controla el tamaño del logo desde el Inspector

    [Header("Configuración de Niveles")]
    [Tooltip("Si es true, desbloquea todos los mapas en el carrusel para pruebas sin necesidad de completar los anteriores")]
    public bool unlockAllMapsDebug = false;
    [Tooltip("Marcar esta casilla en el Inspector borra el progreso guardado de campaña (PlayerPrefs) para probar como un jugador nuevo")]
    public bool resetCampaignProgress = false;

    [Header("Versión visible en Menú")]
    [Tooltip("Mostrar etiqueta discreta de versión (Application.version) en la esquina inferior izquierda del Menú Principal")]
    public bool showVersionLabel = true;

    [Header("Configuración Versión Demo (PC / Pruebas)")]
    [Tooltip("Si es true, el juego se compila como Versión Demo: solo el Nivel 1 (Hospital) es jugable, los demás niveles quedan bloqueados y al terminar el Hospital muestra la pantalla de victoria Demo")]
    public bool isDemoBuild = false;
    [Tooltip("Enlace a la tienda para adquirir el juego completo")]
    public string fullGameStoreURL = "https://xevorastudio.itch.io/silent-decay";

    [Header("Simulación de Plataforma (Solo Editor)")]
    [Tooltip("Solo en el Editor de Unity: activa la vista/textos de celular (icono de mano, sensibilidad táctil, sin Pantalla Completa) para previsualizar móvil sin compilar APK.")]
    public bool simulateMobileInEditor = false;

    [Header("Modo de Pruebas Global (Developer Test Mode)")]
    [Tooltip("Activa todas las ayudas globales: Inicia con tarjeta, burla tarjeta, burla energía en Hospital; auto-activa generadores en Túneles; y entrega todas las llaves, repara escaleras y da mapa en Depósito")]
    public bool testModeEnableAll = false;

    [Header("Opciones de Pruebas - Hospital")]
    [Tooltip("Hospital: Iniciar la partida con la tarjeta de acceso")]
    public bool testStartWithKeycard = false;
    [Tooltip("Hospital: Burlar la tarjeta de acceso (abierto directamente)")]
    public bool testBypassKeycard = false;
    [Tooltip("Hospital: Burlar la energía eléctrica del elevador")]
    public bool testBypassPower = false;

    [Header("Opciones de Pruebas - Túneles")]
    [Tooltip("Túneles: Auto-activar todos los subgeneradores al iniciar")]
    public bool testAutoActivateGenerators = false;

    [Header("Opciones de Pruebas - Depósito Industrial")]
    [Tooltip("Depósito: Iniciar con todas las llaves recolectadas")]
    public bool testDepotGiveAllKeys = false;
    [Tooltip("Depósito: Escalera ya armada y reparada desde el inicio")]
    public bool testDepotLadderRepaired = false;
    [Tooltip("Depósito: Iniciar con el mapa de guía en el inventario")]
    public bool testDepotGiveGuideMap = false;

    [Header("Estilos de Botones y Tipografía")]
    public Texture2D btnNormalTexture;
    public Texture2D btnHoverTexture;
    [Tooltip("Fuente opcional (.ttf/.otf) para todo el menú. Asegúrate de que soporte español, portugués y cirílico si la asignas.")]
    public Font menuFont;

    [Header("Redes Sociales")]
    public string instagramURL     = "https://www.instagram.com/lxesusgarcial";
    public string facebookURL      = "https://www.facebook.com/lXesusGarcial";
    [Tooltip("Canal Oficial de YouTube del Estudio / Juegos")]
    public string youtubeStudioURL = "https://www.youtube.com/@Xevora-Studios";
    [Tooltip("Canal Oficial de YouTube del Artista")]
    public string youtubeArtistURL = "https://www.youtube.com/@Xesus_Garcia";
    [HideInInspector] public string youtubeURL = "https://www.youtube.com/@Xevora-Studios";

    [Header("Sonidos de Menú")]
    public AudioClip menuMusic;

    // ─── Estado de audio ─────────────────────────────────────────────────────
    [HideInInspector] public AudioSource menuAudioSource;
    [HideInInspector] public AudioSource sfxAudioSource;
    [HideInInspector] public AudioClip   buttonClickSound;

    // ─── Opciones persistentes ───────────────────────────────────────────────
    [HideInInspector] public float mouseSensitivity = 2.0f;
    [HideInInspector] public float masterVolume     = 1.0f;
    [HideInInspector] public bool  isFullscreen     = true;
    [HideInInspector] public bool  useClassicMenu   = false;

    // ─── Texturas de overlay VHS / Backrooms ─────────────────────────────────
    [HideInInspector] public Texture2D sidebarTex;
    private Texture2D scanlineTex;

    // ─── Subcomponentes de pantalla ──────────────────────────────────────────
    [HideInInspector] public MenuCameraController     cameraController;
    [HideInInspector] public MenuScreenMain           screenMain;
    [HideInInspector] public MenuScreenLevelSelect    screenLevelSelect;
    [HideInInspector] public MenuScreenPlayOptions    screenPlayOptions;
    [HideInInspector] public MenuScreenDepotOptions   screenDepotOptions;
    [HideInInspector] public MenuScreenSettings       screenSettings;

    // ─── Estado de transición de UI (evita doble toque y toques fantasma en Android) ───
    private float stateChangedTime = -10f;
    public bool CanAcceptInput => (Time.unscaledTime - stateChangedTime) >= 0.08f;

    // ─────────────────────────────────────────────────────────────────────────
    void Awake()
    {
        PlatformUI.SimulateMobileInEditor = simulateMobileInEditor;
        CheckSaveDataVersion();
        DevTestSettings.SyncFromMainMenu(this);
    }

    void OnValidate()
    {
        PlatformUI.SimulateMobileInEditor = simulateMobileInEditor;
        if (resetCampaignProgress)
        {
            ResetCampaignProgress();
            resetCampaignProgress = false;
        }
        DevTestSettings.SyncFromMainMenu(this);
    }

    void Start()
    {
        PlatformUI.SimulateMobileInEditor = simulateMobileInEditor;
        DevTestSettings.SyncFromMainMenu(this);
        InitRenderSettings();
        InitScreenOrientation();
        InitTextures();
        InitPreferences();
        InitAudio();
        InitSubScreens();
    }

    // ─── Inicialización ───────────────────────────────────────────────────────

    void InitRenderSettings()
    {
        RenderSettings.ambientMode           = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight          = Color.black;
        RenderSettings.ambientSkyColor       = Color.black;
        RenderSettings.ambientEquatorColor   = Color.black;
        RenderSettings.ambientGroundColor    = Color.black;
        RenderSettings.ambientIntensity      = 0.0f;
        RenderSettings.reflectionIntensity   = 0.0f;
        RenderSettings.fog                   = true;
        RenderSettings.fogColor              = Color.black;
        RenderSettings.fogMode               = FogMode.ExponentialSquared;
        RenderSettings.fogDensity            = 0.08f;

        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional)
            {
                l.enabled   = false;
                l.intensity = 0f;
            }
        }
    }

    void InitScreenOrientation()
    {
        Screen.orientation                     = ScreenOrientation.AutoRotation;
        Screen.autorotateToPortrait            = false;
        Screen.autorotateToPortraitUpsideDown  = false;
        Screen.autorotateToLandscapeLeft       = true;
        Screen.autorotateToLandscapeRight      = true;
    }



    void InitTextures()
    {
        // Viñeta radial cinematográfica Backrooms (centro abierto al pasillo 3D, bordes oscuros para legibilidad)
        int vigSize = 128;
        sidebarTex = new Texture2D(vigSize, vigSize, TextureFormat.RGBA32, false);
        sidebarTex.wrapMode = TextureWrapMode.Clamp;
        Color[] vigPix = new Color[vigSize * vigSize];
        for (int y = 0; y < vigSize; y++)
        {
            float ny = (y / (float)(vigSize - 1)) * 2f - 1f;
            for (int x = 0; x < vigSize; x++)
            {
                float nx = (x / (float)(vigSize - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx * 0.85f + ny * ny * 1.15f);
                float alpha = Mathf.Lerp(0.22f, 0.78f, Mathf.Clamp01(Mathf.Pow(dist * 0.82f, 1.5f)));
                vigPix[y * vigSize + x] = new Color(0.02f, 0.025f, 0.022f, alpha);
            }
        }
        sidebarTex.SetPixels(vigPix);
        sidebarTex.Apply();

        // Textura ultra sutil de scanlines VHS (4 px de patrón vertical)
        scanlineTex = new Texture2D(2, 4, TextureFormat.RGBA32, false);
        scanlineTex.wrapMode = TextureWrapMode.Repeat;
        scanlineTex.filterMode = FilterMode.Point;
        Color clearLine = new Color(0f, 0f, 0f, 0f);
        Color darkLine  = new Color(0f, 0f, 0f, 0.055f);
        for (int y = 0; y < 4; y++)
        {
            Color row = (y == 0) ? darkLine : clearLine;
            scanlineTex.SetPixel(0, y, row);
            scanlineTex.SetPixel(1, y, row);
        }
        scanlineTex.Apply();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void InitPreferences()
    {
        mouseSensitivity     = PlayerPrefs.GetFloat("MouseSensitivity", 2.0f);
        masterVolume         = PlayerPrefs.GetFloat("MasterVolume", 1.0f);
        AudioListener.volume = masterVolume;
        isFullscreen         = Screen.fullScreen;
        useClassicMenu       = PlayerPrefs.GetInt("MenuStyle", 0) == 1;

        int qualityIdx = PlayerPrefs.GetInt("QualityLevel", 2);
        QualitySettings.SetQualityLevel(qualityIdx, true);
    }

    void InitAudio()
    {
        GameObject audioObj = new GameObject("MenuAudioSource");
        audioObj.transform.SetParent(transform);
        menuAudioSource            = audioObj.AddComponent<AudioSource>();
        menuAudioSource.loop       = true;
        menuAudioSource.spatialBlend = 0f;
        menuAudioSource.volume     = masterVolume * 0.6f;

        AudioClip clip = menuMusic != null ? menuMusic : Resources.Load<AudioClip>("Audio/Menu/Silent Decay Music Menu");
        if (clip != null)
        {
            menuAudioSource.clip = clip;
            menuAudioSource.Play();
        }

        buttonClickSound = Resources.Load<AudioClip>("Audio/Compartido/Interruptor");
        GameObject sfxObj = new GameObject("MenuSFXAudioSource");
        sfxObj.transform.SetParent(transform);
        sfxAudioSource              = sfxObj.AddComponent<AudioSource>();
        sfxAudioSource.spatialBlend = 0f;
        sfxAudioSource.volume       = masterVolume * 0.85f;
    }

    void InitSubScreens()
    {
        cameraController  = new MenuCameraController();
        cameraController.Init(this);

        screenMain        = gameObject.AddComponent<MenuScreenMain>();
        screenMain.Init(this);

        screenLevelSelect = gameObject.AddComponent<MenuScreenLevelSelect>();
        screenLevelSelect.Init(this);

        screenPlayOptions = gameObject.AddComponent<MenuScreenPlayOptions>();
        screenPlayOptions.Init(this);

        screenDepotOptions = gameObject.AddComponent<MenuScreenDepotOptions>();
        screenDepotOptions.Init(this);

        screenSettings    = gameObject.AddComponent<MenuScreenSettings>();
        screenSettings.Init(this);
    }

    // ─── Helpers públicos ─────────────────────────────────────────────────────

    public void PlayClickSound()
    {
        if (buttonClickSound != null && sfxAudioSource != null)
            sfxAudioSource.PlayOneShot(buttonClickSound, 0.45f);
    }

    public void GoTo(MenuState state)
    {
        currentState = state;
        stateChangedTime = Time.unscaledTime;
        // Limpiar controles activos de IMGUI para evitar que el primer toque en la nueva pantalla se pierda en móvil
        GUIUtility.hotControl = 0;
        GUIUtility.keyboardControl = 0;
    }

    // ─────────────────────────────────────────────────────────────────────────
    void Update()
    {
        PlatformUI.SimulateMobileInEditor = simulateMobileInEditor;
        cameraController?.Tick();

        // Soporte para botón/gesto Atrás de Android y tecla ESC en subpantallas del menú
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            HandleBackNavigation();
        }
    }

    private void HandleBackNavigation()
    {
        switch (currentState)
        {
            case MenuState.Settings:
                screenSettings?.HandleBackPressed();
                break;

            case MenuState.PlayOptions:
            case MenuState.DepotOptions:
                PlayClickSound();
                GoTo(MenuState.LevelSelect);
                break;

            case MenuState.LevelSelect:
                PlayClickSound();
                GoTo(MenuState.Main);
                break;
        }
    }

    private MenuStyles cachedStyles;

    void OnGUI()
    {
        // Escalado UNIFORME (sin deformación horizontal en pantallas 20:9 de celular)
        PlatformUI.GetUniformVirtualCanvas(1920f, 1080f, out float scale, out float vW, out float vH);
        Matrix4x4 svMat = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        // Asegurar texturas tras cambios de contexto gráfico en Android
        if (sidebarTex == null || scanlineTex == null) InitTextures();

        // Viñeta cinematográfica + líneas de escaneo VHS ultra tenues
        GUI.DrawTexture(new Rect(0f, 0f, vW, vH), sidebarTex);
        GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, vW, vH), scanlineTex, new Rect(0f, 0f, 1f, vH / 4f));

        // --- FILTRO DE BRILLO / GAMMA UI EN TIEMPO REAL ---
        float currentGamma = GammaManager.ActiveGamma;
        if (currentGamma < 1.00f)
        {
            float opacity = Mathf.Lerp(0f, 0.85f, (1.00f - currentGamma) / 0.50f);
            Color prevColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, opacity);
            GUI.DrawTexture(new Rect(0f, 0f, vW, vH), Texture2D.whiteTexture);
            GUI.color = prevColor;
        }

        // Estilos compartidos cacheados
        if (cachedStyles == null)
        {
            Font resolvedFont = menuFont != null ? menuFont : Resources.Load<Font>("Fonts/MenuFont");
            cachedStyles = new MenuStyles(btnNormalTexture, btnHoverTexture, resolvedFont);
        }
        var styles = cachedStyles;

        // En la pantalla principal en modo moderno: degradado lateral izquierdo cinematográfico
        if (currentState == MenuState.Main && !useClassicMenu && styles.LeftGradientTex != null)
        {
            GUI.DrawTexture(new Rect(0f, 0f, vW, vH), styles.LeftGradientTex);
        }

        // Esquinas sutiles de visor de cámara VHS (estética Backrooms Found Footage)
        Rect safeGuiAll = PlatformUI.GetSafeAreaGUI();
        float safeLeft   = safeGuiAll.x / scale;
        float safeTop    = safeGuiAll.y / scale;
        float safeWidth  = safeGuiAll.width / scale;
        float safeHeight = safeGuiAll.height / scale;
        DrawViewfinderCorners(styles.WhiteTex, safeLeft, safeTop, safeWidth, safeHeight);

        int secs = Mathf.Max(1, Mathf.FloorToInt(Time.unscaledTime) + 1);
        string liveTime = string.Format("{0:00}:{1:00}:{2:00}", (secs / 3600) % 24, (secs / 60) % 60, secs % 60);
        bool recBlink = (Mathf.FloorToInt(Time.unscaledTime * 2f) % 2) == 0;
        string recDot = recBlink ? "<color=#DF2A24>●</color>" : "<color=#55201E>●</color>";
        string vhsStripText = $"{recDot} REC  {liveTime}  |  VHS  |  BACKROOMS ARCHIVE  |  OCT.24 1997";

        // Transición suave (fade-in 0.20s) al cambiar de pantalla para fluidez moderna
        float screenAlpha = Mathf.Clamp01((Time.unscaledTime - stateChangedTime) / 0.20f);

        if (currentState == MenuState.Main && !useClassicMenu)
        {
            // ─── COMPOSICIÓN MODERNA ASIMÉTRICA (IZQUIERDA) EN MENÚ PRINCIPAL ───
            float colX = safeLeft + 78f;
            float colW = Mathf.Min(560f, safeWidth * 0.50f);
            float headerH = (titleLogo != null) ? Mathf.Max(155f, logoHeight + 52f) : 145f;
            float buttonsH = 350f;
            float totalBlockH = headerH + 22f + buttonsH;
            float blockTopY = Mathf.Clamp((vH - totalBlockH) * 0.44f, safeTop + 68f, vH - totalBlockH - 72f);

            // Línea vertical fina de acento carmesí junto al bloque del menú
            Color prevBarCol = GUI.color;
            GUI.color = new Color(0.80f, 0.16f, 0.14f, 0.65f * screenAlpha);
            GUI.DrawTexture(new Rect(colX - 20f, blockTopY + 8f, 2f, totalBlockH - 36f), styles.WhiteTex);
            GUI.color = prevBarCol;

            // Encabezado (Logo + cinta VHS viva alineados a la izquierda)
            GUILayout.BeginArea(new Rect(colX, blockTopY, colW + 120f, headerH));
            if (titleLogo != null)
            {
                float height = logoHeight;
                float width = Mathf.Min(colW + 80f, height * ((float)titleLogo.width / titleLogo.height));
                GUILayout.Label(titleLogo, GUILayout.Width(width), GUILayout.Height(height));
            }
            else
            {
                GUIStyle leftTitle = new GUIStyle(styles.Title) { alignment = TextAnchor.MiddleLeft };
                GUILayout.Label(gameTitle, leftTitle, GUILayout.Height(70));
            }

            GUILayout.Space(6);
            GUIStyle leftSub = new GUIStyle(styles.SubTitle) { alignment = TextAnchor.MiddleLeft, fontSize = 16 };
            GUILayout.Label(vhsStripText, leftSub, GUILayout.Height(24));
            GUILayout.EndArea();

            // Botones principales alineados a la izquierda
            Color prevGuiColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.15f, 1f, screenAlpha));
            GUILayout.BeginArea(new Rect(colX, blockTopY + headerH + 14f, colW, buttonsH));
            screenMain?.Draw(styles);
            GUILayout.EndArea();
            GUI.color = prevGuiColor;
        }
        else
        {
            // ─── COMPOSICIÓN CENTRADA PARA SUBPANTALLAS (CAPÍTULOS, OPCIONES, AJUSTES) ───
            float topY = 46f;
            float areaHeight = (titleLogo != null) ? Mathf.Max(135f, logoHeight + 44f) : 135f;
            GUILayout.BeginArea(new Rect(0f, topY, vW, areaHeight));

            if (titleLogo != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                float height = logoHeight;
                float width = height * ((float)titleLogo.width / titleLogo.height);
                GUILayout.Label(titleLogo, GUILayout.Width(width), GUILayout.Height(height));
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label(gameTitle, styles.Title, GUILayout.Height(65));
            }

            GUILayout.Label(vhsStripText, styles.SubTitle, GUILayout.Height(24));
            GUILayout.EndArea();

            bool isSettingsCalibrating = (currentState == MenuState.Settings && screenSettings != null && screenSettings.IsCalibrating);
            float logoAreaBottom = topY + areaHeight + 10f;
            float availableH = vH - logoAreaBottom - 24f;

            float menuW = (currentState == MenuState.LevelSelect) ? 1060f :
                          (currentState == MenuState.PlayOptions || currentState == MenuState.DepotOptions) ? 1060f :
                          (isSettingsCalibrating ? 840f : (currentState == MenuState.Settings ? 780f : 600f));
            menuW = Mathf.Min(menuW, vW - 60f);

            float menuH = isSettingsCalibrating ? Mathf.Min(650f, availableH) : Mathf.Min(780f, availableH);
            float menuY = logoAreaBottom;

            Color prevGuiColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.15f, 1f, screenAlpha));

            Rect areaRect = new Rect((vW - menuW) * 0.5f, menuY, menuW, menuH);
            if (currentState != MenuState.Main && currentState != MenuState.LevelSelect)
            {
                GUILayout.BeginArea(areaRect, styles.PanelBox);
            }
            else
            {
                GUILayout.BeginArea(areaRect);
            }
            GUILayout.Space(8);

            switch (currentState)
            {
                case MenuState.Main:         screenMain?.Draw(styles);         break;
                case MenuState.LevelSelect:  screenLevelSelect?.Draw(styles);  break;
                case MenuState.PlayOptions:  screenPlayOptions?.Draw(styles);  break;
                case MenuState.DepotOptions: screenDepotOptions?.Draw(styles); break;
                case MenuState.Settings:     screenSettings?.Draw(styles);     break;
            }

            GUILayout.EndArea();
            GUI.color = prevGuiColor;
        }

        // Redes sociales + selector rápido de idioma + versión ÚNICAMENTE en la pantalla principal
        if (currentState == MenuState.Main)
        {
            Rect safeGui = PlatformUI.GetSafeAreaGUI();
            float leftMargin   = safeGui.x / scale;
            float rightMargin  = (Screen.width - (safeGui.x + safeGui.width)) / scale;
            float topMargin    = safeGui.y / scale;
            float bottomMargin = (Screen.height - (safeGui.y + safeGui.height)) / scale;
            screenMain?.DrawSocialButtons(vW - rightMargin, vH);
            screenMain?.DrawQuickLanguageSelector(styles, vW - rightMargin, topMargin);
            screenMain?.DrawVersionLabel(styles, leftMargin, vH - bottomMargin);
        }

        GUI.matrix = svMat;
    }

    private void DrawViewfinderCorners(Texture2D whiteTex, float x, float y, float w, float h)
    {
        if (whiteTex == null) return;
        float pad = 20f;
        float len = 28f;
        float thick = 2f;

        Color prev = GUI.color;
        GUI.color = new Color(0.84f, 0.82f, 0.74f, 0.30f);

        // Top-Left
        GUI.DrawTexture(new Rect(x + pad, y + pad, len, thick), whiteTex);
        GUI.DrawTexture(new Rect(x + pad, y + pad, thick, len), whiteTex);
        // Top-Right
        GUI.DrawTexture(new Rect(x + w - pad - len, y + pad, len, thick), whiteTex);
        GUI.DrawTexture(new Rect(x + w - pad - thick, y + pad, thick, len), whiteTex);
        // Bottom-Left
        GUI.DrawTexture(new Rect(x + pad, y + h - pad - thick, len, thick), whiteTex);
        GUI.DrawTexture(new Rect(x + pad, y + h - pad - len, thick, len), whiteTex);
        // Bottom-Right
        GUI.DrawTexture(new Rect(x + w - pad - len, y + h - pad - thick, len, thick), whiteTex);
        GUI.DrawTexture(new Rect(x + w - pad - thick, y + h - pad - len, thick, len), whiteTex);

        GUI.color = prev;
    }

    private void CheckSaveDataVersion()
    {
        SaveManager.EnsureSaveVersion();
    }

    [ContextMenu("Resetear Progreso de Campaña")]
    public void ResetCampaignProgress()
    {
        SaveManager.ResetCampaignProgress();
        Debug.Log("[MainMenuManager] 🧹 Progreso guardado de campaña reseteado exitosamente.");
    }
}

/// <summary>
/// Configuración de pruebas persistente entre escenas durante la sesión de juego.
/// </summary>
public static class DevTestSettings
{
    public static bool isDemoBuild = false;
    public static string storeURL = "https://xevorastudio.itch.io/silent-decay";

    public static bool testModeEnableAll = false;
    public static bool startWithKeycard = false;
    public static bool bypassKeycard = false;
    public static bool bypassPower = false;
    public static bool autoActivateGenerators = false;
    public static bool testDepotGiveAllKeys = false;
    public static bool testDepotLadderRepaired = false;
    public static bool testDepotGiveGuideMap = false;

    public static void SyncFromMainMenu(MainMenuManager m)
    {
        if (m == null) return;
        isDemoBuild = m.isDemoBuild;
        storeURL = m.fullGameStoreURL;

        testModeEnableAll = m.testModeEnableAll;
        startWithKeycard = m.testModeEnableAll || m.testStartWithKeycard;
        bypassKeycard = m.testModeEnableAll || m.testBypassKeycard;
        bypassPower = m.testModeEnableAll || m.testBypassPower;
        autoActivateGenerators = m.testModeEnableAll || m.testAutoActivateGenerators;
        testDepotGiveAllKeys = m.testModeEnableAll || m.testDepotGiveAllKeys;
        testDepotLadderRepaired = m.testModeEnableAll || m.testDepotLadderRepaired;
        testDepotGiveGuideMap = m.testModeEnableAll || m.testDepotGiveGuideMap;
    }
}
