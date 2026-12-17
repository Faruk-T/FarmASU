using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Player
{
    /// <summary>
    /// Attaches to the Player.
    /// Listens to HotbarController and displays the currently selected hotbar item clearly
    /// in the character's right hand at true world-meter scale (immune to character rig bone scaling),
    /// tracking the animated RightHand + RightLowerArm bones smoothly in LateUpdate.
    /// Supports:
    /// 1. Custom 1:1 overrides in Resources/Models/HeldTools/<itemId>
    /// 2. Rich stylized 3D models for all farming tools (hoe, axe, pickaxe, scythe, watering_can)
    /// 3. Normalized ItemDefinition.HeldPrefab models
    /// 4. Complete 3D handheld models for every seed, crop, animal product, bakery good, feed, and upgrade material
    /// </summary>
    public class PlayerHeldItemHandler : MonoBehaviour
    {
        private enum HeldGripKind
        {
            LongTool = 0,     // Hoe, Axe, Pickaxe — long shaft extending forward & slightly upward
            ShortTool = 1,    // Scythe / Sickle — curved blade extending forward
            HangingCan = 2,   // Watering can / Milk jug — held upright beside leg
            PalmItem = 3      // Seeds, crops, fruits, bakery goods, wood, stone, materials
        }

        [Header("References")]
        [SerializeField] private HotbarController _hotbar;
        [SerializeField] private Animator _animator;
        [SerializeField] private Transform _handMount;

        [Header("Mount Configuration")]
        [Tooltip("Legacy inspector offset (kept for scene serialization compatibility).")]
        [SerializeField] private Vector3 _mountLocalPosition = new Vector3(-0.02f, 0.10f, 0.02f);
        [SerializeField] private Vector3 _mountLocalRotation = Vector3.zero;

        [System.Serializable]
        public struct ItemOffsetConfig
        {
            public string itemId;
            public Vector3 localPosition;
            public Vector3 localEulerAngles;
            public Vector3 localScale;
        }

        [Header("Per-Item Calibration")]
        [SerializeField] private ItemOffsetConfig[] _customItemConfigs = new ItemOffsetConfig[0];

        private Transform _rightHandBone;
        private Transform _rightLowerArmBone;
        private Transform _rightMiddleBone;
        private GameObject _currentHeldInstance;
        private string _currentHeldItemId;
        private HeldGripKind _currentGripKind = HeldGripKind.PalmItem;
        private bool _hiddenForVehicle;

        public void SetHeldVisualVisible(bool visible)
        {
            _hiddenForVehicle = !visible;
            if (_handMount != null && _handMount != transform)
            {
                _handMount.gameObject.SetActive(visible);
            }
            if (_currentHeldInstance != null)
            {
                _currentHeldInstance.SetActive(visible);
            }
        }

        private void Start()
        {
            ResolveBonesAndMount();
            TryBindHotbar();
        }

        private void OnDestroy()
        {
            if (_hotbar != null)
            {
                _hotbar.OnSelectedSlotChanged -= OnSelectedSlotChanged;
            }
        }

        private void Update()
        {
            if (_hotbar == null)
            {
                TryBindHotbar();
            }
            if (_rightHandBone == null)
            {
                ResolveBonesAndMount();
            }
        }

        private void LateUpdate()
        {
            if (_hiddenForVehicle || _handMount == null || _currentHeldInstance == null) return;
            UpdateWorldHandMountPose();
        }

        private void TryBindHotbar()
        {
            if (_hotbar == null)
            {
                _hotbar = FindAnyObjectByType<HotbarController>();
            }
            if (_hotbar == null) return;

            _hotbar.OnSelectedSlotChanged -= OnSelectedSlotChanged;
            _hotbar.OnSelectedSlotChanged += OnSelectedSlotChanged;

            var (slot, itemDef) = _hotbar.GetSelectedItem();
            UpdateHeldItem(slot, itemDef);
        }

        private void ResolveBonesAndMount()
        {
            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
            }

            if (_animator != null && _animator.avatar != null && _animator.avatar.isHuman)
            {
                _rightHandBone     = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                _rightLowerArmBone = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rightMiddleBone   = _animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            }

            if (_rightHandBone == null)
            {
                Transform[] children = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    string lower = children[i].name.ToLowerInvariant();
                    if (_rightHandBone == null && (lower.Contains("righthand") || lower.Contains("hand.r") || lower.Contains("hand_r")))
                    {
                        _rightHandBone = children[i];
                    }
                    else if (_rightLowerArmBone == null && (lower.Contains("rightforearm") || lower.Contains("lowerarm.r") || lower.Contains("forearm_r")))
                    {
                        _rightLowerArmBone = children[i];
                    }
                }
            }

            // Keep _handMount as a direct scale-(1,1,1) child of Player (never parented under scaled bones!)
            // and track the animated RightHand + RightLowerArm in LateUpdate at true world-meter scale!
            if (_handMount == null || _handMount == transform || _handMount.parent != transform)
            {
                Transform existing = transform.Find("HeldItemWorldMount");
                if (existing != null)
                {
                    _handMount = existing;
                }
                else
                {
                    GameObject mountGo = new GameObject("HeldItemWorldMount");
                    mountGo.transform.SetParent(transform, false);
                    _handMount = mountGo.transform;
                }
            }

            _handMount.localScale = Vector3.one;
        }

        private void UpdateWorldHandMountPose()
        {
            if (_rightHandBone == null)
            {
                _handMount.position = transform.position + transform.right * 0.36f + Vector3.up * 0.85f + transform.forward * 0.20f;
                _handMount.rotation = transform.rotation;
                return;
            }

            // Direction pointing cleanly down the right forearm -> hand -> fingers (works on ALL rigs!)
            Vector3 armDownDir;
            if (_rightMiddleBone != null && (_rightMiddleBone.position - _rightHandBone.position).sqrMagnitude > 0.0001f)
            {
                armDownDir = (_rightMiddleBone.position - _rightHandBone.position).normalized;
            }
            else if (_rightLowerArmBone != null && (_rightHandBone.position - _rightLowerArmBone.position).sqrMagnitude > 0.0004f)
            {
                armDownDir = (_rightHandBone.position - _rightLowerArmBone.position).normalized;
            }
            else
            {
                armDownDir = -transform.up;
            }

            // True palm center in world meters (just past wrist toward closed fingers, slightly outward clear of hip)
            Vector3 palmPos = _rightHandBone.position
                              + armDownDir * 0.085f
                              + transform.right * 0.035f
                              + transform.forward * 0.025f;

            // Project character forward orthogonal to arm direction so tool swings naturally with the arm
            // while always facing cleanly forward (never stabbing backward into the leg!)
            Vector3 gripForward = Vector3.ProjectOnPlane(transform.forward, armDownDir);
            if (gripForward.sqrMagnitude < 0.01f) gripForward = transform.forward;
            gripForward.Normalize();

            Vector3 armUp = -armDownDir;
            Quaternion handWorldRot = Quaternion.LookRotation(gripForward, armUp);

            // Apply grip posture per item category
            switch (_currentGripKind)
            {
                case HeldGripKind.LongTool:
                    // Long handle gripped cleanly in fist, angled forward & slightly upward (~52° forward pitch)
                    // so shaft + head project prominently in front of the player's right hand!
                    _handMount.position = palmPos;
                    _handMount.rotation = handWorldRot * Quaternion.Euler(52f, 0f, -8f);
                    break;

                case HeldGripKind.ShortTool:
                    // Curved harvest sickle extending forward cleanly out of the hand
                    _handMount.position = palmPos;
                    _handMount.rotation = handWorldRot * Quaternion.Euler(68f, 0f, -12f);
                    break;

                case HeldGripKind.HangingCan:
                    // Watering can / milk jug hangs upright by its handle beside the right leg, spout forward
                    _handMount.position = palmPos - Vector3.up * 0.04f;
                    _handMount.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
                    break;

                default:
                    // Seed sacks, crops, bakery goods, materials held comfortably in the palm
                    _handMount.position = palmPos + transform.forward * 0.03f;
                    _handMount.rotation = handWorldRot * Quaternion.Euler(18f, 0f, 0f);
                    break;
            }
        }

        private void OnSelectedSlotChanged(int slotIndex, InventorySlot slot, ItemDefinition itemDef)
        {
            UpdateHeldItem(slot, itemDef);
        }

        private void UpdateHeldItem(InventorySlot slot, ItemDefinition itemDef)
        {
            if (slot.IsEmpty || itemDef == null)
            {
                ClearHeldItem();
                return;
            }

            if (_currentHeldItemId == itemDef.Id && _currentHeldInstance != null)
            {
                return;
            }

            ClearHeldItem();
            if (_handMount == null) ResolveBonesAndMount();
            if (_handMount == null) return;

            string id = string.IsNullOrEmpty(itemDef.Id) ? string.Empty : itemDef.Id.ToLowerInvariant();
            _currentGripKind = ClassifyGripKind(id);

            GameObject visual = CreateHeldVisualForItem(itemDef, id);
            if (visual == null) return;

            visual.transform.SetParent(_handMount, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            // Disable colliders so held item never collides with player or world
            Collider[] cols = visual.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                cols[i].enabled = false;
            }

            _currentHeldInstance = visual;
            _currentHeldItemId = itemDef.Id;
            _currentHeldInstance.SetActive(!_hiddenForVehicle);
            UpdateWorldHandMountPose();
        }

        private void ClearHeldItem()
        {
            if (_currentHeldInstance != null)
            {
                Destroy(_currentHeldInstance);
                _currentHeldInstance = null;
            }
            _currentHeldItemId = null;
        }

        private static HeldGripKind ClassifyGripKind(string id)
        {
            if (id == "hoe" || id == "axe" || id == "pickaxe") return HeldGripKind.LongTool;
            if (id == "scythe" || id == "sickle") return HeldGripKind.ShortTool;
            if (id == "watering_can" || id == "cow_milk") return HeldGripKind.HangingCan;
            return HeldGripKind.PalmItem;
        }

        // =====================================================================
        // HELD MODEL FACTORY (Custom Override -> Rich Tool -> Prefab -> Fallback)
        // =====================================================================

        private GameObject CreateHeldVisualForItem(ItemDefinition itemDef, string id)
        {
            // 1. Optional custom user-supplied FBX/Prefab override under Resources/Models/HeldTools/<id>
            GameObject customOverride = Resources.Load<GameObject>($"Models/HeldTools/{id}");
            if (customOverride != null)
            {
                GameObject holder = new GameObject($"HeldCustom_{id}");
                GameObject inst = Instantiate(customOverride, holder.transform);
                NormalizeToWorldHeight(inst, GetTargetSizeFor(id), gripAtBottom: _currentGripKind == HeldGripKind.LongTool);
                return holder;
            }

            // 2. Crisp, well-proportioned world-meter 3D farming tools (replaces tiny buried primitive prefabs!)
            switch (id)
            {
                case "hoe":          return BuildHoeModel();
                case "axe":          return BuildAxeModel();
                case "pickaxe":      return BuildPickaxeModel();
                case "scythe":
                case "sickle":       return BuildScytheModel();
                case "watering_can": return BuildWateringCanModel(itemDef.HeldPrefab);
            }

            // 3. Existing HeldPrefab normalized cleanly to realistic world-meter handheld size
            if (itemDef.HeldPrefab != null)
            {
                GameObject holder = new GameObject($"HeldPrefab_{id}");
                GameObject inst = Instantiate(itemDef.HeldPrefab, holder.transform);
                NormalizeToWorldHeight(inst, GetTargetSizeFor(id), gripAtBottom: false);
                return holder;
            }

            // 4. Complete stylized 3D handheld models for every other hotbar item so the hand is NEVER empty!
            return BuildStylizedItemModel(itemDef, id);
        }

        private static float GetTargetSizeFor(string id)
        {
            if (id == "hoe" || id == "axe" || id == "pickaxe") return 0.96f;
            if (id == "scythe" || id == "sickle") return 0.56f;
            if (id == "watering_can") return 0.42f;
            if (id == "wood" || id == "upgrade_plank") return 0.42f;
            if (id.Contains("seed")) return 0.28f;
            if (id == "wheat" || id == "barley" || id == "sugarcane") return 0.46f;
            return 0.26f;
        }

        private static void NormalizeToWorldHeight(GameObject inst, float targetMaxDim, bool gripAtBottom)
        {
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim < 0.001f) return;

            float s = targetMaxDim / maxDim;
            inst.transform.localScale = Vector3.one * s;

            // Recalculate bounds after scaling to position grip cleanly at local (0,0,0)
            Bounds sb = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) sb.Encapsulate(rends[i].bounds);

            Vector3 pivotWorld = gripAtBottom
                ? new Vector3(sb.center.x, sb.min.y + sb.size.y * 0.28f, sb.center.z)
                : sb.center;
            inst.transform.position -= pivotWorld;
        }

        // ---------------------------------------------------------------------
        // RICH STYLIZED 3D FARMING TOOLS (Exact World-Meter Proportions)
        // ---------------------------------------------------------------------

        private static GameObject BuildHoeModel()
        {
            GameObject root = new GameObject("Held_Hoe_3D");
            Color32 woodCol = new Color32(138, 86, 44, 255);
            Color32 metalCol = new Color32(168, 174, 182, 255);
            Color32 darkIron = new Color32(82, 86, 92, 255);

            // 0.96m wooden shaft (grip sits at y = 0, shaft goes from y = -0.24 to y = +0.72)
            AddPart(root.transform, "Shaft", PrimitiveType.Cylinder,
                new Vector3(0f, 0.24f, 0f), new Vector3(0.044f, 0.48f, 0.044f), Quaternion.identity, woodCol, 0.22f);
            // Iron ferrule collar at top of shaft
            AddPart(root.transform, "Collar", PrimitiveType.Cylinder,
                new Vector3(0f, 0.68f, 0f), new Vector3(0.062f, 0.045f, 0.062f), Quaternion.identity, darkIron, 0.55f, 0.6f);
            // Neck bracket extending forward
            AddPart(root.transform, "Neck", PrimitiveType.Cube,
                new Vector3(0f, 0.69f, 0.07f), new Vector3(0.045f, 0.042f, 0.14f), Quaternion.identity, darkIron, 0.55f, 0.6f);
            // Wide angled steel hoe blade facing down/forward
            AddPart(root.transform, "Blade", PrimitiveType.Cube,
                new Vector3(0f, 0.63f, 0.16f), new Vector3(0.22f, 0.17f, 0.026f), Quaternion.Euler(22f, 0f, 0f), metalCol, 0.72f, 0.75f);

            return root;
        }

        private static GameObject BuildAxeModel()
        {
            GameObject root = new GameObject("Held_Axe_3D");
            Color32 woodCol = new Color32(142, 88, 42, 255);
            Color32 steelCol = new Color32(182, 188, 196, 255);
            Color32 darkIron = new Color32(76, 80, 88, 255);

            // 0.86m handle
            AddPart(root.transform, "Handle", PrimitiveType.Cylinder,
                new Vector3(0f, 0.21f, 0f), new Vector3(0.046f, 0.43f, 0.046f), Quaternion.identity, woodCol, 0.25f);
            // Pommel cap
            AddPart(root.transform, "Pommel", PrimitiveType.Sphere,
                new Vector3(0f, -0.22f, 0f), new Vector3(0.056f, 0.045f, 0.056f), Quaternion.identity, woodCol, 0.25f);
            // Axe head collar
            AddPart(root.transform, "HeadSocket", PrimitiveType.Cube,
                new Vector3(0f, 0.56f, 0.01f), new Vector3(0.072f, 0.11f, 0.10f), Quaternion.identity, darkIron, 0.55f, 0.65f);
            // Wide chopping blade forward
            AddPart(root.transform, "Blade", PrimitiveType.Cube,
                new Vector3(0f, 0.56f, 0.12f), new Vector3(0.032f, 0.20f, 0.18f), Quaternion.Euler(0f, 0f, 0f), steelCol, 0.78f, 0.80f);

            return root;
        }

        private static GameObject BuildPickaxeModel()
        {
            GameObject root = new GameObject("Held_Pickaxe_3D");
            Color32 woodCol = new Color32(136, 84, 42, 255);
            Color32 steelCol = new Color32(166, 172, 182, 255);
            Color32 darkIron = new Color32(72, 76, 84, 255);

            // 0.88m handle
            AddPart(root.transform, "Handle", PrimitiveType.Cylinder,
                new Vector3(0f, 0.22f, 0f), new Vector3(0.044f, 0.44f, 0.044f), Quaternion.identity, woodCol, 0.22f);
            // Center iron hub
            AddPart(root.transform, "Hub", PrimitiveType.Cube,
                new Vector3(0f, 0.60f, 0f), new Vector3(0.075f, 0.085f, 0.10f), Quaternion.identity, darkIron, 0.55f, 0.65f);
            // Front curved spike
            AddPart(root.transform, "FrontPick", PrimitiveType.Cube,
                new Vector3(0f, 0.57f, 0.16f), new Vector3(0.042f, 0.048f, 0.26f), Quaternion.Euler(14f, 0f, 0f), steelCol, 0.75f, 0.78f);
            // Rear flat chisel
            AddPart(root.transform, "RearPick", PrimitiveType.Cube,
                new Vector3(0f, 0.58f, -0.14f), new Vector3(0.068f, 0.038f, 0.22f), Quaternion.Euler(-12f, 0f, 0f), steelCol, 0.75f, 0.78f);

            return root;
        }

        private static GameObject BuildScytheModel()
        {
            GameObject root = new GameObject("Held_Scythe_3D");
            Color32 woodCol = new Color32(138, 86, 44, 255);
            Color32 steelCol = new Color32(194, 200, 208, 255);

            // Wooden grip
            AddPart(root.transform, "Grip", PrimitiveType.Cylinder,
                new Vector3(0f, 0.05f, 0f), new Vector3(0.046f, 0.14f, 0.046f), Quaternion.identity, woodCol, 0.25f);
            // Curved crescent steel sickle blade (3 smooth angled segments)
            AddPart(root.transform, "Blade1", PrimitiveType.Cube,
                new Vector3(0.01f, 0.24f, 0.04f), new Vector3(0.018f, 0.18f, 0.055f), Quaternion.Euler(22f, 0f, -6f), steelCol, 0.80f, 0.82f);
            AddPart(root.transform, "Blade2", PrimitiveType.Cube,
                new Vector3(0.03f, 0.36f, 0.14f), new Vector3(0.016f, 0.18f, 0.050f), Quaternion.Euler(56f, 0f, -10f), steelCol, 0.80f, 0.82f);
            AddPart(root.transform, "Blade3", PrimitiveType.Cube,
                new Vector3(0.04f, 0.39f, 0.27f), new Vector3(0.014f, 0.15f, 0.036f), Quaternion.Euler(96f, 0f, -12f), steelCol, 0.80f, 0.82f);

            return root;
        }

        private static GameObject BuildWateringCanModel(GameObject existingPrefab)
        {
            if (existingPrefab != null)
            {
                GameObject holder = new GameObject("Held_WateringCan_Norm");
                GameObject inst = Instantiate(existingPrefab, holder.transform);
                NormalizeToWorldHeight(inst, 0.44f, gripAtBottom: false);
                inst.transform.localPosition += new Vector3(0f, -0.14f, 0.04f);
                return holder;
            }

            GameObject root = new GameObject("Held_WateringCan_3D");
            Color32 tinBlue = new Color32(72, 134, 178, 255);
            Color32 brassRose = new Color32(216, 178, 86, 255);

            // Top handle at y = 0, body hanging cleanly below
            AddPart(root.transform, "HandleBar", PrimitiveType.Cylinder,
                new Vector3(0f, 0f, 0f), new Vector3(0.026f, 0.11f, 0.026f), Quaternion.Euler(90f, 0f, 0f), tinBlue, 0.6f, 0.5f);
            AddPart(root.transform, "CanBody", PrimitiveType.Cylinder,
                new Vector3(0f, -0.19f, 0f), new Vector3(0.22f, 0.13f, 0.22f), Quaternion.identity, tinBlue, 0.6f, 0.5f);
            AddPart(root.transform, "Spout", PrimitiveType.Cylinder,
                new Vector3(0f, -0.15f, 0.19f), new Vector3(0.038f, 0.15f, 0.038f), Quaternion.Euler(58f, 0f, 0f), tinBlue, 0.6f, 0.5f);
            AddPart(root.transform, "SpoutRose", PrimitiveType.Cylinder,
                new Vector3(0f, -0.07f, 0.31f), new Vector3(0.085f, 0.025f, 0.085f), Quaternion.Euler(58f, 0f, 0f), brassRose, 0.7f, 0.7f);

            return root;
        }

        // ---------------------------------------------------------------------
        // STYLIZED 3D HANDHELD MODELS FOR ALL OTHER HOTBAR ITEMS
        // ---------------------------------------------------------------------

        private static GameObject BuildStylizedItemModel(ItemDefinition def, string id)
        {
            GameObject root = new GameObject($"HeldItem_{id}");

            // Seed pouches (color-coded by crop)
            if (id.Contains("seed"))
            {
                Color32 stripe = id.Contains("corn") ? new Color32(236, 194, 52, 255)
                               : id.Contains("tomato") ? new Color32(214, 54, 42, 255)
                               : id.Contains("sugar") ? new Color32(98, 176, 68, 255)
                               : id.Contains("barley") ? new Color32(212, 162, 66, 255)
                               : new Color32(232, 186, 74, 255);
                AddPart(root.transform, "SackBody", PrimitiveType.Sphere,
                    new Vector3(0f, -0.02f, 0f), new Vector3(0.22f, 0.26f, 0.18f), Quaternion.identity, new Color32(198, 166, 118, 255), 0.15f);
                AddPart(root.transform, "SackNeck", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.11f, 0f), new Vector3(0.09f, 0.05f, 0.09f), Quaternion.identity, new Color32(174, 138, 92, 255), 0.15f);
                AddPart(root.transform, "LabelStripe", PrimitiveType.Cube,
                    new Vector3(0f, -0.01f, 0.085f), new Vector3(0.13f, 0.11f, 0.025f), Quaternion.identity, stripe, 0.25f);
                return root;
            }

            // Milk jug
            if (id.Contains("milk") || id.Contains("cream"))
            {
                AddPart(root.transform, "JugBody", PrimitiveType.Cylinder,
                    new Vector3(0f, -0.14f, 0f), new Vector3(0.19f, 0.14f, 0.19f), Quaternion.identity, new Color32(226, 232, 238, 255), 0.72f, 0.65f);
                AddPart(root.transform, "JugNeck", PrimitiveType.Cylinder,
                    new Vector3(0f, -0.01f, 0f), new Vector3(0.11f, 0.06f, 0.11f), Quaternion.identity, new Color32(212, 220, 228, 255), 0.72f, 0.65f);
                AddPart(root.transform, "MilkCap", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.05f, 0f), new Vector3(0.12f, 0.02f, 0.12f), Quaternion.identity, new Color32(66, 132, 198, 255), 0.45f);
                return root;
            }

            // Egg
            if (id.Contains("egg"))
            {
                AddPart(root.transform, "Egg1", PrimitiveType.Sphere,
                    new Vector3(0f, 0f, 0f), new Vector3(0.14f, 0.18f, 0.14f), Quaternion.identity, new Color32(248, 236, 212, 255), 0.45f);
                AddPart(root.transform, "Egg2", PrimitiveType.Sphere,
                    new Vector3(0.08f, -0.02f, 0.05f), new Vector3(0.12f, 0.15f, 0.12f), Quaternion.identity, new Color32(242, 226, 196, 255), 0.45f);
                return root;
            }

            // Bread / Cornbread / Cookie / Pie
            if (id.Contains("bread") || id.Contains("pie") || id.Contains("cookie"))
            {
                Color32 crust = id.Contains("corn") ? new Color32(236, 184, 62, 255) : new Color32(198, 132, 58, 255);
                AddPart(root.transform, "Loaf", PrimitiveType.Sphere,
                    new Vector3(0f, 0f, 0.02f), new Vector3(0.20f, 0.13f, 0.28f), Quaternion.identity, crust, 0.25f);
                return root;
            }

            // Cheese / Butter
            if (id.Contains("cheese") || id.Contains("butter"))
            {
                Color32 col = id.Contains("butter") ? new Color32(252, 234, 136, 255) : new Color32(246, 198, 56, 255);
                AddPart(root.transform, "DairyBlock", PrimitiveType.Cube,
                    new Vector3(0f, 0f, 0f), new Vector3(0.20f, 0.12f, 0.18f), Quaternion.Euler(0f, 18f, 0f), col, 0.35f);
                return root;
            }

            // Strawberry cluster (glossy ruby berries + leafy green caps)
            if (id.Contains("strawberry"))
            {
                Color32 berryCol = new Color32(222, 28, 42, 255);
                Color32 calyxCol = new Color32(58, 152, 48, 255);
                AddPart(root.transform, "Berry1", PrimitiveType.Sphere,
                    new Vector3(0f, 0f, 0f), new Vector3(0.14f, 0.17f, 0.14f), Quaternion.identity, berryCol, 0.65f);
                AddPart(root.transform, "Calyx1", PrimitiveType.Sphere,
                    new Vector3(0f, 0.085f, 0f), new Vector3(0.10f, 0.035f, 0.10f), Quaternion.identity, calyxCol, 0.30f);
                AddPart(root.transform, "Berry2", PrimitiveType.Sphere,
                    new Vector3(0.08f, -0.02f, 0.05f), new Vector3(0.11f, 0.14f, 0.11f), Quaternion.Euler(0f, 0f, -18f), berryCol, 0.65f);
                AddPart(root.transform, "Calyx2", PrimitiveType.Sphere,
                    new Vector3(0.10f, 0.05f, 0.05f), new Vector3(0.08f, 0.03f, 0.08f), Quaternion.Euler(0f, 0f, -18f), calyxCol, 0.30f);
                return root;
            }

            // Apple / Cherry / Tomato
            if (id.Contains("apple") || id.Contains("cherry") || id.Contains("tomato"))
            {
                Color32 fruitCol = id.Contains("cherry") ? new Color32(178, 18, 48, 255) : new Color32(224, 44, 38, 255);
                AddPart(root.transform, "Fruit", PrimitiveType.Sphere,
                    Vector3.zero, new Vector3(0.19f, 0.18f, 0.19f), Quaternion.identity, fruitCol, 0.65f);
                AddPart(root.transform, "Leaf", PrimitiveType.Cube,
                    new Vector3(0.03f, 0.10f, 0f), new Vector3(0.06f, 0.02f, 0.04f), Quaternion.Euler(0f, 0f, 24f), new Color32(68, 154, 48, 255), 0.35f);
                return root;
            }

            // Sugarcane
            if (id.Contains("sugarcane"))
            {
                Color32 caneCol = new Color32(126, 182, 68, 255);
                AddPart(root.transform, "Cane1", PrimitiveType.Cylinder,
                    new Vector3(-0.03f, 0.06f, 0f), new Vector3(0.055f, 0.24f, 0.055f), Quaternion.Euler(8f, 0f, 6f), caneCol, 0.35f);
                AddPart(root.transform, "Cane2", PrimitiveType.Cylinder,
                    new Vector3(0.03f, 0.08f, 0.02f), new Vector3(0.052f, 0.25f, 0.052f), Quaternion.Euler(-6f, 0f, -8f), caneCol, 0.35f);
                return root;
            }

            // Wool
            if (id.Contains("wool"))
            {
                AddPart(root.transform, "WoolBall", PrimitiveType.Sphere,
                    Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), Quaternion.identity, new Color32(246, 242, 232, 255), 0.10f);
                return root;
            }

            // Upgrade Plank / Wood
            if (id.Contains("plank") || id == "wood")
            {
                AddPart(root.transform, "Plank", PrimitiveType.Cube,
                    new Vector3(0f, 0.04f, 0.04f), new Vector3(0.14f, 0.06f, 0.42f), Quaternion.identity, new Color32(168, 114, 62, 255), 0.22f);
                return root;
            }

            // Upgrade Bolt / Nail / Screw
            if (id.Contains("bolt") || id.Contains("nail") || id.Contains("screw"))
            {
                AddPart(root.transform, "Shank", PrimitiveType.Cylinder,
                    new Vector3(0f, 0f, 0f), new Vector3(0.055f, 0.12f, 0.055f), Quaternion.Euler(90f, 0f, 0f), new Color32(168, 176, 188, 255), 0.72f, 0.80f);
                AddPart(root.transform, "BoltHead", PrimitiveType.Cylinder,
                    new Vector3(0f, 0f, 0.11f), new Vector3(0.10f, 0.035f, 0.10f), Quaternion.Euler(90f, 0f, 0f), new Color32(142, 150, 162, 255), 0.72f, 0.80f);
                return root;
            }

            // Animal Feed / Sugar / Flour / Syrup / Jam
            if (id.Contains("feed") || id.Contains("sugar") || id.Contains("flour"))
            {
                Color32 bagCol = id.Contains("white_sugar") || id.Contains("flour") ? new Color32(244, 240, 230, 255)
                               : id.Contains("brown_sugar") ? new Color32(174, 114, 62, 255)
                               : new Color32(194, 158, 98, 255);
                AddPart(root.transform, "Bag", PrimitiveType.Cube,
                    Vector3.zero, new Vector3(0.20f, 0.25f, 0.13f), Quaternion.identity, bagCol, 0.18f);
                return root;
            }

            if (id.Contains("jam") || id.Contains("syrup"))
            {
                Color32 fill = id.Contains("cherry") ? new Color32(168, 24, 58, 255) : new Color32(186, 112, 32, 255);
                AddPart(root.transform, "Jar", PrimitiveType.Cylinder,
                    new Vector3(0f, -0.02f, 0f), new Vector3(0.15f, 0.11f, 0.15f), Quaternion.identity, fill, 0.72f);
                AddPart(root.transform, "Lid", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.09f, 0f), new Vector3(0.16f, 0.025f, 0.16f), Quaternion.identity, new Color32(226, 204, 152, 255), 0.5f);
                return root;
            }

            // Universal crisp rustic farm bundle fallback (so NO selected hotbar item ever leaves an empty hand!)
            AddPart(root.transform, "FarmItemParcel", PrimitiveType.Cube,
                Vector3.zero, new Vector3(0.19f, 0.19f, 0.19f), Quaternion.Euler(12f, 22f, 0f), new Color32(182, 134, 78, 255), 0.25f);
            return root;
        }

        private static void AddPart(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPos,
            Vector3 localScale,
            Quaternion localRot,
            Color32 color,
            float smoothness = 0.35f,
            float metallic = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (s != null)
                {
                    Material m = new Material(s);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                    else m.color = color;
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                    r.sharedMaterial = m;
                }
            }
        }
    }
}
