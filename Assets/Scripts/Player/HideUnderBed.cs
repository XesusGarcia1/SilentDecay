using UnityEngine;
using Cinemachine;

public class HideUnderBed : MonoBehaviour
{
    [Header("Ajustes")]
    public GameObject player;         // Objeto del jugador (se auto-detectará si es null)
    public GameObject playerCapsule;  // Objeto con scripts de movimiento (se auto-detectará si es null)
    public Camera mainCamera;         // Cámara del jugador (se auto-detectará si es null)
    public float interactDistance = 2.5f;

    [Header("Estado")]
    public bool isHiding = false;

    private Transform bedHidePosition;
    private CinemachineBrain cinemachineBrain;
    private MonoBehaviour[] movementScripts;
    private Renderer[] playerRenderers;

    // Posición original antes de esconderse (para retornar al salir)
    private Vector3 originalPlayerPosition;
    private Quaternion originalPlayerRotation;

    private float rotationX = 0f;
    private float rotationY = 0f;
    
    public bool nearBed = false;
    public Bed targetBed = null;
    private StarterAssets.StarterAssetsInputs playerInputs;
    private Bed[] cachedBeds;
    private float nextBedScanTime = 0f;

    void Start()
    {
        InitializeReferences();
    }

    void InitializeReferences()
    {
        if (player == null || !player.activeInHierarchy)
        {
            var fpc = FindFirstObjectByType<StarterAssets.FirstPersonController>();
            if (fpc != null && fpc.gameObject.activeInHierarchy)
            {
                player = fpc.gameObject;
            }
            else
            {
                CharacterController cc = FindFirstObjectByType<CharacterController>();
                if (cc != null && cc.gameObject.activeInHierarchy) player = cc.gameObject;
                else player = GameObject.Find("NestedParent_Unpack");
            }
        }

        if (playerCapsule == null || !playerCapsule.activeInHierarchy)
        {
            playerCapsule = player;
        }

        if (mainCamera == null || !mainCamera.gameObject.activeInHierarchy)
        {
            mainCamera = Camera.main;
            if (mainCamera == null && player != null)
            {
                mainCamera = player.GetComponentInChildren<Camera>();
            }
            if (mainCamera == null)
            {
                mainCamera = FindFirstObjectByType<Camera>();
            }
        }

        if (mainCamera != null && cinemachineBrain == null)
        {
            cinemachineBrain = mainCamera.GetComponent<CinemachineBrain>();
        }

        if (playerCapsule != null)
        {
            movementScripts = playerCapsule.GetComponents<MonoBehaviour>();
            playerRenderers = playerCapsule.GetComponentsInChildren<Renderer>(true);
            playerInputs = playerCapsule.GetComponent<StarterAssets.StarterAssetsInputs>();
        }
    }

