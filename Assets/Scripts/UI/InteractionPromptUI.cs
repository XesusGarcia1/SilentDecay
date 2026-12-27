using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Renderizador unificado de avisos de interacción (prompts) para PC y Móvil.
/// - En PC: Muestra insignia [E] estilizada + texto de acción.
/// - En Móvil: Elimina pistas de teclado ([E]) y muestra un icono de mano táctil + texto de acción,
///   y notifica al botón táctil de Uso para que resalte suavemente mientras el jugador apunta al objeto.
/// </summary>
public static class InteractionPromptUI
{
    /// <summary>
    /// Último frame en que algún objeto interactuable dibujó un prompt activo.
    /// Usado por UIVirtualTouchZone para resaltar el botón táctil de interacción.
    /// </summary>
    public static int LastPromptFrame { get; private set; } = -100;

    public static bool HasActivePrompt => (Time.frameCount - LastPromptFrame) <= 2;

    private static Texture2D bgTex;
    private static Texture2D borderTex;
    private static Texture2D badgeBgTex;
    private static Texture2D handIconTex;
    private static GUIStyle labelStyle;
    private static GUIStyle shadowStyle;
    private static GUIStyle keyStyle;

    // Elimina prefijos comunes de tecla como "[E]", "[E]  ", "E ", "[ E ]", etc.
    private static readonly Regex KeyPrefixRegex = new Regex(@"^\s*\[\s*[Ee]\s*\]\s*", RegexOptions.Compiled);

    /// <summary>
    /// Quita la referencia a la tecla [E] de un texto localizado para mostrarlo limpio en móvil
    /// o para dibujar nuestra insignia unificada sin duplicar "[E]".
    /// </summary>
    public static string StripInteractKeyPrefix(string rawText, out bool hadKeyHint)
    {
        hadKeyHint = false;
        if (string.IsNullOrEmpty(rawText)) return "";

        if (KeyPrefixRegex.IsMatch(rawText))
        {
            hadKeyHint = true;
            return KeyPrefixRegex.Replace(rawText, "").Trim();
        }

        // También soportar textos como "MANTÉN [E] PARA ESCAPAR"
        if (rawText.Contains("[E]") || rawText.Contains("[e]"))
        {
            hadKeyHint = true;
            if (PlatformUI.IsMobile)
            {
                return Regex.Replace(rawText, @"\s*\[\s*[Ee]\s*\]\s*", " ").Trim();
            }
        }

        return rawText.Trim();
    }

    /// <summary>
    /// Dibuja un aviso de interacción unificado en la parte inferior central de la pantalla.
    /// </summary>
    /// <param name="rawText">Texto del prompt (puede incluir "[E] ..." o ser solo la acción).</param>
    /// <param name="textColor">Color principal del texto.</param>
    /// <param name="showActionBadge">Si true, muestra la insignia [E] (PC) o icono de mano (Móvil).</param>
    /// <param name="yOffsetFromBottom">Separación desde el borde inferior de la pantalla.</param>
    /// <param name="holdProgress">Progreso 0..1 opcional para acciones de mantener pulsado (-1 para ocultar).</param>
    public static void DrawPrompt(
        string rawText,
        Color textColor,
        bool showActionBadge = true,
        float yOffsetFromBottom = 120f,
        float holdProgress = -1f)
    {
        if (HUDVisibility.ShouldHideGameplayHUD()) return;
        if (string.IsNullOrEmpty(rawText)) return;

        LastPromptFrame = Time.frameCount;
        EnsureResources();

        bool hadKeyHint;
        string cleanText = StripInteractKeyPrefix(rawText, out hadKeyHint);
        bool drawBadge = showActionBadge || hadKeyHint;

        bool isMobile = PlatformUI.IsMobile;

        // Escalado responsive basado en altura de pantalla y preferencia HUDScale
        float hudScale = Mathf.Clamp(PlayerPrefs.GetFloat("HUDScale", 1.15f), 0.85f, 1.55f);
        float baseScale = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.35f) * (isMobile ? 1.12f : 1.0f) * Mathf.Lerp(0.85f, 1.15f, (hudScale - 0.85f) / 0.90f);

