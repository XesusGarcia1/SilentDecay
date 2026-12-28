using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Pantalla de configuración: pestañas Audio/Controles y Gráficos/Rendimiento.
/// </summary>
public class MenuScreenSettings : MonoBehaviour
{
    private MainMenuManager ctx;
    private int activeTab = 0; // 0 = Audio & Controles, 1 = Gráficos
    private int selectedQualityIndex = 2;

    // --- VARIABLES DE CALIBRACIÓN DE BRILLO ---
    private bool isCalibratingGamma = false;
    private float tempGamma = 1.0f;
    private float savedGammaBeforeCalib = 1.0f;

    public bool IsCalibrating => isCalibratingGamma;

#if !UNITY_ANDROID && !UNITY_IOS
    private List<Resolution> pcResolutions = new List<Resolution>();
    private int selectedResIndex = 0;
#endif

    public void Init(MainMenuManager manager)
    {
        ctx = manager;
        selectedQualityIndex = PlayerPrefs.GetInt("QualityLevel", 2);

#if !UNITY_ANDROID && !UNITY_IOS
        pcResolutions.Clear();
        foreach (var r in Screen.resolutions)
            if (!pcResolutions.Exists(x => x.width == r.width && x.height == r.height))
                pcResolutions.Add(r);

        selectedResIndex = pcResolutions.Count - 1;
        for (int i = 0; i < pcResolutions.Count; i++)
            if (pcResolutions[i].width == Screen.width && pcResolutions[i].height == Screen.height)
            { selectedResIndex = i; break; }
#endif
    }

    public void HandleBackPressed()
    {
        ctx.PlayClickSound();
        if (isCalibratingGamma)
        {
            GammaManager.AplicarGamma(savedGammaBeforeCalib, saveToPrefs: false);
            isCalibratingGamma = false;
            return;
        }

        SaveAndReturnToMain();
    }

    private void SaveAndReturnToMain()
    {
        PlayerPrefs.SetFloat("MouseSensitivity", ctx.mouseSensitivity);
        PlayerPrefs.SetFloat("MasterVolume",     ctx.masterVolume);
        PlayerPrefs.SetInt("QualityLevel",       selectedQualityIndex);
        PlayerPrefs.Save();
        ctx.GoTo(MainMenuManager.MenuState.Main);
    }

