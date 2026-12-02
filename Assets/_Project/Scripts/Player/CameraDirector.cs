using DestroyAMountain.Mountain;
using UnityEngine;

namespace DestroyAMountain.Player
{
    public enum CameraMode
    {
        FirstPerson = 0,
        Cinematic = 1,
        AutoStream = 2,
    }

    /// <summary>
    /// Owns the main camera. First-person follows the player's head; Cinematic orbits the mountain;
    /// AutoStream cycles between interesting shots for unattended live streams.
    /// Switching away never removes player control permanently: pressing the camera key returns to first person.
    /// </summary>
    public sealed class CameraDirector : MonoBehaviour
    {
        public float orbitSpeedDegrees = 6f;
        public float autoShotSeconds = 14f;
        public float blendSpeed = 2.5f;

        private Camera _camera;
        private PlayerController _player;
        private Vector3 _center;
        private float _size;
        private float _orbitAngle;
        private float _shotTimer;
        private int _shotIndex;
        private Vector3 _focusPoint;
        private float _focusUntil;
        private float _shake;

        public CameraMode Mode { get; private set; }
        public Camera Camera => _camera;
        public bool ShakeEnabled { get; set; } = true;

        public void Initialize(Camera cam, PlayerController player, MountainDefinitionData def)
        {
            _camera = cam;
            _player = player;
            _size = Mathf.Max(def.Width, def.Depth);
            _center = new Vector3(def.Width * 0.5f, def.Height * 0.35f, def.Depth * 0.5f);
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = Mathf.Max(1000f, _size * 6f);
            SetMode(CameraMode.FirstPerson);
        }

        public void Cycle() => SetMode((CameraMode)(((int)Mode + 1) % 3));

        public void SetMode(CameraMode mode)
        {
            Mode = mode;
            _shotTimer = 0f;
            if (_player != null) _player.InputEnabled = mode == CameraMode.FirstPerson;
            if (mode != CameraMode.FirstPerson && _camera != null)
            {
                var flat = _camera.transform.position - _center;
                _orbitAngle = Mathf.Atan2(flat.z, flat.x) * Mathf.Rad2Deg;
            }
        }

        /// <summary>Asks the auto/cinematic camera to frame a point for a while (big events, rare finds).</summary>
        public void Focus(Vector3 worldPoint, float seconds)
        {
            _focusPoint = worldPoint;
            _focusUntil = Time.time + seconds;
        }

        public void Shake(float amount)
        {
            if (ShakeEnabled) _shake = Mathf.Min(1f, _shake + amount);
        }

        private void LateUpdate()
        {
            if (_camera == null || _player == null) return;
            var t = _camera.transform;
            float dt = Time.deltaTime;

            if (Mode == CameraMode.FirstPerson)
            {
                t.SetPositionAndRotation(_player.Head.position, _player.Head.rotation);
            }
            else
            {
                _orbitAngle += orbitSpeedDegrees * dt;
                Vector3 pos;
                Vector3 look;
                if (Time.time < _focusUntil)
                {
                    Vector3 dir = (_focusPoint - _center);
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1f) dir = Vector3.back;
                    pos = _focusPoint + dir.normalized * (_size * 0.35f) + Vector3.up * (_size * 0.18f);
                    look = _focusPoint;
                }
                else if (Mode == CameraMode.Cinematic)
                {
                    pos = Orbit(_orbitAngle, _size * 0.95f, _size * 0.45f);
                    look = _center;
                }
                else
                {
                    _shotTimer += dt;
                    if (_shotTimer > autoShotSeconds)
                    {
                        _shotTimer = 0f;
                        _shotIndex = (_shotIndex + 1) % 4;
                    }
                    switch (_shotIndex)
                    {
                        case 0: pos = Orbit(_orbitAngle, _size * 1.0f, _size * 0.5f); look = _center; break;
                        case 1: pos = Orbit(_orbitAngle * 0.5f, _size * 0.7f, 4f); look = _center + Vector3.up * _size * 0.2f; break;
                        case 2: pos = Orbit(_orbitAngle, _size * 0.25f, _size * 1.1f); look = _center; break;
                        default: pos = _player.Head.position - _player.transform.forward * 6f + Vector3.up * 3f; look = _player.Head.position + _player.transform.forward * 4f; break;
                    }
                }
                float k = 1f - Mathf.Exp(-blendSpeed * dt);
                t.position = Vector3.Lerp(t.position, pos, k);
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(look - t.position, Vector3.up), k);
            }

            if (_shake > 0.001f)
            {
                float s = _shake * _shake * 0.25f;
                t.position += new Vector3(Random.Range(-s, s), Random.Range(-s, s), Random.Range(-s, s));
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.5f);
            }
        }

        private Vector3 Orbit(float angleDeg, float radius, float height)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(_center.x + Mathf.Cos(a) * radius, height, _center.z + Mathf.Sin(a) * radius);
        }
    }
}
