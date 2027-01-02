using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cinemachine;
using Monsters.ElVelado;

namespace SilentDecay.Forest
{
    /// <summary>
    /// Controlador principal del Capítulo 4: Bosque Liminal en Bucle (Backrooms + El Velado).
    /// - Genera/organiza un claro y cruce de 3 senderos envuelto en niebla nocturna (60 FPS en móvil).
    /// - En cada bucle, 1 sendero muestra la señal forestal intacta y 2 son senderos trampa.
    /// - Elegir el sendero correcto avanza el bucle con una transición sutil de niebla y altera ligeramente el entorno.
    /// - Elegir un sendero trampa despierta a El Velado desde su camuflaje en modo Caza.
    /// - Al completar los cruces requeridos, se abre el Portón de Salida del Bosque en el claro final.
    /// Totalmente intercambiable con prefabs gratuitos de la Unity Asset Store desde el Inspector.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ForestLoopGameLogic : MonoBehaviour
    {
        public static ForestLoopGameLogic Instance { get; private set; }

        [Header("Progresión del Bucle")]
        [Tooltip("Número base de cruces correctos para abrir la salida (se ajusta según dificultad).")]
        public int baseRequiredStages = 6;

        public int CurrentStage { get; private set; } = 0;
        public int RequiredStages { get; private set; } = 6;
        public bool IsExitUnlocked => CurrentStage >= RequiredStages;
        public bool IsVictoryActive => victoryTriggered || victoryStep > 0;
        public float VictoryFadeAlpha => victoryFadeAlpha;

        [Header("Prefabs de Entorno Intercambiables (Deja vacío para usar prototipo automático)")]
        public GameObject[] treePrefabs;
        public GameObject[] stumpPrefabs;
        public GameObject[] rockPrefabs;
        public GameObject[] bushPrefabs;
        public GameObject exitGatePrefab;
        public GameObject outpostPropPrefab;
        public GameObject lanternPropPrefab;
        public GameObject signpostPropPrefab;
        public GameObject[] industrialPropPrefabs;
        public GameObject batteryPrefab;
        public Texture2D barkTextureOverride;

        [Header("Referencias de Escena (Se crean automáticamente si se dejan vacías)")]
        public Transform playerSpawnPoint;
        public ElVeladoAIController elVelado;

        [Header("Personaje Alternativo: Nora Hayes (Se aplica automáticamente al elegirla en el Menú)")]
        public GameObject noraModelFbx;
        public Avatar noraAvatar;
        public RuntimeAnimatorController noraAnimatorController;
        public Material noraBodyMaterial;

        [Header("Arena Pre-construida Editable (Se detecta automáticamente en Escena)")]
        [Tooltip("Si existe [Forest_Liminal_Arena] en la escena, se usa tu diseño editado en vez de regenerarlo al darle Play.")]
        public GameObject prebuiltArenaRoot;
        public GameObject prebuiltExitGate;
        public List<ForestTrailBranch> prebuiltBranches = new List<ForestTrailBranch>();
        public List<Transform> prebuiltAmbushMarkers = new List<Transform>();

        [Header("Atmósfera y Niebla Nocturna")]
        public Color nightFogColor = new Color(0.018f, 0.024f, 0.030f, 1f);
        public float fogDensity = 0.064f;
        public Material stormSkyboxMaterial;
        public AudioClip ambientWindClip;
        public AudioClip loopShiftClip;
        public AudioClip exitSuccessClip;

        // Estado interno del bucle
        private Transform playerTransform;
        private CharacterController playerCC;
        private readonly List<ForestTrailBranch> branches = new List<ForestTrailBranch>();
        private readonly List<GameObject> dynamicPropPool = new List<GameObject>();
        private readonly List<Vector3> cachedAmbushPoints = new List<Vector3>();
        private GameObject exitGateInstance;
        private Transform exitInteractPoint;
        private int currentCorrectBranch = 1;
        private int currentDeceptiveBranch = -1;
        private ForestTrailBranch.TrailClueType currentClueType = ForestTrailBranch.TrailClueType.RibbonPost;
        private bool isTransitioningLoop = false;
        private float loopBlinkAlpha = 0f;
        private float exitHoldTimer = 0f;
        private bool loreNote2Spawned = false;
        private bool shownCrossroadsHint = false;
        private bool shownDeceptionHint = false;
        private int deceptiveStartStage = 3;
        private bool climaxExitHuntTriggered = false;
        private float lastBlockedByHuntMsgTime = -10f;

        // Estado de victoria
        private bool victoryTriggered = false;
        private int victoryStep = 0;
        private float victoryFadeAlpha = 0f;
        private float victoryTextAlpha = 0f;
        private Texture2D blackTex;

        // Audio ambiente original exclusivo del Bosque y Director de Terror
        private AudioSource ambientSource;
        private AudioClip generatedAmbienceClip;
        private AudioClip generatedShiftClip;
        private AudioClip generatedMudWalkClip;
        private AudioClip generatedMudRunClip;
        private Light exitBeaconLight;
        private Light outpostLanternLightRef;
        private Light dejaVuPostLightRef;
        private Transform dejaVuPostTr;
        private Transform dejaVuBarrelTr;
        private GameObject cursedOutpostNoteObj;
        private Vector3 dejaVuBarrelHomePos;
        private Material runtimeSkyboxMat;
        private GameObject activeBatteryObj;
        private ForestHorrorDirector horrorDirector;

        // Materiales de prototipo
        private Material groundMat;
        private Material pathMat;
        private Material trunkMat;
        private Material metalDarkMat;
        private Material foliageMat;
        private Material rockMat;
        private Material exitGlowMat;

        private void Awake()
        {
            Instance = this;
            ApplySelectedCharacterBody();
        }

        /// <summary>
        /// Cambia el cuerpo 3D, Animator y nombre raíz (PlayerMale / PlayerFemale) antes de que
        /// FirstPersonController.Awake/Start se ejecuten, para que Ethan y Nora funcionen idéntico a los otros mapas.
        /// </summary>
        private void ApplySelectedCharacterBody()
        {
            CharacterController cc = FindFirstObjectByType<CharacterController>();
            if (cc == null) return;

            Transform playerRoot = cc.transform.root;
            bool isNora = PlayerPrefs.GetString("SelectedCharacter", "Male") == "Female";
            playerRoot.name = isNora ? "PlayerFemale" : "PlayerMale";

            if (!isNora || noraModelFbx == null) return;

            Transform modelContainer = null;
            foreach (Transform t in playerRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "ModelContainer") { modelContainer = t; break; }
            }
            if (modelContainer == null) return;

            // Desactivar y eliminar el cuerpo masculino (Ethan) para que FirstPersonController.Start detecte el Animator de Nora
            for (int i = modelContainer.childCount - 1; i >= 0; i--)
            {
                GameObject oldChild = modelContainer.GetChild(i).gameObject;
                oldChild.SetActive(false);
                Destroy(oldChild);
            }

            // Construir el contenedor exacto de Nora (igual que en IndustrialDepotMap)
            GameObject noraWrapper = new GameObject("Nora");
            noraWrapper.transform.SetParent(modelContainer, false);
            noraWrapper.transform.localPosition = Vector3.zero;
            noraWrapper.transform.localRotation = Quaternion.identity;
            noraWrapper.transform.localScale = Vector3.one;

            GameObject noraInst = Instantiate(noraModelFbx, noraWrapper.transform);
            noraInst.name = "Nora_Hayes";
            noraInst.transform.localPosition = Vector3.zero;
            noraInst.transform.localRotation = Quaternion.identity;
            noraInst.transform.localScale = Vector3.one;

            // Quitar cualquier Animator duplicado del FBX interno y configurar el Animator maestro en el wrapper "Nora"
            foreach (Animator childAnim in noraInst.GetComponentsInChildren<Animator>(true))
            {
                Destroy(childAnim);
            }
            Animator anim = noraWrapper.AddComponent<Animator>();
            anim.avatar = noraAvatar;
            anim.runtimeAnimatorController = noraAnimatorController;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (noraBodyMaterial != null)
            {
                foreach (Renderer r in noraInst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = noraBodyMaterial;
                    r.sharedMaterials = mats;
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (blackTex != null) Destroy(blackTex);
            if (generatedAmbienceClip != null) Destroy(generatedAmbienceClip);
            if (generatedShiftClip != null) Destroy(generatedShiftClip);
            if (generatedMudWalkClip != null) Destroy(generatedMudWalkClip);
            if (generatedMudRunClip != null) Destroy(generatedMudRunClip);
            if (runtimeSkyboxMat != null) Destroy(runtimeSkyboxMat);
        }

        private void Start()
        {
            ApplyDifficulty();
            SetupNightAtmosphere();
            EnsurePrototypeMaterials();
            BuildArenaAndCrossroads();
            SetupPlayer();
            SetupElVelado();
            SetupAmbientAudio();

            horrorDirector = GetComponent<ForestHorrorDirector>();
            if (horrorDirector == null) horrorDirector = gameObject.AddComponent<ForestHorrorDirector>();
            horrorDirector.Initialize(elVelado, nightFogColor);

            ConfigureNextLoop(isInitialStart: true);
            StartCoroutine(ShowOpeningMonologue());
        }

        private void ApplyDifficulty()
        {
            string diff = PlayerPrefs.GetString("SelectedDifficulty", "NORMAL");
            RequiredStages = diff switch
            {
                "FACIL"   => Mathf.Max(4, baseRequiredStages - 1),
                "DIFICIL" => baseRequiredStages + 1,
                _         => baseRequiredStages
            };
            deceptiveStartStage = diff switch
            {
                "FACIL"   => 4, // Solo la última vuelta usa trampas engañosas sin luz de ayuda
                "DIFICIL" => 2, // Desde la vuelta 3 casi todo el bosque es engañoso y oscuro
                _         => 3  // Normal: vueltas 4 a 6
            };
            CurrentStage = 0;
        }

        private void SetupNightAtmosphere()
        {
            // Oscuridad nocturna opresiva (más cerrada que el Depósito) para maximizar contraste con linterna, faroles y relámpagos
            nightFogColor = new Color(0.018f, 0.024f, 0.030f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = nightFogColor;
            RenderSettings.fogDensity = fogDensity;

            float gamma = PlayerPrefs.GetFloat("GammaLevel", 1.0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.068f * gamma, 0.082f * gamma, 0.098f * gamma);
            RenderSettings.ambientIntensity = Mathf.Clamp(gamma * 0.72f, 0.45f, 1.35f);

            // Luz de luna fría sutil (se dispara violentamente en los relámpagos del ForestHorrorDirector)
            Light moon = FindFirstObjectByType<Light>();
            if (moon != null && moon.type == LightType.Directional)
            {
                moon.color = new Color(0.45f, 0.58f, 0.78f);
                moon.intensity = 0.20f;
            }

            // Cielo nocturno tormentoso realista (nubes en movimiento + luna pálida con cráteres + destello en nubes)
            Material baseSky = stormSkyboxMaterial != null ? stormSkyboxMaterial : RenderSettings.skybox;
            if (baseSky != null && baseSky.HasProperty("_MoonDir"))
            {
                runtimeSkyboxMat = new Material(baseSky);
                Vector3 moonSkyDir = new Vector3(0.32f, 0.54f, 0.78f).normalized;
                runtimeSkyboxMat.SetVector("_MoonDir", new Vector4(moonSkyDir.x, moonSkyDir.y, moonSkyDir.z, 0f));
                runtimeSkyboxMat.SetColor("_HorizonFogColor", nightFogColor);
                runtimeSkyboxMat.SetFloat("_LightningFlash", 0f);
                runtimeSkyboxMat.SetFloat("_Tension", 0f);
                RenderSettings.skybox = runtimeSkyboxMat;

                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.Skybox;
                    Camera.main.backgroundColor = nightFogColor;
                }
            }
            else if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = nightFogColor;
            }
        }

        private void EnsurePrototypeMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Texture2D groundTex = GenerateOrganicNoiseTexture(256, new Color(0.06f, 0.08f, 0.052f), new Color(0.11f, 0.095f, 0.065f), new Color(0.04f, 0.055f, 0.04f), 11);
            groundMat = new Material(urpLit);
            groundMat.color = Color.white;
            if (groundMat.HasProperty("_BaseMap")) { groundMat.SetTexture("_BaseMap", groundTex); groundMat.SetTextureScale("_BaseMap", new Vector2(22f, 22f)); }
            else { groundMat.mainTexture = groundTex; groundMat.mainTextureScale = new Vector2(22f, 22f); }
            if (groundMat.HasProperty("_Smoothness")) groundMat.SetFloat("_Smoothness", 0.08f);

            Texture2D pathTex = GenerateOrganicNoiseTexture(256, new Color(0.13f, 0.105f, 0.078f), new Color(0.095f, 0.08f, 0.06f), new Color(0.17f, 0.145f, 0.105f), 29);
            pathMat = new Material(urpLit);
            pathMat.color = Color.white;
            if (pathMat.HasProperty("_BaseMap")) { pathMat.SetTexture("_BaseMap", pathTex); pathMat.SetTextureScale("_BaseMap", new Vector2(2f, 9f)); }
            else { pathMat.mainTexture = pathTex; pathMat.mainTextureScale = new Vector2(2f, 9f); }
            if (pathMat.HasProperty("_Smoothness")) pathMat.SetFloat("_Smoothness", 0.10f);

            trunkMat = new Material(urpLit);
            trunkMat.color = new Color(0.34f, 0.30f, 0.24f);
            if (barkTextureOverride != null)
            {
                if (trunkMat.HasProperty("_BaseMap")) trunkMat.SetTexture("_BaseMap", barkTextureOverride);
                else trunkMat.mainTexture = barkTextureOverride;
            }
            if (trunkMat.HasProperty("_Smoothness")) trunkMat.SetFloat("_Smoothness", 0.14f);

            metalDarkMat = new Material(urpLit);
            metalDarkMat.color = new Color(0.14f, 0.15f, 0.16f);
            if (metalDarkMat.HasProperty("_Metallic")) metalDarkMat.SetFloat("_Metallic", 0.65f);
            if (metalDarkMat.HasProperty("_Smoothness")) metalDarkMat.SetFloat("_Smoothness", 0.35f);

            foliageMat = new Material(urpLit);
            foliageMat.color = new Color(0.055f, 0.095f, 0.055f);

            rockMat = new Material(urpLit);
            rockMat.color = new Color(0.16f, 0.165f, 0.15f);

            exitGlowMat = new Material(urpLit);
            exitGlowMat.color = new Color(0.24f, 0.75f, 0.36f);
            if (exitGlowMat.HasProperty("_EmissionColor"))
            {
                exitGlowMat.EnableKeyword("_EMISSION");
                exitGlowMat.SetColor("_EmissionColor", new Color(0.22f, 0.65f, 0.30f));
            }
        }

