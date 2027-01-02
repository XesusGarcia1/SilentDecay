using UnityEngine;

namespace SilentDecay.Forest
{
    /// <summary>
    /// Representa uno de los 3 senderos de un cruce del Bosque Liminal (Izquierda, Centro, Derecha).
    /// Soporta 3 tipos rotativos de señales del bosque para mantener la observación y paranoia en cada bucle:
    /// - RibbonPost: Poste firme con cinta forestal cálida vs. poste partido con marcas oscuras cruzadas.
    /// - CampLantern: Farol cálido estable vs. farol roto/muerto parpadeando en rojo apagado.
    /// - StoneCairn: Montículo equilibrado de piedras guía vs. piedras derrumbadas con ramas en X.
    /// </summary>
    public class ForestTrailBranch : MonoBehaviour
    {
        public enum TrailClueType
        {
            RibbonPost = 0,
            CampLantern = 1,
            StoneCairn = 2
        }

        public int branchIndex = 0; // 0 = Izquierda, 1 = Centro, 2 = Derecha
        public bool isCorrectPath = false;

        [Header("Visuales Personalizados (Opcionales — usa prototipo si están vacíos)")]
        public GameObject trueSignVisual;
        public GameObject falseSignVisual;

        [Header("Punto de Emboscada de El Velado en este sendero")]
        public Transform ambushAnchor;

        [SerializeField] private GameObject trueLanternVisual;
        [SerializeField] private GameObject falseLanternVisual;
        [SerializeField] private GameObject trueCairnVisual;
        [SerializeField] private GameObject falseCairnVisual;
        [SerializeField] private Light safeLanternLight;
        [SerializeField] private Light trapLanternLight;
        private TrailClueType activeClueType = TrailClueType.RibbonPost;
        private bool isDeceptiveTrap = false;

        // Referencias a los visuales internos para poder deformarlos sutilmente en modo trampa engañosa (vueltas 4-6)
        private Transform falseSignRealTr;
        private Light deceptiveSignLight;
        private GameObject deceptiveLanternVisual;
        private Light deceptiveLanternLight;
        private GameObject deceptiveCairnVisual;
        private bool cairnsUpgradedWithRealRocks = false;
        private GameObject[] cachedRockPrefabs;
        private Light safeSignHelperLight;
        private Light safeCairnHelperLight;
        private bool hideHelperLightsActive = false;

        private bool triggerLocked = false;
        private float unlockTime = 0f;
        private bool branchTriggerActive = true;
        private Transform cachedPlayerTransform;

        private static Material woodMat;
        private static Material metalDarkMat;
        private static Material stoneMat;
        private static Material ribbonSafeMat;
        private static Material lanternWarmMat;
        private static Material rotDangerMat;

        public static void SetSharedMaterials(Material wood, Material metal, Material stone, Material ribbon, Material lanternWarm, Material rotDanger)
        {
            if (wood != null) woodMat = wood;
            if (metal != null) metalDarkMat = metal;
            if (stone != null) stoneMat = stone;
            if (ribbon != null) ribbonSafeMat = ribbon;
            if (lanternWarm != null) lanternWarmMat = lanternWarm;
            if (rotDanger != null) rotDangerMat = rotDanger;
        }

        public void InitializeBranch(int index, Vector3 signLocalPos, Vector3 triggerLocalPos, Vector3 ambushLocalPos, GameObject signpostPrefab = null, GameObject lanternPrefab = null)
        {
            branchIndex = index;
            EnsureMaterials();

            if (trueSignVisual == null)  trueSignVisual  = BuildTrueRibbonPost(signLocalPos, signpostPrefab);
            if (falseSignVisual == null) falseSignVisual = BuildFalseRibbonPost(signLocalPos, signpostPrefab);

            trueLanternVisual  = BuildTrueLantern(signLocalPos, lanternPrefab);
            falseLanternVisual = BuildFalseLantern(signLocalPos, lanternPrefab);
            trueCairnVisual    = BuildTrueStoneCairn(signLocalPos);
            falseCairnVisual   = BuildFalseStoneCairn(signLocalPos);

            if (ambushAnchor == null)
            {
                GameObject amb = new GameObject($"AmbushAnchor_{index}");
                amb.transform.SetParent(transform, false);
                amb.transform.localPosition = ambushLocalPos;
                ambushAnchor = amb.transform;
            }

            GameObject trigObj = new GameObject($"BranchTrigger_{index}");
            trigObj.transform.SetParent(transform, false);
            trigObj.transform.localPosition = triggerLocalPos;

            BoxCollider bc = trigObj.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(7.5f, 4.5f, 3.5f);

            BranchTriggerRelay relay = trigObj.AddComponent<BranchTriggerRelay>();
            relay.owner = this;
        }

