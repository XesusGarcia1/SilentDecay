using UnityEngine;
using StarterAssets;

public class LadderInteract : MonoBehaviour
{
    [Header("Reparación de Escalera")]
    [Tooltip("¿Esta escalera necesita ser reparada antes de poder subir?")]
    public bool isBroken = false;
    
    [Tooltip("Componentes desactivados que se activan al reparar (arrastra aquí LadderComponent_1 y LadderComponent_2)")]
    public GameObject[] ladderComponents;
    
    private int totalParts = 0;
    public static int installedParts = 0;
    private bool isFullyRepaired = false;
    private bool playerInZone = false;

    public int TotalParts => totalParts > 0 ? totalParts : (ladderComponents != null ? ladderComponents.Length : 0);
    public bool IsFullyRepaired => isFullyRepaired;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        installedParts = 0;
    }

    void Start()
    {
        if (DevTestSettings.testModeEnableAll || DevTestSettings.testDepotLadderRepaired)
        {
            isBroken = false;
            isFullyRepaired = true;
            if (ladderComponents != null)
            {
                totalParts = ladderComponents.Length;
                foreach (GameObject comp in ladderComponents)
                {
                    if (comp != null) comp.SetActive(true);
                }
            }
            return;
        }

        if (isBroken && ladderComponents != null)
        {
            totalParts = ladderComponents.Length;
            foreach (GameObject comp in ladderComponents)
            {
                if (comp != null) comp.SetActive(false);
            }
        }
        
        if (!isBroken) isFullyRepaired = true;
    }

    void Update()
    {
        if (!isBroken || isFullyRepaired) return;
        if (!playerInZone) return;

        bool ePressed = Input.GetKeyDown(KeyCode.E) || MobileInput.GetKeyDown(KeyCode.E) || MobileInput.ePressedDown;
        if (!ePressed) return;

        MobileInput.ePressedDown = false;
        TryInstallNextPart();
    }

    void TryInstallNextPart()
    {
        if (installedParts >= totalParts)
        {
            return;
        }

        // Verificar si el jugador carga alguna pieza de escalera
        if (LadderPartItem.collectedParts.Count == 0)
        {
            int remaining = totalParts - installedParts;
            if (remaining >= 2)
                PlayerMonologueManager.ShowLocalized("monologue_ladder_broken", 4.5f);
            else
                PlayerMonologueManager.ShowLocalized("monologue_ladder_missing_one", 3.5f);
            
            return;
        }

        // ¡Tiene una pieza! Instalarla
        // Consumir cualquier pieza del inventario
        var enumerator = LadderPartItem.collectedParts.GetEnumerator();
        enumerator.MoveNext();
        string usedPartID = enumerator.Current;
        LadderPartItem.collectedParts.Remove(usedPartID);

        // Liberar la carga pesada: el jugador recupera su velocidad
        LadderPartItem.isCarryingPart = false;
        FirstPersonController playerController = FindObjectOfType<FirstPersonController>();
        if (playerController != null)
        {
            playerController.isCarryingHeavy = false;
        }

        // Activar el componente visual correspondiente
        if (installedParts < ladderComponents.Length && ladderComponents[installedParts] != null)
        {
            ladderComponents[installedParts].SetActive(true);
        }

        installedParts++;

        // Sonido de reparación
        AudioClip repairSound = Resources.Load<AudioClip>("Audio/Compartido/Interruptor");
        if (repairSound != null)
            AudioSource.PlayClipAtPoint(repairSound, transform.position, 1.0f);

        if (installedParts >= totalParts)
        {
            isFullyRepaired = true;
            PlayerMonologueManager.ShowLocalized("monologue_ladder_repaired", 4.0f);
        }
        else
        {
            int remaining = totalParts - installedParts;
            PlayerMonologueManager.ShowLocalized("monologue_ladder_piece_added", 3.5f, remaining);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInZone = true;

            // Solo permitir escalar si NO está rota, o si ya fue reparada
            if (!isBroken || isFullyRepaired)
            {
                FirstPersonController player = other.GetComponent<FirstPersonController>();
                if (player == null) player = other.GetComponentInParent<FirstPersonController>();
                
                if (player != null)
                {
                    player.isClimbing = true;
                }
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInZone = false;

            FirstPersonController player = other.GetComponent<FirstPersonController>();
            if (player == null) player = other.GetComponentInParent<FirstPersonController>();
            
            if (player != null)
            {
                player.isClimbing = false;
            }
        }
    }

    void OnGUI()
    {
        if (!playerInZone) return;
        if (!isBroken || isFullyRepaired) return;

        bool hasAnyPart = LadderPartItem.collectedParts.Count > 0;
        if (hasAnyPart)
        {
            string message = Loc.Format("interact_ladder_install", installedParts, totalParts);
            InteractionPromptUI.DrawPrompt(message, new Color(0.3f, 1f, 0.4f), showActionBadge: true);
        }
        else
        {
            int remaining = totalParts - installedParts;
            string message = Loc.Format("interact_ladder_broken_need", remaining);
            InteractionPromptUI.DrawPrompt(message, new Color(1f, 0.4f, 0.3f), showActionBadge: false);
        }
    }
}