    void Update()
    {
        // Si el juego está pausado o en el menú de opciones, desactivar interacción de cama
        if (Time.timeScale == 0f || (PauseMenuManager.Instance != null && PauseMenuManager.Instance.IsGamePaused))
        {
            nearBed = false;
            targetBed = null;
            return;
        }

        if (player == null || playerCapsule == null || mainCamera == null)
        {
            InitializeReferences();
            if (player == null || playerCapsule == null || mainCamera == null) return;
        }

        if (isHiding)
        {
            if (bedHidePosition != null)
            {
                mainCamera.transform.position = bedHidePosition.position;
            }

            float mouseX = Input.GetAxis("Mouse X") * 2.5f;
            float mouseY = Input.GetAxis("Mouse Y") * 2.5f;

            if (playerInputs != null && (Mathf.Abs(playerInputs.look.x) > 0.01f || Mathf.Abs(playerInputs.look.y) > 0.01f))
            {
                mouseX = playerInputs.look.x * 0.8f;
                mouseY = playerInputs.look.y * 0.8f;
            }

            rotationY += mouseX;
            rotationX -= mouseY;

            rotationX = Mathf.Clamp(rotationX, -8f, 25f);
            rotationY = Mathf.Clamp(rotationY, -75f, 75f);

            Quaternion baseRot = bedHidePosition != null ? bedHidePosition.rotation : Quaternion.identity;
            mainCamera.transform.rotation = baseRot * Quaternion.Euler(rotationX, rotationY, 0f);
        }
        else
        {
            nearBed = false;
            targetBed = null;

            if (ElevatorController.isNotepadOpen) return;

            if (Time.time >= nextBedScanTime)
            {
                nextBedScanTime = Time.time + 1.5f;
                cachedBeds = FindObjectsByType<Bed>(FindObjectsInactive.Include, FindObjectsSortMode.None);

                // Auto-asignación periódica de componente Bed en objetos de cama cercanos
                Collider[] nearbyCols = Physics.OverlapSphere(mainCamera.transform.position, 5.0f);
                foreach (Collider col in nearbyCols)
                {
                    if (col == null) continue;
                    string n = col.gameObject.name.ToLower();
                    if (n.Contains("cart") || n.Contains("trolley") || n.Contains("shelf") || n.Contains("equipment") || n.Contains("abandoned_medical") || n.Contains("gurney") || n.Contains("camilla")) continue;

                    if (n.Contains("cama") || n.Contains("bed") || n.Contains("bedding") || n.Contains("p_bed"))
                    {
                        if (col.GetComponentInParent<ProceduralDoorInteract>() != null) continue;
                        
                        Bed bComp = col.GetComponent<Bed>();
                        if (bComp == null) bComp = col.GetComponentInParent<Bed>();
                        if (bComp == null) bComp = col.gameObject.AddComponent<Bed>();

                        Transform hidePos = bComp.transform.Find("HidePosition");
                        if (hidePos == null)
                        {
                            GameObject hObj = new GameObject("HidePosition");
                            hObj.transform.SetParent(bComp.transform, false);
                            hObj.transform.localPosition = new Vector3(0f, 0.28f, 0f);
                            hObj.transform.localRotation = Quaternion.identity;
                            hidePos = hObj.transform;
                        }
                        bComp.hidePosition = hidePos;

                        BoxCollider bc = bComp.GetComponent<BoxCollider>();
                        if (bc != null) bc.isTrigger = true;
                    }
                }
            }

            Bed[] beds = cachedBeds != null ? cachedBeds : new Bed[0];

            Bed closestBed = null;
            float bestSurfaceDist = float.MaxValue;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camForward = mainCamera.transform.forward;
            Vector3 camForwardHoriz = new Vector3(camForward.x, 0f, camForward.z);
            if (camForwardHoriz.sqrMagnitude > 0.0001f) camForwardHoriz.Normalize();

            int rayMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            foreach (Bed bed in beds)
            {
                if (bed == null || !bed.gameObject.activeInHierarchy) continue;

                BoxCollider box = bed.GetComponent<BoxCollider>();
                if (box != null) box.isTrigger = true;

                Vector3 bedCenter = bed.transform.position;
                if (box != null)
                {
                    bedCenter = box.bounds.center;
                }

                // 1. Distancia horizontal (XZ) dentro del rango
                Vector3 bedAtCamHeight = new Vector3(bedCenter.x, camPos.y, bedCenter.z);
                float horizontalDist = Vector3.Distance(bedAtCamHeight, camPos);
                float maxDistAllowed = Mathf.Max(interactDistance, 3.2f);

                if (horizontalDist > maxDistAllowed || horizontalDist >= bestSurfaceDist) continue;

                // 2. Comprobar que el jugador realmente esté MIRANDO hacia la cama (nunca de espaldas ni viendo otra pared)
                Vector3 horizontalDir = horizontalDist > 0.05f ? (bedAtCamHeight - camPos).normalized : camForwardHoriz;
                Vector3 targetPoint3D = bedCenter + Vector3.up * 0.2f;
                Vector3 dirToBed3D = (targetPoint3D - camPos).normalized;

                float dot3D = Vector3.Dot(camForward, dirToBed3D);
                float dotHoriz = Vector3.Dot(camForwardHoriz, horizontalDir);
                if (dot3D < 0.42f || dotHoriz < 0.48f)
                {
                    continue; // No está mirando hacia la cama
                }

                // 3. Comprobar que no haya una pared o puerta sólida entre la cámara y la cama
                bool wallBlocking = false;
                if (horizontalDist > 0.35f)
                {
                    RaycastHit hit;
                    if (Physics.Raycast(camPos, horizontalDir, out hit, horizontalDist - 0.15f, rayMask, QueryTriggerInteraction.Ignore))
                    {
                        bool isBedPart = hit.transform == bed.transform || hit.transform.IsChildOf(bed.transform) || bed.transform.IsChildOf(hit.transform);
                        if (!isBedPart) wallBlocking = true;
                    }

                    if (!wallBlocking)
                    {
                        float dist3D = Vector3.Distance(camPos, targetPoint3D);
                        if (Physics.Raycast(camPos, dirToBed3D, out hit, Mathf.Max(0.1f, dist3D - 0.35f), rayMask, QueryTriggerInteraction.Ignore))
                        {
                            bool isBedPart = hit.transform == bed.transform || hit.transform.IsChildOf(bed.transform) || bed.transform.IsChildOf(hit.transform);
                            string hitName = hit.collider.name.ToLower();
                            bool isFloor = hitName.Contains("floor") || hitName.Contains("piso") || hitName.Contains("slab");
                            if (!isBedPart && !isFloor) wallBlocking = true;
                        }
                    }
                }

                // 4. Comprobar también si la mirilla apunta directamente contra una pared cercana delante del jugador
                if (!wallBlocking)
                {
                    RaycastHit centerHit;
                    if (Physics.Raycast(camPos, camForward, out centerHit, Mathf.Min(1.6f, horizontalDist - 0.25f), rayMask, QueryTriggerInteraction.Ignore))
                    {
                        bool isBedPart = centerHit.transform == bed.transform || centerHit.transform.IsChildOf(bed.transform) || bed.transform.IsChildOf(centerHit.transform);
                        string hitName = centerHit.collider.name.ToLower();
                        bool isFloor = hitName.Contains("floor") || hitName.Contains("piso") || hitName.Contains("slab");
                        if (!isBedPart && !isFloor && centerHit.normal.y < 0.6f)
                        {
                            wallBlocking = true; // Mirando de frente a una pared
                        }
                    }
                }

                if (!wallBlocking)
                {
                    bestSurfaceDist = horizontalDist;
                    closestBed = bed;
                }
            }

            if (closestBed != null)
            {
                // Ceder prioridad si la mirilla apunta directamente a un ítem recogible o puerta más cercana
                bool focusedOtherInteractable = false;
                GameObject focusedObj = InteractionFocusManager.CurrentFocus;
                if (focusedObj != null && InteractionFocusManager.CurrentDist < bestSurfaceDist + 0.35f)
                {
                    if (focusedObj.GetComponentInParent<BatteryItem>() != null ||
                        focusedObj.GetComponentInParent<FuseItem>() != null ||
                        focusedObj.GetComponentInParent<NoteItem>() != null ||
                        focusedObj.GetComponentInParent<LoreNoteItem>() != null ||
                        focusedObj.GetComponentInParent<KeycardItem>() != null ||
                        focusedObj.GetComponentInParent<MetalKeyItem>() != null ||
                        focusedObj.GetComponentInParent<ProceduralDoorInteract>() != null)
                    {
                        focusedOtherInteractable = true;
                    }
                }

                if (!focusedOtherInteractable)
                {
                    nearBed = true;
                    targetBed = closestBed;
                }
            }
        }
    }

