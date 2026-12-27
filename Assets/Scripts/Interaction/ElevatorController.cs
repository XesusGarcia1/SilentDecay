using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using System.Collections;

public class ElevatorController : MonoBehaviour
{
    [Header("Ajustes del Elevador")]
    public float callTime = 30f;
    public float interactDistance = 6.5f;
    public string nextSceneName = "TunnelsMap";
    [Tooltip("Tiempo en segundos a omitir al reproducir el sonido de llamada (salta el silencio inicial)")]
    public float callSoundOffset = 1.5f;
    [Tooltip("Tiempo en segundos a omitir al reproducir el sonido de llegada (salta el silencio inicial)")]
    public float arriveSoundOffset = 3.0f;
    [Tooltip("Burlar la tarjeta de acceso para pruebas de desarrollo")]
    public bool bypassKeycard = false;
    [Tooltip("Iniciar la partida con la tarjeta de acceso en el inventario para pruebas")]
    public bool startWithKeycard = false;
    [Tooltip("Burlar la necesidad de energía eléctrica para probar el ascensor de inmediato")]
    public bool bypassPower = false;
    [Tooltip("Tiempo de espera (en segundos) antes de abrir las puertas al llegar (para dar tiempo al timbre)")]
    public float doorOpenDelay = 1.0f;

    [Header("Estado de Elevador Falso / Deshabilitado")]
    [Tooltip("Si es verdadero, este elevador estará fuera de servicio y no permitirá escapar")]
    public bool isFake = false;

    [Header("Configuración del Mapa de la Libreta")]
    [Tooltip("Mostrar el punto verde 'TÚ' en el mapa (falso por omisión según requerimiento)")]
    public bool showPlayerPositionOnMap = false;
    private static System.Collections.Generic.HashSet<Vector2Int> discoveredRooms = new System.Collections.Generic.HashSet<Vector2Int>();

    [Header("Referencias a Puertas")]
    public Transform leftDoor;
    public Transform rightDoor;
    public float doorSlideDistance = 0.45f; // Ancho exacto del marco para que NO sobresalga del elevador
    public float doorSpeed = 0.25f; // Velocidad súper pausada coincidiendo con el audio (~4s)

    [Header("Sonidos (Opcional)")]
    public AudioClip callSound;      // Al presionar el boton exterior
    public AudioClip arriveSound;    // Al llegar (Ding!)
    public AudioClip errorSound;     // Cuando no hay energia o no hay tarjeta
    public AudioClip travelSound;    // Durante el viaje

    // Estado global de la tarjeta de acceso (seteado por KeycardItem)
    public static bool hasKeycard = false;
    public static bool IsHospitalVictoryOrEscaping = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetVictoryStatic()
    {
        IsHospitalVictoryOrEscaping = false;
    }

    private void OnDestroy()
    {
        if (isEscaping || hospitalVictoryStep > 0)
        {
            IsHospitalVictoryOrEscaping = false;
        }
    }

    // Estados internos
    private float currentTimer = 0f;
    private bool isCalling = false;
    private bool isArrived = false;
    private bool isEscaping = false;
    private bool doorsOpen = false;
    private bool keycardUsed = false;
    private float doorOpenDelayTimer = 0f;
    private float currentDoorProgress = 0f; // Progreso de deslizamiento suave (0 = cerrada, 1 = abierta completa)

    private Transform playerTransform;
    private RoomLightsManager roomLightsManager;
    private PowerBox powerBox;
    private AudioSource audioSource;
    private AudioSource sfxAudioSource;

    public Transform extButtonTrans;
    public Transform intButtonTrans;
    private TextMesh extTM;
    private TextMesh intTM;
    private Light cabinLight;

    private string Loc(string key, string fallback)
    {
        return LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : fallback;
    }
    
    // Referencias a los renderers para controlar la emisión (encendido/apagado visual)
    private Renderer cabinLightRenderer;
    private Renderer extScreenRenderer;
    private Renderer intScreenRenderer;
    private bool isAudioPaused = false;
    private int activeNotepadTab = 0; // 0 = NOTAS, 1 = PLANO DEL HOSPITAL

    // Posiciones y escalas iniciales congeladas de las puertas
    private Vector3 originalLeftScale;
    private Vector3 originalRightScale;
    private Vector3 originalLeftPos;
    private Vector3 originalRightPos;
    private Vector3 slideAxis = Vector3.right;
    private bool isScaleOnX = true;
    private float doorWidth = 0.45f;

    private bool isGameEnded = false; // Estado temporal para el fin del juego
    public static int[] foundNotes => NotepadUIManager.foundNotes;
    public static bool isNotepadOpen => NotepadUIManager.IsOpen;

    // Pantalla de carga y fundido cinemático
    private float escapeFadeAlpha = 0f;
    private Texture2D fadeBlackTex;
    private bool isAsyncLoading = false;
    private float asyncProgress = 0f;
    private int hospitalVictoryStep = 0;
    private float hospitalVictoryAlpha = 0f;

