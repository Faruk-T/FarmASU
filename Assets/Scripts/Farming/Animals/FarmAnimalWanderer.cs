using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Cozy ambient movement for 3D farm animals inside their fenced pen or barn stall.
    /// Respects solid walls and closed stall gates so animals placed inside a closed barn stall stay safely enclosed.
    /// </summary>
    public class FarmAnimalWanderer : MonoBehaviour
    {
        [SerializeField] private float _wanderRadius = 2.0f;
        [SerializeField] private float _moveSpeed = 0.65f;
        [SerializeField] private float _bobAmplitude = 0.04f;
        [SerializeField] private float _bobFrequency = 5.5f;

        private Vector3 _homeLocalPos;
        private Vector3 _targetLocalPos;
        private float _pauseTimer;
        private float _bobPhase;
        private CowProceduralAnimator _cowAnim;
        private Collider[] _selfColliders;

        public void Configure(float wanderRadius, float moveSpeed)
        {
            _wanderRadius = Mathf.Max(0.45f, wanderRadius);
            _moveSpeed = Mathf.Max(0.2f, moveSpeed);
        }

        private void Start()
        {
            _homeLocalPos = transform.localPosition;
            _targetLocalPos = _homeLocalPos;
            _pauseTimer = Random.Range(0.4f, 2.5f);
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
            _cowAnim = GetComponent<CowProceduralAnimator>();
            _selfColliders = GetComponentsInChildren<Collider>(true);
        }

        private void Update()
        {
            if (_pauseTimer > 0f)
            {
                _pauseTimer -= Time.deltaTime;
                if (_pauseTimer <= 0f)
                {
                    PickNewTarget();
                }
                return;
            }

            Vector3 currentXZ = new Vector3(transform.localPosition.x, _homeLocalPos.y, transform.localPosition.z);
            Vector3 toTarget = _targetLocalPos - currentXZ;
            float dist = toTarget.magnitude;

            if (dist < 0.08f)
            {
                _pauseTimer = Random.Range(1.8f, 4.6f);
                transform.localPosition = new Vector3(transform.localPosition.x, _homeLocalPos.y, transform.localPosition.z);
                return;
            }

            Vector3 dirLocal = toTarget / dist;
            Vector3 dirWorld = transform.parent != null
                ? transform.parent.TransformDirection(dirLocal).normalized
                : dirLocal;

            // Check for solid walls, fences, or closed barn stall gates ahead before stepping!
            if (IsPathBlockedAhead(dirWorld, 0.95f))
            {
                _pauseTimer = Random.Range(1.2f, 3.0f);
                _targetLocalPos = currentXZ;
                return;
            }

            Vector3 next = currentXZ + dirLocal * (_moveSpeed * Time.deltaTime);
            float bobY = 0f;
            if (_cowAnim == null || !_cowAnim.HasValidRig)
            {
                _bobPhase += Time.deltaTime * _bobFrequency;
                bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * _bobAmplitude;
            }

            transform.localPosition = new Vector3(next.x, _homeLocalPos.y + bobY, next.z);
            if (dirLocal.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dirLocal, Vector3.up);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, Time.deltaTime * 4.5f);
            }
        }

        private void PickNewTarget()
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 rnd = Random.insideUnitCircle * _wanderRadius;
                Vector3 candidate = new Vector3(_homeLocalPos.x + rnd.x, _homeLocalPos.y, _homeLocalPos.z + rnd.y);
                Vector3 diff = candidate - new Vector3(transform.localPosition.x, _homeLocalPos.y, transform.localPosition.z);
                float d = diff.magnitude;
                if (d < 0.25f) continue;

                Vector3 worldDir = transform.parent != null
                    ? transform.parent.TransformDirection(diff / d).normalized
                    : (diff / d);

                if (!IsPathBlockedAhead(worldDir, Mathf.Min(d + 0.55f, 1.35f)))
                {
                    _targetLocalPos = candidate;
                    return;
                }
            }

            // Tight stall or surrounded: pause calmly and stay home
            _targetLocalPos = new Vector3(transform.localPosition.x, _homeLocalPos.y, transform.localPosition.z);
            _pauseTimer = Random.Range(2.0f, 4.5f);
        }

        private bool IsPathBlockedAhead(Vector3 worldDir, float checkDistance)
        {
            Vector3 origin = transform.position + Vector3.up * 0.72f;
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.34f, worldDir, checkDistance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || IsSelfCollider(col)) continue;
                if (col is TerrainCollider) continue;
                // Ignore flat walkable floors underneath (only block on vertical walls, fences, closed stall gates!)
                if (hits[i].normal.y > 0.65f) continue;
                return true;
            }
            return false;
        }

        private bool IsSelfCollider(Collider col)
        {
            if (_selfColliders == null) return false;
            for (int i = 0; i < _selfColliders.Length; i++)
            {
                if (_selfColliders[i] == col) return true;
            }
            return false;
        }
    }
}
