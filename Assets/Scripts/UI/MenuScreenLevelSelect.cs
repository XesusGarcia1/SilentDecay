using UnityEngine;

/// <summary>
/// Pantalla de selección de mapa estilo Carrusel:
/// - Nivel 1: Hospital Modular (Desbloqueado por defecto)
/// - Nivel 2: Túneles (Requiere pasar Hospital)
/// - Nivel 3: Depósito Industrial (Requiere pasar Túneles)
/// - Nivel 4: Bosque (Próximamente / Bloqueado)
/// </summary>
public class MenuScreenLevelSelect : MonoBehaviour
{
    private MainMenuManager ctx;
    private Texture2D texHospitalThumb;
    private Texture2D texTunnelsThumb;
    private Texture2D texDepotThumb;
    private Texture2D texForestThumb;
    private Texture2D texArrowLeft;
    private Texture2D texArrowRight;
    private Texture2D texLockIcon;

    private int currentLevelIndex = 0;
    private const int TOTAL_LEVELS = 4;

    // Deslizamiento táctil horizontal (swipe) en móviles para cambiar de capítulo
    private bool isSwiping = false;
    private Vector2 swipeStartPos;
    private bool swipeConsumed = false;

    // Estilos cacheados (evita recrearlos cada frame y mejora la estabilidad táctil en Android)
    private GUIStyle arrowBtnStyle;
    private GUIStyle cardTitleStyle;
    private GUIStyle cardTitleLockedStyle;
    private GUIStyle cardDescStyle;
    private GUIStyle cardDescLockedStyle;
    private GUIStyle badgeStyle;
    private GUIStyle playBtnStyle;
    private GUIStyle buyBtnStyle;
    private GUIStyle lockBannerStyle;
    private GUIStyle lockTextStyle;
    private GUIStyle bigLockStyle;
    private GUIStyle dotStyle;
    private GUIStyle counterStyle;
    private GUIStyle tapeTagStyle;

    public void Init(MainMenuManager manager)
    {
        ctx = manager;
        texHospitalThumb = Resources.Load<Texture2D>("Texturas/UI/HospitalMap");
        if (texHospitalThumb == null) texHospitalThumb = Resources.Load<Texture2D>("Texturas/UI/game1");

        texTunnelsThumb  = Resources.Load<Texture2D>("Texturas/UI/TunnelsMap");
        if (texTunnelsThumb == null) texTunnelsThumb = Resources.Load<Texture2D>("Texturas/UI/game01");

        texDepotThumb    = Resources.Load<Texture2D>("Texturas/UI/DepositoMap");
        if (texDepotThumb == null) texDepotThumb = Resources.Load<Texture2D>("Texturas/UI/game2");

        texForestThumb   = Resources.Load<Texture2D>("Texturas/UI/ForestMap");

        texArrowLeft  = Resources.Load<Texture2D>("Texturas/UI/icon_arrow_left");
        texArrowRight = Resources.Load<Texture2D>("Texturas/UI/icon_arrow_right");
        texLockIcon   = Resources.Load<Texture2D>("Texturas/UI/icon_lock");
    }

