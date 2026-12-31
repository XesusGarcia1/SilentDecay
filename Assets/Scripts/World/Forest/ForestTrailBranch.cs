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

        private GameObject trueLanternVisual;
        private GameObject falseLanternVisual;
        private GameObject trueCairnVisual;
        private GameObject falseCairnVisual;
        private Light safeLanternLight;
        private Light trapLanternLight;
        private TrailClueType activeClueType = TrailClueType.RibbonPost;

        private bool triggerLocked = false;
        private float unlockTime = 0f;

        private static Material woodMat;
        private static Material metalDarkMat;
        private static Material stoneMat;
        private static Material ribbonSafeMat;
        private static Material lanternWarmMat;
        private static Material rotDangerMat;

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

        public void ConfigureForLoop(bool correct, bool hideAllForExit = false, TrailClueType clueType = TrailClueType.RibbonPost)
        {
            isCorrectPath = correct;
            activeClueType = clueType;
            triggerLocked = false;
            unlockTime = Time.time + 1.0f;

            // Desactivar todas primero
            SetActiveSafe(trueSignVisual, false);
            SetActiveSafe(falseSignVisual, false);
            SetActiveSafe(trueLanternVisual, false);
            SetActiveSafe(falseLanternVisual, false);
            SetActiveSafe(trueCairnVisual, false);
            SetActiveSafe(falseCairnVisual, false);

            if (hideAllForExit) return;

            switch (clueType)
            {
                case TrailClueType.RibbonPost:
                    SetActiveSafe(trueSignVisual, correct);
                    SetActiveSafe(falseSignVisual, !correct);
                    break;

                case TrailClueType.CampLantern:
                    SetActiveSafe(trueLanternVisual, correct);
                    SetActiveSafe(falseLanternVisual, !correct);
                    break;

                case TrailClueType.StoneCairn:
                    SetActiveSafe(trueCairnVisual, correct);
                    SetActiveSafe(falseCairnVisual, !correct);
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
            }
        }

        public Vector3 GetAmbushWorldPosition()
        {
            return ambushAnchor != null ? ambushAnchor.position : transform.position;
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
                // Sutil cinta clara luminosa para que sea legible desde la distancia con linterna
                CreateGeo(root.transform, PrimitiveType.Cube, "SafeRibbon", new Vector3(0.14f, 1.38f, -0.06f), new Vector3(0.06f, 0.42f, 0.08f), Quaternion.Euler(0f, 0f, -10f), ribbonSafeMat);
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
                inst.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                inst.transform.localRotation = Quaternion.Euler(18f, 14f, -24f);
                inst.transform.localScale = Vector3.one * 0.92f;
                StripColliders(inst);
            }
            else
            {
                CreateGeo(root.transform, PrimitiveType.Cylinder, "BrokenPost", new Vector3(0f, 0.65f, 0f), new Vector3(0.16f, 0.68f, 0.16f), Quaternion.Euler(18f, 12f, -22f), woodMat);
            }
            CreateGeo(root.transform, PrimitiveType.Cube, "RotSlashA", new Vector3(0.06f, 1.12f, -0.14f), new Vector3(0.58f, 0.08f, 0.08f), Quaternion.Euler(0f, 0f, 36f), rotDangerMat);
            CreateGeo(root.transform, PrimitiveType.Cube, "RotSlashB", new Vector3(0.06f, 1.12f, -0.14f), new Vector3(0.58f, 0.08f, 0.08f), Quaternion.Euler(0f, 0f, -36f), rotDangerMat);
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
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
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
            if (c != null) Destroy(c);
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
