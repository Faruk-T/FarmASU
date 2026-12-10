using FarmASU.Core;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Abandoned ruined farm pickup truck placed inside a distant locked expansion parcel (tile_4_3, Ring 3).
    /// Once the player unlocks that parcel and approaches the truck, pressing [E] opens RuinedCarRepairUI
    /// allowing the player to repair the truck for a high gold cost (3,500g).
    /// Intentionally does NOT include driving or mounting animations yet (reserved for a future vehicle update).
    /// </summary>
    public class RuinedCarInteractable : MonoBehaviour, IInteractable
    {
        public const string TargetZoneId = "tile_4_3"; // Ring 3 Northeast outer grove (~64m from main farmstead)
        public const int DefaultRepairGoldCost = 3500;

        public static RuinedCarInteractable ActiveInstance { get; private set; }

        [SerializeField] private string _lockedZoneId = TargetZoneId;
        [SerializeField] private int _repairGoldCost = DefaultRepairGoldCost;

        public string LockedZoneId => string.IsNullOrEmpty(_lockedZoneId) ? TargetZoneId : _lockedZoneId;
        public int RepairGoldCost => _repairGoldCost > 0 ? _repairGoldCost : DefaultRepairGoldCost;
        public bool IsRepaired { get; private set; }

        private void OnEnable()
        {
            ActiveInstance = this;
        }

        private void OnDisable()
        {
            if (ActiveInstance == this) ActiveInstance = null;
        }

        public void Configure(string zoneId, int repairCost)
        {
            if (!string.IsNullOrEmpty(zoneId)) _lockedZoneId = zoneId;
            if (repairCost > 0) _repairGoldCost = repairCost;
        }

        public bool IsZoneUnlocked()
        {
            LandExpansionManager mgr = LandExpansionManager.Instance;
            if (mgr == null) return false;
            return mgr.IsZoneUnlocked(LockedZoneId);
        }

        public string InteractionPrompt
        {
            get
            {
                if (!IsZoneUnlocked())
                {
                    return "Harabe Kamyonet — Önce Bu Araziyi Açmalısın";
                }

                if (!IsRepaired)
                {
                    return $"Harabe Kamyonet — Tamir Et ({RepairGoldCost:N0}g)";
                }

                return "Tamir Edilmiş Kamyonet (Sürüş Yakında)";
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            return true;
        }

        public void Interact(GameObject interactor)
        {
            if (!IsZoneUnlocked())
            {
                string zoneLabel = LandExpansionManager.TryGetDefinition(LockedZoneId, out LandExpansionZoneDef def)
                    ? def.DisplayName
                    : "bu araziyi";
                ToastNotificationUI.Show($"Kamyoneti tamir etmek için önce {zoneLabel} satın alıp açmalısın!", ToastType.Warning);
                return;
            }

            if (IsRepaired)
            {
                ToastNotificationUI.Show("Klasik Çiftlik Kamyoneti tamir edildi! Sürme ve binme özelliği yakında eklenecek.", ToastType.Info);
                return;
            }

            RuinedCarRepairUI ui = RuinedCarRepairUI.EnsureCreated();
            if (ui != null)
            {
                ui.OpenForCar(this);
            }
        }

        public bool CanAffordRepair(out string blockReason)
        {
            blockReason = string.Empty;
            if (!IsZoneUnlocked())
            {
                blockReason = "Önce bu kilitli araziyi satın almalısın.";
                return false;
            }

            if (IsRepaired)
            {
                blockReason = "Bu kamyonet zaten tamir edildi.";
                return false;
            }

            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null)
            {
                int gold = ClockAndGoldHUD.Instance.CurrentGold;
                if (gold < RepairGoldCost)
                {
                    blockReason = $"Yetersiz altın! {RepairGoldCost:N0}g gerekli (Mevcut: {gold:N0}g).";
                    return false;
                }
            }

            return true;
        }

        public bool TryRepair()
        {
            if (!CanAffordRepair(out string reason))
            {
                if (!string.IsNullOrEmpty(reason))
                {
                    ToastNotificationUI.Show(reason, ToastType.Warning);
                }
                return false;
            }

            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null)
            {
                if (ClockAndGoldHUD.Instance.CurrentGold < RepairGoldCost)
                {
                    return false;
                }
                ClockAndGoldHUD.Instance.AddGold(-RepairGoldCost);
            }

            SetRepairedState(true, playFeedback: true);
            return true;
        }

        public void SetRepairedState(bool repaired, bool playFeedback)
        {
            IsRepaired = repaired;
            if (repaired)
            {
                if (playFeedback)
                {
                    FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position);
                    ToastNotificationUI.Show("Klasik Çiftlik Kamyoneti tamir edildi! [E] ile binip sürebilirsin!", ToastType.Success);
                }

                // Swap the ruined truck out for the restored drivable truck (tamirli_araba.prefab)
                FarmTruckVehicleController restoredTruck = TrySpawnRepairedDrivableTruck(transform.position, transform.rotation);
                if (restoredTruck != null)
                {
                    if (playFeedback)
                    {
                        StoryMilestoneCinematicController.PlayTruckRestoredCinematic(restoredTruck.transform);
                    }
                    gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(gameObject);
                    return;
                }
            }

            ApplyVisualState();
        }

        public static FarmTruckVehicleController TrySpawnRepairedDrivableTruck(Vector3 worldPos, Quaternion worldRot)
        {
            if (FarmTruckVehicleController.ActiveTruck != null)
            {
                FarmTruckVehicleController.ActiveTruck.transform.SetPositionAndRotation(worldPos, worldRot);
                return FarmTruckVehicleController.ActiveTruck;
            }

            GameObject prefab = null;
            RuinedCarAssetConfig cfg = Resources.Load<RuinedCarAssetConfig>("Environment/RuinedCarAssetConfig");
            if (cfg != null && cfg.RepairedCarPrefab != null)
            {
                prefab = cfg.RepairedCarPrefab;
            }
#if UNITY_EDITOR
            if (prefab == null)
            {
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Environment/tamirli_araba.prefab");
            }
#endif
            if (prefab == null) return null;

            GameObject truckGo = Instantiate(prefab, worldPos, worldRot);
            truckGo.name = "Tamirli_Ciftlik_Kamyoneti";
            FarmTruckVehicleController ctrl = truckGo.GetComponent<FarmTruckVehicleController>();
            if (ctrl == null) ctrl = truckGo.AddComponent<FarmTruckVehicleController>();
            return ctrl;
        }

        private void ApplyVisualState()
        {
            // Hide cracked windshield lines when repaired; keep exact Blender geometry otherwise
            Transform crackWeb = FindDeepChild(transform, "Windshield_Crack_Web");
            if (crackWeb != null)
            {
                crackWeb.gameObject.SetActive(!IsRepaired);
            }

            // Refresh paint & chrome sheen subtly when repaired so player sees clear visual restoration
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;
                Material[] mats = mr.materials;
                bool touched = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    if (mat.name.StartsWith("Mat_Vintage_Red_Rust"))
                    {
                        if (mat.HasProperty("_BaseColor"))
                            mat.SetColor("_BaseColor", IsRepaired ? new Color(1.15f, 0.92f, 0.90f, 1f) : Color.white);
                        if (mat.HasProperty("_Smoothness"))
                            mat.SetFloat("_Smoothness", IsRepaired ? 0.72f : 0.36f);
                        touched = true;
                    }
                    else if (mat.name.StartsWith("Mat_Tarnished_Chrome"))
                    {
                        if (mat.HasProperty("_Smoothness"))
                            mat.SetFloat("_Smoothness", IsRepaired ? 0.90f : 0.58f);
                        touched = true;
                    }
                }
                if (touched) mr.materials = mats;
            }
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform found = FindDeepChild(c, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
