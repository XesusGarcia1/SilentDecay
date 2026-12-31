using UnityEngine;

public class FlashlightController : MonoBehaviour
{
    [Header("Configuración de Luz")]
    public Light flashlightLight;      // Foco de luz de la linterna
    public KeyCode toggleKey = KeyCode.F; // Tecla para encender/apagar

    [Tooltip("Intensidad del haz principal de la linterna")]
    public float lightIntensity = 40.0f;

    [Tooltip("Alcance en metros del haz principal")]
    public float lightRange = 150f;

    [Tooltip("Ángulo de apertura del foco (en grados)")]
    public float spotAngle = 70f;

    [Tooltip("Intensidad de la luz de relleno para paredes cercanas")]
    public float fillLightIntensity = 1.0f;

    [Tooltip("Intensidad de la adaptación visual nocturna (ojos)")]
    public float ambientEyesIntensity = 0.85f;

    private void OnValidate()
    {
        if (flashlightLight != null)
        {
            flashlightLight.intensity = lightIntensity;
            flashlightLight.range = lightRange;
            flashlightLight.spotAngle = spotAngle;
            baseIntensity = lightIntensity;
        }
        if (fillLight != null)
        {
            fillLight.intensity = fillLightIntensity;
        }
    }

    [Header("Sonido")]
    public AudioClip clickSound;        // Sonido de clic
    private AudioSource audioSource;

    [Header("Batería (Opcional)")]
    public bool useBattery = true;      // Consume batería?
    public float maxBattery = 100f;
    public float currentBattery;
    public float drainRate = 0.28f;     // Referencia base (se calibra automáticamente según dificultad)

    [Header("Consumo por Dificultad (%/segundo)")]
    public float easyDrainRate = 0.16f;   // ~10 min continuos
    public float normalDrainRate = 0.28f; // ~6 min continuos
    public float hardDrainRate = 0.42f;   // ~4 min continuos

    [Header("Anti-Deslumbramiento en Paredes Cercanas")]
    public float wallDimDistance = 3.8f;
    public float wallMinIntensityFactor = 0.16f;

    [HideInInspector] public bool isGlitchedByMonster = false;
    private float monsterGlitchTimer = 0f;
    private float monsterGlitchInterval = 0f;
    private PlayerSanity playerSanity;   // Referencia a la cordura del jugador
    private float baseIntensity;         // Brillo base de la linterna
    private float baseFillIntensity;     // Brillo base de la luz de relleno
    private float currentWallDimFactor = 1f;
    private Light fillLight;             // Foco secundario (Point Light) para rellenar de luz las paredes cercanas al jugador

