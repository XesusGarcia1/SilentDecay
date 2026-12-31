#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using SilentDecay.Forest;
using Monsters.ElVelado;

/// <summary>
/// Herramienta de Editor para crear la escena "Assets/Scenes/ForestMap.unity"
/// y asignar automáticamente los prefabs URP reales de árboles (Conifers BOTD), viento (CTI Windzone)
/// y rocas (Dnk_Dev/RockPack) tanto a ForestLoopGameLogic como al camuflaje de ElVeladoAIController.
/// </summary>
public static class ForestPrototypeSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/ForestMap.unity";
    private const string PlayerPrefabPath = "Assets/StarterAssets/FirstPersonController/Prefabs/NestedParent_Unpack.prefab";
    private const string MobileCanvasPrefabPath = "Assets/StarterAssets/Mobile/Prefabs/CanvasInputs/UI_Canvas_StarterAssetsInputs_TouchZones.prefab";

    // Prefabs URP reales detectados en Assets/Forst y Assets/Dnk_Dev/RockPack
    private static readonly string[] TreePrefabPaths = new string[]
    {
        "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Tall BOTD URP.prefab",
        "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Medium BOTD URP.prefab",
        "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Bare BOTD URP.prefab"
    };

    private const string SmallConiferPath = "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Small BOTD URP.prefab";
    private const string BareConiferPath  = "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Bare BOTD URP.prefab";
    private const string WindzonePath     = "Assets/Forst/CTI Runtime Components/CTI Runtime Components URP 14plus/Prefabs/CTI Windzone URP.prefab";
    private const string BarkTexturePath  = "Assets/Forst/Conifers [BOTD]/Sources/Textures/BODT Conifer Trunk [Albedo] [Smoothness].tif";
    private const string BatteryPrefabPath = "Assets/Dnk_Dev/Prefabs/Battery.prefab";
    private const string ForestPropsFolder = "Assets/Models/ForestProps";

    // Assets reales de El Velado (Mixamo FBX)
    private const string VeladoFolder         = "Assets/Monsters/ElVelado";
    private const string VeladoIdleFbxPath    = "Assets/Monsters/ElVelado/Thriller Idle.fbx";
    private const string VeladoScreamFbxPath  = "Assets/Monsters/ElVelado/Zombie Scream.fbx";
    private const string VeladoRunFbxPath     = "Assets/Monsters/ElVelado/Zombie Run.fbx";
    private const string VeladoMatPath        = "Assets/Monsters/ElVelado/M_ElVelado_Bark_URP.mat";
    private const string VeladoUvMeshPath     = "Assets/Monsters/ElVelado/ElVelado_Mesh_UV.asset";
    private const string VeladoControllerPath = "Assets/Monsters/ElVelado/AC_ElVelado.controller";
    private const string VeladoPrefabPath     = "Assets/Monsters/ElVelado/PF_ElVelado_Real.prefab";

    private static readonly string[] RockPrefabPaths = new string[]
    {
        "Assets/Dnk_Dev/RockPack/Prefab/P_Rock_01.prefab",
        "Assets/Dnk_Dev/RockPack/Prefab/P_Rock_02.prefab",
        "Assets/Dnk_Dev/RockPack/Prefab/P_Rock_03.prefab"
    };

    [MenuItem("Tools/Silent Decay/Crear Escena Prototipo Bosque (Nivel 4)")]
    public static void CreateForestPrototypeScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 1. Luz de luna azul-plata cinematográfica
        GameObject moonObj = new GameObject("Moon_DirectionalLight");
        Light moon = moonObj.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.58f, 0.70f, 0.86f);
        moon.intensity = 0.38f;
        moon.shadows = LightShadows.Soft;
        moonObj.transform.rotation = Quaternion.Euler(46f, -35f, 0f);

        // 2. Configuración base de niebla nocturna
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.038f, 1f);
        RenderSettings.fogDensity = 0.068f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.08f, 0.095f, 0.09f);

        // 3. Instanciar Jugador real del proyecto
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            GameObject playerInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            playerInst.transform.position = new Vector3(0f, 0.15f, -6f);
            playerInst.transform.rotation = Quaternion.identity;
        }
        else
        {
            Debug.LogWarning($"[ForestPrototypeSceneBuilder] No se encontró el prefab del jugador en '{PlayerPrefabPath}'.");
        }

        // 4. Instanciar controles táctiles móviles si existen
        GameObject mobileCanvasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobileCanvasPrefabPath);
        if (mobileCanvasPrefab != null)
        {
            PrefabUtility.InstantiatePrefab(mobileCanvasPrefab);
        }

        // 5. Controlador de El Velado
        GameObject veladoObj = new GameObject("[ElVelado_AI]");
        veladoObj.transform.position = new Vector3(6f, 0f, 14f);
        ElVeladoAIController veladoCtrl = veladoObj.AddComponent<ElVeladoAIController>();

        // 6. Controlador del Bucle Liminal del Bosque
        GameObject logicObj = new GameObject("[ForestLoopGameLogic]");
        ForestLoopGameLogic logic = logicObj.AddComponent<ForestLoopGameLogic>();
        logic.elVelado = veladoCtrl;

        // 7. Asignar automáticamente árboles URP, rocas URP y Windzone
        int assignedCount = WireRealForestAssets(logic, veladoCtrl);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Selection.activeGameObject = logicObj;

        Debug.Log($"[ForestPrototypeSceneBuilder] Escena '{ScenePath}' creada con {assignedCount} prefabs reales URP asignados.");
        EditorUtility.DisplayDialog(
            "Capítulo 4: Bosque con Assets Reales Listo",
            $"Se creó '{ScenePath}' con {assignedCount} prefabs reales URP conectados (Conifers BOTD + Windzone + RockPack).\n\nPulsa Play para probar el bosque nocturno real y el camuflaje de El Velado.",
            "¡A probar!"
        );
    }

    [MenuItem("Tools/Silent Decay/Asignar Assets Reales al Bosque Actual")]
    public static void AssignRealAssetsToOpenForestScene()
    {
        ForestLoopGameLogic logic = Object.FindFirstObjectByType<ForestLoopGameLogic>();
        ElVeladoAIController velado = Object.FindFirstObjectByType<ElVeladoAIController>();

        if (logic == null)
        {
            EditorUtility.DisplayDialog(
                "No se encontró ForestLoopGameLogic",
                "Abre primero 'Assets/Scenes/ForestMap.unity' (o usa 'Crear Escena Prototipo Bosque (Nivel 4)').",
                "Entendido"
            );
            return;
        }

        int assignedCount = WireRealForestAssets(logic, velado);
        EditorSceneManager.MarkSceneDirty(logic.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Selection.activeGameObject = logic.gameObject;

        EditorUtility.DisplayDialog(
            "Assets Reales Asignados",
            $"Se conectaron {assignedCount} prefabs reales URP (Conifers BOTD + Windzone + RockPack) en ForestLoopGameLogic y ElVeladoAIController y se guardó la escena.\n\n¡Ya puedes pulsar Play!",
            "¡Genial!"
        );
    }

    [MenuItem("Tools/Silent Decay/Configurar El Velado 3D (Animaciones + Skin URP)")]
    public static void BuildAndAssignElVeladoMenu()
    {
        GameObject veladoPrefab = BuildElVeladoRealPrefab();
        if (veladoPrefab == null) return;

        ElVeladoAIController velado = Object.FindFirstObjectByType<ElVeladoAIController>();
        if (velado != null)
        {
            velado.realFormPrefab = veladoPrefab;
            EditorUtility.SetDirty(velado);
            EditorSceneManager.MarkSceneDirty(velado.gameObject.scene);
            EditorSceneManager.SaveOpenScenes();
            Selection.activeGameObject = velado.gameObject;
        }

        EditorUtility.DisplayDialog(
            "El Velado 3D Configurado",
            $"Se configuraron las 3 animaciones Humanoid, el material URP de corteza húmeda, el AnimatorController y el prefab '{VeladoPrefabPath}' (escalado a 2.8m) y se conectó a [ElVelado_AI].\n\n¡Ya puedes pulsar Play en ForestMap!",
            "¡A probar!"
        );
    }

    private static GameObject BuildElVeladoRealPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(VeladoIdleFbxPath) == null)
        {
            EditorUtility.DisplayDialog(
                "Faltan archivos de El Velado",
                $"No se encontró '{VeladoIdleFbxPath}'. Asegúrate de colocar los .fbx de Mixamo en '{VeladoFolder}'.",
                "Entendido"
            );
            return null;
        }

        // 1. Configurar el FBX base (Thriller Idle con Skin) como Generic (1:1 con Mixamo, sin deformación Humanoid) + Loop
        ConfigureMixamoFbx(VeladoIdleFbxPath, sourceAvatar: null, loopClip: true);
        Avatar masterAvatar = LoadAvatarFromFbx(VeladoIdleFbxPath);

        // 2. Configurar Zombie Run (Loop) y Zombie Scream (One-Shot) compartiendo el Avatar Generic idéntico de Mixamo
        if (AssetDatabase.LoadAssetAtPath<Object>(VeladoRunFbxPath) != null)
            ConfigureMixamoFbx(VeladoRunFbxPath, masterAvatar, loopClip: true);
        if (AssetDatabase.LoadAssetAtPath<Object>(VeladoScreamFbxPath) != null)
            ConfigureMixamoFbx(VeladoScreamFbxPath, masterAvatar, loopClip: false);

        AssetDatabase.Refresh();

        AnimationClip idleClip   = LoadFirstAnimationClip(VeladoIdleFbxPath);
        AnimationClip runClip    = LoadFirstAnimationClip(VeladoRunFbxPath);
        AnimationClip screamClip = LoadFirstAnimationClip(VeladoScreamFbxPath);

        // 3. Crear/actualizar Material PBR URP de corteza húmeda oscura
        Material barkMat = AssetDatabase.LoadAssetAtPath<Material>(VeladoMatPath);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (barkMat == null)
        {
            barkMat = new Material(urpLit);
            AssetDatabase.CreateAsset(barkMat, VeladoMatPath);
        }
        else
        {
            barkMat.shader = urpLit;
        }

        Texture2D barkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BarkTexturePath);
        if (barkTex != null)
        {
            if (barkMat.HasProperty("_BaseMap"))
            {
                barkMat.SetTexture("_BaseMap", barkTex);
                barkMat.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
            }
            else
            {
                barkMat.mainTexture = barkTex;
                barkMat.mainTextureScale = new Vector2(3f, 3f);
            }
        }
        barkMat.color = new Color(0.58f, 0.52f, 0.44f, 1f);
        if (barkMat.HasProperty("_BaseColor")) barkMat.SetColor("_BaseColor", new Color(0.58f, 0.52f, 0.44f, 1f));
        if (barkMat.HasProperty("_Smoothness")) barkMat.SetFloat("_Smoothness", 0.30f);
        if (barkMat.HasProperty("_Metallic"))   barkMat.SetFloat("_Metallic", 0.04f);
        EditorUtility.SetDirty(barkMat);

        // 4. Crear/reconstruir AnimatorController (Idle / Transform / Hunt)
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(VeladoControllerPath) != null)
        {
            AssetDatabase.DeleteAsset(VeladoControllerPath);
        }
        AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(VeladoControllerPath);
        ac.AddParameter("IsHunting", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Transform", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        AnimatorState stIdle      = sm.AddState("Idle");
        AnimatorState stTransform = sm.AddState("Transform");
        AnimatorState stHunt      = sm.AddState("Hunt");
        sm.defaultState = stIdle;

        if (idleClip != null)   stIdle.motion = idleClip;
        if (screamClip != null) stTransform.motion = screamClip;
        else if (idleClip != null) stTransform.motion = idleClip;
        if (runClip != null)    stHunt.motion = runClip;
        else if (idleClip != null) stHunt.motion = idleClip;

        // Transiciones
        var tAnyToTransform = sm.AddAnyStateTransition(stTransform);
        tAnyToTransform.AddCondition(AnimatorConditionMode.If, 0f, "Transform");
        tAnyToTransform.duration = 0.12f;
        tAnyToTransform.canTransitionToSelf = false;

        var tTransformToHunt = stTransform.AddTransition(stHunt);
        tTransformToHunt.AddCondition(AnimatorConditionMode.If, 0f, "IsHunting");
        tTransformToHunt.hasExitTime = false;
        tTransformToHunt.duration = 0.18f;

        var tTransformToIdle = stTransform.AddTransition(stIdle);
        tTransformToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsHunting");
        tTransformToIdle.hasExitTime = true;
        tTransformToIdle.exitTime = 0.90f;
        tTransformToIdle.duration = 0.25f;

        var tIdleToHunt = stIdle.AddTransition(stHunt);
        tIdleToHunt.AddCondition(AnimatorConditionMode.If, 0f, "IsHunting");
        tIdleToHunt.hasExitTime = false;
        tIdleToHunt.duration = 0.18f;

        var tHuntToIdle = stHunt.AddTransition(stIdle);
        tHuntToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsHunting");
        tHuntToIdle.hasExitTime = false;
        tHuntToIdle.duration = 0.25f;

        EditorUtility.SetDirty(ac);

        // 5. Ensamblar Prefab limpio PF_ElVelado_Real.prefab (raíz 1:1 + hijo FBX escalado exactamente a 2.8m y pies en y=0)
        if (AssetDatabase.LoadAssetAtPath<GameObject>(VeladoPrefabPath) != null)
        {
            AssetDatabase.DeleteAsset(VeladoPrefabPath);
        }

        GameObject fbxModel = AssetDatabase.LoadAssetAtPath<GameObject>(VeladoIdleFbxPath);
        GameObject wrapperRoot = new GameObject("PF_ElVelado_Real");
        wrapperRoot.transform.position = Vector3.zero;
        wrapperRoot.transform.rotation = Quaternion.identity;
        wrapperRoot.transform.localScale = Vector3.one;

        GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(fbxModel);
        modelInst.name = "ElVelado_Model";
        modelInst.transform.SetParent(wrapperRoot.transform, false);
        modelInst.transform.localPosition = Vector3.zero;
        modelInst.transform.localRotation = Quaternion.identity;
        modelInst.transform.localScale = Vector3.one;

        // Generar y guardar malla con UVs cilíndricos (Hunyuan3D sin textura exporta VT=0) preservando Skinning/Huesos
        Mesh savedUvMesh = null;
        SkinnedMeshRenderer[] smrs = modelInst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        bool hasBounds = false;

        foreach (SkinnedMeshRenderer smr in smrs)
        {
            if (smr == null) continue;
            smr.updateWhenOffscreen = true;

            if (smr.sharedMesh != null)
            {
                if (savedUvMesh == null)
                {
                    if (AssetDatabase.LoadAssetAtPath<Mesh>(VeladoUvMeshPath) != null)
                        AssetDatabase.DeleteAsset(VeladoUvMeshPath);

                    savedUvMesh = Object.Instantiate(smr.sharedMesh);
                    savedUvMesh.name = "ElVelado_Mesh_UV";
                    GenerateCylindricalBarkUVs(savedUvMesh);
                    AssetDatabase.CreateAsset(savedUvMesh, VeladoUvMeshPath);
                }
                smr.sharedMesh = savedUvMesh;

                // Medir altura real en espacio mundo (maneja rotaciones -90° X y escala cm de Mixamo)
                Mesh baked = new Mesh();
                smr.BakeMesh(baked);
                Bounds wb = baked.bounds;
                Vector3 c = wb.center;
                Vector3 e = wb.extents;
                for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    Vector3 worldPt = smr.transform.TransformPoint(c + new Vector3(e.x * dx, e.y * dy, e.z * dz));
                    if (worldPt.y < minY) minY = worldPt.y;
                    if (worldPt.y > maxY) maxY = worldPt.y;
                    hasBounds = true;
                }
                Object.DestroyImmediate(baked);
            }
        }

        // Aplicar material de corteza húmeda a todos los renderers
        Renderer[] rends = modelInst.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in rends)
        {
            if (r == null) continue;
            Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int m = 0; m < mats.Length; m++) mats[m] = barkMat;
            r.sharedMaterials = mats;

            if (!hasBounds)
            {
                if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                if (r.bounds.max.y > maxY) maxY = r.bounds.max.y;
                hasBounds = true;
            }
        }

        // Auto-normalizar altura real a 2.80m y apoyar pies exactamente en y = 0
        float rawHeight = hasBounds ? (maxY - minY) : 0f;
        if (rawHeight > 0.0001f)
        {
            float scaleFactor = 2.8f / rawHeight;
            modelInst.transform.localScale = Vector3.one * scaleFactor;
            modelInst.transform.localPosition = new Vector3(0f, -minY * scaleFactor, 0f);
            Debug.Log($"[ForestPrototypeSceneBuilder] Altura cruda de El Velado: {rawHeight:F4}m -> escalado x{scaleFactor:F2} para medir 2.80m (pies en y=0).");
        }

        Animator anim = modelInst.GetComponent<Animator>();
        if (anim == null) anim = modelInst.AddComponent<Animator>();
        anim.runtimeAnimatorController = ac;
        anim.avatar = masterAvatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(wrapperRoot, VeladoPrefabPath);
        Object.DestroyImmediate(wrapperRoot);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ForestPrototypeSceneBuilder] Prefab de El Velado creado en '{VeladoPrefabPath}' (2.8m, Rig Generic 1:1 Mixamo, UVs de corteza).");
        return savedPrefab;
    }

    private static void GenerateCylindricalBarkUVs(Mesh mesh)
    {
        if (mesh == null) return;
        Vector3[] verts = mesh.vertices;
        if (verts == null || verts.Length == 0) return;

        Bounds b = mesh.bounds;
        bool zUp = b.size.z > b.size.y * 1.15f;
        float h = Mathf.Max(0.0001f, zUp ? b.size.z : b.size.y);
        Vector2[] uvs = new Vector2[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 v = verts[i] - b.center;
            float angle = zUp ? Mathf.Atan2(v.x, v.y) : Mathf.Atan2(v.x, v.z);
            float u = (angle / (2f * Mathf.PI) + 0.5f) * 2.5f;
            float vCoord = (((zUp ? verts[i].z : verts[i].y) - (zUp ? b.min.z : b.min.y)) / h) * 3.0f;
            uvs[i] = new Vector2(u, vCoord);
        }
        mesh.uv = uvs;
        mesh.RecalculateTangents();
    }

    private static void ConfigureMixamoFbx(string assetPath, Avatar sourceAvatar, bool loopClip)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null) return;

        // Mantener escala nativa del FBX + Rig Generic 1:1 (evita que el retargeting Humanoid deforme o aplaste el modelo)
        importer.useFileScale = true;
        importer.globalScale = 1.0f;
        importer.isReadable = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        if (sourceAvatar != null)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = sourceAvatar;
        }
        else
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
        if (clips != null && clips.Length > 0)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].loopTime = loopClip;
            }
            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();
    }

    private static Avatar LoadAvatarFromFbx(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object a in assets)
        {
            if (a is Avatar av) return av;
        }
        return null;
    }

    private static AnimationClip LoadFirstAnimationClip(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object a in assets)
        {
            if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
    }

    private static int WireRealForestAssets(ForestLoopGameLogic logic, ElVeladoAIController velado)
    {
        int count = 0;

        // Árboles URP
        List<GameObject> loadedTrees = new List<GameObject>();
        foreach (string path in TreePrefabPaths)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (p != null) { loadedTrees.Add(p); count++; }
        }
        if (loadedTrees.Count > 0)
        {
            logic.treePrefabs = loadedTrees.ToArray();
        }

        // Arbusto / Conífera baja URP
        GameObject smallConifer = AssetDatabase.LoadAssetAtPath<GameObject>(SmallConiferPath);
        if (smallConifer != null)
        {
            logic.bushPrefabs = new GameObject[] { smallConifer };
            count++;
        }

        // Rocas URP
        List<GameObject> loadedRocks = new List<GameObject>();
        foreach (string path in RockPrefabPaths)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (p != null) { loadedRocks.Add(p); count++; }
        }
        if (loadedRocks.Count > 0)
        {
            logic.rockPrefabs = loadedRocks.ToArray();
        }

        // Viento real CTI URP en escena (evitar duplicados)
        GameObject windPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WindzonePath);
        if (windPrefab != null && GameObject.Find("CTI Windzone URP") == null)
        {
            PrefabUtility.InstantiatePrefab(windPrefab);
            count++;
        }

        // Prefab real de batería del proyecto
        GameObject realBat = AssetDatabase.LoadAssetAtPath<GameObject>(BatteryPrefabPath);
        if (realBat != null)
        {
            logic.batteryPrefab = realBat;
            count++;
        }

        // Textura real de corteza para tocones, cercas, refugio y skin temporal de El Velado
        Texture2D barkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BarkTexturePath);
        if (barkTex != null)
        {
            logic.barkTextureOverride = barkTex;
            count++;
        }

        // Props 3D con textura real generados (Tocón, Farol, Poste de sendero, Portón de salida)
        GameObject stumpPrefab    = BuildOrLoadForestPropPrefab("Stump",    metallic: 0.02f, smoothness: 0.18f);
        GameObject lanternPrefab  = BuildOrLoadForestPropPrefab("Lantern",  metallic: 0.45f, smoothness: 0.42f);
        GameObject signpostPrefab = BuildOrLoadForestPropPrefab("Signpost", metallic: 0.02f, smoothness: 0.18f);
        GameObject exitGatePrefab = BuildOrLoadForestPropPrefab("ExitGate", metallic: 0.18f, smoothness: 0.24f);

        if (stumpPrefab != null)    { logic.stumpPrefabs = new GameObject[] { stumpPrefab }; count++; }
        if (lanternPrefab != null)  { logic.lanternPropPrefab = lanternPrefab; count++; }
        if (signpostPrefab != null) { logic.signpostPropPrefab = signpostPrefab; count++; }
        if (exitGatePrefab != null) { logic.exitGatePrefab = exitGatePrefab; count++; }

        // Conectar camuflajes reales, skin de corteza y prefab 3D animado de El Velado (si existe)
        if (velado != null)
        {
            GameObject bareConifer = AssetDatabase.LoadAssetAtPath<GameObject>(BareConiferPath);
            if (bareConifer != null) velado.camoTreePrefab = bareConifer;
            if (stumpPrefab != null) velado.camoStumpPrefab = stumpPrefab;
            if (smallConifer != null) velado.camoBushPrefab = smallConifer;
            if (loadedRocks.Count > 0) velado.camoRockPrefab = loadedRocks[0];
            if (barkTex != null) velado.barkSkinTexture = barkTex;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(VeladoIdleFbxPath) != null)
            {
                GameObject veladoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VeladoPrefabPath);
                if (veladoPrefab == null) veladoPrefab = BuildElVeladoRealPrefab();
                if (veladoPrefab != null)
                {
                    velado.realFormPrefab = veladoPrefab;
                    count++;
                }
            }
            EditorUtility.SetDirty(velado);
        }

        EditorUtility.SetDirty(logic);
        return count;
    }

    /// <summary>
    /// Crea/actualiza un Material URP Lit con su textura Albedo PNG y un Prefab limpio para cada prop .obj en Assets/Models/ForestProps/.
    /// </summary>
    private static GameObject BuildOrLoadForestPropPrefab(string propName, float metallic, float smoothness)
    {
        string objPath = $"{ForestPropsFolder}/{propName}.obj";
        GameObject objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (objAsset == null) return null;

        string texPath    = $"{ForestPropsFolder}/{propName}_Albedo.png";
        string matPath    = $"{ForestPropsFolder}/M_Forest_{propName}_URP.mat";
        string prefabPath = $"{ForestPropsFolder}/PF_Forest_{propName}.prefab";

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = urpLit;
        }

        if (albedo != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            else mat.mainTexture = albedo;
        }
        mat.color = Color.white;
        if (mat.HasProperty("_BaseColor"))  mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            AssetDatabase.DeleteAsset(prefabPath);

        GameObject root = new GameObject($"PF_Forest_{propName}");
        GameObject meshInst = (GameObject)PrefabUtility.InstantiatePrefab(objAsset);
        meshInst.transform.SetParent(root.transform, false);
        meshInst.transform.localPosition = Vector3.zero;
        meshInst.transform.localRotation = Quaternion.identity;
        meshInst.transform.localScale = Vector3.one;

        foreach (Renderer r in meshInst.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return savedPrefab;
    }
}
#endif
