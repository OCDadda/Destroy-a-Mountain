using DestroyAMountain.Settings;
using UnityEngine;

namespace DestroyAMountain.Player
{
    /// <summary>
    /// First-person controller: walk, sprint, jump, mouse/gamepad look. Steps up single voxels
    /// automatically (stepOffset &gt; 1) so climbing the blocky mountain feels smooth.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 5.5f;
        public float sprintSpeed = 10f;
        public float jumpHeight = 1.6f;
        public float gravity = -22f;
        public float eyeHeight = 1.62f;

        private CharacterController _cc;
        private GameInput _input;
        private SettingsData _settings;
        private float _pitch;
        private float _verticalVelocity;
        private Vector3 _respawn;

        public Transform Head { get; private set; }
        public float Yaw => transform.eulerAngles.y;
        public float Pitch => _pitch;
        public bool InputEnabled { get; set; } = true;

        public void Initialize(GameInput input, SettingsData settings, Vector3 spawn, float yaw)
        {
            _input = input;
            _settings = settings;
            _cc = GetComponent<CharacterController>();
            _cc.height = 1.8f;
            _cc.radius = 0.35f;
            _cc.center = new Vector3(0f, 0.9f, 0f);
            _cc.stepOffset = 1.05f;
            _cc.slopeLimit = 55f;
            _cc.skinWidth = 0.04f;
            _cc.minMoveDistance = 0f;

            if (Head == null)
            {
                Head = new GameObject("Head").transform;
                Head.SetParent(transform, false);
            }
            Head.localPosition = new Vector3(0f, eyeHeight, 0f);
            _respawn = spawn;
            Teleport(spawn, yaw, 0f);
        }

        public void Teleport(Vector3 position, float yaw, float pitch)
        {
            if (_cc != null) _cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _pitch = Mathf.Clamp(pitch, -89f, 89f);
            if (Head != null) Head.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            _verticalVelocity = 0f;
            if (_cc != null) _cc.enabled = true;
        }

        private void Update()
        {
            if (_input == null) return;
            bool controlling = InputEnabled && Cursor.lockState == CursorLockMode.Locked;

            if (controlling)
            {
                Vector2 look = _input.LookDelta * (_settings != null ? _settings.mouseSensitivity : 1f) * 0.08f;
                float invert = _settings != null && _settings.invertY ? 1f : -1f;
                transform.Rotate(0f, look.x, 0f, Space.Self);
                _pitch = Mathf.Clamp(_pitch + look.y * invert, -89f, 89f);
                Head.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            Vector2 move = controlling ? Vector2.ClampMagnitude(_input.Move, 1f) : Vector2.zero;
            float speed = controlling && _input.SprintHeld ? sprintSpeed : walkSpeed;
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y) * speed;

            if (_cc.isGrounded)
            {
                _verticalVelocity = -2f;
                if (controlling && _input.JumpPressed) _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            _verticalVelocity += gravity * Time.deltaTime;
            _cc.Move((horizontal + Vector3.up * _verticalVelocity) * Time.deltaTime);

            if (transform.position.y < -40f) Teleport(_respawn, Yaw, 0f);
        }
    }
}