    private void Start()
    {
        // Obtener o añadir el componente AudioSource para los clics
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        // Si no se asignó sonido o la referencia está rota, cargamos desde Resources
        if (clickSound == null || !clickSound)
        {
            clickSound = Resources.Load<AudioClip>("Audio/Compartido/Linterna_Click");
        }

        // Limitar picos antiguos serializados en prefabs (ej. 70 -> 42) para evitar paredes cegadoras
        lightIntensity = Mathf.Clamp(lightIntensity, 12f, 42f);
        fillLightIntensity = Mathf.Clamp(fillLightIntensity, 0.4f, 1.15f);
        baseIntensity = lightIntensity;
        baseFillIntensity = fillLightIntensity;

        // Si no se asignó luz en el Inspector, la creamos dinámicamente
        if (flashlightLight == null)
        {
            CreateDynamicFlashlight();
        }
        else
        {
            // Calibrar la luz existente del Inspector para que actúe como el foco LED de una cámara de video
            flashlightLight.type = LightType.Spot;
            flashlightLight.range = lightRange;
            flashlightLight.spotAngle = spotAngle;
            flashlightLight.intensity = lightIntensity;
            flashlightLight.shadows = LightShadows.Soft;
            flashlightLight.shadowStrength = 0.68f; // Evita sombras 100% negras y duras
            flashlightLight.shadowBias = 0.08f;     // Elimina el "shadow acne" (líneas/rayas oscuras en modelos)
            flashlightLight.shadowNormalBias = 0.5f; // Suaviza contornos de sombras en superficies curvas
            flashlightLight.shadowResolution = UnityEngine.Rendering.LightShadowResolution.High; // Sombras nítidas de alta resolución
            flashlightLight.color = new Color(0.92f, 0.97f, 1f); // Luz fría LED digital

            // Crear el fillLight como hijo de la luz existente para iluminar las paredes laterales
            if (transform.Find("Player_Flashlight_Fill") == null)
            {
                GameObject fillObj = new GameObject("Player_Flashlight_Fill");
                fillObj.transform.SetParent(flashlightLight.transform, false);
                fillLight = fillObj.AddComponent<Light>();
                fillLight.type = LightType.Point;
                fillLight.range = 7.5f;
                fillLight.intensity = fillLightIntensity;
                fillLight.color = new Color(0.92f, 0.97f, 1f);
                fillLight.shadows = LightShadows.None;
                fillLight.enabled = flashlightLight.enabled;
            }
        }

        if (flashlightLight != null)
        {
            baseIntensity = Mathf.Clamp(flashlightLight.intensity, 12f, 42f);
            flashlightLight.intensity = baseIntensity;
        }

        // Evitar que el cuerpo o cápsula del jugador proyecte sombras que bloqueen la linterna
        foreach (var r in transform.root.GetComponentsInChildren<Renderer>())
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        currentBattery = maxBattery;
        playerSanity = GetComponent<PlayerSanity>();
        if (playerSanity == null) playerSanity = GetComponentInParent<PlayerSanity>();

        // LUZ DE ADAPTACIÓN VISUAL NOCTURNA (OJOS DEL JUGADOR):
        // Permite ver el contorno de paredes, puertas y pasillos en un rango de 9 metros sin arruinar la atmósfera de terror.
        if (transform.Find("Player_Eyes_Ambient") == null)
        {
            GameObject ambientObj = new GameObject("Player_Eyes_Ambient");
            ambientObj.transform.SetParent(transform, false);
            ambientObj.transform.localPosition = Vector3.zero;
            
            Light ambientLight = ambientObj.AddComponent<Light>();
            ambientLight.type = LightType.Point;
            ambientLight.range = 9.0f;
            ambientLight.intensity = ambientEyesIntensity;
            ambientLight.color = new Color(0.20f, 0.24f, 0.32f); // Azul marino suave / visión nocturna natural
            ambientLight.shadows = LightShadows.None;
            ambientLight.enabled = true;
        }
    }

    private void Update()
    {
        bool isTunnelsLevel = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "TunnelsMap";

        // SISTEMA ANTIBUG DE ESCENAS: Si cambiamos de escena y la luz se rompió o perdió la cámara activa
        if (flashlightLight == null || (Camera.main != null && flashlightLight.transform.parent != Camera.main.transform))
        {
            ReacoplarLinternaACamaraActual();
        }

        // Encender o apagar la linterna al presionar la tecla F
        if (MobileInput.GetKeyDown(toggleKey))
        {
            ToggleFlashlight();
        }

        // Control de consumo de batería calibrado por dificultad (ignora valores antiguos de 0.8 del prefab)
        float batteryBrightnessFactor = 1f;
        if (useBattery && flashlightLight != null && flashlightLight.enabled)
        {
            float activeDrainRate = GetDifficultyDrainRate();

            if (isTunnelsLevel)
            {
                // En los túneles el consumo es mucho más lento (~30 minutos de batería continua)
                activeDrainRate *= 0.22f;
            }

            float batteryPercent = (currentBattery / maxBattery) * 100f;

            // MODO AHORRO DE ENERGÍA (< 20% de Batería): La batería se descarga 55% más lento y la intensidad baja a tenue
            if (batteryPercent < 20f && batteryPercent > 0f)
            {
                activeDrainRate *= 0.45f;
                batteryBrightnessFactor = 0.40f + (batteryPercent / 20f) * 0.30f; // 40% a 70% de brillo
            }

            currentBattery -= activeDrainRate * Time.deltaTime;
            currentBattery = Mathf.Clamp(currentBattery, 0f, maxBattery);

            if (currentBattery <= 0f)
            {
                if (isTunnelsLevel)
                {
                    // En los túneles la linterna NO se apaga, se queda fija en modo tenue de emergencia (30% de brillo)
                    batteryBrightnessFactor = 0.30f;
                }
                else
                {
                    // En otros niveles se apaga de forma normal al llegar a cero
                    flashlightLight.enabled = false;
                    if (fillLight != null) fillLight.enabled = false;
                    PlayClickSound();
                    Debug.Log("Flashlight: Linterna agotada sin batería.");
                }
            }
        }

        // Auto-exposición suave ante paredes cercanas (evita que la pantalla se ponga blanca a corta distancia)
        if (flashlightLight != null && flashlightLight.enabled)
        {
            UpdateCloseWallAutoExposure();
            float effectiveBase = baseIntensity * batteryBrightnessFactor * currentWallDimFactor;
            float effectiveFill = baseFillIntensity * batteryBrightnessFactor * Mathf.Lerp(0.32f, 1f, currentWallDimFactor);

            if (isGlitchedByMonster)
            {
                // Parpadeo electromagnético escalonado modulando intensidad (evita tirones de sombras URP por cuadro)
                monsterGlitchTimer += Time.deltaTime;
                if (monsterGlitchTimer >= monsterGlitchInterval)
                {
                    monsterGlitchTimer = 0f;
                    monsterGlitchInterval = Random.Range(0.05f, 0.13f);
                    bool flickerOff = Random.value < 0.65f;
                    flashlightLight.intensity = flickerOff ? 0f : Random.Range(effectiveBase * 0.55f, effectiveBase * 1.25f);
                    if (fillLight != null)
                    {
                        fillLight.intensity = flickerOff ? 0f : effectiveFill;
                    }
                }
            }
            else if (playerSanity != null && playerSanity.sanity <= 45f)
            {
                // La gravedad de la falla escala con el nivel de miedo
                float severity = Mathf.InverseLerp(45f, 0f, playerSanity.sanity); // 0 a 1
                
                if (Random.value < severity * 0.25f) // Probabilidad basada en el pánico
                {
                    flashlightLight.intensity = Random.Range(0.05f, effectiveBase * 0.3f);
                    if (fillLight != null) fillLight.intensity = Random.Range(0.02f, effectiveFill * 0.35f);
                }
                else
                {
                    flashlightLight.intensity = effectiveBase;
                    if (fillLight != null) fillLight.intensity = effectiveFill;
                }
            }
            else
            {
                flashlightLight.intensity = effectiveBase;
                if (fillLight != null) fillLight.intensity = effectiveFill;
            }
        }
    }

