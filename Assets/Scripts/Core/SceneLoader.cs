using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneLoader : MonoBehaviour
{
    public static string SceneToLoad = "Test_ModularHospital"; // Escena de destino por defecto
    public static bool IsLoadingTransition = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsLoadingTransition = false;
    }

    private void Awake()
    {
        IsLoadingTransition = true;
    }
    private string currentTip = "";
    private float loadProgress = 0f;
    private bool canStartTransition = false;
    private float minLoadDuration = 1.5f;

    // === CONTROL DE CICLO DE VIDA (ANDROID APP SWITCH FIX) ===
    private AsyncOperation currentLoadOp;
    private bool isAppPaused = false;
    private bool activationRequested = false;
    private float activationWatchdogTimer = 0f;
    private bool fallbackLoadTriggered = false;

    // === INTRO VHS ===
    private enum LoaderPhase { Intro, Loading }
    private LoaderPhase currentPhase = LoaderPhase.Intro;
    private string introText = "";
    private string currentDisplayedText = "";
    private bool introTextComplete = false;
    private bool hasIntro = false;
    private float vhsNoiseTimer = 0f;
    private GUIStyle terminalStyle;
    private GUIStyle promptStyle;
    private Texture2D blackTex;

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        EnsureBlackTexture();

        // Intentar obtener texto de intro para la escena destino
        introText = LevelIntroData.GetIntroText(SceneToLoad);
        hasIntro = !string.IsNullOrEmpty(introText);

        if (hasIntro)
        {
            // Mostrar la intro VHS primero — NO cargar el mapa todavía
            currentPhase = LoaderPhase.Intro;
            currentDisplayedText = "";
            introTextComplete = false;
            StartCoroutine(TypewriterRoutine());
        }
        else
        {
            // Sin intro, ir directo a la carga normal
            StartLoadingPhase();
        }
    }

    private void EnsureBlackTexture()
    {
        if (blackTex != null) return;
        blackTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                blackTex.SetPixel(x, y, Color.black);
        blackTex.Apply();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        isAppPaused = pauseStatus;
        if (!pauseStatus)
        {
            RecoverAfterResume();
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        isAppPaused = !hasFocus;
        if (hasFocus)
        {
            RecoverAfterResume();
        }
    }

    private void RecoverAfterResume()
    {
        Time.timeScale = 1f;
        EnsureBlackTexture();

        // Si ya estábamos cargando o listos para activar la escena al volver del segundo plano, asegurar activación
        if (currentPhase == LoaderPhase.Loading && currentLoadOp != null && !currentLoadOp.isDone)
        {
            if (canStartTransition || currentLoadOp.progress >= 0.9f)
            {
                currentLoadOp.allowSceneActivation = true;
                activationRequested = true;
            }
        }
    }

    private void StartLoadingPhase()
    {
        currentPhase = LoaderPhase.Loading;
        activationRequested = false;
        activationWatchdogTimer = 0f;
        fallbackLoadTriggered = false;

        // Seleccionar tip aleatorio localizado
        if (LocalizationManager.Instance != null)
        {
            string tipKey = "tip_" + Random.Range(1, 11);
            currentTip = LocalizationManager.Instance.Get(tipKey);
        }
        else
        {
            currentTip = "Cargando...";
        }

        // Iniciar la carga asíncrona del mapa real
        StartCoroutine(LoadSceneAsyncCoroutine());
    }

    // === TYPEWRITER DE LA INTRO VHS ===
    private IEnumerator TypewriterRoutine()
    {
        AudioClip typeClip = Resources.Load<AudioClip>("Audio/Compartido/Interruptor");

        float speed = 0.035f;
        for (int i = 0; i < introText.Length; i++)
        {
            // Pausar escritura mientras la app está en segundo plano
            while (isAppPaused)
            {
                yield return null;
            }

            currentDisplayedText += introText[i];

            if (i % 3 == 0 && typeClip != null)
            {
                AudioSource.PlayClipAtPoint(typeClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 0.08f);
            }

            yield return new WaitForSecondsRealtime(speed);
        }
        introTextComplete = true;
    }

    // === CARGA ASÍNCRONA DEL MAPA (FASE 2) ===
    private IEnumerator LoadSceneAsyncCoroutine()
    {
        yield return null;

        // Esperar si la app acaba de minimizarse antes de lanzar la operación asíncrona
        while (isAppPaused)
        {
            yield return null;
        }

        Time.timeScale = 1f;
        currentLoadOp = SceneManager.LoadSceneAsync(SceneToLoad);

        if (currentLoadOp == null)
        {
            Debug.LogError($"SceneLoader: No se pudo cargar '{SceneToLoad}'. Verifica que esté añadida en File > Build Profiles.");
            yield break;
        }

        currentLoadOp.allowSceneActivation = false;

        float timer = 0f;

        while (timer < minLoadDuration || currentLoadOp.progress < 0.9f)
        {
            if (!isAppPaused)
            {
                // Acotar el delta por frame para evitar saltos bruscos tras pausar la app
                timer += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            }

            float realProgress = Mathf.Clamp01(currentLoadOp.progress / 0.9f);
            float timeProgress = Mathf.Clamp01(timer / minLoadDuration);
            loadProgress = Mathf.Min(realProgress, timeProgress);

            yield return null;
        }

        loadProgress = 1.0f;
        canStartTransition = true;

        // Nunca activar la escena mientras Android tiene la app en segundo plano (previene pantalla negra infinita)
        while (isAppPaused)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.15f);

        while (isAppPaused)
        {
            yield return null;
        }

        Time.timeScale = 1f;
        activationRequested = true;
        activationWatchdogTimer = 0f;
        currentLoadOp.allowSceneActivation = true;

        // Esperar confirmación real de que la escena terminó de activarse
        while (!currentLoadOp.isDone)
        {
            yield return null;
        }
    }

    /// <summary>
    /// Método de utilidad global para llamar la carga de escenas desde cualquier script
    /// </summary>
    public static void LoadScene(string sceneName)
    {
        IsLoadingTransition = true;
        Time.timeScale = 1f;
        SceneToLoad = sceneName;
        SceneManager.LoadScene("LoadingScene");
    }

    private void Update()
    {
        if (currentPhase == LoaderPhase.Intro)
        {
            if (isAppPaused) return;

            vhsNoiseTimer += Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            // Detectar pulsación de tecla o toque táctil
            if (Input.anyKeyDown || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
            {
                if (introTextComplete)
                {
                    StopAllCoroutines();
                    StartLoadingPhase();
                }
                else
                {
                    StopAllCoroutines();
                    currentDisplayedText = introText;
                    introTextComplete = true;
                }
            }
        }
        else if (currentPhase == LoaderPhase.Loading && !isAppPaused)
        {
            // Watchdog de recuperación: si Android congeló el AsyncOperation tras cambiar de app, forzar carga directa
            if (activationRequested && currentLoadOp != null && !currentLoadOp.isDone && !fallbackLoadTriggered)
            {
                activationWatchdogTimer += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                if (activationWatchdogTimer >= 4.5f)
                {
                    fallbackLoadTriggered = true;
                    Debug.LogWarning($"[SceneLoader] AsyncOperation bloqueada tras cambio de app. Ejecutando carga directa de recuperación para '{SceneToLoad}'.");
                    Time.timeScale = 1f;
                    SceneManager.LoadScene(SceneToLoad);
                }
            }
        }
    }

    private void OnGUI()
    {
        GUI.depth = -500;
        EnsureBlackTexture();

        if (currentPhase == LoaderPhase.Intro)
        {
            DrawIntroScreen();
        }
        else
        {
            DrawLoadingScreen();
        }
    }

    // ==================== PANTALLA DE INTRO VHS ====================
    private void DrawIntroScreen()
    {
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), blackTex);

        float heightScale = Mathf.Clamp(Screen.height / 1080f, 0.65f, 1.25f);
        int mainFontSize = Mathf.Clamp(Mathf.RoundToInt(22f * heightScale), 15, 26);
        int promptFontSize = Mathf.Clamp(Mathf.RoundToInt(18f * heightScale), 13, 22);

        if (terminalStyle == null)
        {
            terminalStyle = new GUIStyle();
            terminalStyle.normal.textColor = new Color(0.1f, 0.85f, 0.15f, 0.95f);
            terminalStyle.wordWrap = true;
            terminalStyle.alignment = TextAnchor.UpperCenter;

            promptStyle = new GUIStyle(terminalStyle);
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);
        }

        terminalStyle.fontSize = mainFontSize;
        promptStyle.fontSize = promptFontSize;

        Rect safe = PlatformUI.GetSafeAreaGUI();
        float w = Mathf.Min(920f * heightScale, safe.width - 48f);
        float h = Mathf.Min(640f * heightScale, safe.height - 40f);
        Rect container = new Rect(safe.x + (safe.width - w) * 0.5f, safe.y + (safe.height - h) * 0.5f, w, h);

        GUILayout.BeginArea(container);
        GUILayout.FlexibleSpace();
        GUILayout.Label(currentDisplayedText, terminalStyle);
        GUILayout.Space(22f * heightScale);

        string continuePrompt = GetIntroPromptText(introTextComplete);
        if (introTextComplete)
        {
            float promptAlpha = Mathf.PingPong(Time.unscaledTime * 2.2f, 1.0f);
            promptStyle.normal.textColor = new Color(0.75f, 0.75f, 0.75f, promptAlpha);
        }
        else
        {
            promptStyle.normal.textColor = Color.gray;
        }
        GUILayout.Label(continuePrompt, promptStyle);
        GUILayout.FlexibleSpace();
        GUILayout.EndArea();

        // Efecto de Scanlines CRT suaves dibujados POR ENCIMA del texto
        GUI.color = new Color(0f, 0.05f, 0f, 0.45f);
        float offset = (Time.unscaledTime * 40f) % 6f;
        for (float y = offset; y < Screen.height; y += 6f)
        {
            GUI.DrawTexture(new Rect(0, y, Screen.width, 2f), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }

    private string GetIntroPromptText(bool completed)
    {
        bool isMobile = PlatformUI.IsMobile;
        LocalizationManager.Idioma lang = LocalizationManager.Instance != null
            ? LocalizationManager.Instance.GetIdiomaActual()
            : LocalizationManager.Idioma.ESPAÑOL;

        if (completed)
        {
            if (isMobile)
            {
                return lang switch
                {
                    LocalizationManager.Idioma.ENGLISH   => "[ TAP SCREEN TO PLAY TAPE ]",
                    LocalizationManager.Idioma.PORTUGUES => "[ TOQUE NA TELA PARA REPRODUZIR FITA ]",
                    LocalizationManager.Idioma.РУССКИЙ   => "[ КОСНИТЕСЬ ЭКРАНА, ЧТОБЫ ВОСПРОИЗВЕСТИ ПЛЕНКУ ]",
                    _                                    => "[ TOCA LA PANTALLA PARA REPRODUCIR CINTA ]"
                };
            }
            return lang switch
            {
                LocalizationManager.Idioma.ENGLISH   => "[ PRESS ANY KEY TO PLAY TAPE ]",
                LocalizationManager.Idioma.PORTUGUES => "[ PRESSIONE QUALQUER TECLA PARA REPRODUZIR FITA ]",
                LocalizationManager.Idioma.РУССКИЙ   => "[ НАЖМИТЕ ЛЮБУЮ КЛАВИШУ ДЛЯ ВОСПРОИЗВЕДЕНИЯ ]",
                _                                    => "[ PULSA CUALQUIER BOTÓN PARA REPRODUCIR CINTA ]"
            };
        }

        if (isMobile)
        {
            return lang switch
            {
                LocalizationManager.Idioma.ENGLISH   => "[ TAP SCREEN TO SKIP ]",
                LocalizationManager.Idioma.PORTUGUES => "[ TOQUE NA TELA PARA PULAR ]",
                LocalizationManager.Idioma.РУССКИЙ   => "[ КОСНИТЕСЬ ЭКРАНА, ЧТОБЫ ПРОПУСТИТЬ ]",
                _                                    => "[ TOCA LA PANTALLA PARA OMITIR ]"
            };
        }
        return lang switch
        {
            LocalizationManager.Idioma.ENGLISH   => "[ PRESS ANY KEY TO SKIP ]",
            LocalizationManager.Idioma.PORTUGUES => "[ PRESSIONE QUALQUER TECLA PARA PULAR ]",
            LocalizationManager.Idioma.РУССКИЙ   => "[ НАЖМИТЕ ЛЮБУЮ КЛАВИШУ, ЧТОБЫ ПРОПУСТИТЬ ]",
            _                                    => "[ OPRIMIR CUALQUIER BOTÓN PARA OMITIR ]"
        };
    }

    // ==================== PANTALLA DE CARGA NORMAL ====================
    private void DrawLoadingScreen()
    {
        // 1. Fondo negro sólido completo
        GUI.color = new Color(0.04f, 0.04f, 0.05f, 1f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 1.3f);

        // 2. Estilo de los consejos
        GUIStyle tipStyle = new GUIStyle();
        tipStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(22f * scale), 15, 28);
        tipStyle.alignment = TextAnchor.MiddleCenter;
        tipStyle.fontStyle = FontStyle.Italic;
        tipStyle.wordWrap = true;
        tipStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);

        float tipWidth = Mathf.Min(760f * scale, Screen.width - 80f);
        Rect tipRect = new Rect(Screen.width / 2f - tipWidth / 2f, Screen.height / 2f - 75f * scale, tipWidth, 120f * scale);

        tipStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(tipRect.x + 2, tipRect.y + 2, tipRect.width, tipRect.height), currentTip, tipStyle);
        tipStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
        GUI.Label(tipRect, currentTip, tipStyle);

        // 3. Título de consejos
        GUIStyle titleStyle = new GUIStyle();
        titleStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(16f * scale), 12, 22);
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.normal.textColor = new Color(0.75f, 0.08f, 0.08f);

        string titleText = LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("load_titulo") : "CONSEJO DE SUPERVIVENCIA";
        GUI.Label(new Rect(Screen.width / 2f - 200f, tipRect.y - 36f * scale, 400f, 28f), titleText, titleStyle);

        // 4. Barra de carga
        float barWidth = Mathf.Min(460f * scale, Screen.width - 100f);
        float barHeight = 7f * scale;
        Rect barBgRect = new Rect(Screen.width / 2f - barWidth / 2f, Screen.height - 110f * scale, barWidth, barHeight);

        GUI.color = new Color(0.15f, 0.02f, 0.02f, 1f);
        GUI.DrawTexture(barBgRect, Texture2D.whiteTexture);

        GUI.color = new Color(0.85f, 0.1f, 0.1f, 1f);
        Rect barFillRect = new Rect(barBgRect.x, barBgRect.y, barWidth * loadProgress, barHeight);
        GUI.DrawTexture(barFillRect, Texture2D.whiteTexture);
        GUI.color = Color.white;

        // 5. Estado de carga
        GUIStyle loadStyle = new GUIStyle();
        loadStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(15f * scale), 12, 20);
        loadStyle.alignment = TextAnchor.MiddleCenter;
        loadStyle.fontStyle = FontStyle.Bold;
        loadStyle.normal.textColor = new Color(0.55f, 0.55f, 0.55f);

        string statusText = "";
        if (LocalizationManager.Instance != null)
        {
            statusText = canStartTransition
                ? LocalizationManager.Instance.Get("load_status_iniciando")
                : $"{LocalizationManager.Instance.Get("load_status_cargando")} {Mathf.RoundToInt(loadProgress * 100)}%";
        }
        else
        {
            statusText = canStartTransition ? "INICIANDO ENCUENTRO..." : $"CARGANDO MAPA PROCEDURAL... {Mathf.RoundToInt(loadProgress * 100)}%";
        }
        GUI.Label(new Rect(Screen.width / 2f - 240f, barBgRect.y - 32f * scale, 480f, 24f), statusText.ToUpper(), loadStyle);
    }
}
