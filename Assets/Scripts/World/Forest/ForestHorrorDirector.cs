using System.Collections;
using UnityEngine;
using Monsters.ElVelado;

namespace SilentDecay.Forest
{
    /// <summary>
    /// Director de Terror Psicológico exclusivo del Capítulo 4 (Bosque Liminal):
    /// 1. Relámpagos secos y truenos lejanos que revelan siluetas de pinos (y fugazmente a El Velado).
    /// 2. Audio 3D direccional detrás de los hombros (ramas quebrándose, pisadas en hojas que callan al voltear, susurros).
    /// 3. Espejismos / siluetas fantasma inmóviles entre los árboles que se desvanecen al apuntarles la linterna.
    /// Todo optimizado a 60 FPS en móvil con 0 KB de assets extra.
    /// </summary>
    public class ForestHorrorDirector : MonoBehaviour
    {
        [Header("Audios Reales 3D (Opcional — si quedan vacíos usa sintetizador)")]
        public AudioClip rainLoopClipOverride;
        [Range(0f, 1f)] public float rainLoopVolume = 0.30f;
        public AudioClip thunderClipOverride;
        public AudioClip twigSnapClipOverride;
        public AudioClip leafStepsClipOverride;
        public AudioClip whisperClipOverride;

        [Header("Frecuencia de Eventos de Terror")]
        public float minLightningInterval = 18f;
        public float maxLightningInterval = 34f;
        public float minAudioScareInterval = 11f;
        public float maxAudioScareInterval = 21f;
        public float minPhantomInterval = 16f;
        public float maxPhantomInterval = 28f;

        private Light moonLight;
        private float baseMoonIntensity = 0.20f;
        private Color baseMoonColor = new Color(0.45f, 0.58f, 0.78f);
        private Color baseFogColor;

        private Transform playerTransform;
        private FlashlightController playerFlashlight;
        private ElVeladoAIController elVelado;

        private AudioSource rainLoopSource;
        private AudioSource thunderSource;
        private AudioSource spatialScareSource;
        private GameObject spatialScareAnchor;
        private AudioClip rainLoopClip;
        private AudioClip thunderClip;
        private AudioClip twigSnapClip;
        private AudioClip leafStepsClip;
        private AudioClip whisperClip;
        private float thunderDuckUntilTime = 0f;
        private float rainFadeIn = 0f;

        // Estado de pisadas detrás del jugador (se cortan en seco si el jugador voltea)
        private bool playingRearFootsteps = false;
        private Vector3 rearSoundWorldPos;

        // Lluvia nocturna 3D de 2 capas (cercana dirigida hacia la vista + cortinas lejanas 360°) + Rayos reales
        private Transform rainFollowRoot;
        private Transform distantRainRoot;
        private ParticleSystem nearRainPS;
        private ParticleSystem distantRainPS;
        private ParticleSystem.Particle[] rainShiftBuffer;
        private bool rainSnappedToPlayer = false;
        private GameObject boltRoot;
        private LineRenderer mainBoltLine;
        private LineRenderer forkBoltLine;
        private float lightningLensFlash = 0f;
        private Texture2D rainStreakTex;
        private Texture2D rainCurtainTex;

        // Espejismo / silueta fantasma en la niebla
        private GameObject phantomObj;
        private Material phantomShadowMat;
        private float phantomDespawnTime = 0f;
        private float phantomVhsFlash = 0f;
        private Texture2D staticTex;

        private float tensionFactor = 0f;
        private float silenceUntilTime = 0f;
        private Vector3 lastBoltSkyDir = new Vector3(0f, 0.55f, 0.83f);
        private float nextLightningTime;
        private float nextAudioScareTime;
        private float nextPhantomTime;
        private bool isLightningRunning = false;

        public void Initialize(ElVeladoAIController veladoRef, Color fogCol)
        {
            elVelado = veladoRef;
            baseFogColor = fogCol;

            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l != null && l.type == LightType.Directional)
                {
                    moonLight = l;
                    baseMoonIntensity = l.intensity;
                    baseMoonColor = l.color;
                    break;
                }
            }

            rainLoopSource = gameObject.AddComponent<AudioSource>();
            rainLoopSource.spatialBlend = 0f;
            rainLoopSource.loop = true;
            rainLoopSource.playOnAwake = false;
            rainLoopSource.volume = 0f;

            thunderSource = gameObject.AddComponent<AudioSource>();
            thunderSource.spatialBlend = 0f;
            thunderSource.playOnAwake = false;