    private void EnsureStyles(MenuStyles s)
    {
        if (arrowBtnStyle != null) return;

        arrowBtnStyle = new GUIStyle(s.Button)
        {
            fontSize  = 34,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        cardTitleStyle = new GUIStyle(s.Label)
        {
            fontSize  = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        cardTitleStyle.normal.textColor = Color.white;

        cardTitleLockedStyle = new GUIStyle(cardTitleStyle);
        cardTitleLockedStyle.normal.textColor = new Color(0.75f, 0.75f, 0.78f);

        cardDescStyle = new GUIStyle(s.Label)
        {
            fontSize  = 22,
            alignment = TextAnchor.MiddleCenter,
            wordWrap  = true
        };
        cardDescStyle.normal.textColor = new Color(0.90f, 0.90f, 0.92f);

        cardDescLockedStyle = new GUIStyle(cardDescStyle);
        cardDescLockedStyle.normal.textColor = new Color(0.65f, 0.65f, 0.68f);

        badgeStyle = new GUIStyle(s.Label)
        {
            fontSize  = 19,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        playBtnStyle = new GUIStyle(s.PrimaryButton)
        {
            fontSize  = 25,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        buyBtnStyle = new GUIStyle(s.Button)
        {
            fontSize  = 20,
            fontStyle = FontStyle.Bold
        };
        buyBtnStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
        buyBtnStyle.hover.textColor  = Color.white;

        lockBannerStyle = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleCenter
        };

        lockTextStyle = new GUIStyle(s.Label)
        {
            fontSize  = 19,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap  = true
        };
        lockTextStyle.normal.textColor = new Color(0.95f, 0.45f, 0.45f);

        bigLockStyle = new GUIStyle(s.Label)
        {
            fontSize  = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        bigLockStyle.normal.textColor = new Color(0.95f, 0.35f, 0.35f, 0.9f);

        dotStyle = new GUIStyle(s.Label)
        {
            fontSize  = 20,
            alignment = TextAnchor.MiddleCenter,
            richText  = true
        };

        counterStyle = new GUIStyle(s.Label)
        {
            fontSize  = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        counterStyle.normal.textColor = new Color(0.85f, 0.85f, 0.88f);

        tapeTagStyle = new GUIStyle(s.Label)
        {
            fontSize  = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        tapeTagStyle.normal.textColor = new Color(0.88f, 0.86f, 0.78f, 0.95f);
    }

    private void Update()
    {
        if (ctx == null || ctx.currentState != MainMenuManager.MenuState.LevelSelect)
        {
            isSwiping = false;
            swipeConsumed = false;
            return;
        }

        if (Input.touchCount == 1)
        {
            Touch t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began)
            {
                isSwiping = true;
                swipeConsumed = false;
                swipeStartPos = t.position;
            }
            else if (t.phase == TouchPhase.Moved && isSwiping && !swipeConsumed)
            {
                Vector2 delta = t.position - swipeStartPos;
                float threshold = Mathf.Max(70f, Screen.width * 0.08f);
                if (Mathf.Abs(delta.x) >= threshold && Mathf.Abs(delta.x) > Mathf.Abs(delta.y) * 1.4f)
                {
                    swipeConsumed = true;
                    if (delta.x < 0f) NextLevel();
                    else PrevLevel();
                }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                isSwiping = false;
                swipeConsumed = false;
            }
        }
        else
        {
            isSwiping = false;
            swipeConsumed = false;
        }
    }

    public void Draw(MenuStyles s)
    {
        EnsureStyles(s);

        // Soporte para flechas de teclado / Gamepad
        if (Event.current.type == EventType.KeyDown)
        {
            if (Event.current.keyCode == KeyCode.LeftArrow || Event.current.keyCode == KeyCode.A)
            {
                PrevLevel();
                Event.current.Use();
            }
            else if (Event.current.keyCode == KeyCode.RightArrow || Event.current.keyCode == KeyCode.D)
            {
                NextLevel();
                Event.current.Use();
            }
        }

        // ─── Título Superior ──────────────────────────────────────────────────
        string mainTitle = GetLocalized("SELECCIÓN DE CAPÍTULO / MAPA", "CHAPTER / MAP SELECTION", "SELEÇÃO DE CAPÍTULO / MAPA", "ВЫБОР ГЛАВЫ / КАРТЫ");
        GUILayout.Label(mainTitle, s.SectionHeader, GUILayout.Height(36));
        GUILayout.Space(8);

        // ─── Fila Central: Flecha Izq + Tarjeta Grande + Flecha Der ───────────
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        // Botón Flecha Izquierda [ < ]
        GUILayout.BeginVertical(GUILayout.Width(84), GUILayout.Height(520));
        GUILayout.FlexibleSpace();
        GUIContent leftContent = texArrowLeft != null ? new GUIContent(texArrowLeft) : new GUIContent("<");
        if (MenuStyles.DrawButton(leftContent, arrowBtnStyle, ctx.CanAcceptInput, GUILayout.Width(80), GUILayout.Height(110)))
        {
            PrevLevel();
        }
        GUILayout.FlexibleSpace();
        GUILayout.EndVertical();

        GUILayout.Space(22);

        // Tarjeta Central Grande del Nivel Seleccionado
        DrawCurrentLevelCard(s);

        GUILayout.Space(22);

        // Botón Flecha Derecha [ > ]
        GUILayout.BeginVertical(GUILayout.Width(84), GUILayout.Height(520));
        GUILayout.FlexibleSpace();
        GUIContent rightContent = texArrowRight != null ? new GUIContent(texArrowRight) : new GUIContent(">");
        if (MenuStyles.DrawButton(rightContent, arrowBtnStyle, ctx.CanAcceptInput, GUILayout.Width(80), GUILayout.Height(110)))
        {
            NextLevel();
        }
        GUILayout.FlexibleSpace();
        GUILayout.EndVertical();

        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        GUILayout.Space(6);

        // Indicador de Paginación (● ○ ○ ○)
        DrawCarouselIndicators();

        GUILayout.Space(8);

        // Botón Volver al Menú Principal
        string backBtn = GetLocalized("  ATRÁS", "  BACK", "  VOLTAR", "  НАЗАД");
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (MenuStyles.DrawButton(backBtn, s.Button, ctx.CanAcceptInput, GUILayout.Width(620), GUILayout.Height(52)))
        {
            ctx.PlayClickSound();
            ctx.GoTo(MainMenuManager.MenuState.Main);
        }
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
    }

    private void PrevLevel()
    {
        ctx.PlayClickSound();
        currentLevelIndex = (currentLevelIndex - 1 + TOTAL_LEVELS) % TOTAL_LEVELS;
    }

    private void NextLevel()
    {
        ctx.PlayClickSound();
        currentLevelIndex = (currentLevelIndex + 1) % TOTAL_LEVELS;
    }

    private void DrawCurrentLevelCard(MenuStyles s)
    {
        switch (currentLevelIndex)
        {
            case 0: DrawHospitalCard(s); break;
            case 1: DrawTunnelsCard(s);  break;
            case 2: DrawDepotCard(s);    break;
            case 3: DrawForestCard(s);   break;
        }
    }

    // ─── Nivel 1: Hospital Modular ────────────────────────────────────────────
    private void DrawHospitalCard(MenuStyles s)
    {
        string lvlTitle = GetLocalized("NIVEL 1: HOSPITAL MODULAR", "LEVEL 1: MODULAR HOSPITAL", "NÍVEL 1: HOSPITAL MODULAR", "УРОВЕНЬ 1: БОЛЬНИЦА");
        string lvlDesc  = GetLocalized(
            "Un antiguo hospital psiquiátrico abandonado. Restablece la energía de la caja de fusibles, encuentra la tarjeta del director y escapa en el ascensor.",
            "An abandoned mental hospital. Restore power at the breaker box, retrieve the director's keycard and escape through the elevator.",
            "Um antigo hospital psiquiátrico abandonado. Restaure a energia, encontre o cartão do diretor e fuja pelo elevador.",
            "Заброшенная психиатрическая больница. Восстановите питание, найдите ключ-карту директора и спаситесь на лифте."
        );
        string diffBadge   = GetLocalized("DIFICULTAD: FÁCIL / NORMAL", "DIFFICULTY: EASY / NORMAL", "DIFICULDADE: FÁCIL / NORMAL", "СЛОЖНОСТЬ: ЛЕГКО / НОРМАЛЬНО");
        string playBtnText = GetLocalized("JUGAR CAPÍTULO 1", "PLAY CHAPTER 1", "JOGAR CAPÍTULO 1", "ИГРАТЬ ГЛАВУ 1");

        RenderActiveCard(s, texHospitalThumb, lvlTitle, lvlDesc, diffBadge, new Color(0.3f, 0.9f, 0.4f), playBtnText, () =>
        {
            ctx.screenPlayOptions.SetTargetLevel("Test_ModularHospital", GetLocalized("NIVEL 1: HOSPITAL", "LEVEL 1: HOSPITAL", "NÍVEL 1: HOSPITAL", "УРОВЕНЬ 1: БОЛЬНИЦА"));
            ctx.GoTo(MainMenuManager.MenuState.PlayOptions);
        });
    }

    // ─── Nivel 2: Túneles Subterráneos ────────────────────────────────────────
    private void DrawTunnelsCard(MenuStyles s)
    {
        bool isUnlocked = (ctx != null && !ctx.isDemoBuild) && ((ctx != null && ctx.unlockAllMapsDebug) || SaveManager.IsHospitalCompleted);

        string lvlTitle = GetLocalized("NIVEL 2: TÚNELES INUNDADOS", "LEVEL 2: FLOODED TUNNELS", "NÍVEL 2: TÚNEIS INUNDADOS", "УРОВЕНЬ 2: ЗАТОПЛЕННЫЕ ТОННЕЛИ");
        string lvlDesc  = GetLocalized(
            "Los pasajes inferiores bajo el hospital. Encuentra y activa los 3 subgeneradores de respaldo, purga las bombas de agua y evacúa por la escotilla.",
            "Subterranean tunnels beneath the hospital. Locate and activate the 3 backup subgenerators, purge the water pumps and evacuate via the hatch.",
            "Passagens subterrâneas sob o hospital. Ative os 3 subgeradores, drene as bombas de água e fuja pela escotilha.",
            "Подземные туннели под больницей. Найдите и включите 3 субгенератора, откачайте воду и эвакуируйтесь через люк."
        );
        string diffBadge   = GetLocalized("DIFICULTAD: DIFÍCIL / EXPERTO", "DIFFICULTY: HARD / EXPERT", "DIFICULDADE: DIFÍCIL / EXPERTO", "СЛОЖНОСТЬ: СЛОЖНО / ЭКСПЕРТ");
        string playBtnText = GetLocalized("JUGAR CAPÍTULO 2", "PLAY CHAPTER 2", "JOGAR CAPÍTULO 2", "ИГРАТЬ ГЛАВУ 2");
        string lockReqText = (ctx != null && ctx.isDemoBuild)
            ? GetLocalized("DISPONIBLE EN LA VERSIÓN COMPLETA", "AVAILABLE IN FULL VERSION", "DISPONÍVEL NA VERSÃO COMPLETA", "ДОСТУПНО В ПОЛНОЙ ВЕРСИИ")
            : GetLocalized("COMPLETA EL HOSPITAL (NIVEL 1) PARA DESBLOQUEAR", "COMPLETE HOSPITAL (LEVEL 1) TO UNLOCK", "COMPLETE O HOSPITAL (NÍVEL 1) PARA DESBLOQUEAR", "ПРОЙДИТЕ БОЛЬНИЦУ (УРОВЕНЬ 1) ДЛЯ РАЗБЛОКИРОВКИ");

        if (isUnlocked)
        {
            RenderActiveCard(s, texTunnelsThumb, lvlTitle, lvlDesc, diffBadge, new Color(0.95f, 0.7f, 0.2f), playBtnText, () =>
            {
                ctx.screenPlayOptions.SetTargetLevel("TunnelsMap", GetLocalized("NIVEL 2: TÚNELES", "LEVEL 2: TUNNELS", "NÍVEL 2: TÚNEIS", "УРОВЕНЬ 2: ТОННЕЛИ"));
                ctx.GoTo(MainMenuManager.MenuState.PlayOptions);
            });
        }
        else
        {
            RenderLockedCard(s, texTunnelsThumb, lvlTitle, lvlDesc, lockReqText);
        }
    }

    // ─── Nivel 3: Depósito Industrial ─────────────────────────────────────────
    private void DrawDepotCard(MenuStyles s)
    {
        bool isUnlocked = (ctx != null && !ctx.isDemoBuild) && ((ctx != null && ctx.unlockAllMapsDebug) || SaveManager.IsTunnelsCompleted);

        string lvlTitle = GetLocalized("NIVEL 3: DEPÓSITO INDUSTRIAL", "LEVEL 3: INDUSTRIAL DEPOT", "NÍVEL 3: DEPÓSITO INDUSTRIAL", "УРОВЕНЬ 3: ПРОМЫШЛЕННЫЙ СКЛАД");
        string lvlDesc  = GetLocalized(
            "Almacén de carga pesada y maquinaria oxidada. Un laberinto de contenedores acechado por entidades hostiles en la oscuridad absoluta.",
            "Heavy cargo depot and rusted machinery. A container maze stalked by hostile entities in pitch black darkness.",
            "Depósito de carga pesada e máquinas enferrujadas. Um labirinto de contêineres cercado por entidades na escuridão.",
            "Склад тяжелых грузов и ржавых машин. Лабиринт контейнеров, где во тьме рыщут враждебные сущности."
        );
        string diffBadge   = GetLocalized("DIFICULTAD: DIFÍCIL / EXPERTO", "DIFFICULTY: HARD / EXPERT", "DIFICULDADE: DIFÍCIL / EXPERT", "СЛОЖНОСТЬ: СЛОЖНО / ЭКСПЕРТ");
        string playBtnText = GetLocalized("JUGAR CAPÍTULO 3", "PLAY CHAPTER 3", "JOGAR CAPÍTULO 3", "ИГРАТЬ ГЛАВУ 3");
        string lockReqText = (ctx != null && ctx.isDemoBuild)
            ? GetLocalized("DISPONIBLE EN LA VERSIÓN COMPLETA", "AVAILABLE IN FULL VERSION", "DISPONÍVEL NA VERSÃO COMPLETA", "ДОСТУПНО В ПОЛНОЙ ВЕРСИИ")
            : GetLocalized("COMPLETA LOS TÚNELES (NIVEL 2) PARA DESBLOQUEAR", "COMPLETE TUNNELS (LEVEL 2) TO UNLOCK", "COMPLETE OS TÚNEIS (NÍVEL 2) PARA DESBLOQUEAR", "ПРОЙДИТЕ ТОННЕЛИ (УРОВЕНЬ 2) ДЛЯ РАЗБЛОКИРОВКИ");

        if (isUnlocked)
        {
            RenderActiveCard(s, texDepotThumb, lvlTitle, lvlDesc, diffBadge, new Color(0.95f, 0.35f, 0.2f), playBtnText, () =>
            {
                ctx.GoTo(MainMenuManager.MenuState.DepotOptions);
            });
        }
        else
        {
            RenderLockedCard(s, texDepotThumb, lvlTitle, lvlDesc, lockReqText);
        }
    }

    // ─── Nivel 4: Bosque Liminal (Sector 04) ──────────────────────────────────
    private void DrawForestCard(MenuStyles s)
    {
        bool isUnlocked = (ctx != null && !ctx.isDemoBuild) && ((ctx != null && ctx.unlockAllMapsDebug) || SaveManager.IsDepotCompleted);

        string lvlTitle = GetLocalized("NIVEL 4: BOSQUE LIMINAL", "LEVEL 4: LIMINAL FOREST", "NÍVEL 4: FLORESTA LIMINAL", "УРОВЕНЬ 4: ЛИМИНАЛЬНЫЙ ЛЕС");
        string lvlDesc  = GetLocalized(
            "El perímetro exterior bajo tormenta y niebla impenetrable. Sigue solo las señales intactas para romper el bucle y sobrevive a El Velado.",
            "The outer perimeter under storm and impenetrable fog. Follow only the intact trail markers to break the loop and survive The Veiled.",
            "O perímetro externo sob tempestade e névoa impenetrável. Siga apenas os sinais intactos para quebrar o ciclo e sobreviva ao Velado.",
            "Внешний периметр под грозой и непроглядным туманом. Идите лишь по целым знакам, чтобы разорвать цикл и пережить Скрытого."
        );
        string diffBadge   = GetLocalized("DIFICULTAD: EXPERTO / PESADILLA", "DIFFICULTY: EXPERT / NIGHTMARE", "DIFICULDADE: EXPERTO / PESADELO", "СЛОЖНОСТЬ: ЭКСПЕРТ / КОШМАР");
        string playBtnText = GetLocalized("JUGAR CAPÍTULO 4", "PLAY CHAPTER 4", "JOGAR CAPÍTULO 4", "ИГРАТЬ ГЛАВУ 4");
        string lockReqText = (ctx != null && ctx.isDemoBuild)
            ? GetLocalized("DISPONIBLE EN LA VERSIÓN COMPLETA", "AVAILABLE IN FULL VERSION", "DISPONÍVEL NA VERSÃO COMPLETA", "ДОСТУПНО В ПОЛНОЙ ВЕРСИИ")
            : GetLocalized("COMPLETA EL DEPÓSITO (NIVEL 3) PARA DESBLOQUEAR", "COMPLETE INDUSTRIAL DEPOT (LEVEL 3) TO UNLOCK", "COMPLETE O DEPÓSITO (NÍVEL 3) PARA DESBLOQUEAR", "ПРОЙДИТЕ СКЛАД (УРОВЕНЬ 3) ДЛЯ РАЗБЛОКИРОВКИ");

        if (isUnlocked)
        {
            RenderActiveCard(s, texForestThumb, lvlTitle, lvlDesc, diffBadge, new Color(0.75f, 0.32f, 0.92f), playBtnText, () =>
            {
                ctx.screenPlayOptions.SetTargetLevel("ForestMap", GetLocalized("NIVEL 4: BOSQUE", "LEVEL 4: FOREST", "NÍVEL 4: FLORESTA", "УРОВЕНЬ 4: ЛЕС"));
                ctx.GoTo(MainMenuManager.MenuState.PlayOptions);
            });
        }
        else
        {
            RenderLockedCard(s, texForestThumb, lvlTitle, lvlDesc, lockReqText);
        }
    }

    // ─── Plantilla de Tarjeta Activa (Desbloqueada) ───────────────────────────
    private void RenderActiveCard(MenuStyles s, Texture2D thumbnail, string title, string description, string diffBadge, Color badgeColor, string playBtnText, System.Action onPlay)
    {
        badgeStyle.normal.textColor = badgeColor;

        GUILayout.BeginVertical(s.PanelBox, GUILayout.Width(760), GUILayout.Height(520));

        // Miniatura con degradado inferior suave + etiqueta estilo cinta VHS Backrooms
        Rect thumbRect = GUILayoutUtility.GetRect(712f, 220f);
        GUI.DrawTexture(thumbRect, thumbnail != null ? thumbnail : Texture2D.blackTexture, ScaleMode.ScaleAndCrop);
        if (s.BottomGradientTex != null)
        {
            Rect gradRect = new Rect(thumbRect.x, thumbRect.yMax - 95f, thumbRect.width, 95f);
            GUI.DrawTexture(gradRect, s.BottomGradientTex);
        }
        DrawTapeBadge(s, thumbRect, $"TAPE 0{currentLevelIndex + 1}  //  REC", false);

        GUILayout.Space(8);
        GUILayout.Label(title, cardTitleStyle, GUILayout.Height(34));
        GUILayout.Label(diffBadge, badgeStyle, GUILayout.Height(24));
        GUILayout.Space(6);
        GUILayout.Label(description, cardDescStyle, GUILayout.Height(92));
        GUILayout.Space(10);

        if (MenuStyles.DrawButton(playBtnText, playBtnStyle, ctx.CanAcceptInput, GUILayout.Height(58)))
        {
            ctx.PlayClickSound();
            onPlay?.Invoke();
        }

        GUILayout.EndVertical();
    }

    // ─── Plantilla de Tarjeta Bloqueada ───────────────────────────────────────
    private void RenderLockedCard(MenuStyles s, Texture2D thumbnail, string title, string description, string lockReason)
    {
        GUILayout.BeginVertical(s.PanelBox, GUILayout.Width(760), GUILayout.Height(520));

        // Miniatura oscurecida con degradado, etiqueta VHS y candado
        Rect thumbRect = GUILayoutUtility.GetRect(712f, 220f);
        Color oldC = GUI.color;
        GUI.color = new Color(0.25f, 0.25f, 0.25f, 0.95f);
        GUI.DrawTexture(thumbRect, thumbnail != null ? thumbnail : Texture2D.blackTexture, ScaleMode.ScaleAndCrop);
        GUI.color = oldC;
        if (s.BottomGradientTex != null)
        {
            Rect gradRect = new Rect(thumbRect.x, thumbRect.yMax - 95f, thumbRect.width, 95f);
            GUI.DrawTexture(gradRect, s.BottomGradientTex);
        }
        DrawTapeBadge(s, thumbRect, $"TAPE 0{currentLevelIndex + 1}  //  LOCKED", true);

        if (texLockIcon != null)
        {
            float iconSize = 72f;
            Rect lockRect = new Rect(thumbRect.x + (thumbRect.width - iconSize) / 2f, thumbRect.y + (thumbRect.height - iconSize) / 2f, iconSize, iconSize);
            GUI.DrawTexture(lockRect, texLockIcon, ScaleMode.ScaleToFit);
        }
        else
        {
            GUI.Label(thumbRect, "[ BLOQUEADO ]", bigLockStyle);
        }

        GUILayout.Space(8);
        GUILayout.Label(title, cardTitleLockedStyle, GUILayout.Height(34));
        GUILayout.Space(4);
        GUILayout.Label(description, cardDescLockedStyle, GUILayout.Height(96));
        GUILayout.Space(10);

        // Barra de requerimiento de desbloqueo
        GUILayout.BeginHorizontal(lockBannerStyle, GUILayout.Height(58));
        if (ctx != null && ctx.isDemoBuild)
        {
            string buyText = GetLocalized("[ ADQUIRIR VERSIÓN COMPLETA ]", "[ GET FULL VERSION ]", "[ ADQUIRIR VERSÃO COMPLETA ]", "[ ПОЛУЧИТЬ ПОЛНУЮ ВЕРСИЮ ]");
            if (MenuStyles.DrawButton(buyText, buyBtnStyle, ctx.CanAcceptInput, GUILayout.ExpandWidth(true), GUILayout.Height(50)))
            {
                ctx.PlayClickSound();
                if (!string.IsNullOrEmpty(ctx.fullGameStoreURL))
                {
                    Application.OpenURL(ctx.fullGameStoreURL);
                }
            }
        }
        else
        {
            GUILayout.Label(lockReason, lockTextStyle, GUILayout.Height(50));
        }
        GUILayout.EndHorizontal();

        GUILayout.EndVertical();
    }

    // ─── Indicadores de Paginación del Carrusel (● ○ ○ ○) ─────────────────────
    private void DrawCarouselIndicators()
    {
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        string dots = "";
        for (int i = 0; i < TOTAL_LEVELS; i++)
        {
            dots += (i == currentLevelIndex) ? " <color=#E53935>●</color> " : " <color=#777777>○</color> ";
        }

        string levelCounter = GetLocalized(
            $"CAPÍTULO {currentLevelIndex + 1} DE {TOTAL_LEVELS}",
            $"CHAPTER {currentLevelIndex + 1} OF {TOTAL_LEVELS}",
            $"CAPÍTULO {currentLevelIndex + 1} DE {TOTAL_LEVELS}",
            $"ГЛАВА {currentLevelIndex + 1} ИЗ {TOTAL_LEVELS}"
        );

        GUILayout.BeginVertical();
        GUILayout.Label(dots, dotStyle, GUILayout.Height(26));
        GUILayout.Label(levelCounter, counterStyle, GUILayout.Height(28));
        GUILayout.EndVertical();

        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
    }

    private void DrawTapeBadge(MenuStyles s, Rect thumbRect, string tagText, bool isLocked)
    {
        if (s.WhiteTex == null || tapeTagStyle == null) return;

        Rect tagRect = new Rect(thumbRect.x + 12f, thumbRect.y + 12f, 178f, 26f);
        Color prev = GUI.color;

        GUI.color = new Color(0.03f, 0.035f, 0.04f, 0.80f);
        GUI.DrawTexture(tagRect, s.WhiteTex);

        GUI.color = isLocked ? new Color(0.55f, 0.52f, 0.48f, 0.85f) : new Color(0.84f, 0.16f, 0.14f, 0.95f);
        GUI.DrawTexture(new Rect(tagRect.x, tagRect.y, 3f, tagRect.height), s.WhiteTex);

        GUI.color = prev;
        GUI.Label(new Rect(tagRect.x + 10f, tagRect.y, tagRect.width - 12f, tagRect.height), tagText, tapeTagStyle);
    }

    private string GetLocalized(string es, string en, string pt, string ru)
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
}
