using UnityEngine;

/// <summary>
/// Estilos GUI reutilizables compartidos entre todas las pantallas del menú y pausa.
/// Debe instanciarse una sola vez por gestor para no crear texturas en cada frame.
/// </summary>
public class MenuStyles
{
    public readonly GUIStyle Title;
    public readonly GUIStyle SubTitle;
    public readonly GUIStyle SectionHeader;
    public readonly GUIStyle Label;
    public readonly GUIStyle Button;
    public readonly GUIStyle PrimaryButton;
    public readonly GUIStyle OptionSelect;
    public readonly GUIStyle OptionSelected;
    public readonly GUIStyle SmallButton;
    public readonly GUIStyle TabButton;
    public readonly GUIStyle TabButtonActive;
    public readonly GUIStyle SliderTrack;
    public readonly GUIStyle SliderThumb;
    public readonly GUIStyle Toggle;
    public readonly GUIStyle PanelBox;
    public readonly Color BrandRed = new Color(0.75f, 0.08f, 0.08f);
    public readonly Color BorderSubtle = new Color(0.75f, 0.08f, 0.08f, 0.40f);

    // Texturas generadas en memoria
    private Texture2D btnNormalTex;
    private Texture2D btnHoverTex;
    private Texture2D btnActiveTex;
    private Texture2D primaryNormalTex;
    private Texture2D primaryHoverTex;

    private Texture2D optNormalTex;
    private Texture2D optHoverTex;
    private Texture2D optActiveTex;
    private Texture2D panelBgTex;
    public readonly Texture2D WhiteTex;

    public MenuStyles(Texture2D customNormal = null, Texture2D customHover = null)
    {
        WhiteTex = MakeTex(2, 2, Color.white);

        btnNormalTex     = customNormal != null ? customNormal : MakeBorderedTex(32, 32, new Color(0.07f, 0.07f, 0.08f, 0.88f), new Color(0.32f, 0.32f, 0.35f, 0.55f));
        btnHoverTex      = customHover  != null ? customHover  : MakeBorderedTex(32, 32, new Color(0.18f, 0.05f, 0.05f, 0.95f), new Color(0.85f, 0.14f, 0.14f, 0.85f));
        btnActiveTex     = customHover  != null ? customHover  : MakeBorderedTex(32, 32, new Color(0.28f, 0.05f, 0.05f, 1.00f), new Color(1.00f, 0.25f, 0.25f, 0.95f));

        primaryNormalTex = MakeBorderedTex(32, 32, new Color(0.16f, 0.04f, 0.04f, 0.94f), new Color(0.82f, 0.12f, 0.12f, 0.85f));
        primaryHoverTex  = MakeBorderedTex(32, 32, new Color(0.28f, 0.06f, 0.06f, 0.98f), new Color(1.00f, 0.28f, 0.28f, 1.00f));

        optNormalTex     = MakeBorderedTex(24, 24, new Color(0.05f, 0.05f, 0.06f, 0.72f), new Color(0.22f, 0.22f, 0.24f, 0.45f));
        optHoverTex      = MakeBorderedTex(24, 24, new Color(0.13f, 0.13f, 0.15f, 0.88f), new Color(0.45f, 0.45f, 0.48f, 0.65f));
        optActiveTex     = MakeBorderedTex(24, 24, new Color(0.22f, 0.04f, 0.04f, 0.92f), new Color(0.85f, 0.15f, 0.15f, 0.90f));

        panelBgTex       = MakeBorderedTex(32, 32, new Color(0.035f, 0.035f, 0.045f, 0.80f), new Color(0.32f, 0.28f, 0.28f, 0.45f));

        PanelBox = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(24, 24, 18, 18),
            border  = new RectOffset(4, 4, 4, 4)
        };
        PanelBox.normal.background = panelBgTex;

        Title = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 72,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        Title.normal.textColor = BrandRed;

