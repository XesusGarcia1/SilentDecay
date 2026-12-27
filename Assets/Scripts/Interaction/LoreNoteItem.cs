using UnityEngine;

public class LoreNoteItem : MonoBehaviour
{
    [Header("Ajustes de Lore")]
    [Tooltip("ID único de la nota de historia")]
    public int loreId = 1;
    [Tooltip("Título del documento")]
    public string noteTitle = "Diario Envejecido";
    [TextArea(5, 12)]
    public string noteBody = "Texto de historia...";

    public float interactDistance = 4.5f;
    [Tooltip("Multiplicador sutil de tamaño visual para facilitar distinguir la nota en la oscuridad")]
    public float visualScaleMultiplier = 1.30f;

    private Transform player;
    private bool playerNear = false;
    private bool isReading = false;
    public bool IsReading => isReading;

    private Texture2D paperReadingTex;
    public static Texture2D globalPaperTexture;
    private GUIStyle contentStyle;
    private GUIStyle titleStyle;
    private GUIStyle closeStyle;
    private Light glowLight;
    private Renderer[] loreRenderers;
    private bool visualEnhanced = false;

    void Start()
    {
        FindPlayer();

        // 1. Aumentar ligeramente el tamaño y aplicar tinte envejecido con emisión cálida sutil
        ApplyEnvejecidoMaterial();

        // Configurar colisionador
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null)
        {
            box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = false;
        }

        box.center = Vector3.zero;
        box.size = new Vector3(0.45f, 0.3f, 0.45f); // Tamaño local proporcional al escalado visual de la nota
        interactDistance = 6.0f; // Aumentar distancia para interactuar cómodamente en mapas de cualquier tamaño/escala

        // Textura para la lectura (pergamino arrugado procedural)
        paperReadingTex = ProceduralPaperTexture.GetPaperTexture();
        globalPaperTexture = paperReadingTex;

