using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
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
        public GameObject lanternPropPrefab;
        public GameObject signpostPropPrefab;
        public GameObject batteryPrefab;
        public Texture2D barkTextureOverride;

        [Header("Referencias de Escena (Se crean automáticamente si se dejan vacías)")]
        public Transform playerSpawnPoint;
        public ElVeladoAIController elVelado;

        [Header("Atmósfera y Niebla Nocturna")]
        public Color nightFogColor = new Color(0.032f, 0.044f, 0.052f, 1f);
        public float fogDensity = 0.056f;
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
        private ForestTrailBranch.TrailClueType currentClueType = ForestTrailBranch.TrailClueType.RibbonPost;
        private bool isTransitioningLoop = false;
        private float loopBlinkAlpha = 0f;
        private float exitHoldTimer = 0f;
        private bool loreNote2Spawned = false;

        // Estado de victoria
        private bool victoryTriggered = false;
        private int victoryStep = 0;
        private float victoryFadeAlpha = 0f;
        private float victoryTextAlpha = 0f;
        private Texture2D blackTex;

        // Audio ambiente original exclusivo del Bosque
        private AudioSource ambientSource;
        private AudioClip generatedAmbienceClip;
        private AudioClip generatedShiftClip;
        private GameObject activeBatteryObj;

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
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (blackTex != null) Destroy(blackTex);
            if (generatedAmbienceClip != null) Destroy(generatedAmbienceClip);
            if (generatedShiftClip != null) Destroy(generatedShiftClip);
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
            CurrentStage = 0;
        }

        private void SetupNightAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = nightFogColor;
            RenderSettings.fogDensity = fogDensity;

            float gamma = PlayerPrefs.GetFloat("GammaLevel", 1.0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.11f * gamma, 0.135f * gamma, 0.155f * gamma);
            RenderSettings.ambientIntensity = Mathf.Clamp(gamma * 0.90f, 0.55f, 1.6f);

            // Asegurar luz de luna azul-plata suave para destacar relieve del terreno y árboles
            Light moon = FindFirstObjectByType<Light>();
            if (moon != null && moon.type == LightType.Directional)
            {
                moon.color = new Color(0.58f, 0.70f, 0.86f);
                moon.intensity = Mathf.Max(moon.intensity, 0.36f);
            }

            if (Camera.main != null)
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
            GameObject arenaRoot = new GameObject("[Forest_Liminal_Arena]");
            arenaRoot.transform.position = Vector3.zero;

            // 1. Terreno 3D esculpido con colinas, camino orgánico de tierra/barro y Normal Map PBR
            ForestEnvironmentBuilder.BuildSculptedTerrain(arenaRoot.transform);

            // 2. Pasto y helechos 3D reales agrupados en 1 Draw Call bordeando el camino y colinas
            ForestEnvironmentBuilder.BuildBatchedForestGrass(arenaRoot.transform);

            // Punto de spawn al inicio del camino forestal (con margen limpio sobre el MeshCollider)
            if (playerSpawnPoint == null)
            {
                GameObject sp = new GameObject("Forest_PlayerSpawn");
                sp.transform.SetParent(arenaRoot.transform, false);
                float sy = ForestEnvironmentBuilder.SampleTerrainHeight(0f, -6.5f) + 0.45f;
                sp.transform.position = new Vector3(0f, sy, -6.5f);
                sp.transform.rotation = Quaternion.identity;
                playerSpawnPoint = sp.transform;
            }

            // 3. Puesto del Guardabosques con farol cálido parpadeante (usa el modelo 3D real si está asignado)
            Vector3 outpostTableNotePos;
            ForestEnvironmentBuilder.BuildRangerOutpost(arenaRoot.transform, trunkMat, metalDarkMat, out outpostTableNotePos, lanternPropPrefab);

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

                Vector3 signLocalRaw = new Vector3(i == 0 ? -2.4f : (i == 2 ? 2.4f : 2.3f), 0f, 5.4f);
                Vector3 signWorld = bObj.transform.TransformPoint(signLocalRaw);
                signLocalRaw.y = ForestEnvironmentBuilder.SampleTerrainHeight(signWorld.x, signWorld.z);

                Vector3 trigLocalRaw = new Vector3(0f, 1.5f, 22.5f);
                Vector3 trigWorld = bObj.transform.TransformPoint(trigLocalRaw);
                trigLocalRaw.y = ForestEnvironmentBuilder.SampleTerrainHeight(trigWorld.x, trigWorld.z) + 1.5f;

                Vector3 ambLocalRaw = new Vector3(i == 0 ? 3.0f : -3.0f, 0f, 12.5f);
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
        }

        private void SpawnForestLoreNote(Transform parent, int loreId, Vector3 worldPos, string titleKey, string bodyKey)
        {
            float groundY = ForestEnvironmentBuilder.SampleTerrainHeight(worldPos.x, worldPos.z);

            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = $"ForestLorePedestal_{loreId}";
            if (parent != null) pedestal.transform.SetParent(parent, false);
            pedestal.transform.position = new Vector3(worldPos.x, groundY + 0.36f, worldPos.z);
            pedestal.transform.localScale = new Vector3(0.55f, 0.42f, 0.55f);
            Renderer pRend = pedestal.GetComponent<Renderer>();
            if (pRend != null && trunkMat != null) pRend.sharedMaterial = trunkMat;

            SpawnForestLoreNoteOnSurface(parent, loreId, new Vector3(worldPos.x, groundY + 0.80f, worldPos.z), titleKey, bodyKey);
        }

        private void BuildPerimeterWalls(Transform parent)
        {
            GameObject walls = new GameObject("PerimeterBounds");
            walls.transform.SetParent(parent, false);
            // Muros invisibles gruesos (6m) y altos (30m) dentro del terreno esculpido para evitar atravesar límites corriendo
            CreateInvisibleWall(walls.transform, "Wall_Back",  new Vector3(0f, 10f, -14.5f), new Vector3(72f, 30f, 6f));
            CreateInvisibleWall(walls.transform, "Wall_Front", new Vector3(0f, 10f,  35.5f), new Vector3(72f, 30f, 6f));
            CreateInvisibleWall(walls.transform, "Wall_Left",  new Vector3(-31f, 10f, 11f),  new Vector3(6f, 30f, 58f));
            CreateInvisibleWall(walls.transform, "Wall_Right", new Vector3( 31f, 10f, 11f),  new Vector3(6f, 30f, 58f));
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
            Vector3 exitPos = new Vector3(0f, ForestEnvironmentBuilder.SampleTerrainHeight(0f, 31f), 31f);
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
                playerCC.stepOffset = Mathf.Max(playerCC.stepOffset, 0.45f);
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
            if (activeBatteryObj != null) return;

            // Instanciar tu prefab real de batería (o respaldo discreto) apoyada sobre el terreno junto al camino
            float bx = Random.value < 0.5f ? -2.4f : 2.4f;
            float bz = 3.2f;
            float by = ForestEnvironmentBuilder.SampleTerrainHeight(bx, bz);
            Vector3 batPos = new Vector3(bx, by + 0.12f, bz);

            GameObject bat;
            if (batteryPrefab != null)
            {
                bat = Instantiate(batteryPrefab, batPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                bat.name = "Forest_SpareBattery";
                if (bat.GetComponentInChildren<BatteryItem>() == null)
                {
                    BatteryItem item = bat.AddComponent<BatteryItem>();
                    item.interactDistance = 3.5f;
                }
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
            yield return new WaitForSeconds(1.2f);
            PlayerMonologueManager.ShowLocalized("monologue_forest_intro", 5.5f);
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

            if (exitGateInstance != null)
                exitGateInstance.SetActive(exitReady);

            if (exitReady)
            {
                // Tramo final: desactivar los triggers de los senderos para permitir llegar al portón en el centro
                for (int i = 0; i < branches.Count; i++)
                {
                    branches[i].ConfigureForLoop(correct: i == 1, hideAllForExit: true, clueType: currentClueType);
                }

                // Último acecho de El Velado observando desde el borde del camino
                if (elVelado != null && cachedAmbushPoints.Count > 0)
                {
                    Vector3 finalSpot = cachedAmbushPoints[Random.Range(0, cachedAmbushPoints.Count)];
                    elVelado.ResetForNewLoop(finalSpot, ElVeladoAIController.CamouflageForm.Tree, forceStalk: true);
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

            for (int i = 0; i < branches.Count; i++)
            {
                branches[i].ConfigureForLoop(correct: i == currentCorrectBranch, hideAllForExit: false, clueType: currentClueType);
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

            // Posicionar a El Velado:
            // - Al inicio (Stage 0), aparece acechando en su forma real 3D de 2.8m entre la niebla al borde del claro
            //   para dar un primer vistazo escalofriante; en los siguientes bucles se camufla cerca de un sendero TRAMPA.
            if (elVelado != null && branches.Count == 3)
            {
                if (isInitialStart)
                {
                    Vector3 firstSightPos = new Vector3(4.2f, ForestEnvironmentBuilder.SampleTerrainHeight(4.2f, 6.8f), 6.8f);
                    elVelado.ResetForNewLoop(firstSightPos, ElVeladoAIController.CamouflageForm.Tree, forceStalk: true);
                }
                else
                {
                    int trapBranch = (currentCorrectBranch + Random.Range(1, 3)) % 3;
                    Vector3 ambushPos = branches[trapBranch].GetAmbushWorldPosition();
                    ElVeladoAIController.CamouflageForm form = (ElVeladoAIController.CamouflageForm)Random.Range(0, 4);
                    elVelado.ResetForNewLoop(ambushPos, form, forceStalk: false);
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

            if (branch.isCorrectPath)
            {
                StartCoroutine(AdvanceLoopRoutine());
            }
            else
            {
                StartCoroutine(WrongBranchPenaltyRoutine(branch));
            }
        }

        private IEnumerator AdvanceLoopRoutine()
        {
            isTransitioningLoop = true;

            if (loopShiftClip != null)
                AudioSource.PlayClipAtPoint(loopShiftClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 0.65f);

            // Breve parpadeo de niebla (0.28s) para un bucle liminal sin cortes bruscos
            float t = 0f;
            while (t < 0.25f)
            {
                t += Time.deltaTime;
                loopBlinkAlpha = Mathf.Clamp01(t / 0.25f);
                yield return null;
            }

            CurrentStage++;
            TeleportPlayerToSpawn();
            ConfigureNextLoop(isInitialStart: false);

            if (IsExitUnlocked)
            {
                PlayerMonologueManager.ShowLocalized("monologue_forest_exit_open", 5.0f);
            }
            else if (CurrentStage == 1)
            {
                PlayerMonologueManager.ShowLocalized("monologue_forest_loop_progress", 4.0f);
            }

            t = 0f;
            while (t < 0.30f)
            {
                t += Time.deltaTime;
                loopBlinkAlpha = Mathf.Clamp01(1f - (t / 0.30f));
                yield return null;
            }
            loopBlinkAlpha = 0f;
            isTransitioningLoop = false;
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
            for (int i = 0; i < branches.Count; i++)
            {
                branches[i].ConfigureForLoop(correct: i == currentCorrectBranch, hideAllForExit: false, clueType: currentClueType);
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
            float clampedX = Mathf.Clamp(p.x, -27.5f, 27.5f);
            float clampedZ = Mathf.Clamp(p.z, -11.2f, 32.2f);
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

            if (victoryTriggered || !IsExitUnlocked || exitInteractPoint == null || playerTransform == null)
                return;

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

        private IEnumerator VictorySequenceRoutine()
        {
            victoryTriggered = true;
            SaveManager.MarkForestCompleted();

            if (exitSuccessClip != null)
                AudioSource.PlayClipAtPoint(exitSuccessClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 1f);

            // Congelar movimiento del jugador
            if (playerTransform != null)
            {
                var fpc = playerTransform.GetComponentInChildren<StarterAssets.FirstPersonController>();
                if (fpc != null) fpc.enabled = false;
            }

            // Fundido a negro
            float t = 0f;
            while (t < 1.2f)
            {
                t += Time.unscaledDeltaTime;
                victoryFadeAlpha = Mathf.Clamp01(t / 1.2f);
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
