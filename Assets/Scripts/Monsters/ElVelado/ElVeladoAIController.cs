using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Monsters.ElVelado
{
    /// <summary>
    /// IA principal de "El Velado" (Capítulo 4 - Bosque).
    /// Criatura camuflajista de ~2.8m inspirada en terror liminal / Backrooms / paranoia:
    /// - Se camufla como Árbol, Tronco, Roca o Maleza con imperfecciones sutiles.
    /// - Cambia de posición en silencio cuando el jugador NO lo observa.
    /// - Estudia al jugador y entra en caza si rompe sus reglas:
    ///   1) Elegir senderos trampa / zonas prohibidas
    ///   2) Observarlo fijamente demasiado tiempo
    ///   3) Hacer demasiado ruido corriendo cerca
    ///   4) Permanecer demasiado tiempo en el mismo lugar
    /// Totalmente preparada para intercambiar prefabs finales (Meshy/Tripo + Mixamo + Asset Store) desde el Inspector.
    /// </summary>
    public class ElVeladoAIController : MonoBehaviour
    {
        public static ElVeladoAIController Instance { get; private set; }

        public enum VeladoState
        {
            Camouflaged,
            Stalking,
            Transforming,
            Hunting,
            Stunned,
            Cooldown
        }

        public enum CamouflageForm
        {
            Tree,
            Stump,
            Rock,
            Vegetation
        }

        [Header("Estado Actual (Solo Lectura / Debug)")]
        [SerializeField] private VeladoState currentState = VeladoState.Camouflaged;
        [SerializeField] private CamouflageForm currentForm = CamouflageForm.Tree;
        public VeladoState CurrentState => currentState;
        public bool IsHunting => currentState == VeladoState.Hunting || currentState == VeladoState.Transforming || currentState == VeladoState.Stunned;
        public bool IsActivelyChasing => currentState == VeladoState.Hunting || currentState == VeladoState.Transforming;

        [Header("Modelos Intercambiables (Deja vacío para usar prototipo automático)")]
        [Tooltip("Prefab de El Velado en su forma real (~2.8m). Cuando tengas tu modelo con Mixamo, arrástralo aquí.")]
        public GameObject realFormPrefab;
        [Tooltip("Prefab de árbol para camuflaje (usa el mismo estilo de los árboles del bosque).")]
        public GameObject camoTreePrefab;
        [Tooltip("Prefab de tronco partido para camuflaje.")]
        public GameObject camoStumpPrefab;
        [Tooltip("Prefab de roca con musgo para camuflaje.")]
        public GameObject camoRockPrefab;
        [Tooltip("Prefab de arbusto/maleza oscura para camuflaje.")]
        public GameObject camoBushPrefab;

        [Header("Skin / Material Temporal (Mientras llega el modelo definitivo)")]
        [Tooltip("Textura de corteza real para la silueta temporal de El Velado (se asigna sola con Tools > Asignar Assets Reales).")]
        public Texture2D barkSkinTexture;

        [Header("Audio 3D (Opcional — usa fallbacks de Resources si están vacíos)")]
        public AudioClip[] woodCreakClips;
        public AudioClip transformClip;
        public AudioClip huntChaseClip;
        public AudioClip stalkWhisperClip;
        public AudioClip huntRoarClip;
        public AudioClip jumpscareShriekClip;

        [Header("Parámetros de Comportamiento")]
        public float realHeight = 2.8f;
        public float huntSpeed = 6.2f;
        public float stalkSpeed = 2.1f;
        public float catchDistance = 1.85f;
        public float huntDuration = 18.0f;
        public float repositionInterval = 9.0f;
        public float stareTriggerSeconds = 2.4f;
        public float campTriggerSeconds = 16.0f;

        [Header("Contraataque del Jugador (Linterna y Sigilo)")]
        [Tooltip("Segundos iluminando a El Velado durante una caza para deslumbrarlo.")]
        public float flashStunHoldSeconds = 0.95f;
        [Tooltip("Segundos que El Velado queda aturdido y retrocediendo.")]
        public float flashStunDuration = 3.2f;
        [Tooltip("Enfriamiento antes de poder volver a deslumbrarlo.")]
        public float flashStunCooldown = 7.0f;
        [Tooltip("Distancia máxima para deslumbrarlo con la linterna.")]
        public float flashStunRange = 17.5f;
        [Tooltip("Consumo extra de batería al provocar el destello de aturdimiento.")]
        public float flashStunBatteryCost = 6.0f;
        [Tooltip("Distancia a partir de la cual apagar la linterna y caminar despacio rompe su rastro más rápido.")]
        public float stealthBreakDistance = 12.0f;

        // Referencias internas
        private Transform playerTransform;
        private CharacterController playerCC;
        private PlayerHealth playerHealth;
        private FlashlightController playerFlashlight;
        private NavMeshAgent navAgent;
        private AudioSource sfxSource;
        private AudioSource loopSource;

        // Tensión progresiva (0..1 según avance de cruces) y distorsión VHS de paranoia
        private float tensionFactor = 0f;
        private float paranoiaVisualIntensity = 0f;
        private Texture2D vhsGlitchTex;

        // Raíces visuales
        private GameObject realFormRoot;
        private Animator realAnimator;
        private readonly Dictionary<CamouflageForm, GameObject> camoRoots = new Dictionary<CamouflageForm, GameObject>();

        // Puntos de camuflaje suministrados por el bosque actual
        private readonly List<Vector3> ambushPoints = new List<Vector3>();

        // Temporizadores de estados y reglas de paranoia
        private float stateTimer = 0f;
        private float nextRepositionTime = 0f;
        private float nextCreakTime = 0f;
        private float nextHuntRoarTime = 0f;
        private float nextDistantRoarTime = 0f;
        private float stareTimer = 0f;
        private float noiseMeter = 0f;
        private float campTimer = 0f;
        private float flashExposureTimer = 0f;
        private float nextStunAllowedTime = 0f;
        private float remainingHuntTime = 0f;
        private bool stunTipShown = false;
        private bool lostByStealth = false;
        private bool isJumpscareActive = false;
        private float jumpscareOverlayAlpha = 0f;
        private float lightningRevealUntil = 0f;
        private bool isFrozenMimicActive = false;
        private float nextMimicTwitchTime = 0f;
        private float mimicTwitchEndTime = 0f;
        private Quaternion frozenMimicBaseRot = Quaternion.identity;
        private Vector3 campAnchorPos;
        private Vector3 baseVisualScale = Vector3.one;
        private bool campWarningShown = false;

        // Materiales compartidos de prototipo
        private static Material protoBarkMat;
        private static Material protoMossMat;
        private static Material protoRockMat;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (playerFlashlight != null) playerFlashlight.isGlitchedByMonster = false;
            if (vhsGlitchTex != null) Destroy(vhsGlitchTex);
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Escalado de agresividad/paranoia conforme el jugador avanza en el bucle (0.0 a 1.0).
        /// </summary>
        public void SetTensionFactor(float factor)
        {
            tensionFactor = Mathf.Clamp01(factor);
        }

        private void Start()
        {
            ApplyDifficultyScaling();
            SetupAudio();
            SetupNavMeshAgent();
            BuildOrAttachVisuals();
            FindPlayer();

            if (playerTransform != null) campAnchorPos = playerTransform.position;
            EnterCamouflagedState(CamouflageForm.Tree, transform.position);
        }

        private void ApplyDifficultyScaling()
        {
            string diff = PlayerPrefs.GetString("SelectedDifficulty", "NORMAL");
            if (diff == "FACIL")
            {
                huntSpeed = 4.8f;
                huntDuration = 11.5f;
                catchDistance = 1.55f;
                stareTriggerSeconds = 3.2f;
                campTriggerSeconds = 22.0f;
                repositionInterval = 12.0f;
                flashStunDuration = 4.0f;
                flashStunCooldown = 5.5f;
            }
            else if (diff == "DIFICIL")
            {
                huntSpeed = 7.1f;
                huntDuration = 19.0f;
                catchDistance = 1.65f;
                stareTriggerSeconds = 1.9f;
                campTriggerSeconds = 12.5f;
                repositionInterval = 7.0f;
                flashStunDuration = 2.3f;
                flashStunCooldown = 8.5f;
            }
            else
            {
                huntSpeed = 5.7f;
                huntDuration = 15.0f;
                catchDistance = 1.60f;
                stareTriggerSeconds = 2.5f;
                campTriggerSeconds = 16.5f;
                repositionInterval = 9.5f;
                flashStunDuration = 3.2f;
                flashStunCooldown = 7.0f;
            }
        }

        private void SetupAudio()
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.spatialBlend = 1.0f;
            sfxSource.minDistance = 2.5f;
            sfxSource.maxDistance = 26f;
            sfxSource.rolloffMode = AudioRolloffMode.Logarithmic;
            sfxSource.playOnAwake = false;

            loopSource = gameObject.AddComponent<AudioSource>();
            loopSource.spatialBlend = 0.85f;
            loopSource.minDistance = 3f;
            loopSource.maxDistance = 28f;
            loopSource.loop = true;
            loopSource.playOnAwake = false;

            // Sonidos 100% reales o de respaldo si algún clip queda vacío en el Inspector
            if (transformClip == null) transformClip = SilentDecay.Forest.ForestAudioSynth.CreateVeladoTransform();
            if (huntChaseClip == null) huntChaseClip = Resources.Load<AudioClip>("Audio/Compartido/Latido") ?? SilentDecay.Forest.ForestAudioSynth.CreateVeladoHuntLoop();
            if (stalkWhisperClip == null) stalkWhisperClip = SilentDecay.Forest.ForestAudioSynth.CreateVeladoStalkWhisper();
            if (jumpscareShriekClip == null) jumpscareShriekClip = SilentDecay.Forest.ForestAudioSynth.CreateVeladoJumpscareShriek();

            if (woodCreakClips == null || woodCreakClips.Length == 0)
            {
                woodCreakClips = new AudioClip[]
                {
                    SilentDecay.Forest.ForestAudioSynth.CreateWoodCreak(0),
                    SilentDecay.Forest.ForestAudioSynth.CreateWoodCreak(1),
                    SilentDecay.Forest.ForestAudioSynth.CreateWoodCreak(2)
                };
            }
        }

        private void SetupNavMeshAgent()
        {
            navAgent = GetComponent<NavMeshAgent>();
            if (navAgent == null) navAgent = gameObject.AddComponent<NavMeshAgent>();
            navAgent.speed = huntSpeed;
            navAgent.angularSpeed = 360f;
            navAgent.acceleration = 14f;
            navAgent.radius = 0.45f;
            navAgent.height = realHeight;
            navAgent.stoppingDistance = 1.2f;
            navAgent.enabled = false; // Se activa dinámicamente solo si existe NavMesh válido
        }

        public void SetAmbushPoints(List<Vector3> points)
        {
            ambushPoints.Clear();
            if (points != null) ambushPoints.AddRange(points);
        }

        public void ResetForNewLoop(Vector3 preferredAmbushPos, CamouflageForm form, bool forceStalk = false)
        {
            stareTimer = 0f;
            noiseMeter = Mathf.Max(0f, noiseMeter * 0.4f);
            campTimer = 0f;
            flashExposureTimer = 0f;
            remainingHuntTime = 0f;
            lostByStealth = false;
            campWarningShown = false;
            if (playerTransform != null) campAnchorPos = playerTransform.position;

            StopHuntAudio();

            if (forceStalk)
            {
                WarpTo(preferredAmbushPos);
                EnterStalkingState();
            }
            else
            {
                EnterCamouflagedState(form, preferredAmbushPos);
            }
        }

        /// <summary>
        /// Llamado por ForestLoopGameLogic cuando el jugador elige un sendero trampa o entra en zona prohibida.
        /// </summary>
        public void TriggerHuntFromWrongPath(Vector3 ambushPos)
        {
            if (isJumpscareActive || currentState == VeladoState.Hunting || currentState == VeladoState.Transforming) return;

            WarpTo(ambushPos);
            FacePlayerInstant();
            BeginTransformation(fastTransition: true);
        }

        /// <summary>
        /// Caza final desesperada cuando se abre el Portón de Salida (6/6): obliga al jugador a correr,
        /// cegar a El Velado con la linterna o burlarlo antes de mantener [E] en el portón.
        /// </summary>
        public void TriggerClimaxExitHunt(Vector3 ambushPos)
        {
            if (isJumpscareActive) return;

            WarpTo(ambushPos);
            FacePlayerInstant();
            currentState = VeladoState.Transforming;
            stateTimer = 0.65f;
            DisableAgent();
            ShowVisual(showRealForm: true, form: currentForm);

            if (transformClip != null && sfxSource != null)
                sfxSource.PlayOneShot(transformClip, 0.95f);
            else
                PlayWoodCreak(1.0f);
            PlayVeladoRoar(0.96f, 0.90f, 1.02f);

            if (realAnimator != null)
                TrySetTrigger(realAnimator, "Transform");

            // Al terminar la transformación, mantener la presión de caza final extendida
            huntDuration = Mathf.Max(huntDuration, 26.0f);
        }

        /// <summary>
        /// Llamado por ForestHorrorDirector durante un relámpago: muestra fugazmente la silueta real de 2.8m
        /// mirando al jugador y la oculta de vuelta al volver la oscuridad.
        /// </summary>
        public void RevealBrieflyDuringLightning(float duration)
        {
            if (isJumpscareActive || currentState != VeladoState.Camouflaged) return;
            lightningRevealUntil = Time.time + duration;
            ShowVisual(showRealForm: true, form: currentForm);
            FacePlayerInstant();
        }

        private void FindPlayer()
        {
            if (playerTransform != null) return;

            CharacterController cc = FindFirstObjectByType<CharacterController>();
            if (cc != null)
            {
                playerTransform = cc.transform;
                playerCC = cc;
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

            if (playerTransform != null)
            {
                playerHealth = playerTransform.GetComponentInChildren<PlayerHealth>();
                if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
                playerFlashlight = playerTransform.GetComponentInChildren<FlashlightController>();
                if (playerFlashlight == null) playerFlashlight = FindFirstObjectByType<FlashlightController>();
            }
        }

        private void Update()
        {
            if (isJumpscareActive) return;
            if (Time.timeScale == 0f || HUDVisibility.ShouldHideGameplayHUD()) return;

            if (playerTransform == null)
            {
                FindPlayer();
                if (playerTransform == null) return;
            }

            if (playerHealth != null && playerHealth.IsDead)
            {
                StopHuntAudio();
                if (playerFlashlight != null) playerFlashlight.isGlitchedByMonster = false;
                paranoiaVisualIntensity = 0f;
                return;
            }

            UpdateRuleParanoia();
            UpdateParanoiaAtmosphere();

            switch (currentState)
            {
                case VeladoState.Camouflaged:
                    TickCamouflaged();
                    break;
                case VeladoState.Stalking:
                    TickStalking();
                    break;
                case VeladoState.Transforming:
                    TickTransforming();
                    break;
                case VeladoState.Hunting:
                    TickHunting();
                    break;
                case VeladoState.Stunned:
                    TickStunned();
                    break;
                case VeladoState.Cooldown:
                    TickCooldown();
                    break;
            }
        }

        // ─── REGLAS DE PARANOIA DEL VELADO ────────────────────────────────────

        private void UpdateRuleParanoia()
        {
            if (currentState == VeladoState.Hunting || currentState == VeladoState.Transforming || currentState == VeladoState.Stunned || currentState == VeladoState.Cooldown)
                return;

            float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);

            // Regla 1: No permanecer demasiado tiempo en el mismo lugar
            float movedFromAnchor = Vector3.Distance(
                new Vector3(playerTransform.position.x, 0f, playerTransform.position.z),
                new Vector3(campAnchorPos.x, 0f, campAnchorPos.z)
            );
            if (movedFromAnchor > 3.2f)
            {
                campAnchorPos = playerTransform.position;
                campTimer = 0f;
                campWarningShown = false;
            }
            else
            {
                campTimer += Time.deltaTime;
                if (!campWarningShown && campTimer >= campTriggerSeconds * 0.65f)
                {
                    campWarningShown = true;
                    PlayerMonologueManager.ShowLocalized("monologue_forest_dont_stay", 3.8f);
                    PlayWoodCreak(0.75f);
                }

                if (campTimer >= campTriggerSeconds)
                {
                    campTimer = 0f;
                    // Si el jugador se queda quieto demasiado rato, El Velado se reposiciona cerca o despierta
                    if (!TryRelocateOutOfSight(preferCloseToPlayer: true))
                    {
                        BeginTransformation(fastTransition: false);
                    }
                    else
                    {
                        EnterStalkingState();
                    }
                    return;
                }
            }

            // Regla 2: Ruido excesivo (correr sin freno cerca de El Velado lo despierta en 1.1–1.6s; caminar normal es silencioso)
            float horizontalSpeed = 0f;
            if (playerCC != null)
            {
                Vector3 v = playerCC.velocity;
                horizontalSpeed = new Vector2(v.x, v.z).magnitude;
            }
            if (horizontalSpeed > 5.8f && distToPlayer < 22f)
            {
                float gain = Mathf.Lerp(0.62f, 0.95f, tensionFactor);
                noiseMeter += Time.deltaTime * gain;
                if (noiseMeter >= 1.0f)
                {
                    noiseMeter = 0f;
                    PlayerMonologueManager.ShowLocalized("monologue_forest_heard_you", 3.5f);
                    BeginTransformation(fastTransition: true);
                    return;
                }
            }
            else
            {
                noiseMeter = Mathf.Max(0f, noiseMeter - Time.deltaTime * 0.22f);
            }

            // Regla 3: Observarlo fijamente demasiado tiempo (en forma real o camuflada cercana)
            bool lookingAtVelado = IsPlayerStaringDirectly(16f);
            if (lookingAtVelado && (currentState == VeladoState.Stalking || distToPlayer < 12f))
            {
                stareTimer += Time.deltaTime;
                if (stareTimer >= stareTriggerSeconds)
                {
                    stareTimer = 0f;
                    BeginTransformation(fastTransition: false);
                }
            }
            else
            {
                stareTimer = Mathf.Max(0f, stareTimer - Time.deltaTime * 0.6f);
            }
        }

        // ─── ESTADOS ──────────────────────────────────────────────────────────

        /// <summary>
        /// Elige una forma de camuflaje ponderada (40% Estatua Mimética congelada si no hay tocón 3D,
        /// 25% Pino seco real, 20% Roca real, 15% Pino joven real).
        /// </summary>
        public CamouflageForm PickRandomCamoForm()
        {
            float r = Random.value;
            if (r < 0.40f) return CamouflageForm.Stump;      // Modo Estatua Mimética si camoStumpPrefab == null
            if (r < 0.65f) return CamouflageForm.Tree;
            if (r < 0.85f) return CamouflageForm.Rock;
            return CamouflageForm.Vegetation;
        }

        private bool ShouldUseFrozenMimic(CamouflageForm form)
        {
            return form == CamouflageForm.Stump && camoStumpPrefab == null && realFormRoot != null;
        }

        private void RestoreRealAnimatorPose()
        {
            isFrozenMimicActive = false;
            if (realAnimator != null) realAnimator.speed = 1f;
            if (realFormRoot != null)
            {
                realFormRoot.transform.localPosition = Vector3.zero;
                realFormRoot.transform.localRotation = Quaternion.identity;
                realFormRoot.transform.localScale = Vector3.one;
            }
        }

        private void EnterCamouflagedState(CamouflageForm form, Vector3 pos)
        {
            currentState = VeladoState.Camouflaged;
            currentForm = form;
            stateTimer = 0f;
            nextRepositionTime = Time.time + Random.Range(repositionInterval * 0.8f, repositionInterval * 1.35f);
            nextCreakTime = Time.time + Random.Range(4f, 8f);

            DisableAgent();
            WarpTo(pos);

            // En modo Estatua Mimética, girar inicialmente un poco de lado para engañar al ojo como un tronco muerto
            if (ShouldUseFrozenMimic(form) && playerTransform != null)
            {
                FacePlayerInstant();
                float sideOffset = (Random.value < 0.5f ? -1f : 1f) * Random.Range(35f, 75f);
                transform.Rotate(0f, sideOffset, 0f);
            }

            ShowVisual(showRealForm: false, form: form);
            baseVisualScale = GetActiveVisualRoot() != null ? GetActiveVisualRoot().transform.localScale : Vector3.one;
        }

        private void TickCamouflaged()
        {
            // Restaurar camuflaje automáticamente cuando termina el destello de relámpago
            if (lightningRevealUntil > 0f && Time.time >= lightningRevealUntil)
            {
                lightningRevealUntil = 0f;
                ShowVisual(showRealForm: false, form: currentForm);
            }

            float dist = Vector3.Distance(transform.position, playerTransform.position);

            if (isFrozenMimicActive && realFormRoot != null)
            {
                // ESTATUA MIMÉTICA: totalmente inmóvil a lo lejos, pero al alumbrarlo o acercarte (<12m)
                // sufre espasmos secos de madera y gira de golpe poco a poco hacia ti
                bool spotlighted = IsInPlayerView() && playerFlashlight != null &&
                                   playerFlashlight.flashlightLight != null && playerFlashlight.flashlightLight.enabled &&
                                   dist < 18f;

                if (mimicTwitchEndTime > 0f && Time.time >= mimicTwitchEndTime)
                {
                    mimicTwitchEndTime = 0f;
                    if (realAnimator != null) realAnimator.speed = 0f;
                    realFormRoot.transform.localRotation = frozenMimicBaseRot;
                }

                if ((spotlighted || dist < 11f) && Time.time >= nextMimicTwitchTime)
                {
                    nextMimicTwitchTime = Time.time + (spotlighted ? Random.Range(0.45f, 0.95f) : Random.Range(1.4f, 2.6f));
                    mimicTwitchEndTime = Time.time + 0.08f;

                    // Espasmo brusco tipo frame congelado + crujido seco de hueso/madera
                    if (realAnimator != null) realAnimator.speed = 2.4f;
                    realFormRoot.transform.localRotation = frozenMimicBaseRot * Quaternion.Euler(
                        Random.Range(-4f, 5f),
                        Random.Range(-9f, 9f),
                        Random.Range(-6f, 6f)
                    );

                    // Poco a poco gira a mirarte en saltos inquietantes si sigues alumbrándolo
                    if (spotlighted)
                    {
                        FacePlayerSmooth(14f);
                        if (Random.value < 0.65f) PlayWoodCreak(0.55f);
                    }
                }
            }
            else
            {
                // Imperfección sutil del camuflaje de árbol/roca: respiración antinatural apenas perceptible al acercarse
                GameObject root = GetActiveVisualRoot();
                if (root != null && root != realFormRoot && dist < 14f)
                {
                    float breath = 1f + Mathf.Sin(Time.time * 1.9f) * 0.018f;
                    root.transform.localScale = new Vector3(
                        baseVisualScale.x * (2f - breath),
                        baseVisualScale.y * breath,
                        baseVisualScale.z * (2f - breath)
                    );
                }
            }

            // Crujidos bajos de madera o raíces moviéndose cuando el jugador está cerca
            if (dist < 10.5f && Time.time >= nextCreakTime)
            {
                nextCreakTime = Time.time + Random.Range(4.5f, 8.5f);
                PlayWoodCreak(0.6f);
            }

            // Rugido lejano grave en la niebla (tensión constante en el bosque aunque aún no te persiga)
            TryPlayDistantTensionRoar(dist);

            // Si el jugador se pega demasiado al camuflaje (< 2.6m), despierta de golpe
            if (dist < 2.6f)
            {
                BeginTransformation(fastTransition: true);
                return;
            }

            // Reposicionarse en silencio cuando el jugador NO lo observa
            if (Time.time >= nextRepositionTime && !IsInPlayerView())
            {
                nextRepositionTime = Time.time + Random.Range(repositionInterval * 0.85f, repositionInterval * 1.4f);
                if (TryRelocateOutOfSight(preferCloseToPlayer: false))
                {
                    // Probabilidad de aparecer acechando escala de 25% al inicio hasta 55% en los últimos cruces
                    float stalkChance = Mathf.Lerp(0.25f, 0.55f, tensionFactor);
                    if (Random.value < stalkChance)
                    {
                        EnterStalkingState();
                    }
                    else
                    {
                        CamouflageForm nextForm = PickRandomCamoForm();
                        EnterCamouflagedState(nextForm, transform.position);
                    }
                }
            }
        }

        private void EnterStalkingState()
        {
            currentState = VeladoState.Stalking;
            stateTimer = 0f;
            DisableAgent();
            ShowVisual(showRealForm: true, form: currentForm);
            FacePlayerInstant();

            if (stalkWhisperClip != null && sfxSource != null)
            {
                sfxSource.PlayOneShot(stalkWhisperClip, 0.55f);
            }
        }

        private void TickStalking()
        {
            stateTimer += Time.deltaTime;
            FacePlayerSmooth(2.5f);

            // Balanceo procedural solo si no hay Animator esquelético real
            if (realAnimator == null && realFormRoot != null)
            {
                float sway = Mathf.Sin(Time.time * 1.35f) * 3.5f;
                realFormRoot.transform.localRotation = Quaternion.Euler(0f, 0f, sway);
            }

            float dist = Vector3.Distance(transform.position, playerTransform.position);

            // Rugido lejano tenso mientras acecha entre los pinos
            TryPlayDistantTensionRoar(dist);

            // Si el jugador se acerca demasiado a la silueta, ataca
            if (dist < 4.5f)
            {
                BeginTransformation(fastTransition: true);
                return;
            }

            // Si no lo observan y pasó el tiempo de observación, vuelve a esconderse/reposicionarse
            if (stateTimer > 8.5f && !IsInPlayerView())
            {
                CamouflageForm nextForm = PickRandomCamoForm();
                Vector3 nextPos = PickHiddenAmbushPoint(preferClose: false);
                EnterCamouflagedState(nextForm, nextPos);
            }
        }

        private void BeginTransformation(bool fastTransition)
        {
            currentState = VeladoState.Transforming;
            stateTimer = fastTransition ? 0.75f : 1.45f;
            DisableAgent();
            ShowVisual(showRealForm: true, form: currentForm);
            FacePlayerInstant();

            if (transformClip != null && sfxSource != null)
                sfxSource.PlayOneShot(transformClip, 0.9f);
            else
                PlayWoodCreak(1.0f);

            if (realAnimator != null)
            {
                TrySetTrigger(realAnimator, "Transform");
            }
        }

        private void TickTransforming()
        {
            stateTimer -= Time.deltaTime;
            FacePlayerSmooth(8f);

            // Vibración tensa de corteza al revelar su forma real
            if (realFormRoot != null)
            {
                float shake = Mathf.Sin(Time.time * 38f) * 0.045f;
                realFormRoot.transform.localPosition = new Vector3(shake, 0f, -shake * 0.5f);
            }

            if (stateTimer <= 0f)
            {
                if (realFormRoot != null)
                {
                    realFormRoot.transform.localPosition = Vector3.zero;
                    realFormRoot.transform.localRotation = Quaternion.identity;
                }
                EnterHuntingState();
            }
        }

        private void EnterHuntingState(float customDuration = -1f)
        {
            currentState = VeladoState.Hunting;
            stateTimer = customDuration > 0.5f ? customDuration : huntDuration;
            flashExposureTimer = 0f;
            lostByStealth = false;
            ShowVisual(showRealForm: true, form: currentForm);

            // Activar NavMeshAgent solo si existe NavMesh bajo el monstruo
            if (navAgent != null)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(transform.position, out hit, 2.5f, NavMesh.AllAreas))
                {
                    transform.position = hit.position;
                    navAgent.enabled = true;
                    navAgent.speed = huntSpeed;
                }
                else
                {
                    navAgent.enabled = false;
                }
            }

            if (realAnimator != null)
            {
                TrySetBool(realAnimator, "IsHunting", true);
                TrySetFloat(realAnimator, "Speed", huntSpeed);
            }

            if (huntChaseClip != null && loopSource != null)
            {
                loopSource.clip = huntChaseClip;
                loopSource.spatialBlend = 0.25f; // Latido opresivo cercano al oído durante la persecución
                loopSource.pitch = 1.18f;
                loopSource.volume = 0.72f;
                loopSource.Play();
            }

            // Rugido visceral al iniciar la caza + programar rugidos periódicos durante la persecución
            PlayVeladoRoar(0.95f, 0.92f, 1.05f);
            nextHuntRoarTime = Time.time + Random.Range(4.5f, 7.2f);
        }

        private void TickHunting()
        {
            stateTimer -= Time.deltaTime;

            Vector3 toPlayer = playerTransform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (dist <= catchDistance)
            {
                StartCoroutine(VeladoJumpscareRoutine());
                return;
            }

            // Rugidos 3D periódicos durante la persecución para sentir cuán cerca viene detrás de ti
            if (Time.time >= nextHuntRoarTime)
            {
                nextHuntRoarTime = Time.time + Random.Range(4.8f, 7.8f);
                PlayVeladoRoar(0.88f, 0.86f, 1.04f);
            }

            // ─── CONTRAATAQUE 1: DESLUMBRAR CON LINTERNA EN CAZA ───
            bool flashlightOn = IsPlayerFlashlightOn();
            if (flashlightOn && Time.time >= nextStunAllowedTime && IsPlayerAimingAtVelado(flashStunRange, 0.86f))
            {
                flashExposureTimer += Time.deltaTime;
                if (flashExposureTimer >= flashStunHoldSeconds)
                {
                    flashExposureTimer = 0f;
                    if (playerFlashlight != null && playerFlashlight.useBattery)
                    {
                        playerFlashlight.currentBattery = Mathf.Max(0f, playerFlashlight.currentBattery - flashStunBatteryCost);
                    }
                    remainingHuntTime = Mathf.Max(4.5f, stateTimer - 1.5f);
                    EnterStunnedState();
                    return;
                }
            }
            else
            {
                flashExposureTimer = Mathf.Max(0f, flashExposureTimer - Time.deltaTime * 1.4f);
            }

            // ─── CONTRAATAQUE 2: SIGILO (APAGAR LINTERNA LEJOS Y NO CORRER) ───
            float playerHorizSpeed = 0f;
            if (playerCC != null)
            {
                Vector3 pv = playerCC.velocity;
                playerHorizSpeed = new Vector2(pv.x, pv.z).magnitude;
            }
            bool stealthHiding = !flashlightOn && dist >= stealthBreakDistance && playerHorizSpeed < 5.2f;
            if (stealthHiding)
            {
                stateTimer -= Time.deltaTime * 1.6f; // Drena 2.6x más rápido el rastro
                lostByStealth = true;
            }

            float activeSpeed = stealthHiding ? huntSpeed * 0.78f : huntSpeed;

            // Movimiento de persecución (NavMesh si está horneado, o persecución fluida directa como respaldo)
            if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
            {
                navAgent.speed = activeSpeed;
                navAgent.SetDestination(playerTransform.position);
            }
            else
            {
                Vector3 dir = toPlayer.normalized;
                // Evitar árboles frontalmente con un desvío sencillo
                if (Physics.Raycast(transform.position + Vector3.up * 1.2f, dir, 1.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    dir = Quaternion.Euler(0f, 38f, 0f) * dir;
                }
                transform.position += dir * (activeSpeed * Time.deltaTime);
                Vector3 p = transform.position;
                p.y = SilentDecay.Forest.ForestEnvironmentBuilder.SampleTerrainHeight(p.x, p.z);
                transform.position = p;
                FacePlayerSmooth(10f);
            }

            // Animación sutil de zancada si está usando la silueta prototipo sin Animator
            if (realAnimator == null && realFormRoot != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(Time.time * 9.5f)) * 0.14f;
                float tilt = Mathf.Sin(Time.time * 9.5f) * 4.5f;
                realFormRoot.transform.localPosition = new Vector3(0f, bob, 0f);
                realFormRoot.transform.localRotation = Quaternion.Euler(8f, 0f, tilt);
            }

            // Fin de caza si el jugador sobrevive, rompe el rastro en la oscuridad o se aleja en la niebla
            if (stateTimer <= 0f || dist > 42f)
            {
                if (lostByStealth)
                {
                    PlayerMonologueManager.ShowLocalized("monologue_forest_velado_lost", 3.8f);
                }
                EnterCooldownState();
            }
        }

        private void EnterStunnedState()
        {
            currentState = VeladoState.Stunned;
            stateTimer = flashStunDuration;
            nextStunAllowedTime = Time.time + flashStunDuration + flashStunCooldown;
            DisableAgent();
            StopHuntAudio();
            FacePlayerInstant();

            if (realAnimator != null)
            {
                TrySetBool(realAnimator, "IsHunting", false);
                TrySetFloat(realAnimator, "Speed", 0f);
                TrySetTrigger(realAnimator, "Transform"); // Dispara Zombie Scream / retroceso
            }

            if (huntRoarClip != null)
                PlayVeladoRoar(0.95f, 1.14f, 1.24f); // Rugido agudo de dolor/aturdimiento por la linterna
            else if (transformClip != null && sfxSource != null)
                sfxSource.PlayOneShot(transformClip, 1.0f);
            else
                PlayWoodCreak(1.0f);

            if (!stunTipShown)
            {
                stunTipShown = true;
                PlayerMonologueManager.ShowLocalized("monologue_forest_velado_stunned", 3.6f);
            }
        }

        private void TickStunned()
        {
            stateTimer -= Time.deltaTime;
            FacePlayerSmooth(3f);

            // Retroceso tenso al recibir el destello de la linterna
            if (realFormRoot != null)
            {
                float shake = Mathf.Sin(Time.time * 42f) * 0.055f;
                realFormRoot.transform.localPosition = new Vector3(shake, 0f, -shake * 0.4f);
            }

            if (stateTimer <= 0f)
            {
                if (realFormRoot != null)
                {
                    realFormRoot.transform.localPosition = Vector3.zero;
                    realFormRoot.transform.localRotation = Quaternion.identity;
                }

                // Si el jugador logró alejarse lo suficiente mientras estaba aturdido, abandona la caza
                float dist = playerTransform != null ? Vector3.Distance(transform.position, playerTransform.position) : 0f;
                if (dist > 24f)
                {
                    EnterCooldownState();
                }
                else
                {
                    EnterHuntingState(remainingHuntTime);
                }
            }
        }

        private IEnumerator VeladoJumpscareRoutine()
        {
            if (isJumpscareActive) yield break;
            isJumpscareActive = true;
            RestoreRealAnimatorPose();
            DisableAgent();
            StopHuntAudio();

            var fpc = playerTransform != null ? playerTransform.GetComponentInChildren<StarterAssets.FirstPersonController>(true) : null;
            if (fpc != null) fpc.enabled = false;

            Camera cam = Camera.main;
            Quaternion originalCamRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            GameObject scareLightObj = null;
            Light scareLight = null;

            if (cam != null)
            {
                // Colocar a El Velado justo frente a la cámara mirándote de arriba abajo
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();

                Vector3 frontPos = cam.transform.position + fwd * 1.25f;
                frontPos.y = SilentDecay.Forest.ForestEnvironmentBuilder.SampleTerrainHeight(frontPos.x, frontPos.z);
                transform.position = frontPos;
                ShowVisual(showRealForm: true, form: currentForm);
                FacePlayerInstant();

                // Foco frío parpadeante iluminando su rostro de corteza a quemarropa
                scareLightObj = new GameObject("Velado_JumpscareLight");
                scareLightObj.transform.position = cam.transform.position + fwd * 0.35f;
                scareLight = scareLightObj.AddComponent<Light>();
                scareLight.type = LightType.Point;
                scareLight.range = 4.5f;
                scareLight.intensity = 6.5f;
                scareLight.color = new Color(0.92f, 0.96f, 1f);
                scareLight.shadows = LightShadows.None;
            }

            if (realAnimator != null)
            {
                TrySetBool(realAnimator, "IsHunting", false);
                TrySetTrigger(realAnimator, "Transform"); // Zombie Scream directo a la cámara
            }

            if (jumpscareShriekClip != null)
            {
                // Reproducir Velado_Jumpscare.ogg en 2D limpio al volumen máximo (sin atenuación 3D ni doble susto)
                GameObject jsAudioObj = new GameObject("Velado_JumpscareAudio");
                AudioSource jsSrc = jsAudioObj.AddComponent<AudioSource>();
                jsSrc.clip = jumpscareShriekClip;
                jsSrc.spatialBlend = 0f;
                jsSrc.volume = 1.0f;
                jsSrc.ignoreListenerVolume = true;
                jsSrc.Play();
                Destroy(jsAudioObj, jumpscareShriekClip.length + 0.25f);
            }

            float elapsed = 0f;
            float duration = 1.05f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float prog = elapsed / duration;
                jumpscareOverlayAlpha = Mathf.Sin(prog * Mathf.PI);
                paranoiaVisualIntensity = 1.0f;

                if (cam != null)
                {
                    Vector3 faceTarget = transform.position + Vector3.up * 2.15f;
                    Quaternion look = Quaternion.LookRotation((faceTarget - cam.transform.position).normalized);
                    float shake = (1f - prog * 0.4f) * 5.2f;
                    Quaternion jitter = Quaternion.Euler(Random.Range(-shake, shake), Random.Range(-shake, shake), Random.Range(-shake * 0.7f, shake * 0.7f));
                    cam.transform.rotation = look * jitter;
                }

                if (scareLight != null)
                {
                    scareLight.intensity = (Mathf.FloorToInt(elapsed * 26f) % 2 == 0) ? 7.5f : 1.2f;
                }

                yield return null;
            }

            if (scareLightObj != null) Destroy(scareLightObj);
            jumpscareOverlayAlpha = 0f;
            paranoiaVisualIntensity = 0f;
            if (fpc != null) fpc.enabled = true;

            isJumpscareActive = false;
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(9999f);
            }
            EnterCooldownState();
        }

        private void EnterCooldownState()
        {
            currentState = VeladoState.Cooldown;
            stateTimer = 5.5f;
            DisableAgent();
            StopHuntAudio();

            if (realAnimator != null)
            {
                TrySetBool(realAnimator, "IsHunting", false);
                TrySetFloat(realAnimator, "Speed", 0f);
            }
            if (realFormRoot != null)
            {
                realFormRoot.transform.localPosition = Vector3.zero;
                realFormRoot.transform.localRotation = Quaternion.identity;
            }

            HideAllVisuals();
        }

        private void TickCooldown()
        {
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f)
            {
                CamouflageForm nextForm = (CamouflageForm)Random.Range(0, 4);
                Vector3 nextPos = PickHiddenAmbushPoint(preferClose: false);
                EnterCamouflagedState(nextForm, nextPos);
            }
        }

        // ─── UTILIDADES DE VISIBILIDAD Y POSICIONAMIENTO ──────────────────────

        private bool IsInPlayerView()
        {
            Camera cam = Camera.main;
            if (cam == null) return false;

            Vector3 targetPoint = transform.position + Vector3.up * 1.5f;
            Vector3 vp = cam.WorldToViewportPoint(targetPoint);
            if (vp.z <= 0f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f)
                return false;

            float dist = Vector3.Distance(cam.transform.position, targetPoint);
            return dist < 24f;
        }

        private bool IsPlayerFlashlightOn()
        {
            return playerFlashlight != null
                && playerFlashlight.flashlightLight != null
                && playerFlashlight.flashlightLight.enabled
                && playerFlashlight.currentBattery > 0.5f;
        }

        private bool IsPlayerStaringDirectly(float maxRange)
        {
            return IsPlayerAimingAtVelado(maxRange, 0.91f);
        }

        private bool IsPlayerAimingAtVelado(float maxRange, float minDot)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;

            Vector3 targetPoint = transform.position + Vector3.up * 1.55f;
            Vector3 toTarget = targetPoint - cam.transform.position;
            float dist = toTarget.magnitude;
            if (dist > maxRange || dist < 0.5f) return false;

            float dot = Vector3.Dot(cam.transform.forward, toTarget / dist);
            return dot > minDot;
        }

        private bool TryRelocateOutOfSight(bool preferCloseToPlayer)
        {
            Vector3 candidate = PickHiddenAmbushPoint(preferCloseToPlayer);
            if ((candidate - transform.position).sqrMagnitude < 4f) return false;

            WarpTo(candidate);
            PlayWoodCreak(0.45f);
            return true;
        }

        private Vector3 PickHiddenAmbushPoint(bool preferClose)
        {
            Camera cam = Camera.main;
            Vector3 pPos = playerTransform != null ? playerTransform.position : transform.position;
            Vector3 best = transform.position;
            float bestScore = float.MaxValue;

            if (ambushPoints.Count > 0)
            {
                for (int i = 0; i < ambushPoints.Count; i++)
                {
                    Vector3 pt = ambushPoints[i];
                    float d = Vector3.Distance(pt, pPos);
                    if (d < 6.5f || d > 24f) continue;

                    // Evitar aparecer justo en el centro de la cámara del jugador
                    if (cam != null)
                    {
                        Vector3 vp = cam.WorldToViewportPoint(pt + Vector3.up * 1.4f);
                        if (vp.z > 0f && vp.x > 0.1f && vp.x < 0.9f && vp.y > 0.1f && vp.y < 0.9f)
                            continue;
                    }

                    float ideal = preferClose ? 8.5f : 14.0f;
                    float score = Mathf.Abs(d - ideal) + Random.Range(0f, 3.5f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = pt;
                    }
                }
            }
            else if (cam != null)
            {
                // Respaldo detrás del jugador si no se definieron puntos de emboscada
                Vector3 backDir = -cam.transform.forward;
                backDir.y = 0f;
                if (backDir.sqrMagnitude < 0.01f) backDir = Vector3.back;
                best = pPos + backDir.normalized * (preferClose ? 8.5f : 13.5f);
                best.y = pPos.y;
            }

            return best;
        }

        private void WarpTo(Vector3 pos)
        {
            if (navAgent != null && navAgent.enabled) navAgent.enabled = false;
            pos.y = SilentDecay.Forest.ForestEnvironmentBuilder.SampleTerrainHeight(pos.x, pos.z);
            transform.position = pos;
        }

        private void DisableAgent()
        {
            if (navAgent != null && navAgent.enabled) navAgent.enabled = false;
        }

        private void FacePlayerInstant()
        {
            if (playerTransform == null) return;
            Vector3 dir = playerTransform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir);
        }

        private void FacePlayerSmooth(float speed)
        {
            if (playerTransform == null) return;
            Vector3 dir = playerTransform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * speed);
        }

        private void PlayVeladoRoar(float volume, float minPitch, float maxPitch)
        {
            if (huntRoarClip == null || sfxSource == null) return;
            sfxSource.pitch = Random.Range(minPitch, maxPitch);
            sfxSource.PlayOneShot(huntRoarClip, volume);
        }

        private void TryPlayDistantTensionRoar(float distToPlayer)
        {
            if (huntRoarClip == null || sfxSource == null) return;
            if (nextDistantRoarTime <= 0f)
            {
                // Primer rugido lejano a los 12-20s para meter tensión desde el principio del nivel
                nextDistantRoarTime = Time.time + Random.Range(12f, 20f);
                return;
            }
            if (Time.time >= nextDistantRoarTime && distToPlayer >= 8.5f)
            {
                float scale = Mathf.Lerp(1.1f, 0.65f, tensionFactor);
                nextDistantRoarTime = Time.time + Random.Range(20f, 34f) * scale;
                PlayVeladoRoar(Mathf.Lerp(0.48f, 0.70f, tensionFactor), 0.72f, 0.84f);
            }
        }

        private void PlayWoodCreak(float volume)
        {
            if (sfxSource == null) return;
            if (woodCreakClips != null && woodCreakClips.Length > 0)
            {
                AudioClip c = woodCreakClips[Random.Range(0, woodCreakClips.Length)];
                if (c != null)
                {
                    sfxSource.pitch = Random.Range(0.62f, 0.86f);
                    sfxSource.PlayOneShot(c, volume);
                    return;
                }
            }

            AudioClip fallback = Resources.Load<AudioClip>("Audio/Compartido/Interruptor");
            if (fallback != null)
            {
                sfxSource.pitch = 0.55f;
                sfxSource.PlayOneShot(fallback, volume * 0.35f);
            }
        }

        private void StopHuntAudio()
        {
            if (loopSource != null && loopSource.isPlaying) loopSource.Stop();
        }

        // ─── PARANOIA ACTIVA: PARPADEO DE LINTERNA + ESTÁTICA VHS ─────────────

        private void UpdateParanoiaAtmosphere()
        {
            float dist = Vector3.Distance(transform.position, playerTransform.position);

            // 1. Parpadeo sutil de linterna (pausado cuando el jugador lo está deslumbrando activamente)
            bool activelyStunning = currentState == VeladoState.Hunting && flashExposureTimer > 0.08f;
            bool triggerGlitch = !activelyStunning && (
                currentState == VeladoState.Transforming ||
                (currentState == VeladoState.Hunting && dist < 16f) ||
                (currentState == VeladoState.Stalking && dist < 13f) ||
                (currentState == VeladoState.Camouflaged && dist < 7.2f));

            if (playerFlashlight != null)
            {
                playerFlashlight.isGlitchedByMonster = triggerGlitch;
            }

            // 2. Intensidad de distorsión VHS en pantalla (al mirarlo fijamente, transformar o ser cazado)
            float targetParanoia = 0f;
            if (currentState == VeladoState.Hunting)
            {
                targetParanoia = Mathf.Lerp(0.85f, 0.25f, Mathf.Clamp01(dist / 22f));
            }
            else if (currentState == VeladoState.Transforming)
            {
                targetParanoia = 0.75f;
            }
            else if (stareTimer > 0.25f)
            {
                targetParanoia = Mathf.Clamp01(stareTimer / Mathf.Max(0.5f, stareTriggerSeconds)) * 0.65f;
            }

            paranoiaVisualIntensity = Mathf.MoveTowards(paranoiaVisualIntensity, targetParanoia, Time.deltaTime * 2.4f);
        }

        private void OnGUI()
        {
            bool showFlashBar = currentState == VeladoState.Hunting && flashExposureTimer > 0.08f && flashStunHoldSeconds > 0.01f;
            if (paranoiaVisualIntensity <= 0.02f && !showFlashBar && jumpscareOverlayAlpha <= 0.01f) return;
            if (!isJumpscareActive && (Time.timeScale == 0f || HUDVisibility.ShouldHideGameplayHUD())) return;

            if (vhsGlitchTex == null)
            {
                vhsGlitchTex = new Texture2D(2, 2);
                for (int x = 0; x < 2; x++)
                    for (int y = 0; y < 2; y++)
                        vhsGlitchTex.SetPixel(x, y, Color.white);
                vhsGlitchTex.Apply();
            }

            int prevDepth = GUI.depth;
            GUI.depth = 15;
            Color prevColor = GUI.color;

            if (paranoiaVisualIntensity > 0.02f)
            {
                // Bandas horizontales breves de interferencia VHS cuando El Velado te mira o te caza
                int bands = Mathf.Clamp(Mathf.RoundToInt(paranoiaVisualIntensity * 6f), 1, 6);
                for (int i = 0; i < bands; i++)
                {
                    float seed = Mathf.Floor(Time.unscaledTime * 18f) + i * 31.7f;
                    float yNorm = Mathf.PerlinNoise(seed * 0.37f, i * 1.9f);
                    float hPx = Mathf.Lerp(2f, 10f, Mathf.PerlinNoise(i * 4.1f, seed * 0.23f));
                    float alpha = paranoiaVisualIntensity * Random.Range(0.08f, 0.20f);
                    GUI.color = (i % 2 == 0)
                        ? new Color(0.85f, 0.88f, 0.82f, alpha)
                        : new Color(0.05f, 0.04f, 0.04f, alpha * 1.4f);
                    GUI.DrawTexture(new Rect(0f, yNorm * Screen.height, Screen.width, hPx), vhsGlitchTex);
                }

                // Sutil oscurecimiento periférico superior/inferior (tensión de cámara)
                float edgeAlpha = paranoiaVisualIntensity * 0.28f;
                GUI.color = new Color(0.02f, 0.01f, 0.01f, edgeAlpha);
                float edgeH = Screen.height * 0.09f;
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, edgeH), vhsGlitchTex);
                GUI.DrawTexture(new Rect(0f, Screen.height - edgeH, Screen.width, edgeH), vhsGlitchTex);
            }

            // Indicador discreto bajo la mira cuando el haz de linterna está quemando/deslumbrando a El Velado
            if (showFlashBar)
            {
                float prog = Mathf.Clamp01(flashExposureTimer / flashStunHoldSeconds);
                float barW = Mathf.Clamp(Screen.width * 0.14f, 110f, 210f);
                float barH = 6f;
                float bx = (Screen.width - barW) * 0.5f;
                float by = Screen.height * 0.56f;

                GUI.color = new Color(0.05f, 0.05f, 0.05f, 0.72f);
                GUI.DrawTexture(new Rect(bx - 2f, by - 2f, barW + 4f, barH + 4f), vhsGlitchTex);
                GUI.color = Color.Lerp(new Color(0.95f, 0.78f, 0.35f, 0.92f), new Color(1f, 0.96f, 0.80f, 1f), prog);
                GUI.DrawTexture(new Rect(bx, by, barW * prog, barH), vhsGlitchTex);
            }

            // Destello rojo/estática violento durante el Jumpscare de El Velado
            if (jumpscareOverlayAlpha > 0.01f)
            {
                GUI.color = new Color(0.55f, 0.04f, 0.04f, jumpscareOverlayAlpha * 0.35f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), vhsGlitchTex);
            }

            GUI.color = prevColor;
            GUI.depth = prevDepth;
        }

        // ─── CONSTRUCCIÓN DE VISUALES (PREFABS INTERCAMBIABLES O PROTOTIPO) ───

        private void BuildOrAttachVisuals()
        {
            EnsurePrototypeMaterials();

            // 1. Forma Real (2.8m)
            if (realFormPrefab != null)
            {
                realFormRoot = Instantiate(realFormPrefab, transform);
                realFormRoot.transform.localPosition = Vector3.zero;
                realFormRoot.transform.localRotation = Quaternion.identity;
                realAnimator = realFormRoot.GetComponentInChildren<Animator>();
                EnsureRealFormVisibleAndScaled(realFormRoot);
            }
            else
            {
                realFormRoot = BuildPrototypeVeladoRealForm();
            }

            // 2. Formas de Camuflaje (si falta algún prefab —como el tocón— reutilizar un prefab real en vez del cilindro primitivo)
            GameObject realFallback = camoTreePrefab != null ? camoTreePrefab : (camoRockPrefab != null ? camoRockPrefab : camoBushPrefab);
            camoRoots[CamouflageForm.Tree]       = AttachOrBuildCamo(camoTreePrefab  != null ? camoTreePrefab  : realFallback, CamouflageForm.Tree);
            camoRoots[CamouflageForm.Stump]      = AttachOrBuildCamo(camoStumpPrefab != null ? camoStumpPrefab : realFallback, CamouflageForm.Stump);
            camoRoots[CamouflageForm.Rock]       = AttachOrBuildCamo(camoRockPrefab  != null ? camoRockPrefab  : realFallback, CamouflageForm.Rock);
            camoRoots[CamouflageForm.Vegetation] = AttachOrBuildCamo(camoBushPrefab  != null ? camoBushPrefab  : realFallback, CamouflageForm.Vegetation);
        }

        private void EnsureRealFormVisibleAndScaled(GameObject root)
        {
            if (root == null) return;

            // Garantizar que el SkinnedMeshRenderer de Mixamo nunca desaparezca por frustum culling
            // y generar UVs de corteza si la malla importada aún no tuviera UVs.
            // (La escala exacta a 2.80m ya viene aplicada en el prefab PF_ElVelado_Real; no reescalar dos veces).
            SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer smr in smrs)
            {
                if (smr == null || smr.sharedMesh == null) continue;
                smr.updateWhenOffscreen = true;

                Mesh m = smr.sharedMesh;
                if (m.isReadable && (m.uv == null || m.uv.Length != m.vertexCount))
                {
                    Mesh clone = Instantiate(m);
                    ApplyCylindricalBarkUVs(clone);
                    smr.sharedMesh = clone;
                }
            }
        }

        private static void ApplyCylindricalBarkUVs(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable) return;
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

        private GameObject AttachOrBuildCamo(GameObject prefab, CamouflageForm form)
        {
            if (prefab != null)
            {
                GameObject inst = Instantiate(prefab, transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                // Desactivar colliders físicos para que no bloquee movimiento al transformarse
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                return inst;
            }
            return BuildPrototypeCamoForm(form);
        }

        private void ShowVisual(bool showRealForm, CamouflageForm form)
        {
            if (showRealForm)
            {
                RestoreRealAnimatorPose();
                if (realFormRoot != null) realFormRoot.SetActive(true);
                foreach (var kv in camoRoots)
                {
                    if (kv.Value != null) kv.Value.SetActive(false);
                }
                return;
            }

            if (ShouldUseFrozenMimic(form))
            {
                // MODO ESTATUA MIMÉTICA: su propio cuerpo 3D de 2.8m congelado rígidamente como un tronco muerto torcido
                isFrozenMimicActive = true;
                nextMimicTwitchTime = Time.time + Random.Range(0.7f, 1.5f);
                mimicTwitchEndTime = 0f;

                foreach (var kv in camoRoots)
                {
                    if (kv.Value != null) kv.Value.SetActive(false);
                }
                if (realFormRoot != null)
                {
                    realFormRoot.SetActive(true);
                    realFormRoot.transform.localPosition = Vector3.zero;
                    realFormRoot.transform.localScale = Vector3.one;
                    frozenMimicBaseRot = Quaternion.Euler(Random.Range(5f, 10f), 0f, (Random.value < 0.5f ? -1f : 1f) * Random.Range(4f, 8f));
                    realFormRoot.transform.localRotation = frozenMimicBaseRot;
                }
                if (realAnimator != null)
                {
                    realAnimator.Play("Idle", 0, Random.Range(0.15f, 0.78f));
                    realAnimator.Update(0f);
                    realAnimator.speed = 0f;
                }
                return;
            }

            RestoreRealAnimatorPose();
            if (realFormRoot != null) realFormRoot.SetActive(false);
            foreach (var kv in camoRoots)
            {
                if (kv.Value != null) kv.Value.SetActive(kv.Key == form);
            }
        }

        private void HideAllVisuals()
        {
            if (realFormRoot != null) realFormRoot.SetActive(false);
            foreach (var kv in camoRoots)
            {
                if (kv.Value != null) kv.Value.SetActive(false);
            }
        }

        private GameObject GetActiveVisualRoot()
        {
            if (realFormRoot != null && realFormRoot.activeSelf) return realFormRoot;
            if (camoRoots.TryGetValue(currentForm, out GameObject go)) return go;
            return null;
        }

        private void EnsurePrototypeMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (protoBarkMat == null)
            {
                protoBarkMat = new Material(urpLit);
                protoBarkMat.color = new Color(0.28f, 0.25f, 0.21f);
                if (protoBarkMat.HasProperty("_Smoothness")) protoBarkMat.SetFloat("_Smoothness", 0.24f);
            }

            Texture2D skinTex = barkSkinTexture != null ? barkSkinTexture : GenerateProceduralBarkTexture(256);
            if (skinTex != null)
            {
                if (protoBarkMat.HasProperty("_BaseMap"))
                {
                    protoBarkMat.SetTexture("_BaseMap", skinTex);
                    protoBarkMat.SetTextureScale("_BaseMap", new Vector2(1.5f, 3.0f));
                }
                else
                {
                    protoBarkMat.mainTexture = skinTex;
                }
                protoBarkMat.color = new Color(0.32f, 0.29f, 0.24f);
            }

            if (protoMossMat == null)
            {
                protoMossMat = new Material(urpLit);
                protoMossMat.color = new Color(0.08f, 0.13f, 0.075f);
                if (protoMossMat.HasProperty("_Smoothness")) protoMossMat.SetFloat("_Smoothness", 0.15f);
            }

            if (protoRockMat == null)
            {
                protoRockMat = new Material(urpLit);
                protoRockMat.color = new Color(0.16f, 0.165f, 0.15f);
                if (protoRockMat.HasProperty("_Smoothness")) protoRockMat.SetFloat("_Smoothness", 0.18f);
            }
        }

        private static Texture2D GenerateProceduralBarkTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color[] pix = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float ridges = Mathf.PerlinNoise(u * 26f, v * 5f);
                    float crack  = Mathf.PerlinNoise(u * 52f + 13f, v * 12f + 7f);
                    float moss   = Mathf.PerlinNoise(u * 8f + 41f, v * 8f + 19f);
                    float shade  = Mathf.Lerp(0.14f, 0.48f, ridges * 0.7f + crack * 0.3f);
                    Color c = new Color(shade * 0.92f, shade * 0.85f, shade * 0.72f, 1f);
                    if (moss > 0.68f) c = Color.Lerp(c, new Color(0.09f, 0.16f, 0.08f, 1f), (moss - 0.68f) * 2.2f);
                    pix[y * size + x] = c;
                }
            }
            tex.SetPixels(pix);
            tex.Apply(true);
            return tex;
        }

        private GameObject BuildPrototypeVeladoRealForm()
        {
            GameObject root = new GameObject("ElVelado_RealForm_Prototype");
            root.transform.SetParent(transform, false);

            // ─── SILUETA TÉTRICA DE 2.8m CON SKIN DE CORTEZA HÚMEDA ───
            CreatePart(root.transform, PrimitiveType.Capsule,  "Pelvis",    new Vector3(0f, 1.24f, 0f),       new Vector3(0.26f, 0.24f, 0.20f), Quaternion.identity, protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Capsule,  "UpperSpine",new Vector3(0f, 1.82f, 0.08f),    new Vector3(0.38f, 0.56f, 0.24f), Quaternion.Euler(14f, 0f, 0f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "Neck",      new Vector3(0f, 2.34f, 0.18f),    new Vector3(0.12f, 0.20f, 0.12f), Quaternion.Euler(26f, 0f, 4f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Sphere,   "Head",      new Vector3(0.02f, 2.58f, 0.24f), new Vector3(0.24f, 0.38f, 0.26f), Quaternion.Euler(18f, 0f, 11f), protoBarkMat);

            CreatePart(root.transform, PrimitiveType.Cylinder, "ShoulderL", new Vector3(-0.26f, 2.18f, 0.10f), new Vector3(0.12f, 0.24f, 0.12f), Quaternion.Euler(0f, 0f, 74f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "ShoulderR", new Vector3( 0.26f, 2.18f, 0.10f), new Vector3(0.12f, 0.24f, 0.12f), Quaternion.Euler(0f, 0f, -74f), protoBarkMat);

            CreatePart(root.transform, PrimitiveType.Cylinder, "ThighL",    new Vector3(-0.14f, 0.92f, 0.02f),  new Vector3(0.11f, 0.36f, 0.11f), Quaternion.Euler(6f, 0f, 3f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "ThighR",    new Vector3( 0.14f, 0.92f, 0.02f),  new Vector3(0.11f, 0.36f, 0.11f), Quaternion.Euler(6f, 0f, -3f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "ShinL",     new Vector3(-0.16f, 0.34f, -0.02f), new Vector3(0.08f, 0.38f, 0.08f), Quaternion.Euler(-8f, 0f, 2f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "ShinR",     new Vector3( 0.16f, 0.34f, -0.02f), new Vector3(0.08f, 0.38f, 0.08f), Quaternion.Euler(-8f, 0f, -2f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "RootFootL", new Vector3(-0.19f, 0.05f, 0.12f),  new Vector3(0.07f, 0.24f, 0.07f), Quaternion.Euler(82f, -15f, 0f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "RootFootR", new Vector3( 0.19f, 0.05f, 0.12f),  new Vector3(0.07f, 0.24f, 0.07f), Quaternion.Euler(82f,  15f, 0f), protoBarkMat);

            CreatePart(root.transform, PrimitiveType.Cylinder, "UpperArmL", new Vector3(-0.38f, 1.78f, 0.14f), new Vector3(0.075f, 0.42f, 0.075f), Quaternion.Euler(14f, 0f, 10f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "UpperArmR", new Vector3( 0.38f, 1.78f, 0.14f), new Vector3(0.075f, 0.42f, 0.075f), Quaternion.Euler(14f, 0f, -10f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "ForeArmL",  new Vector3(-0.46f, 1.08f, 0.26f), new Vector3(0.06f, 0.42f, 0.06f),   Quaternion.Euler(24f, 0f, 4f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "ForeArmR",  new Vector3( 0.46f, 1.08f, 0.26f), new Vector3(0.06f, 0.42f, 0.06f),   Quaternion.Euler(24f, 0f, -4f), protoBarkMat);

            for (int f = -1; f <= 1; f++)
            {
                CreatePart(root.transform, PrimitiveType.Cylinder, $"ClawL_{f}", new Vector3(-0.48f + f * 0.045f, 0.56f, 0.38f), new Vector3(0.022f, 0.22f, 0.022f), Quaternion.Euler(28f, 0f, f * 9f), protoBarkMat);
                CreatePart(root.transform, PrimitiveType.Cylinder, $"ClawR_{f}", new Vector3( 0.48f + f * 0.045f, 0.56f, 0.38f), new Vector3(0.022f, 0.22f, 0.022f), Quaternion.Euler(28f, 0f, f * 9f), protoBarkMat);
            }

            CreatePart(root.transform, PrimitiveType.Cylinder, "BackTwigA", new Vector3(-0.14f, 2.24f, -0.08f), new Vector3(0.03f, 0.28f, 0.03f),  Quaternion.Euler(-28f, 0f, 22f), protoBarkMat);
            CreatePart(root.transform, PrimitiveType.Cylinder, "BackTwigB", new Vector3( 0.16f, 2.10f, -0.10f), new Vector3(0.028f, 0.24f, 0.028f), Quaternion.Euler(-34f, 0f, -26f), protoBarkMat);

            return root;
        }

        private GameObject BuildPrototypeCamoForm(CamouflageForm form)
        {
            GameObject root = new GameObject($"ElVelado_Camo_{form}_Prototype");
            root.transform.SetParent(transform, false);

            switch (form)
            {
                case CamouflageForm.Tree:
                    CreatePart(root.transform, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.6f, 0f), new Vector3(0.46f, 1.6f, 0.46f), Quaternion.Euler(3f, 0f, 2f), protoBarkMat);
                    CreatePart(root.transform, PrimitiveType.Cylinder, "BranchL", new Vector3(-0.42f, 2.55f, 0f), new Vector3(0.14f, 0.7f, 0.14f), Quaternion.Euler(0f, 0f, 38f), protoBarkMat);
                    CreatePart(root.transform, PrimitiveType.Cylinder, "BranchR", new Vector3( 0.40f, 2.35f, 0.1f), new Vector3(0.13f, 0.65f, 0.13f), Quaternion.Euler(12f, 0f, -35f), protoBarkMat);
                    break;
                case CamouflageForm.Stump:
                    CreatePart(root.transform, PrimitiveType.Cylinder, "StumpBody", new Vector3(0f, 0.85f, 0f), new Vector3(0.62f, 0.85f, 0.58f), Quaternion.Euler(2f, 0f, -3f), protoBarkMat);
                    CreatePart(root.transform, PrimitiveType.Cube,     "Splinter",  new Vector3(0.12f, 1.75f, 0f), new Vector3(0.18f, 0.42f, 0.16f), Quaternion.Euler(10f, 20f, -12f), protoBarkMat);
                    break;
                case CamouflageForm.Rock:
                    CreatePart(root.transform, PrimitiveType.Sphere,   "Boulder", new Vector3(0f, 0.78f, 0f), new Vector3(1.15f, 1.45f, 1.05f), Quaternion.Euler(8f, 25f, 5f), protoRockMat);
                    CreatePart(root.transform, PrimitiveType.Sphere,   "MossCap", new Vector3(0.08f, 1.25f, 0.12f), new Vector3(0.75f, 0.45f, 0.72f), Quaternion.identity, protoMossMat);
                    break;
                case CamouflageForm.Vegetation:
                    CreatePart(root.transform, PrimitiveType.Sphere,   "BushCore", new Vector3(0f, 0.95f, 0f), new Vector3(1.25f, 1.85f, 1.15f), Quaternion.identity, protoMossMat);
                    CreatePart(root.transform, PrimitiveType.Cylinder, "InnerTrunk", new Vector3(0f, 0.9f, 0f), new Vector3(0.28f, 0.95f, 0.28f), Quaternion.identity, protoBarkMat);
                    break;
            }
            return root;
        }

        private static void CreatePart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void TrySetBool(Animator anim, string param, bool val)
        {
            foreach (var p in anim.parameters)
                if (p.name == param && p.type == AnimatorControllerParameterType.Bool) { anim.SetBool(param, val); return; }
        }

        private static void TrySetFloat(Animator anim, string param, float val)
        {
            foreach (var p in anim.parameters)
                if (p.name == param && p.type == AnimatorControllerParameterType.Float) { anim.SetFloat(param, val); return; }
        }

        private static void TrySetTrigger(Animator anim, string param)
        {
            foreach (var p in anim.parameters)
                if (p.name == param && p.type == AnimatorControllerParameterType.Trigger) { anim.SetTrigger(param); return; }
        }
    }
}