        private static Texture2D GenerateOrganicNoiseTexture(int size, Color colA, Color colB, Color colC, int seed)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pix = new Color[size * size];
            float offX = seed * 17.3f;
            float offY = seed * 31.7f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float n1 = Mathf.PerlinNoise(u * 6f + offX, v * 6f + offY);
                    float n2 = Mathf.PerlinNoise(u * 22f + offY, v * 22f + offX);
                    float grain = Mathf.PerlinNoise(u * 55f + offX, v * 55f + offY);

                    Color c = Color.Lerp(colA, colB, n1);
                    c = Color.Lerp(c, colC, n2 * 0.55f);
                    c *= Mathf.Lerp(0.82f, 1.18f, grain);
                    c.a = 1f;
                    pix[y * size + x] = c;
                }
            }
            tex.SetPixels(pix);
            tex.Apply(true);
            return tex;
        }

        private void BuildArenaAndCrossroads()
        {
            // 0. Si el mapa ya fue pre-construido y editado en la escena (Tools > Construir Mapa Editable del Bosque),
            // respetarlo 100% sin regenerarlo ni borrar cambios del usuario.
            if (prebuiltArenaRoot == null)
            {
                prebuiltArenaRoot = GameObject.Find("[Forest_Liminal_Arena]");
            }

            if (prebuiltArenaRoot != null)
            {
                BindPrebuiltSceneArena(prebuiltArenaRoot);
                EnsureCrossroadsHubLandmark(prebuiltArenaRoot.transform);
                EnsureIndustrialContinuityDetails(prebuiltArenaRoot.transform);
                return;
            }

            GameObject arenaRoot = new GameObject("[Forest_Liminal_Arena]");
            arenaRoot.transform.position = Vector3.zero;

            // 1. Terreno 3D esculpido con colinas, camino orgánico de tierra/barro y Normal Map PBR
            ForestEnvironmentBuilder.BuildSculptedTerrain(arenaRoot.transform);

            // 2. Pasto y helechos 3D reales agrupados en 1 Draw Call bordeando el camino y colinas
            ForestEnvironmentBuilder.BuildBatchedForestGrass(arenaRoot.transform);

            // Punto de spawn al inicio del camino forestal largo (con margen limpio sobre el MeshCollider)
            if (playerSpawnPoint == null)
            {
                GameObject sp = new GameObject("Forest_PlayerSpawn");
                sp.transform.SetParent(arenaRoot.transform, false);
                float sy = ForestEnvironmentBuilder.SampleTerrainHeight(0f, -20.5f) + 0.45f;
                sp.transform.position = new Vector3(0f, sy, -20.5f);
                sp.transform.rotation = Quaternion.identity;
                playerSpawnPoint = sp.transform;
            }

            // 3. Puesto del Guardabosques con farol cálido parpadeante (usa el modelo 3D real si está asignado)
            Vector3 outpostTableNotePos;
            ForestEnvironmentBuilder.BuildRangerOutpost(arenaRoot.transform, trunkMat, metalDarkMat, out outpostTableNotePos, lanternPropPrefab, outpostPropPrefab);

            // 4. Cercas rústicas de madera bordeando tramos del camino forestal
            ForestEnvironmentBuilder.BuildRoadsideFences(arenaRoot.transform, trunkMat);

            // 5. Construir los 3 senderos divergentes (Izquierda -42°, Centro 0°, Derecha +42°) adaptados a la altura real
            float[] branchAngles = ForestEnvironmentBuilder.BranchAngles;
            Vector3 junctionOrigin = ForestEnvironmentBuilder.JunctionOrigin;
            branches.Clear();
            cachedAmbushPoints.Clear();

            for (int i = 0; i < 3; i++)
            {
                GameObject bObj = new GameObject($"ForestBranch_{i}");
                bObj.transform.SetParent(arenaRoot.transform, false);
                bObj.transform.position = junctionOrigin;
                bObj.transform.rotation = Quaternion.Euler(0f, branchAngles[i], 0f);

                Vector3 signLocalRaw = new Vector3(i == 0 ? -2.4f : (i == 2 ? 2.4f : 2.3f), 0f, 4.8f);
                Vector3 signWorld = bObj.transform.TransformPoint(signLocalRaw);
                signLocalRaw.y = ForestEnvironmentBuilder.SampleTerrainHeight(signWorld.x, signWorld.z);

                Vector3 trigLocalRaw = new Vector3(0f, 1.5f, 38.0f);
                Vector3 trigWorld = bObj.transform.TransformPoint(trigLocalRaw);
                trigLocalRaw.y = ForestEnvironmentBuilder.SampleTerrainHeight(trigWorld.x, trigWorld.z) + 1.5f;

                Vector3 ambLocalRaw = new Vector3(i == 0 ? 3.5f : -3.5f, 0f, 21.0f);
                Vector3 ambWorld = bObj.transform.TransformPoint(ambLocalRaw);
                ambLocalRaw.y = ForestEnvironmentBuilder.SampleTerrainHeight(ambWorld.x, ambWorld.z);

                ForestTrailBranch branch = bObj.AddComponent<ForestTrailBranch>();
                branch.InitializeBranch(
                    index: i,
                    signLocalPos: signLocalRaw,
                    triggerLocalPos: trigLocalRaw,
                    ambushLocalPos: ambLocalRaw,
                    signpostPrefab: signpostPropPrefab,
                    lanternPrefab: lanternPropPrefab
                );
                branches.Add(branch);

                // Puntos de emboscada adaptados al relieve del terreno
                AddGroundedAmbushPoint(bObj.transform.TransformPoint(new Vector3(-3.8f, 0f, 8.5f)));
                AddGroundedAmbushPoint(bObj.transform.TransformPoint(new Vector3( 3.8f, 0f, 14.5f)));
                AddGroundedAmbushPoint(bObj.transform.TransformPoint(new Vector3(-3.5f, 0f, 18.5f)));
            }

            // Puntos de emboscada alrededor del claro inicial (detrás y a los lados)
            AddGroundedAmbushPoint(new Vector3(-7.5f, 0f, 2f));
            AddGroundedAmbushPoint(new Vector3( 7.5f, 0f, 2f));
            AddGroundedAmbushPoint(new Vector3(-8.0f, 0f, 9f));
            AddGroundedAmbushPoint(new Vector3( 8.0f, 0f, 9f));
            AddGroundedAmbushPoint(new Vector3(-5.5f, 0f, -11f));
            AddGroundedAmbushPoint(new Vector3( 5.5f, 0f, -11f));

            // 6. Perímetro denso de árboles reales, tocones, rocas y maleza sobre las colinas
            SpawnForestDecorations(arenaRoot.transform);

            // 7. Portón forestal de salida (oculto hasta completar todos los cruces)
            BuildExitGate(arenaRoot.transform);

            // 8. Límites invisibles del perímetro
            BuildPerimeterWalls(arenaRoot.transform);

            // 9. Niebla baja volumétrica en movimiento + motas redondas suaves (sin cuadros blancos)
            ForestEnvironmentBuilder.BuildAtmosphericMist(arenaRoot.transform);

            // 10. Nota de Lore #1 sobre la mesa iluminada del Refugio del Guardabosques
            SpawnForestLoreNoteOnSurface(
                arenaRoot.transform,
                loreId: 41,
                exactWorldPos: outpostTableNotePos,
                titleKey: "forest_lore1_title",
                bodyKey: "forest_lore1_body"
            );

            // 11. Hito central del cruce de 3 caminos (orienta al jugador sin quitar tensión)
            EnsureCrossroadsHubLandmark(arenaRoot.transform);

            // 12. Continuidad visual con Silent Decay (barriles oxidados del Depósito Industrial + baliza en el portón)
            EnsureIndustrialContinuityDetails(arenaRoot.transform);
        }

        /// <summary>
        /// Coloca barriles industriales oxidados (mismos del Depósito Industrial) junto al Refugio y el Portón Final,
        /// más una baliza verde/industrial parpadeante sobre el Portón de Salida para conectar el Sector 04 con los Capítulos 1–3.
        /// </summary>
        private void EnsureIndustrialContinuityDetails(Transform arenaParent)
        {
            if (arenaParent == null) return;

            // Asegurar pared trasera sólida en el Refugio del Guardabosques (evita agarrar la nota atravesando las tablas)
            Transform outpostTr = arenaParent.Find("Forest_RangerOutpost");
            if (outpostTr != null)
            {
                if (outpostTr.Find("OutpostBackWall") == null)
                {
                    GameObject backWall = new GameObject("OutpostBackWall");
                    backWall.transform.SetParent(outpostTr, false);
                    BoxCollider wallCol = backWall.AddComponent<BoxCollider>();
                    wallCol.center = new Vector3(1.18f, 1.35f, 0f);
                    wallCol.size = new Vector3(0.24f, 2.70f, 3.4f);
                }
                Transform lampTr = outpostTr.Find("Outpost_WarmLanternLight");
                if (lampTr != null) outpostLanternLightRef = lampTr.GetComponent<Light>();
            }

            if (arenaParent.Find("Forest_IndustrialContinuity") == null && industrialPropPrefabs != null && industrialPropPrefabs.Length > 0)
            {
                GameObject folder = new GameObject("Forest_IndustrialContinuity");
                folder.transform.SetParent(arenaParent, false);

                // 2 barriles junto al Refugio + 2 en el Portón Final + 1 barril "Déjà Vu" del lado derecho frente al Refugio
                Vector3[] spots = new Vector3[]
                {
                    new Vector3(-7.0f, 0f, -15.9f),
                    new Vector3(-6.2f, 0f, -16.8f),
                    new Vector3(-3.3f, 0f,  50.8f),
                    new Vector3( 3.2f, 0f,  51.1f),
                    new Vector3( 2.8f, 0f, -13.1f)  // Barril Déjà Vu (se vuelca/desplaza sutilmente en vueltas siguientes)
                };
                Quaternion[] rots = new Quaternion[]
                {
                    Quaternion.Euler(0f, 18f, 0f),
                    Quaternion.Euler(84f, 42f, 12f),
                    Quaternion.Euler(0f, -25f, 0f),
                    Quaternion.Euler(0f, 64f, 0f),
                    Quaternion.Euler(0f, -12f, 0f)
                };

                for (int i = 0; i < spots.Length; i++)
                {
                    GameObject pref = industrialPropPrefabs[i % industrialPropPrefabs.Length];
                    if (pref == null) continue;
                    float gy = ForestEnvironmentBuilder.SampleTerrainHeight(spots[i].x, spots[i].z);
                    GameObject inst = Instantiate(pref, new Vector3(spots[i].x, gy, spots[i].z), rots[i], folder.transform);
                    inst.name = $"Sector04_Barrel_{i}";
                    foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);

                    // Apoyar exactamente a ras del barro según los bounds reales del prefab
                    Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
                    if (rends.Length > 0)
                    {
                        Bounds b = rends[0].bounds;
                        for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                        float dy = (gy - 0.03f) - b.min.y;
                        inst.transform.position += new Vector3(0f, dy, 0f);
                    }

                    if (i == 4)
                    {
                        dejaVuBarrelTr = inst.transform;
                        dejaVuBarrelHomePos = inst.transform.position;
                    }
                }
            }

            // Hito inconfundible "Déjà Vu" del lado derecho frente al Refugio (z = -12.4):
            // Al pasar entre el Refugio (izq) y este poste con farol + barril (der) y volver a cruzarlo sin haber dado vuelta,
            // el jugador siente de golpe el escalofrío de bucle infinito tipo P.T. / Exit 8.
            if (arenaParent.Find("Sector04_DejaVuGateway") == null)
            {
                GameObject gw = new GameObject("Sector04_DejaVuGateway");
                gw.transform.SetParent(arenaParent, false);
                float gx = 3.55f;
                float gz = -12.4f;
                float gy = ForestEnvironmentBuilder.SampleTerrainHeight(gx, gz);
                gw.transform.position = new Vector3(gx, gy, gz);
                gw.transform.rotation = Quaternion.Euler(0f, -22f, 0f);
                dejaVuPostTr = gw.transform;

                // Poste de madera rústico + brazo para farol real
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "DejaVuPost";
                post.transform.SetParent(gw.transform, false);
                post.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                post.transform.localScale = new Vector3(0.15f, 1.18f, 0.15f);
                Destroy(post.GetComponent<Collider>());
                if (trunkMat != null) post.GetComponent<Renderer>().sharedMaterial = trunkMat;

                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arm.name = "DejaVuArm";
                arm.transform.SetParent(gw.transform, false);
                arm.transform.localPosition = new Vector3(-0.34f, 2.08f, 0f);
                arm.transform.localScale = new Vector3(0.72f, 0.09f, 0.09f);
                Destroy(arm.GetComponent<Collider>());
                if (trunkMat != null) arm.GetComponent<Renderer>().sharedMaterial = trunkMat;

                if (lanternPropPrefab != null)
                {
                    GameObject lInst = Instantiate(lanternPropPrefab, gw.transform);
                    lInst.name = "DejaVu_RealLantern";
                    lInst.transform.localPosition = new Vector3(-0.62f, 1.62f, 0f);
                    lInst.transform.localScale = Vector3.one * 1.05f;
                    foreach (Collider c in lInst.GetComponentsInChildren<Collider>(true)) Destroy(c);
                }

                GameObject lObj = new GameObject("DejaVuLanternLight");
                lObj.transform.SetParent(gw.transform, false);
                lObj.transform.localPosition = new Vector3(-0.62f, 1.82f, 0f);
                dejaVuPostLightRef = lObj.AddComponent<Light>();
                dejaVuPostLightRef.type = LightType.Point;
                dejaVuPostLightRef.color = new Color(1.0f, 0.72f, 0.36f);
                dejaVuPostLightRef.intensity = 1.65f;
                dejaVuPostLightRef.range = 8.5f;
                dejaVuPostLightRef.shadows = LightShadows.None;

                // Continuar la cerca rústica hacia atrás (z = -24 a -29) para que al voltear atrás el camino se vea 100% normal e infinito
                float[] backZs = new float[] { -24.0f, -26.5f, -29.0f };
                foreach (float bz in backZs)
                {
                    float curveX = Mathf.Sin((bz + 8f) * 0.085f) * 2.1f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float px = curveX + side * 3.8f;
                        float py = ForestEnvironmentBuilder.SampleTerrainHeight(px, bz);
                        GameObject bp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        bp.name = "RearRoadPost";
                        bp.transform.SetParent(arenaParent, false);
                        bp.transform.position = new Vector3(px, py + 0.55f, bz);
                        bp.transform.rotation = Quaternion.Euler(Random.Range(-6f, 6f), 0f, Random.Range(-7f, 7f));
                        bp.transform.localScale = new Vector3(0.11f, 0.62f, 0.11f);
                        Destroy(bp.GetComponent<Collider>());
                        if (trunkMat != null) bp.GetComponent<Renderer>().sharedMaterial = trunkMat;
                    }
                }
            }

            // Baliza industrial sobre el Portón de Salida (visible entre la niebla al desbloquear 6/6)
            if (exitGateInstance != null && exitGateInstance.transform.Find("Sector04_ExitBeacon") == null)
            {
                GameObject beacon = new GameObject("Sector04_ExitBeacon");
                beacon.transform.SetParent(exitGateInstance.transform, false);
                beacon.transform.localPosition = new Vector3(0f, 3.85f, -0.35f);

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "BeaconLens";
                bulb.transform.SetParent(beacon.transform, false);
                bulb.transform.localScale = Vector3.one * 0.24f;
                Destroy(bulb.GetComponent<Collider>());
                if (exitGlowMat != null) bulb.GetComponent<Renderer>().sharedMaterial = exitGlowMat;

                exitBeaconLight = beacon.AddComponent<Light>();
                exitBeaconLight.type = LightType.Point;
                exitBeaconLight.color = new Color(0.28f, 0.95f, 0.48f);
                exitBeaconLight.intensity = 2.6f;
                exitBeaconLight.range = 14f;
                exitBeaconLight.shadows = LightShadows.None;
            }
        }

        /// <summary>
        /// Coloca un tótem rústico de madera con 3 flechas viejas al borde de la bifurcación (z ≈ 13.5)
        /// para que al barrer la linterna el jugador entienda al instante que llegó al cruce de 3 senderos.
        /// </summary>
        private void EnsureCrossroadsHubLandmark(Transform arenaParent)
        {
            if (arenaParent == null || arenaParent.Find("Forest_CrossroadsHub") != null) return;

            Vector3 hubPos = new Vector3(-2.45f, ForestEnvironmentBuilder.SampleTerrainHeight(-2.45f, 13.6f), 13.6f);
            GameObject hub = new GameObject("Forest_CrossroadsHub");
            hub.transform.SetParent(arenaParent, false);
            hub.transform.position = hubPos;

            // Poste rústico vertical sin colisionador estorboso
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "HubPost";
            post.transform.SetParent(hub.transform, false);
            post.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            post.transform.localScale = new Vector3(0.16f, 1.08f, 0.16f);
            Destroy(post.GetComponent<Collider>());
            post.GetComponent<Renderer>().sharedMaterial = trunkMat;

            // 3 tablillas desgastadas apuntando hacia los 3 senderos (-42°, 0°, +42°)
            float[] dirs = ForestEnvironmentBuilder.BranchAngles;
            float[] heights = new float[] { 1.72f, 1.50f, 1.28f };
            for (int i = 0; i < 3; i++)
            {
                GameObject plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plank.name = $"HubArrow_{i}";
                plank.transform.SetParent(hub.transform, false);
                plank.transform.localPosition = new Vector3(0f, heights[i], 0f);
                plank.transform.localRotation = Quaternion.Euler(0f, dirs[i], (i - 1) * 3.5f);
                plank.transform.localScale = new Vector3(0.08f, 0.14f, 0.72f);
                Destroy(plank.GetComponent<Collider>());
                plank.GetComponent<Renderer>().sharedMaterial = trunkMat;
            }

            // Brillo frío muy tenue para poder ubicar el cruce entre la niebla
            GameObject lObj = new GameObject("HubFaintLight");
            lObj.transform.SetParent(hub.transform, false);
            lObj.transform.localPosition = new Vector3(0.2f, 1.85f, -0.25f);
            Light l = lObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.74f, 0.80f, 0.76f);
            l.intensity = 0.42f;
            l.range = 4.2f;
            l.shadows = LightShadows.None;
        }

        private void BindPrebuiltSceneArena(GameObject arenaRoot)
        {
            branches.Clear();
            cachedAmbushPoints.Clear();
            dynamicPropPool.Clear();

            // 1. Spawn del jugador
            if (playerSpawnPoint == null)
            {
                Transform sp = arenaRoot.transform.Find("Forest_PlayerSpawn");
                if (sp != null) playerSpawnPoint = sp;
            }

            // 2. Senderos divergentes (respeta posiciones editadas en escena)
            if (prebuiltBranches != null && prebuiltBranches.Count > 0)
            {
                for (int i = 0; i < prebuiltBranches.Count; i++)
                {
                    if (prebuiltBranches[i] != null) branches.Add(prebuiltBranches[i]);
                }
            }
            if (branches.Count == 0)
            {
                ForestTrailBranch[] found = arenaRoot.GetComponentsInChildren<ForestTrailBranch>(true);
                branches.AddRange(found);
                branches.Sort((a, b) => a.branchIndex.CompareTo(b.branchIndex));
            }

            // 3. Puntos de emboscada editables en escena
            if (prebuiltAmbushMarkers != null && prebuiltAmbushMarkers.Count > 0)
            {
                foreach (Transform m in prebuiltAmbushMarkers)
                {
                    if (m != null) cachedAmbushPoints.Add(m.position);
                }
            }
            if (cachedAmbushPoints.Count == 0)
            {
                Transform ambushFolder = arenaRoot.transform.Find("AmbushPoints");
                if (ambushFolder != null)
                {
                    for (int i = 0; i < ambushFolder.childCount; i++)
                        cachedAmbushPoints.Add(ambushFolder.GetChild(i).position);
                }
                foreach (var b in branches)
                {
                    if (b != null) cachedAmbushPoints.Add(b.GetAmbushWorldPosition());
                }
            }

            // 4. Props dinámicos del bosque (solo hijos directos de ForestProps)
            Transform propsFolder = arenaRoot.transform.Find("ForestProps");
            if (propsFolder != null)
            {
                for (int i = 0; i < propsFolder.childCount; i++)
                    dynamicPropPool.Add(propsFolder.GetChild(i).gameObject);
            }

            // 5. Portón de salida (oculto al inicio hasta desbloquear todos los cruces)
            exitGateInstance = prebuiltExitGate;
            if (exitGateInstance == null)
            {
                Transform g = arenaRoot.transform.Find("Forest_ExitCheckpointGate_Real")
                              ?? arenaRoot.transform.Find("Forest_ExitCheckpointGate");
                if (g != null) exitGateInstance = g.gameObject;
            }
            if (exitGateInstance != null)
            {
                exitInteractPoint = exitGateInstance.transform;
                exitGateInstance.SetActive(false);
            }
            else
            {
                BuildExitGate(arenaRoot.transform);
            }

            // 6. Localizar notas de lore precolocadas en escena al idioma activo
            LoreNoteItem[] notes = arenaRoot.GetComponentsInChildren<LoreNoteItem>(true);
            foreach (var n in notes)
            {
                if (n != null && n.loreId == 41)
                {
                    n.noteTitle = Loc.Get("forest_lore1_title");
                    n.noteBody  = Loc.Get("forest_lore1_body");
                    cursedOutpostNoteObj = n.gameObject;
                }
            }

            Debug.Log($"[ForestLoopGameLogic] Usando mapa editable de escena '{arenaRoot.name}': {branches.Count} senderos, {dynamicPropPool.Count} props, {cachedAmbushPoints.Count} puntos de emboscada.");
        }

        private void AddGroundedAmbushPoint(Vector3 pos)
        {
            pos.y = ForestEnvironmentBuilder.SampleTerrainHeight(pos.x, pos.z);
            cachedAmbushPoints.Add(pos);
        }

        private void SpawnForestLoreNoteOnSurface(Transform parent, int loreId, Vector3 exactWorldPos, string titleKey, string bodyKey)
        {
            GameObject noteObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            noteObj.name = $"ForestLoreNote_{loreId}";
            if (parent != null) noteObj.transform.SetParent(parent, false);
            noteObj.transform.position = exactWorldPos;
            noteObj.transform.rotation = Quaternion.Euler(0f, Random.Range(-18f, 18f), 0f);
            noteObj.transform.localScale = new Vector3(0.32f, 0.015f, 0.42f);

            LoreNoteItem lore = noteObj.AddComponent<LoreNoteItem>();
            lore.loreId = loreId;
            lore.noteTitle = Loc.Get(titleKey);
            lore.noteBody = Loc.Get(bodyKey);
            lore.interactDistance = 4.2f;
            if (loreId == 41) cursedOutpostNoteObj = noteObj;
        }

        private void SpawnForestLoreNote(Transform parent, int loreId, Vector3 worldPos, string titleKey, string bodyKey)
        {
            // Colocar la nota directamente caída sobre el barro húmedo, siguiendo la inclinación real del terreno (sin pedestal raro)
            float groundY = ForestEnvironmentBuilder.SampleTerrainHeight(worldPos.x, worldPos.z);
            Vector3 normal = ForestEnvironmentBuilder.SampleTerrainNormal(worldPos.x, worldPos.z);

            GameObject noteObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            noteObj.name = $"ForestLoreNote_{loreId}";
            if (parent != null) noteObj.transform.SetParent(parent, false);
            noteObj.transform.position = new Vector3(worldPos.x, groundY + 0.018f, worldPos.z);
            Quaternion slopeRot = Quaternion.FromToRotation(Vector3.up, normal);
            noteObj.transform.rotation = slopeRot * Quaternion.Euler(0f, Random.Range(-28f, 28f), 0f);
            noteObj.transform.localScale = new Vector3(0.32f, 0.012f, 0.42f);

            LoreNoteItem lore = noteObj.AddComponent<LoreNoteItem>();
            lore.loreId = loreId;
            lore.noteTitle = Loc.Get(titleKey);
            lore.noteBody = Loc.Get(bodyKey);
            lore.interactDistance = 4.2f;
            if (loreId == 41) cursedOutpostNoteObj = noteObj;
        }

        private void BuildPerimeterWalls(Transform parent)
        {
            GameObject walls = new GameObject("PerimeterBounds");
            walls.transform.SetParent(parent, false);
            // Muros invisibles gruesos (6m) y altos (30m) rodeando la arena expandida de 152m
            CreateInvisibleWall(walls.transform, "Wall_Back",  new Vector3(0f, 10f, -30.5f), new Vector3(106f, 30f, 6f));
            CreateInvisibleWall(walls.transform, "Wall_Front", new Vector3(0f, 10f,  60.5f), new Vector3(106f, 30f, 6f));
            CreateInvisibleWall(walls.transform, "Wall_Left",  new Vector3(-47f, 10f, 15f),  new Vector3(6f, 30f, 96f));
            CreateInvisibleWall(walls.transform, "Wall_Right", new Vector3( 47f, 10f, 15f),  new Vector3(6f, 30f, 96f));
        }

        private static void CreateInvisibleWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject w = new GameObject(name);
            w.transform.SetParent(parent, false);
            w.transform.position = pos;
            BoxCollider bc = w.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private void CreateMistParticles(Transform parent)
        {
            GameObject pObj = new GameObject("Forest_NightDustParticles");
            pObj.transform.SetParent(parent, false);
            pObj.transform.position = new Vector3(0f, 2.2f, 10f);

            ParticleSystem ps = pObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 8f;
            main.startSpeed = 0.25f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.maxParticles = 90;
            main.startColor = new Color(0.75f, 0.82f, 0.72f, 0.22f);

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 4.5f, 40f);

            var rend = pObj.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (rend != null && pShader != null)
            {
                Material pMat = new Material(pShader);
                pMat.color = new Color(0.8f, 0.85f, 0.78f, 0.25f);
                rend.sharedMaterial = pMat;
            }
        }

        private void CreatePathStrip(Transform parent, Vector3 localPos, Vector3 scale, Quaternion rot)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "DirtPath";
            strip.transform.SetParent(parent, false);
            strip.transform.localPosition = localPos;
            strip.transform.localScale = scale;
            strip.transform.localRotation = rot;
            Collider c = strip.GetComponent<Collider>();
            if (c != null) Destroy(c);
            strip.GetComponent<Renderer>().sharedMaterial = pathMat;
        }

        private void SpawnForestDecorations(Transform parent)
        {
            dynamicPropPool.Clear();
            GameObject decorRoot = new GameObject("ForestProps");
            decorRoot.transform.SetParent(parent, false);

            // Generar anillo denso de árboles y props reales asentados sobre la altura real del terreno
            List<Vector3> placedPositions = new List<Vector3>();
            int spawned = 0;
            for (int attempt = 0; attempt < 420 && spawned < 96; attempt++)
            {
                float x = Random.Range(-34f, 34f);
                float z = Random.Range(-15f, 41f);

                // Mantener los caminos y sus orillas 100% despejados para correr sin atorarse
                if (ForestEnvironmentBuilder.SampleTrailMask(x, z) > 0.03f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-3.9f, -1.5f)) < 5.2f) continue;

                float groundY = ForestEnvironmentBuilder.SampleTerrainHeight(x, z) - 0.15f;
                Vector3 candidate = new Vector3(x, groundY, z);

                // Evitar que los pinos/rocas reales se amontonen encima unos de otros
                bool tooClose = false;
                for (int j = 0; j < placedPositions.Count; j++)
                {
                    float dx = placedPositions[j].x - candidate.x;
                    float dz = placedPositions[j].z - candidate.z;
                    if (dx * dx + dz * dz < 9.5f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                GameObject prop = SpawnSingleForestProp(decorRoot.transform, candidate, Random.Range(0, 10));
                if (prop != null)
                {
                    dynamicPropPool.Add(prop);
                    placedPositions.Add(candidate);
                    spawned++;
                }
            }
        }

        private bool IsInsideWalkableTrail(Vector3 p)
        {
            // Claro inicial y entrada al cruce
            if (Mathf.Abs(p.x) < 4.5f && p.z > -11f && p.z < 14f) return true;

            // Los 3 senderos divergentes desde (0, 0, 11)
            Vector3 fromJunction = p - new Vector3(0f, 0f, 11f);
            if (fromJunction.z < -2f) return false;

            float[] angles = new float[] { -42f, 0f, 42f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 local = Quaternion.Euler(0f, -angles[i], 0f) * fromJunction;
                if (local.z >= -1f && local.z <= 28f && Mathf.Abs(local.x) < 3.6f)
                    return true;
            }
            return false;
        }

        private GameObject SpawnSingleForestProp(Transform parent, Vector3 pos, int roll)
        {
            GameObject prefab = null;
            float scaleMin = 0.85f;
            float scaleMax = 1.15f;
            bool ensureCollider = false;

            if (roll < 6 && treePrefabs != null && treePrefabs.Length > 0)
            {
                prefab = treePrefabs[Random.Range(0, treePrefabs.Length)];
                scaleMin = 0.72f;
                scaleMax = 1.05f;
            }
            else if (roll == 6 && stumpPrefabs != null && stumpPrefabs.Length > 0)
            {
                prefab = stumpPrefabs[Random.Range(0, stumpPrefabs.Length)];
                scaleMin = 0.85f;
                scaleMax = 1.2f;
                ensureCollider = true;
            }
            else if ((roll == 7 || roll == 8) && rockPrefabs != null && rockPrefabs.Length > 0)
            {
                prefab = rockPrefabs[Random.Range(0, rockPrefabs.Length)];
                scaleMin = 0.85f;
                scaleMax = 1.45f;
                ensureCollider = true;
            }
            else if (roll == 9 && bushPrefabs != null && bushPrefabs.Length > 0)
            {
                prefab = bushPrefabs[Random.Range(0, bushPrefabs.Length)];
                scaleMin = 0.36f;
                scaleMax = 0.54f;
            }

            if (prefab != null)
            {
                GameObject inst = Instantiate(prefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), parent);
                float s = Random.Range(scaleMin, scaleMax);
                inst.transform.localScale *= s;

                // Arbustos/maleza baja nunca deben trabar al jugador al correr
                if (roll == 9)
                {
                    foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    return inst;
                }

                // Rocas y tocones: usar CapsuleCollider suave (o sin collider si son bajos) para resbalar alrededor sin atorarse en esquinas
                if (ensureCollider)
                {
                    foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    Renderer rend = inst.GetComponentInChildren<Renderer>();
                    if (rend != null && rend.bounds.size.y >= 1.05f)
                    {
                        CapsuleCollider cap = inst.AddComponent<CapsuleCollider>();
                        Bounds b = rend.bounds;
                        Vector3 lossy = inst.transform.lossyScale;
                        float invX = lossy.x > 0.001f ? 1f / lossy.x : 1f;
                        float invY = lossy.y > 0.001f ? 1f / lossy.y : 1f;
                        cap.center = inst.transform.InverseTransformPoint(b.center);
                        cap.radius = Mathf.Min(b.size.x, b.size.z) * 0.36f * invX;
                        cap.height = b.size.y * invY;
                    }
                }
                return inst;
            }

            // Prototipo atmosférico automático (árbol alto oscuro / tronco / roca / maleza)
            GameObject root = new GameObject($"ForestProp_{roll}");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            if (roll < 6)
            {
                float h = Random.Range(4.8f, 7.2f);
                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.transform.SetParent(root.transform, false);
                trunk.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                trunk.transform.localScale = new Vector3(Random.Range(0.45f, 0.72f), h * 0.5f, Random.Range(0.45f, 0.72f));
                trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                canopy.transform.SetParent(root.transform, false);
                canopy.transform.localPosition = new Vector3(0f, h * 0.88f, 0f);
                canopy.transform.localScale = new Vector3(Random.Range(2.4f, 3.6f), Random.Range(2.8f, 4.0f), Random.Range(2.4f, 3.6f));
                Destroy(canopy.GetComponent<Collider>());
                canopy.GetComponent<Renderer>().sharedMaterial = foliageMat;
            }
            else if (roll == 6)
            {
                // Tocón con corteza real + tronco caído ocasional (en vez de cilindro gris liso)
                GameObject stump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stump.transform.SetParent(root.transform, false);
                stump.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                stump.transform.localScale = new Vector3(0.68f, 0.65f, 0.64f);
                stump.GetComponent<Renderer>().sharedMaterial = trunkMat;

                GameObject fallenLog = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fallenLog.transform.SetParent(root.transform, false);
                fallenLog.transform.localPosition = new Vector3(1.1f, 0.26f, 0.4f);
                fallenLog.transform.localRotation = Quaternion.Euler(86f, Random.Range(0f, 180f), 0f);
                fallenLog.transform.localScale = new Vector3(0.36f, 1.45f, 0.36f);
                Destroy(fallenLog.GetComponent<Collider>()); // Evitar tropezones al escapar corriendo
                fallenLog.GetComponent<Renderer>().sharedMaterial = trunkMat;
            }
            else if (roll == 7)
            {
                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.transform.SetParent(root.transform, false);
                rock.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                rock.transform.localScale = new Vector3(Random.Range(1.0f, 1.8f), Random.Range(0.9f, 1.5f), Random.Range(1.0f, 1.7f));
                rock.GetComponent<Renderer>().sharedMaterial = rockMat;
            }
            else
            {
                GameObject bush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bush.transform.SetParent(root.transform, false);
                bush.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                bush.transform.localScale = new Vector3(1.5f, 1.4f, 1.5f);
                Destroy(bush.GetComponent<Collider>());
                bush.GetComponent<Renderer>().sharedMaterial = foliageMat;
            }

            return root;
        }

        private void BuildExitGate(Transform parent)
        {
            Vector3 exitPos = new Vector3(0f, ForestEnvironmentBuilder.SampleTerrainHeight(0f, 52f), 52f);
            if (exitGatePrefab != null)
            {
                exitGateInstance = Instantiate(exitGatePrefab, exitPos, Quaternion.identity, parent);
                exitGateInstance.name = "Forest_ExitCheckpointGate_Real";

                // Barrera física sólida para impedir atravesar el portón hacia el borde del mapa
                if (exitGateInstance.GetComponentInChildren<Collider>() == null)
                {
                    BoxCollider gateCol = exitGateInstance.AddComponent<BoxCollider>();
                    gateCol.center = new Vector3(0f, 2.0f, 0f);
                    gateCol.size = new Vector3(4.2f, 4.0f, 0.9f);
                }

                // Baliza verde-ámbar sutil para localizar la salida entre la niebla al desbloquearse
                GameObject lightObj = new GameObject("ExitGate_Beacon");
                lightObj.transform.SetParent(exitGateInstance.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 3.4f, -0.9f);
                Light l = lightObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.50f, 0.95f, 0.58f);
                l.range = 14f;
                l.intensity = 2.4f;
                l.shadows = LightShadows.None;
            }
            else
            {
                exitGateInstance = ForestEnvironmentBuilder.BuildExitCheckpointGate(parent, trunkMat, metalDarkMat, exitGlowMat);
            }

            exitInteractPoint = exitGateInstance.transform;
            exitGateInstance.SetActive(false);
        }

        private static void CreateGatePart(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void SetupPlayer()
        {
            CharacterController cc = FindFirstObjectByType<CharacterController>();
            if (cc != null)
            {
                playerCC = cc;
                playerTransform = cc.transform;
            }
            else
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null)
                {
                    playerTransform = p.transform;
                    playerCC = p.GetComponentInChildren<CharacterController>();
                }
            }

            if (playerCC != null)
            {
                // Subir ligeramente el stepOffset en el terreno natural del bosque para no atorarse con desniveles bajos
                // y asegurar radio >= 0.50m para que la cámara adelantada (+0.31m) nunca vea a través de árboles o cercas.
                playerCC.stepOffset = Mathf.Max(playerCC.stepOffset, 0.45f);
                playerCC.radius = Mathf.Max(playerCC.radius, 0.50f);
            }

            // Ritmo de terror equilibrado: caminar ágil (5.2) y correr claramente más rápido que El Velado (8.6 vs 4.8–6.6)
            // + Pisadas exclusivas de barro húmedo y hojas (sin sonar a piso interior de hospital)
            if (playerTransform != null)
            {
                var fpc = playerTransform.GetComponentInChildren<StarterAssets.FirstPersonController>(true);
                if (fpc != null)
                {
                    fpc.MoveSpeed = 5.2f;
                    fpc.SprintSpeed = 8.6f;
                    fpc.stepInterval = 0.46f;
                    fpc.BottomClamp = -68.0f; // Permite ver tus manos/pies y objetos en el suelo sin cortar el cuello/chamarra
                    generatedMudWalkClip = ForestAudioSynth.CreateForestMudStep(isRun: false);
                    generatedMudRunClip  = ForestAudioSynth.CreateForestMudStep(isRun: true);
                    fpc.walkSound = generatedMudWalkClip;
                    fpc.runSound  = generatedMudRunClip;

                    // Mismo encuadre corporal que en el Depósito (+0.31m adelante) + cuerpo -0.05m atrás = 0.36m libres de cuello
                    if (fpc.CinemachineCameraTarget != null)
                    {
                        bool isNora = PlayerPrefs.GetString("SelectedCharacter", "Male") == "Female";
                        fpc.CinemachineCameraTarget.transform.localPosition = isNora
                            ? new Vector3(-0.006f, 1.50f, 0.31f)
                            : new Vector3(-0.027f, 1.43f, 0.31f);
                    }
                }

                if (Camera.main != null)
                {
                    Camera.main.nearClipPlane = 0.12f; // 0.31m + 0.12m = 0.43m < 0.50m (imposible asomarse tras árboles/paredes)
                }

                // Mantener tu cuerpo visible (como en el Depósito) desplazándolo levemente hacia atrás/abajo para cero clipping
                foreach (Transform child in playerTransform.root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "ModelContainer")
                    {
                        Vector3 lp = child.localPosition;
                        lp.y = -0.15f;
                        lp.z = -0.05f;
                        child.localPosition = lp;
                        foreach (Renderer r in child.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        }
                        break;
                    }
                }
            }

            if (playerTransform != null && playerSpawnPoint != null)
            {
                TeleportPlayerToSpawn();
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.InicializarVidasParaMapa(3);
                    GameManager.Instance.RegistrarSpawnJugador(playerSpawnPoint.position, playerSpawnPoint.rotation);
                }
            }
        }

        private void SetupElVelado()
        {
            if (elVelado == null) elVelado = FindFirstObjectByType<ElVeladoAIController>();
            if (elVelado == null)
            {
                GameObject vObj = new GameObject("[ElVelado_AI]");
                elVelado = vObj.AddComponent<ElVeladoAIController>();
            }
            elVelado.SetAmbushPoints(cachedAmbushPoints);
        }

        private void SetupAmbientAudio()
        {
            // Ambiente nocturno 100% original del Bosque (sin reciclar audios de Túneles u Hospital)
            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.loop = true;
            ambientSource.spatialBlend = 0f;
            ambientSource.volume = 0.42f;

            if (ambientWindClip != null)
            {
                ambientSource.clip = ambientWindClip;
            }
            else
            {
                generatedAmbienceClip = ForestAudioSynth.CreateForestNightAmbience();
                ambientSource.clip = generatedAmbienceClip;
            }
            ambientSource.Play();

            if (loopShiftClip == null)
            {
                generatedShiftClip = ForestAudioSynth.CreateLoopShiftWhoosh();
                loopShiftClip = generatedShiftClip;
            }
        }

        private void TrySpawnSpareBatteryInClearing()
        {
            if (activeBatteryObj != null && activeBatteryObj.activeInHierarchy) return;
            if (activeBatteryObj != null) Destroy(activeBatteryObj);

            // Instanciar tu prefab real de batería apoyada exactamente sobre el suelo (sin flotar ni hundir su collider)
            float bx = Random.value < 0.5f ? -2.4f : 2.4f;
            float bz = 3.2f;
            float by = ForestEnvironmentBuilder.SampleTerrainHeight(bx, bz);
            Vector3 batPos = new Vector3(bx, by, bz);

            GameObject bat;
            if (batteryPrefab != null)
            {
                bat = Instantiate(batteryPrefab, batPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                bat.name = "Forest_SpareBattery";

                // Normalizar escalas negativas antes de medir los bounds para apoyarla limpia sobre el barro
                foreach (Transform t in bat.GetComponentsInChildren<Transform>(true))
                {
                    Vector3 s = t.localScale;
                    if (s.x < 0 || s.y < 0 || s.z < 0)
                        t.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                }

                Renderer[] rends = bat.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                    float dy = (by + 0.025f) - b.min.y;
                    bat.transform.position += new Vector3(0f, dy, 0f);
                }

                BatteryItem item = bat.GetComponentInChildren<BatteryItem>();
                if (item == null) item = bat.AddComponent<BatteryItem>();
                item.interactDistance = 3.8f;
            }
            else
            {
                bat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bat.name = "Forest_SpareBattery";
                bat.transform.position = batPos;
                bat.transform.localScale = new Vector3(0.08f, 0.12f, 0.08f);
                Renderer r = bat.GetComponent<Renderer>();
                if (r != null)
                {
                    Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    Material m = new Material(sh);
                    m.color = new Color(0.75f, 0.56f, 0.18f);
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", new Color(0.24f, 0.18f, 0.05f));
                    }
                    r.sharedMaterial = m;
                }
                Collider col = bat.GetComponent<Collider>();
                if (col != null) col.isTrigger = true;
                BatteryItem item = bat.AddComponent<BatteryItem>();
                item.interactDistance = 3.5f;
            }
            activeBatteryObj = bat;
        }

        private IEnumerator ShowOpeningMonologue()
        {
            yield return new WaitForSeconds(1.4f);
            if (LocalizationManager.Instance != null)
            {
                LevelIntroData.TriggerStartMonologue("forest");
            }
            else
            {
                PlayerMonologueManager.ShowLocalized("monologue_forest_intro", 5.5f);
            }
        }

        // ─── LÓGICA DEL BUCLE LIMINAL ─────────────────────────────────────────

        private void ConfigureNextLoop(bool isInitialStart)
        {
            bool exitReady = IsExitUnlocked;

            // Escalado progresivo de niebla, volumen del viento y tensión de El Velado
            float progress = RequiredStages > 0 ? Mathf.Clamp01(CurrentStage / (float)RequiredStages) : 0f;
            RenderSettings.fogDensity = Mathf.Lerp(fogDensity * 0.88f, fogDensity * 1.18f, progress);
            if (ambientSource != null)
            {
                ambientSource.volume = Mathf.Lerp(0.36f, 0.56f, progress);
                ambientSource.pitch  = Mathf.Lerp(0.95f, 1.08f, progress);
            }
            if (elVelado != null)
            {
                elVelado.SetTensionFactor(progress);
            }
            if (horrorDirector != null)
            {
                horrorDirector.SetTensionFactor(progress);
            }

            // Efecto P.T. / Déjà Vu: volver a ver exactamente el mismo Refugio + Barril + Farol derecho,
            // pero con pequeñas anomalías inquietantes cada vuelta para que te des cuenta de que el bosque se repite y muta
            ApplyLoopDejaVuShift(CurrentStage);

            if (exitGateInstance != null)
                exitGateInstance.SetActive(exitReady);

            if (exitReady)
            {
                // Tramo final: desactivar los triggers de los senderos para permitir llegar al portón en el centro
                for (int i = 0; i < branches.Count; i++)
                {
                    branches[i].ConfigureForLoop(correct: i == 1, hideAllForExit: true, clueType: currentClueType);
                }

                // El Velado aguarda en el cruce listo para la caza final desesperada en cuanto te acerques al portón
                climaxExitHuntTriggered = false;
                if (elVelado != null)
                {
                    float side = Random.value < 0.5f ? -5.2f : 5.2f;
                    Vector3 finalSpot = new Vector3(side, ForestEnvironmentBuilder.SampleTerrainHeight(side, 22f), 22f);
                    elVelado.ResetForNewLoop(finalSpot, ElVeladoAIController.CamouflageForm.Stump, forceStalk: true);
                }
                return;
            }

            // Elegir un nuevo sendero correcto distinto al anterior siempre que sea posible
            int nextBranch = Random.Range(0, 3);
            if (!isInitialStart && nextBranch == currentCorrectBranch)
                nextBranch = (nextBranch + Random.Range(1, 3)) % 3;
            currentCorrectBranch = nextBranch;

            // Rotar tipo de señal del bosque por bucle (Poste/Cinta -> Farol -> Piedras)
            currentClueType = (ForestTrailBranch.TrailClueType)(CurrentStage % 3);

            // A partir de deceptiveStartStage (Fácil: vuelta 5, Normal: vuelta 4, Difícil: vuelta 3):
            // - 1 de los 2 caminos trampa usa señal ENGAÑOSA
            // - Se apaga la luz cálida de ayuda en postes y piedras (obliga a usar linterna para distinguir bien)
            bool darkLateClues = CurrentStage >= deceptiveStartStage;
            currentDeceptiveBranch = -1;
            if (darkLateClues && branches.Count == 3)
            {
                currentDeceptiveBranch = (currentCorrectBranch + Random.Range(1, 3)) % 3;
            }

            for (int i = 0; i < branches.Count; i++)
            {
                branches[i].ConfigureForLoop(
                    correct: i == currentCorrectBranch,
                    hideAllForExit: false,
                    clueType: currentClueType,
                    deceptiveTrap: i == currentDeceptiveBranch,
                    hideHelperLight: darkLateClues
                );
            }

            // Sutil alteración liminal del bosque: rotar ligeramente árboles/props entre bucles
            if (!isInitialStart)
            {
                for (int i = 0; i < dynamicPropPool.Count; i++)
                {
                    if (dynamicPropPool[i] != null)
                        dynamicPropPool[i].transform.Rotate(0f, Random.Range(-35f, 35f), 0f);
                }
            }

            // Posicionar a El Velado con presión real incluso para jugadores que ya conocen las señales:
            // - Vuelta 1 (Stage 0): primer vistazo escalofriante acechando en el borde del claro.
            // - Vueltas 2+ (Stage >= 1): 65%–80% de las veces embosca al borde del CAMINO CORRECTO (como Estatua Mimética
            //   o pino seco a 3.6m de lado: si pasas sigiloso sin mirarlo fijo pasas con tensión; si haces speedrun corriendo
            //   o lo miras fijo, despierta y te obliga a cegarlo con la linterna o despistarlo!).
            if (elVelado != null && branches.Count == 3)
            {
                if (isInitialStart)
                {
                    Vector3 firstSightPos = new Vector3(5.6f, ForestEnvironmentBuilder.SampleTerrainHeight(5.6f, 2.5f), 2.5f);
                    elVelado.ResetForNewLoop(firstSightPos, ElVeladoAIController.CamouflageForm.Tree, forceStalk: true);
                }
                else
                {
                    float safeAmbushChance = Mathf.Lerp(0.65f, 0.82f, progress);
                    Vector3 ambushPos;
                    bool startStalking = CurrentStage >= 3 && Random.value < 0.35f;

                    if (Random.value < safeAmbushChance)
                    {
                        float side = Random.value < 0.5f ? -3.7f : 3.7f;
                        float along = Random.Range(9.0f, 15.5f);
                        ambushPos = branches[currentCorrectBranch].transform.TransformPoint(new Vector3(side, 0f, along));
                        ambushPos.y = ForestEnvironmentBuilder.SampleTerrainHeight(ambushPos.x, ambushPos.z);
                    }
                    else
                    {
                        // Vigilar cerca del cruce central para poner nervios mientras revisas las 3 señales
                        float cx = (Random.value < 0.5f ? -1f : 1f) * Random.Range(5.2f, 7.2f);
                        float cz = ForestEnvironmentBuilder.JunctionOrigin.z - Random.Range(1.5f, 5.5f);
                        ambushPos = new Vector3(cx, ForestEnvironmentBuilder.SampleTerrainHeight(cx, cz), cz);
                    }

                    ElVeladoAIController.CamouflageForm form = elVelado.PickRandomCamoForm();
                    elVelado.ResetForNewLoop(ambushPos, form, forceStalk: startStalking);
                }
            }

            // A mitad del bucle aparece la segunda nota de lore sobre el camuflaje de El Velado
            if (!loreNote2Spawned && CurrentStage >= Mathf.Max(2, RequiredStages / 2))
            {
                loreNote2Spawned = true;
                SpawnForestLoreNote(
                    null,
                    loreId: 42,
                    worldPos: new Vector3(2.35f, 0f, 1.8f),
                    titleKey: "forest_lore2_title",
                    bodyKey: "forest_lore2_body"
                );
            }

            // Cada 2 cruces ofrecer una batería de repuesto en el claro si no hay ninguna activa
            if (CurrentStage > 0 && CurrentStage % 2 == 0)
            {
                TrySpawnSpareBatteryInClearing();
            }
        }

        public void OnPlayerEnteredBranch(ForestTrailBranch branch)
        {
            if (isTransitioningLoop || victoryTriggered || IsExitUnlocked) return;

            // Si El Velado te está persiguiendo activamente, NO puedes saltarte la caza cruzando el sendero:
            // debes cegarlo con la linterna (Stunned) o despistarlo en la oscuridad primero.
            if (elVelado != null && elVelado.IsActivelyChasing)
            {
                branch.UnlockTriggerAfterDelay(1.8f);
                if (Time.time >= lastBlockedByHuntMsgTime + 3.5f)
                {
                    lastBlockedByHuntMsgTime = Time.time;
                    PlayerMonologueManager.ShowLocalized("monologue_forest_blocked_hunt", 4.2f);
                }
                return;
            }

            if (branch.isCorrectPath)
            {
                StartCoroutine(AdvanceLoopRoutine(branch));
            }
            else
            {
                StartCoroutine(WrongBranchPenaltyRoutine(branch));
            }
        }

        /// <summary>
        /// Bucle No-Euclidiano sin cortes (estilo P.T. / Exit 8):
        /// Cero pantalla negra y cero pausa al caminar; conserva tu ángulo relativo, inclinación de cámara,
        /// posición lateral y gotas de lluvia en el mismo frame para crear la ilusión de bosque infinito.
        /// </summary>
        private IEnumerator AdvanceLoopRoutine(ForestTrailBranch enteredBranch)
        {
            isTransitioningLoop = true;

            // 1. Sutil escalofrío sonoro de realidad doblándose (sin corte brusco)
            if (loopShiftClip != null)
            {
                AudioSource.PlayClipAtPoint(loopShiftClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 0.45f);
            }

            // 2. Salto no-euclidiano instantáneo en 1 solo frame conservando rumbo relativo, inclinación y lluvia
            CurrentStage++;
            SeamlessWarpFromBranch(enteredBranch);
            ConfigureNextLoop(isInitialStart: false);

            // Micro-detalle de terror: en bucles tardíos (cuando el bosque se deforma), la linterna sufre un leve parpadeo eléctrico de ~0.26s
            if (CurrentStage >= deceptiveStartStage && !IsExitUnlocked)
            {
                StartCoroutine(FlashlightLoopFlickerRoutine());
            }

            if (IsExitUnlocked)
            {
                PlayerMonologueManager.ShowLocalized("monologue_forest_exit_open", 5.0f);
            }
            else if (CurrentStage == 1)
            {
                PlayerMonologueManager.ShowLocalized("monologue_forest_loop_progress", 4.5f);
            }
            else if (CurrentStage >= deceptiveStartStage && !shownDeceptionHint)
            {
                shownDeceptionHint = true;
                PlayerMonologueManager.ShowLocalized("monologue_forest_deception", 5.5f);
            }

            // 3. Ola fugaz y muy sutil de bruma fría (nunca pantalla negra: solo un leve escalofrío visual de 0.6s)
            float baseTargetFog = RenderSettings.fogDensity;
            float t = 0f;
            while (t < 0.60f)
            {
                t += Time.deltaTime;
                float pulse = Mathf.Sin((t / 0.60f) * Mathf.PI);
                loopBlinkAlpha = pulse * 0.14f;
                RenderSettings.fogDensity = baseTargetFog + pulse * 0.022f;
                yield return null;
            }
            RenderSettings.fogDensity = baseTargetFog;
            loopBlinkAlpha = 0f;
            isTransitioningLoop = false;
        }

        private void SeamlessWarpFromBranch(ForestTrailBranch branch)
        {
            if (playerTransform == null) return;

            Vector3 oldPos = playerTransform.position;
            float localX = 0f;
            float relYaw = 0f;
            if (branch != null)
            {
                Vector3 lp = branch.transform.InverseTransformPoint(oldPos);
                localX = Mathf.Clamp(lp.x, -1.75f, 1.75f);
                relYaw = Mathf.DeltaAngle(branch.transform.eulerAngles.y, playerTransform.eulerAngles.y);
            }

            // Colocar al jugador bien atrás en el tramo oscuro inicial del camino (~10m antes del Refugio y el Poste Déjà Vu)
            // para que camines primero entre pinos oscuros y vuelva a aparecer frente a ti el mismo Refugio,
            // mientras que al voltear atrás el camino de barro se pierde normalmente entre los pinos
            float entryZ = -24.0f;
            float roadCurveX = Mathf.Sin((entryZ + 8f) * 0.085f) * 2.1f;
            float entryX = roadCurveX + localX;
            float entryY = ForestEnvironmentBuilder.SampleTerrainHeight(entryX, entryZ) + 0.08f;

            Vector3 newPos = new Vector3(entryX, entryY, entryZ);
            Quaternion newRot = Quaternion.Euler(0f, relYaw, 0f);
            Vector3 worldDelta = newPos - oldPos;

            if (playerCC != null) playerCC.enabled = false;
            playerTransform.position = newPos;
            playerTransform.rotation = newRot;
            Physics.SyncTransforms();
            if (playerCC != null) playerCC.enabled = true;

            // Avisar a Cinemachine para que teletransporte la cámara sin amortiguación ni arrastre
            CinemachineVirtualCamera[] vcams = playerTransform.root.GetComponentsInChildren<CinemachineVirtualCamera>(true);
            for (int i = 0; i < vcams.Length; i++)
            {
                if (vcams[i] != null && vcams[i].Follow != null)
                {
                    vcams[i].OnTargetObjectWarped(vcams[i].Follow, worldDelta);
                }
            }

            // Trasladar las gotas de lluvia vivas exactamente el mismo delta (cero saltos visuales en la lluvia)
            if (horrorDirector != null)
            {
                horrorDirector.ShiftRainParticlesByDelta(worldDelta);
            }
        }

        private IEnumerator WrongBranchPenaltyRoutine(ForestTrailBranch wrongBranch)
        {
            isTransitioningLoop = true;
            PlayerMonologueManager.ShowLocalized("monologue_forest_wrong_path", 4.5f);

            // Breve distorsión de niebla, devuelve al claro y DESPIERTA a El Velado en caza
            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.deltaTime;
                loopBlinkAlpha = Mathf.Clamp01(t / 0.22f) * 0.85f;
                yield return null;
            }

            TeleportPlayerToSpawn();

            // Re-habilitar los senderos del bucle actual para que pueda escapar por el correcto tras sobrevivir
            bool darkLateClues = CurrentStage >= deceptiveStartStage;
            for (int i = 0; i < branches.Count; i++)
            {
                branches[i].ConfigureForLoop(
                    correct: i == currentCorrectBranch,
                    hideAllForExit: false,
                    clueType: currentClueType,
                    deceptiveTrap: i == currentDeceptiveBranch,
                    hideHelperLight: darkLateClues
                );
            }

            if (elVelado != null)
            {
                Vector3 huntSpawn = playerSpawnPoint != null
                    ? playerSpawnPoint.position + new Vector3(Random.Range(-4f, 4f), 0f, 11f)
                    : wrongBranch.GetAmbushWorldPosition();
                elVelado.TriggerHuntFromWrongPath(huntSpawn);
            }

            t = 0f;
            while (t < 0.25f)
            {
                t += Time.deltaTime;
                loopBlinkAlpha = Mathf.Clamp01(1f - (t / 0.25f)) * 0.85f;
                yield return null;
            }
            loopBlinkAlpha = 0f;
            isTransitioningLoop = false;
        }

        private void ApplyLoopDejaVuShift(int stage)
        {
            // 0. Hoja maldita del Refugio (#41): presente y corrompiéndose cada vuelta,
            //    pero en la ÚLTIMA etapa (RequiredStages - 1) y en la salida desaparece misteriosamente de la banca.
            if (cursedOutpostNoteObj != null && RequiredStages > 0)
            {
                bool shouldBePresent = stage < RequiredStages - 1;
                if (cursedOutpostNoteObj.activeSelf != shouldBePresent)
                {
                    cursedOutpostNoteObj.SetActive(shouldBePresent);
                }
            }

            // 1. Barril Déjà Vu (derecho frente al Refugio): de pie en vuelta 1 -> volcado en vuelta 2 -> desplazado al borde en vuelta 4+
            if (dejaVuBarrelTr != null)
            {
                if (stage == 0)
                {
                    dejaVuBarrelTr.position = dejaVuBarrelHomePos;
                    dejaVuBarrelTr.rotation = Quaternion.Euler(0f, -12f, 0f);
                }
                else if (stage == 1 || stage == 2)
                {
                    dejaVuBarrelTr.position = dejaVuBarrelHomePos + new Vector3(-0.35f, -0.18f, 0.25f);
                    dejaVuBarrelTr.rotation = Quaternion.Euler(86f, 28f, -10f); // Aparece inexplicablemente tirado en el barro
                }
                else
                {
                    dejaVuBarrelTr.position = dejaVuBarrelHomePos + new Vector3(-0.85f, -0.18f, 0.95f);
                    dejaVuBarrelTr.rotation = Quaternion.Euler(88f, -52f, 14f); // Se acercó aún más al camino
                }
            }

            // 2. Poste Déjà Vu: se va inclinando poco a poco y su luz cambia de cálida -> fría -> roja inquietante
            if (dejaVuPostTr != null)
            {
                float tilt = stage == 0 ? 0f : Mathf.Min(stage * 3.8f, 16f);
                dejaVuPostTr.rotation = Quaternion.Euler(tilt * 0.4f, -22f, tilt);
            }

            if (dejaVuPostLightRef != null)
            {
                dejaVuPostLightRef.enabled = true;
                if (stage <= 1)
                {
                    dejaVuPostLightRef.color = new Color(1.0f, 0.72f, 0.36f);
                    dejaVuPostLightRef.intensity = 1.65f;
                }
                else if (stage == 2)
                {
                    dejaVuPostLightRef.color = new Color(0.62f, 0.80f, 1.0f); // Cambio inquietante a luz fría
                    dejaVuPostLightRef.intensity = 1.35f;
                }
                else if (stage == 3)
                {
                    dejaVuPostLightRef.color = new Color(0.95f, 0.56f, 0.28f);
                    dejaVuPostLightRef.intensity = 1.15f;
                }
                else
                {
                    dejaVuPostLightRef.color = new Color(0.92f, 0.18f, 0.16f); // Tinte rojo carmesí en las vueltas finales
                    dejaVuPostLightRef.intensity = 1.45f;
                }
            }

            // 3. Farol del Refugio del Guardabosques: cálido -> frío -> ¡APAGADO en vuelta 4! -> rojo tenue en vuelta 5+
            if (outpostLanternLightRef != null)
            {
                if (stage <= 1)
                {
                    outpostLanternLightRef.enabled = true;
                    outpostLanternLightRef.color = new Color(1.0f, 0.68f, 0.34f);
                }
                else if (stage == 2)
                {
                    outpostLanternLightRef.enabled = true;
                    outpostLanternLightRef.color = new Color(0.68f, 0.82f, 0.96f);
                }
                else if (stage == 3)
                {
                    outpostLanternLightRef.enabled = false; // El refugio donde leíste la nota ahora está completamente a oscuras
                }
                else
                {
                    outpostLanternLightRef.enabled = true;
                    outpostLanternLightRef.color = new Color(0.92f, 0.20f, 0.18f);
                }
            }
        }

        private void TeleportPlayerToSpawn()
        {
            if (playerTransform == null || playerSpawnPoint == null) return;

            Vector3 safePos = playerSpawnPoint.position;
            float groundY = ForestEnvironmentBuilder.SampleTerrainHeight(safePos.x, safePos.z);
            safePos.y = Mathf.Max(safePos.y, groundY + 0.45f);

            if (playerCC != null) playerCC.enabled = false;
            playerTransform.position = safePos;
            playerTransform.rotation = playerSpawnPoint.rotation;
            Physics.SyncTransforms();
            if (playerCC != null) playerCC.enabled = true;
        }

        private void LateUpdate()
        {
            // Protección continua anti-caída y anti-límites: si el jugador bajase del terreno o saliera de la arena,
            // lo devuelve suavemente sobre la superficie real sin quedarse atrapado nunca.
            if (playerTransform == null || victoryTriggered) return;

            Vector3 p = playerTransform.position;
            bool clampedXZ = false;
            float clampedX = Mathf.Clamp(p.x, -43.5f, 43.5f);
            float clampedZ = Mathf.Clamp(p.z, -27.0f, 57.0f);
            if (!Mathf.Approximately(clampedX, p.x) || !Mathf.Approximately(clampedZ, p.z))
            {
                p.x = clampedX;
                p.z = clampedZ;
                clampedXZ = true;
            }

            float groundY = ForestEnvironmentBuilder.SampleTerrainHeight(p.x, p.z);
            if (p.y < groundY - 0.35f || clampedXZ)
            {
                if (p.y < groundY - 0.35f) p.y = groundY + 0.30f;
                if (playerCC != null) playerCC.enabled = false;
                playerTransform.position = p;
                Physics.SyncTransforms();
                if (playerCC != null) playerCC.enabled = true;
            }
        }

        // ─── INTERACCIÓN CON EL PORTÓN DE SALIDA ──────────────────────────────

        private void Update()
        {
            // Red de seguridad anti-caída al vacío
            if (playerTransform != null && playerTransform.position.y < -4f)
            {
                TeleportPlayerToSpawn();
            }

            // Guía diegética única al llegar por primera vez al cruce de los 3 caminos
            if (!shownCrossroadsHint && CurrentStage == 0 && playerTransform != null && !victoryTriggered)
            {
                Vector3 j = ForestEnvironmentBuilder.JunctionOrigin;
                float distToFork = Vector2.Distance(
                    new Vector2(playerTransform.position.x, playerTransform.position.z),
                    new Vector2(j.x, j.z)
                );
                if (distToFork <= 9.5f)
                {
                    shownCrossroadsHint = true;
                    PlayerMonologueManager.ShowLocalized("monologue_forest_fork", 5.0f);
                }
            }

            if (victoryTriggered || !IsExitUnlocked || exitInteractPoint == null || playerTransform == null)
                return;

            // Pulso de la baliza verde industrial del Portón de Salida para guiar al jugador entre la tormenta
            if (exitBeaconLight != null)
            {
                exitBeaconLight.intensity = 2.1f + 1.1f * (0.5f + 0.5f * Mathf.Sin(Time.time * 4.2f));
            }

            // Clímax final (6/6): silencio súbito antinatural de viento y lluvia (~0.85s) justo antes del rugido y caza final de El Velado
            if (!climaxExitHuntTriggered && playerTransform.position.z >= 1.5f && elVelado != null)
            {
                climaxExitHuntTriggered = true;
                float side = playerTransform.position.x >= 0f ? -4.5f : 4.5f;
                Vector3 chaseStart = new Vector3(side, ForestEnvironmentBuilder.SampleTerrainHeight(side, 21f), 21f);
                StartCoroutine(ClimaxExitHuntWithSilenceRoutine(chaseStart));
            }

            float dist = Vector3.Distance(
                new Vector3(playerTransform.position.x, 0f, playerTransform.position.z),
                new Vector3(exitInteractPoint.position.x, 0f, exitInteractPoint.position.z)
            );

            if (dist <= 4.2f)
            {
                bool holding = Input.GetKey(KeyCode.E) || MobileInput.GetKey(KeyCode.E) || MobileInput.ePressed;
                if (holding)
                {
                    exitHoldTimer += Time.deltaTime;
                    if (exitHoldTimer >= 1.5f)
                    {
                        StartCoroutine(VictorySequenceRoutine());
                    }
                }
                else
                {
                    exitHoldTimer = Mathf.Max(0f, exitHoldTimer - Time.deltaTime * 2f);
                }
            }
            else
            {
                exitHoldTimer = 0f;
            }
        }

        private IEnumerator FlashlightLoopFlickerRoutine()
        {
            FlashlightController fl = playerTransform != null
                ? playerTransform.GetComponentInChildren<FlashlightController>()
                : null;
            if (fl == null) fl = FindFirstObjectByType<FlashlightController>();
            if (fl == null || fl.flashlightLight == null || !fl.flashlightLight.enabled)
                yield break;

            Light mainLight = fl.flashlightLight;
            Transform fillTr = mainLight.transform.Find("Player_Flashlight_Fill");
            Light fillLight = fillTr != null ? fillTr.GetComponent<Light>() : null;

            // Doble parpadeo eléctrico fugaz (~0.25s) sin alterar la batería ni dejar la linterna apagada
            mainLight.enabled = false;
            if (fillLight != null) fillLight.enabled = false;
            yield return new WaitForSeconds(0.06f);

            if (mainLight != null && fl.currentBattery > 0f)
            {
                mainLight.enabled = true;
                if (fillLight != null) fillLight.enabled = true;
            }
            yield return new WaitForSeconds(0.055f);

            if (mainLight != null)
            {
                mainLight.enabled = false;
                if (fillLight != null) fillLight.enabled = false;
            }
            yield return new WaitForSeconds(0.085f);

            if (mainLight != null && fl.currentBattery > 0f)
            {
                mainLight.enabled = true;
                if (fillLight != null) fillLight.enabled = true;
            }
        }

        private IEnumerator ClimaxExitHuntWithSilenceRoutine(Vector3 chaseStart)
        {
            // 1. Silencio antinatural de 0.85s: el viento y la tormenta se apagan de golpe antes del rugido
            float savedWindVol = ambientSource != null ? ambientSource.volume : 0.48f;
            if (horrorDirector != null)
            {
                horrorDirector.TriggerSuddenSilence(0.85f);
            }

            float t = 0f;
            while (t < 0.22f && !victoryTriggered)
            {
                t += Time.deltaTime;
                if (ambientSource != null)
                {
                    ambientSource.volume = Mathf.Lerp(savedWindVol, 0.02f, Mathf.Clamp01(t / 0.22f));
                }
                yield return null;
            }
            if (ambientSource != null && !victoryTriggered) ambientSource.volume = 0.02f;

            yield return new WaitForSeconds(0.63f);

            if (victoryTriggered) yield break;

            // 2. ¡Rugido y caza desesperada! El viento y la lluvia regresan de golpe con toda su fuerza
            if (ambientSource != null) ambientSource.volume = Mathf.Max(savedWindVol, 0.56f);
            if (elVelado != null)
            {
                elVelado.TriggerClimaxExitHunt(chaseStart);
            }
            PlayerMonologueManager.ShowLocalized("monologue_forest_climax_hunt", 4.5f);
        }

        private IEnumerator VictorySequenceRoutine()
        {
            victoryTriggered = true;
            SaveManager.MarkForestCompleted();

            // Detener a El Velado de inmediato para que no ataque ni deje latidos durante la salida
            if (elVelado != null)
            {
                elVelado.gameObject.SetActive(false);
            }

            // Congelar movimiento del jugador
            if (playerTransform != null)
            {
                var fpc = playerTransform.GetComponentInChildren<StarterAssets.FirstPersonController>();
                if (fpc != null) fpc.enabled = false;
            }

            // Reproducir el sonido metálico del portón abriéndose en 2D limpio mientras la pantalla se funde a negro
            if (exitSuccessClip != null)
            {
                AudioSource gateSrc = gameObject.AddComponent<AudioSource>();
                gateSrc.spatialBlend = 0f;
                gateSrc.ignoreListenerPause = true;
                gateSrc.volume = 1.0f;
                gateSrc.PlayOneShot(exitSuccessClip, 1.0f);
            }

            // Fundido a negro suave + bajada del viento para destacar el portón metálico abriéndose
            float startAmbVol = ambientSource != null ? ambientSource.volume : 0f;
            float t = 0f;
            while (t < 1.45f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 1.45f);
                victoryFadeAlpha = k;
                if (ambientSource != null) ambientSource.volume = Mathf.Lerp(startAmbVol, 0.08f, k);
                yield return null;
            }
            victoryFadeAlpha = 1f;
            victoryStep = 1;

            // Mostrar tarjeta de victoria del Capítulo 4
            t = 0f;
            while (t < 0.7f)
            {
                t += Time.unscaledDeltaTime;
                victoryTextAlpha = Mathf.Clamp01(t / 0.7f);
                yield return null;
            }
            victoryTextAlpha = 1f;
            yield return new WaitForSecondsRealtime(4.0f);

            t = 0f;
            while (t < 0.7f)
            {
                t += Time.unscaledDeltaTime;
                victoryTextAlpha = Mathf.Clamp01(1f - (t / 0.7f));
                yield return null;
            }

            if (SilentDecay.Core.AdManager.Instance != null)
            {
                SilentDecay.Core.AdManager.Instance.ShowInterstitialTransition(() => SceneManager.LoadScene("MainMenu"));
            }
            else
            {
                SceneManager.LoadScene("MainMenu");
            }
        }

        private void OnGUI()
        {
            if (blackTex == null)
            {
                blackTex = new Texture2D(2, 2);
                for (int x = 0; x < 2; x++)
                    for (int y = 0; y < 2; y++)
                        blackTex.SetPixel(x, y, Color.black);
                blackTex.Apply();
            }

            // 1. Parpadeo sutil de niebla durante transición de bucle
            if (loopBlinkAlpha > 0.01f && !victoryTriggered)
            {
                GUI.depth = -150;
                Color prev = GUI.color;
                GUI.color = new Color(nightFogColor.r, nightFogColor.g, nightFogColor.b, loopBlinkAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), blackTex);
                GUI.color = prev;
            }

            // 2. Pantalla final del Capítulo 4
            if (victoryTriggered)
            {
                GUI.depth = -250;
                Color prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, victoryFadeAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), blackTex);

                if (victoryStep > 0 && victoryTextAlpha > 0.01f)
                {
                    GUIStyle titleSt = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontStyle = FontStyle.Bold,
                        fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.055f), 26, 68),
                        wordWrap = true
                    };
                    titleSt.normal.textColor = new Color(0.95f, 0.94f, 0.90f, victoryTextAlpha);

                    GUIStyle subSt = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontStyle = FontStyle.Italic,
                        fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.032f), 18, 40),
                        wordWrap = true
                    };
                    subSt.normal.textColor = new Color(0.55f, 0.88f, 0.62f, victoryTextAlpha);

                    GUI.color = Color.white;
                    GUI.Label(new Rect(Screen.width * 0.1f, Screen.height * 0.36f, Screen.width * 0.8f, 90f), Loc.Get("forest_victory_title"), titleSt);
                    GUI.Label(new Rect(Screen.width * 0.1f, Screen.height * 0.50f, Screen.width * 0.8f, 70f), Loc.Get("forest_victory_sub"), subSt);
                }

                GUI.color = prev;
                return;
            }

            // 3. Prompt de salida al acercarse al Portón del Bosque
            if (IsExitUnlocked && exitInteractPoint != null && playerTransform != null && !HUDVisibility.ShouldHideGameplayHUD())
            {
                float dist = Vector3.Distance(
                    new Vector3(playerTransform.position.x, 0f, playerTransform.position.z),
                    new Vector3(exitInteractPoint.position.x, 0f, exitInteractPoint.position.z)
                );
                if (dist <= 4.2f)
                {
                    InteractionPromptUI.DrawPrompt(
                        Loc.Get("interact_forest_exit"),
                        new Color(0.45f, 0.95f, 0.55f),
                        showActionBadge: true,
                        holdProgress: exitHoldTimer > 0.02f ? Mathf.Clamp01(exitHoldTimer / 1.5f) : -1f
                    );
                }
            }
        }
    }
}