        public void ConfigureForLoop(bool correct, bool hideAllForExit = false, TrailClueType clueType = TrailClueType.RibbonPost, bool deceptiveTrap = false, bool hideHelperLight = false)
        {
            isCorrectPath = correct;
            activeClueType = clueType;
            isDeceptiveTrap = !correct && deceptiveTrap;
            hideHelperLightsActive = hideHelperLight;
            branchTriggerActive = !hideAllForExit;
            triggerLocked = false;
            unlockTime = Time.time + 1.0f;

            // Desactivar todas primero
            SetActiveSafe(trueSignVisual, false);
            SetActiveSafe(falseSignVisual, false);
            SetActiveSafe(trueLanternVisual, false);
            SetActiveSafe(falseLanternVisual, false);
            SetActiveSafe(deceptiveLanternVisual, false);
            SetActiveSafe(trueCairnVisual, false);
            SetActiveSafe(falseCairnVisual, false);
            SetActiveSafe(deceptiveCairnVisual, false);

            if (hideAllForExit) return;

            ApplyHelperLightVisibility();

            switch (clueType)
            {
                case TrailClueType.RibbonPost:
                    if (correct)
                    {
                        SetActiveSafe(trueSignVisual, true);
                    }
                    else
                    {
                        SetActiveSafe(falseSignVisual, true);
                        ApplyFalseSignPose(isDeceptiveTrap);
                    }
                    break;

                case TrailClueType.CampLantern:
                    if (correct)
                    {
                        SetActiveSafe(trueLanternVisual, true);
                    }
                    else if (isDeceptiveTrap)
                    {
                        EnsureDeceptiveLanternVisual();
                        SetActiveSafe(deceptiveLanternVisual, true);
                    }
                    else
                    {
                        SetActiveSafe(falseLanternVisual, true);
                    }
                    break;

                case TrailClueType.StoneCairn:
                    if (correct)
                    {
                        SetActiveSafe(trueCairnVisual, true);
                    }
                    else if (isDeceptiveTrap)
                    {
                        EnsureDeceptiveCairnVisual();
                        SetActiveSafe(deceptiveCairnVisual, true);
                    }
                    else
                    {
                        SetActiveSafe(falseCairnVisual, true);
                    }
                    break;
            }
        }

        private void Update()
        {
            if (activeClueType == TrailClueType.CampLantern)
            {
                if (safeLanternLight != null && safeLanternLight.gameObject.activeInHierarchy)
                {
                    // Llama cálida suave y estable
                    safeLanternLight.intensity = 1.45f + Mathf.Sin(Time.time * 4.5f + branchIndex) * 0.14f;
                }
                if (trapLanternLight != null && trapLanternLight.gameObject.activeInHierarchy)
                {
                    // Parpadeo errático/muerto en rojo apagado
                    float err = Mathf.PerlinNoise(Time.time * 14f + branchIndex * 5f, 0.2f);
                    trapLanternLight.intensity = err > 0.62f ? 0.85f : 0.05f;
                }
                if (deceptiveLanternLight != null && deceptiveLanternLight.gameObject.activeInHierarchy)
                {
                    // Trampa engañosa (vueltas 4-6): parece amarilla/cálida 1.3s y luego falla y tiembla en rojo enfermizo
                    float cycle = (Time.time + branchIndex * 0.7f) % 2.1f;
                    if (cycle < 1.35f)
                    {
                        deceptiveLanternLight.color = new Color(0.95f, 0.72f, 0.34f);
                        deceptiveLanternLight.intensity = 1.28f + Mathf.Sin(Time.time * 16f) * 0.16f;
                    }
                    else
                    {
                        float stutter = Mathf.PerlinNoise(Time.time * 26f, 0.4f);
                        deceptiveLanternLight.color = new Color(0.85f, 0.22f, 0.14f);
                        deceptiveLanternLight.intensity = stutter > 0.55f ? 0.65f : 0.04f;
                    }
                }
            }
            else if (activeClueType == TrailClueType.RibbonPost && isDeceptiveTrap && deceptiveSignLight != null && deceptiveSignLight.gameObject.activeInHierarchy)
            {
                // Brillo frío/rojizo muy sutil y tembloroso que delata al poste chueco si lo observas bien
                float fl = Mathf.PerlinNoise(Time.time * 11f + branchIndex, 0.7f);
                deceptiveSignLight.intensity = fl > 0.52f ? 0.36f : 0.06f;
            }

            // Detección directa e infalible de entrada al sendero (no depende de OnTriggerEnter ni de scripts anidados).
            // Al adentrarse ~26m más allá de la señal (z >= 31m local, ancho ±7.8m), el cruce ya se perdió en la niebla
            // atrás de ti y el salto no-euclidiano se siente como una caminata larga e infinita por el bosque.
            if (branchTriggerActive && !triggerLocked && Time.time >= unlockTime && Time.timeScale > 0f)
            {
                if (cachedPlayerTransform == null)
                {
                    CharacterController cc = FindFirstObjectByType<CharacterController>();
                    if (cc != null) cachedPlayerTransform = cc.transform;
                }
                if (cachedPlayerTransform != null)
                {
                    Vector3 localP = transform.InverseTransformPoint(cachedPlayerTransform.position);
                    if (localP.z >= 31.0f && Mathf.Abs(localP.x) <= 7.8f)
                    {
                        HandlePlayerEntered();
                    }
                }
            }
        }