    private float lastToggleTime = 0f;

    void LateUpdate()
    {
        // Si el juego está pausado o en menú de opciones, cancelar cualquier interacción
        if (Time.timeScale == 0f || (PauseMenuManager.Instance != null && PauseMenuManager.Instance.IsGamePaused)) return;
        if (ElevatorController.isNotepadOpen) return;

        if (Time.unscaledTime < lastToggleTime + 0.40f) return;

        if (isHiding)
        {
            // Solo salir con tecla E o botón interactivo virtual (se descarta Input.GetMouseButtonDown(0) para permitir swipe táctil de cámara)
            if (MobileInput.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.E))
            {
                MobileInput.ePressedDown = false;
                ToggleHide(null);
            }
        }
        else
        {
            // Interacción directa: Presionar E o presionar botón táctil cuando el juego NO está pausado
            bool triggerPressed = MobileInput.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.E);
            if (nearBed && targetBed != null && triggerPressed)
            {
                MobileInput.ePressedDown = false;
                ToggleHide(targetBed);
            }
        }
    }

    public void ToggleHide(Bed activeBed)
    {
        if (player == null || playerCapsule == null) return;

        lastToggleTime = Time.unscaledTime;
        MobileInput.ePressedDown = false;

        isHiding = !isHiding;

        if (isHiding && activeBed != null)
        {
            EvictEnemiesFarFromPlayer();

            bedHidePosition = activeBed.hidePosition;
            originalPlayerPosition = player.transform.position;
            originalPlayerRotation = player.transform.rotation;

            CharacterController cc = playerCapsule.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.enabled = false;
            }

            AudioSource playerAudio = playerCapsule.GetComponent<AudioSource>();
            if (playerAudio != null)
            {
                playerAudio.Stop();
            }

            if (playerRenderers != null)
            {
                foreach (var r in playerRenderers)
                {
                    if (r != null) r.enabled = false;
                }
            }

            if (movementScripts != null)
            {
                foreach (var script in movementScripts)
                {
                    if (script == null || script == this) continue;
                    
                    string scriptName = script.GetType().Name;
                    if (scriptName.Contains("Flashlight") || 
                        scriptName.Contains("Camcorder") || 
                        scriptName.Contains("PlayerHealth") || 
                        scriptName.Contains("PlayerSanity") ||
                        scriptName.Contains("AudioSource") ||
                        scriptName.Contains("Inputs") ||
                        scriptName.Contains("PlayerInput"))
                    {
                        continue;
                    }
                    script.enabled = false;
                }
            }

            if (bedHidePosition != null)
            {
                mainCamera.transform.position = bedHidePosition.position;
                mainCamera.transform.rotation = bedHidePosition.rotation;
            }

            if (cinemachineBrain != null)
            {
                cinemachineBrain.enabled = false;
            }

            MobileInput.SetCursorState(true);

            rotationX = 0f;
            rotationY = 0f;
        }
        else
        {
            if (playerRenderers != null)
            {
                foreach (var r in playerRenderers)
                {
                    if (r != null) r.enabled = true;
                }
            }

            if (movementScripts != null)
            {
                foreach (var script in movementScripts)
                {
                    if (script != null) script.enabled = true;
                }
            }

            player.transform.position = originalPlayerPosition;
            player.transform.rotation = originalPlayerRotation;

            CharacterController cc = playerCapsule.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.enabled = true;
            }

            if (cinemachineBrain != null)
            {
                cinemachineBrain.enabled = true;
            }

            MobileInput.SetCursorState(true);
        }
    }

    void OnGUI()
    {
        // Si el juego está pausado o en el menú de opciones, NUNCA mostrar el cartel de la cama
        if (Time.timeScale == 0f || (PauseMenuManager.Instance != null && PauseMenuManager.Instance.IsGamePaused)) return;
        if (ElevatorController.isNotepadOpen) return;

        if (isHiding)
        {
            string exitText = "[E] Salir del Escondite";
            if (LocalizationManager.Instance != null)
            {
                exitText = LocalizationManager.Instance.GetIdiomaActual() switch
                {
                    LocalizationManager.Idioma.ENGLISH   => "[E] Leave Hiding Spot",
                    LocalizationManager.Idioma.PORTUGUES => "[E] Sair do Esconderijo",
                    LocalizationManager.Idioma.РУССКИЙ   => "[E] Выйти из укрытия",
                    _                                    => "[E] Salir del Escondite"
                };
            }

            InteractionPromptUI.DrawPrompt(exitText, new Color(0.2f, 0.95f, 0.35f));

            // Botón transparente interactivo para clics o taps táctiles sobre la zona del aviso
            Rect tapRect = new Rect(Screen.width / 2f - 260f, Screen.height - 155f, 520f, 70f);
            if (GUI.Button(tapRect, "", GUIStyle.none))
            {
                MobileInput.ePressedDown = false;
                ToggleHide(null);
            }
        }
        else
        {
            if (nearBed && targetBed != null)
            {
                string hideText = LocalizationManager.Instance != null
                    ? LocalizationManager.Instance.Get("interact_bed")
                    : "Esconderse bajo la Cama";
                InteractionPromptUI.DrawPrompt(hideText, new Color(0.35f, 0.8f, 1f), showActionBadge: true);
            }
        }
    }

    void EvictEnemiesFarFromPlayer()
    {
        CrawlerAI[] crawlers = FindObjectsOfType<CrawlerAI>(true);
        foreach (var c in crawlers)
        {
            if (c != null && c.gameObject.activeInHierarchy)
            {
                c.FleeToShadows();
            }
        }

        bool triggerBedInspection = (Random.value < 0.40f);

        BookHeadAIController[] b1s = FindObjectsOfType<BookHeadAIController>(true);
        foreach (var b in b1s)
        {
            if (b != null && b.gameObject.activeInHierarchy)
            {
                if (triggerBedInspection && targetBed != null)
                {
                    StartCoroutine(BedInspectionRoutine(b, targetBed));
                }
                else
                {
                    b.FleeFarFromPlayer();
                }
            }
        }

        EnemyAIBookHead[] b2s = FindObjectsOfType<EnemyAIBookHead>(true);
        foreach (var b in b2s)
        {
            if (b != null && b.gameObject.activeInHierarchy)
            {
                b.FleeFarFromPlayer();
            }
        }

        Monsters.Amalgam.AmalgamAIController amalgam = FindFirstObjectByType<Monsters.Amalgam.AmalgamAIController>();
        if (amalgam != null && amalgam.gameObject.activeInHierarchy)
        {
            amalgam.OnPlayerHid(targetBed);
        }
    }

    private System.Collections.IEnumerator BedInspectionRoutine(BookHeadAIController monster, Bed bed)
    {
        if (monster == null || bed == null) yield break;

        UnityEngine.AI.NavMeshAgent agent = monster.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            Vector3 bedSide = bed.transform.position + bed.transform.right * 1.1f;
            UnityEngine.AI.NavMeshHit hit;
            if (UnityEngine.AI.NavMesh.SamplePosition(bedSide, out hit, 3.0f, UnityEngine.AI.NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                agent.speed = 1.8f;

                float timer = 0f;
                while (Vector3.Distance(monster.transform.position, hit.position) > 1.3f && timer < 8f)
                {
                    timer += Time.deltaTime;
                    yield return null;
                }

                // Detenerse frente a la cama con respiración sorda durante 4.5 segundos
                agent.isStopped = true;
                Vector3 lookDir = (bed.transform.position - monster.transform.position).normalized;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    monster.transform.rotation = Quaternion.LookRotation(lookDir);
                }

                yield return new WaitForSeconds(4.5f);

                agent.isStopped = false;
                monster.FleeFarFromPlayer();
            }
            else
            {
                monster.FleeFarFromPlayer();
            }
        }
    }
}
