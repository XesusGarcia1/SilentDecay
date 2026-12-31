using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public class TunnelsFixedMapLogic : MonoBehaviour
{
    public static TunnelsFixedMapLogic Instance { get; private set; }

    public enum EscapeState
    {
        Idle,
        Draining,
        Ready
    }

    public static EscapeState escapeState = EscapeState.Idle;
    public static Vector3 worldExitPointPos = Vector3.zero;

    [Header("Configuración del Mapa de Túneles Manual")]
    public float drainageDuration = 45.0f;
    public float mapScale = 1.0f;

    [Header("Velocidad del Jugador en Túneles")]
    public float playerMoveSpeed = 12.5f;
    public float playerSprintSpeed = 19.0f;

    [Header("Referencias de Entidades")]
    public Transform pointStartRespawn;
    public GameObject waterPlaneObj;

    [Header("Pruebas / Debug")]
    [Tooltip("Activar automáticamente los 3 subgeneradores al iniciar la partida para pruebas")]
    public bool autoActivateAllGenerators = false;

    private Texture2D alarmBgTex;
    private Texture2D alarmBorderTex;
    private Texture2D alarmProgressTex;
    private Texture2D progressRemainingTex;
    private Texture2D fadeBlackTex;

    private List<SubGenerator> activeSubGenerators = new List<SubGenerator>();
    private int activatedSubGenCount = 0;
    private GameObject activeConsoleObj;
    private GameObject activeHatchObj;
    private AudioSource pumpAudioSource;
    private AudioSource ambientMusicSource;
    private float currentDrainageTime = 0f;
    private float waterFullY = 0.38f;
    private float waterDrainedY = -0.05f;
    private float interactionTimer = 0f;

    private float victoryFadeAlpha = 0f;
    private float victoryStepAlpha = 0f;
    private int victoryStep = 0;
    private bool exitReached = false;

    public bool IsVictoryActive => exitReached || victoryStep > 0;
    public int ActivatedSubGenCount => activatedSubGenCount;

    public float VictoryFadeAlpha
    {
        get => victoryFadeAlpha;
        set => victoryFadeAlpha = value;
    }

    private void Awake()
    {
        Instance = this;
        escapeState = EscapeState.Idle;
        worldExitPointPos = Vector3.zero;
        exitReached = false;
    }

    private void Start()
    {
        SetupFixedTunnelsMap();
    }

    public void SetupFixedTunnelsMap()
    {
        Debug.Log("[TunnelsFixedMapLogic] 🛠️ Inicializando mapa manual de túneles...");
        escapeState = EscapeState.Idle;

        SetupPlayerAndSpawn();
        SetupRandomSubgenerators();
        SetupRandomWaterPumpConsole();
        SetupRandomEscapeHatch();
        SetupWaterPlane();
        SetupAmbientMusicAndFlickerLights();
        SetupLoreNotesAndBatteries();
        SetupPhenomenonMonster();
        
        gameObject.AddComponent<TunnelsAmbientAudioManager>();
    }

    private void SetupPlayerAndSpawn()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) player = GameObject.Find("PlayerMale");
        if (player == null) player = GameObject.Find("PlayerFemale");

        GameObject elevatorCabin = GameObject.Find("ArrivalElevatorCabin");
        if (elevatorCabin == null) elevatorCabin = GameObject.Find("ArrivalElevatorPrefab");
        if (elevatorCabin == null) elevatorCabin = GameObject.Find("Ascensor");
        if (elevatorCabin == null) elevatorCabin = GameObject.Find("Elevator");

        if (elevatorCabin != null)
        {
            var ctrl = elevatorCabin.GetComponent<ArrivalElevatorController>();
            if (ctrl == null) ctrl = elevatorCabin.AddComponent<ArrivalElevatorController>();
        }

        if (pointStartRespawn == null)
        {
            GameObject sg = GameObject.Find("StartGame");
            if (sg == null) sg = GameObject.Find("startgame");
            if (sg == null) sg = GameObject.Find("Start_Game");
            if (sg != null) pointStartRespawn = sg.transform;
        }

        Vector3 spawnPos = Vector3.zero;
        Quaternion spawnRot = Quaternion.identity;

        if (pointStartRespawn != null)
        {
            spawnPos = pointStartRespawn.position;
            spawnRot = pointStartRespawn.rotation;
        }
        else if (player != null)
        {
            spawnPos = player.transform.position;
            spawnRot = player.transform.rotation;
        }

        if (player != null)
        {
            RaycastHit floorHit;
            if (Physics.Raycast(spawnPos + Vector3.up * 1.5f, Vector3.down, out floorHit, 5.0f))
            {
                spawnPos.y = floorHit.point.y;
            }

            CharacterController cc = player.GetComponentInChildren<CharacterController>(true);
            if (cc != null)
            {
                cc.enabled = false;
                player.transform.position = spawnPos;
                player.transform.rotation = spawnRot;
                Physics.SyncTransforms();
                cc.enabled = true;
            }
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.InicializarVidasParaMapa(3);
            GameManager.Instance.RegistrarSpawnJugador(spawnPos, spawnRot);
        }

        var controllers = FindObjectsByType<StarterAssets.FirstPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var fpc in controllers)
        {
            if (fpc != null)
            {
                fpc.MoveSpeed = playerMoveSpeed;
                fpc.SprintSpeed = playerSprintSpeed;
                fpc.ResetCameraRotation(spawnRot.eulerAngles.y);
            }
        }
    }

    private List<GameObject> FindCandidateObjects(params string[] keywords)
    {
        List<GameObject> candidates = new List<GameObject>();
        GameObject[] allObjects = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var obj in allObjects)
        {
            if (obj == null) continue;

            string nLower = obj.name.ToLower();

            if ((nLower == "generatorts" || nLower == "generators" || nLower == "pump" || nLower == "escape_hatch") && obj.transform.childCount > 0)
            {
                continue;
            }

            foreach (string kw in keywords)
            {
                if (nLower.Contains(kw.ToLower()))
                {
                    if (!candidates.Contains(obj))
                    {
                        candidates.Add(obj);
                    }
                    break;
                }
            }
        }
        return candidates;
    }

    private void SetupRandomSubgenerators()
    {
        activeSubGenerators.Clear();
        activatedSubGenCount = 0;

        if (DevTestSettings.testModeEnableAll || DevTestSettings.autoActivateGenerators)
        {
            autoActivateAllGenerators = true;
        }

        List<GameObject> candidates = FindCandidateObjects("Subgenerator", "SubGenerator");
        Debug.Log($"[TunnelsFixedMapLogic] Se encontraron {candidates.Count} Subgeneradores candidatos.");

        if (candidates.Count == 0) return;

        for (int i = 0; i < candidates.Count; i++)
        {
            int rnd = Random.Range(i, candidates.Count);
            var temp = candidates[i];
            candidates[i] = candidates[rnd];
            candidates[rnd] = temp;
        }

        int activeCount = Mathf.Min(3, candidates.Count);
        string[] letters = new string[] { "A", "B", "C" };

        for (int i = 0; i < candidates.Count; i++)
        {
            GameObject sObj = candidates[i];
            if (i < activeCount)
            {
                sObj.SetActive(true);
                SubGenerator subComp = sObj.GetComponent<SubGenerator>();
                if (subComp == null) subComp = sObj.AddComponent<SubGenerator>();
                subComp.generatorName = letters[i];
                subComp.subgeneratorLetter = letters[i];
                subComp.isOn = autoActivateAllGenerators;
                activeSubGenerators.Add(subComp);
                Debug.Log($"[TunnelsFixedMapLogic] Subgenerador '{letters[i]}' activo (Encendido: {autoActivateAllGenerators}) en {sObj.transform.position}");
            }
            else
            {
                sObj.SetActive(false);
            }
        }

        if (autoActivateAllGenerators)
        {
            activatedSubGenCount = activeCount;
            Debug.Log("[TunnelsFixedMapLogic] ⚡ PRUEBAS: Todos los subgeneradores se activaron automáticamente al iniciar.");
        }
    }

    public void OnSubGeneratorTurnedOn(SubGenerator subGen)
    {
        activatedSubGenCount++;
        Debug.Log($"[TunnelsFixedMapLogic] ⚡ Subgenerador {subGen.generatorName} encendido. ({activatedSubGenCount}/3)");

        if (activatedSubGenCount >= 3)
        {
            Debug.Log("[TunnelsFixedMapLogic] 💧 ¡Los 3 subgeneradores están activos! Consola de bombeo habilitada.");
            PlayerMonologueManager.ShowDialogue(LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("monologue_subgens_complete") : "¡Energía reactivada! La consola de bombeo ya puede presurizarse.", 5.0f);
        }
    }

    private void SetupRandomWaterPumpConsole()
    {
        List<GameObject> candidates = FindCandidateObjects("Water_Pump_Console", "WaterPumpConsole", "PumpConsole");
        Debug.Log($"[TunnelsFixedMapLogic] Se encontraron {candidates.Count} Consolas de Bombeo candidatas.");

        if (candidates.Count == 0) return;

        int chosenIndex = Random.Range(0, candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (i == chosenIndex)
            {
                activeConsoleObj = candidates[i];
                activeConsoleObj.SetActive(true);
                Debug.Log($"[TunnelsFixedMapLogic] Consola de Bombeo activa en {activeConsoleObj.transform.position}");
            }
            else
            {
                candidates[i].SetActive(false);
            }
        }
    }

    private void SetupRandomEscapeHatch()
    {
        GameObject containerObj = GameObject.Find("Escape_Hatch");
        if (containerObj == null) containerObj = GameObject.Find("EscapeTrampilla");
        if (containerObj != null) containerObj.SetActive(true);

        List<GameObject> candidates = new List<GameObject>();
        GameObject[] allObjects = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var obj in allObjects)
        {
            if (obj == null) continue;
            if (obj.transform.childCount > 0 && (obj.name.ToLower() == "escape_hatch" || obj.name.ToLower() == "escapetrampilla"))
            {
                obj.SetActive(true);
                continue;
            }

            string nLower = obj.name.ToLower();
            if (nLower.Contains("escape_hatch_hole") || nLower.Contains("trampilla") || nLower.Contains("escotilla"))
            {
                // Ignorar objetos hijos de otros candidatos para no apagar partes internas como la tapa (EscapeTrampilla)
                if (obj.transform.parent != null && 
                    (obj.transform.parent.name.ToLower().Contains("escape_hatch_hole") || 
                     obj.transform.parent.name.ToLower().Contains("trampilla") || 
                     obj.transform.parent.name.ToLower().Contains("escotilla")))
                {
                    continue;
                }

                if (!candidates.Contains(obj))
                {
                    candidates.Add(obj);
                }
            }
        }

        Debug.Log($"[TunnelsFixedMapLogic] 🚪 Se encontraron {candidates.Count} Escotillas candidatas.");

        if (candidates.Count == 0) return;

        int chosenIndex = Random.Range(0, candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (i == chosenIndex)
            {
                activeHatchObj = candidates[i];
                activeHatchObj.SetActive(true);

                Transform curr = activeHatchObj.transform.parent;
                while (curr != null)
                {
                    curr.gameObject.SetActive(true);
                    curr = curr.parent;
                }

                worldExitPointPos = activeHatchObj.transform.position;
                Debug.Log($"[TunnelsFixedMapLogic] 🚪 Escotilla de Salida activa en {worldExitPointPos}");
            }
            else
            {
                candidates[i].SetActive(false);
            }
        }
    }

    private void SetupWaterPlane()
    {
        if (waterPlaneObj == null)
            waterPlaneObj = GameObject.Find("[Global_Tunnel_Water_Plane]");
        if (waterPlaneObj == null)
            waterPlaneObj = GameObject.Find("WaterPlane");

        if (waterPlaneObj == null)
        {
            waterPlaneObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            waterPlaneObj.name = "[Global_Tunnel_Water_Plane]";
            waterPlaneObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            MeshCollider mc = waterPlaneObj.GetComponent<MeshCollider>();
            if (mc != null) DestroyImmediate(mc);

            BoxCollider bc = waterPlaneObj.GetComponent<BoxCollider>();
            if (bc == null) bc = waterPlaneObj.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1f, 1f, 0.2f);
        }

        waterPlaneObj.transform.localScale = new Vector3(800f, 800f, 1f);

        float floorY = 0f;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            RaycastHit floorHit;
            if (Physics.Raycast(player.transform.position + Vector3.up * 1.5f, Vector3.down, out floorHit, 10.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                floorY = floorHit.point.y;
            }
            else
            {
                floorY = player.transform.position.y;
            }
            waterPlaneObj.transform.position = new Vector3(player.transform.position.x, floorY + 0.38f, player.transform.position.z);
        }
        else
        {
            waterPlaneObj.transform.position = new Vector3(0f, 0.38f, 0f);
        }

        waterFullY = floorY + 0.38f;
        waterDrainedY = floorY - 0.05f;

        Material waterMat = Resources.Load<Material>("Texturas/Mundo/Mat_Agua_Tuneles");
        if (waterMat == null) waterMat = Resources.Load<Material>("Mat_Agua_Tuneles");

        Renderer rend = waterPlaneObj.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.enabled = true; // Asegurar que esté encendido al iniciar Setup
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            if (waterMat != null)
            {
                Material matInstance = new Material(waterMat);
                matInstance.SetFloat("_Cull", 2f);
                matInstance.color = new Color(0.06f, 0.18f, 0.22f, 0.65f);
                if (matInstance.HasProperty("_BaseMap")) matInstance.SetTextureScale("_BaseMap", new Vector2(80f, 80f));
                if (matInstance.HasProperty("_BumpMap")) matInstance.SetTextureScale("_BumpMap", new Vector2(80f, 80f));
                rend.material = matInstance;
            }
        }

        BoxCollider boxCol = waterPlaneObj.GetComponent<BoxCollider>();
        if (boxCol != null)
        {
            boxCol.enabled = true; // Asegurar que esté encendido al iniciar Setup
        }

        if (waterPlaneObj.GetComponent<WaterAnimator>() == null)
            waterPlaneObj.AddComponent<WaterAnimator>();
        if (waterPlaneObj.GetComponent<WaterPuddle>() == null)
            waterPlaneObj.AddComponent<WaterPuddle>();
    }

    private void SetupAmbientMusicAndFlickerLights()
    {
        if (ambientMusicSource == null)
        {
            ambientMusicSource = gameObject.AddComponent<AudioSource>();
            ambientMusicSource.loop = true;
            ambientMusicSource.spatialBlend = 0f;
            ambientMusicSource.volume = 0.40f;

            AudioClip musicClip = Resources.Load<AudioClip>("Audio/Tuneles/AmbienteTunel");
            if (musicClip == null) musicClip = Resources.Load<AudioClip>("AmbienteTunel");
            if (musicClip != null)
            {
                ambientMusicSource.clip = musicClip;
                ambientMusicSource.Play();
            }
        }

        List<GameObject> allLampObjs = new List<GameObject>();
        GameObject[] allObjs = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var obj in allObjs)
        {
            if (obj == null) continue;
            string nLower = obj.name.ToLower();

            if (nLower.Contains("fluorescent_light") || nLower.Contains("lampara") || nLower.Contains("tunnel_light"))
            {
                if (!allLampObjs.Contains(obj)) allLampObjs.Add(obj);
            }
        }

        for (int i = 0; i < allLampObjs.Count; i++)
        {
            int rnd = Random.Range(i, allLampObjs.Count);
            var temp = allLampObjs[i];
            allLampObjs[i] = allLampObjs[rnd];
            allLampObjs[rnd] = temp;
        }

        // Adjuntar script TunnelLightFlicker a TODAS las lámparas del mapa de túneles
        for (int i = 0; i < allLampObjs.Count; i++)
        {
            if (allLampObjs[i] != null && allLampObjs[i].GetComponent<TunnelLightFlicker>() == null)
            {
                allLampObjs[i].AddComponent<TunnelLightFlicker>();
            }
        }

        SafeZoneTrigger.ResetSafety();
        foreach (var obj in allObjs)
        {
            if (obj == null) continue;
            string nLower = obj.name.ToLower();

            if (nLower == "safe" || nLower == "safezone" || nLower == "safe_zone" || nLower == "safezonetrigger")
            {
                Collider col = obj.GetComponent<Collider>();
                if (col != null) col.isTrigger = true;

                if (obj.GetComponent<SafeZoneTrigger>() == null)
                {
                    obj.AddComponent<SafeZoneTrigger>();
                }
            }
        }
    }

    private void SetupLoreNotesAndBatteries()
    {
        LoreNoteItem[] notes = FindObjectsByType<LoreNoteItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < notes.Length; i++)
        {
            if (notes[i] != null)
            {
                notes[i].loreId = (i % 3) + 1;
            }
        }

        GameObject[] sceneObjs = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var obj in sceneObjs)
        {
            if (obj != null && (obj.name.ToLower().Contains("battery") || obj.name.ToLower().Contains("pila")))
            {
                if (obj.GetComponent<BatteryItem>() == null)
                    obj.AddComponent<BatteryItem>();
            }
        }
    }

    private void SetupPhenomenonMonster()
    {
        PhenomenonAIController phenomenon = FindFirstObjectByType<PhenomenonAIController>();
        if (phenomenon != null)
        {
            phenomenon.detectionRange = 0f;
            StartCoroutine(ActivatePhenomenonGraceDelay(phenomenon, 18.0f));
        }
    }

    private IEnumerator ActivatePhenomenonGraceDelay(PhenomenonAIController phenomenon, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (phenomenon != null)
        {
            phenomenon.detectionRange = 15.0f;
        }
    }

    private void Update()
    {
        CheckConsoleInteraction();

        // Centrar continuamente la posición X,Z del agua en el jugador para 100% cobertura del mapa
        if (waterPlaneObj != null && escapeState != EscapeState.Draining)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                waterPlaneObj.transform.position = new Vector3(p.transform.position.x, waterPlaneObj.transform.position.y, p.transform.position.z);
            }
        }

        if (escapeState == EscapeState.Draining)
        {
            currentDrainageTime -= Time.deltaTime;

            float fillRatio = Mathf.Clamp01(currentDrainageTime / drainageDuration);
            float currentWaterY = Mathf.Lerp(waterDrainedY, waterFullY, fillRatio);

            if (waterPlaneObj != null)
            {
                waterPlaneObj.transform.position = new Vector3(waterPlaneObj.transform.position.x, currentWaterY, waterPlaneObj.transform.position.z);
                Renderer r = waterPlaneObj.GetComponent<Renderer>();
                if (r != null && r.material != null)
                {
                    Color waterCol = new Color(0.06f, 0.18f, 0.22f, Mathf.Lerp(0f, 0.65f, fillRatio));
                    if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", waterCol);
                    r.material.color = waterCol;
                }
            }

            if (currentDrainageTime <= 0f)
            {
                FinishDrainage();
            }
        }

        CheckHatchInteraction();
    }

    private void CheckConsoleInteraction()
    {
        if (escapeState != EscapeState.Idle || activeConsoleObj == null) return;

        float dist = Vector3.Distance(activeConsoleObj.transform.position, Camera.main.transform.position);
        if (dist <= 3.5f && InteractionFocusManager.IsFocused(activeConsoleObj, 3.5f))
        {
            if (Input.GetKeyDown(KeyCode.E) || MobileInput.GetKeyDown(KeyCode.E) || MobileInput.ePressedDown)
            {
                MobileInput.ePressedDown = false;
                if (activatedSubGenCount >= 3)
                {
                    StartWaterDrainage();
                }
                else
                {
                    PlayerMonologueManager.ShowLocalized("monologue_tunnels_need_subgens", 4.0f, activatedSubGenCount);
                }
            }
        }
    }

    public void StartWaterDrainage()
    {
        if (escapeState != EscapeState.Idle) return;

        escapeState = EscapeState.Draining;
        currentDrainageTime = drainageDuration;

        // 1. Sonido de impacto inicial
        AudioClip impactClip = Resources.Load<AudioClip>("Audio/Tuneles/Apagon_Sonido");
        if (impactClip == null) impactClip = Resources.Load<AudioClip>("Apagon_Sonido");
        if (impactClip != null && activeConsoleObj != null)
        {
            AudioSource.PlayClipAtPoint(impactClip, activeConsoleObj.transform.position, 1.0f);
        }

        // 2. Sirena de evacuación/bomba
        AudioClip sirenClip = Resources.Load<AudioClip>("Audio/Tuneles/FloodSiren");
        if (sirenClip == null) sirenClip = Resources.Load<AudioClip>("FloodSiren");
        if (sirenClip != null && activeConsoleObj != null)
        {
            pumpAudioSource = activeConsoleObj.GetComponent<AudioSource>();
            if (pumpAudioSource == null) pumpAudioSource = activeConsoleObj.AddComponent<AudioSource>();
            pumpAudioSource.clip = sirenClip;
            pumpAudioSource.loop = false; // Sonar solo una vez como en el código viejo
            pumpAudioSource.volume = 0.35f;
            pumpAudioSource.Play();
        }
    }

    private void FinishDrainage()
    {
        escapeState = EscapeState.Ready;

        if (pumpAudioSource != null) pumpAudioSource.Stop();

        // 1. Sonido de éxito
        AudioClip successClip = Resources.Load<AudioClip>("Audio/Hospital/successSound");
        if (successClip == null) successClip = Resources.Load<AudioClip>("successSound");
        if (successClip != null && activeConsoleObj != null)
        {
            AudioSource.PlayClipAtPoint(successClip, activeConsoleObj.transform.position, 1.0f);
        }

        // 2. Apagar MeshRenderer y BoxCollider y reposicionar a -500 Y el waterPlaneObj al finalizar el drenaje
        if (waterPlaneObj != null)
        {
            var mr = waterPlaneObj.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;
            var bc = waterPlaneObj.GetComponent<BoxCollider>();
            if (bc != null) bc.enabled = false;
            waterPlaneObj.transform.position = new Vector3(waterPlaneObj.transform.position.x, -500f, waterPlaneObj.transform.position.z);
        }

        if (activeHatchObj != null)
        {
            Renderer rend = activeHatchObj.GetComponent<Renderer>();
            if (rend != null && rend.material != null)
            {
                rend.material.color = Color.green;
                if (rend.material.HasProperty("_EmissionColor"))
                    rend.material.SetColor("_EmissionColor", Color.green * 3f);
            }
        }

        PlayerMonologueManager.ShowLocalized("monologue_tunnels_water_drained", 5.0f);
    }

    private void CheckHatchInteraction()
    {
        if (escapeState != EscapeState.Ready || activeHatchObj == null || exitReached) return;

        // Medir distancia horizontal plana para que la altura de la cámara no afecte
        Vector3 playerPos = Camera.main.transform.position;
        Vector3 exitPos = activeHatchObj.transform.position;
        float distExit = Vector3.Distance(new Vector3(playerPos.x, 0f, playerPos.z), new Vector3(exitPos.x, 0f, exitPos.z));

        if (distExit < 4.2f)
        {
            bool isHoldingExit = MobileInput.GetKey(KeyCode.E) || Input.GetKey(KeyCode.E) || MobileInput.ePressed;
            if (isHoldingExit)
            {
                interactionTimer = Mathf.MoveTowards(interactionTimer, 2f, Time.deltaTime);
            }
            else
            {
                interactionTimer = Mathf.MoveTowards(interactionTimer, 0f, Time.deltaTime * 2.5f);
            }

            if (interactionTimer >= 2f)
            {
                exitReached = true;
                interactionTimer = 0f;

                // Desactivar controles del jugador inmediatamente al ganar para evitar que siga moviéndose o interactuando
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    var fp = playerObj.GetComponent<StarterAssets.FirstPersonController>();
                    if (fp == null) fp = playerObj.GetComponentInChildren<StarterAssets.FirstPersonController>();
                    if (fp != null) fp.enabled = false;

                    var cc = playerObj.GetComponent<CharacterController>();
                    if (cc == null) cc = playerObj.GetComponentInParent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                }

                // Desactivar al Fenómeno si está en escena para que no ataque durante la victoria
                var monsters = FindObjectsOfType<PhenomenonAIController>();
                foreach (var m in monsters)
                {
                    m.enabled = false;
                }

                StartCoroutine(HandleVictory());
            }
        }
        else
        {
            interactionTimer = Mathf.MoveTowards(interactionTimer, 0f, Time.deltaTime * 2.5f);
        }
    }

    private IEnumerator HandleVictory()
    {
        float elapsed = 0f;
        float duration = 1.5f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            victoryFadeAlpha = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }
        victoryFadeAlpha = 1f;

        Time.timeScale = 0f;
        MobileInput.SetCursorState(false);

        AudioClip exitClip = Resources.Load<AudioClip>("Audio/Tuneles/SonidoEscape");
        if (exitClip != null) AudioSource.PlayClipAtPoint(exitClip, Camera.main.transform.position, 1.0f);

        victoryStep = 1;
        // Guardar progreso: Nivel 2 completado, desbloquea Nivel 3 (Depósito Industrial)
        SaveManager.MarkTunnelsCompleted();
        Debug.Log("[TunnelsFixedMapLogic] 🏆 ¡Nivel 2 (Túneles) completado! Nivel 3 (Depósito Industrial) desbloqueado.");

        yield return StartCoroutine(FadeVictoryStepText(4.2f));
        victoryStep = 2;
        yield return StartCoroutine(FadeVictoryStepText(3.2f));
        victoryStep = 3;
        yield return StartCoroutine(FadeVictoryStepText(4.5f));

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

    private IEnumerator FadeVictoryStepText(float displayTime)
    {
        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            victoryStepAlpha = Mathf.Clamp01(t / 0.6f);
            yield return null;
        }
        victoryStepAlpha = 1f;
        yield return new WaitForSecondsRealtime(displayTime);
        t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            victoryStepAlpha = Mathf.Clamp01(1f - (t / 0.6f));
            yield return null;
        }
        victoryStepAlpha = 0f;
    }

    private void OnGUI()
    {
        // ─── PANTALLA DE VICTORIA Y DESBLOQUEO (NIVEL 2: TÚNELES) ───────────────
        if (victoryStep > 0)
        {
            if (fadeBlackTex == null)
            {
                fadeBlackTex = MakeTex(2, 2, Color.black);
            }

            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0f;

            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), fadeBlackTex);

            GUI.color = new Color(1f, 1f, 1f, victoryStepAlpha);

            LocalizationManager.Idioma lang = LocalizationManager.Idioma.ESPAÑOL;
            if (LocalizationManager.Instance != null)
            {
                lang = LocalizationManager.Instance.GetIdiomaActual();
            }

            float sWidth = Screen.width;
            float sHeight = Screen.height;

            if (victoryStep == 1)
            {
                GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
                titleStyle.alignment = TextAnchor.MiddleCenter;
                titleStyle.fontStyle = FontStyle.Bold;
                titleStyle.fontSize = Mathf.RoundToInt(sHeight * 0.055f);
                titleStyle.normal.textColor = Color.white;

                GUIStyle subStyle = new GUIStyle(GUI.skin.label);
                subStyle.alignment = TextAnchor.MiddleCenter;
                subStyle.fontStyle = FontStyle.Bold;
                subStyle.fontSize = Mathf.RoundToInt(sHeight * 0.038f);
                subStyle.normal.textColor = new Color(0.3f, 0.95f, 0.4f);

                string winTitle = "¡NIVEL 2: TÚNELES COMPLETADO!";
                string unlockSub = "¡NIVEL 3: DEPÓSITO INDUSTRIAL DESBLOQUEADO!";

                if (lang == LocalizationManager.Idioma.ENGLISH)
                {
                    winTitle = "LEVEL 2: FLOODED TUNNELS COMPLETED!";
                    unlockSub = "LEVEL 3: INDUSTRIAL DEPOT UNLOCKED!";
                }
                else if (lang == LocalizationManager.Idioma.PORTUGUES)
                {
                    winTitle = "NÍVEL 2: TÚNEIS INUNDADOS CONCLUÍDO!";
                    unlockSub = "NÍVEL 3: DEPÓSITO INDUSTRIAL DESBLOQUEADO!";
                }
                else if (lang == LocalizationManager.Idioma.РУССКИЙ)
                {
                    winTitle = "УРОВЕНЬ 2: ТОННЕЛИ ПРОЙДЕНЫ!";
                    unlockSub = "УРОВЕНЬ 3: ПРОМЫШЛЕННЫЙ СКЛАД РАЗБЛОКИРОВАН!";
                }

                GUI.Label(new Rect(0f, sHeight * 0.38f, sWidth, sHeight * 0.10f), winTitle, titleStyle);
                GUI.Label(new Rect(0f, sHeight * 0.50f, sWidth, sHeight * 0.08f), unlockSub, subStyle);
            }
            else if (victoryStep == 2)
            {
                GUIStyle style = new GUIStyle(GUI.skin.label);
                style.alignment = TextAnchor.MiddleCenter;
                style.fontStyle = FontStyle.Bold;
                style.fontSize = Mathf.RoundToInt(sHeight * 0.065f);
                style.normal.textColor = new Color(0.95f, 0.85f, 0.4f);

                string thanksMsg = "¡GRACIAS POR JUGAR!";
                if (lang == LocalizationManager.Idioma.ENGLISH) thanksMsg = "THANK YOU FOR PLAYING!";
                else if (lang == LocalizationManager.Idioma.PORTUGUES) thanksMsg = "OBRIGADO POR JOGAR!";
                else if (lang == LocalizationManager.Idioma.РУССКИЙ) thanksMsg = "СПАСИБО ЗА ИГРУ!";

                GUI.Label(new Rect(0f, 0f, sWidth, sHeight), thanksMsg, style);
            }
            else if (victoryStep == 3)
            {
                GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
                headerStyle.alignment = TextAnchor.MiddleCenter;
                headerStyle.fontStyle = FontStyle.Bold;
                headerStyle.fontSize = Mathf.RoundToInt(sHeight * 0.045f);
                headerStyle.normal.textColor = new Color(0.9f, 0.9f, 0.95f);

                string devTitle = "SIGUE EL DESARROLLO Y NOVEDADES EN:";
                if (lang == LocalizationManager.Idioma.ENGLISH) devTitle = "FOLLOW DEVELOPMENT & UPDATES AT:";
                else if (lang == LocalizationManager.Idioma.PORTUGUES) devTitle = "SIGA O DESENVOLVIMENTO EM:";
                else if (lang == LocalizationManager.Idioma.РУССКИЙ) devTitle = "СЛЕДИТЕ ЗА РАЗРАБОТКОЙ И НОВОСТЯМИ:";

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

        if (HUDVisibility.ShouldHideGameplayHUD() || Time.timeScale == 0f) return;

        DrawSubgeneratorsHUD();

        if (escapeState == EscapeState.Idle && activeConsoleObj != null)
        {
            float dist = Vector3.Distance(activeConsoleObj.transform.position, Camera.main.transform.position);
            if (dist <= 3.5f && InteractionFocusManager.IsFocused(activeConsoleObj, 3.5f))
            {
                string consolePrompt = "[E] Presurizar Consola de Bombeo";
                if (LocalizationManager.Instance != null)
                {
                    consolePrompt = LocalizationManager.Instance.GetIdiomaActual() switch
                    {
                        LocalizationManager.Idioma.ENGLISH   => "[E] Pressurize Pump Console",
                        LocalizationManager.Idioma.PORTUGUES => "[E] Pressurizar Console de Bombeamento",
                        LocalizationManager.Idioma.РУССКИЙ   => "[E] Запустить насосную консоль",
                        _                                    => "[E] Presurizar Consola de Bombeo"
                    };
                }
                DrawPrompt(consolePrompt);
            }
        }
        else if (escapeState == EscapeState.Ready && activeHatchObj != null)
        {
            Vector3 playerPos = Camera.main.transform.position;
            Vector3 exitPos = activeHatchObj.transform.position;
            float distExit = Vector3.Distance(new Vector3(playerPos.x, 0f, playerPos.z), new Vector3(exitPos.x, 0f, exitPos.z));
            if (distExit < 4.2f)
            {
                string holdPrompt = PlatformUI.IsMobile ? "MANTÉN PARA ESCAPAR" : "MANTÉN [E] PARA ESCAPAR";
                if (LocalizationManager.Instance != null)
                {
                    holdPrompt = LocalizationManager.Instance.GetIdiomaActual() switch
                    {
                        LocalizationManager.Idioma.ENGLISH   => PlatformUI.IsMobile ? "HOLD TO ESCAPE" : "HOLD [E] TO ESCAPE",
                        LocalizationManager.Idioma.PORTUGUES => PlatformUI.IsMobile ? "SEGURE PARA ESCAPAR" : "SEGURE [E] PARA ESCAPAR",
                        LocalizationManager.Idioma.РУССКИЙ   => PlatformUI.IsMobile ? "УДЕРЖИВАЙТЕ ДЛЯ ПОБЕГА" : "УДЕРЖИВАЙТЕ [E] ДЛЯ ПОБЕГА",
                        _                                    => PlatformUI.IsMobile ? "MANTÉN PARA ESCAPAR" : "MANTÉN [E] PARA ESCAPAR"
                    };
                }
                DrawPrompt(holdPrompt, interactionTimer / 2f);
            }
        }

        // --- CÓDIGO VIEJO DE LA EVACUACIÓN DE AGUA (ALARMA DE SISTEMA) ---
        if (escapeState == EscapeState.Draining || escapeState == EscapeState.Ready)
        {
            // Ocultar la alarma si el jugador está leyendo una nota de lore o tiene la libreta abierta
            bool isReadingLore = false;
            foreach (var note in Object.FindObjectsOfType<LoreNoteItem>())
            {
                if (note != null && note.IsReading)
                {
                    isReadingLore = true;
                    break;
                }
            }
            bool notepadOpen = NotepadUIManager.IsOpen;

            if (!isReadingLore && !notepadOpen)
            {
                if (alarmBgTex == null) alarmBgTex = MakeTex(2, 2, new Color(0.08f, 0.01f, 0.01f, 0.85f));
                if (alarmBorderTex == null) alarmBorderTex = MakeTex(2, 2, new Color(1f, 0.2f, 0.2f, 0.9f));
                if (alarmProgressTex == null) alarmProgressTex = MakeTex(2, 2, new Color(0.9f, 0.1f, 0.1f, 1f));
                if (progressRemainingTex == null) progressRemainingTex = MakeTex(2, 2, new Color(0.2f, 0.05f, 0.05f, 0.6f));

                // Aplicar el mismo escalado de matriz HUDScale anclado en la esquina superior derecha
                float hudScale = PlayerPrefs.GetFloat("HUDScale", 1.25f);
                Matrix4x4 oldMat = GUI.matrix;
                if (hudScale != 1.0f)
                {
                    Vector2 pivot = new Vector2(Screen.width - 25f, 25f);
                    GUIUtility.ScaleAroundPivot(new Vector2(hudScale, hudScale), pivot);
                }

                float boxWidth = 320f;
                float boxHeight = 130f;
                float boxX = (float)Screen.width - boxWidth - 110f;
                float boxY = 25f;

                GUI.DrawTexture(new Rect(boxX, boxY, boxWidth, boxHeight), alarmBgTex);
                GUI.DrawTexture(new Rect(boxX, boxY, boxWidth, 3f), alarmBorderTex);
                GUI.DrawTexture(new Rect(boxX, boxY + boxHeight - 3f, boxWidth, 3f), alarmBorderTex);
                GUI.DrawTexture(new Rect(boxX, boxY, 3f, boxHeight), alarmBorderTex);
                GUI.DrawTexture(new Rect(boxX + boxWidth - 3f, boxY, 3f, boxHeight), alarmBorderTex);

                if (escapeState == EscapeState.Draining)
                {
                    // LÍNEA 1: TÍTULO Y BOMBA
                    string alarmText = Loc.Get("tunnels_alarm").Replace("[!]", "").Trim();
                    GUI.Label(new Rect(boxX + 12f, boxY + 10f, 165f, 22f), ((Time.time % 0.8f < 0.4f) ? "[!] " : "    ") + alarmText, new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 12,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.red },
                        alignment = TextAnchor.MiddleLeft
                    });

                    GUI.Label(new Rect(boxX + boxWidth - 150f, boxY + 10f, 140f, 22f), Loc.Get("tunnels_pump_active"), new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 9,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(1f, 0.6f, 0.6f, 0.8f) },
                        alignment = TextAnchor.MiddleRight
                    });

                    // LÍNEA 2: BARRA DE PROGRESO
                    float barWidth = boxWidth - 30f;
                    float barHeight = 14f;
                    float barX = boxX + 15f;
                    float barY = boxY + 38f;
                    GUI.DrawTexture(new Rect(barX, barY, barWidth, barHeight), progressRemainingTex);
                    float fillRatio = Mathf.Clamp01(currentDrainageTime / drainageDuration);
                    GUI.DrawTexture(new Rect(barX, barY, barWidth * (1f - fillRatio), barHeight), alarmProgressTex);
                    GUI.DrawTexture(new Rect(barX, barY, barWidth, 1f), alarmBorderTex);
                    GUI.DrawTexture(new Rect(barX, barY + barHeight - 1f, barWidth, 1f), alarmBorderTex);
                    GUI.DrawTexture(new Rect(barX, barY, 1f, barHeight), alarmBorderTex);
                    GUI.DrawTexture(new Rect(barX + barWidth - 1f, barY, 1f, barHeight), alarmBorderTex);

                    // LÍNEA 3: EVACUANDO AGUA Y TIEMPO RESTANTE
                    GUI.Label(new Rect(boxX + 15f, boxY + 58f, boxWidth - 30f, 22f), Loc.Get("tunnels_evacuating") + ((Time.time % 1.2f < 0.4f) ? "." : ((Time.time % 1.2f < 0.8f) ? ".." : "...")), new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 11,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.white },
                        alignment = TextAnchor.MiddleLeft
                    });

                    GUI.Label(new Rect(boxX + 15f, boxY + 58f, boxWidth - 30f, 22f), Loc.Format("tunnels_time_remaining", Mathf.CeilToInt(currentDrainageTime)), new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 11,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.red },
                        alignment = TextAnchor.MiddleRight
                    });

                    // LÍNEA 4: ADVERTENCIA INFESTACIÓN
                    GUI.Label(new Rect(boxX + 15f, boxY + 92f, boxWidth - 30f, 25f), Loc.Get("tunnels_infestation"), new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 9,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(1f, 0.3f, 0.3f, 0.9f) },
                        alignment = TextAnchor.MiddleCenter
                    });
                }
                else if (escapeState == EscapeState.Ready)
                {
                    // ESTADO COMPLETADO: ALERTA DE EVACUACIÓN / BUSCAR SALIDA
                    bool blink = Time.time % 0.8f < 0.4f;

                    // LÍNEA 1: SISTEMA DRENADO Y ESCOTILLA ABIERTA
                    string drainedText = Loc.Get("tunnels_drained").Replace("[!]", "").Trim();
                    GUI.Label(new Rect(boxX + 12f, boxY + 12f, 180f, 25f), (blink ? "[!] " : "    ") + drainedText, new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 12,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.green },
                        alignment = TextAnchor.MiddleLeft
                    });

                    GUI.Label(new Rect(boxX + boxWidth - 145f, boxY + 12f, 135f, 25f), Loc.Get("tunnels_hatch_open"), new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 10,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.yellow },
                        alignment = TextAnchor.MiddleRight
                    });

                    // MENSAJE PARPADEANTE DE INSTRUCCIÓN DE SALIDA
                    GUI.Label(new Rect(boxX + 15f, boxY + 48f, boxWidth - 30f, 35f), Loc.Get("tunnels_drained_msg"), new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 12,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.white },
                        alignment = TextAnchor.MiddleCenter
                    });

                    string evacNow = Loc.Get("tunnels_evacuate_now").Trim();
                    GUI.Label(new Rect(boxX + 15f, boxY + 92f, boxWidth - 30f, 25f), (blink ? $"[!] {evacNow} [!]" : $"    {evacNow}    "), new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 10,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(1f, 0.8f, 0.2f, 1f) },
                        alignment = TextAnchor.MiddleCenter
                    });
                }

                if (hudScale != 1.0f)
                {
                    GUI.matrix = oldMat;
                }
            }
        }

    }

    private void DrawPrompt(string text, float progress = -1f)
    {
        Color accent = progress >= 0f ? new Color(1f, 0.88f, 0.25f) : new Color(0.35f, 0.85f, 1f);
        InteractionPromptUI.DrawPrompt(text, accent, showActionBadge: true, yOffsetFromBottom: 120f, holdProgress: progress);
    }

    private Texture2D MakeTex(int width, int height, Color col)
    {
        Color[] array = new Color[width * height];
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = col;
        }
        Texture2D texture2D = new Texture2D(width, height);
        texture2D.SetPixels(array);
        texture2D.Apply();
        return texture2D;
    }

    private void DrawSubgeneratorsHUD()
    {
        if (activeSubGenerators == null || activeSubGenerators.Count == 0) return;

        GUIStyle genStyle = new GUIStyle(GUI.skin.label);
        genStyle.fontSize = 14;
        genStyle.fontStyle = FontStyle.Bold;
        genStyle.alignment = TextAnchor.MiddleRight;

        int width = 120;
        int height = (activeSubGenerators.Count * 24) + 6;
        float xPos = Screen.width - width - 25;
        float yPos = 120f; // Ubicado a la derecha, debajo del icono del bloc de notas

        Rect hudRect = new Rect(xPos, yPos, width, height);

        GUI.color = new Color(0.0f, 0.05f, 0.1f, 0.65f);
        GUI.DrawTexture(hudRect, Texture2D.whiteTexture);
        GUI.color = Color.white;

        float offset = yPos + 3;
        foreach (var sub in activeSubGenerators)
        {
            if (sub == null) continue;

            genStyle.normal.textColor = sub.isOn ? new Color(0.2f, 0.95f, 0.3f) : new Color(1.0f, 0.25f, 0.25f);
            GUI.Label(new Rect(xPos + 5, offset, width - 15, 22), $"Gen {sub.subgeneratorLetter}  ●", genStyle);
            offset += 24;
        }
    }
}
