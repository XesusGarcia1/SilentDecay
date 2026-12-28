using System;
using UnityEngine;

/// <summary>
/// Gestor centralizado de progreso de campaña y propiedad de capítulos/mapas (entitlements).
/// Actualmente respalda en PlayerPrefs manteniendo 100% compatibilidad con claves previas,
/// y deja lista la interfaz para conectar Google Play Billing (Unity IAP) y Cloud Save (GPGS)
/// en futuras actualizaciones con mapas de pago.
/// </summary>
public static class SaveManager
{
    public const int TARGET_SAVE_VERSION = 1;

    public const string KEY_SAVE_VERSION       = "SaveDataVersion";
    public const string KEY_HOSPITAL_COMPLETED = "Campaign_HospitalCompleted";
    public const string KEY_TUNNELS_COMPLETED  = "Campaign_TunnelsCompleted";
    public const string KEY_DEPOT_COMPLETED    = "Campaign_DepotCompleted";
    public const string KEY_FOREST_COMPLETED   = "Campaign_ForestCompleted";
    public const string KEY_FULL_GAME_OWNED    = "Entitlement_FullGame";
    public const string KEY_OWNED_MAP_PREFIX   = "Entitlement_Map_";

    /// <summary>
    /// Evento disparado cuando se restaura o actualiza una compra o progreso desde la nube/tienda.
    /// </summary>
    public static event Action OnProgressOrEntitlementsUpdated;

    public static void EnsureSaveVersion()
    {
        int currentSaveVersion = PlayerPrefs.GetInt(KEY_SAVE_VERSION, 0);
        if (currentSaveVersion < TARGET_SAVE_VERSION)
        {
            ResetCampaignProgress();
            PlayerPrefs.SetInt(KEY_SAVE_VERSION, TARGET_SAVE_VERSION);
            PlayerPrefs.Save();
        }
    }

    // ─── Progreso de Campaña ──────────────────────────────────────────────────

    public static bool IsHospitalCompleted => PlayerPrefs.GetInt(KEY_HOSPITAL_COMPLETED, 0) == 1;
    public static bool IsTunnelsCompleted  => PlayerPrefs.GetInt(KEY_TUNNELS_COMPLETED, 0) == 1;
    public static bool IsDepotCompleted    => PlayerPrefs.GetInt(KEY_DEPOT_COMPLETED, 0) == 1;
    public static bool IsForestCompleted   => PlayerPrefs.GetInt(KEY_FOREST_COMPLETED, 0) == 1;

    public static void MarkHospitalCompleted()
    {
        PlayerPrefs.SetInt(KEY_HOSPITAL_COMPLETED, 1);
        PlayerPrefs.Save();
        OnProgressOrEntitlementsUpdated?.Invoke();
    }

    public static void MarkTunnelsCompleted()
    {
        PlayerPrefs.SetInt(KEY_TUNNELS_COMPLETED, 1);
        PlayerPrefs.SetInt("Campaign_HospitalTunnelsCompleted", 1); // Compatibilidad
        PlayerPrefs.Save();
        OnProgressOrEntitlementsUpdated?.Invoke();
    }

    public static void MarkDepotCompleted()
    {
        PlayerPrefs.SetInt(KEY_DEPOT_COMPLETED, 1);
        PlayerPrefs.Save();
        OnProgressOrEntitlementsUpdated?.Invoke();
    }

    public static void MarkForestCompleted()
    {
        PlayerPrefs.SetInt(KEY_FOREST_COMPLETED, 1);
        PlayerPrefs.Save();
        OnProgressOrEntitlementsUpdated?.Invoke();
    }

    public static void ResetCampaignProgress()
    {
        PlayerPrefs.DeleteKey(KEY_HOSPITAL_COMPLETED);
        PlayerPrefs.DeleteKey(KEY_TUNNELS_COMPLETED);
        PlayerPrefs.DeleteKey(KEY_DEPOT_COMPLETED);
        PlayerPrefs.DeleteKey(KEY_FOREST_COMPLETED);
        PlayerPrefs.DeleteKey("Campaign_HospitalUnlocked");
        PlayerPrefs.DeleteKey("Campaign_TunnelsUnlocked");
        PlayerPrefs.DeleteKey("Campaign_HospitalTunnelsCompleted");
        PlayerPrefs.DeleteKey("HospitalCompleted");
        PlayerPrefs.DeleteKey("TunnelsCompleted");
        PlayerPrefs.Save();
        OnProgressOrEntitlementsUpdated?.Invoke();
    }

    // ─── Propiedad de Mapas de Pago / DLC (Listo para Google Play Billing / Unity IAP) ───

    public static bool IsFullGameOwned => PlayerPrefs.GetInt(KEY_FULL_GAME_OWNED, 0) == 1;

    public static bool IsMapOwned(string mapProductId)
    {
        if (IsFullGameOwned) return true;
        if (string.IsNullOrEmpty(mapProductId)) return true;
        return PlayerPrefs.GetInt(KEY_OWNED_MAP_PREFIX + mapProductId, 0) == 1;
    }

    /// <summary>
    /// Registrar una compra verificada por Google Play Billing / Unity IAP.
    /// Al integrar IAP, llamar este método desde ProcessPurchase y RestorePurchases.
    /// </summary>
    public static void GrantMapOwnership(string mapProductId)
    {
        if (string.IsNullOrEmpty(mapProductId)) return;
        PlayerPrefs.SetInt(KEY_OWNED_MAP_PREFIX + mapProductId, 1);
        PlayerPrefs.Save();
        OnProgressOrEntitlementsUpdated?.Invoke();
    }

    public static void GrantFullGameOwnership()
    {
        PlayerPrefs.SetInt(KEY_FULL_GAME_OWNED, 1);
        PlayerPrefs.Save();
        OnProgressOrEntitlementsUpdated?.Invoke();
    }
}
