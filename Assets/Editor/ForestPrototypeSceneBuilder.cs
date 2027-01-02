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
    private const string ForestAudioFolder = "Assets/SilentDecay/ForestMap/Audio";
    private const string ForestAmbientClipPath = "Assets/SilentDecay/ForestMap/Audio/DeadForestFog.ogg";
    private const string ForestPropsFolder = "Assets/Models/ForestProps";
    private const string BakedEnvFolder    = "Assets/Models/ForestProps/BakedEnvironment";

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

    [MenuItem("Tools/Silent Decay/Capturar Portada del Bosque (Sin HUD)")]
    public static void CaptureCleanForestCoverThumbnail()
    {
        Camera cam = Application.isPlaying ? Camera.main : null;
        bool usingSceneCam = false;
        if (cam == null && SceneView.lastActiveSceneView != null)
        {
            cam = SceneView.lastActiveSceneView.camera;
            usingSceneCam = true;
        }
        if (cam == null)
        {
            EditorUtility.DisplayDialog("Sin cámara activa", "Abre ForestMap.unity (en Play o en Scene View) antes de capturar la portada.", "Entendido");
            return;
        }

        const int width = 1280;
        const int height = 720;
        RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;

        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        Texture2D shot = new Texture2D(width, height, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        shot.Apply();

        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        Object.DestroyImmediate(rt);

        string assetPath = "Assets/Resources/Texturas/UI/ForestMap.png";
        string fullPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), assetPath);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath));
        System.IO.File.WriteAllBytes(fullPath, shot.EncodeToPNG());
        Object.DestroyImmediate(shot);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        Debug.Log($"[ForestPrototypeSceneBuilder] Portada limpia guardada en '{assetPath}' ({width}x{height}, source={(usingSceneCam ? "SceneView" : "GameCamera")}).");
        EditorUtility.DisplayDialog(
            "Portada del Bosque Guardada",
            $"Se guardó la portada limpia (sin HUD ni botones) en:\n{assetPath}\n\nResolución: {width}x{height}. ¡Lista para el menú principal!",
            "¡Genial!"
        );
    }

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

        // 4. Nota: NestedParent_Unpack ya incluye UI_Canvas_StarterAssetsInputs_Joysticks;
        // no instanciar TouchZones extra para evitar el recuadro semitransparente duplicado en la esquina inferior izquierda.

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

    [MenuItem("Tools/Silent Decay/Construir Mapa Editable del Bosque en Escena")]
    public static void BuildEditableForestMapInScene()
    {
        ForestLoopGameLogic logic = Object.FindFirstObjectByType<ForestLoopGameLogic>(FindObjectsInactive.Include);
        ElVeladoAIController velado = Object.FindFirstObjectByType<ElVeladoAIController>(FindObjectsInactive.Include);

        // Auto-reparar si los scripts quedaron como "Missing" tras un cambio de rama en Git
        if (logic == null)
        {
            GameObject logicGo = GameObject.Find("[ForestLoopGameLogic]");
            if (logicGo != null)
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(logicGo);
                logic = logicGo.AddComponent<ForestLoopGameLogic>();
            }
        }
        if (velado == null)
        {
            GameObject veladoGo = GameObject.Find("[ElVelado_AI]");
            if (veladoGo != null)
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(veladoGo);
                velado = veladoGo.AddComponent<ElVeladoAIController>();
            }
        }
        if (logic != null && velado != null && logic.elVelado == null)
        {
            logic.elVelado = velado;
        }

        if (logic == null)
        {
            EditorUtility.DisplayDialog(
                "Abre ForestMap primero",
                "Abre 'Assets/Scenes/ForestMap.unity' antes de construir el mapa editable en escena.",
                "Entendido"
            );
            return;
        }

        // Eliminar canvas táctil duplicado si existía (NestedParent_Unpack ya trae su propio canvas de joysticks/botones)
        GameObject dupTouchZones = GameObject.Find("UI_Canvas_StarterAssetsInputs_TouchZones");
        if (dupTouchZones != null)
        {
            Object.DestroyImmediate(dupTouchZones);
        }

        // 1. Asegurar que todos los assets reales URP + props de TRELLIS estén listos y conectados
        WireRealForestAssets(logic, velado);

        // 2. Crear carpeta para meshes, texturas y materiales persistentes del entorno
        if (!AssetDatabase.IsValidFolder(BakedEnvFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
            if (!AssetDatabase.IsValidFolder(ForestPropsFolder)) AssetDatabase.CreateFolder("Assets/Models", "ForestProps");
            AssetDatabase.CreateFolder(ForestPropsFolder, "BakedEnvironment");
        }

        // 3. Guardar Terrain Mesh + Albedo/Normal PNG + Micro-detalle húmedo tileable + Material URP
        Mesh terrainMesh = SaveMeshAsset(ForestEnvironmentBuilder.GenerateTerrainMesh(), $"{BakedEnvFolder}/Forest_Terrain.asset");
        ForestEnvironmentBuilder.GenerateTerrainTextures(out Texture2D terrainAlbedoRaw, out Texture2D terrainNormalRaw);
        Texture2D terrainAlbedo = SavePngTexture(terrainAlbedoRaw, $"{BakedEnvFolder}/T_Forest_Terrain_Albedo.png", isNormalMap: false);
        Texture2D terrainNormal = SavePngTexture(terrainNormalRaw, $"{BakedEnvFolder}/T_Forest_Terrain_Normal.png", isNormalMap: true);
        Object.DestroyImmediate(terrainAlbedoRaw);
        Object.DestroyImmediate(terrainNormalRaw);

        ForestEnvironmentBuilder.GenerateSoilDetailTextures(out Texture2D soilDetAlbRaw, out Texture2D soilDetNormRaw);
        Texture2D soilDetAlb  = SavePngTexture(soilDetAlbRaw,  $"{BakedEnvFolder}/T_Forest_SoilDetail_Albedo.png", isNormalMap: false, clamp: false);
        Texture2D soilDetNorm = SavePngTexture(soilDetNormRaw, $"{BakedEnvFolder}/T_Forest_SoilDetail_Normal.png", isNormalMap: true,  clamp: false);
        Object.DestroyImmediate(soilDetAlbRaw);
        Object.DestroyImmediate(soilDetNormRaw);

        Material terrainMat = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_Terrain_URP.mat", Color.white, terrainAlbedo, terrainNormal, metallic: 0f, smoothness: 0.30f);
        if (terrainMat.HasProperty("_DetailAlbedoMap"))
        {
            terrainMat.EnableKeyword("_DETAIL_MULX2");
            terrainMat.SetTexture("_DetailAlbedoMap", soilDetAlb);
            terrainMat.SetTextureScale("_DetailAlbedoMap", new Vector2(26f, 26f));
        }
        if (terrainMat.HasProperty("_DetailNormalMap"))
        {
            terrainMat.SetTexture("_DetailNormalMap", soilDetNorm);
            terrainMat.SetTextureScale("_DetailNormalMap", new Vector2(26f, 26f));
            if (terrainMat.HasProperty("_DetailNormalMapScale")) terrainMat.SetFloat("_DetailNormalMapScale", 0.78f);
        }
        EditorUtility.SetDirty(terrainMat);

        // 4. Guardar Grass Mesh + Texture PNG + Material URP AlphaClip
        Mesh grassMesh = SaveMeshAsset(ForestEnvironmentBuilder.GenerateGrassMesh(), $"{BakedEnvFolder}/Forest_Grass.asset");
        Texture2D grassTexRaw = ForestEnvironmentBuilder.GenerateGrassTuftTexture(128);
        Texture2D grassTex = SavePngTexture(grassTexRaw, $"{BakedEnvFolder}/T_Forest_Grass.png", isNormalMap: false, clamp: true);
        Object.DestroyImmediate(grassTexRaw);

        Material grassMat = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_Grass_URP.mat", new Color(0.75f, 0.82f, 0.68f, 1f), grassTex, null, metallic: 0f, smoothness: 0.08f, alphaClip: true, doubleSided: true);

        // 5. Materiales persistentes compartidos (madera, metal, piedra, cintas, señales y niebla)
        Texture2D barkTex = logic.barkTextureOverride != null ? logic.barkTextureOverride : AssetDatabase.LoadAssetAtPath<Texture2D>(BarkTexturePath);
        Material woodMat        = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_Wood_URP.mat",        new Color(0.34f, 0.30f, 0.24f), barkTex, null, 0f, 0.14f);
        Material metalMat       = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_Metal_URP.mat",       new Color(0.14f, 0.15f, 0.16f), null,    null, 0.65f, 0.35f);
        Material stoneMat       = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_Stone_URP.mat",       new Color(0.24f, 0.25f, 0.23f), null,    null, 0f, 0.16f);
        Material ribbonSafeMat  = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_RibbonSafe_URP.mat",  new Color(0.86f, 0.79f, 0.56f), null,    null, 0f, 0.15f, emission: new Color(0.30f, 0.25f, 0.14f));
        Material lanternWarmMat = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_LanternWarm_URP.mat", new Color(1.0f,  0.82f, 0.45f), null,    null, 0f, 0.20f, emission: new Color(0.95f, 0.68f, 0.28f) * 1.4f);
        Material rotDangerMat   = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_RotDanger_URP.mat",   new Color(0.14f, 0.05f, 0.05f), null,    null, 0f, 0.15f, emission: new Color(0.18f, 0.03f, 0.03f));
        Material exitGlowMat    = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_ExitGlow_URP.mat",    new Color(0.24f, 0.75f, 0.36f), null,    null, 0f, 0.20f, emission: new Color(0.22f, 0.65f, 0.30f));

        Texture2D mistTexRaw = ForestEnvironmentBuilder.GenerateSoftRadialTexture(64);
        Texture2D mistTex = SavePngTexture(mistTexRaw, $"{BakedEnvFolder}/T_Forest_MistSoft.png", isNormalMap: false, clamp: true);
        Object.DestroyImmediate(mistTexRaw);
        Material mistMat = CreateOrUpdateParticleMat($"{BakedEnvFolder}/M_Forest_Mist_URP.mat", mistTex, new Color(0.55f, 0.64f, 0.62f, 0.075f));
        Material dustMat = CreateOrUpdateParticleMat($"{BakedEnvFolder}/M_Forest_Dust_URP.mat", mistTex, new Color(0.85f, 0.90f, 0.80f, 0.35f));

        ForestTrailBranch.SetSharedMaterials(woodMat, metalMat, stoneMat, ribbonSafeMat, lanternWarmMat, rotDangerMat);

        // 6. Eliminar arena previa en escena (si ya existía) y crear la nueva 100% editable
        GameObject existing = logic.prebuiltArenaRoot != null ? logic.prebuiltArenaRoot : GameObject.Find("[Forest_Liminal_Arena]");
        if (existing != null) Object.DestroyImmediate(existing);

        GameObject arenaRoot = new GameObject("[Forest_Liminal_Arena]");
        arenaRoot.transform.position = Vector3.zero;

        ForestEnvironmentBuilder.BuildSculptedTerrain(arenaRoot.transform, terrainMesh, terrainMat);
        ForestEnvironmentBuilder.BuildBatchedForestGrass(arenaRoot.transform, grassMesh, grassMat);

        // Spawn del jugador al inicio del camino largo expandido (z = -20.5)
        GameObject sp = new GameObject("Forest_PlayerSpawn");
        sp.transform.SetParent(arenaRoot.transform, false);
        sp.transform.position = new Vector3(0f, ForestEnvironmentBuilder.SampleTerrainHeight(0f, -20.5f) + 0.45f, -20.5f);
        sp.transform.rotation = Quaternion.identity;
        logic.playerSpawnPoint = sp.transform;

        // Refugio del Guardabosques real (3.3m) + Farol real + Nota #1 sobre la mesa con textura real de papel
        ForestEnvironmentBuilder.BuildRangerOutpost(arenaRoot.transform, woodMat, metalMat, out Vector3 tableNotePos, logic.lanternPropPrefab, logic.outpostPropPrefab);
        Texture2D noteTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Dnk_Dev/Nota/nota.png");
        Material noteMat = CreateOrUpdateLitMat($"{BakedEnvFolder}/M_Forest_LoreNote_URP.mat", new Color(0.94f, 0.90f, 0.82f), noteTex, null, 0f, 0.12f, emission: new Color(0.10f, 0.08f, 0.05f));
        GameObject noteObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        noteObj.name = "ForestLoreNote_41";
        noteObj.transform.SetParent(arenaRoot.transform, false);
        noteObj.transform.position = tableNotePos;
        noteObj.transform.rotation = Quaternion.Euler(0f, 36f, 0f);
        noteObj.transform.localScale = new Vector3(0.32f, 0.015f, 0.42f);
        Renderer noteRend = noteObj.GetComponent<Renderer>();
        if (noteRend != null && noteMat != null) noteRend.sharedMaterial = noteMat;
        LoreNoteItem lore = noteObj.AddComponent<LoreNoteItem>();
        lore.loreId = 41;
        lore.interactDistance = 4.2f;

        // Cercas rústicas
        ForestEnvironmentBuilder.BuildRoadsideFences(arenaRoot.transform, woodMat);

        // 3 Senderos divergentes + Puntos de emboscada visibles y editables
        logic.prebuiltBranches.Clear();
        logic.prebuiltAmbushMarkers.Clear();
        GameObject ambushFolder = new GameObject("AmbushPoints");
        ambushFolder.transform.SetParent(arenaRoot.transform, false);

        float[] branchAngles = ForestEnvironmentBuilder.BranchAngles;
        Vector3 junctionOrigin = ForestEnvironmentBuilder.JunctionOrigin;
        int ambIdx = 1;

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
            branch.InitializeBranch(i, signLocalRaw, trigLocalRaw, ambLocalRaw, logic.signpostPropPrefab, logic.lanternPropPrefab);
            // Dejar visible la vista previa de la pista en Edit Mode (sendero 1 correcto, 0 y 2 trampa)
            branch.ConfigureForLoop(correct: i == 1, hideAllForExit: false, clueType: ForestTrailBranch.TrailClueType.RibbonPost);
            logic.prebuiltBranches.Add(branch);

            Vector3[] branchAmbushes = new Vector3[]
            {
                bObj.transform.TransformPoint(new Vector3(-4.8f, 0f, 13.0f)),
                bObj.transform.TransformPoint(new Vector3( 4.8f, 0f, 23.0f)),
                bObj.transform.TransformPoint(new Vector3(-4.6f, 0f, 32.0f))
            };
            foreach (Vector3 aPos in branchAmbushes)
                logic.prebuiltAmbushMarkers.Add(CreateAmbushMarker(ambushFolder.transform, $"Ambush_{ambIdx++}", aPos));
        }

        Vector3[] clearingAmbushes = new Vector3[]
        {
            new Vector3(-8.5f, 0f, -6f), new Vector3(8.5f, 0f, -6f),
            new Vector3(-9.0f, 0f, 5f),  new Vector3(9.0f, 0f, 5f),
            new Vector3(-10.0f, 0f, 15f), new Vector3(10.0f, 0f, 15f),
            new Vector3(-7.0f, 0f, -18f), new Vector3(7.0f, 0f, -18f)
        };
        foreach (Vector3 cPos in clearingAmbushes)
            logic.prebuiltAmbushMarkers.Add(CreateAmbushMarker(ambushFolder.transform, $"Ambush_{ambIdx++}", cPos));

        // Props reales del bosque interior + muralla perimetral densa de pinos y maleza (elimina el horizonte plano)
        GameObject decorRoot = new GameObject("ForestProps");
        decorRoot.transform.SetParent(arenaRoot.transform, false);
        SpawnEditableForestProps(decorRoot.transform, logic);

        GameObject perimeterTreesRoot = new GameObject("Forest_PerimeterWallTrees");
        perimeterTreesRoot.transform.SetParent(arenaRoot.transform, false);
        SpawnPerimeterForestCurtain(perimeterTreesRoot.transform, logic);

        // Portón de salida real al final del sendero central expandido (z = 52)
        Vector3 exitPos = new Vector3(0f, ForestEnvironmentBuilder.SampleTerrainHeight(0f, 52f), 52f);
        GameObject gateInst;
        if (logic.exitGatePrefab != null)
        {
            gateInst = (GameObject)PrefabUtility.InstantiatePrefab(logic.exitGatePrefab, arenaRoot.transform);
            gateInst.name = "Forest_ExitCheckpointGate_Real";
            gateInst.transform.position = exitPos;
            gateInst.transform.rotation = Quaternion.identity;
            if (gateInst.GetComponentInChildren<Collider>() == null)
            {
                BoxCollider gateCol = gateInst.AddComponent<BoxCollider>();
                gateCol.center = new Vector3(0f, 2.0f, 0f);
                gateCol.size = new Vector3(4.2f, 4.0f, 0.9f);
            }
            GameObject lightObj = new GameObject("ExitGate_Beacon");
            lightObj.transform.SetParent(gateInst.transform, false);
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
            gateInst = ForestEnvironmentBuilder.BuildExitCheckpointGate(arenaRoot.transform, woodMat, metalMat, exitGlowMat);
        }
        logic.prebuiltExitGate = gateInst;

        // Muros invisibles de perímetro editables para el mapa expandido de 152m
        GameObject walls = new GameObject("PerimeterBounds");
        walls.transform.SetParent(arenaRoot.transform, false);
        CreateEditorWall(walls.transform, "Wall_Back",  new Vector3(0f, 10f, -30.5f), new Vector3(106f, 30f, 6f));
        CreateEditorWall(walls.transform, "Wall_Front", new Vector3(0f, 10f,  60.5f), new Vector3(106f, 30f, 6f));
        CreateEditorWall(walls.transform, "Wall_Left",  new Vector3(-47f, 10f, 15f),  new Vector3(6f, 30f, 96f));
        CreateEditorWall(walls.transform, "Wall_Right", new Vector3( 47f, 10f, 15f),  new Vector3(6f, 30f, 96f));

        // Niebla baja y motas suaves con materiales guardados
        ForestEnvironmentBuilder.BuildAtmosphericMist(arenaRoot.transform, mistMat, dustMat);

        // Conectar arena editable y guardar escena
        logic.prebuiltArenaRoot = arenaRoot;
        EditorUtility.SetDirty(logic);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(logic.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Selection.activeGameObject = arenaRoot;

        EditorUtility.DisplayDialog(
            "Mapa Editable del Bosque Creado",
            "Se construyó [Forest_Liminal_Arena] completo dentro de ForestMap.unity con terreno, pasto, árboles, rocas, tocones, faroles, postes, refugio y portón de salida.\n\nAhora puedes mover, duplicar, borrar o agregar cualquier objeto directamente en la Scene View: al pulsar Play se respetarán todos tus cambios.",
            "¡Perfecto!"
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

        Texture2D horrorAlbedo    = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VeladoFolder}/T_ElVelado_Horror_Albedo.png");
        Texture2D horrorNormal    = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VeladoFolder}/T_ElVelado_Horror_Normal.png");
        Texture2D horrorMetSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VeladoFolder}/T_ElVelado_Horror_MetSmooth.png");
        Texture2D horrorEmission  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VeladoFolder}/T_ElVelado_Horror_Emission.png");

        if (horrorAlbedo != null)
        {
            Vector2 tile = new Vector2(1.4f, 1.4f);
            if (barkMat.HasProperty("_BaseMap")) { barkMat.SetTexture("_BaseMap", horrorAlbedo); barkMat.SetTextureScale("_BaseMap", tile); }
            else { barkMat.mainTexture = horrorAlbedo; barkMat.mainTextureScale = tile; }
            if (horrorNormal != null && barkMat.HasProperty("_BumpMap"))
            {
                barkMat.EnableKeyword("_NORMALMAP");
                barkMat.SetTexture("_BumpMap", horrorNormal);
                barkMat.SetTextureScale("_BumpMap", tile);
                if (barkMat.HasProperty("_BumpScale")) barkMat.SetFloat("_BumpScale", 1.55f);
            }
            if (horrorMetSmooth != null && barkMat.HasProperty("_MetallicGlossMap"))
            {
                barkMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                barkMat.SetTexture("_MetallicGlossMap", horrorMetSmooth);
                barkMat.SetTextureScale("_MetallicGlossMap", tile);
            }
            if (horrorEmission != null && barkMat.HasProperty("_EmissionMap"))
            {
                barkMat.EnableKeyword("_EMISSION");
                barkMat.SetTexture("_EmissionMap", horrorEmission);
                barkMat.SetTextureScale("_EmissionMap", tile);
                if (barkMat.HasProperty("_EmissionColor")) barkMat.SetColor("_EmissionColor", new Color(0.72f, 0.68f, 0.54f, 1f));
            }
            barkMat.color = Color.white;
            if (barkMat.HasProperty("_BaseColor")) barkMat.SetColor("_BaseColor", Color.white);
            if (barkMat.HasProperty("_Smoothness")) barkMat.SetFloat("_Smoothness", 0.85f);
            if (barkMat.HasProperty("_Metallic"))   barkMat.SetFloat("_Metallic", 0.14f);
        }
        else
        {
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
        }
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

        // Props industriales oxidados del Depósito para dar continuidad visual a Silent Decay (Sector 04)
        List<GameObject> indProps = new List<GameObject>();
        GameObject b1 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Metal Barrels/Prefabs/RuinedSteelBarrel.prefab");
        GameObject b2 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SilentDecay/DepositoIndustrial/Prefrabs/LGreenDirtyBarrel.prefab");
        if (b1 != null) { indProps.Add(b1); count++; }
        if (b2 != null) { indProps.Add(b2); count++; }
        if (indProps.Count > 0) logic.industrialPropPrefabs = indProps.ToArray();

        // Cielo nocturno tormentoso realista (Skybox URP con nubes animadas, luna y rayos)
        Material stormSky = AssetDatabase.LoadAssetAtPath<Material>("Assets/SilentDecay/ForestMap/Sky/M_Forest_StormSky.mat");
        if (stormSky != null)
        {
            logic.stormSkyboxMaterial = stormSky;
            RenderSettings.skybox = stormSky;
            count++;
        }

        // Assets reales de Nora Hayes para que elegir Ethan o Nora en el Menú cambie cuerpo, animaciones y respiración
        const string noraFbxPath  = "Assets/Dnk_Dev/Players/Nora_Hayes/Meshy_AI_Nora_Hayes_biped_Animation_Idle_11_withSkin.fbx";
        const string noraCtrlPath = "Assets/Dnk_Dev/Players/Nora_Hayes/PlayerAnimatorControllerF.controller";
        const string noraMatPath  = "Assets/Dnk_Dev/Players/Nora_Hayes/Materials/Meshy_AI_Nora_Hayes_biped_texture_0.mat";
        GameObject noraFbx = AssetDatabase.LoadAssetAtPath<GameObject>(noraFbxPath);
        Avatar noraAv      = LoadAvatarFromFbx(noraFbxPath);
        RuntimeAnimatorController noraCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(noraCtrlPath);
        Material noraMat   = AssetDatabase.LoadAssetAtPath<Material>(noraMatPath);
        if (noraFbx  != null) { logic.noraModelFbx           = noraFbx;  count++; }
        if (noraAv   != null) { logic.noraAvatar             = noraAv;   count++; }
        if (noraCtrl != null) { logic.noraAnimatorController = noraCtrl; count++; }
        if (noraMat  != null) { logic.noraBodyMaterial       = noraMat;  count++; }

        // Audios reales del bosque y El Velado en Assets/SilentDecay/ForestMap/Audio/
        AudioClip ambientClip = LoadForestAudioClip("DeadForestFog");
        if (ambientClip != null && logic.ambientWindClip == null) { logic.ambientWindClip = ambientClip; count++; }
        AudioClip exitGateClip = LoadForestAudioClip("OpenMetalRailingGate");
        if (exitGateClip != null) { logic.exitSuccessClip = exitGateClip; count++; }

        ForestHorrorDirector director = logic.GetComponent<ForestHorrorDirector>();
        if (director == null) director = logic.gameObject.AddComponent<ForestHorrorDirector>();
        AudioClip rainLoopC = LoadForestAudioClip("Forest_RainLoop");
        AudioClip thunderC  = LoadForestAudioClip("Forest_Thunder");
        AudioClip twigC     = LoadForestAudioClip("Forest_TwigSnap");
        AudioClip stepsC    = LoadForestAudioClip("Forest_LeafSteps");
        AudioClip whisperC  = LoadForestAudioClip("Velado_Whisper");
        if (rainLoopC != null) { director.rainLoopClipOverride  = rainLoopC; count++; }
        if (thunderC  != null) { director.thunderClipOverride   = thunderC;  count++; }
        if (twigC     != null) { director.twigSnapClipOverride  = twigC;     count++; }
        if (stepsC    != null) { director.leafStepsClipOverride = stepsC;    count++; }
        if (whisperC  != null) { director.whisperClipOverride   = whisperC;  count++; }
        EditorUtility.SetDirty(director);

        if (velado != null)
        {
            AudioClip jumpC  = LoadForestAudioClip("Velado_Jumpscare");
            AudioClip roarC  = LoadForestAudioClip("Velado_Roar");
            AudioClip huntC  = LoadForestAudioClip("Velado_HuntLoop") ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Audio/Compartido/Latido.mp3");
            AudioClip transC = LoadForestAudioClip("Velado_Transform");
            if (jumpC    != null) { velado.jumpscareShriekClip = jumpC;    count++; }
            if (roarC    != null) { velado.huntRoarClip        = roarC;    count++; }
            if (huntC    != null) { velado.huntChaseClip       = huntC;    count++; }
            if (transC   != null) { velado.transformClip       = transC;   count++; }
            if (whisperC != null) { velado.stalkWhisperClip    = whisperC; count++; }
            if (twigC    != null) { velado.woodCreakClips      = new AudioClip[] { twigC }; count++; }
        }

        // Props 3D con textura real generados (Refugio, Tocón, Farol, Poste de sendero, Portón de salida)
        GameObject outpostPrefab  = BuildOrLoadForestPropPrefab("Outpost",  metallic: 0.02f, smoothness: 0.18f);
        GameObject stumpPrefab    = BuildOrLoadForestPropPrefab("Stump",    metallic: 0.02f, smoothness: 0.18f);
        GameObject lanternPrefab  = BuildOrLoadForestPropPrefab("Lantern",  metallic: 0.45f, smoothness: 0.42f);
        GameObject signpostPrefab = BuildOrLoadForestPropPrefab("Signpost", metallic: 0.02f, smoothness: 0.18f);
        GameObject exitGatePrefab = BuildOrLoadForestPropPrefab("ExitGate", metallic: 0.18f, smoothness: 0.24f);

        if (outpostPrefab != null)  { logic.outpostPropPrefab = outpostPrefab; count++; }
        if (stumpPrefab != null)    { logic.stumpPrefabs = new GameObject[] { stumpPrefab }; count++; }
        else                        { logic.stumpPrefabs = new GameObject[0]; }
        if (lanternPrefab != null)  { logic.lanternPropPrefab = lanternPrefab; count++; }
        if (signpostPrefab != null) { logic.signpostPropPrefab = signpostPrefab; count++; }
        if (exitGatePrefab != null) { logic.exitGatePrefab = exitGatePrefab; count++; }

        // Conectar camuflajes reales, skin de corteza y prefab 3D animado de El Velado (si existe)
        if (velado != null)
        {
            GameObject bareConifer = AssetDatabase.LoadAssetAtPath<GameObject>(BareConiferPath);
            if (bareConifer != null) velado.camoTreePrefab = bareConifer;
            velado.camoStumpPrefab = stumpPrefab; // null si aún no hay Stump.obj real (usa tocón de corteza, no el Refugio)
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

    private static AudioClip LoadForestAudioClip(string baseName)
    {
        string[] exts = new string[] { ".ogg", ".wav", ".mp3" };
        foreach (string ext in exts)
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{ForestAudioFolder}/{baseName}{ext}");
            if (c != null) return c;
        }
        return null;
    }

    // ─── HELPERS PARA HORNEAR/GUARDAR EL MAPA EDITABLE EN ESCENA ──────────────

    private static Mesh SaveMeshAsset(Mesh mesh, string assetPath)
    {
        if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
            AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(mesh, assetPath);
        return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
    }

    private static Texture2D SavePngTexture(Texture2D tex, string assetPath, bool isNormalMap, bool clamp = false)
    {
        byte[] png = tex.EncodeToPNG();
        string fullPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), assetPath);
        System.IO.File.WriteAllBytes(fullPath, png);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.alphaIsTransparency = !isNormalMap;
            ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static Material CreateOrUpdateLitMat(
        string matPath, Color baseColor, Texture2D baseMap, Texture2D normalMap,
        float metallic, float smoothness,
        bool alphaClip = false, bool doubleSided = false, Color? emission = null)
    {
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

        mat.color = baseColor;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (baseMap != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseMap);
            else mat.mainTexture = baseMap;
        }
        if (normalMap != null && mat.HasProperty("_BumpMap"))
        {
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normalMap);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
        }
        if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (alphaClip && mat.HasProperty("_AlphaClip"))
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.EnableKeyword("_ALPHATEST_ON");
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
        }
        if (doubleSided && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateParticleMat(string matPath, Texture2D tex, Color col)
    {
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(pShader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = pShader;
        }
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            else mat.mainTexture = tex;
        }
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend"))   mat.SetFloat("_Blend", 0f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000;
        mat.color = col;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Transform CreateAmbushMarker(Transform parent, string name, Vector3 pos)
    {
        pos.y = ForestEnvironmentBuilder.SampleTerrainHeight(pos.x, pos.z);
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        return go.transform;
    }

    private static void CreateEditorWall(Transform parent, string name, Vector3 pos, Vector3 size)
    {
        GameObject w = new GameObject(name);
        w.transform.SetParent(parent, false);
        w.transform.position = pos;
        BoxCollider bc = w.AddComponent<BoxCollider>();
        bc.size = size;
    }

    private static void SpawnEditableForestProps(Transform parent, ForestLoopGameLogic logic)
    {
        System.Random rng = new System.Random(1997);
        List<Vector3> placed = new List<Vector3>();
        int spawned = 0;

        for (int attempt = 0; attempt < 980 && spawned < 210; attempt++)
        {
            float x = (float)(rng.NextDouble() * 92.0 - 46.0);
            float z = (float)(rng.NextDouble() * 88.0 - 29.0);

            if (ForestEnvironmentBuilder.SampleTrailMask(x, z) > 0.03f) continue;
            if (Vector2.Distance(new Vector2(x, z), new Vector2(-5.2f, -14.5f)) < 6.0f) continue;

            float groundY = ForestEnvironmentBuilder.SampleTerrainHeight(x, z) - 0.12f;
            Vector3 candidate = new Vector3(x, groundY, z);

            bool tooClose = false;
            for (int j = 0; j < placed.Count; j++)
            {
                float dx = placed[j].x - candidate.x;
                float dz = placed[j].z - candidate.z;
                if (dx * dx + dz * dz < 7.2f) { tooClose = true; break; }
            }
            if (tooClose) continue;

            int roll = rng.Next(0, 10);
            GameObject prefab = null;
            float sMin = 0.85f, sMax = 1.15f;
            bool isBush = false;
            bool isRockOrStump = false;

            if (roll < 6 && logic.treePrefabs != null && logic.treePrefabs.Length > 0)
            {
                prefab = logic.treePrefabs[rng.Next(0, logic.treePrefabs.Length)];
                sMin = 0.72f; sMax = 1.05f;
            }
            else if (roll == 6 && logic.stumpPrefabs != null && logic.stumpPrefabs.Length > 0)
            {
                prefab = logic.stumpPrefabs[rng.Next(0, logic.stumpPrefabs.Length)];
                sMin = 0.85f; sMax = 1.15f;
                isRockOrStump = true;
            }
            else if ((roll == 7 || roll == 8) && logic.rockPrefabs != null && logic.rockPrefabs.Length > 0)
            {
                prefab = logic.rockPrefabs[rng.Next(0, logic.rockPrefabs.Length)];
                sMin = 0.85f; sMax = 1.40f;
                isRockOrStump = true;
            }
            else if (roll == 9 && logic.bushPrefabs != null && logic.bushPrefabs.Length > 0)
            {
                prefab = logic.bushPrefabs[rng.Next(0, logic.bushPrefabs.Length)];
                sMin = 0.36f; sMax = 0.54f;
                isBush = true;
            }

            if (prefab == null) continue;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.position = candidate;
            inst.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            float sc = Mathf.Lerp(sMin, sMax, (float)rng.NextDouble());
            inst.transform.localScale *= sc;

            if (isBush)
            {
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            else if (isRockOrStump)
            {
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) c.enabled = false;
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

            placed.Add(candidate);
            spawned++;
        }
    }

    /// <summary>
    /// Crea dos anillos escalonados de pinos altos y maleza densa rodeando todo el perímetro del mapa
    /// sobre las colinas exteriores para ocultar completamente el horizonte plano y cerrar la atmósfera.
    /// </summary>
    private static void SpawnPerimeterForestCurtain(Transform parent, ForestLoopGameLogic logic)
    {
        if (logic.treePrefabs == null || logic.treePrefabs.Length == 0) return;

        System.Random rng = new System.Random(7731);
        float centerX = 0f;
        float centerZ = 15.5f;

        // Tres anillos densos elípticos rodeando la arena expandida de 152m (rx: 48..66, rz: 43..59)
        float[][] rings = new float[][]
        {
            new float[] { 48.0f, 43.0f, 66f }, // Anillo interior del borde
            new float[] { 56.5f, 50.5f, 74f }, // Anillo exterior en la ladera alta
            new float[] { 65.5f, 58.5f, 56f }  // Siluetas profundas de fondo
        };

        for (int r = 0; r < rings.Length; r++)
        {
            float rx = rings[r][0];
            float rz = rings[r][1];
            int count = (int)rings[r][2];

            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.08 - 0.04);
                float jitterR = (float)(rng.NextDouble() * 3.4 - 1.7);
                float wx = centerX + Mathf.Cos(angle) * (rx + jitterR);
                float wz = centerZ + Mathf.Sin(angle) * (rz + jitterR);

                // Dejar despejado justo frente al portón de salida (z = 52)
                if (Mathf.Abs(wx) < 4.5f && wz > 46f && wz < 55f) continue;

                float wy = ForestEnvironmentBuilder.SampleTerrainHeight(wx, wz) - 0.25f;

                GameObject treePrefab = logic.treePrefabs[rng.Next(0, logic.treePrefabs.Length)];
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab, parent);
                inst.transform.position = new Vector3(wx, wy, wz);
                inst.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                float sc = Mathf.Lerp(0.88f, 1.32f, (float)rng.NextDouble());
                inst.transform.localScale *= sc;

                // Desactivar colliders en árboles puramente decorativos fuera de la zona jugable (ahorra física en móvil)
                if (r >= 1)
                {
                    foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }

                // Rellenar la base entre troncos con coníferas bajas en el primer anillo
                if (r == 0 && i % 2 == 0 && logic.bushPrefabs != null && logic.bushPrefabs.Length > 0)
                {
                    GameObject bushPrefab = logic.bushPrefabs[rng.Next(0, logic.bushPrefabs.Length)];
                    GameObject bInst = (GameObject)PrefabUtility.InstantiatePrefab(bushPrefab, parent);
                    float bx = wx + (float)(rng.NextDouble() * 2.4 - 1.2);
                    float bz = wz + (float)(rng.NextDouble() * 2.4 - 1.2);
                    bInst.transform.position = new Vector3(bx, ForestEnvironmentBuilder.SampleTerrainHeight(bx, bz) - 0.15f, bz);
                    bInst.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                    bInst.transform.localScale *= Mathf.Lerp(0.45f, 0.72f, (float)rng.NextDouble());
                    foreach (Collider c in bInst.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
            }
        }
    }
}
#endif
