using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class TutorialMapLogic : MonoBehaviour
{
    public static TutorialMapLogic Instance { get; private set; }

    [Header("Referencias Generales")]
    [Tooltip("El punto donde el jugador aparecerá al iniciar el tutorial.")]
    public Transform pointStartRespawn;

    [Header("Progreso del Tutorial")]
    public int currentStep = 0; // 0=Inicio, 1=Apagón/Subgeneradores, 2=FuseBox, 3=Tarjeta/Teclado, 4=Completado
    public bool isVictoryActive = false;

    private List<SubGenerator> subgens = new List<SubGenerator>();
    private PowerBox powerBox;
    private Transform playerTransform;

    private void Awake()
    {
        Instance = this;
        // No sobrescribir SelectedCharacter en PlayerPrefs para respetar la elección (Ethan/Nora) del jugador al volver al menú
    }

    private void Start()
    {
        // Asegurar que el menú de pausa (PauseMenuManager) esté presente
        if (FindFirstObjectByType<PauseMenuManager>() == null)
        {
            GameObject pMenu = new GameObject("[PauseMenuManager]");
            pMenu.AddComponent<PauseMenuManager>();
        }

        SetupPlayerSpawn();
        FindTutorialElements();
        SetupTutorialNotepadAndKeypad();

        // Aplicar configuraciones guardadas de audio, sensibilidad y gráficos
        GameManager.AplicarConfiguracionesGuardadas();

        // Iniciar secuencia del tutorial guiado
        StartCoroutine(TutorialSequenceRoutine());
    }

    private void OnDestroy()
    {
        // Limpiar datos de libreta estáticos al salir del tutorial
        NotepadUIManager.ResetNotepadData();
    }

    private void SetupTutorialNotepadAndKeypad()
    {
        // Resetear e inicializar 6 de los 7 dígitos en la Libreta [TAB]
        NotepadUIManager.ResetNotepadData();

        string tutorialCode = "7482195";

        for (int i = 0; i < 6; i++)
        {
            NotepadUIManager.foundNotes[i] = int.Parse(tutorialCode[i].ToString());
        }
        NotepadUIManager.foundNotes[6] = -1; // 7mo dígito libre para recoger la nota en el tutorial

        // Configurar Teclado Numérico con el código 7482195
        KeypadController keypad = FindFirstObjectByType<KeypadController>();
        if (keypad != null)
        {
            keypad.correctCode = tutorialCode;
        }

        // Configurar las notas de papel en el tutorial para que otorguen el 7mo dígito faltante (Dígito #7 es 5)
        NoteItem[] notes = FindObjectsByType<NoteItem>(FindObjectsSortMode.None);
        foreach (var note in notes)
        {
            if (note != null)
            {
                note.digitPosition = 7;
                note.digitValue = 5;
            }
        }

        // Bloquear la puerta que requiere el Teclado Numérico para abrirse
        if (keypad != null && keypad.targetProceduralDoor != null)
        {
            keypad.targetProceduralDoor.isLocked = true;
        }
        else
        {
            ProceduralDoorInteract[] doors = FindObjectsByType<ProceduralDoorInteract>(FindObjectsSortMode.None);
            foreach (var door in doors)
            {
                if (door != null && keypad != null)
                {
                    float distToKeypad = Vector3.Distance(door.transform.position, keypad.transform.position);
                    if (distToKeypad < 4.0f)
                    {
                        door.isLocked = true;
                        keypad.targetProceduralDoor = door;
                    }
                }
            }
        }
    }

    private void SetupPlayerSpawn()
    {
        if (pointStartRespawn == null)
        {
            GameObject pStart = GameObject.Find("StartGame");
            if (pStart != null) pointStartRespawn = pStart.transform;
        }

        // Buscar NestedParent_Unpack (el verdadero prefab del jugador) o PlayerMale
        GameObject playerObj = GameObject.Find("NestedParent_Unpack");
        if (playerObj == null) playerObj = GameObject.Find("PlayerMale");
        if (playerObj == null) playerObj = GameObject.FindWithTag("Player");

        var fpc = FindFirstObjectByType<StarterAssets.FirstPersonController>();
        if (fpc != null) playerObj = fpc.gameObject;

        if (playerObj != null)
        {
            playerObj.SetActive(true);

            // Asegurar que todos los objetos padres (como PlayerMale) estén activos
            Transform pCurr = playerObj.transform.parent;
            while (pCurr != null)
            {
                pCurr.gameObject.SetActive(true);
                pCurr = pCurr.parent;
            }

            // Forzar activación de todas las cámaras pertenecientes al jugador
            Camera[] allPlayerCams = playerObj.GetComponentsInChildren<Camera>(true);
            if (allPlayerCams.Length == 0 && playerObj.transform.parent != null)
            {
                allPlayerCams = playerObj.transform.parent.GetComponentsInChildren<Camera>(true);
            }

            foreach (Camera cam in allPlayerCams)
            {
                if (cam != null)
                {
                    cam.gameObject.SetActive(true);
                    cam.enabled = true;
                    cam.tag = "MainCamera";
                }
            }

            // Si aún no hay cámara principal detectada por Unity, activar el objeto 'MainCamera' dentro de NestedParent_Unpack
            if (Camera.main == null)
            {
                Transform mainCamTrans = playerObj.transform.Find("MainCamera");
                if (mainCamTrans == null && playerObj.transform.parent != null)
                    mainCamTrans = playerObj.transform.parent.Find("MainCamera");

                if (mainCamTrans != null)
                {
                    mainCamTrans.gameObject.SetActive(true);
                    Camera c = mainCamTrans.GetComponent<Camera>();
                    if (c == null) c = mainCamTrans.gameObject.AddComponent<Camera>();
                    c.enabled = true;
                    c.tag = "MainCamera";
                }
            }

            if (pointStartRespawn != null)
            {
                playerTransform = playerObj.transform;

                CharacterController cc = playerObj.GetComponent<CharacterController>();
                if (cc == null) cc = playerObj.GetComponentInParent<CharacterController>();
                if (cc == null) cc = playerObj.GetComponentInChildren<CharacterController>();

                if (cc != null) cc.enabled = false;

                float bestYaw = ComputeOpenSpawnYaw(pointStartRespawn.position, pointStartRespawn.eulerAngles.y);
                Quaternion spawnRot = Quaternion.Euler(0f, bestYaw, 0f);
                playerObj.transform.position = pointStartRespawn.position;
                playerObj.transform.rotation = spawnRot;
                Physics.SyncTransforms();

                if (cc != null) cc.enabled = true;

                if (fpc != null) fpc.ResetCameraRotation(bestYaw);
            }
        }
    }

    /// <summary>
    /// Orienta al jugador hacia la puerta más cercana o el espacio abierto más largo para evitar aparecer mirando una pared.
    /// </summary>
    private static float ComputeOpenSpawnYaw(Vector3 spawnPos, float fallbackYaw)
    {
        Vector3 eyeOrigin = spawnPos + Vector3.up * 1.25f;
        int wallMask = ~(1 << 8); // Ignorar capa del jugador

        // 1. Si hay una puerta en la habitación inicial visible sin pared de por medio, mirar hacia ella
        ProceduralDoorInteract[] doors = FindObjectsByType<ProceduralDoorInteract>(FindObjectsSortMode.None);
        float nearestDoorDist = 9.0f;
        Vector3 bestDoorDir = Vector3.zero;
        foreach (var door in doors)
        {
            if (door == null) continue;
            Vector3 toDoor = door.transform.position - spawnPos;
            toDoor.y = 0f;
            float d = toDoor.magnitude;
            if (d > 1.0f && d < nearestDoorDist)
            {
                Vector3 dir = toDoor / d;
                RaycastHit hit;
                if (!Physics.Raycast(eyeOrigin, dir, out hit, d - 0.6f, wallMask, QueryTriggerInteraction.Ignore) ||
                    hit.transform.IsChildOf(door.transform) || door.transform.IsChildOf(hit.transform))
                {
                    nearestDoorDist = d;
                    bestDoorDir = dir;
                }
            }
        }
        if (bestDoorDir.sqrMagnitude > 0.01f)
        {
            return Quaternion.LookRotation(bestDoorDir).eulerAngles.y;
        }

        // 2. Respaldo: elegir la dirección cardinal/diagonal con mayor distancia libre antes de una pared
        float bestYaw = fallbackYaw;
        float bestClearance = -1f;
        for (int i = 0; i < 12; i++)
        {
            float yaw = i * 30f;
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            RaycastHit hit;
            float dist = Physics.Raycast(eyeOrigin, dir, out hit, 14f, wallMask, QueryTriggerInteraction.Ignore) ? hit.distance : 14f;
            if (dist > bestClearance)
            {
                bestClearance = dist;
                bestYaw = yaw;
            }
        }
        return bestYaw;
    }

    private void FindTutorialElements()
    {
        subgens.Clear();

        // 1. Buscar o auto-configurar los Subgeneradores en la escena (Gen (9), Gen (10), etc.)
        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        List<GameObject> genObjs = new List<GameObject>();

        foreach (Transform t in allTransforms)
        {
            if (t == null) continue;
            string n = t.name.ToLower();
            if (n.Contains("gen (") || n.Contains("subgenerator") || n.Equals("gen") || n.StartsWith("gen_"))
            {
                if (!genObjs.Contains(t.gameObject) && !n.Contains("canvas") && !n.Contains("manager") && !n.Contains("powerbox"))
                {
                    genObjs.Add(t.gameObject);
                }
            }
        }

        string[] genLetters = new string[] { "A", "B", "C", "D" };
        for (int i = 0; i < genObjs.Count; i++)
        {
            GameObject gObj = genObjs[i];
            SubGenerator subGen = gObj.GetComponent<SubGenerator>();
            if (subGen == null) subGen = gObj.GetComponentInParent<SubGenerator>();
            if (subGen == null)
            {
                subGen = gObj.AddComponent<SubGenerator>();
            }

            subGen.generatorName = (i < genLetters.Length) ? genLetters[i] : (i + 1).ToString();
            subGen.subgeneratorLetter = subGen.generatorName;
            subGen.isOn = false;

            // Asegurar que el subgenerador tenga un BoxCollider para raycast e interacción sin bloquear el paso
            Collider col = gObj.GetComponent<Collider>();
            if (col == null)
            {
                BoxCollider bc = gObj.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(2.2f, 2.4f, 2.2f);
                bc.center = new Vector3(0f, 1.0f, 0f);
            }
            else
            {
                col.isTrigger = true;
            }

            if (!subgens.Contains(subGen))
            {
                subgens.Add(subGen);
            }
        }

        // Si no encontró por nombre, buscar por tipo directo
        if (subgens.Count == 0)
        {
            SubGenerator[] foundSubgens = FindObjectsByType<SubGenerator>(FindObjectsSortMode.None);
            subgens.AddRange(foundSubgens);
        }

        powerBox = FindFirstObjectByType<PowerBox>();
        SetupDoors();
        SetupDrawersKeycardsAndBatteries();
    }

    private void SetupDrawersKeycardsAndBatteries()
    {
        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);

        // 1. Configurar Baterías (BatteryItem) en la escena
        foreach (Transform t in allTransforms)
        {
            if (t == null) continue;
            string n = t.name.ToLower();
            if (n.Contains("battery") || n.Contains("bateria") || n.Contains("pilas") || n.Contains("pila"))
            {
                if (!n.Contains("canvas") && !n.Contains("ui") && !n.Contains("controller"))
                {
                    BatteryItem bat = t.GetComponent<BatteryItem>();
                    if (bat == null) bat = t.gameObject.AddComponent<BatteryItem>();
                    bat.interactDistance = 2.5f;

                    BoxCollider col = t.GetComponent<BoxCollider>();
                    if (col == null) col = t.gameObject.AddComponent<BoxCollider>();
                    col.isTrigger = true;
                    col.size = new Vector3(0.4f, 0.4f, 0.4f);
                }
            }
        }

        // 2. Configurar Tarjeta de Acceso (KeycardItem)
        KeycardItem keycard = FindFirstObjectByType<KeycardItem>();
        GameObject keycardObj = keycard != null ? keycard.gameObject : null;

        if (keycardObj == null)
        {
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.name.ToLower();
                if (n.Contains("keycard") || n.Contains("tarjeta") || n.Contains("access") || n.Contains("card") || n.Contains("elevator"))
                {
                    if (!n.Contains("canvas") && !n.Contains("ui") && !n.Contains("controller") && !n.Contains("manager") && !n.Contains("door"))
                    {
                        keycardObj = t.gameObject;
                        if (t.GetComponent<KeycardItem>() == null) t.gameObject.AddComponent<KeycardItem>();
                        break;
                    }
                }
            }
        }

        // 3. Configurar Cajones de Escritorio (DrawerInteract) de forma determinista
        ModularHospital.DrawerInteract drawer = null;
        if (keycardObj != null)
        {
            drawer = keycardObj.GetComponentInParent<ModularHospital.DrawerInteract>();
        }
        if (drawer == null)
        {
            drawer = FindFirstObjectByType<ModularHospital.DrawerInteract>();
        }

        if (drawer == null)
        {
            // Prioridad 1: objeto hijo/padre con nombre específico de cajón ("cajon" / "drawer"), eligiendo el más cercano a la tarjeta
            Transform bestDrawerTrans = null;
            float bestDist = float.MaxValue;

            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.name.ToLower();
                if (n.Contains("canvas") || n.Contains("ui") || n.Contains("room") || n.Contains("wall") || n.Contains("door")) continue;

                if (n.Contains("cajon") || n.Contains("drawer"))
                {
                    float d = keycardObj != null ? Vector3.Distance(t.position, keycardObj.transform.position) : 0f;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestDrawerTrans = t;
                    }
                }
            }

            // Prioridad 2 (solo si no existe ningún objeto de cajón): escritorio/mesa más cercana a la tarjeta
            if (bestDrawerTrans == null)
            {
                foreach (Transform t in allTransforms)
                {
                    if (t == null) continue;
                    string n = t.name.ToLower();
                    if (n.Contains("canvas") || n.Contains("ui") || n.Contains("room") || n.Contains("wall") || n.Contains("door")) continue;

                    if (n.Contains("desk") || n.Contains("mesa"))
                    {
                        float d = keycardObj != null ? Vector3.Distance(t.position, keycardObj.transform.position) : 0f;
                        if (d < bestDist)
                        {
                            bestDist = d;
                            bestDrawerTrans = t;
                        }
                    }
                }
            }

            if (bestDrawerTrans != null)
            {
                drawer = bestDrawerTrans.gameObject.AddComponent<ModularHospital.DrawerInteract>();
            }
        }

        if (drawer != null)
        {
            drawer.interactDistance = 4.5f;
            if (keycardObj != null)
            {
                drawer.keycardInside = keycardObj;
            }

            BoxCollider drawerCol = drawer.GetComponent<BoxCollider>();
            if (drawerCol == null) drawerCol = drawer.gameObject.AddComponent<BoxCollider>();
            drawerCol.isTrigger = true;
            drawerCol.size = new Vector3(0.8f, 0.6f, 0.8f);
            drawerCol.center = new Vector3(0f, 0f, 0.1f);
        }
    }

    private void SetupDoors()
    {
        string[] doorKeywords = new string[] { "p_door_01_", "puerta", "door" };
        string[] doorExcludes = new string[] { "base", "frame", "marco", "hinge", "autohinge", "player", "canvas", "ui" };

        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);

        AudioClip hospOpenSound = Resources.Load<AudioClip>("Audio/Hospital/hospital-opening-door");
        if (hospOpenSound == null) hospOpenSound = Resources.Load<AudioClip>("hospital-opening-door");

        AudioClip hospCloseSound = Resources.Load<AudioClip>("Audio/Hospital/hospital-closing-door");
        if (hospCloseSound == null) hospCloseSound = Resources.Load<AudioClip>("hospital-closing-door");

        foreach (Transform t in allTransforms)
        {
            if (t == null || t.name.Contains("_AutoHinge")) continue;

            Transform root = t.root;
            if (root != null)
            {
                string rName = root.name.ToLower();
                if (rName.Contains("player") || rName.Contains("nestedparent") || root.CompareTag("Player")) continue;
            }

            string n = t.name.ToLower();
            bool matches = false;
            foreach (var kw in doorKeywords)
            {
                if (n.Contains(kw)) { matches = true; break; }
            }
            if (!matches) continue;

            bool excluded = false;
            foreach (var ex in doorExcludes)
            {
                if (n.Contains(ex)) { excluded = true; break; }
            }
            if (excluded) continue;

            ProceduralDoorInteract doorInteract = t.GetComponent<ProceduralDoorInteract>();
            if (doorInteract == null) doorInteract = t.GetComponentInParent<ProceduralDoorInteract>();

            if (doorInteract == null)
            {
                doorInteract = t.gameObject.AddComponent<ProceduralDoorInteract>();
            }

            doorInteract.autoFixCenterPivot = true;
            doorInteract.hingeOnRightSide = true;
            doorInteract.openAngle = -90f;
            doorInteract.interactDistance = 3.2f;
            doorInteract.isLocked = false;
            if (hospOpenSound != null) doorInteract.doorOpenSound = hospOpenSound;
            if (hospCloseSound != null) doorInteract.doorCloseSound = hospCloseSound;
        }
    }

    private IEnumerator TutorialSequenceRoutine()
    {
        // Paso 0: Bienvenida y Movimiento (5 segundos)
        currentStep = 0;
        yield return new WaitForSeconds(5f);

        // Paso 1: Disparar Apagón de Prueba a los 6.5 segundos
        currentStep = 1;
        if (powerBox != null)
        {
            powerBox.TriggerPowerOutage(true);
        }

        // Esperar a que el jugador active todos los subgeneradores
        while (CountActiveSubgens() < subgens.Count)
        {
            yield return new WaitForSeconds(0.5f);
        }

        // Paso 2: Otorgar 1 fusible de regalo para el tutorial y guiar hacia la FuseBox
        currentStep = 2;
        if (powerBox != null)
        {
            powerBox.fusesCount = 1; // Regalamos 1 fusible al jugador para el tutorial
        }

        // Esperar a que la caja de fusibles esté armada y la energía restaurada
        while (powerBox != null && powerBox.isPowerOut)
        {
            yield return new WaitForSeconds(0.5f);
        }

        // Paso 3: Explicación Animada Automática del Cuaderno [TAB]
        currentStep = 3;
        yield return new WaitForSeconds(1.0f);

        // Ocultar monólogos previos para evitar amontonamiento de texto
        if (PlayerMonologueManager.Instance != null)
        {
            PlayerMonologueManager.HideDialogue();
        }

        // Abrir libreta automáticamente e iniciar recorrido guiado animado
        if (NotepadUIManager.Instance != null && !NotepadUIManager.IsOpen)
        {
            NotepadUIManager.Instance.ToggleNotepad();
        }

        isNotebookTutorialActive = true;
        notebookTutorialStep = 0; // Explicar pestaña Clave
        if (NotepadUIManager.Instance != null) NotepadUIManager.Instance.SetActiveTab(0);

        yield return new WaitForSeconds(6.5f);
        notebookTutorialStep = 1; // Explicar pestaña Mapa
        if (NotepadUIManager.Instance != null) NotepadUIManager.Instance.SetActiveTab(1);

        yield return new WaitForSeconds(6.5f);
        notebookTutorialStep = 2; // Explicar pestaña Registros/Lore
        if (NotepadUIManager.Instance != null) NotepadUIManager.Instance.SetActiveTab(2);

        yield return new WaitForSeconds(6.5f);
        notebookTutorialStep = 3; // Finalización del recorrido guiado

        // El jugador ahora puede cerrar libremente el cuaderno
        while (NotepadUIManager.IsOpen)
        {
            yield return new WaitForSeconds(0.3f);
        }
        isNotebookTutorialActive = false;

        // Paso 4: Evacuar / Teclado Numérico
        currentStep = 4;
    }

    public void TriggerTutorialVictory()
    {
        if (isVictoryActive) return;
        isVictoryActive = true;
        currentStep = 5;

        // Congelar inmediatamente el movimiento, la cámara y los controles táctiles antes de la transición
        FreezePlayerForVictory();

        StartCoroutine(VictorySequenceRoutine());
    }

    private void FreezePlayerForVictory()
    {
        // Cerrar libreta o keypad si estuvieran abiertos
        if (NotepadUIManager.Instance != null && NotepadUIManager.IsOpen)
        {
            NotepadUIManager.Instance.CloseNotepad();
        }
        if (KeypadController.AnyKeypadOpen)
        {
            KeypadController.ActiveOpenKeypad.CloseKeypad();
        }

        // Congelar controlador de primera persona e inputs del jugador
        var fpc = FindFirstObjectByType<StarterAssets.FirstPersonController>();
        if (fpc != null)
        {
            fpc.enabled = false;
            var audioSrc = fpc.GetComponent<AudioSource>();
            if (audioSrc != null) audioSrc.Stop();
        }

        var inputs = FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        if (inputs != null)
        {
            inputs.move = Vector2.zero;
            inputs.look = Vector2.zero;
            inputs.sprint = false;
            inputs.cursorLocked = false;
            inputs.cursorInputForLook = false;
        }

        // Ocultar controles táctiles de celular para que la pantalla final se vea limpia
        var mobileCanvas = FindFirstObjectByType<StarterAssets.UICanvasControllerInput>();
        if (mobileCanvas != null)
        {
            mobileCanvas.gameObject.SetActive(false);
        }

        MobileInput.ePressed = false;
        MobileInput.ePressedDown = false;
        MobileInput.fPressed = false;
        MobileInput.fPressedDown = false;
        MobileInput.SetCursorState(false);

        // Congelar el tiempo del juego inmediatamente
        Time.timeScale = 0f;
    }

    private float victoryFadeAlpha = 0f;
    private float victoryContentAlpha = 0f;
    private MenuStyles victoryMenuStyles;
    private GUIStyle vicTagStyle;
    private GUIStyle vicTitleStyle;
    private GUIStyle vicTitleShadowStyle;
    private GUIStyle vicIntroStyle;
    private GUIStyle vicLevelsStyle;
    private GUIStyle vicOutroStyle;

    private IEnumerator VictorySequenceRoutine()
    {
        // Ocultar monólogos o banners secundarios
        if (PlayerMonologueManager.Instance != null)
        {
            PlayerMonologueManager.HideDialogue();
        }

        victoryFadeAlpha = 0f;
        victoryContentAlpha = 0f;

        // 1. Fundido cinematográfico suave a negro (usando unscaledDeltaTime ya que el juego está congelado)
        float elapsed = 0f;
        float fadeDuration = 1.4f;
        while (elapsed < fadeDuration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            victoryFadeAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration));
            yield return null;
        }
        victoryFadeAlpha = 1.0f;

        // 2. Entrada suave del contenido de la tarjeta final
        float contentElapsed = 0f;
        float contentDuration = 0.65f;
        while (contentElapsed < contentDuration)
        {
            contentElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            victoryContentAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(contentElapsed / contentDuration));
            yield return null;
        }
        victoryContentAlpha = 1.0f;

        MobileInput.SetCursorState(false);
    }

    private int CountActiveSubgens()
    {
        int count = 0;
        foreach (var s in subgens)
        {
            if (s != null && s.isOn) count++;
        }
        return count;
    }

    public bool isNotebookTutorialActive = false;
    public int notebookTutorialStep = 0;

    private void OnGUI()
    {
        if (isVictoryActive)
        {
            GUI.depth = -150;
            DrawVictoryScreen();
            return;
        }

        if (isNotebookTutorialActive)
        {
            GUI.depth = -60; // Siempre por encima del cuaderno y el resto del HUD
            DrawNotebookTutorialOverlay();
            return;
        }

        Draw3DTargetMarkers();
        DrawGuidedBanner();
    }

    private void Draw3DTargetMarkers()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        GUIStyle markerStyle = new GUIStyle(GUI.skin.box);
        markerStyle.alignment = TextAnchor.MiddleCenter;
        markerStyle.fontSize = 13;
        markerStyle.fontStyle = FontStyle.Bold;
        markerStyle.normal.textColor = Color.yellow;

        string objTitle = Loc("tut_obj_title", "[ OBJETIVO ]");

        // Marcadores de Subgeneradores en Paso 1 (Apagón)
        if (currentStep == 1)
        {
            string subgenLabel = Loc("tut_obj_subgen", "[SUBGENERADOR]");
            foreach (var s in subgens)
            {
                if (s != null && !s.isOn)
                {
                    Vector3 worldPos = s.transform.position + Vector3.up * 1.6f;
                    Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                    if (screenPos.z > 0f)
                    {
                        float GUIy = Screen.height - screenPos.y;
                        Rect rect = new Rect(screenPos.x - 90, GUIy - 18, 180, 36);
                        GUI.color = new Color(0.1f, 0.1f, 0.1f, 0.85f);
                        GUI.Box(rect, GUIContent.none);
                        GUI.color = Color.yellow;
                        GUI.Label(rect, $"{objTitle}\n{subgenLabel}", markerStyle);
                        GUI.color = Color.white;
                    }
                }
            }
        }
        // Marcador de Caja de Fusibles en Paso 2
        else if (currentStep == 2 && powerBox != null && powerBox.isPowerOut)
        {
            string fuseboxLabel = Loc("tut_obj_fusebox", "[CAJA DE FUSIBLES]");
            Vector3 worldPos = powerBox.transform.position + Vector3.up * 1.3f;
            Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
            if (screenPos.z > 0f)
            {
                float GUIy = Screen.height - screenPos.y;
                Rect rect = new Rect(screenPos.x - 95, GUIy - 18, 190, 36);
                GUI.color = new Color(0.05f, 0.2f, 0.05f, 0.85f);
                GUI.Box(rect, GUIContent.none);
                GUI.color = new Color(0.3f, 1f, 0.4f);
                GUI.Label(rect, $"{objTitle}\n{fuseboxLabel}", markerStyle);
                GUI.color = Color.white;
            }
        }
    }

    private void DrawNotebookTutorialOverlay()
    {
        float sWidth = Screen.width;
        float sHeight = Screen.height;

        GUIStyle guideStyle = new GUIStyle(GUI.skin.box);
        guideStyle.alignment = TextAnchor.MiddleCenter;
        guideStyle.fontSize = Mathf.RoundToInt(sHeight * 0.027f);
        guideStyle.fontStyle = FontStyle.Bold;
        guideStyle.wordWrap = true;
        guideStyle.normal.textColor = new Color(0.25f, 0.95f, 1f);

        string text = "";
        switch (notebookTutorialStep)
        {
            case 0:
                text = Loc("tut_nb_0", "[1] PESTAÑA 1: CLAVE DEL DIRECTOR\nAquí se registran los 7 dígitos encontrados en las notas del hospital para abrir la Oficina del Director.");
                break;
            case 1:
                text = Loc("tut_nb_1", "[2] PESTAÑA 2: PLANO DEL SECTOR\nMuestra la imagen de referencia y el esquema general del mapa de la zona.");
                break;
            case 2:
                text = Loc("tut_nb_2", "[3] PESTAÑA 3: REGISTROS Y LORE\nAlmacena expedientes médicos y diarios de historia encontrados en el complejo.");
                break;
            case 3:
                text = Loc("tut_nb_3", "[*] ¡EXPLICACIÓN COMPLETADA!\nPresiona el botón 'Cerrar' para continuar tu misión.");
                break;
        }

        // Posicionar el recuadro informativo limpio en la franja superior (el cuaderno se ajusta debajo automáticamente)
        float boxW = Mathf.Min(sWidth * 0.62f, 860f);
        float boxH = Mathf.Clamp(sHeight * 0.135f, 76f, 125f);
        Rect rect = new Rect((sWidth - boxW) * 0.5f, 10f, boxW, boxH);

        GUI.color = new Color(0.03f, 0.08f, 0.15f, 0.94f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);

        // Borde sutil cyan
        GUI.color = new Color(0.25f, 0.90f, 1f, 0.65f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height - 2f, rect.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + rect.width - 2f, rect.y, 2f, rect.height), Texture2D.whiteTexture);

        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 4f, rect.width - 28f, rect.height - 8f), text, guideStyle);
    }

    private void DrawGuidedBanner()
    {
        // Si la libreta guiada está activa, ocultar el banner de fondo para no amontonar texto
        if (isNotebookTutorialActive) return;

        float sWidth = Screen.width;
        float sHeight = Screen.height;

        GUIStyle bannerStyle = new GUIStyle(GUI.skin.box);
        bannerStyle.alignment = TextAnchor.MiddleCenter;
        bannerStyle.fontSize = Mathf.RoundToInt(sHeight * 0.026f);
        bannerStyle.fontStyle = FontStyle.Bold;
        bannerStyle.wordWrap = true;
        bannerStyle.normal.textColor = Color.yellow;

        string message = "";
        switch (currentStep)
        {
            case 0:
                message = Loc("tut_step_0", "¡BIENVENIDO AL TUTORIAL!\nUsa el joystick o WASD para moverte y mantén encendida tu linterna. La luz regenera tu cordura.");
                break;
            case 1:
                int activeCount = CountActiveSubgens();
                int totalCount = subgens.Count > 0 ? subgens.Count : 2;
                message = LocFormat("tut_step_1", totalCount, activeCount);
                break;
            case 2:
                message = Loc("tut_step_2", "¡SUBGENERADORES LISTOS!\nTe otorgamos 1 Fusible de repuesto. Ve a la Caja de Fusibles (FuseBox) y presiona [E] para rearmar.");
                if (PlatformUI.IsMobile && !string.IsNullOrEmpty(message))
                {
                    string btnWord = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetIdiomaActual() switch
                    {
                        LocalizationManager.Idioma.ENGLISH   => "the Hand button",
                        LocalizationManager.Idioma.PORTUGUES => "o botão de Mão",
                        LocalizationManager.Idioma.РУССКИЙ   => "кнопку руки",
                        _                                    => "el botón de Mano"
                    } : "el botón de Mano";
                    message = message.Replace("[E]", btnWord);
                }
                break;
            case 3:
                message = Loc("tut_step_3", "¡EXPLICACIÓN DE LIBRETA EN PROGRESO!\nRevisa las pestañas en pantalla.");
                break;
            case 4:
                message = Loc("tut_step_4", "¡ENERGÍA RESTAURADA!\nExplora la habitación, interactúa con la puerta o ingresa la clave en el Teclado para evacuar.");
                break;
            case 5:
                message = Loc("tut_win_title", "¡TUTORIAL COMPLETADO!");
                break;
        }

        if (!string.IsNullOrEmpty(message))
        {
            // Ancho acotado al centro para no pisar el indicador REC (izquierda) ni Fusibles (derecha)
            float boxW = Mathf.Min(sWidth * 0.56f, 780f);
            float boxH = Mathf.Clamp(sHeight * 0.115f, 68f, 115f);
            Rect rect = new Rect((sWidth - boxW) * 0.5f, 20f, boxW, boxH);

            GUI.color = new Color(0.04f, 0.04f, 0.06f, 0.82f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            GUI.color = new Color(1f, 0.85f, 0.25f, 0.55f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1.5f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height - 1.5f, rect.width, 1.5f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 1.5f, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x + rect.width - 1.5f, rect.y, 1.5f, rect.height), Texture2D.whiteTexture);

            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 12f, rect.y + 4f, rect.width - 24f, rect.height - 8f), message, bannerStyle);
        }
    }

    private void EnsureVictoryStyles()
    {
        if (victoryMenuStyles != null) return;

        Texture2D btnNorm = Resources.Load<Texture2D>("Texturas/UI/Btn_Normal");
        Texture2D btnHov  = Resources.Load<Texture2D>("Texturas/UI/Btn_Hover");
        victoryMenuStyles = new MenuStyles(btnNorm, btnHov);

        vicTagStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize  = 18,
            fontStyle = FontStyle.Bold
        };
        vicTagStyle.normal.textColor = new Color(0.82f, 0.18f, 0.18f, 0.95f);

        vicTitleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize  = 54,
            fontStyle = FontStyle.Bold
        };
        vicTitleStyle.normal.textColor = new Color(0.96f, 0.96f, 0.97f);

        vicTitleShadowStyle = new GUIStyle(vicTitleStyle);
        vicTitleShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.9f);

        vicIntroStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize  = 24,
            fontStyle = FontStyle.Normal,
            wordWrap  = true
        };
        vicIntroStyle.normal.textColor = new Color(0.84f, 0.86f, 0.90f);

        vicLevelsStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize  = 22,
            fontStyle = FontStyle.Normal,
            wordWrap  = true
        };
        vicLevelsStyle.normal.textColor = new Color(0.90f, 0.92f, 0.95f);

        vicOutroStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize  = 22,
            fontStyle = FontStyle.Italic,
            wordWrap  = true
        };
        vicOutroStyle.normal.textColor = new Color(0.95f, 0.80f, 0.42f);
    }

    private void DrawVictoryScreen()
    {
        EnsureVictoryStyles();

        // 1. Capa de oscurecimiento cinematográfico a pantalla completa
        Color prevColor = GUI.color;
        GUI.color = new Color(0.015f, 0.015f, 0.02f, victoryFadeAlpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        // Scanlines CRT muy sutiles de estética VHS
        if (victoryFadeAlpha > 0.3f)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.22f * victoryFadeAlpha);
            for (float y = 0f; y < Screen.height; y += 6f)
            {
                GUI.DrawTexture(new Rect(0f, y, Screen.width, 2f), Texture2D.whiteTexture);
            }
        }

        if (victoryContentAlpha <= 0.01f)
        {
            GUI.color = prevColor;
            return;
        }

        // 2. Escalado uniforme 1920x1080 (nítido y proporcional en PC y celulares 20:9)
        PlatformUI.GetUniformVirtualCanvas(1920f, 1080f, out float scale, out float vW, out float vH);
        Matrix4x4 oldMat = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        GUI.color = new Color(1f, 1f, 1f, victoryContentAlpha);

        // 3. Esquinas tipo visor VHS
        float bOff = 48f;
        float bLen = 44f;
        float bThk = 3f;
        GUI.color = new Color(0.85f, 0.85f, 0.88f, 0.35f * victoryContentAlpha);
        // Top-Left
        GUI.DrawTexture(new Rect(bOff, bOff, bLen, bThk), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(bOff, bOff, bThk, bLen), Texture2D.whiteTexture);
        // Top-Right
        GUI.DrawTexture(new Rect(vW - bOff - bLen, bOff, bLen, bThk), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(vW - bOff - bThk, bOff, bThk, bLen), Texture2D.whiteTexture);
        // Bottom-Left
        GUI.DrawTexture(new Rect(bOff, vH - bOff - bThk, bLen, bThk), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(bOff, vH - bOff - bLen, bThk, bLen), Texture2D.whiteTexture);
        // Bottom-Right
        GUI.DrawTexture(new Rect(vW - bOff - bLen, vH - bOff - bThk, bLen, bThk), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(vW - bOff - bThk, vH - bOff - bLen, bThk, bLen), Texture2D.whiteTexture);

        // 4. Tarjeta principal centrada estilo dossier VHS
        float cardW = Mathf.Min(1180f, vW - 140f);
        float cardH = 820f;
        float cardX = (vW - cardW) * 0.5f;
        float cardY = (vH - cardH) * 0.5f;
        Rect mainCard = new Rect(cardX, cardY, cardW, cardH);

        // Fondo oscuro elegante con marco metálico + franja superior carmesí
        GUI.color = new Color(0.05f, 0.05f, 0.065f, 0.94f * victoryContentAlpha);
        GUI.DrawTexture(mainCard, Texture2D.whiteTexture);

        GUI.color = new Color(0.75f, 0.10f, 0.10f, 0.85f * victoryContentAlpha);
        GUI.DrawTexture(new Rect(mainCard.x, mainCard.y, mainCard.width, 4f), Texture2D.whiteTexture);

        GUI.color = new Color(0.40f, 0.38f, 0.40f, 0.45f * victoryContentAlpha);
        GUI.DrawTexture(new Rect(mainCard.x, mainCard.y + mainCard.height - 2f, mainCard.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mainCard.x, mainCard.y, 2f, mainCard.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mainCard.x + mainCard.width - 2f, mainCard.y, 2f, mainCard.height), Texture2D.whiteTexture);

        GUI.color = new Color(1f, 1f, 1f, victoryContentAlpha);

        GUILayout.BeginArea(new Rect(mainCard.x + 56f, mainCard.y + 36f, mainCard.width - 112f, mainCard.height - 72f));

        // Etiqueta superior VHS
        GUILayout.Label("•  VHS-DECAY  |  TRAINING ARCHIVE COMPLETE  •", vicTagStyle, GUILayout.Height(28));
        GUILayout.Space(8);

        // Título principal con sombra
        string winTitle = Loc("tut_win_title", "¡TUTORIAL COMPLETADO!");
        Rect titleRect = GUILayoutUtility.GetRect(cardW - 112f, 68f);
        GUI.Label(new Rect(titleRect.x + 3f, titleRect.y + 3f, titleRect.width, titleRect.height), winTitle, vicTitleShadowStyle);
        GUI.Label(titleRect, winTitle, vicTitleStyle);

        GUILayout.Space(12);

        // Línea divisoria sutil
        Rect divRect = GUILayoutUtility.GetRect(cardW - 112f, 2f);
        GUI.color = new Color(0.75f, 0.12f, 0.12f, 0.50f * victoryContentAlpha);
        GUI.DrawTexture(new Rect(divRect.x + divRect.width * 0.18f, divRect.y, divRect.width * 0.64f, 2f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, victoryContentAlpha);

        GUILayout.Space(18);

        // Párrafo de introducción
        string introText = Loc("tut_win_intro", "Has aprendido las mecánicas fundamentales de energía, fusibles y claves de acceso.");
        GUILayout.Label(introText, vicIntroStyle, GUILayout.Height(66));

        GUILayout.Space(16);

        // Sub-tarjeta de expediente de capítulos con acento lateral carmesí
        Rect dossierRect = GUILayoutUtility.GetRect(cardW - 112f, 275f);
        GUI.color = new Color(0.025f, 0.028f, 0.038f, 0.92f * victoryContentAlpha);
        GUI.DrawTexture(dossierRect, Texture2D.whiteTexture);

        GUI.color = new Color(0.75f, 0.12f, 0.12f, 0.85f * victoryContentAlpha);
        GUI.DrawTexture(new Rect(dossierRect.x, dossierRect.y, 5f, dossierRect.height), Texture2D.whiteTexture);

        GUI.color = new Color(0.32f, 0.34f, 0.38f, 0.40f * victoryContentAlpha);
        GUI.DrawTexture(new Rect(dossierRect.x, dossierRect.y, dossierRect.width, 1.5f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(dossierRect.x, dossierRect.y + dossierRect.height - 1.5f, dossierRect.width, 1.5f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(dossierRect.x + dossierRect.width - 1.5f, dossierRect.y, 1.5f, dossierRect.height), Texture2D.whiteTexture);

        GUI.color = new Color(1f, 1f, 1f, victoryContentAlpha);
        string levelText = Loc("tut_win_levels", "Nivel 1 (Hospital): Subgeneradores, Caja de Fusibles, Tarjeta y Ascensor.\n\nNivel 2 (Túneles): Generadores principales, Consola de Bombeo y Trampilla.\n\nNivel 3 y posteriores: Desafíos únicos de exploración y supervivencia.");
        GUI.Label(new Rect(dossierRect.x + 32f, dossierRect.y + 18f, dossierRect.width - 56f, dossierRect.height - 36f), levelText, vicLevelsStyle);

        GUILayout.Space(22);

        // Frase de cierre en ámbar suave
        string outroText = Loc("tut_win_outro", "Cada nivel tiene sus propias mecánicas, ¡pero el objetivo de supervivencia es el mismo!");
        GUILayout.Label(outroText, vicOutroStyle, GUILayout.Height(58));

        GUILayout.FlexibleSpace();

        // Botón Volver al Menú Principal con estilo PrimaryButton (textura grunge VHS + respuesta 1 toque)
        string btnText = Loc("tut_btn_menu", "VOLVER AL MENÚ PRINCIPAL");
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (MenuStyles.DrawButton(btnText, victoryMenuStyles.PrimaryButton, victoryContentAlpha > 0.8f, GUILayout.Width(540f), GUILayout.Height(72f)))
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        GUILayout.EndArea();

        GUI.matrix = oldMat;
        GUI.color = prevColor;
    }

    private string Loc(string key, string fallback)
    {
        return LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : fallback;
    }

    private string LocFormat(string key, params object[] args)
    {
        if (LocalizationManager.Instance != null)
        {
            return LocalizationManager.Instance.GetFormat(key, args);
        }
        return string.Format("¡APAGÓN DE PRUEBA! La energía del hospital falló. Encuentra y enciende los {0} Subgeneradores ({1}/{0}).", args);
    }
}
