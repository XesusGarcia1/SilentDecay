using UnityEngine;

/// <summary>
/// Utilidad centralizada para detectar plataforma (Móvil vs PC), permitir simulación
/// en el Editor de Unity desde MainMenuManager y calcular áreas seguras y escalado uniforme.
/// </summary>
public static class PlatformUI
{
    /// <summary>
    /// Solo tiene efecto dentro del Editor de Unity para previsualizar la interfaz móvil sin compilar APK.
    /// En builds reales (Android/iOS/PC) se ignora y siempre manda la plataforma real.
    /// </summary>
    public static bool SimulateMobileInEditor = false;

    /// <summary>
    /// True cuando el juego corre en Android/iOS (o cuando se simula modo móvil en el Editor).
    /// </summary>
    public static bool IsMobile
    {
        get
        {
#if UNITY_EDITOR
            if (SimulateMobileInEditor) return true;
            return Application.isMobilePlatform;
#elif UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return Application.isMobilePlatform;
#endif
        }
    }

    /// <summary>
    /// Devuelve el Screen.safeArea convertido a coordenadas de IMGUI (origen arriba-izquierda).
    /// </summary>
    public static Rect GetSafeAreaGUI()
    {
        Rect safe = Screen.safeArea;
        if (safe.width <= 0f || safe.height <= 0f)
        {
            return new Rect(0f, 0f, Screen.width, Screen.height);
        }

        float guiY = Screen.height - (safe.y + safe.height);
        return new Rect(safe.x, guiY, safe.width, safe.height);
    }

    /// <summary>
    /// Calcula un escalado uniforme (sin deformar/estirar en pantallas 20:9 o ultrawide)
    /// respecto a una resolución de diseño (por defecto 1920x1080), devolviendo también
    /// el ancho y alto virtuales resultantes dentro del espacio disponible.
    /// </summary>
    public static void GetUniformVirtualCanvas(
        float refWidth,
        float refHeight,
        out float scale,
        out float virtualWidth,
        out float virtualHeight)
    {
        float scaleX = Screen.width / refWidth;
        float scaleY = Screen.height / refHeight;
        scale = Mathf.Min(scaleX, scaleY);
        if (scale <= 0.001f) scale = 1f;

        virtualWidth = Screen.width / scale;
        virtualHeight = Screen.height / scale;
    }
}