    private float GetDifficultyDrainRate()
    {
        string diff = PlayerPrefs.GetString("SelectedDifficulty", "NORMAL").ToUpperInvariant();
        if (diff == "FACIL" || diff == "EASY") return easyDrainRate;
        if (diff == "DIFICIL" || diff == "HARD") return hardDrainRate;
        return normalDrainRate;
    }

    private void UpdateCloseWallAutoExposure()
    {
        float targetDim = 1f;
        if (flashlightLight != null && wallDimDistance > 0.5f)
        {
            Vector3 origin = flashlightLight.transform.position;
            Vector3 dir = flashlightLight.transform.forward;
            int mask = ~(1 << 8); // Ignorar la capa del jugador (Layer 8)
            RaycastHit hit;
            if (Physics.SphereCast(origin, 0.16f, dir, out hit, wallDimDistance, mask, QueryTriggerInteraction.Ignore))
            {
                float t = Mathf.Clamp01((hit.distance - 0.35f) / (wallDimDistance - 0.35f));
                // Curva cuadrática para compensar la ley de inverso cuadrado 1/d^2 de URP
                targetDim = Mathf.Lerp(wallMinIntensityFactor, 1f, t * t);
            }
        }
        currentWallDimFactor = Mathf.Lerp(currentWallDimFactor, targetDim, Time.deltaTime * 10f);
    }

    public void ToggleFlashlight()
    {
        if (flashlightLight == null) return;

        bool isTunnelsLevel = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "TunnelsMap";

        // En otros niveles no se puede encender sin batería, pero en TunnelsMap SIEMPRE puedes encenderla en modo tenue de emergencia
        if (useBattery && currentBattery <= 0f && !flashlightLight.enabled && !isTunnelsLevel)
        {
            Debug.Log("Flashlight: No hay suficiente batería.");
            return;
        }

        flashlightLight.enabled = !flashlightLight.enabled;
        if (fillLight != null) fillLight.enabled = flashlightLight.enabled;

        if (flashlightLight.enabled && currentBattery <= 0f && isTunnelsLevel)
        {
            // Al encender con 0% de batería en los túneles, arranca directamente en luz tenue de emergencia (30% de intensidad)
            flashlightLight.intensity = baseIntensity * 0.3f;
            if (fillLight != null) fillLight.intensity = 0.5f;
        }

        PlayClickSound();
    }

    private void PlayClickSound()
    {
        if (clickSound != null)
        {
            // Obtener la posición de la cámara principal para que el sonido se reproduzca directamente en los oídos del jugador
            Vector3 playPos = Camera.main != null ? Camera.main.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(clickSound, playPos, 1.0f);
        }
        else
        {
            Debug.LogWarning("[FlashlightDebug] PlayClickSound falló. clickSound es null.");
        }
    }

