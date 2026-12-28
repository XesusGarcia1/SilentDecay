using UnityEngine;

/// <summary>
/// Pantalla principal del menú: botones INICIAR PARTIDA, CONFIGURACIÓN, SALIR,
/// selector rápido de idioma y botones de redes sociales (solo visibles en la pantalla principal).
/// </summary>
public class MenuScreenMain : MonoBehaviour
{
    private MainMenuManager ctx;

    // Texturas de redes sociales
    private Texture2D texInstagram;
    private Texture2D texFacebook;
    private Texture2D texYoutube;

    private GUIStyle badgeStyle;
    private GUIStyle langBtnStyle;
    private GUIStyle versionStyle;

    public void Init(MainMenuManager manager)
    {
        ctx = manager;
        texInstagram = Resources.Load<Texture2D>("Texturas/UI/social_instagram");
        texFacebook  = Resources.Load<Texture2D>("Texturas/UI/social_facebook");
        texYoutube   = Resources.Load<Texture2D>("Texturas/UI/social_youtube");
    }

    public void Draw(MenuStyles s)
    {
        string playBtn     = Loc("menu_jugar",   "INICIAR PARTIDA");
        string settingsBtn = Loc("menu_ajustes", "CONFIGURACIÓN");
        string exitBtn     = Loc("menu_salir",   "SALIR DEL JUEGO");

        GUILayout.Space(ctx.useClassicMenu ? 40 : 12);

        if (MenuStyles.DrawButton($"  {playBtn}", s.PrimaryButton, ctx.CanAcceptInput, GUILayout.Height(ctx.useClassicMenu ? 78 : 74)))
        {
            ctx.PlayClickSound();
            ctx.GoTo(MainMenuManager.MenuState.LevelSelect);
        }
        GUILayout.Space(ctx.useClassicMenu ? 28 : 22);

        if (MenuStyles.DrawButton($"  {settingsBtn}", s.Button, ctx.CanAcceptInput, GUILayout.Height(ctx.useClassicMenu ? 72 : 68)))
        {
            ctx.PlayClickSound();
            ctx.GoTo(MainMenuManager.MenuState.Settings);
        }
        GUILayout.Space(ctx.useClassicMenu ? 28 : 22);

        if (MenuStyles.DrawButton($"  {exitBtn}", s.Button, ctx.CanAcceptInput, GUILayout.Height(ctx.useClassicMenu ? 72 : 68)))
        {
            ctx.PlayClickSound();
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        GUILayout.FlexibleSpace();
    }

    /// <summary>
    /// Selector rápido de idioma en la esquina superior derecha del Menú Principal
    /// para que cualquier jugador pueda cambiar de idioma en un solo toque.
    /// </summary>
    public void DrawQuickLanguageSelector(MenuStyles s, float safeRightX, float safeTopY)
    {
        if (LocalizationManager.Instance == null) return;

        if (langBtnStyle == null)
        {
            langBtnStyle = new GUIStyle(s.SmallButton)
            {
                fontSize  = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            langBtnStyle.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
        }

        var cur = LocalizationManager.Instance.GetIdiomaActual();
        string codeLabel = cur switch
        {
            LocalizationManager.Idioma.ESPAÑOL   => "IDIOMA: ES",
            LocalizationManager.Idioma.ENGLISH   => "LANG: EN",
            LocalizationManager.Idioma.PORTUGUES => "IDIOMA: PT",
            LocalizationManager.Idioma.РУССКИЙ   => "ЯЗЫК: RU",
            _                                    => "LANG: EN"
        };

        float btnW = 165f;
        float btnH = 44f;
        Rect r = new Rect(safeRightX - btnW - 28f, safeTopY + 36f, btnW, btnH);

        bool pressed = false;
        if (PlatformUI.IsMobile &&
            ctx.CanAcceptInput &&
            Event.current.type == EventType.MouseDown &&
            Event.current.button == 0 &&
            r.Contains(Event.current.mousePosition))
        {
            Event.current.Use();
            GUIUtility.hotControl = 0;
            pressed = true;
        }
        else if (GUI.Button(r, codeLabel, langBtnStyle) && ctx.CanAcceptInput)
        {
            pressed = true;
        }

        if (pressed)
        {
            ctx.PlayClickSound();
            int nextIdx = ((int)cur + 1) % 4;
            LocalizationManager.Instance.CambiarIdioma((LocalizationManager.Idioma)nextIdx);
        }
    }

    /// <summary>
    /// Muestra la versión del juego en la esquina inferior izquierda (configurable desde MainMenuManager).
    /// </summary>
    public void DrawVersionLabel(MenuStyles s, float safeLeftX, float safeBottomY)
    {
        if (ctx == null || !ctx.showVersionLabel) return;

        if (versionStyle == null)
        {
            versionStyle = new GUIStyle(s.SubTitle)
            {
                fontSize  = 17,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.LowerLeft
            };
            versionStyle.normal.textColor = new Color(0.76f, 0.76f, 0.78f, 0.72f);
        }

        string ver = string.IsNullOrEmpty(Application.version) ? "1.0" : Application.version;
        string labelText = ctx.isDemoBuild ? $"v{ver} DEMO" : $"v{ver}";

        Rect r = new Rect(safeLeftX + 26f, safeBottomY - 46f, 420f, 30f);
        GUI.Label(r, labelText, versionStyle);
    }

    /// <summary>
    /// Botones de redes sociales alineados en el borde derecho seguro (solo en pantalla Main).
    /// </summary>
    public void DrawSocialButtons(float safeRightX, float virtualHeight)
    {
        float btnSize = 74f;
        float spacing = 22f;
        float socialX = safeRightX - btnSize - 28f;
        float totalH  = btnSize * 4f + spacing * 3f;
        float startY  = Mathf.Max(260f, (virtualHeight - totalH) * 0.52f);

        DrawSocialBtn(texInstagram, socialX, startY,                             ctx.instagramURL);
        DrawSocialBtn(texFacebook,  socialX, startY + (btnSize + spacing),       ctx.facebookURL);

        string studioUrl = !string.IsNullOrEmpty(ctx.youtubeStudioURL)
            ? ctx.youtubeStudioURL
            : "https://www.youtube.com/@Xevora-Studios/videos";
        string artistUrl = !string.IsNullOrEmpty(ctx.youtubeArtistURL)
            ? ctx.youtubeArtistURL
            : (!string.IsNullOrEmpty(ctx.youtubeURL) ? ctx.youtubeURL : "https://www.youtube.com/@Xesus_Garcia");

        DrawSocialBtn(texYoutube, socialX, startY + (btnSize + spacing) * 2f, studioUrl, Loc("social_studio", "STUDIO"));
        DrawSocialBtn(texYoutube, socialX, startY + (btnSize + spacing) * 3f, artistUrl, Loc("social_artist", "ARTIST"));
    }

    void DrawSocialBtn(Texture2D tex, float x, float y, string url, string badge = "")
    {
        if (tex == null) return;
        Rect r = new Rect(x, y, 74f, 74f);

        bool clicked = false;
        if (PlatformUI.IsMobile &&
            ctx.CanAcceptInput &&
            Event.current.type == EventType.MouseDown &&
            Event.current.button == 0 &&
            r.Contains(Event.current.mousePosition))
        {
            Event.current.Use();
            GUIUtility.hotControl = 0;
            clicked = true;
        }
        else if (GUI.Button(r, tex, GUIStyle.none) && ctx.CanAcceptInput)
        {
            clicked = true;
        }

        if (clicked)
        {
            ctx.PlayClickSound();
            Application.OpenURL(url);
        }

        if (!string.IsNullOrEmpty(badge))
        {
            if (badgeStyle == null)
            {
                badgeStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize  = 11,
                    fontStyle = FontStyle.Bold
                };
                badgeStyle.normal.textColor = new Color(1f, 0.9f, 0.45f, 0.95f);
            }

            Rect badgeRect = new Rect(x - 6f, y + 58f, 86f, 18f);

            Color prevColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(badgeRect, Texture2D.whiteTexture);
            GUI.color = prevColor;

            GUI.Label(badgeRect, badge, badgeStyle);
        }
    }

    static string Loc(string key, string fallback)
        => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : fallback;
}
