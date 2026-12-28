using UnityEngine;

namespace SilentDecay.Forest
{
    /// <summary>
    /// Representa uno de los 3 senderos de un cruce del Bosque Liminal (Izquierda, Centro, Derecha).
    /// Muestra señales sutiles del bosque:
    /// - Sendero CORRECTO: poste firme con cinta forestal pálida/cálida intacta y marca grabada limpia.
    /// - Sendero TRAMPA / PROHIBIDO: poste torcido/roto con marca oscura corrupta o ramas secas cruzadas.
    /// Al cruzar el umbral de niebla del sendero, notifica a ForestLoopGameLogic.
    /// </summary>
    public class ForestTrailBranch : MonoBehaviour
    {
        public int branchIndex = 0; // 0 = Izquierda, 1 = Centro, 2 = Derecha
        public bool isCorrectPath = false;

        [Header("Visuales de Señales (Opcionales — usa prototipo si están vacíos)")]
        public GameObject trueSignVisual;
        public GameObject falseSignVisual;

        [Header("Punto de Emboscada de El Velado en este sendero")]
        public Transform ambushAnchor;

        private bool triggerLocked = false;
        private float unlockTime = 0f;

        private static Material woodMat;
        private static Material ribbonSafeMat;
        private static Material rotDangerMat;

        public void InitializeBranch(int index, Vector3 signLocalPos, Vector3 triggerLocalPos, Vector3 ambushLocalPos)
        {
            branchIndex = index;

            EnsureMaterials();

            if (trueSignVisual == null)
            {
                trueSignVisual = BuildTrueSignPrototype(signLocalPos);
            }
            if (falseSignVisual == null)
            {
                falseSignVisual = BuildFalseSignPrototype(signLocalPos);
            }

            if (ambushAnchor == null)
            {
                GameObject amb = new GameObject($"AmbushAnchor_{index}");
                amb.transform.SetParent(transform, false);
                amb.transform.localPosition = ambushLocalPos;
                ambushAnchor = amb.transform;
            }

            // Trigger en el umbral de niebla al final del sendero
            GameObject trigObj = new GameObject($"BranchTrigger_{index}");
            trigObj.transform.SetParent(transform, false);
            trigObj.transform.localPosition = triggerLocalPos;

            BoxCollider bc = trigObj.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(7.5f, 4.5f, 3.5f);

            BranchTriggerRelay relay = trigObj.AddComponent<BranchTriggerRelay>();
            relay.owner = this;
        }

        public void ConfigureForLoop(bool correct, bool hideAllForExit = false)
        {
            isCorrectPath = correct;
            triggerLocked = false;
            unlockTime = Time.time + 1.0f;

            if (trueSignVisual != null) trueSignVisual.SetActive(!hideAllForExit && correct);
            if (falseSignVisual != null) falseSignVisual.SetActive(!hideAllForExit && !correct);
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

        private static void EnsureMaterials()
        {
            if (woodMat != null) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            woodMat = new Material(urpLit);
            woodMat.color = new Color(0.18f, 0.14f, 0.10f);

            ribbonSafeMat = new Material(urpLit);
            ribbonSafeMat.color = new Color(0.85f, 0.78f, 0.56f);
            if (ribbonSafeMat.HasProperty("_EmissionColor"))
            {
                ribbonSafeMat.EnableKeyword("_EMISSION");
                ribbonSafeMat.SetColor("_EmissionColor", new Color(0.28f, 0.24f, 0.14f));
            }

            rotDangerMat = new Material(urpLit);
            rotDangerMat.color = new Color(0.12f, 0.06f, 0.06f);
            if (rotDangerMat.HasProperty("_EmissionColor"))
            {
                rotDangerMat.EnableKeyword("_EMISSION");
                rotDangerMat.SetColor("_EmissionColor", new Color(0.14f, 0.03f, 0.03f));
            }
        }

        private GameObject BuildTrueSignPrototype(Vector3 localPos)
        {
            // Poste recto de sendero forestal con cinta pálida/cálida atada (señal sutil de camino seguro)
            GameObject root = new GameObject($"TrueSign_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            CreateGeo(root.transform, PrimitiveType.Cylinder, "Post", new Vector3(0f, 0.9f, 0f), new Vector3(0.16f, 0.9f, 0.16f), Quaternion.identity, woodMat);
            CreateGeo(root.transform, PrimitiveType.Cube, "Pointer", new Vector3(0f, 1.55f, 0.18f), new Vector3(0.10f, 0.16f, 0.65f), Quaternion.identity, woodMat);
            CreateGeo(root.transform, PrimitiveType.Cube, "SafeRibbon", new Vector3(0.12f, 1.32f, 0.04f), new Vector3(0.06f, 0.44f, 0.09f), Quaternion.Euler(0f, 0f, -12f), ribbonSafeMat);
            CreateGeo(root.transform, PrimitiveType.Cube, "CarvedMark", new Vector3(0f, 1.15f, -0.09f), new Vector3(0.10f, 0.22f, 0.03f), Quaternion.identity, ribbonSafeMat);

            return root;
        }

        private GameObject BuildFalseSignPrototype(Vector3 localPos)
        {
            // Poste partido / inclinado con marcas oscuras y ramas secas cruzadas (señal anómala/trampa)
            GameObject root = new GameObject($"FalseSign_{branchIndex}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPos;

            CreateGeo(root.transform, PrimitiveType.Cylinder, "BrokenPost", new Vector3(0f, 0.65f, 0f), new Vector3(0.16f, 0.68f, 0.16f), Quaternion.Euler(18f, 12f, -22f), woodMat);
            CreateGeo(root.transform, PrimitiveType.Cube, "RotSlashA", new Vector3(0.04f, 1.12f, -0.05f), new Vector3(0.55f, 0.08f, 0.08f), Quaternion.Euler(0f, 0f, 36f), rotDangerMat);
            CreateGeo(root.transform, PrimitiveType.Cube, "RotSlashB", new Vector3(0.04f, 1.12f, -0.05f), new Vector3(0.55f, 0.08f, 0.08f), Quaternion.Euler(0f, 0f, -36f), rotDangerMat);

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