    void Start()
    {
        // Encontrar referencias en la escena
        FindPlayer();

        roomLightsManager = FindObjectOfType<RoomLightsManager>();
        powerBox = FindObjectOfType<PowerBox>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        sfxAudioSource = gameObject.AddComponent<AudioSource>();
        
        // Forzar audioSource a 2D (spatialBlend = 0f) y volumen al máximo (1.0f) para que el sonido de error/acceso denegado y viaje se escuchen recios y claros
        if (audioSource != null)
        {
            audioSource.volume = 1.0f;
            audioSource.spatialBlend = 0.0f; // Sonido 2D (Estéreo directo en audífonos)
            audioSource.playOnAwake = false;
        }

        if (sfxAudioSource != null)
        {
            sfxAudioSource.volume = 1.0f;
            sfxAudioSource.spatialBlend = 0.0f; // SFX UI/feedback siempre claros
            sfxAudioSource.playOnAwake = false;
            sfxAudioSource.loop = false;
        }

        if (DevTestSettings.testModeEnableAll || DevTestSettings.startWithKeycard) startWithKeycard = true;
        if (DevTestSettings.testModeEnableAll || DevTestSettings.bypassKeycard) bypassKeycard = true;
        if (DevTestSettings.testModeEnableAll || DevTestSettings.bypassPower) bypassPower = true;

        if (startWithKeycard)
        {
            hasKeycard = true;
            keycardUsed = false;
            isArrived = false;
            doorsOpen = false;
            currentDoorProgress = 0.0f;
        }
        else if (bypassKeycard)
        {
            hasKeycard = true;
            keycardUsed = true;
            isArrived = true;
            doorsOpen = true;
            currentDoorProgress = 1.0f;
        }
        else
        {
            hasKeycard = false;
            keycardUsed = false;
            isArrived = false;
            doorsOpen = false;
            currentDoorProgress = 0.0f;
        }

        // Resolver referencias de puertas si no estan asignadas (busqueda profunda de jerarquia)
        if (leftDoor == null || rightDoor == null)
        {
            Transform[] allChildren = GetComponentsInChildren<Transform>(true);
            foreach (Transform child in allChildren)
            {
                if (child == transform) continue;
                string n = child.name.ToLower();
                if (leftDoor == null && (n.Contains("puerta") || n.Contains("door")) && (n.Contains("izq") || n.Contains("left") || n.Contains("_l") || n.EndsWith("l") || n.Contains("1")))
                {
                    leftDoor = child;
                }
                else if (rightDoor == null && (n.Contains("puerta") || n.Contains("door")) && (n.Contains("der") || n.Contains("right") || n.Contains("_r") || n.EndsWith("r") || n.Contains("2")))
                {
                    rightDoor = child;
                }
            }
        }

        // Resolver referencias de botoneras y pantallas
        extButtonTrans = transform.Find("BotoneraExterior");
        intButtonTrans = transform.Find("BotoneraInterior");

        // Resolver referencias de los textos de los pisos directamente (como hijos del ascensor)
        Transform extText = transform.Find("TextoPisoExterior");
        if (extText == null) extText = transform.Find("PantallaPisoExterior/TextoPisoExterior");
        if (extText != null)
        {
            extTM = extText.GetComponent<TextMesh>();
            if (extTM != null)
            {
                extTM.anchor = TextAnchor.MiddleCenter;
                extTM.alignment = TextAlignment.Center;
            }
        }

        Transform intText = transform.Find("TextoPisoInterior");
        if (intText == null) intText = transform.Find("BotoneraInterior/PantallaPisoInterior/TextoPisoInterior");
        if (intText != null)
        {
            intTM = intText.GetComponent<TextMesh>();
            if (intTM != null)
            {
                intTM.anchor = TextAnchor.MiddleCenter;
                intTM.alignment = TextAlignment.Center;
            }
        }

        // Buscar la luz interior de la cabina (que es hija del panel del techo) y su panel físico
        Transform lightTrans = transform.Find("PanelLuzTecho/LuzAscensor");
        if (lightTrans != null) cabinLight = lightTrans.GetComponent<Light>();
        
        Transform panelTrans = transform.Find("PanelLuzTecho");
        if (panelTrans != null) cabinLightRenderer = panelTrans.GetComponent<Renderer>();

        // Buscar pantallas indicadoras de piso para apagar su emisión verde al irse la luz
        Transform extScreenTrans = transform.Find("PantallaPisoExterior");
        if (extScreenTrans != null) extScreenRenderer = extScreenTrans.GetComponent<Renderer>();

        Transform intScreenTrans = transform.Find("BotoneraInterior/PantallaPisoInterior");
        if (intScreenTrans != null) intScreenRenderer = intScreenTrans.GetComponent<Renderer>();

        // Cargar sonidos automáticamente desde la carpeta Assets/Resources al iniciar (probando rutas organizadas y fallbacks)
        if (callSound == null) callSound = Resources.Load<AudioClip>("Audio/Tuneles/Ascensor_Llamar");
        if (callSound == null) callSound = Resources.Load<AudioClip>("Ascensor_Llamar");

        if (arriveSound == null) arriveSound = Resources.Load<AudioClip>("Audio/Tuneles/Ascensor_Llegar");
        if (arriveSound == null) arriveSound = Resources.Load<AudioClip>("Ascensor_Llegar");

        if (errorSound == null) errorSound = Resources.Load<AudioClip>("Audio/Tuneles/Ascensor_Error");
        if (errorSound == null) errorSound = Resources.Load<AudioClip>("Audio/Hospital/errorSound");
        if (errorSound == null) errorSound = Resources.Load<AudioClip>("Ascensor_Error");
        if (errorSound == null) errorSound = Resources.Load<AudioClip>("errorSound");

        if (travelSound == null) travelSound = Resources.Load<AudioClip>("Audio/Tuneles/Ascensor_Viaje");
        if (travelSound == null) travelSound = Resources.Load<AudioClip>("Ascensor_Viaje");

        // Configurar escalas y posiciones iniciales congeladas para contraccion anclada al pivote lateral exterior
        if (leftDoor != null)
        {
            originalLeftScale = leftDoor.localScale;
            originalLeftPos = leftDoor.localPosition;

            if (rightDoor != null && Mathf.Abs(rightDoor.localPosition.z - leftDoor.localPosition.z) > Mathf.Abs(rightDoor.localPosition.x - leftDoor.localPosition.x))
            {
                isScaleOnX = false;
                slideAxis = Vector3.forward;
            }

            MeshFilter mf = leftDoor.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                float meshW = isScaleOnX ? mf.sharedMesh.bounds.size.x * leftDoor.localScale.x : mf.sharedMesh.bounds.size.z * leftDoor.localScale.z;
                if (meshW > 0.1f && meshW < 1.5f) doorWidth = meshW;
            }
        }

