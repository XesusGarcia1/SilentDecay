using UnityEngine;

public class MetalKeyItem : MonoBehaviour
{
    [Header("Ajustes")]
    public float interactDistance = 3.2f;
    
    [Tooltip("El nombre único de esta llave (ej: Access_keys_mannequin). Si lo dejas vacío, usará el nombre del GameObject.")]
    public string keyID = "";
    
    private Transform playerTransform;
    private bool playerNear = false;
    private Renderer[] itemRenderers;
    private ModularHospital.ModularHospitalGenerator cachedModGen;
    private bool checkedModGen = false;
    
    // Inventario global para llaves específicas
    public static System.Collections.Generic.HashSet<string> collectedKeys = new System.Collections.Generic.HashSet<string>();
    
    // Compatibilidad hacia atrás (por si acaso)
    public static bool hasMetalKey = false;
    
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasMetalKey = false;
        if (collectedKeys != null)
        {
            collectedKeys.Clear();
        }
        else
        {
            collectedKeys = new System.Collections.Generic.HashSet<string>();
        }
    }

    void Start()
    {
        // Auto-asignar ID si está vacío
        if (string.IsNullOrEmpty(keyID))
        {
            keyID = gameObject.name.Replace("(Clone)", "").Trim();
        }
        FindPlayer();

        // Destruir colliders defectuosos
        Collider[] oldColliders = GetComponents<Collider>();
        foreach (Collider c in oldColliders)
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        // Crear una esfera de interacción perfecta de 0.4 metros en el mundo real, ignorando las escalas locas de los modelos FBX
        SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.center = Vector3.zero;
        
        float maxScale = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
        if (maxScale > 0)
        {
            sphere.radius = 0.4f / maxScale;
        }
        else
        {
            sphere.radius = 0.4f;
        }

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
                    mats[m].SetColor("_EmissionColor", new Color(0.14f, 0.12f, 0.07f));
                }
            }
        }
    }

    void UpdateSubtleGlow()
    {
        if (itemRenderers == null || itemRenderers.Length == 0 || Camera.main == null) return;
        float dist = Vector3.Distance(Camera.main.transform.position, transform.position);
        float proximity = Mathf.Clamp01(1f - (dist - 2.5f) / 8.5f);
        float pulse = 0.80f + 0.20f * Mathf.Sin(Time.time * 2.4f);
        Color glow = new Color(0.32f, 0.26f, 0.14f) * (pulse * Mathf.Lerp(0.25f, 1.0f, proximity));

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
            CollectKey();
        }
    }

    void CollectKey()
    {
        hasMetalKey = true;
        if (!string.IsNullOrEmpty(keyID))
        {
            collectedKeys.Add(keyID);
        }

        PowerBox pBox = FindObjectOfType<PowerBox>();
        if (pBox != null)
        {
            pBox.ShowMessage(Loc.Get("msg_metal_key_picked"), new Color(0.9f, 0.8f, 0.1f), 4.0f);
        }

        AudioClip pickupSound = Resources.Load<AudioClip>("Audio/MannequinCourtyardMap/SoundKeys");
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, 1.0f);
        }
        else
        {
            pickupSound = Resources.Load<AudioClip>("Audio/Compartido/Interruptor");
            if (pickupSound != null) AudioSource.PlayClipAtPoint(pickupSound, transform.position, 1.0f);
        }
        
        Destroy(gameObject);
    }

    void OnGUI()
    {
        bool isTarget = playerNear && InteractionFocusManager.IsFocused(gameObject, interactDistance);
        if (!isTarget) return;

        string prompt = LocalizationManager.Instance != null
            ? LocalizationManager.Instance.Get("interact_metal_key")
            : "[E] Recoger Llave";
        InteractionPromptUI.DrawPrompt(prompt, new Color(0.95f, 0.85f, 0.2f));
    }
}