    private void CreateDynamicFlashlight()
    {
        // Crear un nuevo GameObject para la linterna fsica
        GameObject flashlightObj = new GameObject("Player_Flashlight");

        // Buscar la cmara principal para hacerla hija de ella
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            flashlightObj.transform.SetParent(mainCam.transform);
            // Centrarla con respecto a la cmara
            flashlightObj.transform.localPosition = new Vector3(0f, 0f, -0.05f); // Co-axial con la lente de la cámara para evitar sombras laterales // Ligeramente a la derecha y abajo
            flashlightObj.transform.localRotation = Quaternion.identity;
        }
        else
        {
            flashlightObj.transform.SetParent(transform);
            flashlightObj.transform.localPosition = new Vector3(0f, 1f, 0f);
            flashlightObj.transform.localRotation = Quaternion.identity;
            Debug.LogWarning("Flashlight: No se encontr la cmara principal. Linterna acoplada al cuerpo.");
        }

        // Agregar el componente Light y configurarlo como foco de cámara de video
        flashlightLight = flashlightObj.AddComponent<Light>();
        flashlightLight.type = LightType.Spot;
        flashlightLight.range = lightRange;           // Alcance ideal para interiores oscuros
        flashlightLight.spotAngle = spotAngle;        // Ángulo amplio que cubre todo el encuadre de la pantalla
        flashlightLight.intensity = lightIntensity;   // Brillo difuso equilibrado
        flashlightLight.shadows = LightShadows.Soft;  // Sombras suaves
        flashlightLight.shadowStrength = 0.68f;       // Evita sombras 100% negras y duras
        flashlightLight.shadowBias = 0.08f;           // Elimina el "shadow acne" (líneas/rayas oscuras en modelos)
        flashlightLight.shadowNormalBias = 0.5f;       // Suaviza contornos de sombras en superficies curvas
        flashlightLight.shadowResolution = UnityEngine.Rendering.LightShadowResolution.High; // Sombras nítidas de alta resolución
        flashlightLight.color = new Color(0.92f, 0.97f, 1f); // Blanco frío LED de cámara digital
        flashlightLight.enabled = false;              // Empieza apagada

        // Foco secundario de Point (luz de relleno ambiental para iluminar paredes cercanas)
        GameObject fillObj = new GameObject("Player_Flashlight_Fill");
        fillObj.transform.SetParent(flashlightObj.transform, false);
        fillLight = fillObj.AddComponent<Light>();
        fillLight.type = LightType.Point;
        fillLight.range = 8f;                         // Rango corto de 8 metros
        fillLight.intensity = fillLightIntensity;     // Intensidad suave
        fillLight.color = new Color(0.92f, 0.97f, 1f); // Mismo tono frío LED
        fillLight.shadows = LightShadows.None;        // Sin sombras para no impactar el rendimiento
        fillLight.enabled = false;
        
        Debug.Log("Flashlight: Foco de luz dinámico creado y configurado correctamente.");
    }

    // Metodo para recargar la bateria de la linterna (llamado al recoger pilas)
    public void Recharge(float amount)
    {
        currentBattery += amount;
        currentBattery = Mathf.Clamp(currentBattery, 0f, maxBattery);
        Debug.Log("Flashlight: Linterna recargada. Bateria actual: " + currentBattery + "%");
    }

    private void ReacoplarLinternaACamaraActual()
    {
        Debug.Log("FlashlightController: Reacoplando luz física a la nueva cámara de la escena...");
        
        // Destruir el objeto huérfano anterior si existía
        if (flashlightLight != null)
        {
            Destroy(flashlightLight.gameObject);
            flashlightLight = null;
        }

        // Buscar y destruir cualquier objeto residual del fillLight o ambient
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            Transform oldFlashlight = mainCam.transform.Find("Player_Flashlight");
            if (oldFlashlight != null) Destroy(oldFlashlight.gameObject);
        }

        // Crear la linterna de nuevo
        CreateDynamicFlashlight();
    }

    /// <summary>
    /// Recargar la batería de la linterna al 100% mediante el anuncio recompensado (AdMob).
    /// </summary>
    public void RechargeBatteryFull()
    {
        currentBattery = maxBattery;
        if (flashlightLight != null && !flashlightLight.enabled)
        {
            flashlightLight.enabled = true;
        }
        Debug.Log("[FlashlightController] Batería recargada al 100% por Anuncio Recompensado.");
    }
}

