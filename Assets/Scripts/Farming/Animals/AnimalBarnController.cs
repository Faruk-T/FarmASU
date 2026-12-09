using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Tracks an Animal Barn ("Hayvan Ahırı"), its front/back doors, and all 6 interior stalls
    /// (StallGateInteract_Sol_1..3 & StallGateInteract_Sag_1..3) so cows sent to the barn only enter
    /// when the front door and a free stall gate are genuinely open.
    /// </summary>
    public class AnimalBarnController : MonoBehaviour
    {
        public static readonly List<AnimalBarnController> ActiveBarns = new List<AnimalBarnController>();

        public sealed class StallSlot
        {
            public string Tag;
            public HingedDoorInteractable GateDoor;
            public Vector3 AisleApproachLocal;
            public Vector3 StallCenterLocal;
            public CowBarnAI Occupant;

            public bool IsGateOpen => GateDoor != null && GateDoor.IsOpen;
            public bool IsOccupied => Occupant != null;
        }

        private HingedDoorInteractable _frontDoor;
        private readonly List<StallSlot> _stalls = new List<StallSlot>();
        private bool _scanned;

        public bool IsFrontDoorOpen => _frontDoor == null || _frontDoor.IsOpen;
        public int StallCount
        {
            get
            {
                EnsureScanned();
                return _stalls.Count;
            }
        }

        public Vector3 RampBottomWorldPos => transform.TransformPoint(new Vector3(0f, 0.05f, 6.75f));
        public Vector3 RampTopDoorWorldPos => transform.TransformPoint(new Vector3(0f, 0.58f, 4.35f));
        public Vector3 AisleEntryWorldPos => transform.TransformPoint(new Vector3(0f, 0.58f, 3.15f));
        public Vector3 YardOutsideWorldPos => transform.TransformPoint(new Vector3(0f, 0.05f, 8.20f));

        public static void EnsureAllBarnsRegistered()
        {
            HingedDoorInteractable[] doors = FindObjectsByType<HingedDoorInteractable>(FindObjectsSortMode.None);
            for (int i = 0; i < doors.Length; i++)
            {
                HingedDoorInteractable d = doors[i];
                if (d == null) continue;
                Transform root = d.transform;
                if (root.Find("StallGateInteract_Sol_1") != null || root.Find("StallGateInteract_Sag_1") != null)
                {
                    if (root.GetComponent<AnimalBarnController>() == null)
                    {
                        root.gameObject.AddComponent<AnimalBarnController>();
                    }
                }
            }
        }

        public static AnimalBarnController FindNearestBarn(Vector3 worldPos, float maxRadius = 60f)
        {
            EnsureAllBarnsRegistered();
            AnimalBarnController best = null;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = ActiveBarns.Count - 1; i >= 0; i--)
            {
                AnimalBarnController b = ActiveBarns[i];
                if (b == null || !b.isActiveAndEnabled)
                {
                    ActiveBarns.RemoveAt(i);
                    continue;
                }
                float dSq = (b.transform.position - worldPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = b;
                }
            }
            return best;
        }

        private void OnEnable()
        {
            if (!ActiveBarns.Contains(this)) ActiveBarns.Add(this);
            EnsureScanned();
        }

        private void Start()
        {
            EnsureScanned();
        }

        private void OnDisable()
        {
            ActiveBarns.Remove(this);
        }

        private void EnsureScanned()
        {
            if (_scanned) return;
            _scanned = true;

            _frontDoor = GetComponent<HingedDoorInteractable>();
            _stalls.Clear();

            // Permanently disable any legacy BackDoorInteract on existing barn instances
            Transform legacyBackDoor = transform.Find("BackDoorInteract");
            if (legacyBackDoor != null)
            {
                legacyBackDoor.gameObject.SetActive(false);
            }

            string[] sides = { "Sol", "Sag" };
            for (int s = 0; s < sides.Length; s++)
            {
                for (int idx = 1; idx <= 3; idx++)
                {
                    string tag = $"{sides[s]}_{idx}";
                    Transform gateInteract = transform.Find($"StallGateInteract_{tag}");
                    if (gateInteract == null) continue;

                    HingedDoorInteractable gateDoor = gateInteract.GetComponent<HingedDoorInteractable>();
                    if (gateDoor == null) continue;

                    Vector3 gateLocal = gateInteract.localPosition;
                    float sideSign = gateLocal.x >= 0f ? 1f : -1f;

                    // Compute exact stall interior center (between aisle wall +-1.33 and outer wall +-3.15 -> +-2.22)
                    // and stall center Z aligned cleanly inside the stall!
                    float stallCenterZ = gateLocal.z;
                    Transform stallMesh = FindDeepChild(transform, $"{sides[s]}_Hayvan_Bolmesi_{idx}");
                    if (stallMesh != null)
                    {
                        Renderer r = stallMesh.GetComponent<Renderer>();
                        if (r != null)
                        {
                            Vector3 cLocal = transform.InverseTransformPoint(r.bounds.center);
                            stallCenterZ = cLocal.z;
                        }
                    }

                    _stalls.Add(new StallSlot
                    {
                        Tag = tag,
                        GateDoor = gateDoor,
                        AisleApproachLocal = new Vector3(0f, 0.58f, gateLocal.z),
                        StallCenterLocal = new Vector3(sideSign * 2.20f, 0.58f, stallCenterZ),
                        Occupant = null
                    });
                }
            }
        }

        public bool IsPointInsideBarn(Vector3 worldPos)
        {
            Vector3 lp = transform.InverseTransformPoint(worldPos);
            return Mathf.Abs(lp.x) < 3.15f && lp.z > -4.45f && lp.z < 4.45f;
        }

        public bool TryFindOpenAvailableStall(CowBarnAI cow, out int stallIndex)
        {
            EnsureScanned();
            stallIndex = -1;
            PruneDeadOccupants();

            // Prefer a stall already reserved by this cow if its gate is open
            for (int i = 0; i < _stalls.Count; i++)
            {
                if (_stalls[i].Occupant == cow && _stalls[i].IsGateOpen)
                {
                    stallIndex = i;
                    return true;
                }
            }

            // Pick the closest free stall whose gate is genuinely OPEN!
            float bestDistSq = float.MaxValue;
            Vector3 cowPos = cow != null ? cow.transform.position : AisleEntryWorldPos;

            for (int i = 0; i < _stalls.Count; i++)
            {
                StallSlot slot = _stalls[i];
                if (slot.IsOccupied) continue;
                if (!slot.IsGateOpen) continue;

                // Also check no stray un-registered cow is physically standing inside that stall
                Vector3 centerWorld = transform.TransformPoint(slot.StallCenterLocal);
                if (HasOtherCowNear(centerWorld, cow, 1.15f)) continue;

                float dSq = (centerWorld - cowPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    stallIndex = i;
                }
            }

            if (stallIndex >= 0)
            {
                ReleaseStall(cow);
                _stalls[stallIndex].Occupant = cow;
                return true;
            }

            return false;
        }

        public void OpenFrontDoor()
        {
            EnsureScanned();
            if (_frontDoor != null) _frontDoor.SetOpen(true);
        }

        public void OpenStallGate(int stallIndex)
        {
            EnsureScanned();
            if (stallIndex < 0 || stallIndex >= _stalls.Count) return;
            if (_stalls[stallIndex].GateDoor != null) _stalls[stallIndex].GateDoor.SetOpen(true);
        }

        public void OpenFirstFreeStallGate()
        {
            EnsureScanned();
            PruneDeadOccupants();
            for (int i = 0; i < _stalls.Count; i++)
            {
                if (_stalls[i].IsOccupied) continue;
                if (_stalls[i].IsGateOpen) return;
            }

            for (int i = 0; i < _stalls.Count; i++)
            {
                if (_stalls[i].IsOccupied) continue;
                if (_stalls[i].GateDoor != null) _stalls[i].GateDoor.SetOpen(true);
                return;
            }
        }

        public bool IsStallGateOpen(int stallIndex)
        {
            EnsureScanned();
            if (stallIndex < 0 || stallIndex >= _stalls.Count) return false;
            return _stalls[stallIndex].IsGateOpen;
        }

        public Vector3 GetStallAisleApproachWorldPos(int stallIndex)
        {
            EnsureScanned();
            if (stallIndex < 0 || stallIndex >= _stalls.Count) return AisleEntryWorldPos;
            return transform.TransformPoint(_stalls[stallIndex].AisleApproachLocal);
        }

        public Vector3 GetStallCenterWorldPos(int stallIndex)
        {
            EnsureScanned();
            if (stallIndex < 0 || stallIndex >= _stalls.Count) return AisleEntryWorldPos;
            return transform.TransformPoint(_stalls[stallIndex].StallCenterLocal);
        }

        public void ReleaseStall(CowBarnAI cow)
        {
            if (cow == null) return;
            for (int i = 0; i < _stalls.Count; i++)
            {
                if (_stalls[i].Occupant == cow)
                {
                    _stalls[i].Occupant = null;
                }
            }
        }

        public int DetectCurrentStallIndex(Vector3 worldPos)
        {
            EnsureScanned();
            for (int i = 0; i < _stalls.Count; i++)
            {
                Vector3 c = transform.TransformPoint(_stalls[i].StallCenterLocal);
                Vector2 a = new Vector2(c.x, c.z);
                Vector2 b = new Vector2(worldPos.x, worldPos.z);
                if (Vector2.Distance(a, b) < 1.35f)
                {
                    return i;
                }
            }
            return -1;
        }

        public void ClaimStallIfFree(int stallIndex, CowBarnAI cow)
        {
            EnsureScanned();
            if (stallIndex < 0 || stallIndex >= _stalls.Count) return;
            if (_stalls[stallIndex].Occupant == null || _stalls[stallIndex].Occupant == cow)
            {
                ReleaseStall(cow);
                _stalls[stallIndex].Occupant = cow;
            }
        }

        private void PruneDeadOccupants()
        {
            for (int i = 0; i < _stalls.Count; i++)
            {
                if (_stalls[i].Occupant == null) _stalls[i].Occupant = null;
            }
        }

        private static bool HasOtherCowNear(Vector3 centerWorld, CowBarnAI self, float radius)
        {
            CowBarnAI[] all = FindObjectsByType<CowBarnAI>(FindObjectsSortMode.None);
            float rSq = radius * radius;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i] == self) continue;
                Vector3 d = all[i].transform.position - centerWorld;
                d.y = 0f;
                if (d.sqrMagnitude < rSq) return true;
            }
            return false;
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