        SubTitle = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 18,
            fontStyle = FontStyle.Italic,
            alignment = TextAnchor.MiddleCenter,
            wordWrap  = true
        };
        SubTitle.normal.textColor = new Color(0.72f, 0.72f, 0.74f);

        SectionHeader = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        SectionHeader.normal.textColor = new Color(0.95f, 0.95f, 0.96f);

        Label = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 23,
            alignment = TextAnchor.MiddleLeft
        };
        Label.normal.textColor = new Color(0.90f, 0.90f, 0.92f);

        Button = new GUIStyle(GUI.skin.button)
        {
            fontSize  = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding   = new RectOffset(10, 10, 0, 0),
            border    = customNormal != null ? new RectOffset(12, 12, 12, 12) : new RectOffset(4, 4, 4, 4),
            overflow  = new RectOffset(0, 0, 0, 0)
        };
        Button.normal.background  = btnNormalTex;
        Button.hover.background   = btnHoverTex;
        Button.active.background  = btnActiveTex;
        Button.focused.background = btnNormalTex;
        Button.normal.textColor   = new Color(0.88f, 0.88f, 0.90f);
        Button.hover.textColor    = Color.white;
        Button.active.textColor   = new Color(1f, 0.45f, 0.45f);

        PrimaryButton = new GUIStyle(Button)
        {
            fontSize  = 25,
            fontStyle = FontStyle.Bold
        };
        if (customNormal != null)
        {
            // Conservar exactamente la textura grunge/metálica del juego para coherencia total;
            // el énfasis rojo sutil se aplica vía GUI.backgroundColor en DrawButton sin perder la textura.
            PrimaryButton.normal.background  = customNormal;
            PrimaryButton.hover.background   = customHover != null ? customHover : customNormal;
            PrimaryButton.active.background  = customHover != null ? customHover : customNormal;
            PrimaryButton.focused.background = customNormal;
            PrimaryButton.border             = new RectOffset(12, 12, 12, 12);
            PrimaryButton.normal.textColor   = new Color(1f, 0.94f, 0.94f);
            PrimaryButton.hover.textColor    = new Color(1f, 0.35f, 0.35f);
            PrimaryButton.active.textColor   = Color.white;
        }
        else
        {
            PrimaryButton.normal.background  = primaryNormalTex;
            PrimaryButton.hover.background   = primaryHoverTex;
            PrimaryButton.active.background  = btnActiveTex;
            PrimaryButton.focused.background = primaryNormalTex;
            PrimaryButton.border             = new RectOffset(4, 4, 4, 4);
            PrimaryButton.normal.textColor   = Color.white;
            PrimaryButton.hover.textColor    = new Color(1f, 0.88f, 0.88f);
        }

        OptionSelect = new GUIStyle(GUI.skin.button)
        {
            fontSize  = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            border    = new RectOffset(3, 3, 3, 3)
        };
        OptionSelect.normal.background  = optNormalTex;
        OptionSelect.hover.background   = optHoverTex;
        OptionSelect.active.background  = optActiveTex;
        OptionSelect.focused.background = optNormalTex;
        OptionSelect.normal.textColor   = new Color(0.68f, 0.68f, 0.70f);
        OptionSelect.hover.textColor    = Color.white;

        OptionSelected = new GUIStyle(OptionSelect);
        OptionSelected.normal.background  = optActiveTex;
        OptionSelected.hover.background   = optActiveTex;
        OptionSelected.focused.background = optActiveTex;
        OptionSelected.normal.textColor   = Color.white;
        OptionSelected.hover.textColor    = Color.white;

        SmallButton = new GUIStyle(OptionSelect)
        {
            fontSize  = 20,
            fontStyle = FontStyle.Bold
        };
        SmallButton.hover.textColor = BrandRed;

        TabButton = new GUIStyle(OptionSelect)
        {
            fontSize  = 18,
            fontStyle = FontStyle.Bold
        };
        TabButton.hover.textColor = Color.white;

        TabButtonActive = new GUIStyle(TabButton);
        TabButtonActive.normal.background  = optActiveTex;
        TabButtonActive.hover.background   = optActiveTex;
        TabButtonActive.focused.background = optActiveTex;
        TabButtonActive.normal.textColor   = Color.white;

        Texture2D sliderTrackTex      = MakeTex(2, 2, new Color(0.16f, 0.16f, 0.18f, 1.0f));
        Texture2D sliderThumbTex      = MakeTex(2, 2, new Color(0.75f, 0.75f, 0.78f, 1.0f));
        Texture2D sliderThumbHoverTex = MakeTex(2, 2, BrandRed);

        SliderTrack = new GUIStyle(GUI.skin.horizontalSlider)
        {
            border  = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(0, 0, 0, 0),
            margin  = new RectOffset(0, 0, 14, 14)
        };
        SliderTrack.normal.background  = sliderTrackTex;
        SliderTrack.hover.background   = sliderTrackTex;
        SliderTrack.active.background  = sliderTrackTex;
        SliderTrack.focused.background = sliderTrackTex;

        SliderThumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
        {
            fixedWidth  = 24,
            fixedHeight = 36,
            border      = new RectOffset(0, 0, 0, 0),
            margin      = new RectOffset(0, 0, 0, 0)
        };
        SliderThumb.normal.background  = sliderThumbTex;
        SliderThumb.hover.background   = sliderThumbHoverTex;
        SliderThumb.active.background  = sliderThumbHoverTex;
        SliderThumb.focused.background = sliderThumbHoverTex;

        Texture2D toggleNormalTex = MakeBorderedTex(24, 24, new Color(0.14f, 0.14f, 0.16f, 0.9f), new Color(0.4f, 0.4f, 0.42f, 0.7f));
        Texture2D toggleActiveTex = MakeBorderedTex(24, 24, BrandRed, Color.white);

        Toggle = new GUIStyle(GUI.skin.toggle)
        {
            fixedWidth  = 34,
            fixedHeight = 34,
            border      = new RectOffset(2, 2, 2, 2),
            margin      = new RectOffset(0, 0, 2, 0),
            padding     = new RectOffset(0, 0, 0, 0)
        };
        Toggle.normal.textColor   = Color.gray;
        Toggle.hover.textColor    = Color.white;
        Toggle.onNormal.textColor = BrandRed;
        Toggle.onHover.textColor  = BrandRed;
        Toggle.normal.background   = toggleNormalTex;
        Toggle.hover.background    = toggleNormalTex;
        Toggle.onNormal.background = toggleActiveTex;
        Toggle.onHover.background  = toggleActiveTex;
    }

    /// <summary>
    /// Botón táctil fiable para IMGUI:
    /// - En PC usa el comportamiento estándar de clic al soltar.
    /// - En Móvil responde de inmediato al primer toque (evita el bug de "requiere 2 toques" de IMGUI en Android).
    /// </summary>
    public static bool DrawButton(string text, GUIStyle style, bool canAcceptInput, params GUILayoutOption[] options)
    {
        return DrawButton(new GUIContent(text), style, canAcceptInput, options);
    }

    public static bool DrawButton(GUIContent content, GUIStyle style, bool canAcceptInput, params GUILayoutOption[] options)
    {
        Rect rect = GUILayoutUtility.GetRect(content, style, options);

        // Si es botón primario con textura grunge personalizada, aplicar un tinte carmesí sutil solo al fondo
        // para que destaque visualmente manteniendo intacta la textura metálica/VHS.
        bool isPrimaryStyled = (style != null && style.fontSize >= 25 && style.border.left >= 12);
        Color prevBg = GUI.backgroundColor;
        if (isPrimaryStyled)
        {
            GUI.backgroundColor = new Color(1.0f, 0.56f, 0.56f, 1.0f);
        }

        if (PlatformUI.IsMobile &&
            canAcceptInput &&
            Event.current.type == EventType.MouseDown &&
            Event.current.button == 0 &&
            rect.Contains(Event.current.mousePosition))
        {
            // Dibujar primero para feedback visual y luego consumir el toque
            GUI.Button(rect, content, style);
            GUI.backgroundColor = prevBg;
            Event.current.Use();
            GUIUtility.hotControl = 0;
            GUIUtility.keyboardControl = 0;
            return true;
        }

        bool clicked = GUI.Button(rect, content, style);
        GUI.backgroundColor = prevBg;
        return clicked && canAcceptInput;
    }

    private Texture2D MakeTex(int width, int height, Color col)
    {
        Color[] pix = new Color[width * height];
        for (int i = 0; i < pix.Length; ++i) pix[i] = col;
        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private Texture2D MakeBorderedTex(int width, int height, Color fill, Color border)
    {
        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
        result.wrapMode = TextureWrapMode.Clamp;
        Color[] pix = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool isBorder = (x <= 1 || x >= width - 2 || y <= 1 || y >= height - 2);
                pix[y * width + x] = isBorder ? border : fill;
            }
        }
        result.SetPixels(pix);
        result.Apply();
        return result;
    }
}