        int fontSize = Mathf.Clamp(Mathf.RoundToInt(22f * baseScale), 15, 32);
        labelStyle.fontSize = fontSize;
        shadowStyle.fontSize = fontSize;
        keyStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(18f * baseScale), 13, 26);

        GUIContent textContent = new GUIContent(cleanText);
        Vector2 textSize = labelStyle.CalcSize(textContent);

        float padX = 20f * baseScale;
        float padY = 10f * baseScale;
        float badgeSize = drawBadge ? (34f * baseScale) : 0f;
        float badgeGap = drawBadge ? (12f * baseScale) : 0f;

        float maxBoxW = Screen.width * 0.82f;
        float contentW = textSize.x + badgeSize + badgeGap;
        float boxW = Mathf.Clamp(contentW + padX * 2f, 220f * baseScale, maxBoxW);
        float boxH = Mathf.Max(46f * baseScale, textSize.y + padY * 2f);
        if (holdProgress >= 0f) boxH += 10f * baseScale;

        float safeBottomOffset = Mathf.Max(yOffsetFromBottom * baseScale, 75f);
        float boxX = (Screen.width - boxW) * 0.5f;
        float boxY = Screen.height - safeBottomOffset - boxH * 0.5f;

        Rect boxRect = new Rect(boxX, boxY, boxW, boxH);

        Color prevColor = GUI.color;

        // 1. Fondo oscuro estilo VHS/horror
        GUI.color = Color.white;
        GUI.DrawTexture(boxRect, bgTex);

        // 2. Borde fino con tinte del color de acento
        Color borderCol = new Color(textColor.r, textColor.g, textColor.b, 0.55f);
        GUI.color = borderCol;
        float b = 1.5f;
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, boxRect.width, b), borderTex);
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.y + boxRect.height - b, boxRect.width, b), borderTex);
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, b, boxRect.height), borderTex);
        GUI.DrawTexture(new Rect(boxRect.x + boxRect.width - b, boxRect.y, b, boxRect.height), borderTex);

        // 3. Centrar bloque (insignia + texto) dentro de la caja
        float rowHeight = holdProgress >= 0f ? (boxH - 10f * baseScale) : boxH;
        float actualTextW = Mathf.Min(textSize.x + 8f, boxW - padX * 2f - badgeSize - badgeGap);
        float totalRowW = badgeSize + badgeGap + actualTextW;
        float startX = boxRect.x + (boxRect.width - totalRowW) * 0.5f;
        float centerY = boxRect.y + rowHeight * 0.5f;

        if (drawBadge)
        {
            Rect badgeRect = new Rect(startX, centerY - badgeSize * 0.5f, badgeSize, badgeSize);

            GUI.color = Color.white;
            GUI.DrawTexture(badgeRect, badgeBgTex);

            GUI.color = new Color(textColor.r, textColor.g, textColor.b, 0.75f);
            GUI.DrawTexture(new Rect(badgeRect.x, badgeRect.y, badgeRect.width, 1.5f), borderTex);
            GUI.DrawTexture(new Rect(badgeRect.x, badgeRect.y + badgeRect.height - 1.5f, badgeRect.width, 1.5f), borderTex);
            GUI.DrawTexture(new Rect(badgeRect.x, badgeRect.y, 1.5f, badgeRect.height), borderTex);
            GUI.DrawTexture(new Rect(badgeRect.x + badgeRect.width - 1.5f, badgeRect.y, 1.5f, badgeRect.height), borderTex);

            if (isMobile)
            {
                // Icono de mano táctil nítido
                GUI.color = new Color(0.96f, 0.96f, 0.96f, 0.95f);
                float iconPad = 4f * baseScale;
                Rect iconRect = new Rect(badgeRect.x + iconPad, badgeRect.y + iconPad, badgeRect.width - iconPad * 2f, badgeRect.height - iconPad * 2f);
                GUI.DrawTexture(iconRect, handIconTex, ScaleMode.ScaleToFit, true);
            }
            else
            {
                // Insignia de tecla [E] en PC
                GUI.color = Color.white;
                keyStyle.normal.textColor = textColor;
                GUI.Label(badgeRect, "E", keyStyle);
            }
        }

        // 4. Texto de acción con sombra
        Rect textRect = new Rect(startX + badgeSize + badgeGap, boxRect.y, actualTextW, rowHeight);
        GUI.color = Color.white;
        GUI.Label(new Rect(textRect.x + 1.5f, textRect.y + 1.5f, textRect.width, textRect.height), cleanText, shadowStyle);
        labelStyle.normal.textColor = textColor;
        GUI.Label(textRect, cleanText, labelStyle);

        // 5. Barra de progreso opcional (para acciones de mantener presionado, ej. escotilla)
        if (holdProgress >= 0f)
        {
            float barH = 5f * baseScale;
            float barW = boxRect.width - padX * 1.5f;
            float barX = boxRect.x + (boxRect.width - barW) * 0.5f;
            float barY = boxRect.y + boxRect.height - barH - 5f * baseScale;

            GUI.color = new Color(0.15f, 0.15f, 0.15f, 0.85f);
            GUI.DrawTexture(new Rect(barX, barY, barW, barH), borderTex);

            GUI.color = textColor;
            GUI.DrawTexture(new Rect(barX, barY, barW * Mathf.Clamp01(holdProgress), barH), borderTex);
        }

        GUI.color = prevColor;
    }

    /// <summary>
    /// Obtiene el icono de mano (de Resources si existe o generado proceduralmente) para reutilizarlo en el botón móvil.
    /// </summary>
    public static Texture2D GetHandIconTexture()
    {
        EnsureResources();
        return handIconTex;
    }

    private static void EnsureResources()
    {
        if (bgTex == null)
        {
            bgTex = MakeSolidTex(new Color(0.04f, 0.05f, 0.07f, 0.82f));
        }
        if (badgeBgTex == null)
        {
            badgeBgTex = MakeSolidTex(new Color(0.14f, 0.15f, 0.18f, 0.92f));
        }
        if (borderTex == null)
        {
            borderTex = MakeSolidTex(Color.white);
        }
        if (handIconTex == null)
        {
            handIconTex = LoadOrCreateHandTexture();
        }
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false
            };
            labelStyle.normal.textColor = Color.white;

            shadowStyle = new GUIStyle(labelStyle);
            shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

            keyStyle = new GUIStyle
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            keyStyle.normal.textColor = Color.white;
        }
    }

    private static Texture2D MakeSolidTex(Color col)
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.SetPixels(new[] { col, col, col, col });
        tex.Apply();
        return tex;
    }

    private static Texture2D LoadOrCreateHandTexture()
    {
        Texture2D resTex = Resources.Load<Texture2D>("hand_icon");
        if (resTex != null)
        {
            try
            {
                Texture2D editable = new Texture2D(resTex.width, resTex.height, TextureFormat.RGBA32, false);
                editable.filterMode = FilterMode.Bilinear;
                editable.wrapMode = TextureWrapMode.Clamp;
                Color[] px = resTex.GetPixels();
                for (int i = 0; i < px.Length; i++)
                {
                    float b = (px[i].r + px[i].g + px[i].b) / 3f;
                    px[i] = b < 0.22f ? Color.clear : new Color(1f, 1f, 1f, 0.95f);
                }
                editable.SetPixels(px);
                editable.Apply();
                return editable;
            }
            catch
            {
                // Si la textura no es legible, usar la generada proceduralmente
            }
        }

        return CreateProceduralHandTexture();
    }

    /// <summary>
    /// Genera un icono limpio y reconocible de mano abierta (64x64) en blanco transparente.
    /// </summary>
    private static Texture2D CreateProceduralHandTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        // Palma redondeada (centro en 33, 22)
        DrawCapsule(pixels, size, new Vector2(23, 21), new Vector2(43, 21), 10.5f, Color.white);
        DrawCapsule(pixels, size, new Vector2(25, 16), new Vector2(41, 16), 8.5f, Color.white);
        DrawCapsule(pixels, size, new Vector2(33, 13), new Vector2(33, 28), 11.5f, Color.white);

        // Pulgar (izquierda)
        DrawCapsule(pixels, size, new Vector2(22, 18), new Vector2(12, 30), 4.0f, Color.white);

        // Dedo índice
        DrawCapsule(pixels, size, new Vector2(23, 28), new Vector2(22, 50), 3.6f, Color.white);

        // Dedo medio (el más alto)
        DrawCapsule(pixels, size, new Vector2(31, 29), new Vector2(31, 55), 3.6f, Color.white);

        // Dedo anular
        DrawCapsule(pixels, size, new Vector2(39, 28), new Vector2(40, 52), 3.5f, Color.white);

        // Dedo meñique
        DrawCapsule(pixels, size, new Vector2(46, 25), new Vector2(48, 43), 3.2f, Color.white);

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static void DrawCapsule(Color[] pixels, int size, Vector2 a, Vector2 b, float radius, Color color)
    {
        Vector2 ab = b - a;
        float abSqr = ab.sqrMagnitude;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y);
                float t = abSqr > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / abSqr) : 0f;
                float dist = Vector2.Distance(p, a + ab * t);
                if (dist <= radius + 1f)
                {
                    float alpha = Mathf.Clamp01(radius + 0.5f - dist);
                    int idx = y * size + x;
                    if (alpha > pixels[idx].a)
                    {
                        pixels[idx] = new Color(color.r, color.g, color.b, alpha);
                    }
                }
            }
        }
    }
}