        // El punto de luz ha sido removido. El usuario lo agregará manualmente en el prefab.
    }

    private void ApplyEnvejecidoMaterial()
    {
        if (!visualEnhanced)
        {
            visualEnhanced = true;
            if (visualScaleMultiplier > 1.01f)
            {
                transform.localScale = transform.localScale * visualScaleMultiplier;
            }
        }

        loreRenderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer rend in loreRenderers)
        {
            if (rend == null) continue;
            rend.enabled = true;
            if (rend.material != null)
            {
                // Tinte pergamino envejecido + emisión cálida muy sutil para distinguirse en la oscuridad
                rend.material.color = new Color(0.86f, 0.72f, 0.48f, 1.0f);
                rend.material.EnableKeyword("_EMISSION");
                if (rend.material.HasProperty("_EmissionColor"))
                {
                    rend.material.SetColor("_EmissionColor", new Color(0.36f, 0.22f, 0.08f));
                }
            }
        }
    }

    void FindPlayer()
    {
        CharacterController cc = FindObjectOfType<CharacterController>();
        if (cc != null) { player = cc.transform; return; }

        GameObject pObj = GameObject.Find("NestedParent_Unpack");
        if (pObj != null) { player = pObj.transform; return; }

        GameObject playerTagObj = GameObject.FindGameObjectWithTag("Player");
        if (playerTagObj != null) { player = playerTagObj.transform; return; }

        if (Camera.main != null) player = Camera.main.transform;
    }

    void Update()
    {
        // Hacer parpadear/pulsar la luz de guía de forma natural
        if (glowLight != null)
        {
            glowLight.intensity = (0.2f + Mathf.PingPong(Time.unscaledTime * 0.7f, 0.5f)) * Mathf.Min(2f, transform.lossyScale.x);
        }

        if (isReading)
        {
            // Prevenir cierre accidental por el mismo tap de abrir durante 0.35s
            if (Time.unscaledTime < openTime + 0.35f) return;

            // Cerrar con Escape, E, Mobile E, Tab
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E) || MobileInput.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Tab))
            {
                MobileInput.ePressedDown = false;
                CloseReading();
            }
            return;
        }

        if (player == null) FindPlayer();

        Camera cam = Camera.main;
        Vector3 eyePos = cam != null ? cam.transform.position : (player != null ? player.position + Vector3.up * 1.5f : Vector3.zero);
        float dist = Vector3.Distance(transform.position, eyePos);

        // Pulso sutil de emisión cálida cuando el jugador está cerca (<= 9m)
        if (loreRenderers != null && dist <= 9.0f)
        {
            float pulse = 0.30f + 0.18f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.1f));
            Color emitCol = new Color(pulse, pulse * 0.62f, pulse * 0.24f);
            foreach (Renderer r in loreRenderers)
            {
                if (r != null && r.material != null && r.material.HasProperty("_EmissionColor"))
                {
                    r.material.SetColor("_EmissionColor", emitCol);
                }
            }
        }

        if (dist > interactDistance)
        {
            playerNear = false;
            return;
        }

        // Mirilla de cámara con tolerancia limpia (SphereCast de 0.26m) + verificación de paredes
        bool isHitDirectly = false;
        if (cam != null)
        {
            int mask = ~LayerMask.GetMask("Player", "Ignore Raycast");
            Ray ray = new Ray(eyePos, cam.transform.forward);
            RaycastHit[] hits = Physics.SphereCastAll(ray, 0.26f, interactDistance, mask, QueryTriggerInteraction.Collide);
            foreach (RaycastHit h in hits)
            {
                if (h.transform == transform || h.transform.IsChildOf(transform) || transform.IsChildOf(h.transform))
                {
                    isHitDirectly = true;
                    break;
                }
            }

            if (isHitDirectly)
            {
                Vector3 dirToNote = (transform.position - eyePos).normalized;
                RaycastHit wallHit;
                if (Physics.Raycast(eyePos, dirToNote, out wallHit, Mathf.Max(0.1f, dist - 0.15f), mask, QueryTriggerInteraction.Ignore))
                {
                    bool isSelf = wallHit.transform == transform || wallHit.transform.IsChildOf(transform) || transform.IsChildOf(wallHit.transform);
                    if (!isSelf && wallHit.normal.y < 0.7f)
                    {
                        string hn = wallHit.collider.name.ToLower();
                        if (hn.Contains("wall") || hn.Contains("pared") || hn.Contains("door") || hn.Contains("puerta") || hn.Contains("pillar"))
                        {
                            isHitDirectly = false;
                        }
                    }
                }
            }
        }

        playerNear = isHitDirectly;
    }

    void LateUpdate()
    {
        if (playerNear && !isReading && MobileInput.GetKeyDown(KeyCode.E))
        {
            CollectAndReadLore();
        }
    }

    private float openTime = 0f;

    public static void ForceRead(int id)
    {
        LoreNoteItem[] items = FindObjectsOfType<LoreNoteItem>();
        foreach (var item in items)
        {
            if (item.loreId == id)
            {
                item.isReading = true;
                item.openTime = Time.unscaledTime;
                Time.timeScale = 0f;
                if (item.glowLight != null) item.glowLight.enabled = false;
                MobileInput.SetCursorState(false);
                item.SetPlayerControlsActive(false);
                return;
            }
        }
    }

    private void CollectAndReadLore()
    {
        openTime = Time.unscaledTime;
        MobileInput.ePressedDown = false; // Consumir tap para evitar doble activación

        // Reproducir sonido de papel en la cámara antes de pausar
        AudioClip pickupSound = Resources.Load<AudioClip>("Audio/Hospital/Nota_Grab");
        if (pickupSound != null && Camera.main != null)
        {
            AudioSource camAudio = Camera.main.GetComponent<AudioSource>();
            if (camAudio == null) camAudio = Camera.main.gameObject.AddComponent<AudioSource>();
            camAudio.ignoreListenerPause = true;
            camAudio.PlayOneShot(pickupSound);
        }

        isReading = true;
        Time.timeScale = 0f; // Pausar partida para lectura

        // Apagar la luz de guía durante la lectura a pantalla completa
        if (glowLight != null) glowLight.enabled = false;

        // Liberar cursor
        MobileInput.SetCursorState(false);

        // Desactivar controles de movimiento del jugador
        SetPlayerControlsActive(false);

        // Registrar la nota recogida en NotepadUIManager con textos traducidos
        string finalTitle = noteTitle;
        string finalBody = noteBody;
        if (LocalizationManager.Instance != null)
        {
            string keyPrefix = loreId <= 3 ? "lore_hosp" : "lore_tunn";
            int keyNum = loreId <= 3 ? loreId : loreId - 3;
            finalTitle = LocalizationManager.Instance.Get($"{keyPrefix}_title_{keyNum}");
            finalBody = LocalizationManager.Instance.Get($"{keyPrefix}_body_{keyNum}");
        }

        NotepadUIManager.RegisterLoreNote(loreId, finalTitle, finalBody);

        Monsters.Amalgam.AmalgamAIController amalgam = FindFirstObjectByType<Monsters.Amalgam.AmalgamAIController>();
        if (amalgam != null)
        {
            amalgam.NotifyNoteCollected();
        }

        // Gatillo narrativo: Primera nota de lore
        if (loreId == 1 && LocalizationManager.Instance != null)
        {
            PlayerMonologueManager.ShowDialogue(LocalizationManager.Instance.Get("monologue_lore_1"), 6.0f);
        }
        else if (loreId == 2 && LocalizationManager.Instance != null)
        {
            PlayerMonologueManager.ShowDialogue(LocalizationManager.Instance.Get("monologue_lore_2"), 6.0f);
        }
        else if (loreId == 4 && LocalizationManager.Instance != null)
        {
            PlayerMonologueManager.ShowDialogue(LocalizationManager.Instance.Get("monologue_lore_4"), 6.5f);
        }
        else if (loreId == 5 && LocalizationManager.Instance != null)
        {
            PlayerMonologueManager.ShowDialogue(LocalizationManager.Instance.Get("monologue_lore_5"), 6.0f);
        }
    }

    private void CloseReading()
    {
        isReading = false;
        Time.timeScale = 1f; // Reanudar partida

        // Re-bloquear cursor
        MobileInput.SetCursorState(true);
        SetPlayerControlsActive(true);

        Destroy(gameObject); // Desaparece del suelo
    }

    public void CloseReadingSilently()
    {
        isReading = false;
        Destroy(gameObject);
    }

    private void SetPlayerControlsActive(bool active)
    {
        GameObject p = GameObject.Find("NestedParent_Unpack");
        if (p == null) p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            var controller = p.GetComponentInChildren<StarterAssets.FirstPersonController>();
            if (controller != null) controller.enabled = active;
        }
    }

    private void OnGUI()
    {
        if (PauseMenuManager.Instance != null && PauseMenuManager.Instance.IsGamePaused)
        {
            return;
        }

        GUI.depth = 10;

        if (isReading)
        {
            DrawFullscreenReading();
            return;
        }

        // DIBUJAR MIRILLA / HUD DE INTERACCIÓN
        if (!playerNear || Time.timeScale == 0f || NotepadUIManager.IsOpen || KeypadController.AnyKeypadOpen) return;

        string interactionMsg = "[E] Examinar Registro / Diario";
        if (LocalizationManager.Instance != null)
        {
            interactionMsg = LocalizationManager.Instance.Get("interact_lore_note");
        }

        InteractionPromptUI.DrawPrompt(interactionMsg, new Color(1f, 0.58f, 0.18f));
    }

    private void DrawFullscreenReading()
    {
        // 1. Dibujar fondo oscuro traslúcido completo
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        // Aplicar escalado del usuario en tiempo real
        float hudScale = PlayerPrefs.GetFloat("HUDScale", 1.25f);
        Matrix4x4 oldMat = GUI.matrix;
        if (hudScale != 1.0f)
        {
            Vector2 pivot = new Vector2(Screen.width / 2f, Screen.height / 2f);
            GUIUtility.ScaleAroundPivot(new Vector2(hudScale, hudScale), pivot);
        }

        // 2. Rectángulo de papel pergamino centrado
        int w = Mathf.Min(600, Screen.width - 40);
        int h = Mathf.Min(560, Screen.height - 60);
        Rect paperRect = new Rect(Screen.width / 2 - w / 2, Screen.height / 2 - h / 2, w, h);

        GUI.DrawTexture(paperRect, paperReadingTex);

        // Estilos de texto para la nota
        if (contentStyle == null)
        {
            contentStyle = new GUIStyle();
            contentStyle.fontSize = 17;
            contentStyle.wordWrap = true;
            contentStyle.normal.textColor = new Color(0.12f, 0.12f, 0.12f, 1f); // Gris oscuro/Carboncillo legible
            contentStyle.alignment = TextAnchor.UpperLeft;
            contentStyle.richText = true;

            titleStyle = new GUIStyle(contentStyle);
            titleStyle.fontSize = 22;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;

            closeStyle = new GUIStyle(GUI.skin.button);
            closeStyle.fontSize = 18;
            closeStyle.fontStyle = FontStyle.Bold;
        }

        // Recuperar títulos y cuerpos traducidos para mostrar en la pantalla
        string finalTitle = noteTitle;
        string finalBody = noteBody;
        if (LocalizationManager.Instance != null)
        {
            string keyPrefix = loreId <= 3 ? "lore_hosp" : "lore_tunn";
            int keyNum = loreId <= 3 ? loreId : loreId - 3;
            finalTitle = LocalizationManager.Instance.Get($"{keyPrefix}_title_{keyNum}");
            finalBody = LocalizationManager.Instance.Get($"{keyPrefix}_body_{keyNum}");
        }

        // Margen y dibujo de texto
        GUILayout.BeginArea(new Rect(paperRect.x + 75, paperRect.y + 55, paperRect.width - 150, paperRect.height - 130));
        
        GUILayout.Label(finalTitle, titleStyle);
        GUILayout.Space(20);
        GUILayout.Label(finalBody, contentStyle);

        GUILayout.EndArea();

        // Botón inferior para cerrar la lectura (adaptado a Móvil vs PC y localizado)
        float btnW = 200f;
        float btnH = 45f;
        Rect closeBtnRect = new Rect(paperRect.x + paperRect.width / 2f - btnW / 2f, paperRect.y + paperRect.height - 70f, btnW, btnH);

        string closeWord = "Cerrar";
        if (LocalizationManager.Instance != null)
        {
            closeWord = LocalizationManager.Instance.GetIdiomaActual() switch
            {
                LocalizationManager.Idioma.ENGLISH   => "Close",
                LocalizationManager.Idioma.PORTUGUES => "Fechar",
                LocalizationManager.Idioma.РУССКИЙ   => "Закрыть",
                _                                    => "Cerrar"
            };
        }
        string closeLabel = PlatformUI.IsMobile ? closeWord : $"{closeWord} [E]";
        
        if (GUI.Button(closeBtnRect, closeLabel, closeStyle))
        {
            CloseReading();
        }

        GUI.matrix = oldMat;
    }
}
