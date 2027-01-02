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
    [Tooltip("Si está activo (Nota #41 del Bosque), la nota no desaparece y se deteriora/corrompe en cada vuelta.")]
    public bool persistAcrossForestLoops = false;

    private Transform player;
    private bool playerNear = false;
    private bool isReading = false;
    private bool registeredInNotepad = false;
    public bool IsReading => isReading;

    private Texture2D paperReadingTex;
    private Texture2D bloodOverlayTex;
    public static Texture2D globalPaperTexture;
    private GUIStyle contentStyle;
    private GUIStyle titleStyle;
    private GUIStyle closeStyle;
    private Light glowLight;
    private Renderer[] loreRenderers;
    private bool visualEnhanced = false;

    void Start()
    {
        if (loreId == 41) persistAcrossForestLoops = true;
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

        Texture2D fallbackPaperTex = null;
        loreRenderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer rend in loreRenderers)
        {
            if (rend == null) continue;
            rend.enabled = true;
            if (rend.material != null)
            {
                Material mat = rend.material;
                bool hasTex = (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null) || mat.mainTexture != null;
                if (!hasTex)
                {
                    if (fallbackPaperTex == null)
                        fallbackPaperTex = Resources.Load<Texture2D>("Texturas/UI/note_paper_blood");
                    if (fallbackPaperTex != null)
                    {
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", fallbackPaperTex);
                        mat.mainTexture = fallbackPaperTex;
                        hasTex = true;
                    }
                }

                // Tinte pergamino envejecido + emisión suave (sin lavar el dibujo/manchas si tiene textura)
                Color tint = hasTex ? new Color(0.95f, 0.90f, 0.80f, 1.0f) : new Color(0.86f, 0.72f, 0.48f, 1.0f);
                mat.color = tint;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", hasTex ? new Color(0.11f, 0.08f, 0.04f) : new Color(0.36f, 0.22f, 0.08f));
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

        // Pulso sutil de emisión cálida cuando el jugador está cerca (<= 9m) sin lavar la textura del papel
        if (loreRenderers != null && dist <= 9.0f)
        {
            int stage = GetForestCorruptionStage();
            float corr01 = Mathf.Clamp01(stage / 5f);
            float pulse = 0.09f + 0.08f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.1f));
            Color emitCol = Color.Lerp(
                new Color(pulse, pulse * 0.72f, pulse * 0.36f),
                new Color(pulse * 1.45f, pulse * 0.20f, pulse * 0.16f),
                corr01
            );
            Color physTint = Color.Lerp(new Color(0.95f, 0.90f, 0.80f, 1f), new Color(0.56f, 0.34f, 0.30f, 1f), corr01);
            foreach (Renderer r in loreRenderers)
            {
                if (r != null && r.material != null)
                {
                    if (stage > 0)
                    {
                        r.material.color = physTint;
                        if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", physTint);
                    }
                    if (r.material.HasProperty("_EmissionColor"))
                    {
                        r.material.SetColor("_EmissionColor", emitCol);
                    }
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
                        if (hn.Contains("wall") || hn.Contains("pared") || hn.Contains("door") || hn.Contains("puerta") || hn.Contains("pillar") || hn.Contains("outpost"))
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

        // Registrar la nota recogida en NotepadUIManager (las hojas malditas persistentes del Bosque NO se guardan en el cuaderno)
        GetLocalizedTitleAndBody(out string finalTitle, out string finalBody);
        if (!persistAcrossForestLoops && !registeredInNotepad)
        {
            registeredInNotepad = true;
            NotepadUIManager.RegisterLoreNote(loreId, finalTitle, finalBody);
        }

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

        if (persistAcrossForestLoops)
        {
            // En vueltas altas (>= 3), soltar un susurro escalofriante de El Velado al soltar la hoja corrompida
            if (GetForestCorruptionStage() >= 3 && Monsters.ElVelado.ElVeladoAIController.Instance != null)
            {
                AudioClip w = Monsters.ElVelado.ElVeladoAIController.Instance.stalkWhisperClip;
                if (w != null && Camera.main != null)
                {
                    AudioSource.PlayClipAtPoint(w, Camera.main.transform.position - Camera.main.transform.forward * 2.2f, 0.75f);
                }
            }
            return; // La nota permanece en la banca del refugio para corromperse más en cada vuelta
        }

        Destroy(gameObject); // Desaparece del suelo en notas normales
    }

    public void CloseReadingSilently()
    {
        isReading = false;
        if (persistAcrossForestLoops) return;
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
        int corruptStage = GetForestCorruptionStage();
        float unscaled = Time.unscaledTime;

        // 1. Dibujar fondo oscuro traslúcido completo (más opresivo conforme se corrompe la nota)
        GUI.color = new Color(corruptStage >= 4 ? 0.06f : 0f, 0f, 0f, Mathf.Lerp(0.75f, 0.86f, Mathf.Clamp01(corruptStage / 4f)));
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

        // 2. Rectángulo de papel pergamino centrado (con ligero temblor progresivo en vueltas altas)
        int w = Mathf.Min(600, Screen.width - 40);
        int h = Mathf.Min(560, Screen.height - 60);
        float shakeAmp = corruptStage >= 4 ? 2.4f : (corruptStage == 3 ? 1.4f : (corruptStage == 2 ? 0.7f : 0f));
        float jitterX = shakeAmp > 0f ? (Mathf.PerlinNoise(unscaled * 19f, 1.3f) - 0.5f) * 2f * shakeAmp : 0f;
        float jitterY = shakeAmp > 0f ? (Mathf.PerlinNoise(3.7f, unscaled * 19f) - 0.5f) * 2f * shakeAmp : 0f;
        Rect paperRect = new Rect(Screen.width / 2 - w / 2 + jitterX, Screen.height / 2 - h / 2 + jitterY, w, h);

        // Tinte de deterioro del papel (Vuelta 1 limpio -> Vuelta 5+ oscuro, húmedo y manchado)
        Color paperTint = corruptStage switch
        {
            0 => Color.white,
            1 => new Color(0.86f, 0.82f, 0.74f, 1f),
            2 => new Color(0.75f, 0.69f, 0.60f, 1f),
            3 => new Color(0.63f, 0.55f, 0.49f, 1f),
            _ => new Color(0.54f, 0.44f, 0.41f, 1f)
        };
        GUI.color = paperTint;
        GUI.DrawTexture(paperRect, paperReadingTex);

        // Superposición progresiva de manchas de sangre/humedad (note_paper_blood) desde la Vuelta 2
        if (corruptStage >= 1)
        {
            if (bloodOverlayTex == null)
                bloodOverlayTex = Resources.Load<Texture2D>("Texturas/UI/note_paper_blood");
            if (bloodOverlayTex != null)
            {
                float bloodAlpha = corruptStage switch
                {
                    1 => 0.16f,
                    2 => 0.34f,
                    3 => 0.56f,
                    _ => 0.74f
                };
                GUI.color = new Color(0.85f, 0.72f, 0.68f, bloodAlpha);
                GUI.DrawTexture(paperRect, bloodOverlayTex);
            }

            // Viñeta de bordes quemados/oscuros en vueltas 3+
            if (corruptStage >= 2)
            {
                float borderAlpha = Mathf.Clamp01(0.14f + corruptStage * 0.08f);
                GUI.color = new Color(0.05f, 0.02f, 0.02f, borderAlpha);
                GUI.DrawTexture(new Rect(paperRect.x, paperRect.y, paperRect.width, 26f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(paperRect.x, paperRect.yMax - 26f, paperRect.width, 26f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(paperRect.x, paperRect.y, 22f, paperRect.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(paperRect.xMax - 22f, paperRect.y, 22f, paperRect.height), Texture2D.whiteTexture);
            }
        }
        GUI.color = Color.white;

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
            titleStyle.richText = true;

            closeStyle = new GUIStyle(GUI.skin.button);
            closeStyle.fontSize = 18;
            closeStyle.fontStyle = FontStyle.Bold;
        }

        // Recuperar títulos y cuerpos traducidos y aplicar corrupción progresiva en vivo (solo efectos visuales)
        GetLocalizedTitleAndBody(out string finalTitle, out string finalBody);
        if (corruptStage >= 1)
        {
            int timeBucket = Mathf.FloorToInt(unscaled * (corruptStage >= 4 ? 7.5f : (corruptStage == 3 ? 4.5f : 2.2f)));
            finalTitle = CorruptTextVisual(finalTitle, corruptStage, timeBucket, isTitle: true);
            finalBody  = CorruptTextVisual(finalBody,  corruptStage, timeBucket + 97, isTitle: false);
        }

        // Margen y dibujo de texto
        GUILayout.BeginArea(new Rect(paperRect.x + 75, paperRect.y + 55, paperRect.width - 150, paperRect.height - 130));
        
        GUILayout.Label(finalTitle, titleStyle);
        GUILayout.Space(20);
        GUILayout.Label(finalBody, contentStyle);

        GUILayout.EndArea();

        // Rayones oscuros/rojos, tachadura sobre el título y bandas de estática VHS en vueltas 4–6+
        if (corruptStage >= 3)
        {
            // Tachadura sangrienta sobre el título en corrupción máxima
            if (corruptStage >= 4)
            {
                float pulseRed = 0.55f + 0.25f * Mathf.Sin(unscaled * 5.5f);
                GUI.color = new Color(0.55f, 0.04f, 0.04f, pulseRed);
                GUI.DrawTexture(new Rect(paperRect.x + 85f, paperRect.y + 72f, paperRect.width - 170f, 3f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(paperRect.x + 115f, paperRect.y + 78f, paperRect.width - 230f, 2f), Texture2D.whiteTexture);
            }

            // Líneas horizontales finas de estática VHS cruzando la hoja en tiempo real
            int bands = corruptStage >= 4 ? 4 : 2;
            for (int i = 0; i < bands; i++)
            {
                float ny = Mathf.Repeat(unscaled * (0.28f + i * 0.17f) + i * 0.31f, 1f);
                float by = paperRect.y + ny * (paperRect.height - 14f);
                float bh = (i % 2 == 0) ? 2.5f : 5.0f;
                GUI.color = (i == 0 && corruptStage >= 4)
                    ? new Color(0.55f, 0.08f, 0.08f, 0.22f)
                    : new Color(0.08f, 0.08f, 0.08f, 0.18f);
                GUI.DrawTexture(new Rect(paperRect.x + 12f, by, paperRect.width - 24f, bh), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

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

    private void GetLocalizedTitleAndBody(out string finalTitle, out string finalBody)
    {
        finalTitle = noteTitle;
        finalBody = noteBody;
        if (LocalizationManager.Instance == null) return;

        string titleKey;
        string bodyKey;
        if (loreId >= 41)
        {
            int forestNum = loreId - 40;
            titleKey = $"forest_lore{forestNum}_title";
            bodyKey  = $"forest_lore{forestNum}_body";
        }
        else if (loreId <= 3)
        {
            titleKey = $"lore_hosp_title_{loreId}";
            bodyKey  = $"lore_hosp_body_{loreId}";
        }
        else
        {
            int tunnNum = loreId - 3;
            titleKey = $"lore_tunn_title_{tunnNum}";
            bodyKey  = $"lore_tunn_body_{tunnNum}";
        }

        string locTitle = LocalizationManager.Instance.Get(titleKey);
        string locBody  = LocalizationManager.Instance.Get(bodyKey);

        if (!string.IsNullOrEmpty(locTitle) && !locTitle.StartsWith("["))
            finalTitle = locTitle;
        if (!string.IsNullOrEmpty(locBody) && !locBody.StartsWith("["))
            finalBody = locBody;
    }

    private int GetForestCorruptionStage()
    {
        if (!persistAcrossForestLoops) return 0;
        if (SilentDecay.Forest.ForestLoopGameLogic.Instance == null) return 0;
        return Mathf.Max(0, SilentDecay.Forest.ForestLoopGameLogic.Instance.CurrentStage);
    }

    /// <summary>
    /// Aplica efectos visuales progresivos de corrupción sobre el texto traducido (sin alterar el significado base):
    /// palabras teñidas en tinta sangre seca y letras que mutan/parpadean en tiempo real conforme sube el bucle.
    /// </summary>
    private static string CorruptTextVisual(string source, int stage, int timeBucket, bool isTitle)
    {
        if (string.IsNullOrEmpty(source) || stage <= 0) return source;

        float glitchChance = stage switch
        {
            1 => 0.015f,
            2 => 0.045f,
            3 => 0.10f,
            _ => 0.17f
        };
        float redWordChance = stage switch
        {
            1 => 0.03f,
            2 => 0.10f,
            3 => 0.20f,
            _ => 0.34f
        };

        const string glitchChars = "ØΔ#?3$%¥§/|";
        System.Text.StringBuilder sb = new System.Text.StringBuilder(source.Length + 128);
        string[] lines = source.Split('\n');

        for (int li = 0; li < lines.Length; li++)
        {
            if (li > 0) sb.Append('\n');
            string[] words = lines[li].Split(' ');
            for (int wi = 0; wi < words.Length; wi++)
            {
                if (wi > 0) sb.Append(' ');
                string word = words[wi];
                if (word.Length == 0) continue;

                // Semilla estable por palabra + variación temporal en etapas avanzadas
                int wordHash = (li * 73856093) ^ (wi * 19349663) ^ (stage * 83492791);
                bool paintRed = (Mathf.Abs(wordHash) % 1000) < (redWordChance * 1000f);
                if (isTitle && stage >= 4) paintRed = true;

                if (paintRed)
                {
                    sb.Append(stage >= 4 ? "<color=#6E0909>" : "<color=#5A1414>");
                }

                for (int ci = 0; ci < word.Length; ci++)
                {
                    char c = word[ci];
                    if (char.IsLetterOrDigit(c))
                    {
                        int chHash = (wordHash * 31) ^ (ci * 265443576) ^ (timeBucket * 40503);
                        float roll = (Mathf.Abs(chHash) % 1000) / 1000f;
                        if (roll < glitchChance)
                        {
                            char rep = glitchChars[Mathf.Abs(chHash >> 3) % glitchChars.Length];
                            if (!paintRed && stage >= 3 && (Mathf.Abs(chHash) % 3 == 0))
                            {
                                sb.Append("<color=#7A0E0E>").Append(rep).Append("</color>");
                            }
                            else
                            {
                                sb.Append(rep);
                            }
                            continue;
                        }
                    }
                    sb.Append(c);
                }

                if (paintRed) sb.Append("</color>");
            }
        }
        return sb.ToString();
    }
}
