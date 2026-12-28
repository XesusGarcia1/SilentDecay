using UnityEngine;
using GoogleMobileAds.Api;
using System;

namespace SilentDecay.Core
{
    /// <summary>
    /// Gestor centralizado e independiente de Google Mobile Ads (AdMob) para Silent Decay.
    /// Permite activar/desactivar anuncios globalmente mediante un toggle en el Inspector.
    /// </summary>
    public class AdManager : MonoBehaviour
    {
        private static AdManager _instance;
        public static AdManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<AdManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("[AdManager]");
                        _instance = go.AddComponent<AdManager>();
                        DontDestroyOnLoad(go);
                        Debug.Log("[AdManager] 📢 Auto-inicializado para pruebas directas en escena.");
                    }
                }
                return _instance;
            }
            private set
            {
                _instance = value;
            }
        }

        [Header("Configuración Global de Anuncios")]
        [Tooltip("Si se desmarca, NO se inicializarán ni mostrarán anuncios en el juego.")]
        public bool enableAds = true;

        [Tooltip("Si está activo, usará automáticamente los IDs de prueba oficiales de Google para evitar sanciones en Editor/Dev Builds.")]
        public bool useTestAdsInEditor = true;

        [Tooltip("Si está activo, usará los IDs de prueba en la APK de Android para verificar que los anuncios funcionan en tu celular antes de publicar la app en Google Play Store.")]
        public bool useTestAdsInBuild = true;

        [Header("IDs Reales de AdMob (Android)")]
        [Tooltip("ID del bloque de anuncio Recompensado para Revivir")]
        public string rewardedReviveAdUnitId = "ca-app-pub-5970961731703173/8187700485";

        [Tooltip("ID del bloque de anuncio Recompensado para Batería")]
        public string rewardedBatteryAdUnitId = "ca-app-pub-5970961731703173/4631598851";

        [Tooltip("ID del bloque de anuncio Intersticial para Transiciones de Nivel/Menú")]
        public string interstitialAdUnitId = "ca-app-pub-5970961731703173/3222419466";

        // IDs oficiales de Prueba de Google AdMob para Android
        private const string TEST_REWARDED_ID = "ca-app-pub-3940256099942544/5224354917";
        private const string TEST_INTERSTITIAL_ID = "ca-app-pub-3940256099942544/1033173712";

        private RewardedAd _rewardedReviveAd;
        private RewardedAd _rewardedBatteryAd;
        private InterstitialAd _interstitialAd;

        private bool _isInitialized = false;

        // Control de cargas en curso y reintentos automáticos con backoff (15s -> 30s -> 60s)
        private bool _isLoadingRevive = false;
        private bool _isLoadingBattery = false;
        private bool _isLoadingInterstitial = false;
        private int _reviveRetryAttempt = 0;
        private int _batteryRetryAttempt = 0;
        private int _interstitialRetryAttempt = 0;
        private Coroutine _reviveRetryCo;
        private Coroutine _batteryRetryCo;
        private Coroutine _interstitialRetryCo;

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            // Desactivar anuncios automáticamente en versiones de PC (Steam/PC Standalone) fuera del Editor
            #if !UNITY_ANDROID && !UNITY_IOS
            if (!Application.isEditor)
            {
                enableAds = false;
                Debug.Log("[AdManager] Plataforma de PC/Consola detectada. Anuncios DESACTIVADOS automáticamente para la versión de pago.");
                return;
            }
            #endif

            if (!enableAds)
            {
                Debug.Log("[AdManager] Anuncios DESACTIVADOS desde el Inspector. El sistema de publicidad está en reposo.");
                return;
            }

            InitializeAdMob();
        }

        /// <summary>
        /// Inicializa el SDK de Google Mobile Ads y comienza la precarga de bloques.
        /// </summary>
        public void InitializeAdMob()
        {
            if (_isInitialized) return;

            // Garantizar que TODOS los callbacks de AdMob (recompensas, cierre, fallos)
            // se ejecuten en el hilo principal de Unity en Android (evita freezes y excepciones de Unity API).
            MobileAds.RaiseAdEventsOnUnityMainThread = true;

            Debug.Log("[AdManager] Inicializando SDK de Google Mobile Ads...");
            MobileAds.Initialize(initStatus =>
            {
                Debug.Log("[AdManager] SDK de Google Mobile Ads Inicializado con éxito.");
                _isInitialized = true;

                // Precargar los 3 anuncios
                LoadRewardedReviveAd();
                LoadRewardedBatteryAd();
                LoadInterstitialAd();
            });
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            // Al volver del segundo plano (ej. jugador reconecta Wi-Fi/datos), precargar anuncios faltantes
            if (!pauseStatus && _isInitialized && enableAds)
            {
                if (!IsReviveAdReady() && !_isLoadingRevive && _reviveRetryCo == null) LoadRewardedReviveAd();
                if (!IsBatteryAdReady() && !_isLoadingBattery && _batteryRetryCo == null) LoadRewardedBatteryAd();
                if (!IsInterstitialReady() && !_isLoadingInterstitial && _interstitialRetryCo == null) LoadInterstitialAd();
            }
        }

        private static float GetRetryDelaySeconds(int attempt)
        {
            // Backoff suave respetuoso con la red y las cuotas de AdMob: 15s -> 30s -> 60s
            return attempt switch
            {
                <= 0 => 15f,
                1    => 30f,
                _    => 60f
            };
        }

        private System.Collections.IEnumerator RetryLoadRoutine(float delaySeconds, Action loadAction, Action clearCoroutineRef)
        {
            yield return new WaitForSecondsRealtime(delaySeconds);
            clearCoroutineRef?.Invoke();
            if (this != null && enableAds && _isInitialized)
            {
                loadAction?.Invoke();
            }
        }

        private bool ShouldUseTestAds()
        {
            if (Application.isEditor && useTestAdsInEditor) return true;
            if (!Application.isEditor && useTestAdsInBuild) return true;
            return false;
        }

        #region --- 1. ANUNCIO RECOMPENSADO: REVIVIR ---

        private string GetReviveAdUnitId()
        {
            if (ShouldUseTestAds() || string.IsNullOrEmpty(rewardedReviveAdUnitId))
            {
                return TEST_REWARDED_ID;
            }
            return rewardedReviveAdUnitId;
        }

        public void LoadRewardedReviveAd()
        {
            if (!enableAds || !_isInitialized || _isLoadingRevive) return;

            if (_reviveRetryCo != null)
            {
                StopCoroutine(_reviveRetryCo);
                _reviveRetryCo = null;
            }

            if (_rewardedReviveAd != null)
            {
                _rewardedReviveAd.Destroy();
                _rewardedReviveAd = null;
            }

            _isLoadingRevive = true;
            string adUnitId = GetReviveAdUnitId();
            Debug.Log($"[AdManager] Cargando Anuncio Recompensado (Revivir): {adUnitId}");
            var adRequest = new AdRequest();

            RewardedAd.Load(adUnitId, adRequest, (RewardedAd ad, LoadAdError error) =>
            {
                _isLoadingRevive = false;

                if (error != null || ad == null)
                {
                    float delay = GetRetryDelaySeconds(_reviveRetryAttempt);
                    _reviveRetryAttempt = Mathf.Min(_reviveRetryAttempt + 1, 3);
                    Debug.LogWarning($"[AdManager] Error cargando Anuncio de Revivir: {error?.GetMessage()}. Reintentando en {delay:F0}s...");
                    _reviveRetryCo = StartCoroutine(RetryLoadRoutine(delay, LoadRewardedReviveAd, () => _reviveRetryCo = null));
                    return;
                }

                _reviveRetryAttempt = 0;
                _rewardedReviveAd = ad;
                Debug.Log("[AdManager] Anuncio Recompensado (Revivir) LISTO.");

                _rewardedReviveAd.OnAdFullScreenContentClosed += () =>
                {
                    Debug.Log("[AdManager] Anuncio de Revivir cerrado. Precargando nuevo anuncio...");
                    LoadRewardedReviveAd();
                };
                _rewardedReviveAd.OnAdFullScreenContentFailed += (AdError adErr) =>
                {
                    Debug.LogWarning($"[AdManager] Fallo al mostrar Anuncio de Revivir: {adErr?.GetMessage()}");
                    LoadRewardedReviveAd();
                };
            });
        }

        public bool IsReviveAdReady()
        {
            return enableAds && _rewardedReviveAd != null && _rewardedReviveAd.CanShowAd();
        }

        public void ShowRewardedRevive(Action onRewardEarned, Action onAdClosedOrFailed = null)
        {
            if (!enableAds)
            {
                Debug.LogWarning("[AdManager] Anuncios desactivados en Inspector. Otorgando recompensa en modo Debug/Desarrollo.");
                onRewardEarned?.Invoke();
                return;
            }

            if (IsReviveAdReady())
            {
                _rewardedReviveAd.Show((Reward reward) =>
                {
                    Debug.Log("[AdManager] Recompensa de Revivir Otorgada al Jugador.");
                    onRewardEarned?.Invoke();
                });
            }
            else
            {
                Debug.LogWarning("[AdManager] Anuncio de Revivir no disponible.");
                onAdClosedOrFailed?.Invoke();
                LoadRewardedReviveAd();
            }
        }

        #endregion

        #region --- 2. ANUNCIO RECOMPENSADO: BATERÍA ---

        private string GetBatteryAdUnitId()
        {
            if (ShouldUseTestAds() || string.IsNullOrEmpty(rewardedBatteryAdUnitId))
            {
                return TEST_REWARDED_ID;
            }
            return rewardedBatteryAdUnitId;
        }

        public void LoadRewardedBatteryAd()
        {
            if (!enableAds || !_isInitialized || _isLoadingBattery) return;

            if (_batteryRetryCo != null)
            {
                StopCoroutine(_batteryRetryCo);
                _batteryRetryCo = null;
            }

            if (_rewardedBatteryAd != null)
            {
                _rewardedBatteryAd.Destroy();
                _rewardedBatteryAd = null;
            }

            _isLoadingBattery = true;
            string adUnitId = GetBatteryAdUnitId();
            Debug.Log($"[AdManager] Cargando Anuncio Recompensado (Batería): {adUnitId}");
            var adRequest = new AdRequest();

            RewardedAd.Load(adUnitId, adRequest, (RewardedAd ad, LoadAdError error) =>
            {
                _isLoadingBattery = false;

                if (error != null || ad == null)
                {
                    float delay = GetRetryDelaySeconds(_batteryRetryAttempt);
                    _batteryRetryAttempt = Mathf.Min(_batteryRetryAttempt + 1, 3);
                    Debug.LogWarning($"[AdManager] Error cargando Anuncio de Batería: {error?.GetMessage()}. Reintentando en {delay:F0}s...");
                    _batteryRetryCo = StartCoroutine(RetryLoadRoutine(delay, LoadRewardedBatteryAd, () => _batteryRetryCo = null));
                    return;
                }

                _batteryRetryAttempt = 0;
                _rewardedBatteryAd = ad;
                Debug.Log("[AdManager] Anuncio Recompensado (Batería) LISTO.");

                _rewardedBatteryAd.OnAdFullScreenContentClosed += () =>
                {
                    Debug.Log("[AdManager] Anuncio de Batería cerrado. Precargando nuevo anuncio...");
                    LoadRewardedBatteryAd();
                };
                _rewardedBatteryAd.OnAdFullScreenContentFailed += (AdError adErr) =>
                {
                    Debug.LogWarning($"[AdManager] Fallo al mostrar Anuncio de Batería: {adErr?.GetMessage()}");
                    LoadRewardedBatteryAd();
                };
            });
        }

        public bool IsBatteryAdReady()
        {
            return enableAds && _rewardedBatteryAd != null && _rewardedBatteryAd.CanShowAd();
        }

        public void ShowRewardedBattery(Action onRewardEarned, Action onAdClosedOrFailed = null)
        {
            if (!enableAds)
            {
                Debug.LogWarning("[AdManager] Anuncios desactivados en Inspector. Otorgando recarga de batería en modo Debug.");
                onRewardEarned?.Invoke();
                return;
            }

            if (IsBatteryAdReady())
            {
                _rewardedBatteryAd.Show((Reward reward) =>
                {
                    Debug.Log("[AdManager] Recompensa de Batería Otorgada al Jugador.");
                    onRewardEarned?.Invoke();
                });
            }
            else
            {
                Debug.LogWarning("[AdManager] Anuncio de Batería no disponible.");
                onAdClosedOrFailed?.Invoke();
                LoadRewardedBatteryAd();
            }
        }

        #endregion

        #region --- 3. ANUNCIO INTERSTICIAL: TRANSICIÓN DE NIVEL / MENÚ ---

        private string GetInterstitialAdUnitId()
        {
            if (ShouldUseTestAds() || string.IsNullOrEmpty(interstitialAdUnitId))
            {
                return TEST_INTERSTITIAL_ID;
            }
            return interstitialAdUnitId;
        }

        public void LoadInterstitialAd()
        {
            if (!enableAds || !_isInitialized || _isLoadingInterstitial) return;

            if (_interstitialRetryCo != null)
            {
                StopCoroutine(_interstitialRetryCo);
                _interstitialRetryCo = null;
            }

            if (_interstitialAd != null)
            {
                _interstitialAd.Destroy();
                _interstitialAd = null;
            }

            _isLoadingInterstitial = true;
            string adUnitId = GetInterstitialAdUnitId();
            Debug.Log($"[AdManager] Cargando Anuncio Intersticial (Transición): {adUnitId}");
            var adRequest = new AdRequest();

            InterstitialAd.Load(adUnitId, adRequest, (InterstitialAd ad, LoadAdError error) =>
            {
                _isLoadingInterstitial = false;

                if (error != null || ad == null)
                {
                    float delay = GetRetryDelaySeconds(_interstitialRetryAttempt);
                    _interstitialRetryAttempt = Mathf.Min(_interstitialRetryAttempt + 1, 3);
                    Debug.LogWarning($"[AdManager] Error cargando Anuncio Intersticial: {error?.GetMessage()}. Reintentando en {delay:F0}s...");
                    _interstitialRetryCo = StartCoroutine(RetryLoadRoutine(delay, LoadInterstitialAd, () => _interstitialRetryCo = null));
                    return;
                }

                _interstitialRetryAttempt = 0;
                _interstitialAd = ad;
                Debug.Log("[AdManager] Anuncio Intersticial (Transición) LISTO.");
            });
        }

        public bool IsInterstitialReady()
        {
            return enableAds && _interstitialAd != null && _interstitialAd.CanShowAd();
        }

        public void ShowInterstitialTransition(Action onAdFinished = null)
        {
            // Omitir el anuncio intersticial de simulación en el editor para evitar bloquear la transición de escenas o abrir navegador de pruebas
            if (Application.isEditor)
            {
                onAdFinished?.Invoke();
                return;
            }

            if (!enableAds)
            {
                onAdFinished?.Invoke();
                return;
            }

            if (IsInterstitialReady())
            {
                bool finished = false;
                Action finishOnce = () =>
                {
                    if (finished) return;
                    finished = true;
                    onAdFinished?.Invoke();
                    LoadInterstitialAd();
                };

                _interstitialAd.OnAdFullScreenContentClosed += () => finishOnce();
                _interstitialAd.OnAdFullScreenContentFailed += (AdError adErr) =>
                {
                    Debug.LogWarning($"[AdManager] Fallo al mostrar Anuncio Intersticial: {adErr?.GetMessage()}. Continuando transición.");
                    finishOnce();
                };
                _interstitialAd.Show();
            }
            else
            {
                Debug.LogWarning("[AdManager] Anuncio Intersticial no listo. Continuando transición inmediatamente.");
                onAdFinished?.Invoke();
                LoadInterstitialAd();
            }
        }

        #endregion
    }
}
