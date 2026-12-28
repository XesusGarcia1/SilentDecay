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
    private Texture2D tabNormalTex;
    private Texture2D tabHoverTex;
    private Texture2D tabActiveTex;
    private Texture2D panelBgTex;
    public readonly Texture2D WhiteTex;
    public readonly Texture2D BottomGradientTex;
    public readonly Texture2D LeftGradientTex;
    public readonly Font MenuFont;

    public MenuStyles(Texture2D customNormal = null, Texture2D customHover = null, Font customFont = null)
    {
        MenuFont          = customFont;
        WhiteTex          = MakeTex(2, 2, Color.white);
        BottomGradientTex = MakeBottomGradientTex(64, new Color(0.035f, 0.038f, 0.042f, 0.92f));
        LeftGradientTex   = MakeLeftGradientTex(96, new Color(0.02f, 0.024f, 0.022f, 0.88f));

        btnNormalTex     = customNormal != null ? customNormal : MakeBorderedTex(32, 32, new Color(0.07f, 0.07f, 0.08f, 0.88f), new Color(0.32f, 0.32f, 0.35f, 0.55f));
        btnHoverTex      = customHover  != null ? customHover  : MakeBorderedTex(32, 32, new Color(0.18f, 0.05f, 0.05f, 0.95f), new Color(0.85f, 0.14f, 0.14f, 0.85f));
        btnActiveTex     = customHover  != null ? customHover  : MakeBorderedTex(32, 32, new Color(0.28f, 0.05f, 0.05f, 1.00f), new Color(1.00f, 0.25f, 0.25f, 0.95f));

        primaryNormalTex = MakeBorderedTex(32, 32, new Color(0.16f, 0.04f, 0.04f, 0.94f), new Color(0.82f, 0.12f, 0.12f, 0.85f));
        primaryHoverTex  = MakeBorderedTex(32, 32, new Color(0.28f, 0.06f, 0.06f, 0.98f), new Color(1.00f, 0.28f, 0.28f, 1.00f));

        optNormalTex     = MakeBorderedTex(24, 24, new Color(0.05f, 0.055f, 0.06f, 0.74f), new Color(0.24f, 0.24f, 0.25f, 0.42f));
        optHoverTex      = MakeBorderedTex(24, 24, new Color(0.12f, 0.13f, 0.14f, 0.88f), new Color(0.48f, 0.46f, 0.44f, 0.62f));
        optActiveTex     = MakeBorderedTex(24, 24, new Color(0.22f, 0.045f, 0.045f, 0.92f), new Color(0.85f, 0.16f, 0.15f, 0.90f));

        tabNormalTex     = MakeTabTex(24, 36, new Color(0.04f, 0.045f, 0.05f, 0.45f), new Color(0.28f, 0.27f, 0.25f, 0.35f), 1);
        tabHoverTex      = MakeTabTex(24, 36, new Color(0.10f, 0.10f, 0.11f, 0.68f), new Color(0.58f, 0.54f, 0.48f, 0.55f), 2);
        tabActiveTex     = MakeTabTex(24, 36, new Color(0.13f, 0.045f, 0.045f, 0.78f), new Color(0.86f, 0.16f, 0.14f, 0.96f), 3);

        panelBgTex       = MakeTopAccentPanelTex(32, 32, new Color(0.035f, 0.039f, 0.043f, 0.84f), new Color(0.30f, 0.29f, 0.26f, 0.34f), new Color(0.78f, 0.14f, 0.12f, 0.90f));

        PanelBox = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(24, 24, 20, 18),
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
            wordWrap  = true,
            richText  = true
        };
        SubTitle.normal.textColor = new Color(0.78f, 0.76f, 0.69f, 0.92f);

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

        TabButton = new GUIStyle(GUI.skin.button)
        {
            fontSize  = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            border    = new RectOffset(2, 2, 2, 4),
            margin    = new RectOffset(2, 2, 0, 0)
        };
        TabButton.normal.background  = tabNormalTex;
        TabButton.hover.background   = tabHoverTex;
        TabButton.active.background  = tabActiveTex;
        TabButton.focused.background = tabNormalTex;
        TabButton.normal.textColor   = new Color(0.68f, 0.67f, 0.64f);
        TabButton.hover.textColor    = new Color(0.95f, 0.94f, 0.90f);

        TabButtonActive = new GUIStyle(TabButton);
        TabButtonActive.normal.background  = tabActiveTex;
        TabButtonActive.hover.background   = tabActiveTex;
        TabButtonActive.focused.background = tabActiveTex;
        TabButtonActive.normal.textColor   = new Color(0.98f, 0.96f, 0.92f);
        TabButtonActive.hover.textColor    = Color.white;

        Texture2D sliderTrackTex      = MakeSliderTrackTex(36, 8, new Color(0.14f, 0.14f, 0.17f, 0.95f), new Color(0.34f, 0.34f, 0.38f, 0.70f));
        Texture2D sliderThumbTex      = MakeSliderThumbTex(22, 36, 26, new Color(0.84f, 0.84f, 0.87f, 1.0f), new Color(0.25f, 0.25f, 0.28f, 0.95f));
        Texture2D sliderThumbHoverTex = MakeSliderThumbTex(22, 36, 28, BrandRed, new Color(1.0f, 0.85f, 0.85f, 0.95f));

        SliderTrack = new GUIStyle(GUI.skin.horizontalSlider)
        {
            fixedHeight = 36,
            border      = new RectOffset(0, 0, 0, 0),
            padding     = new RectOffset(0, 0, 0, 0),
            overflow    = new RectOffset(0, 0, 0, 0),
            margin      = new RectOffset(0, 0, 4, 4)
        };
        SliderTrack.normal.background  = sliderTrackTex;
        SliderTrack.hover.background   = sliderTrackTex;
        SliderTrack.active.background  = sliderTrackTex;
        SliderTrack.focused.background = sliderTrackTex;

        SliderThumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
        {
            fixedWidth  = 22,
            fixedHeight = 36,
            border      = new RectOffset(0, 0, 0, 0),
            padding     = new RectOffset(0, 0, 0, 0),
            overflow    = new RectOffset(0, 0, 0, 0),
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

        // Aplicar tipografía personalizada a todos los estilos si el usuario asignó una
        if (MenuFont != null)
        {
            Title.font           = MenuFont;
            SubTitle.font        = MenuFont;
            SectionHeader.font   = MenuFont;
            Label.font           = MenuFont;
            Button.font          = MenuFont;
            PrimaryButton.font   = MenuFont;
            OptionSelect.font    = MenuFont;
            OptionSelected.font  = MenuFont;
            SmallButton.font     = MenuFont;
            TabButton.font       = MenuFont;
            TabButtonActive.font = MenuFont;
        }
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

        // Micro-acento lateral carmesí moderno al pasar el cursor (PC) o en botón primario
        bool isHovered = !PlatformUI.IsMobile && Event.current.type == EventType.Repaint && rect.Contains(Event.current.mousePosition);
        if (Event.current.type == EventType.Repaint && (isPrimaryStyled || isHovered))
        {
            Color prevCol = GUI.color;
            GUI.color = isHovered
                ? new Color(0.95f, 0.22f, 0.18f, 0.95f)
                : new Color(0.82f, 0.16f, 0.14f, 0.78f);
            GUI.DrawTexture(new Rect(rect.x, rect.y + 4f, 3f, Mathf.Max(0f, rect.height - 8f)), Texture2D.whiteTexture);
            GUI.color = prevCol;
        }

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

    private Texture2D MakeSliderTrackTex(int totalHeight, int barHeight, Color fill, Color border)
    {
        int width = 4;
        Texture2D result = new Texture2D(width, totalHeight, TextureFormat.RGBA32, false);
        result.wrapMode = TextureWrapMode.Clamp;
        Color[] pix = new Color[width * totalHeight];

        int yMin = (totalHeight - barHeight) / 2;
        int yMax = yMin + barHeight - 1;

        for (int y = 0; y < totalHeight; y++)
        {
            Color rowCol = Color.clear;
            if (y >= yMin && y <= yMax)
            {
                rowCol = (y == yMin || y == yMax) ? border : fill;
            }
            for (int x = 0; x < width; x++)
            {
                pix[y * width + x] = rowCol;
            }
        }

        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private Texture2D MakeSliderThumbTex(int width, int totalHeight, int knobHeight, Color fill, Color border)
    {
        Texture2D result = new Texture2D(width, totalHeight, TextureFormat.RGBA32, false);
        result.wrapMode = TextureWrapMode.Clamp;
        Color[] pix = new Color[width * totalHeight];

        int yMin = (totalHeight - knobHeight) / 2;
        int yMax = yMin + knobHeight - 1;

        for (int y = 0; y < totalHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (y < yMin || y > yMax)
                {
                    pix[y * width + x] = Color.clear;
                    continue;
                }

                // Esquinas suavizadas 1px
                bool isCorner = (x == 0 || x == width - 1) && (y == yMin || y == yMax);
                if (isCorner)
                {
                    pix[y * width + x] = Color.clear;
                    continue;
                }

                bool isBorder = (x <= 1 || x >= width - 2 || y <= yMin + 1 || y >= yMax - 1);
                pix[y * width + x] = isBorder ? border : fill;
            }
        }

        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private Texture2D MakeTopAccentPanelTex(int width, int height, Color fill, Color subtleBorder, Color topAccent)
    {
        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
        result.wrapMode = TextureWrapMode.Clamp;
        Color[] pix = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // En Texture2D y = height - 1 es el borde superior en pantalla
                if (y >= height - 2)
                {
                    pix[y * width + x] = topAccent;
                }
                else if (x == 0 || x == width - 1 || y == 0)
                {
                    pix[y * width + x] = subtleBorder;
                }
                else
                {
                    pix[y * width + x] = fill;
                }
            }
        }
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private Texture2D MakeTabTex(int width, int height, Color fill, Color bottomLine, int lineThickness)
    {
        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
        result.wrapMode = TextureWrapMode.Clamp;
        Color[] pix = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            Color col = (y < lineThickness) ? bottomLine : fill;
            for (int x = 0; x < width; x++)
            {
                pix[y * width + x] = col;
            }
        }
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private Texture2D MakeBottomGradientTex(int height, Color bottomColor)
    {
        Texture2D result = new Texture2D(1, height, TextureFormat.RGBA32, false);
        result.wrapMode = TextureWrapMode.Clamp;
        Color[] pix = new Color[height];
        for (int y = 0; y < height; y++)
        {
            // y = 0 es la parte inferior en pantalla (más oscura), y = height-1 es transparente arriba
            float t = 1f - (y / (float)(height - 1));
            float alpha = Mathf.Pow(t, 1.55f) * bottomColor.a;
            pix[y] = new Color(bottomColor.r, bottomColor.g, bottomColor.b, alpha);
        }
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private Texture2D MakeLeftGradientTex(int width, Color leftColor)
    {
        Texture2D result = new Texture2D(width, 1, TextureFormat.RGBA32, false);
        result.wrapMode = TextureWrapMode.Clamp;
        Color[] pix = new Color[width];
        for (int x = 0; x < width; x++)
        {
            // Oscuro a la izquierda para máxima legibilidad y transparente a la derecha para lucir la escena 3D
            float t = x / (float)(width - 1);
            float fade = Mathf.Clamp01(1f - Mathf.SmoothStep(0.18f, 0.78f, t));
            pix[x] = new Color(leftColor.r, leftColor.g, leftColor.b, fade * leftColor.a);
        }
        result.SetPixels(pix);
        result.Apply();
        return result;
    }
}
