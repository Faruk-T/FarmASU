# Valley of Legacy Custom Agricultural Tool & 5-Finger Grip System

## Asset Structure
- `Assets/Game/Tools/{Sickle,Axe,Hoe,Pickaxe}/` — Original custom Blender `.fbx` models, baked PBR textures (`Albedo`, `Roughness`, `Metallic`), and generated URP Lit `.mat` materials.
- `Assets/Game/Characters/FP_FarmerArms.fbx` — Dedicated 35-bone 5-finger First-Person arms viewmodel reusing `Peasant Man`'s striped sleeve & skin texture (`Peasant_Man_diffuse.png`).
- `Assets/Art/Characters/Peasant Man.fbx` — Upgraded 67-bone 5-finger Humanoid character (original 43-bone backup preserved at `Assets/Art/Characters/Backup/Peasant Man_Original43Bone.fbx.bak`).
- `Assets/Game/Prefabs/Tools/` — Game-ready tool prefabs (`Sickle.prefab`, `Axe.prefab`, `Hoe.prefab`, `Pickaxe.prefab`) with `ToolController`, `ToolGripController`, `ToolPickup`, and colliders.
- `Assets/Game/Animations/HandPoses/` — Per-tool anatomical 5-finger `HandPoseData` ScriptableObjects.
- `Assets/Resources/Game/Tools/` — Universal `ToolDefinition` ScriptableObjects auto-loaded by `ToolManager`.

## How to Add a New Tool (Zero C# Changes Required)
1. **Export Model**: Align handle axis to Unity `+Y`, working blade to `+Z`, and place local origin `(0, 0, 0)` at the primary palm grip point. Place FBX + textures under `Assets/Game/Tools/<NewTool>/`.
2. **Create Prefab**: Instantiate the FBX, assign URP Lit materials, add `ToolGripController`, `ToolController`, `ToolPickup`, and a `BoxCollider`, then save to `Assets/Game/Prefabs/Tools/<NewTool>.prefab`.
3. **Create Hand Pose**: Right-click in `Assets/Game/Animations/HandPoses/` → **Create → Valley of Legacy → Tools → Hand Pose Data**. Set `handleDiameterMeters` to the tool handle's outer diameter and tune Thumb + Index/Middle/Ring/Little joints.
4. **Create ToolDefinition**: Right-click in `Assets/Resources/Game/Tools/` → **Create → Valley of Legacy → Tools → Tool Definition**. Set `toolId` to match your `ItemDatabase` ID, assign `toolPrefab`, `toolIcon`, and `rightHandPose` (plus `leftHandPose` if two-handed).
5. **Tune Live**: Open **Valley of Legacy → Tools → 5-Finger Grip & Pose Tuner**, enter Play Mode, click **Equip In Play Mode**, toggle **[V]** between FP and TP, dial in any joint/offset live, and click **Save Configuration Assets**.

## Quick Test Procedure in Unity
1. Run **Valley of Legacy → Tools → Setup & Validate Custom 4-Tool System** (also runs automatically on Editor load).
2. Optional: Run **Valley of Legacy → Tools → Spawn 4-Tool Pickup Test Rack In Scene** to place all 4 pickable tools directly in front of the player.
3. Enter **Play Mode**:
   - Select **Hoe**, **Axe**, **Pickaxe**, or **Sickle** on the Hotbar (`1–8`) or pick up from the test rack using **`[E]`**.
   - Press **`[V]`** at any time to switch between **First-Person** and **Third-Person** while walking, running (`Shift`), turning, and jumping (`Space`).
