using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Lightweight cozy ambient movement for 3D farm animals inside their fenced pen.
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

        public void Configure(float wanderRadius, float moveSpeed)
        {
            _wanderRadius = Mathf.Max(0.5f, wanderRadius);
            _moveSpeed = Mathf.Max(0.2f, moveSpeed);
        }

        private void Start()
        {
            _homeLocalPos = transform.localPosition;
            _targetLocalPos = _homeLocalPos;
            _pauseTimer = Random.Range(0.4f, 2.5f);
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            if (_pauseTimer > 0f)
            {
                _pauseTimer -= Time.deltaTime;
                if (_pauseTimer <= 0f)
                {
                    Vector2 rnd = Random.insideUnitCircle * _wanderRadius;
                    _targetLocalPos = new Vector3(_homeLocalPos.x + rnd.x, _homeLocalPos.y, _homeLocalPos.z + rnd.y);
                }
                return;
            }

            Vector3 currentXZ = new Vector3(transform.localPosition.x, _homeLocalPos.y, transform.localPosition.z);
            Vector3 toTarget = _targetLocalPos - currentXZ;
            float dist = toTarget.magnitude;

            if (dist < 0.08f)
            {
                _pauseTimer = Random.Range(1.5f, 4.2f);
                transform.localPosition = new Vector3(transform.localPosition.x, _homeLocalPos.y, transform.localPosition.z);
                return;
            }

            Vector3 dir = toTarget / dist;
            Vector3 next = currentXZ + dir * (_moveSpeed * Time.deltaTime);
            _bobPhase += Time.deltaTime * _bobFrequency;
            float bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * _bobAmplitude;

            transform.localPosition = new Vector3(next.x, _homeLocalPos.y + bobY, next.z);
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, Time.deltaTime * 5f);
            }
        }
    }
}