    public void Draw(MenuStyles s)
    {
        if (isCalibratingGamma)
        {
            DrawGammaCalibrationScreen(s);
            return;
        }

        // ─── Título ─────────────────────────────────────────────────────────────
        string title = GetLocalized("CONFIGURACIÓN DE HARDWARE", "HARDWARE SETTINGS", "CONFIGURAÇÃO DE HARDWARE", "НАСТРОЙКИ ОБОРУДОВАНИЯ");
        GUILayout.Label(title, s.SectionHeader, GUILayout.Height(50));
        GUILayout.Space(10);

        // ─── Pestañas ─────────────────────────────────────────────────────────
        GUILayout.BeginHorizontal();

        string tab0 = GetLocalized("AUDIO / GENERAL", "AUDIO / GENERAL", "ÁUDIO / GERAL", "АУДИО / ОБЩИЕ");
        if (MenuStyles.DrawButton(tab0, activeTab == 0 ? s.TabButtonActive : s.TabButton, ctx.CanAcceptInput, GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            activeTab = 0;
        }

        string tab1 = GetLocalized("GRÁFICOS", "GRAPHICS", "GRÁFICOS", "ГРАФИКА");
        if (MenuStyles.DrawButton(tab1, activeTab == 1 ? s.TabButtonActive : s.TabButton, ctx.CanAcceptInput, GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            activeTab = 1;
        }

        string tab2 = GetLocalized("CONTROLES", "CONTROLS", "CONTROLES", "УПРАВЛЕНИЕ");
        if (MenuStyles.DrawButton(tab2, activeTab == 2 ? s.TabButtonActive : s.TabButton, ctx.CanAcceptInput, GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            activeTab = 2;
        }

        GUILayout.EndHorizontal();
        GUILayout.Space(14);

        if (activeTab == 0)      DrawAudioTab(s);
        else if (activeTab == 1) DrawGraphicsTab(s);
        else                     DrawControlsTab(s);

        GUILayout.FlexibleSpace();
        GUILayout.Space(10);

        // ─── Guardar y Volver ─────────────────────────────────────────────────
        string saveBtn = GetLocalized("  GUARDAR Y VOLVER", "  SAVE & BACK", "  SALVAR E VOLTAR", "  СОХРАНИТЬ И НАЗАД");
        if (MenuStyles.DrawButton(saveBtn, s.PrimaryButton, ctx.CanAcceptInput, GUILayout.Height(60)))
        {
            ctx.PlayClickSound();
            SaveAndReturnToMain();
        }
    }

    // ─── Tab 0: Audio & Controles ─────────────────────────────────────────────

    void DrawAudioTab(MenuStyles s)
    {
        bool isMobile = PlatformUI.IsMobile;

        // Volumen
        string volLabel = Loc("menu_volumen", "Volumen General");
        GUILayout.Label($"{volLabel}: {Mathf.RoundToInt(ctx.masterVolume * 100)}%", s.Label);
        ctx.masterVolume     = GUILayout.HorizontalSlider(ctx.masterVolume, 0f, 1f, s.SliderTrack, s.SliderThumb, GUILayout.Height(36f));
        AudioListener.volume = ctx.masterVolume;
        if (ctx.menuAudioSource != null) ctx.menuAudioSource.volume = ctx.masterVolume * 0.6f;
        if (ctx.sfxAudioSource  != null) ctx.sfxAudioSource.volume  = ctx.masterVolume * 0.85f;
        GUILayout.Space(6);

        // Sensibilidad (adaptada a Móvil vs PC)
        string sensLabel = isMobile
            ? GetLocalized("Sensibilidad Táctil", "Touch Sensitivity", "Sensibilidade Tátil", "Чувствительность касания")
            : GetLocalized("Sensibilidad del Mouse", "Mouse Sensitivity", "Sensibilidade do Mouse", "Чувствительность мыши");
        GUILayout.Label($"{sensLabel}: {ctx.mouseSensitivity:F1}", s.Label);
        ctx.mouseSensitivity = GUILayout.HorizontalSlider(ctx.mouseSensitivity, 0.5f, 6.0f, s.SliderTrack, s.SliderThumb, GUILayout.Height(36f));
        GUILayout.Space(6);

        // Tamaño de Interfaz / HUD
        float currentHudScale = PlayerPrefs.GetFloat("HUDScale", 1.25f);
        string hudLabel = GetLocalized("Tamaño de Interfaz / HUD", "UI / HUD Scale", "Tamanho de HUD / UI", "Размер интерфейса / HUD");
        GUILayout.Label($"{hudLabel}: {currentHudScale:F2}x", s.Label);
        float newHudScale = GUILayout.HorizontalSlider(currentHudScale, 0.85f, 1.75f, s.SliderTrack, s.SliderThumb, GUILayout.Height(36f));
        if (Mathf.Abs(newHudScale - currentHudScale) > 0.01f)
        {
            PlayerPrefs.SetFloat("HUDScale", newHudScale);
            PlayerPrefs.Save();
        }
        GUILayout.Space(8);

        // Idioma
        string langLabel = Loc("menu_idioma", "Idioma");
        GUILayout.Label($"{langLabel}:", s.Label);
        GUILayout.Space(4);
        DrawLanguageSelector(s);
        GUILayout.Space(8);

        // Estilo de Menú (Moderno vs Clásico)
        string styleLabel   = GetLocalized("Estilo de Menú:", "Menu Style:", "Estilo de Menu:", "Стиль меню:");
        string modernLabel  = GetLocalized("MODERNO", "MODERN", "MODERNO", "СОВРЕМЕННЫЙ");
        string classicLabel = GetLocalized("CLÁSICO", "CLASSIC", "CLÁSSICO", "КЛАССИЧЕСКИЙ");
        GUILayout.Label(styleLabel, s.Label);
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        if (MenuStyles.DrawButton(modernLabel, !ctx.useClassicMenu ? s.OptionSelected : s.OptionSelect, ctx.CanAcceptInput, GUILayout.Width(190), GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            ctx.useClassicMenu = false;
            PlayerPrefs.SetInt("MenuStyle", 0);
            PlayerPrefs.Save();
        }
        GUILayout.Space(10);
        if (MenuStyles.DrawButton(classicLabel, ctx.useClassicMenu ? s.OptionSelected : s.OptionSelect, ctx.CanAcceptInput, GUILayout.Width(190), GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            ctx.useClassicMenu = true;
            PlayerPrefs.SetInt("MenuStyle", 1);
            PlayerPrefs.Save();
        }
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        // Pantalla completa: solo en PC (oculto en Android / iOS)
        if (!isMobile)
        {
            GUILayout.Space(8);
            string fsLabel = GetLocalized("Pantalla Completa", "Full Screen", "Tela Cheia", "Полноэкранный режим");
            GUILayout.BeginHorizontal();
            GUILayout.Label(fsLabel, s.Label, GUILayout.Width(240));
            ctx.isFullscreen = GUILayout.Toggle(ctx.isFullscreen, "", s.Toggle);
            if (Screen.fullScreen != ctx.isFullscreen) Screen.fullScreen = ctx.isFullscreen;
            GUILayout.EndHorizontal();
        }
    }

    void DrawLanguageSelector(MenuStyles s)
    {
        if (LocalizationManager.Instance == null) return;
        var cur = LocalizationManager.Instance.GetIdiomaActual();
        int curIndex = (int)cur;

        string langName = cur switch
        {
            LocalizationManager.Idioma.ESPAÑOL => "ESPAÑOL",
            LocalizationManager.Idioma.ENGLISH => "ENGLISH",
            LocalizationManager.Idioma.PORTUGUES => "PORTUGUÊS",
            LocalizationManager.Idioma.РУССКИЙ => "РУССКИЙ",
            _ => "ESPAÑOL"
        };

        GUILayout.BeginHorizontal();

        GUIStyle cycleBtn = new GUIStyle(s.SmallButton);
        cycleBtn.fixedHeight = 0;
        cycleBtn.fixedWidth = 0;
        
        if (MenuStyles.DrawButton("<", cycleBtn, ctx.CanAcceptInput, GUILayout.Width(56), GUILayout.Height(42)))
        {
            ctx.PlayClickSound();
            curIndex--;
            if (curIndex < 0) curIndex = 3;
            LocalizationManager.Instance.CambiarIdioma((LocalizationManager.Idioma)curIndex);
        }

        GUIStyle labelStyle = new GUIStyle(s.OptionSelected);
        labelStyle.alignment = TextAnchor.MiddleCenter;
        GUILayout.Label(langName, labelStyle, GUILayout.Width(220), GUILayout.Height(42));

        if (MenuStyles.DrawButton(">", cycleBtn, ctx.CanAcceptInput, GUILayout.Width(56), GUILayout.Height(42)))
        {
            ctx.PlayClickSound();
            curIndex++;
            if (curIndex > 3) curIndex = 0;
            LocalizationManager.Instance.CambiarIdioma((LocalizationManager.Idioma)curIndex);
        }

        GUILayout.EndHorizontal();
    }
    // ─── Tab 1: Gráficos ──────────────────────────────────────────────────────

    void DrawGraphicsTab(MenuStyles s)
    {
        // Calidad
        string qualLabel = Loc("menu_graficos", "Calidad de Gráficos:");
        GUILayout.Label(qualLabel, s.Label);
        GUILayout.Space(5);
        string[] qualNames = GetLocalizedQuality();
        GUILayout.BeginHorizontal();
        for (int i = 0; i < qualNames.Length; i++)
        {
            GUIStyle st = (selectedQualityIndex == i) ? s.OptionSelected : s.OptionSelect;
            if (MenuStyles.DrawButton(qualNames[i], st, ctx.CanAcceptInput, GUILayout.Height(42)))
            {
                ctx.PlayClickSound();
                selectedQualityIndex = i;
                QualitySettings.SetQualityLevel(i, true);
            }
        }
        GUILayout.EndHorizontal();
        GUILayout.Space(35);

        // Resolución
        string resLabel = GetLocalized("Resolución de Pantalla:", "Screen Resolution:", "Resolução de Tela:", "Разрешение экрана:");
        GUILayout.Label(resLabel, s.Label);
        GUILayout.Space(5);

        if (PlatformUI.IsMobile)
        {
            var grayed = new GUIStyle(s.Label);
            grayed.normal.textColor = new Color(0.62f, 0.62f, 0.65f);
            string nativeLabel = global::Loc.Format("pause_native_res", Screen.currentResolution.width, Screen.currentResolution.height);
            GUILayout.Label(nativeLabel, grayed, GUILayout.Height(40));
        }
        else
        {
#if !UNITY_ANDROID && !UNITY_IOS
            DrawResolutionSelector(s);
#else
            var grayed = new GUIStyle(s.Label);
            grayed.normal.textColor = new Color(0.62f, 0.62f, 0.65f);
            string nativeLabel = global::Loc.Format("pause_native_res", Screen.currentResolution.width, Screen.currentResolution.height);
            GUILayout.Label(nativeLabel, grayed, GUILayout.Height(40));
#endif
        }

        GUILayout.Space(25);

        // ─── Brillo / Gamma (Calibración dedicada) ───────────────────────────
        float curGamma = PlayerPrefs.GetFloat("GammaLevel", 1.0f);
        string calibTitle = GetLocalized("CALIBRAR GAMMA", "CALIBRATE GAMMA", "CALIBRAR GAMMA", "КАЛИБРОВКА ГАММЫ");
        
        GUIStyle calibBtnStyle = new GUIStyle(s.Button);
        calibBtnStyle.normal.textColor = Color.white;
        calibBtnStyle.hover.textColor = s.BrandRed;

        if (MenuStyles.DrawButton($"{calibTitle} ({curGamma:F1}x)", calibBtnStyle, ctx.CanAcceptInput, GUILayout.Height(48)))
        {
            ctx.PlayClickSound();
            savedGammaBeforeCalib = curGamma;
            tempGamma = curGamma; // Guardar valor inicial por si cancela
            isCalibratingGamma = true;
        }
    }

#if !UNITY_ANDROID && !UNITY_IOS
    void DrawResolutionSelector(MenuStyles s)
    {
        if (pcResolutions == null || pcResolutions.Count == 0)
        {
            GUILayout.Label($"{Screen.width}x{Screen.height}", s.Label);
            return;
        }
        GUIStyle cycleBtn = new GUIStyle(s.SmallButton);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("<", cycleBtn, GUILayout.Width(50), GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            selectedResIndex = (selectedResIndex - 1 + pcResolutions.Count) % pcResolutions.Count;
            var r = pcResolutions[selectedResIndex];
            Screen.SetResolution(r.width, r.height, ctx.isFullscreen);
        }

        var resLabelStyle = new GUIStyle(s.Label);
        resLabelStyle.alignment = TextAnchor.MiddleCenter;
        GUILayout.Label($"{pcResolutions[selectedResIndex].width} x {pcResolutions[selectedResIndex].height}", resLabelStyle, GUILayout.Height(40));

        if (GUILayout.Button(">", cycleBtn, GUILayout.Width(50), GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            selectedResIndex = (selectedResIndex + 1) % pcResolutions.Count;
            var r = pcResolutions[selectedResIndex];
            Screen.SetResolution(r.width, r.height, ctx.isFullscreen);
        }
        GUILayout.EndHorizontal();
    }
#endif

    // ─── Helpers ──────────────────────────────────────────────────────────────

    string[] GetLocalizedQuality()
    {
        if (LocalizationManager.Instance == null) return new[] { "BAJO", "MEDIO", "ALTO" };
        return LocalizationManager.Instance.GetIdiomaActual() switch
        {
            LocalizationManager.Idioma.ENGLISH   => new[] { "LOW",   "MEDIUM", "HIGH" },
            LocalizationManager.Idioma.PORTUGUES => new[] { "BAIXO", "MÉDIO",  "ALTO" },
            LocalizationManager.Idioma.РУССКИЙ   => new[] { "НИЗКОЕ", "СРЕДНЕЕ", "ВЫСОКОЕ" },
            _                                    => new[] { "BAJO",  "MEDIO",  "ALTO" }
        };
    }

    string GetLocalized(string es, string en, string pt, string ru)
    {
        if (LocalizationManager.Instance == null) return es;
        return LocalizationManager.Instance.GetIdiomaActual() switch
        {
            LocalizationManager.Idioma.ENGLISH   => en,
            LocalizationManager.Idioma.PORTUGUES => pt,
            LocalizationManager.Idioma.РУССКИЙ   => ru,
            _                                    => es
        };
    }

    static string Loc(string key, string fallback)
        => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : fallback;

    // ─── PANTALLA GIGANTE DE CALIBRACIÓN DE BRILLO / GAMMA ────────────────────
    private void DrawGammaCalibrationScreen(MenuStyles s)
    {
        // 1. Título e Instrucciones
        string title = GetLocalized("CALIBRACIÓN DE BRILLO / GAMMA", "BRIGHTNESS / GAMMA CALIBRATION", "CALIBRAÇÃO DE BRILHO / GAMMA", "КАЛИБРОВКА ЯРКОСТИ / ГАММЫ");
        GUILayout.Label(title, s.SectionHeader, GUILayout.Height(30));
        GUILayout.Space(15);

        string instructions = GetLocalized(
            "Ajusta el brillo hasta que el icono del engranaje de la derecha sea apenas visible sobre el fondo oscuro.",
            "Adjust the slider until the gear icon on the right is barely visible against the dark background.",
            "Ajuste o controle até que o ícone da engrenagem à direita seja quase invisível sobre o fundo escuro.",
            "Настройте яркость, пока иконка шестеренки справа не станет едва заметна на темном фоне."
        );

        GUIStyle instStyle = new GUIStyle(s.Label);
        instStyle.fontSize = 15;
        instStyle.fontStyle = FontStyle.Normal;
        instStyle.wordWrap = true;
        instStyle.alignment = TextAnchor.MiddleCenter;
        instStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);

        GUILayout.Label(instructions, instStyle, GUILayout.Width(700));
        GUILayout.Space(20);

        // 2. Panel central: Controles del slider a la izquierda, y caja visual de calibración a la derecha
        GUILayout.BeginHorizontal(GUILayout.Width(700));

        // --- SUBPANEL IZQUIERDO: SLIDER GIGANTE Y BOTONES FINOS (Ancho Fijo 400) ---
        GUILayout.BeginVertical(GUILayout.Width(400));
        GUILayout.Space(25);

        GUILayout.Label(GetLocalized("Nivel Actual: ", "Current Level: ", "Nível Atual: ", "Текущий уровень: ") + tempGamma.ToString("F2"), s.Label);
        GUILayout.Space(10);

        // Slider Horizontal Principal (vista previa sin sobrescribir PlayerPrefs hasta confirmar)
        float newGamma = GUILayout.HorizontalSlider(tempGamma, 0.5f, 2.0f, s.SliderTrack, s.SliderThumb, GUILayout.Height(36f), GUILayout.Width(380));
        if (Mathf.Abs(newGamma - tempGamma) > 0.005f)
        {
            tempGamma = newGamma;
            GammaManager.AplicarGamma(tempGamma, saveToPrefs: false);
        }
        GUILayout.Space(10);

        // Botones de ajuste fino [-] y [+]
        GUILayout.BeginHorizontal(GUILayout.Width(380));
        if (MenuStyles.DrawButton(" - 0.1 ", s.SmallButton, ctx.CanAcceptInput, GUILayout.Width(100), GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            tempGamma = Mathf.Clamp(tempGamma - 0.1f, 0.5f, 2.0f);
            GammaManager.AplicarGamma(tempGamma, saveToPrefs: false);
        }
        GUILayout.FlexibleSpace();
        if (MenuStyles.DrawButton(" + 0.1 ", s.SmallButton, ctx.CanAcceptInput, GUILayout.Width(100), GUILayout.Height(40)))
        {
            ctx.PlayClickSound();
            tempGamma = Mathf.Clamp(tempGamma + 0.1f, 0.5f, 2.0f);
            GammaManager.AplicarGamma(tempGamma, saveToPrefs: false);
        }
        GUILayout.EndHorizontal();

        GUILayout.EndVertical();

        GUILayout.Space(25);

        // --- SUBPANEL DERECHO: CAJA DE PRUEBA DE CONTRASTE (Ancho Fijo 220) ---
        GUIStyle darkBoxStyle = new GUIStyle(GUI.skin.box);
        darkBoxStyle.normal.background = Texture2D.whiteTexture; // Textura plana
        
        // El color del engranaje cambiará drásticamente en contraste según tempGamma
        // Multiplicador agresivo para que el jugador note el contraste del icono de calibración de inmediato
        float colorFactor = Mathf.Clamp01((tempGamma - 0.5f) / 1.5f); // 0 a 1
        float iconColorValue = Mathf.Lerp(0.02f, 0.40f, colorFactor); // De casi negro a gris medio visible
        Color dynamicGearColor = new Color(iconColorValue, iconColorValue, iconColorValue, 1f);

        GUIStyle gearIconStyle = new GUIStyle(s.Label);
        gearIconStyle.fontSize = 110; // Icono gigante
        gearIconStyle.alignment = TextAnchor.MiddleCenter;
        gearIconStyle.normal.textColor = dynamicGearColor;

        // Dibujar el recuadro negro-gris de calibración
        Color prevColor = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.015f, 0.015f, 0.015f, 1f); // Fondo extremadamente oscuro
        GUILayout.BeginVertical(darkBoxStyle, GUILayout.Width(220), GUILayout.Height(220));
        GUI.backgroundColor = prevColor;

        Texture2D gearTex = Resources.Load<Texture2D>("UI/HUD_Gear_Icon");
        if (gearTex != null)
        {
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUI.color = dynamicGearColor;
            Rect gearRect = GUILayoutUtility.GetRect(130, 130, GUILayout.Width(130), GUILayout.Height(130));
            GUI.DrawTexture(gearRect, gearTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
        }
        else
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label("⚙", gearIconStyle);
            GUILayout.FlexibleSpace();
        }

        GUILayout.EndVertical();

        GUILayout.EndHorizontal();

        GUILayout.Space(35);

        // 3. Botones inferiores de Guardar y Cancelar (Ancho total 800)
        GUILayout.BeginHorizontal(GUILayout.Width(800));

        string btnConfirm = GetLocalized("CONFIRMAR Y GUARDAR", "CONFIRM & SAVE", "CONFIRMAR E SALVAR", "ПОДТВЕРДИТЬ И СОХРАНИТЬ");
        if (MenuStyles.DrawButton(btnConfirm, s.PrimaryButton, ctx.CanAcceptInput, GUILayout.Width(380), GUILayout.Height(65)))
        {
            ctx.PlayClickSound();
            PlayerPrefs.SetFloat("GammaLevel", tempGamma);
            PlayerPrefs.Save();
            GammaManager.AplicarGamma(tempGamma);
            isCalibratingGamma = false;
        }

        GUILayout.Space(20);

        string btnCancel = GetLocalized("  CANCELAR", "  CANCEL", "  CANCELAR", "  ОТМЕНА");
        if (MenuStyles.DrawButton(btnCancel, s.Button, ctx.CanAcceptInput, GUILayout.Width(340), GUILayout.Height(65)))
        {
            ctx.PlayClickSound();
            GammaManager.AplicarGamma(savedGammaBeforeCalib, saveToPrefs: false);
            isCalibratingGamma = false;
        }

        GUILayout.EndHorizontal();
    }

    // ─── Tab 2: Controles ─────────────────────────────────────────────────────
    private Vector2 controlsScroll = Vector2.zero;
    private Vector2 lastTouchPos = Vector2.zero;
    private bool isDraggingTouch = false;

    void DrawControlsTab(MenuStyles s)
    {
        // ─── SOPORTE TÁCTIL MÓVIL Y ARRASTRE DE MOUSE PARA SCROLLVIEW ───
        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began)
            {
                lastTouchPos = t.position;
                isDraggingTouch = true;
            }
            else if (t.phase == TouchPhase.Moved && isDraggingTouch)
            {
                float deltaY = t.position.y - lastTouchPos.y;
                controlsScroll.y += deltaY * 1.5f; // Desplazar en la dirección del arrastre táctil
                lastTouchPos = t.position;
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                isDraggingTouch = false;
            }
        }
        else if (Event.current != null && Event.current.type == EventType.MouseDrag)
        {
            controlsScroll.y -= Event.current.delta.y * 1.2f;
        }

        // Estilo de barra de scroll más ancha y fácil de tocar con el dedo
        GUIStyle vScroll = new GUIStyle(GUI.skin.verticalScrollbar);
        vScroll.fixedWidth = 32;

        GUIStyle vThumb = new GUIStyle(GUI.skin.verticalScrollbarThumb);
        vThumb.fixedWidth = 32;

        controlsScroll = GUILayout.BeginScrollView(controlsScroll, false, true, GUI.skin.horizontalScrollbar, vScroll, GUILayout.Height(330));

        GUIStyle headerStyle = new GUIStyle(s.SectionHeader);
        headerStyle.fontSize = 20;
        headerStyle.alignment = TextAnchor.MiddleLeft;
        headerStyle.normal.textColor = new Color(0.95f, 0.85f, 0.70f);

        // Mostrar únicamente los controles de la plataforma activa (Móvil vs PC)
        if (!PlatformUI.IsMobile)
        {
            string pcHeader = GetLocalized("TECLADO Y RATÓN (PC)", "KEYBOARD & MOUSE (PC)", "TECLADO E MOUSE (PC)", "КЛАВИАТУРА И МЫШЬ (ПК)");
            GUILayout.Label(pcHeader, headerStyle);
            GUILayout.Space(6);

            DrawControlRow(s, "W / A / S / D", GetLocalized("Moverse / Caminar", "Move / Walk", "Mover-se / Andar", "Движение / Ходьба"));
            DrawControlRow(s, GetLocalized("Shift (Mantener)", "Shift (Hold)", "Shift (Segurar)", "Shift (Удерживать)"), GetLocalized("Correr / Sprint", "Sprint / Run", "Correr / Sprint", "Бег / Спринт"));
            DrawControlRow(s, GetLocalized("E / Clic Izq.", "E / Left Click", "E / Clique Esq.", "E / ЛКМ"), GetLocalized("Interactuar / Recoger notas / Usar máquinas", "Interact / Pick Up / Use machines", "Interagir / Pegar notas / Usar máquinas", "Взаимодействие / Взять / Использовать"));
            DrawControlRow(s, "F", GetLocalized("Encender / Apagar Linterna", "Flashlight (Toggle)", "Ligar / Desligar Lanterna", "Фонарик (Вкл/Выкл)"));
            DrawControlRow(s, "M", GetLocalized("Abrir Mapa directamente", "Open Map directly", "Abrir Mapa diretamente", "Открыть карту"));
            DrawControlRow(s, "Tab / N", GetLocalized("Abrir Libreta (Claves, Mapa, Registros)", "Open Notepad (Notes, Map, Lore)", "Abrir Caderno (Notas, Mapa, Lore)", "Блокнот (Коды, Карта, Заметки)"));
            DrawControlRow(s, "ESC", GetLocalized("Pausar / Cerrar menús", "Pause Menu / Close UI", "Pausa / Fechar UI", "Меню паузы / Закрыть меню"));
        }
        else
        {
            string touchHeader = GetLocalized("CONTROLES TÁCTILES", "TOUCH CONTROLS", "CONTROLES DE TOQUE", "СЕНСОРНОЕ УПРАВЛЕНИЕ");
            GUILayout.Label(touchHeader, headerStyle);
            GUILayout.Space(6);

            DrawControlRow(s, GetLocalized("Joystick Izquierdo", "Left Joystick", "Joystick Esquerdo", "Левый джойстик"), GetLocalized("Mover al personaje", "Move character", "Mover o personagem", "Передвижение персонажа"));
            DrawControlRow(s, GetLocalized("Deslizar Pantalla", "Touch & Drag", "Arrastar na Tela", "Проведение по экрану"), GetLocalized("Rotar cámara / Mirar", "Look around / Aim", "Olhar ao redor / Mirar", "Обзор камеры / Прицел"));
            DrawControlRow(s, GetLocalized("Botón Mano / Uso", "Hand / Use Button", "Botão Mão / Uso", "Кнопка 'Использование'"), GetLocalized("Interactuar con puertas, objetos y generadores", "Interact with doors, items & generators", "Interagir com portas, itens e geradores", "Взаимодействие с дверьми и предметами"));
            DrawControlRow(s, GetLocalized("Botón Linterna / Luz", "Flashlight Button", "Botão Lanterna", "Кнопка 'Фонарик'"), GetLocalized("Alternar Linterna", "Toggle Flashlight", "Alternar Lanterna", "Включить / Выключить фонарик"));
            DrawControlRow(s, GetLocalized("Botón Correr", "Sprint Button", "Botão Correr", "Кнопка 'Бег'"), GetLocalized("Activar sprint / Correr", "Toggle Sprint / Run", "Ativar sprint / Correr", "Бег / Ускорение"));
        }

        GUILayout.EndScrollView();
    }

    void DrawControlRow(MenuStyles s, string key, string desc)
    {
        GUILayout.BeginHorizontal(GUI.skin.box);

        GUIStyle keyStyle = new GUIStyle(s.Label);
        keyStyle.fontSize = 18;
        keyStyle.fontStyle = FontStyle.Bold;
        keyStyle.normal.textColor = new Color(0.95f, 0.45f, 0.45f);
        keyStyle.alignment = TextAnchor.MiddleLeft;
        GUILayout.Label(key, keyStyle, GUILayout.Width(220));

        GUIStyle descStyle = new GUIStyle(s.Label);
        descStyle.fontSize = 17;
        descStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
        descStyle.alignment = TextAnchor.MiddleLeft;
        GUILayout.Label(desc, descStyle);

        GUILayout.EndHorizontal();
        GUILayout.Space(2);
    }
}
