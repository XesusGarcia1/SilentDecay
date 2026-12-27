using UnityEngine;
using StarterAssets;

public class LadderPartItem : MonoBehaviour
{
    [Header("Ajustes")]
    public float interactDistance = 3.2f;
    
    [Tooltip("ID único de esta pieza de escalera (ej: LadderComponent_1). Si lo dejas vacío, usará el nombre del GameObject.")]
    public string partID = "";
    
    private Transform playerTransform;
    private bool playerNear = false;
    private Renderer[] itemRenderers;
    private ModularHospital.ModularHospitalGenerator cachedModGen;
    private bool checkedModGen = false;
    
    // Inventario global de piezas de escalera recogidas
    public static System.Collections.Generic.HashSet<string> collectedParts = new System.Collections.Generic.HashSet<string>();
    
    // ¿El jugador ya está cargando una pieza pesada?
    public static bool isCarryingPart = false;

    // Reiniciar variables estáticas cada vez que se inicia el juego
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        collectedParts = new System.Collections.Generic.HashSet<string>();
        isCarryingPart = false;
    }

    void Start()
    {
        if (string.IsNullOrEmpty(partID))
        {
            partID = gameObject.name.Replace("(Clone)", "").Trim();
        }
        FindPlayer();

        // Crear collider de interacción
        Collider[] oldColliders = GetComponents<Collider>();
        foreach (Collider c in oldColliders)
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.center = Vector3.zero;
        
        float maxScale = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
        if (maxScale > 0)
            sphere.radius = 0.5f / maxScale;
        else
            sphere.radius = 0.5f;

        InitSubtleGlow();
    }

    void InitSubtleGlow()
    {
        itemRenderers = GetComponentsInChildren<Renderer>(true);
        if (itemRenderers == null) return;
        for (int i = 0; i < itemRenderers.Length; i++)
        {
            if (itemRenderers[i] == null) continue;
            Material[] mats = itemRenderers[i].materials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] != null && mats[m].HasProperty("_EmissionColor"))
                {
                    mats[m].EnableKeyword("_EMISSION");
                    mats[m].SetColor("_EmissionColor", new Color(0.10f, 0.10f, 0.09f));
                }
            }
        }
    }

    void UpdateSubtleGlow()
    {
        if (itemRenderers == null || itemRenderers.Length == 0 || Camera.main == null) return;
        float dist = Vector3.Distance(Camera.main.transform.position, transform.position);
        float proximity = Mathf.Clamp01(1f - (dist - 3.0f) / 10.0f);
        float pulse = 0.82f + 0.18f * Mathf.Sin(Time.time * 2.1f);
        Color glow = new Color(0.24f, 0.24f, 0.21f) * (pulse * Mathf.Lerp(0.22f, 1.0f, proximity));

        for (int i = 0; i < itemRenderers.Length; i++)
        {
            if (itemRenderers[i] == null) continue;
            Material[] mats = itemRenderers[i].materials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] != null && mats[m].HasProperty("_EmissionColor"))
                {
                    mats[m].SetColor("_EmissionColor", glow);
                }
            }
        }
    }

    void FindPlayer()
    {
        CharacterController cc = FindObjectOfType<CharacterController>();
        if (cc != null) { playerTransform = cc.transform; return; }
        
        GameObject pObj = GameObject.Find("NestedParent_Unpack");
        if (pObj != null) { playerTransform = pObj.transform; return; }
        
        GameObject pTag = GameObject.FindGameObjectWithTag("Player");
        if (pTag != null) { playerTransform = pTag.transform; return; }
        
        if (Camera.main != null) playerTransform = Camera.main.transform;
    }

    void Update()
    {
        if (!checkedModGen)
        {
            checkedModGen = true;
            cachedModGen = FindFirstObjectByType<ModularHospital.ModularHospitalGenerator>();
        }
        if (cachedModGen != null && cachedModGen.isMenuMode) return;

        if (playerTransform == null) FindPlayer();
        UpdateSubtleGlow();
        playerNear = InteractionFocusManager.IsFocused(gameObject, interactDistance);
    }

    void LateUpdate()
    {
        bool isTarget = playerNear && InteractionFocusManager.IsFocused(gameObject, interactDistance);
        if (isTarget && (Input.GetKeyDown(KeyCode.E) || MobileInput.GetKeyDown(KeyCode.E) || MobileInput.ePressedDown))
        {
            MobileInput.ePressedDown = false;
            
            // No permitir tomar si ya carga una pieza pesada
            if (isCarryingPart)
            {
                PlayerMonologueManager.ShowLocalized("monologue_ladder_part_full", 3.5f);
                return;
            }
            
            CollectPart();
        }
    }

    void CollectPart()
    {
        if (!string.IsNullOrEmpty(partID))
        {
            collectedParts.Add(partID);
        }

        // Marcar que el jugador carga una pieza pesada
        isCarryingPart = true;

        // Activar carga pesada en el jugador (reduce velocidad)
        FirstPersonController player = FindObjectOfType<FirstPersonController>();
        if (player != null)
        {
            player.isCarryingHeavy = true;
        }

        // Mostrar monólogo del jugador
        PlayerMonologueManager.ShowLocalized("monologue_ladder_part_picked", 4.5f);

        // Sonido de recoger (Interruptor del hospital)
        AudioClip pickupSound = Resources.Load<AudioClip>("Audio/Compartido/Interruptor");
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, 1.0f);
        }
        
        Destroy(gameObject);
    }

    void OnGUI()
    {
        bool isTarget = playerNear && InteractionFocusManager.IsFocused(gameObject, interactDistance);
        if (!isTarget) return;

        if (isCarryingPart)
        {
            InteractionPromptUI.DrawPrompt(Loc.Get("interact_ladder_carrying"), new Color(1f, 0.4f, 0.3f), showActionBadge: false);
        }
        else
        {
            string message = LocalizationManager.Instance != null
                ? LocalizationManager.Instance.Get("interact_ladder_part")
                : "[E] Recoger Pieza de Escalera";
            InteractionPromptUI.DrawPrompt(message, new Color(0.6f, 0.85f, 1f), showActionBadge: true);
        }
    }
}