        if (rightDoor != null)
        {
            originalRightScale = rightDoor.localScale;
            originalRightPos = rightDoor.localPosition;
        }

        currentTimer = callTime;
        for (int i = 0; i < 7; i++)
        {
            foundNotes[i] = -1;
        }
    }

    void Update()
    {
        if (isGameEnded)
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            return;
        }

        if (playerTransform == null)
        {
            FindPlayer();
        }
        if (playerTransform == null) return;

        // Comprobar estado de la energia
        bool hasPower = bypassPower || DevTestSettings.bypassPower || DevTestSettings.testModeEnableAll;
        if (!hasPower)
        {
            if (powerBox != null)
            {
                hasPower = !powerBox.isPowerOut;
            }
            else if (roomLightsManager != null)
            {
                hasPower = !roomLightsManager.powerOutage;
            }
            else
            {
                hasPower = true;
            }
        }

        // 1. Logica del temporizador de llamada
        if (isCalling && !isArrived)
        {
            if (hasPower)
            {
                currentTimer -= Time.deltaTime;

                // Conteo de pisos ascendentes desde -5 hasta 1 como si el elevador subiera de los sotanos
                float progress = (callTime - currentTimer) / callTime;
                int currentFloor = Mathf.Clamp(Mathf.FloorToInt(Mathf.Lerp(-5f, 1f, progress)), -5, 1);
                string floorStr = currentFloor.ToString();
                
                if (extTM != null) extTM.text = floorStr;
                if (intTM != null) intTM.text = floorStr;

                if (currentTimer <= 0f)
                {
                    Arrive();
                }
            }
        }

        // Control de encendido/apagado de la luz interior fisica y su brillo (emision) segun energia
        if (cabinLight != null)
        {
            cabinLight.enabled = hasPower;
        }
        
        if (cabinLightRenderer != null)
        {
            cabinLightRenderer.material.SetColor("_EmissionColor", hasPower ? Color.white * 3f : Color.black);
        }

        // Control de emision de las pantallas verdes de piso segun energia
        if (extScreenRenderer != null)
        {
            extScreenRenderer.material.SetColor("_EmissionColor", hasPower ? new Color(0f, 0.6f, 0.4f) * 2f : Color.black);
        }
        if (intScreenRenderer != null)
        {
            intScreenRenderer.material.SetColor("_EmissionColor", hasPower ? new Color(0f, 0.6f, 0.4f) * 2f : Color.black);
        }

        // Control de reproduccion de audio loops
        if (!hasPower)
        {
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Pause();
                isAudioPaused = true;
            }
        }
        else
        {
            if (isAudioPaused)
            {
                if (audioSource != null) audioSource.UnPause();
                isAudioPaused = false;
            }
        }

        // 2. Control de puertas deslizantes cinematográficas
        bool effectivePower = hasPower || bypassPower || bypassKeycard || startWithKeycard;
        if (effectivePower)
        {
            float targetProgress = 0f;
            if (isArrived && !isEscaping)
            {
                if (doorOpenDelayTimer > 0f)
                {
                    doorOpenDelayTimer -= Time.deltaTime;
                    targetProgress = 0f;
                }
                else
                {
                    targetProgress = 1f;
                    doorsOpen = true;
                }
            }
            else if (isEscaping)
            {
                targetProgress = 0f;
                doorsOpen = false;
            }

            // Animación deslizante suave y realista de elevador mecánico (desplazamiento puro sobre el eje X local)
            currentDoorProgress = Mathf.MoveTowards(currentDoorProgress, targetProgress, doorSpeed * Time.deltaTime);
            float smoothProgress = Mathf.SmoothStep(0f, 1f, currentDoorProgress);

            float slideDistance = 0.015f;
            bool fullyOpen = currentDoorProgress >= 0.95f;

            if (leftDoor != null)
            {
                leftDoor.localScale = originalLeftScale;
                float targetX = originalLeftPos.x - slideDistance;
                leftDoor.localPosition = new Vector3(Mathf.Lerp(originalLeftPos.x, targetX, smoothProgress), originalLeftPos.y, originalLeftPos.z);

                foreach (Renderer r in leftDoor.GetComponentsInChildren<Renderer>(true)) r.enabled = !fullyOpen;
                foreach (Collider c in leftDoor.GetComponentsInChildren<Collider>(true)) c.enabled = !fullyOpen;
            }

            if (rightDoor != null)
            {
                rightDoor.localScale = originalRightScale;
                float targetX = originalRightPos.x + slideDistance;
                rightDoor.localPosition = new Vector3(Mathf.Lerp(originalRightPos.x, targetX, smoothProgress), originalRightPos.y, originalRightPos.z);

                foreach (Renderer r in rightDoor.GetComponentsInChildren<Renderer>(true)) r.enabled = !fullyOpen;
                foreach (Collider c in rightDoor.GetComponentsInChildren<Collider>(true)) c.enabled = !fullyOpen;
            }
        }

        // 3. Procesar interacciones: Comprobación directa de distancia global a la cabina (radio de 3.0m)
        float worldDistToElevator = Vector3.Distance(transform.position, playerTransform.position);
        // isInside es verdadero solo si las puertas estan ABIERTAS y el jugador esta dentro.
        // Con puertas cerradas, el jugador nunca esta "dentro" aunque este a 3m.
        bool isInside = doorsOpen && worldDistToElevator <= 3.0f;

        float distToButton = interactDistance + 1f;
        if (isInside && intButtonTrans != null)
        {
            distToButton = Vector3.Distance(intButtonTrans.position, playerTransform.position);
        }
        else if (!isInside && extButtonTrans != null)
        {
            distToButton = Vector3.Distance(extButtonTrans.position, playerTransform.position);
        }
        else
        {
            distToButton = Vector3.Distance(transform.position, playerTransform.position);
        }

        if (distToButton <= interactDistance && (MobileInput.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.E)))
        {
            // Evitar que el manager ficticio intercepte la llamada si no es el elevador real
            if (transform.name.Contains("Manager") && extButtonTrans == null && intButtonTrans == null) return;

            if (isInside)
            {
                HandleInteraction(hasPower);
            }
            else
            {
                // Verificar que el jugador esté mirando hacia el elevador usando raycast
                // (misma lógica que OnGUI para que si el prompt es visible, E siempre funcione)
                Camera cam = Camera.main;
                bool canInteract = false;

                if (cam != null)
                {
                    // Opción A: Raycast impacta directamente en una parte del elevador
                    Ray ray = new Ray(cam.transform.position, cam.transform.forward);
                    RaycastHit hit;
                    if (Physics.Raycast(ray, out hit, interactDistance + 1.5f))
                    {
                        string n = hit.transform.name.ToLower();
                        bool isElevatorPart = hit.transform == transform || hit.transform.IsChildOf(transform) ||
                                              hit.transform == extButtonTrans || hit.transform == intButtonTrans ||
                                              n.Contains("elevator") || n.Contains("ascensor") || n.Contains("puerta");
                        if (isElevatorPart) canInteract = true;
                    }

                    // Opción B: Si está muy cerca (≤2.5m) y mirando vagamente hacia el elevador, permitir igualmente
                    // Esto evita que el sonido no suene cuando se está pegado a las puertas
                    if (!canInteract && worldDistToElevator <= 2.5f)
                    {
                        Transform targetFocus = extButtonTrans != null ? extButtonTrans : transform;
                        Vector3 dirToElevator = (targetFocus.position - cam.transform.position).normalized;
                        if (Vector3.Dot(cam.transform.forward, dirToElevator) >= -0.1f) // Muy permisivo al estar cerca
                            canInteract = true;
                    }
                }
                else
                {
                    // Sin cámara: permitir si está en rango de distancia
                    canInteract = true;
                }

                if (canInteract)
                {
                    HandleInteraction(hasPower);
                }
            }
        }

        // 4. Control de pantallas
        if (!hasPower)
        {
            if (extTM != null) extTM.text = "";
            if (intTM != null) intTM.text = "";
        }
        else if (!isCalling && !isEscaping)
        {
            if (extTM != null && extTM.text == "") extTM.text = "1";
            if (intTM != null && intTM.text == "") intTM.text = "1";
        }
    }

    void HandleInteraction(bool hasPower)
    {
        if (isFake)
        {
            PlaySound(errorSound);
            ShowScreenMsg(global::Loc.Get("elev_prompt_out_of_service").ToUpper(), Color.yellow);
            PlayerMonologueManager.ShowLocalized("monologue_elev_out_of_service", 4.0f);
            return;
        }

        // En modo pruebas o dev (startWithKeycard/bypassKeycard/bypassPower), habilitar la energía del elevador de inmediato
        bool effectivePower = hasPower || bypassPower || bypassKeycard || startWithKeycard;

        // Determinar si el jugador esta verdaderamente DENTRO de la cabina (solo es posible si las puertas estan abiertas)
        bool isInside = doorsOpen && Vector3.Distance(transform.position, playerTransform.position) <= 3.0f;

        if (isInside)
        {
            // Panel Interior: Solo permite descender si el ascensor ya fue llamado, llegó y abrió sus puertas
            if (!isArrived || !doorsOpen)
            {
                PlaySound(errorSound);
                ShowScreenMsg("LLAME EL ELEVADOR DESDE LA BOTONERA EXTERIOR", Color.yellow);
                return;
            }

            if (!isEscaping)
            {
                if (effectivePower)
                {
                    StartCoroutine(EscapeRoutine());
                }
                else
                {
                    PlaySound(errorSound);
                    ShowScreenMsg(global::Loc.Get("elev_prompt_no_power").ToUpper(), Color.red);
                    PlayerMonologueManager.ShowLocalized("monologue_elev_no_power", 5f);
                }
            }
        }
        else
        {
            // Panel Exterior: Intentar llamar
            if (!keycardUsed && !bypassKeycard)
            {
                if (hasKeycard)
                {
                    keycardUsed = true;
                    PlaySound(callSound);
                    
                    // Iniciar llamada automáticamente al insertar la tarjeta
                    if (effectivePower)
                    {
                        isCalling = true;
                        currentTimer = (startWithKeycard || bypassKeycard) ? 5.0f : callTime;
                        ShowScreenMsg("TARJETA ACEPTADA. LLAMANDO ELEVADOR...", Color.green);
                        Debug.Log("Elevator: Llamada iniciada automáticamente por tarjeta. Temporizador: " + currentTimer + "s");
                    }
                    else
                    {
                        ShowScreenMsg(global::Loc.Get("elev_prompt_no_power").ToUpper(), Color.yellow);
                        PlayerMonologueManager.ShowLocalized("monologue_elev_card_no_power", 4.5f);
                    }
                }
                else
                {
                    PlaySound(errorSound);
                    ShowScreenMsg(global::Loc.Get("elev_prompt_requires_keycard").ToUpper(), Color.yellow);
                    PlayerMonologueManager.ShowLocalized("monologue_elev_need_card", 5f);
                }
            }
            else if (!isCalling && !isArrived)
            {
                if (effectivePower)
                {
                    isCalling = true;
                    currentTimer = (startWithKeycard || bypassKeycard) ? 5.0f : callTime;
                    PlaySound(callSound);
                    ShowScreenMsg("LLAMANDO ELEVADOR...", Color.cyan);
                    Debug.Log("Elevator: Llamada iniciada. Temporizador: " + currentTimer + "s");
                }
                else
                {
                    PlaySound(errorSound);
                    ShowScreenMsg("BOTONERA SIN ENERGIA. REPARE CAJA DE PODER.", Color.red);
                }
            }
        }
    }

    void Arrive()
    {
        isArrived = true;
        isCalling = false; // Detener el estado de llamada al llegar
        
        // Forzar a mostrar el número 1 inmediatamente al llegar
        if (extTM != null) extTM.text = "1";
        if (intTM != null) intTM.text = "1";

        // Iniciar el temporizador de retraso de apertura de puertas
        doorOpenDelayTimer = doorOpenDelay;

        PlaySound(arriveSound);
        ShowScreenMsg("ELEVADOR EN PLANTA. PUERTAS ABIERTAS.", Color.green);
        Debug.Log("Elevator: Llegado a planta.");
    }

    void PlaySound(AudioClip clip)
    {
        if (clip == null) return;

        // Los sonidos cortos de feedback deben vivir aparte del audio de viaje/estado.
        if (clip == errorSound)
        {
            if (sfxAudioSource != null)
            {
                sfxAudioSource.Stop();
                sfxAudioSource.PlayOneShot(clip, 1.0f);
                return;
            }
        }

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.clip = clip;
            if (clip == callSound)
            {
                // Saltar el silencio inicial configurado
                audioSource.time = Mathf.Clamp(callSoundOffset, 0f, clip.length - 0.1f);
            }
            else if (clip == arriveSound)
            {
                // Saltar el silencio inicial configurado en el sonido de llegada
                audioSource.time = Mathf.Clamp(arriveSoundOffset, 0f, clip.length - 0.1f);
            }
            else
            {
                audioSource.time = 0f;
            }
            audioSource.Play();
        }
    }

    void ShowScreenMsg(string msg, Color col)
    {
        if (powerBox != null)
        {
            powerBox.ShowMessage(msg, col, 3f);
        }
    }

    private IEnumerator EscapeRoutine()
    {
        isEscaping = true;
        IsHospitalVictoryOrEscaping = true;
        Debug.Log("Elevator: Escape iniciado. Cerrando puertas...");
        string msg = Loc("elev_descending", "DESCENDIENDO AL SÓTANO...");
        ShowScreenMsg(msg, Color.cyan);

        // Cambiar la pantalla indicadora a una flecha de descenso ("v")
        if (extTM != null) extTM.text = "v";
        if (intTM != null) intTM.text = "v";

        // 1. Esperar a que se cierren las puertas (1.5 segundos)
        yield return new WaitForSeconds(1.5f);

        // Reproducir sonido de viaje/motor
        if (travelSound != null)
        {
            audioSource.clip = travelSound;
            audioSource.loop = true;
            audioSource.Play();
        }

        // 2. Desactivar controles de movimiento del jugador
        var controller = playerTransform.GetComponent<StarterAssets.FirstPersonController>();
        if (controller != null) controller.enabled = false;

        // 3. Efecto de sacudida y caída cinemática (4 segundos)
        float elapsed = 0f;
        float duration = 4.0f;
        Vector3 originalCameraLocalPos = Camera.main.transform.localPosition;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            
            // Simular conteo regresivo de pisos (1 a -5) durante el descenso
            float pct = elapsed / duration;
            int currentFloor = Mathf.Clamp(Mathf.FloorToInt(Mathf.Lerp(1f, -5f, pct)), -5, 1);
            string floorStr = currentFloor == -5 ? "S" : currentFloor.ToString();
            
            if (extTM != null) extTM.text = floorStr;
            if (intTM != null) intTM.text = floorStr;

            // Simular temblor
            float xOffset = Random.Range(-0.04f, 0.04f);
            float yOffset = Random.Range(-0.04f, 0.04f);
            Camera.main.transform.localPosition = originalCameraLocalPos + new Vector3(xOffset, yOffset, 0f);

            // Fundir a negro progresivamente durante la segunda mitad del viaje (de 2.0s a 4.0s)
            if (elapsed > 2.0f)
            {
                escapeFadeAlpha = Mathf.Clamp01((elapsed - 2.0f) / 2.0f);
            }

            yield return null;
        }

        Camera.main.transform.localPosition = originalCameraLocalPos;
        escapeFadeAlpha = 1f;

        Time.timeScale = 0f;
        MobileInput.SetCursorState(false);

        // Guardar progreso: Nivel 1 completado, desbloquea Nivel 2 (Túneles) si no es versión Demo
        if (!DevTestSettings.isDemoBuild)
        {
            SaveManager.MarkHospitalCompleted();
            Debug.Log("[ElevatorController] 🏆 ¡Nivel 1 (Hospital) completado! Nivel 2 (Túneles) desbloqueado.");
        }
        else
        {
            Debug.Log("[ElevatorController] 🏆 ¡Versión Demo completada exitosamente! Mostrando agradecimiento.");
        }

        // Secuencia cinemática de victoria
        hospitalVictoryStep = 1;
        yield return StartCoroutine(FadeHospitalVictoryStep(4.2f));

        hospitalVictoryStep = 2;
        yield return StartCoroutine(FadeHospitalVictoryStep(4.5f));

        Time.timeScale = 1f;
        if (SilentDecay.Core.AdManager.Instance != null)
        {
            SilentDecay.Core.AdManager.Instance.ShowInterstitialTransition(() =>
            {
                SceneManager.LoadScene("MainMenu");
            });
        }
        else
        {
            SceneManager.LoadScene("MainMenu");
        }
    }

    private IEnumerator FadeHospitalVictoryStep(float displayTime)
    {
        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            hospitalVictoryAlpha = Mathf.Clamp01(t / 0.6f);
            yield return null;
        }
        hospitalVictoryAlpha = 1f;

        yield return new WaitForSecondsRealtime(displayTime);

        t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            hospitalVictoryAlpha = Mathf.Clamp01(1f - (t / 0.6f));
            yield return null;
        }
        hospitalVictoryAlpha = 0f;
    }

    public static void RegisterNote(int pos, int val)
    {
        if (pos >= 1 && pos <= 7)
        {
            foundNotes[pos - 1] = val;
            Debug.Log($"ElevatorController: Registrada nota. Posicion {pos} = {val}");
        }
    }


    void FindPlayer()
    {
        // 1. Buscar por componente CharacterController (objeto del jugador real en movimiento)
        CharacterController cc = FindObjectOfType<CharacterController>();
        if (cc != null)
        {
            playerTransform = cc.transform;
            return;
        }

        // 2. Buscar por nombre real
        GameObject pObj = GameObject.Find("NestedParent_Unpack");
        if (pObj != null)
        {
            playerTransform = pObj.transform;
            return;
        }

        // 3. Fallback a tag Player
        GameObject playerTagObj = GameObject.FindGameObjectWithTag("Player");
        if (playerTagObj != null)
        {
            playerTransform = playerTagObj.transform;
            return;
        }

        // 4. Fallback por nombre común
        GameObject pm = GameObject.Find("PlayerMale");
        if (pm != null)
        {
            playerTransform = pm.transform;
            return;
        }
        GameObject pf = GameObject.Find("PlayerFemale");
        if (pf != null)
        {
            playerTransform = pf.transform;
            return;
        }
    }

    public void ToggleNotepad()
    {
        if (NotepadUIManager.Instance != null)
        {
            NotepadUIManager.Instance.ToggleNotepad();
        }
    }

    void OnGUI()
    {
        if (isEscaping || hospitalVictoryStep > 0)
        {
            IsHospitalVictoryOrEscaping = true;
        }

        // PANTALLA DE VICTORIA Y CIERRE DE NIVEL 1 (HOSPITAL)
        if (hospitalVictoryStep > 0)
        {
            GUI.depth = -250;
            if (fadeBlackTex == null)
            {
                fadeBlackTex = new Texture2D(2, 2);
                Color c = Color.black;
                fadeBlackTex.SetPixel(0, 0, c);
                fadeBlackTex.SetPixel(0, 1, c);
                fadeBlackTex.SetPixel(1, 0, c);
                fadeBlackTex.SetPixel(1, 1, c);
                fadeBlackTex.Apply();
            }

            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), fadeBlackTex);

            GUI.color = new Color(1f, 1f, 1f, hospitalVictoryAlpha);

            bool isEn = LocalizationManager.Instance != null && LocalizationManager.Instance.GetIdiomaActual() == LocalizationManager.Idioma.ENGLISH;
            bool isPt = LocalizationManager.Instance != null && LocalizationManager.Instance.GetIdiomaActual() == LocalizationManager.Idioma.PORTUGUES;
            bool isRu = LocalizationManager.Instance != null && LocalizationManager.Instance.GetIdiomaActual() == LocalizationManager.Idioma.РУССКИЙ;

            float sWidth = Screen.width;
            float sHeight = Screen.height;

            if (hospitalVictoryStep == 1)
            {
                GUIStyle titleSt = new GUIStyle(GUI.skin.label);
                titleSt.alignment = TextAnchor.MiddleCenter;
                titleSt.fontStyle = FontStyle.Bold;
                titleSt.fontSize = Mathf.RoundToInt(sHeight * 0.055f);
                titleSt.normal.textColor = Color.white;

                GUIStyle subSt = new GUIStyle(GUI.skin.label);
                subSt.alignment = TextAnchor.MiddleCenter;
                subSt.fontStyle = FontStyle.Bold;
                subSt.fontSize = Mathf.RoundToInt(sHeight * 0.035f);
                subSt.normal.textColor = new Color(0.3f, 0.95f, 0.4f);

                string winTitle;
                string unlockSub;

                if (DevTestSettings.isDemoBuild)
                {
                    winTitle = isEn ? "DEMO COMPLETED!" : (isPt ? "DEMO CONCLUÍDA!" : (isRu ? "ДЕМО-ВЕРСИЯ ПРОЙДЕНА!" : "¡DEMO COMPLETADA!"));
                    unlockSub = isEn 
                        ? "THANK YOU FOR PLAYING SILENT DECAY DEMO!\nGET THE FULL GAME TO UNLOCK CHAPTERS 2 & 3" 
                        : (isPt ? "OBRIGADO POR JOGAR A DEMO DE SILENT DECAY!\nADQUIRA A VERSÃO COMPLETA PARA OS CAPÍTULOS 2 E 3" 
                        : (isRu ? "СПАСИБО ЗА ИГРУ В ДЕМО SILENT DECAY!\nПОЛУЧИТЕ ПОЛНУЮ ВЕРСИЮ ДЛЯ ГЛАВ 2 И 3" 
                        : "¡GRACIAS POR JUGAR LA DEMO DE SILENT DECAY!\nADQUIERE LA VERSIÓN COMPLETA PARA CONTINUAR EN LOS CAPÍTULOS 2 Y 3"));
                }
                else
                {
                    winTitle = isEn ? "LEVEL 1: HOSPITAL COMPLETED!" : (isPt ? "NÍVEL 1: HOSPITAL CONCLUÍDO!" : (isRu ? "УРОВЕНЬ 1: БОЛЬНИЦА ПРОЙДЕНА!" : "¡NIVEL 1: HOSPITAL COMPLETADO!"));
                    unlockSub = isEn ? "LEVEL 2: FLOODED TUNNELS UNLOCKED" : (isPt ? "NÍVEL 2: TÚNEIS INUNDADOS DESBLOQUEADO" : (isRu ? "УРОВЕНЬ 2: ТОННЕЛИ РАЗБЛОКИРОВАНЫ" : "¡NIVEL 2: TÚNELES INUNDADOS DESBLOQUEADO!"));
                }

                GUI.Label(new Rect(0, sHeight * 0.35f, sWidth, sHeight * 0.10f), winTitle, titleSt);
                GUI.Label(new Rect(0, sHeight * 0.48f, sWidth, sHeight * 0.14f), unlockSub, subSt);
            }
            else if (hospitalVictoryStep == 2)
            {
                GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
                headerStyle.alignment = TextAnchor.MiddleCenter;
                headerStyle.fontStyle = FontStyle.Bold;
                headerStyle.fontSize = Mathf.RoundToInt(sHeight * 0.045f);
                headerStyle.normal.textColor = new Color(0.9f, 0.9f, 0.95f);

                string devTitle = isEn ? "FOLLOW DEVELOPMENT & UPDATES AT:" : (isPt ? "SIGA O DESENVOLVIMENTO EM:" : (isRu ? "СЛЕДИТЕ ЗА РАЗРАБОТКОЙ И НОВОСТЯМИ:" : "SIGUE EL DESARROLLO Y NOVEDADES EN:"));
                GUI.Label(new Rect(0f, sHeight * 0.18f, sWidth, sHeight * 0.1f), devTitle, headerStyle);

                // Tarjeta de redes sociales
                GUIStyle cardStyle = new GUIStyle(GUI.skin.label);
                cardStyle.alignment = TextAnchor.MiddleCenter;
                cardStyle.fontStyle = FontStyle.Bold;
                cardStyle.fontSize = Mathf.RoundToInt(sHeight * 0.035f);
                cardStyle.normal.textColor = Color.white;

                string socialText = "INSTAGRAM: @lxesusgarcial\n\n" +
                                    "FACEBOOK: lXesusGarcial\n\n" +
                                    "YOUTUBE: @Xesus_Garcia";

                GUI.Label(new Rect(sWidth * 0.1f, sHeight * 0.35f, sWidth * 0.8f, sHeight * 0.45f), socialText, cardStyle);
            }

            GUI.color = Color.white;
            return;
        }

        // Fundido a negro si el ascensor está descendiendo
        if (isEscaping && escapeFadeAlpha > 0f)
        {
            if (fadeBlackTex == null)
            {
                fadeBlackTex = new Texture2D(2, 2);
                Color c = Color.black;
                fadeBlackTex.SetPixel(0, 0, c);
                fadeBlackTex.SetPixel(0, 1, c);
                fadeBlackTex.SetPixel(1, 0, c);
                fadeBlackTex.SetPixel(1, 1, c);
                fadeBlackTex.Apply();
            }

            GUI.color = new Color(0f, 0f, 0f, escapeFadeAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), fadeBlackTex);
            GUI.color = Color.white;
            return;
        }

        // Ocultar si estamos en modo menú
        ModularHospital.ModularHospitalGenerator generator = FindObjectOfType<ModularHospital.ModularHospitalGenerator>();
        if (generator != null && generator.isMenuMode) return;

        if (isGameEnded)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUIStyle titleStyle = new GUIStyle();
            titleStyle.fontSize = 32;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.normal.textColor = new Color(0.9f, 0.1f, 0.1f);

            GUIStyle subStyle = new GUIStyle();
            subStyle.fontSize = 20;
            subStyle.alignment = TextAnchor.MiddleCenter;
            subStyle.normal.textColor = Color.gray;

            GUIStyle promptStyle = new GUIStyle();
            promptStyle.fontSize = 18;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.fontStyle = FontStyle.Italic;
            promptStyle.normal.textColor = new Color(0.3f, 0.75f, 1f);

            GUI.Label(new Rect(0, Screen.height / 2 - 80, Screen.width, 50), global::Loc.Get("elev_end_title"), titleStyle);
            GUI.Label(new Rect(0, Screen.height / 2 - 10, Screen.width, 40), global::Loc.Get("elev_end_subtitle"), subStyle);
            GUI.Label(new Rect(0, Screen.height / 2 + 50, Screen.width, 30), global::Loc.Get("elev_end_prompt"), promptStyle);
            return;
        }

        if (playerTransform == null || isEscaping) return;

        // isInside solo es verdadero si las puertas estan ABIERTAS y el jugador esta dentro de la cabina.
        // Si las puertas están cerradas, aunque esté a 3m, NO está "dentro".
        bool isInside = doorsOpen && Vector3.Distance(transform.position, playerTransform.position) <= 3.0f;

        float dist = interactDistance + 1f;
        if (isInside && intButtonTrans != null)
        {
            dist = Vector3.Distance(intButtonTrans.position, playerTransform.position);
        }
        else if (!isInside && extButtonTrans != null)
        {
            dist = Vector3.Distance(extButtonTrans.position, playerTransform.position);
        }
        else
        {
            dist = Vector3.Distance(transform.position, playerTransform.position);
        }

        if (dist > interactDistance) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        if (!isInside)
        {
            // 1. Verificar que el jugador esté mirando DE FRENTE hacia las puertas o botón del elevador si está afuera
            Transform targetFocus = extButtonTrans != null ? extButtonTrans : transform;
            Vector3 dirToElevator = (targetFocus.position - cam.transform.position).normalized;
            float faceDot = Vector3.Dot(cam.transform.forward, dirToElevator);

            if (faceDot < 0.35f) return; // NUNCA MOSTRAR SI EL JUGADOR ESTÁ DE ESPALDAS AFUERA

            // 2. Verificar que la mirilla central impacte directamente sobre el botón, puertas o cabina (NUNCA EN PAREDES)
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            bool lookingAtElevator = false;

            if (Physics.Raycast(ray, out hit, interactDistance + 1.2f))
            {
                string n = hit.transform.name.ToLower();
                bool isElevatorPart = hit.transform == transform || hit.transform.IsChildOf(transform) ||
                                      hit.transform == extButtonTrans || hit.transform == intButtonTrans ||
                                      n.Contains("elevator") || n.Contains("ascensor");

                if (isElevatorPart)
                {
                    lookingAtElevator = true;
                }
            }

            if (!lookingAtElevator) return;
        }

        string promptText = "";
        Color textColor = Color.white;

        bool hasPower = roomLightsManager == null || !roomLightsManager.powerOutage;

        if (isFake)
        {
            promptText = global::Loc.Get("elev_prompt_out_of_service");
            textColor = new Color(0.9f, 0.45f, 0.1f);
        }
        else if (isInside)
        {
            if (!isEscaping)
            {
                promptText = hasPower 
                    ? Loc("elev_prompt_start", "[E]  Iniciar Descenso al Sotano") 
                    : Loc("elev_prompt_no_power", "Elevador sin Energia (Repare Fusibles)");
                textColor = hasPower ? Color.green : Color.red;
            }
        }
        else
        {
            if (!keycardUsed && !bypassKeycard)
            {
                promptText = hasKeycard 
                    ? Loc("elev_prompt_insert_keycard", "[E]  Insertar Tarjeta del Director") 
                    : Loc("elev_prompt_requires_keycard", "Panel Cerrado (Requiere Tarjeta de Acceso)");
                textColor = hasKeycard ? new Color(0.3f, 0.75f, 1f) : Color.yellow;
            }
            else if (!isCalling && !isArrived)
            {
                promptText = hasPower 
                    ? Loc("elev_prompt_call", "[E]  Llamar al Elevador") 
                    : Loc("elev_prompt_no_power", "Botonera sin Energia (Repare Fusibles)");
                textColor = hasPower ? Color.cyan : Color.red;
            }
            else if (isCalling && !isArrived)
            {
                int remaining = Mathf.CeilToInt(currentTimer);
                promptText = hasPower 
                    ? (LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat("elev_prompt_calling", remaining) : "Elevador descendiendo... (" + remaining + "s)") 
                    : Loc("elev_prompt_call_suspended", "Llamada Suspendida (Sin Energia)");
                textColor = hasPower ? Color.cyan : Color.red;
            }
        }

        if (string.IsNullOrEmpty(promptText)) return;

        bool canInteractPrompt = !isFake && !isCalling &&
            ((isInside && hasPower) ||
             (!isInside && ((!keycardUsed && !bypassKeycard && hasKeycard) || ((keycardUsed || bypassKeycard) && !isArrived && hasPower))));

        InteractionPromptUI.DrawPrompt(promptText, textColor, showActionBadge: canInteractPrompt, yOffsetFromBottom: 140f);
    }
}