            spatialScareAnchor = new GameObject("[Forest_3DAudioScareAnchor]");
            spatialScareAnchor.transform.SetParent(transform, false);
            spatialScareSource = spatialScareAnchor.AddComponent<AudioSource>();
            spatialScareSource.spatialBlend = 1.0f;
            spatialScareSource.minDistance = 1.6f;
            spatialScareSource.maxDistance = 20f;
            spatialScareSource.rolloffMode = AudioRolloffMode.Logarithmic;
            spatialScareSource.playOnAwake = false;

            rainLoopClip  = rainLoopClipOverride  != null ? rainLoopClipOverride  : ForestAudioSynth.CreateContinuousRainLoop();
            thunderClip   = thunderClipOverride   != null ? thunderClipOverride   : ForestAudioSynth.CreateDistantThunder();
            twigSnapClip  = twigSnapClipOverride  != null ? twigSnapClipOverride  : ForestAudioSynth.CreateTwigSnap();
            leafStepsClip = leafStepsClipOverride != null ? leafStepsClipOverride : ForestAudioSynth.CreateLeafFootsteps();
            whisperClip   = whisperClipOverride   != null ? whisperClipOverride   : ForestAudioSynth.CreateVeladoStalkWhisper();

            if (rainLoopClip != null)
            {
                rainLoopSource.clip = rainLoopClip;
                rainLoopSource.Play();
            }

            nextLightningTime  = Time.time + Random.Range(14f, 22f);
            nextAudioScareTime = Time.time + Random.Range(8f, 14f);
            nextPhantomTime    = Time.time + Random.Range(18f, 26f);