        public Vector3 GetAmbushWorldPosition()
        {
            return ambushAnchor != null ? ambushAnchor.position : transform.position;
        }

        public void UnlockTriggerAfterDelay(float delaySeconds)
        {
            triggerLocked = false;
            unlockTime = Time.time + delaySeconds;
        }

        private void ApplyHelperLightVisibility()
        {
            if (safeSignHelperLight != null)
                safeSignHelperLight.gameObject.SetActive(!hideHelperLightsActive);
            if (safeCairnHelperLight != null)
                safeCairnHelperLight.gameObject.SetActive(!hideHelperLightsActive);
        }

        internal void HandlePlayerEntered()
        {
            if (triggerLocked || Time.time < unlockTime) return;
            triggerLocked = true;

            if (ForestLoopGameLogic.Instance != null)
            {
                ForestLoopGameLogic.Instance.OnPlayerEnteredBranch(this);
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null) go.SetActive(active);
        }

        private static void EnsureMaterials()
        {
            if (woodMat != null) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            woodMat = new Material(urpLit);
            woodMat.color = new Color(0.18f, 0.14f, 0.10f);

            metalDarkMat = new Material(urpLit);
            metalDarkMat.color = new Color(0.10f, 0.11f, 0.12f);

            stoneMat = new Material(urpLit);
            stoneMat.color = new Color(0.24f, 0.25f, 0.23f);

            ribbonSafeMat = new Material(urpLit);
            ribbonSafeMat.color = new Color(0.86f, 0.79f, 0.56f);
            if (ribbonSafeMat.HasProperty("_EmissionColor"))
            {
                ribbonSafeMat.EnableKeyword("_EMISSION");
                ribbonSafeMat.SetColor("_EmissionColor", new Color(0.30f, 0.25f, 0.14f));
            }

            lanternWarmMat = new Material(urpLit);
            lanternWarmMat.color = new Color(1.0f, 0.82f, 0.45f);
            if (lanternWarmMat.HasProperty("_EmissionColor"))
            {
                lanternWarmMat.EnableKeyword("_EMISSION");
                lanternWarmMat.SetColor("_EmissionColor", new Color(0.95f, 0.68f, 0.28f) * 1.4f);
            }

            rotDangerMat = new Material(urpLit);
            rotDangerMat.color = new Color(0.14f, 0.05f, 0.05f);
            if (rotDangerMat.HasProperty("_EmissionColor"))
            {
                rotDangerMat.EnableKeyword("_EMISSION");
                rotDangerMat.SetColor("_EmissionColor", new Color(0.18f, 0.03f, 0.03f));
            }
        }

        private void Awake()
        {
            UpgradeLegacySignpostVisuals();
        }

        private void Start()
        {
            UpgradeCairnsWithRealRocks();
        }

