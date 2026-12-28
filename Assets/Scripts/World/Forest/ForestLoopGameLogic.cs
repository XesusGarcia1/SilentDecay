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
        public Texture2D barkTextureOverride;

        [Header("Referencias de Escena (Se crean automáticamente si se dejan vacías)")]
        public Transform playerSpawnPoint;
        public ElVeladoAIController elVelado;

        [Header("Atmósfera y Niebla Nocturna")]
        public Color nightFogColor = new Color(0.03f, 0.04f, 0.038f, 1f);
        public float fogDensity = 0.068f;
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
        private bool isTransitioningLoop = false;
        private float loopBlinkAlpha = 0f;
        private float exitHoldTimer = 0f;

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
            RenderSettings.ambientLight = new Color(0.08f * gamma, 0.095f * gamma, 0.09f * gamma);
            RenderSettings.ambientIntensity = Mathf.Clamp(gamma * 0.75f, 0.45f, 1.5f);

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
            trunkMat.color = new Color(0.32f, 0.28f, 0.22f);
            if (barkTextureOverride != null)
            {
                if (trunkMat.HasProperty("_BaseMap")) trunkMat.SetTexture("_BaseMap", barkTextureOverride);
                else trunkMat.mainTexture = barkTextureOverride;
            }
            if (trunkMat.HasProperty("_Smoothness")) trunkMat.SetFloat("_Smoothness", 0.14f);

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

            // 1. Suelo del claro y senderos (si no existe suelo físico bajo 0,0,0)
            if (!Physics.Raycast(new Vector3(0f, 3f, 0f), Vector3.down, 6f))
            {
                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "ForestFloor";
                floor.transform.SetParent(arenaRoot.transform, false);
                floor.transform.position = new Vector3(0f, -0.5f, 14f);
                floor.transform.localScale = new Vector3(90f, 1f, 95f);
                floor.GetComponent<Renderer>().sharedMaterial = groundMat;
            }

            // Punto de spawn al inicio del sendero (mirando hacia el cruce en +Z)
            if (playerSpawnPoint == null)
            {
                GameObject sp = new GameObject("Forest_PlayerSpawn");
                sp.transform.SetParent(arenaRoot.transform, false);
                sp.transform.position = new Vector3(0f, 0.1f, -6f);
                sp.transform.rotation = Quaternion.identity;
                playerSpawnPoint = sp.transform;
            }

            // Sendero de entrada al cruce
            CreatePathStrip(arenaRoot.transform, new Vector3(0f, 0.02f, 2f), new Vector3(4.2f, 0.04f, 22f), Quaternion.identity);

            // 2. Construir los 3 senderos divergentes (Izquierda -42°, Centro 0°, Derecha +42°)
            float[] branchAngles = new float[] { -42f, 0f, 42f };
            Vector3 junctionOrigin = new Vector3(0f, 0f, 11f);
            branches.Clear();
            cachedAmbushPoints.Clear();

            for (int i = 0; i < 3; i++)
            {
                GameObject bObj = new GameObject($"ForestBranch_{i}");
                bObj.transform.SetParent(arenaRoot.transform, false);
                bObj.transform.position = junctionOrigin;
                bObj.transform.rotation = Quaternion.Euler(0f, branchAngles[i], 0f);

                // Tira visual del sendero de tierra
                CreatePathStrip(bObj.transform, new Vector3(0f, 0.02f, 12.5f), new Vector3(3.8f, 0.04f, 25f), Quaternion.identity);

                ForestTrailBranch branch = bObj.AddComponent<ForestTrailBranch>();
                branch.InitializeBranch(
                    index: i,
                    signLocalPos: new Vector3(i == 0 ? -2.4f : (i == 2 ? 2.4f : 2.3f), 0f, 5.2f),
                    triggerLocalPos: new Vector3(0f, 1.5f, 22.5f),
                    ambushLocalPos: new Vector3(i == 0 ? 2.8f : -2.8f, 0f, 12.5f)
                );
                branches.Add(branch);

                // Puntos de emboscada a lo largo de los costados de cada sendero
                cachedAmbushPoints.Add(bObj.transform.TransformPoint(new Vector3(-3.6f, 0f, 8.5f)));
                cachedAmbushPoints.Add(bObj.transform.TransformPoint(new Vector3( 3.6f, 0f, 14.5f)));
                cachedAmbushPoints.Add(bObj.transform.TransformPoint(new Vector3(-3.2f, 0f, 18.0f)));
            }

            // Puntos de emboscada alrededor del claro inicial (detrás y a los lados)
            cachedAmbushPoints.Add(new Vector3(-7.5f, 0f, 2f));
            cachedAmbushPoints.Add(new Vector3( 7.5f, 0f, 2f));
            cachedAmbushPoints.Add(new Vector3(-8.0f, 0f, 9f));
            cachedAmbushPoints.Add(new Vector3( 8.0f, 0f, 9f));
            cachedAmbushPoints.Add(new Vector3(-5.5f, 0f, -11f));
            cachedAmbushPoints.Add(new Vector3( 5.5f, 0f, -11f));

            // 3. Perímetro denso de árboles, troncos, rocas y maleza (excluyendo las franjas caminables)
            SpawnForestDecorations(arenaRoot.transform);

            // 4. Portón de salida del bosque (oculto hasta completar todos los cruces)
            BuildExitGate(arenaRoot.transform);

            // 5. Límites invisibles del perímetro para que el jugador no salga al vacío
            BuildPerimeterWalls(arenaRoot.transform);

            // 6. Esporas/polvo nocturno tenue flotando en el haz de la linterna
            CreateMistParticles(arenaRoot.transform);
        }

        private void BuildPerimeterWalls(Transform parent)
        {
            GameObject walls = new GameObject("PerimeterBounds");
            walls.transform.SetParent(parent, false);
            CreateInvisibleWall(walls.transform, "Wall_Back",  new Vector3(0f, 4f, -15f), new Vector3(72f, 8f, 2f));
            CreateInvisibleWall(walls.transform, "Wall_Front", new Vector3(0f, 4f,  42f), new Vector3(72f, 8f, 2f));
            CreateInvisibleWall(walls.transform, "Wall_Left",  new Vector3(-34f, 4f, 14f), new Vector3(2f, 8f, 60f));
            CreateInvisibleWall(walls.transform, "Wall_Right", new Vector3( 34f, 4f, 14f), new Vector3(2f, 8f, 60f));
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

            // Generar anillo denso de árboles y props alrededor del claro y entre los 3 senderos
            List<Vector3> placedPositions = new List<Vector3>();
            int spawned = 0;
            for (int attempt = 0; attempt < 340 && spawned < 78; attempt++)
            {
                float x = Random.Range(-30f, 30f);
                float z = Random.Range(-16f, 40f);
                Vector3 candidate = new Vector3(x, 0f, z);

                if (IsInsideWalkableTrail(candidate)) continue;

                // Evitar que los pinos/rocas reales se amontonen encima unos de otros
                bool tooClose = false;
                for (int j = 0; j < placedPositions.Count; j++)
                {
                    if ((placedPositions[j] - candidate).sqrMagnitude < 10.5f)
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

                if (ensureCollider && inst.GetComponentInChildren<Collider>() == null)
                {
                    Renderer rend = inst.GetComponentInChildren<Renderer>();
                    if (rend != null)
                    {
                        BoxCollider bc = inst.AddComponent<BoxCollider>();
                        Bounds b = rend.bounds;
                        bc.center = inst.transform.InverseTransformPoint(b.center);
                        Vector3 lossy = inst.transform.lossyScale;
                        bc.size = new Vector3(
                            lossy.x > 0.001f ? b.size.x / lossy.x : b.size.x,
                            lossy.y > 0.001f ? b.size.y / lossy.y : b.size.y,
                            lossy.z > 0.001f ? b.size.z / lossy.z : b.size.z
                        );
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
            Vector3 exitPos = new Vector3(0f, 0f, 31f);
            if (exitGatePrefab != null)
            {
                exitGateInstance = Instantiate(exitGatePrefab, exitPos, Quaternion.identity, parent);
            }
            else
            {
                exitGateInstance = new GameObject("Forest_ExitGate_Prototype");
                exitGateInstance.transform.SetParent(parent, false);
                exitGateInstance.transform.position = exitPos;

                // Dos pilares de salida con arco y luz sutil de evacuación en la niebla
                CreateGatePart(exitGateInstance.transform, new Vector3(-2.1f, 2.0f, 0f), new Vector3(0.45f, 4.0f, 0.45f), trunkMat);
                CreateGatePart(exitGateInstance.transform, new Vector3( 2.1f, 2.0f, 0f), new Vector3(0.45f, 4.0f, 0.45f), trunkMat);
                CreateGatePart(exitGateInstance.transform, new Vector3(0f, 3.9f, 0f), new Vector3(4.8f, 0.45f, 0.55f), trunkMat);
                CreateGatePart(exitGateInstance.transform, new Vector3(0f, 3.55f, -0.25f), new Vector3(1.4f, 0.25f, 0.15f), exitGlowMat);

                GameObject lightObj = new GameObject("ExitGate_Beacon");
                lightObj.transform.SetParent(exitGateInstance.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 3.2f, -0.6f);
                Light l = lightObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.55f, 0.92f, 0.62f);
                l.range = 11f;
                l.intensity = 1.6f;
                l.shadows = LightShadows.None;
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

            // Instanciar una batería de repuesto cerca del cruce para evitar quedarse sin linterna
            Vector3 batPos = new Vector3(Random.value < 0.5f ? -2.2f : 2.2f, 0.25f, 3.5f);
            GameObject bat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bat.name = "Forest_SpareBattery";
            bat.transform.position = batPos;
            bat.transform.localScale = new Vector3(0.14f, 0.18f, 0.14f);
            Renderer r = bat.GetComponent<Renderer>();
            if (r != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material m = new Material(sh);
                m.color = new Color(0.85f, 0.62f, 0.15f);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(0.32f, 0.24f, 0.06f));
                }
                r.sharedMaterial = m;
            }
            Collider col = bat.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            BatteryItem item = bat.AddComponent<BatteryItem>();
            item.interactDistance = 3.5f;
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

            if (exitGateInstance != null)
                exitGateInstance.SetActive(exitReady);

            if (exitReady)
            {
                // Tramo final: desactivar los triggers de los senderos para permitir llegar al portón en el centro
                for (int i = 0; i < branches.Count; i++)
                {
                    branches[i].ConfigureForLoop(correct: i == 1, hideAllForExit: true);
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

            for (int i = 0; i < branches.Count; i++)
            {
                branches[i].ConfigureForLoop(correct: i == currentCorrectBranch, hideAllForExit: false);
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

            // Posicionar a El Velado camuflado cerca de uno de los dos senderos TRAMPA
            if (elVelado != null && branches.Count == 3)
            {
                int trapBranch = (currentCorrectBranch + Random.Range(1, 3)) % 3;
                Vector3 ambushPos = branches[trapBranch].GetAmbushWorldPosition();
                ElVeladoAIController.CamouflageForm form = (ElVeladoAIController.CamouflageForm)Random.Range(0, 4);
                elVelado.ResetForNewLoop(ambushPos, form, forceStalk: false);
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
                branches[i].ConfigureForLoop(correct: i == currentCorrectBranch, hideAllForExit: false);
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

            if (playerCC != null) playerCC.enabled = false;
            playerTransform.position = playerSpawnPoint.position;
            playerTransform.rotation = playerSpawnPoint.rotation;
            Physics.SyncTransforms();
            if (playerCC != null) playerCC.enabled = true;
        }

        // ─── INTERACCIÓN CON EL PORTÓN DE SALIDA ──────────────────────────────

        private void Update()
        {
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