            BuildNightRainSystem();
            BuildLightningBoltVisual();
        }

        public void SetTensionFactor(float factor)
        {
            tensionFactor = Mathf.Clamp01(factor);
            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Tension"))
            {
                sky.SetFloat("_Tension", tensionFactor);
            }
        }

        /// <summary>
        /// Corta de golpe la lluvia ambiental durante unos instantes (silencio antinatural previo al rugido del clímax).
        /// </summary>
        public void TriggerSuddenSilence(float duration)
        {
            silenceUntilTime = Mathf.Max(silenceUntilTime, Time.time + Mathf.Max(0.1f, duration));
        }

        /// <summary>
        /// Traslada instantáneamente los emisores y TODAS las gotas de lluvia vivas por el mismo delta
        /// del bucle no-euclidiano para que no "salte" ni una sola gota al caminar de forma infinita.
        /// </summary>
        public void ShiftRainParticlesByDelta(Vector3 worldDelta)
        {
            if (rainFollowRoot != null) rainFollowRoot.position += worldDelta;
            if (distantRainRoot != null) distantRainRoot.position += worldDelta;

            ShiftParticlesInSystem(nearRainPS, worldDelta);
            ShiftParticlesInSystem(distantRainPS, worldDelta);

            // Despejar silenciosamente espejismo lejano previo para que no quede detrás al cambiar de bucle
            if (phantomObj != null)
            {
                Destroy(phantomObj);
                phantomObj = null;
            }
        }

        private void ShiftParticlesInSystem(ParticleSystem ps, Vector3 delta)
        {
            if (ps == null) return;
            int maxP = ps.main.maxParticles;
            if (rainShiftBuffer == null || rainShiftBuffer.Length < maxP)
                rainShiftBuffer = new ParticleSystem.Particle[Mathf.Max(maxP, 400)];

            int alive = ps.GetParticles(rainShiftBuffer);
            for (int i = 0; i < alive; i++)
            {
                rainShiftBuffer[i].position += delta;
            }
            ps.SetParticles(rainShiftBuffer, alive);
        }

        private void OnDestroy()
        {
            if (rainLoopClip != null && rainLoopClip != rainLoopClipOverride) Destroy(rainLoopClip);
            if (thunderClip != null && thunderClip != thunderClipOverride) Destroy(thunderClip);
            if (twigSnapClip != null && twigSnapClip != twigSnapClipOverride) Destroy(twigSnapClip);
            if (leafStepsClip != null && leafStepsClip != leafStepsClipOverride) Destroy(leafStepsClip);
            if (whisperClip != null && whisperClip != whisperClipOverride) Destroy(whisperClip);
            if (phantomObj != null) Destroy(phantomObj);
            if (phantomShadowMat != null) Destroy(phantomShadowMat);
            if (staticTex != null) Destroy(staticTex);
            if (rainStreakTex != null) Destroy(rainStreakTex);
            if (rainCurtainTex != null) Destroy(rainCurtainTex);
            if (rainFollowRoot != null) Destroy(rainFollowRoot.gameObject);
            if (distantRainRoot != null) Destroy(distantRainRoot.gameObject);
            if (boltRoot != null) Destroy(boltRoot);
        }

        private void Update()
        {
            if (Time.timeScale == 0f || HUDVisibility.ShouldHideGameplayHUD())
            {
                if (rainLoopSource != null && rainLoopSource.isPlaying && Time.timeScale == 0f)
                    rainLoopSource.Pause();
                return;
            }
            if (rainLoopSource != null && !rainLoopSource.isPlaying && rainLoopSource.clip != null)
            {
                rainLoopSource.UnPause();
                if (!rainLoopSource.isPlaying) rainLoopSource.Play();
            }

            // Sincronizar audio continuo de lluvia desde el segundo 0 (con ducking suave durante truenos reales o silencio súbito de clímax)
            if (rainLoopSource != null)
            {
                rainFadeIn = Mathf.MoveTowards(rainFadeIn, 1f, Time.deltaTime * 1.4f);
                bool isDeadSilence = Time.time < silenceUntilTime;
                float baseVol = Mathf.Lerp(rainLoopVolume, Mathf.Clamp01(rainLoopVolume * 1.25f), tensionFactor);
                float duckMult = (thunderClipOverride != null && Time.time < thunderDuckUntilTime) ? 0.55f : 1f;
                float targetVol = isDeadSilence ? 0.015f : (baseVol * duckMult * rainFadeIn);
                float fadeSpeed = isDeadSilence ? 3.4f : 0.85f;
                rainLoopSource.volume = Mathf.MoveTowards(rainLoopSource.volume, targetVol, Time.deltaTime * fadeSpeed);
            }

            if (playerTransform == null)
            {
                CharacterController cc = FindFirstObjectByType<CharacterController>();
                if (cc != null)
                {
                    playerTransform = cc.transform;
                    playerFlashlight = playerTransform.GetComponentInChildren<FlashlightController>();
                    if (playerFlashlight == null) playerFlashlight = FindFirstObjectByType<FlashlightController>();
                }
                if (playerTransform == null) return;
            }

            if (phantomVhsFlash > 0f)
                phantomVhsFlash = Mathf.MoveTowards(phantomVhsFlash, 0f, Time.deltaTime * 3.5f);
            if (lightningLensFlash > 0f)
                lightningLensFlash = Mathf.MoveTowards(lightningLensFlash, 0f, Time.deltaTime * 4.5f);

            // Capa 1 (Lluvia cercana/media): desplazada 10 m hacia adelante del ángulo de visión para cubrir todo el bosque visible sin gastar partículas a tus espaldas
            if (rainFollowRoot != null)
            {
                Vector3 fwdFlat = Camera.main != null ? Camera.main.transform.forward : playerTransform.forward;
                fwdFlat.y = 0f;
                if (fwdFlat.sqrMagnitude < 0.001f) fwdFlat = Vector3.forward;
                fwdFlat.Normalize();

                Vector3 targetNearPos = playerTransform.position + fwdFlat * 10f + new Vector3(0f, 14f, 0f);
                if (!rainSnappedToPlayer)
                {
                    rainFollowRoot.position = targetNearPos;
                    if (distantRainRoot != null)
                        distantRainRoot.position = playerTransform.position + new Vector3(0f, 13.5f, 0f);
                    rainSnappedToPlayer = true;
                }
                else
                {
                    rainFollowRoot.position = Vector3.Lerp(rainFollowRoot.position, targetNearPos, Mathf.Clamp01(Time.deltaTime * 6f));
                }
            }
            // Capa 2 (Cortinas lejanas 360°): anillo alrededor del jugador entre los pinos (14 m - 28 m)
            if (distantRainRoot != null)
            {
                distantRainRoot.position = playerTransform.position + new Vector3(0f, 13.5f, 0f);
            }

            // Si suenan pisadas detrás y el jugador gira a mirar hacia el origen, se cortan en seco
            if (playingRearFootsteps && spatialScareSource != null)
            {
                if (!spatialScareSource.isPlaying)
                {
                    playingRearFootsteps = false;
                }
                else if (Camera.main != null)
                {
                    Vector3 toSound = (rearSoundWorldPos - Camera.main.transform.position).normalized;
                    if (Vector3.Dot(Camera.main.transform.forward, toSound) > 0.45f)
                    {
                        spatialScareSource.Stop();
                        playingRearFootsteps = false;
                    }
                }
            }

            // 1. Relámpagos secos y truenos (más frecuentes conforme sube la tensión del bucle)
            if (!isLightningRunning && Time.time >= nextLightningTime)
            {
                float scale = Mathf.Lerp(1.15f, 0.58f, tensionFactor);
                nextLightningTime = Time.time + Random.Range(minLightningInterval, maxLightningInterval) * scale;
                StartCoroutine(LightningFlashRoutine());
            }

            // 2. Sustos de audio 3D detrás del hombro
            if (Time.time >= nextAudioScareTime && (elVelado == null || !elVelado.IsHunting))
            {
                float scale = Mathf.Lerp(1.2f, 0.55f, tensionFactor);
                nextAudioScareTime = Time.time + Random.Range(minAudioScareInterval, maxAudioScareInterval) * scale;
                TriggerBehindShoulderScare();
            }

            // 3. Espejismo / silueta fantasma entre la niebla (a partir de etapa 1 o tensión > 0.12)
            UpdatePhantomSilhouette();
            if (phantomObj == null && tensionFactor >= 0.12f && Time.time >= nextPhantomTime && (elVelado == null || !elVelado.IsHunting))
            {
                float scale = Mathf.Lerp(1.15f, 0.60f, tensionFactor);
                nextPhantomTime = Time.time + Random.Range(minPhantomInterval, maxPhantomInterval) * scale;
                SpawnFogPhantom();
            }
        }

        // ─── 1. RELÁMPAGOS REALES (RAYO BIFURCADO EN EL CIELO + DESTELLO + TRUENO) ─

        private void BuildNightRainSystem()
        {
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (pShader == null) return;

            bool isMobile = Application.isMobilePlatform;

            // 1. Textura vertical suave de gota individual (Capa 1)
            rainStreakTex = new Texture2D(16, 64, TextureFormat.RGBA32, false);
            rainStreakTex.wrapMode = TextureWrapMode.Clamp;
            Color[] pix = new Color[16 * 64];
            for (int y = 0; y < 64; y++)
            {
                float vy = y / 63f;
                float fadeY = Mathf.Sin(vy * Mathf.PI);
                for (int x = 0; x < 16; x++)
                {
                    float dx = Mathf.Abs((x - 7.5f) / 7.5f);
                    float a = Mathf.Clamp01(1f - dx) * fadeY;
                    pix[y * 16 + x] = new Color(0.82f, 0.90f, 1f, a * a);
                }
            }
            rainStreakTex.SetPixels(pix);
            rainStreakTex.Apply();

            Material rainMat = CreateTransparentParticleMat(pShader, rainStreakTex, new Color(0.76f, 0.85f, 0.96f, 0.44f), 3050);

            // CAPA 1: Caja horizontal real de 38x38m adelantada hacia la vista del jugador (sin rotar los ejes del Box!)
            Vector3 initialAnchor = Vector3.zero;
            CharacterController existingCc = FindFirstObjectByType<CharacterController>();
            if (existingCc != null)
            {
                playerTransform = existingCc.transform;
                playerFlashlight = playerTransform.GetComponentInChildren<FlashlightController>();
                if (playerFlashlight == null) playerFlashlight = FindFirstObjectByType<FlashlightController>();
                initialAnchor = playerTransform.position;
                rainSnappedToPlayer = true;
            }

            GameObject rainObj = new GameObject("[Forest_NightRain3D]");
            rainFollowRoot = rainObj.transform;
            rainObj.transform.position = initialAnchor + new Vector3(0f, 14f, 10f);
            rainObj.transform.rotation = Quaternion.identity;

            ParticleSystem ps = rainObj.AddComponent<ParticleSystem>();
            nearRainPS = ps;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.15f);
            main.startSpeed = 0f; // Velocidad controlada en espacio mundo para caer con inclinación real de viento
            main.startSize = new ParticleSystem.MinMaxCurve(0.038f, 0.068f);
            main.maxParticles = isMobile ? 260 : 340;
            main.startColor = new Color(0.78f, 0.87f, 0.97f, 0.38f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = isMobile ? 210f : 275f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 3.0f, 38f); // Cobertura horizontal real 38x38m (-9m atrás hasta +29m adelante)

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-2.2f, -1.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-20.5f, -16.0f);
            vel.z = new ParticleSystem.MinMaxCurve(-1.6f, -0.8f);

            var rend = rainObj.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = rainMat;
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.055f;
            rend.lengthScale = 4.4f;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            ps.Play();

            // 2. Textura multi-trazo para cortinas lejanas de lluvia (Capa 2 — solo ~30 partículas para todo el bosque lejano!)
            rainCurtainTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            rainCurtainTex.wrapMode = TextureWrapMode.Clamp;
            Color[] cPix = new Color[64 * 64];
            float[] streakX = new float[] { 0.14f, 0.26f, 0.37f, 0.50f, 0.62f, 0.74f, 0.85f };
            float[] streakPhase = new float[] { 0.1f, 0.55f, 0.25f, 0.70f, 0.35f, 0.85f, 0.45f };

            for (int y = 0; y < 64; y++)
            {
                float vy = y / 63f;
                float edgeY = Mathf.Sin(vy * Mathf.PI);
                for (int x = 0; x < 64; x++)
                {
                    float vx = x / 63f;
                    float edgeX = Mathf.Sin(vx * Mathf.PI);
                    float slantedX = vx + (vy - 0.5f) * 0.12f; // Leve inclinación igual al viento de la lluvia cercana

                    float sum = 0f;
                    for (int s = 0; s < streakX.Length; s++)
                    {
                        float d = Mathf.Abs(slantedX - streakX[s]);
                        float line = Mathf.Clamp01(1f - d / 0.032f);
                        float dash = 0.55f + 0.45f * Mathf.Sin((vy + streakPhase[s]) * Mathf.PI * 3f);
                        sum += line * line * dash;
                    }
                    // Fondo de bruma lluviosa muy tenue + trazos verticales suaves
                    float mist = 0.14f * edgeX * edgeY;
                    float alpha = Mathf.Clamp01((sum * 0.65f + mist) * edgeX * edgeY);
                    cPix[y * 64 + x] = new Color(0.70f, 0.80f, 0.92f, alpha);
                }
            }
            rainCurtainTex.SetPixels(cPix);
            rainCurtainTex.Apply();

            Material curtainMat = CreateTransparentParticleMat(pShader, rainCurtainTex, new Color(0.72f, 0.82f, 0.94f, 0.17f), 3045);

            // CAPA 2: Anillo lejano 360° (15 m a 29 m) — hace visible la lluvia cayendo entre los árboles distantes a costo casi cero en móvil
            GameObject distObj = new GameObject("[Forest_DistantRainSheets]");
            distantRainRoot = distObj.transform;
            distObj.transform.position = initialAnchor + new Vector3(0f, 13.5f, 0f);
            distObj.transform.rotation = Quaternion.identity;

            ParticleSystem dps = distObj.AddComponent<ParticleSystem>();
            distantRainPS = dps;
            dps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var dMain = dps.main;
            dMain.loop = true;
            dMain.prewarm = true;
            dMain.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.3f);
            dMain.startSpeed = 0f;
            dMain.startSize = new ParticleSystem.MinMaxCurve(6.5f, 9.5f);
            dMain.maxParticles = isMobile ? 28 : 38;
            dMain.startColor = new Color(0.74f, 0.84f, 0.95f, 0.22f);
            dMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var dEmit = dps.emission;
            dEmit.rateOverTime = isMobile ? 12f : 16f;

            var dShape = dps.shape;
            dShape.shapeType = ParticleSystemShapeType.Circle;
            dShape.rotation = new Vector3(-90f, 0f, 0f); // Disco horizontal en el cielo
            dShape.radius = 29f;
            dShape.radiusThickness = 0.48f; // Solo entre 15m y 29m de distancia (nunca encima de la cara)

            var dVel = dps.velocityOverLifetime;
            dVel.enabled = true;
            dVel.space = ParticleSystemSimulationSpace.World;
            dVel.x = new ParticleSystem.MinMaxCurve(-1.5f, -0.9f);
            dVel.y = new ParticleSystem.MinMaxCurve(-9.5f, -7.2f);
            dVel.z = new ParticleSystem.MinMaxCurve(-1.1f, -0.5f);

            var dCol = dps.colorOverLifetime;
            dCol.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.22f),
                    new GradientAlphaKey(0.85f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            dCol.color = grad;

            var dRend = distObj.GetComponent<ParticleSystemRenderer>();
            dRend.sharedMaterial = curtainMat;
            dRend.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            dRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dRend.receiveShadows = false;
            dps.Play();
        }

        private static Material CreateTransparentParticleMat(Shader shader, Texture2D tex, Color color, int queue)
        {
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            else mat.mainTexture = tex;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend"))   mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = queue;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            return mat;
        }

        private void BuildLightningBoltVisual()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material boltMat = new Material(unlit);
            boltMat.color = new Color(0.84f, 0.93f, 1f, 1f);
            if (boltMat.HasProperty("_BaseColor")) boltMat.SetColor("_BaseColor", new Color(0.84f, 0.93f, 1f, 1f));

            boltRoot = new GameObject("[Forest_SkyLightningBolt]");
            mainBoltLine = CreateBoltRenderer(boltRoot.transform, "MainBolt", 0.42f, 0.10f, boltMat);
            forkBoltLine = CreateBoltRenderer(boltRoot.transform, "ForkBolt", 0.24f, 0.05f, boltMat);
            boltRoot.SetActive(false);
        }

        private static LineRenderer CreateBoltRenderer(Transform parent, string name, float startW, float endW, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.startWidth = startW;
            lr.endWidth = endW;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = new Color(0.92f, 0.97f, 1f, 1f);
            lr.endColor = new Color(0.55f, 0.78f, 1f, 0.65f);
            return lr;
        }

        private void PositionSkyLightningBolt()
        {
            if (boltRoot == null || mainBoltLine == null || Camera.main == null) return;

            Transform cam = Camera.main.transform;
            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            // Colocar el rayo en el cielo lejano dentro del campo visual del jugador (entre los pinos)
            float angle = Random.Range(-32f, 32f);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * fwd;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 basePos = cam.position + dir * Random.Range(46f, 64f);
            lastBoltSkyDir = (new Vector3(basePos.x, 42f, basePos.z) - cam.position).normalized;

            int segs = 11;
            mainBoltLine.positionCount = segs;
            Vector3 top = new Vector3(basePos.x, 56f, basePos.z);
            Vector3 bot = new Vector3(basePos.x + side.x * Random.Range(-8f, 8f), 7f, basePos.z + side.z * Random.Range(-8f, 8f));
            Vector3 forkOrigin = top;

            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)(segs - 1);
                Vector3 pt = Vector3.Lerp(top, bot, t);
                if (i > 0 && i < segs - 1)
                {
                    pt += side * Random.Range(-3.6f, 3.6f) + dir * Random.Range(-1.8f, 1.8f);
                }
                mainBoltLine.SetPosition(i, pt);
                if (i == 4) forkOrigin = pt;
            }

            if (forkBoltLine != null)
            {
                int fSegs = 6;
                forkBoltLine.positionCount = fSegs;
                Vector3 fEnd = forkOrigin + side * (Random.value < 0.5f ? -10f : 10f) + Vector3.down * 18f;
                for (int i = 0; i < fSegs; i++)
                {
                    float t = i / (float)(fSegs - 1);
                    Vector3 pt = Vector3.Lerp(forkOrigin, fEnd, t);
                    if (i > 0 && i < fSegs - 1) pt += side * Random.Range(-2.0f, 2.0f);
                    forkBoltLine.SetPosition(i, pt);
                }
            }
        }

        private IEnumerator LightningFlashRoutine()
        {
            isLightningRunning = true;

            // Revelar fugazmente a El Velado durante el relámpago si está camuflado (escalofrío puro)
            bool revealVelado = elVelado != null && elVelado.CurrentState == ElVeladoAIController.VeladoState.Camouflaged && Random.value < Mathf.Lerp(0.45f, 0.80f, tensionFactor);
            if (revealVelado)
            {
                elVelado.RevealBrieflyDuringLightning(0.55f);
            }

            PositionSkyLightningBolt();

            Color flashSky = new Color(0.28f, 0.37f, 0.52f, 1f);
            Color flashLightCol = new Color(0.80f, 0.90f, 1.0f);

            // Pulso 1: rayo visible en el cielo + fogonazo frío fuerte
            if (boltRoot != null) boltRoot.SetActive(true);
            lightningLensFlash = 0.24f;
            ApplyLightningVisual(6.2f, flashLightCol, flashSky);
            yield return new WaitForSeconds(0.09f);

            if (boltRoot != null) boltRoot.SetActive(false);
            ApplyLightningVisual(baseMoonIntensity * 1.4f, baseMoonColor, baseFogColor);
            yield return new WaitForSeconds(0.07f);

            // Pulso 2: doble descarga más intensa con sombras largas de pinos
            if (boltRoot != null) boltRoot.SetActive(true);
            lightningLensFlash = 0.18f;
            ApplyLightningVisual(4.8f, flashLightCol, Color.Lerp(baseFogColor, flashSky, 0.85f));
            yield return new WaitForSeconds(0.13f);
            if (boltRoot != null) boltRoot.SetActive(false);

            // Decaimiento suave de vuelta a la oscuridad opresiva
            float t = 0f;
            while (t < 0.28f)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / 0.28f);
                ApplyLightningVisual(Mathf.Lerp(baseMoonIntensity, 4.4f, k * k), Color.Lerp(baseMoonColor, flashLightCol, k), Color.Lerp(baseFogColor, flashSky, k * 0.75f));
                yield return null;
            }
            ApplyLightningVisual(baseMoonIntensity, baseMoonColor, baseFogColor);

            // Trueno con retardo realista por distancia
            yield return new WaitForSeconds(Random.Range(0.28f, 0.80f));
            if (thunderSource != null && thunderClip != null)
            {
                thunderSource.pitch = Random.Range(0.86f, 1.06f);
                thunderSource.PlayOneShot(thunderClip, Mathf.Lerp(0.55f, 0.85f, tensionFactor));
                if (thunderClipOverride != null)
                    thunderDuckUntilTime = Time.time + Mathf.Min(thunderClip.length * 0.85f, 6.5f);
            }

            isLightningRunning = false;
        }

        private void ApplyLightningVisual(float intensity, Color lightCol, Color fogCol)
        {
            if (moonLight != null)
            {
                moonLight.intensity = intensity;
                moonLight.color = lightCol;
            }
            RenderSettings.fogColor = fogCol;
            if (Camera.main != null) Camera.main.backgroundColor = fogCol;

            // Iluminar las nubes de tormenta desde adentro con el foco del relámpago en el Skybox
            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_LightningFlash"))
            {
                float flash01 = Mathf.Clamp01((intensity - baseMoonIntensity) / 4.8f);
                sky.SetFloat("_LightningFlash", flash01);
                sky.SetVector("_LightningDir", new Vector4(lastBoltSkyDir.x, lastBoltSkyDir.y, lastBoltSkyDir.z, 0f));
                sky.SetColor("_HorizonFogColor", fogCol);
            }
        }

        // ─── 2. AUDIO 3D DETRÁS DE LOS HOMBROS ───────────────────────────────

        private void TriggerBehindShoulderScare()
        {
            if (spatialScareSource == null || Camera.main == null) return;

            Transform cam = Camera.main.transform;
            Vector3 flatBack = -cam.forward;
            flatBack.y = 0f;
            if (flatBack.sqrMagnitude < 0.01f) flatBack = Vector3.back;
            flatBack.Normalize();

            float sideAngle = (Random.value < 0.5f ? -1f : 1f) * Random.Range(28f, 68f);
            Vector3 dir = Quaternion.Euler(0f, sideAngle, 0f) * flatBack;
            float dist = Random.Range(3.4f, 5.8f);

            rearSoundWorldPos = playerTransform.position + dir * dist;
            rearSoundWorldPos.y = ForestEnvironmentBuilder.SampleTerrainHeight(rearSoundWorldPos.x, rearSoundWorldPos.z) + 0.6f;
            spatialScareAnchor.transform.position = rearSoundWorldPos;

            int roll = Random.Range(0, 3);
            if (roll == 0 && twigSnapClip != null)
            {
                playingRearFootsteps = false;
                spatialScareSource.pitch = Random.Range(0.85f, 1.15f);
                spatialScareSource.PlayOneShot(twigSnapClip, 0.85f);
            }
            else if (roll == 1 && leafStepsClip != null)
            {
                playingRearFootsteps = true;
                spatialScareSource.Stop();
                spatialScareSource.clip = leafStepsClip;
                spatialScareSource.pitch = Random.Range(0.88f, 1.06f);
                spatialScareSource.volume = 0.78f;
                spatialScareSource.Play();
            }
            else if (whisperClip != null)
            {
                playingRearFootsteps = false;
                spatialScareSource.pitch = Random.Range(0.75f, 1.0f);
                spatialScareSource.PlayOneShot(whisperClip, 0.52f);
            }
        }

        // ─── 3. ESPEJISMO / SILUETA FANTASMA ENTRE LOS ÁRBOLES ───────────────

        private void SpawnFogPhantom()
        {
            if (Camera.main == null) return;
            Transform cam = Camera.main.transform;
            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            // Aparecer ligeramente descentrada entre los pinos (12–18 m adelante)
            float angle = (Random.value < 0.5f ? -1f : 1f) * Random.Range(14f, 34f);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * fwd;
            Vector3 pos = playerTransform.position + dir * Random.Range(12.5f, 17.5f);
            pos.x = Mathf.Clamp(pos.x, -40f, 40f);
            pos.z = Mathf.Clamp(pos.z, -24f, 52f);
            pos.y = ForestEnvironmentBuilder.SampleTerrainHeight(pos.x, pos.z);

            GameObject root = new GameObject("[Forest_FogPhantom]");
            root.transform.position = pos;
            Vector3 lookDir = playerTransform.position - pos;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f) root.transform.rotation = Quaternion.LookRotation(lookDir);

            if (phantomShadowMat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                phantomShadowMat = new Material(urpLit);
                phantomShadowMat.color = new Color(0.014f, 0.016f, 0.020f, 1f);
                if (phantomShadowMat.HasProperty("_BaseColor")) phantomShadowMat.SetColor("_BaseColor", new Color(0.014f, 0.016f, 0.020f, 1f));
                if (phantomShadowMat.HasProperty("_Smoothness")) phantomShadowMat.SetFloat("_Smoothness", 0.06f);
            }

            if (elVelado != null && elVelado.realFormPrefab != null)
            {
                // Usar el prefab 3D real de El Velado (2.80m) como sombra inmóvil en la niebla (cero cápsulas primitivas!)
                GameObject model = Instantiate(elVelado.realFormPrefab, root.transform);
                model.name = "Velado_PhantomSilhouette";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = phantomShadowMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }

                Animator anim = model.GetComponentInChildren<Animator>(true);
                if (anim != null)
                {
                    anim.Play("Idle", 0, Random.Range(0.12f, 0.82f));
                    anim.Update(0f);
                    anim.speed = 0f;
                }
            }
            else
            {
                // Respaldo si aún no se asignó el prefab real de El Velado
                CreatePhantomLimb(root.transform, PrimitiveType.Capsule,  new Vector3(0f, 1.55f, 0f),    new Vector3(0.42f, 0.72f, 0.24f), phantomShadowMat);
                CreatePhantomLimb(root.transform, PrimitiveType.Sphere,   new Vector3(0f, 2.52f, 0.06f), new Vector3(0.24f, 0.36f, 0.26f), phantomShadowMat);
                CreatePhantomLimb(root.transform, PrimitiveType.Cylinder, new Vector3(-0.15f, 0.55f, 0f), new Vector3(0.11f, 0.58f, 0.11f), phantomShadowMat);
                CreatePhantomLimb(root.transform, PrimitiveType.Cylinder, new Vector3( 0.15f, 0.55f, 0f), new Vector3(0.11f, 0.58f, 0.11f), phantomShadowMat);
                CreatePhantomLimb(root.transform, PrimitiveType.Cylinder, new Vector3(-0.34f, 1.38f, 0.08f), new Vector3(0.08f, 0.62f, 0.08f), phantomShadowMat);
                CreatePhantomLimb(root.transform, PrimitiveType.Cylinder, new Vector3( 0.34f, 1.38f, 0.08f), new Vector3(0.08f, 0.62f, 0.08f), phantomShadowMat);
            }

            phantomObj = root;
            phantomDespawnTime = Time.time + Random.Range(7.5f, 12.0f);
        }

        private void UpdatePhantomSilhouette()
        {
            if (phantomObj == null) return;

            float dist = Vector3.Distance(playerTransform.position, phantomObj.transform.position);
            bool flashlightAimed = false;
            if (Camera.main != null && playerFlashlight != null && playerFlashlight.flashlightLight != null && playerFlashlight.flashlightLight.enabled)
            {
                Vector3 toPhantom = (phantomObj.transform.position + Vector3.up * 1.6f) - Camera.main.transform.position;
                if (toPhantom.magnitude < 22f && Vector3.Dot(Camera.main.transform.forward, toPhantom.normalized) > 0.92f)
                {
                    flashlightAimed = true;
                }
            }

            // Desaparece bruscamente con estática VHS y susurro si le apuntas la linterna o te acercas
            if (flashlightAimed || dist < 6.5f || Time.time >= phantomDespawnTime)
            {
                if (flashlightAimed || dist < 6.5f)
                {
                    phantomVhsFlash = 0.75f;
                    if (spatialScareSource != null && whisperClip != null)
                    {
                        spatialScareAnchor.transform.position = phantomObj.transform.position;
                        spatialScareSource.pitch = 0.68f;
                        spatialScareSource.PlayOneShot(whisperClip, 0.65f);
                    }
                }
                Destroy(phantomObj);
                phantomObj = null;
            }
        }

        private static void CreatePhantomLimb(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void OnGUI()
        {
            if (phantomVhsFlash <= 0.02f && lightningLensFlash <= 0.01f) return;
            if (HUDVisibility.ShouldHideGameplayHUD()) return;

            if (staticTex == null)
            {
                staticTex = new Texture2D(2, 2);
                for (int x = 0; x < 2; x++)
                    for (int y = 0; y < 2; y++)
                        staticTex.SetPixel(x, y, Color.white);
                staticTex.Apply();
            }

            Color prev = GUI.color;

            if (lightningLensFlash > 0.01f)
            {
                GUI.color = new Color(0.76f, 0.88f, 1f, lightningLensFlash);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), staticTex);
            }

            if (phantomVhsFlash > 0.02f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = Random.Range(0f, Screen.height);
                    float h = Random.Range(4f, 18f);
                    GUI.color = new Color(0.85f, 0.90f, 0.85f, phantomVhsFlash * 0.22f);
                    GUI.DrawTexture(new Rect(0f, y, Screen.width, h), staticTex);
                }
            }
            GUI.color = prev;
        }
    }
}