        /// <summary>
        /// Sustituye las esferas primitivas del montículo de piedras (StoneCairn) por tus rocas 3D esculpidas reales
        /// (P_Rock_01/02/03) apiladas al milímetro según sus bounds reales, sin necesidad de regenerar la escena.
        /// </summary>
        private void UpgradeCairnsWithRealRocks()
        {
            if (cairnsUpgradedWithRealRocks) return;

            ForestLoopGameLogic logic = ForestLoopGameLogic.Instance != null
                ? ForestLoopGameLogic.Instance
                : FindFirstObjectByType<ForestLoopGameLogic>();
            if (logic == null || logic.rockPrefabs == null || logic.rockPrefabs.Length == 0) return;

            cachedRockPrefabs = logic.rockPrefabs;
            cairnsUpgradedWithRealRocks = true;

            // 1. Montículo INTACTO (camino seguro): 4 rocas reales apiladas de mayor a menor + brillo cálido tenue
            if (trueCairnVisual != null)
            {
                ClearChildren(trueCairnVisual.transform);
                float stackY = 0f;
                float[] targetWidths  = new float[] { 0.88f, 0.64f, 0.44f, 0.27f };
                float[] targetHeights = new float[] { 0.34f, 0.27f, 0.22f, 0.17f };
                for (int i = 0; i < 4; i++)
                {
                    GameObject rPref = cachedRockPrefabs[(branchIndex + i) % cachedRockPrefabs.Length];
                    float placedTop = PlaceNormalizedRealRock(
                        trueCairnVisual.transform,
                        rPref,
                        $"RealCairnStone_{i}",
                        new Vector3(0f, stackY, 0f),
                        targetWidths[i],
                        targetHeights[i],
                        Quaternion.Euler(0f, (i * 73f + branchIndex * 37f) % 360f, 0f)
                    );
                    stackY = placedTop - 0.045f; // Leve encaje natural entre rocas sin flotar
                }
                safeCairnHelperLight = AddSoftSignLight(trueCairnVisual.transform, "SafeCairnSoftLight", new Vector3(0f, stackY + 0.35f, -0.35f), new Color(0.95f, 0.86f, 0.68f), 0.55f, 3.2f);
                ApplyHelperLightVisibility();
            }

            // 2. Montículo DERRUMBADO (trampa clásica): 3 rocas reales caídas/dispersas en el barro + ramas rotas apoyadas
            if (falseCairnVisual != null)
            {
                ClearChildren(falseCairnVisual.transform);
                Vector3[] scatterPos = new Vector3[]
                {
                    new Vector3(-0.48f, -0.02f,  0.18f),
                    new Vector3( 0.52f, -0.02f, -0.22f),
                    new Vector3( 0.06f, -0.02f,  0.46f)
                };
                float[] scatterW = new float[] { 0.68f, 0.54f, 0.42f };
                float[] scatterH = new float[] { 0.28f, 0.24f, 0.20f };
                for (int i = 0; i < 3; i++)
                {
                    GameObject rPref = cachedRockPrefabs[(branchIndex + i + 1) % cachedRockPrefabs.Length];
                    PlaceNormalizedRealRock(
                        falseCairnVisual.transform,
                        rPref,
                        $"RealFallenRock_{i}",
                        scatterPos[i],
                        scatterW[i],
                        scatterH[i],
                        Quaternion.Euler(14f * (i - 1), (i * 115f + branchIndex * 41f) % 360f, 18f * (1 - i))
                    );
                }
                // Dos ramas caídas cruzadas a ras del barro (sin parecer una X flotante artificial)
                CreateGeo(falseCairnVisual.transform, PrimitiveType.Cylinder, "FallenBranchA", new Vector3(-0.04f, 0.14f, 0.05f), new Vector3(0.055f, 0.62f, 0.055f), Quaternion.Euler(78f,  34f, 0f), woodMat);
                CreateGeo(falseCairnVisual.transform, PrimitiveType.Cylinder, "FallenBranchB", new Vector3( 0.04f, 0.17f, 0.05f), new Vector3(0.050f, 0.58f, 0.050f), Quaternion.Euler(82f, -40f, 0f), woodMat);
            }
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                DestroySafe(parent.GetChild(i).gameObject);
            }
        }

        /// <summary>
        /// Instancia una roca real URP, elimina sus colliders, mide sus bounds exactos y la escala/apoya
        /// con base exacta en localPos.y. Devuelve la altura local superior (topY) para apilar la siguiente.
        /// </summary>
        private static float PlaceNormalizedRealRock(Transform parent, GameObject prefab, string name, Vector3 baseLocalPos, float targetWidth, float targetHeight, Quaternion localRot)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = baseLocalPos;
            holder.transform.localRotation = localRot;

            GameObject inst = Instantiate(prefab, holder.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            StripColliders(inst);

            Bounds b = ComputeLocalBounds(holder.transform, inst);
            if (b.size.y > 0.001f)
            {
                float sx = targetWidth / Mathf.Max(0.01f, b.size.x);
                float sy = targetHeight / Mathf.Max(0.01f, b.size.y);
                float sz = targetWidth / Mathf.Max(0.01f, b.size.z);
                // Conservar proporciones naturales de la roca sin aplastarla artificialmente
                float xzScale = (sx + sz) * 0.5f;
                inst.transform.localScale = new Vector3(xzScale, sy, xzScale);

                // Recalcular bounds tras escalar para apoyar la base exacta en y = 0
                Bounds sb = ComputeLocalBounds(holder.transform, inst);
                inst.transform.localPosition = new Vector3(-sb.center.x, -sb.min.y, -sb.center.z);
                return baseLocalPos.y + sb.size.y;
            }
            return baseLocalPos.y + targetHeight;
        }

