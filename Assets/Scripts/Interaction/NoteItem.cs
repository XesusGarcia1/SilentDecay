using UnityEngine;

public class NoteItem : MonoBehaviour
{
    [Header("Ajustes del Dígito")]
    [Tooltip("Posición del dígito en la clave (1 a 7)")]
    public int digitPosition = 1; 
    [Tooltip("Valor del dígito (0 a 9)")]
    public int digitValue = 0;
    public float interactDistance = 8.0f; // Aumentado para interactuar cómodamente de lejos
    [Tooltip("Multiplicador sutil de tamaño visual para facilitar distinguir la hoja en la oscuridad")]
    public float visualScaleMultiplier = 1.35f;

    private Transform player;
    private bool playerNear = false;
    private float lookScore = -1f;
    private bool visualEnhanced = false;
    private Renderer[] noteRenderers;

    void Start()
    {
        interactDistance = 4.5f; // Distancia cómoda y natural (4.5 metros)
        FindPlayer();
        EnhanceNoteVisibility();

        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null)
        {
            box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
        }

        Vector3 lossy = transform.lossyScale;
        float sx = lossy.x > 0.001f ? 0.45f / lossy.x : 0.45f;
        float sy = lossy.y > 0.001f ? 0.30f / lossy.y : 0.30f;
        float sz = lossy.z > 0.001f ? 0.45f / lossy.z : 0.45f;

        box.center = Vector3.zero;
        box.size = new Vector3(sx, sy, sz); // Tamaño absoluto en metros en mundo real sin importar la escala heredada del prefab parent
    }

    private void EnhanceNoteVisibility()
    {
        if (visualEnhanced) return;
        visualEnhanced = true;

        // 1. Aumentar ligeramente el tamaño de la hoja para que destaque sobre camillas y paredes
        if (visualScaleMultiplier > 1.01f)
        {
            transform.localScale = transform.localScale * visualScaleMultiplier;
        }

        // 2. Garantizar que todas las mallas de la nota estén visibles y aplicar emisión sutil de papel claro
        noteRenderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in noteRenderers)
        {
            if (r == null) continue;
            r.enabled = true;
            if (r.material != null)
            {
                r.material.EnableKeyword("_EMISSION");
                if (r.material.HasProperty("_EmissionColor"))
                {
                    r.material.SetColor("_EmissionColor", new Color(0.32f, 0.30f, 0.22f));
                }
            }
        }
    }

    void FindPlayer()
    {
        CharacterController cc = FindObjectOfType<CharacterController>();
        if (cc != null)
        {
            player = cc.transform;
            return;
        }

        GameObject pObj = GameObject.Find("NestedParent_Unpack");
        if (pObj != null)
        {
            player = pObj.transform;
            return;
        }

        GameObject playerTagObj = GameObject.FindGameObjectWithTag("Player");
        if (playerTagObj != null)
        {
            player = playerTagObj.transform;
            return;
        }

        if (Camera.main != null)
        {
            player = Camera.main.transform;
        }
    }

    void Update()
    {
        if (Time.timeScale == 0f || NotepadUIManager.IsOpen || KeypadController.AnyKeypadOpen)
        {
            playerNear = false;
            return;
        }

        if (player == null)
        {
            FindPlayer();
        }

        Camera cam = Camera.main;
        Vector3 eyePos = cam != null ? cam.transform.position : (player != null ? player.position + Vector3.up * 1.5f : Vector3.zero);
        float dist = Vector3.Distance(transform.position, eyePos);

        // Pulso sutil de emisión cuando el jugador está cerca (<= 9m) para ayudar a ver la hoja sin romper la oscuridad
        if (noteRenderers != null && dist <= 9.0f)
        {
            float pulse = 0.28f + 0.18f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f));
            Color emitCol = new Color(pulse, pulse * 0.94f, pulse * 0.70f);
            foreach (Renderer r in noteRenderers)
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

        // Detección cómoda con SphereCast (0.24m) + Trigger Collide + verificación de que no haya una pared interpuesta
        bool isHit = false;
        if (cam != null)
        {
            int mask = ~LayerMask.GetMask("Player", "Ignore Raycast");
            Ray ray = new Ray(eyePos, cam.transform.forward);
            RaycastHit[] hits = Physics.SphereCastAll(ray, 0.24f, interactDistance, mask, QueryTriggerInteraction.Collide);
            foreach (RaycastHit h in hits)
            {
                if (h.transform == transform || h.transform.IsChildOf(transform) || transform.IsChildOf(h.transform))
                {
                    isHit = true;
                    break;
                }
            }

            if (isHit)
            {
                // Confirmar línea de visión sin paredes sólidas bloqueando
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
                            isHit = false;
                        }
                    }
                }
            }
        }

        playerNear = isHit;
    }

    void LateUpdate()
    {
        if (playerNear && MobileInput.GetKeyDown(KeyCode.E))
        {
            CollectNote();
        }
    }

    void CollectNote()
    {
        ElevatorController.RegisterNote(digitPosition, digitValue);

        // Cargar el sonido realista de tomar/hojear papel
        AudioClip pickupSound = Resources.Load<AudioClip>("Audio/Hospital/Nota_Grab");
        if (pickupSound != null)
        {
            // Reproducir en la cámara principal para que se escuche directamente en los oídos del jugador
            Vector3 playPos = Camera.main != null ? Camera.main.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(pickupSound, playPos, 1.0f);
        }

        PowerBox pBox = FindObjectOfType<PowerBox>();
        if (pBox != null)
        {
            string msg = LocalizationManager.Instance != null 
                ? LocalizationManager.Instance.GetFormat("tut_note_picked", digitPosition, digitValue)
                : $"Nota de clave recogida: Dígito #{digitPosition} es {digitValue}";
            pBox.ShowMessage(msg, Color.yellow, 4.5f);
        }

        BookHeadAIController bh = FindFirstObjectByType<BookHeadAIController>();
        if (bh != null)
        {
            bh.AlertNoiseAtPosition(transform.position);
        }

        Destroy(gameObject);
    }

    void OnGUI()
    {
        if (!playerNear || Time.timeScale == 0f || NotepadUIManager.IsOpen || KeypadController.AnyKeypadOpen) return;

        string prompt = LocalizationManager.Instance != null
            ? LocalizationManager.Instance.Get("interact_note")
            : "[E] Leer Nota de Seguridad";
        InteractionPromptUI.DrawPrompt(prompt, new Color(1f, 0.9f, 0.25f));
    }
}

