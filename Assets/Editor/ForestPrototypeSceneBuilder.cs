#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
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

        // 1. Luz de luna tenue nocturna
        GameObject moonObj = new GameObject("Moon_DirectionalLight");
        Light moon = moonObj.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.55f, 0.65f, 0.72f);
        moon.intensity = 0.24f;
        moon.shadows = LightShadows.Soft;
        moonObj.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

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

        // Textura real de corteza para tocones, troncos caídos y skin temporal de El Velado
        Texture2D barkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BarkTexturePath);
        if (barkTex != null)
        {
            logic.barkTextureOverride = barkTex;
            count++;
        }

        // Conectar camuflajes reales y skin temporal de corteza en El Velado
        if (velado != null)
        {
            GameObject bareConifer = AssetDatabase.LoadAssetAtPath<GameObject>(BareConiferPath);
            if (bareConifer != null) velado.camoTreePrefab = bareConifer;
            if (smallConifer != null) velado.camoBushPrefab = smallConifer;
            if (loadedRocks.Count > 0) velado.camoRockPrefab = loadedRocks[0];
            if (barkTex != null) velado.barkSkinTexture = barkTex;
            EditorUtility.SetDirty(velado);
        }

        EditorUtility.SetDirty(logic);
        return count;
    }
}
#endif