        private static Bounds ComputeLocalBounds(Transform relativeTo, GameObject target)
        {
            MeshFilter[] filters = target.GetComponentsInChildren<MeshFilter>(true);
            bool has = false;
            Bounds total = new Bounds(Vector3.zero, Vector3.zero);
            Matrix4x4 toRel = relativeTo.worldToLocalMatrix;

            foreach (MeshFilter mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                Matrix4x4 m = toRel * mf.transform.localToWorldMatrix;

                for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    Vector3 lp = m.MultiplyPoint3x4(c + new Vector3(e.x * dx, e.y * dy, e.z * dz));
                    if (!has) { total = new Bounds(lp, Vector3.zero); has = true; }
                    else total.Encapsulate(lp);
                }
            }
            return total;
        }

        /// <summary>
        /// Limpia cubos flotantes antiguos, acerca las 3 señales a la entrada del cruce (z = 4.8m)
        /// para que sean comparables al barrer la linterna, y prepara poses para trampas engañosas (vueltas 4-6).
        /// </summary>
        private void UpgradeLegacySignpostVisuals()
        {
            EnsureMaterials();

            // Acercar las señales de z=7.5m a z=4.8m (entrada del cruce) conservando su lado y altura real del terreno
            PullClueCloserToJunction(trueSignVisual);
            PullClueCloserToJunction(falseSignVisual);
            PullClueCloserToJunction(trueLanternVisual);
            PullClueCloserToJunction(falseLanternVisual);
            PullClueCloserToJunction(trueCairnVisual);
            PullClueCloserToJunction(falseCairnVisual);

            if (trueSignVisual != null && trueSignVisual.transform.Find("RealSignpost_Safe") != null)
            {
                Transform oldRib = trueSignVisual.transform.Find("SafeRibbon");
                if (oldRib != null) oldRib.gameObject.SetActive(false);

                Transform existingSafeLight = trueSignVisual.transform.Find("SafeSignSoftLight");
                if (existingSafeLight != null)
                {
                    safeSignHelperLight = existingSafeLight.GetComponent<Light>();
                }
                else
                {
                    safeSignHelperLight = AddSoftSignLight(trueSignVisual.transform, "SafeSignSoftLight", new Vector3(0f, 1.45f, -0.35f), new Color(0.95f, 0.88f, 0.72f), 0.62f, 3.4f);
                }
                ApplyHelperLightVisibility();
            }

            if (falseSignVisual != null)
            {
                Transform realBroken = falseSignVisual.transform.Find("RealSignpost_Broken");
                if (realBroken != null)
                {
                    falseSignRealTr = realBroken;
                    Transform sA = falseSignVisual.transform.Find("RotSlashA");
                    Transform sB = falseSignVisual.transform.Find("RotSlashB");
                    if (sA != null) sA.gameObject.SetActive(false);
                    if (sB != null) sB.gameObject.SetActive(false);
                }
                else
                {
                    falseSignRealTr = falseSignVisual.transform.Find("BrokenPost");
                }

                Transform existingDecLight = falseSignVisual.transform.Find("DeceptiveSignLight");
                if (existingDecLight != null)
                {
                    deceptiveSignLight = existingDecLight.GetComponent<Light>();
                }
                else
                {
                    deceptiveSignLight = AddSoftSignLight(falseSignVisual.transform, "DeceptiveSignLight", new Vector3(0f, 1.35f, -0.30f), new Color(0.82f, 0.24f, 0.18f), 0.28f, 2.4f);
                    deceptiveSignLight.gameObject.SetActive(false);
                }

                ApplyFalseSignPose(deceptive: false);
            }
        }

        private void PullClueCloserToJunction(GameObject clueGo)
        {
            if (clueGo == null) return;
            Vector3 lp = clueGo.transform.localPosition;
            if (lp.z > 5.4f)
            {
                lp.z = 4.8f;
                Vector3 wp = transform.TransformPoint(lp);
                lp.y = ForestEnvironmentBuilder.SampleTerrainHeight(wp.x, wp.z) - transform.position.y;
                clueGo.transform.localPosition = lp;
            }
        }

        private void ApplyFalseSignPose(bool deceptive)
        {
            if (falseSignRealTr != null)
            {
                if (deceptive)
                {
                    // Trampa engañosa (vueltas 4-6): poste casi erguido pero torcido y tambaleante con destello rojizo sutil
                    falseSignRealTr.localPosition = new Vector3(0f, -0.05f, 0f);
                    falseSignRealTr.localRotation = Quaternion.Euler(16f, 28f, -15f);
                    falseSignRealTr.localScale = Vector3.one * 0.96f;
                }
                else
                {
                    // Trampa clásica (vueltas 1-3): poste derribado sobre el barro húmedo
                    falseSignRealTr.localPosition = new Vector3(0f, 0.14f, 0f);
                    falseSignRealTr.localRotation = Quaternion.Euler(72f, 22f, -18f);
                    falseSignRealTr.localScale = Vector3.one * 0.96f;
                }
            }
            if (deceptiveSignLight != null)
            {
                deceptiveSignLight.gameObject.SetActive(deceptive);
            }
        }

        private void EnsureDeceptiveLanternVisual()
        {
            if (deceptiveLanternVisual != null || trueLanternVisual == null) return;
            // Clonar el farol colgado (parece real a lo lejos) pero ligeramente torcido y con luz que falla cada 1.35s
            deceptiveLanternVisual = Instantiate(trueLanternVisual, transform);
            deceptiveLanternVisual.name = $"DeceptiveLantern_{branchIndex}";
            deceptiveLanternVisual.transform.localPosition = trueLanternVisual.transform.localPosition;
            deceptiveLanternVisual.transform.localRotation = Quaternion.Euler(6f, 0f, -11f);
            deceptiveLanternLight = deceptiveLanternVisual.GetComponentInChildren<Light>(true);
            if (deceptiveLanternLight != null)
            {
                deceptiveLanternLight.range = 5.4f;
            }
        }

        private void EnsureDeceptiveCairnVisual()
        {
            UpgradeCairnsWithRealRocks();
            if (deceptiveCairnVisual != null || trueCairnVisual == null) return;

            deceptiveCairnVisual = new GameObject($"DeceptiveCairn_{branchIndex}");
            deceptiveCairnVisual.transform.SetParent(transform, false);
            deceptiveCairnVisual.transform.localPosition = trueCairnVisual.transform.localPosition;
            deceptiveCairnVisual.transform.localRotation = Quaternion.identity;

            if (cachedRockPrefabs != null && cachedRockPrefabs.Length > 0)
            {
                // Trampa engañosa (vueltas 4-6): 3 rocas reales casi apiladas (torcidas) + la 4a roca caída al lado en el barro
                float stackY = 0f;
                float[] w = new float[] { 0.86f, 0.62f, 0.42f };
                float[] h = new float[] { 0.34f, 0.26f, 0.21f };
                Vector3[] off = new Vector3[] { Vector3.zero, new Vector3(0.08f, 0f, -0.05f), new Vector3(0.18f, 0f, -0.10f) };
                for (int i = 0; i < 3; i++)
                {
                    GameObject rPref = cachedRockPrefabs[(branchIndex + i) % cachedRockPrefabs.Length];
                    float top = PlaceNormalizedRealRock(
                        deceptiveCairnVisual.transform,
                        rPref,
                        $"DecRock_{i}",
                        new Vector3(off[i].x, stackY, off[i].z),
                        w[i],
                        h[i],
                        Quaternion.Euler(i * 6f, (i * 80f) % 360f, -i * 7f)
                    );
                    stackY = top - 0.045f;
                }
                // La piedra superior caída al costado + brillo rojizo tenue que la delata al inspeccionar
                PlaceNormalizedRealRock(
                    deceptiveCairnVisual.transform,
                    cachedRockPrefabs[branchIndex % cachedRockPrefabs.Length],
                    "DecDroppedTopRock",
                    new Vector3(-0.56f, -0.02f, 0.24f),
                    0.30f,
                    0.18f,
                    Quaternion.Euler(22f, 55f, -15f)
                );
                AddSoftSignLight(deceptiveCairnVisual.transform, "DecCairnHintLight", new Vector3(0f, stackY + 0.25f, -0.30f), new Color(0.75f, 0.22f, 0.16f), 0.26f, 2.2f);
            }
            else
            {
                // Respaldo si no hubiera prefabs de rocas
                GameObject fallback = Instantiate(trueCairnVisual, deceptiveCairnVisual.transform);
                fallback.transform.localPosition = Vector3.zero;
                Transform topStone = fallback.transform.Find("StoneTop");
                if (topStone != null) topStone.gameObject.SetActive(false);
            }
        }

        private static Light AddSoftSignLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
        {
            GameObject lObj = new GameObject(name);
            lObj.transform.SetParent(parent, false);
            lObj.transform.localPosition = localPos;
            Light l = lObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ─── TIPO 0: POSTE Y CINTA FORESTAL ───────────────────────────────────

        private GameObject BuildTrueRibbonPost(Vector3 localPos, GameObject signpostPrefab)
        {
            GameObject root = new GameObject($"TrueRibbonPost_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            if (signpostPrefab != null)
            {
                GameObject inst = Instantiate(signpostPrefab, root.transform);
                inst.name = "RealSignpost_Safe";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                StripColliders(inst);
                // El modelo real ya trae su cinta de tela esculpida: solo añadimos un toque tenue cálido para legibilidad nocturna
                AddSoftSignLight(root.transform, "SafeSignSoftLight", new Vector3(0f, 1.45f, -0.35f), new Color(0.95f, 0.88f, 0.72f), 0.55f, 3.0f);
            }
            else
            {
                CreateGeo(root.transform, PrimitiveType.Cylinder, "Post", new Vector3(0f, 0.9f, 0f), new Vector3(0.16f, 0.9f, 0.16f), Quaternion.identity, woodMat);
                CreateGeo(root.transform, PrimitiveType.Cube, "Pointer", new Vector3(0f, 1.55f, 0.18f), new Vector3(0.10f, 0.16f, 0.65f), Quaternion.identity, woodMat);
                CreateGeo(root.transform, PrimitiveType.Cube, "SafeRibbon", new Vector3(0.12f, 1.32f, 0.04f), new Vector3(0.06f, 0.46f, 0.09f), Quaternion.Euler(0f, 0f, -12f), ribbonSafeMat);
                CreateGeo(root.transform, PrimitiveType.Cube, "CarvedMark", new Vector3(0f, 1.15f, -0.09f), new Vector3(0.10f, 0.22f, 0.03f), Quaternion.identity, ribbonSafeMat);
            }
            return root;
        }

        private GameObject BuildFalseRibbonPost(Vector3 localPos, GameObject signpostPrefab)
        {
            GameObject root = new GameObject($"FalseRibbonPost_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            if (signpostPrefab != null)
            {
                GameObject inst = Instantiate(signpostPrefab, root.transform);
                inst.name = "RealSignpost_Broken";
                // Poste derribado/partido sobre el barro húmedo (claro contraste visual frente al poste erguido intacto, sin X falsa)
                inst.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                inst.transform.localRotation = Quaternion.Euler(72f, 22f, -18f);
                inst.transform.localScale = Vector3.one * 0.96f;
                StripColliders(inst);
            }
            else
            {
                CreateGeo(root.transform, PrimitiveType.Cylinder, "BrokenPost", new Vector3(0f, 0.22f, 0f), new Vector3(0.16f, 0.68f, 0.16f), Quaternion.Euler(74f, 12f, -22f), woodMat);
            }
            return root;
        }

        // ─── TIPO 1: FAROL DE CAMPAMENTO ──────────────────────────────────────

        private GameObject BuildTrueLantern(Vector3 localPos, GameObject lanternPrefab)
        {
            GameObject root = new GameObject($"TrueLantern_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            CreateGeo(root.transform, PrimitiveType.Cylinder, "HookPost", new Vector3(0f, 0.95f, 0f), new Vector3(0.13f, 0.95f, 0.13f), Quaternion.identity, woodMat);
            CreateGeo(root.transform, PrimitiveType.Cube, "HookArm", new Vector3(0.24f, 1.82f, 0f), new Vector3(0.52f, 0.08f, 0.08f), Quaternion.identity, woodMat);

            if (lanternPrefab != null)
            {
                GameObject inst = Instantiate(lanternPrefab, root.transform);
                inst.name = "RealLantern_Safe";
                inst.transform.localPosition = new Vector3(0.45f, 1.32f, 0f);
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * 1.15f;
                StripColliders(inst);
            }
            else
            {
                CreateGeo(root.transform, PrimitiveType.Cylinder, "LanternCap", new Vector3(0.45f, 1.66f, 0f), new Vector3(0.24f, 0.05f, 0.24f), Quaternion.identity, metalDarkMat);
                CreateGeo(root.transform, PrimitiveType.Cylinder, "LanternGlass", new Vector3(0.45f, 1.48f, 0f), new Vector3(0.18f, 0.15f, 0.18f), Quaternion.identity, lanternWarmMat);
                CreateGeo(root.transform, PrimitiveType.Cylinder, "LanternBase", new Vector3(0.45f, 1.32f, 0f), new Vector3(0.22f, 0.04f, 0.22f), Quaternion.identity, metalDarkMat);
            }

            GameObject lObj = new GameObject("SafeLanternLight");
            lObj.transform.SetParent(root.transform, false);
            lObj.transform.localPosition = new Vector3(0.45f, 1.52f, 0f);
            safeLanternLight = lObj.AddComponent<Light>();
            safeLanternLight.type = LightType.Point;
            safeLanternLight.color = new Color(1.0f, 0.78f, 0.42f);
            safeLanternLight.range = 6.5f;
            safeLanternLight.intensity = 1.6f;
            safeLanternLight.shadows = LightShadows.None;
            return root;
        }

        private GameObject BuildFalseLantern(Vector3 localPos, GameObject lanternPrefab)
        {
            GameObject root = new GameObject($"FalseLantern_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            CreateGeo(root.transform, PrimitiveType.Cylinder, "TiltedPost", new Vector3(0f, 0.80f, 0f), new Vector3(0.13f, 0.85f, 0.13f), Quaternion.Euler(14f, 0f, -18f), woodMat);

            if (lanternPrefab != null)
            {
                GameObject inst = Instantiate(lanternPrefab, root.transform);
                inst.name = "RealLantern_Broken";
                inst.transform.localPosition = new Vector3(0.32f, 0.12f, 0.18f);
                inst.transform.localRotation = Quaternion.Euler(76f, 32f, 0f);
                inst.transform.localScale = Vector3.one * 1.15f;
                StripColliders(inst);
            }
            else
            {
                CreateGeo(root.transform, PrimitiveType.Cylinder, "SmashedLantern", new Vector3(0.32f, 0.14f, 0.18f), new Vector3(0.20f, 0.14f, 0.20f), Quaternion.Euler(74f, 30f, 0f), rotDangerMat);
            }

            GameObject lObj = new GameObject("TrapLanternLight");
            lObj.transform.SetParent(root.transform, false);
            lObj.transform.localPosition = new Vector3(0.32f, 0.25f, 0.18f);
            trapLanternLight = lObj.AddComponent<Light>();
            trapLanternLight.type = LightType.Point;
            trapLanternLight.color = new Color(0.85f, 0.15f, 0.12f);
            trapLanternLight.range = 3.5f;
            trapLanternLight.intensity = 0.4f;
            trapLanternLight.shadows = LightShadows.None;
            return root;
        }

        private static void StripColliders(GameObject go)
        {
            if (go == null) return;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        // ─── TIPO 2: MONTÍCULO DE PIEDRAS GUÍA (CAIRN) ────────────────────────

        private GameObject BuildTrueStoneCairn(Vector3 localPos)
        {
            GameObject root = new GameObject($"TrueCairn_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            // 4 piedras perfectamente apiladas de mayor a menor + corona pálida sutil
            CreateGeo(root.transform, PrimitiveType.Sphere, "Stone1", new Vector3(0f, 0.22f, 0f), new Vector3(0.75f, 0.38f, 0.72f), Quaternion.identity, stoneMat);
            CreateGeo(root.transform, PrimitiveType.Sphere, "Stone2", new Vector3(0f, 0.54f, 0f), new Vector3(0.56f, 0.30f, 0.54f), Quaternion.identity, stoneMat);
            CreateGeo(root.transform, PrimitiveType.Sphere, "Stone3", new Vector3(0f, 0.80f, 0f), new Vector3(0.38f, 0.24f, 0.36f), Quaternion.identity, stoneMat);
            CreateGeo(root.transform, PrimitiveType.Sphere, "StoneTop", new Vector3(0f, 1.02f, 0f), new Vector3(0.24f, 0.20f, 0.24f), Quaternion.identity, ribbonSafeMat);
            return root;
        }

        private GameObject BuildFalseStoneCairn(Vector3 localPos)
        {
            GameObject root = new GameObject($"FalseCairn_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            // Piedras derrumbadas y dispersas con ramas secas clavadas en X
            CreateGeo(root.transform, PrimitiveType.Sphere, "Fallen1", new Vector3(-0.35f, 0.14f, 0.12f), new Vector3(0.55f, 0.26f, 0.48f), Quaternion.Euler(10f, 20f, 15f), stoneMat);
            CreateGeo(root.transform, PrimitiveType.Sphere, "Fallen2", new Vector3( 0.42f, 0.12f, -0.18f), new Vector3(0.42f, 0.22f, 0.40f), Quaternion.Euler(-8f, 45f, 12f), stoneMat);
            CreateGeo(root.transform, PrimitiveType.Cylinder, "CrossStickA", new Vector3(0f, 0.52f, 0f), new Vector3(0.06f, 0.58f, 0.06f), Quaternion.Euler(0f, 0f, 32f), rotDangerMat);
            CreateGeo(root.transform, PrimitiveType.Cylinder, "CrossStickB", new Vector3(0f, 0.52f, 0f), new Vector3(0.06f, 0.58f, 0.06f), Quaternion.Euler(0f, 0f, -32f), rotDangerMat);
            return root;
        }

        private static void CreateGeo(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            Collider c = go.GetComponent<Collider>();
            if (c != null) DestroySafe(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private class BranchTriggerRelay : MonoBehaviour
        {
            public ForestTrailBranch owner;

            private void OnTriggerEnter(Collider other)
            {
                if (owner == null || other == null) return;
                if (other.CompareTag("Player") ||
                    other.GetComponent<CharacterController>() != null ||
                    other.GetComponentInParent<CharacterController>() != null)
                {
                    owner.HandlePlayerEntered();
                }
            }
        }
    }
}
