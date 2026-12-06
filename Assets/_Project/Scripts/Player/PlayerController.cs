using System.Collections.Generic;
using UnityEngine;

namespace Vchod.Player
{
    /// <summary>
    /// First-person walker. No jump (GDD: none; the house is about walking, hiding and air).
    /// Symptom systems slow it down through SpeedMultiplier and LookMultiplier.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerConfig config;
        [SerializeField] private Transform cameraPivot;

        private CharacterController _body;
        private PlayerInputActions _input;
        private Vector3 _planarVelocity;
        private float _verticalSpeed;
        private float _pitch;
        private readonly HashSet<object> _inputLocks = new();

        public PlayerConfig Config => config;
        public Transform CameraPivot => cameraPivot;
        /// <summary>Look pitch in degrees: negative = looking up, positive = looking down.</summary>
        public float Pitch => _pitch;
        public PlayerInputActions Input => _input;

        /// <summary>1 = normal. Lowered by CO symptoms.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>1 = normal. Lowered by CO symptoms ("slower turning").</summary>
        public float LookMultiplier { get; set; } = 1f;

        /// <summary>Degrees of head tilt from symptoms (nausea sway).</summary>
        public float CameraRoll { get; set; }

        public bool IsSprinting { get; private set; }

        /// <summary>Breath for sprinting (T-053). Exhausted = no sprint until recovered.</summary>
        public Stamina Stamina { get; private set; }

        /// <summary>0 = calm, 1 = sprinting or out of breath: breathing harder (CO goes in faster).</summary>
        public float Exertion => IsSprinting ? 1f : Stamina == null ? 0f : (1f - Stamina.Value) * 0.6f;

        /// <summary>The hiding spot the player is in, or null. Movement is off while hidden.</summary>
        public IInteractable HiddenIn { get; private set; }
        public bool IsHidden => HiddenIn != null;
        private float _hideYaw;
        private float _hideYawLimit;
        public float PlanarSpeed => _planarVelocity.magnitude;

        /// <summary>False while anything holds an input lock (collapse, debug UI, later menus).</summary>
        public bool InputEnabled => _inputLocks.Count == 0;

        public void SetInputLock(object owner, bool locked)
        {
            if (locked) _inputLocks.Add(owner);
            else _inputLocks.Remove(owner);
            ApplyCursor();
        }

        // Camera blend: climbing into or out of a hiding spot moves the view instead of cutting.
        private const float HideBlendTime = 0.35f;
        private Vector3 _pivotLocal;
        private Vector3 _blendFromPos;
        private Quaternion _blendFromRot;
        private float _blend = 1f;
        private float _blendDuration = HideBlendTime;

        /// <summary>True while the view eases into or out of a hiding spot.</summary>
        public bool IsBlending => _blend < 1f;

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _pivotLocal = cameraPivot.localPosition;
            Stamina = new Stamina(config.staminaSeconds, config.staminaRecoverSeconds, config.staminaRecoverDelay, config.staminaResumeAt);
            _input = new PlayerInputActions();
        }

        private void OnEnable()
        {
            _input.Enable();
            ApplyCursor();
        }

        private void OnDisable() => _input.Disable();

        private void OnDestroy() => _input.Dispose();

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) ApplyCursor();
        }

        private void ApplyCursor()
        {
            Cursor.lockState = InputEnabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !InputEnabled;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (InputEnabled) UpdateLook(dt);
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, CameraRoll);
            UpdateMove(dt);
        }

        // After every Update: hiding spots move the body from their own Update, and the first
        // blended frame must already show the old view.
        private void LateUpdate() => UpdateBlend(Time.deltaTime);

        private void StartBlend(float duration)
        {
            _blendFromPos = cameraPivot.position;
            _blendFromRot = cameraPivot.rotation;
            _blendDuration = duration;
            _blend = 0f;
        }

        private void UpdateBlend(float dt)
        {
            if (_blend >= 1f) return;
            _blend = Mathf.Min(1f, _blend + dt / _blendDuration);
            cameraPivot.localPosition = _pivotLocal;
            if (_blend >= 1f) return;
            var e = Mathf.SmoothStep(0f, 1f, _blend);
            cameraPivot.SetPositionAndRotation(
                Vector3.Lerp(_blendFromPos, cameraPivot.position, e),
                Quaternion.Slerp(_blendFromRot, cameraPivot.rotation, e));
        }

        /// <summary>
        /// Moves the player by <paramref name="delta"/> keeping speed and fall, so a floor swap on
        /// the stairs does not stop the walk for a frame.
        /// </summary>
        public void ShiftBy(Vector3 delta)
        {
            _body.enabled = false;
            transform.position += delta;
            _body.enabled = true;
        }

        private void UpdateLook(float dt)
        {
            var look = _input.LookMouse.ReadValue<Vector2>() * config.mouseSensitivity
                       + _input.LookStick.ReadValue<Vector2>() * (config.gamepadLookSpeed * dt);
            look *= LookMultiplier;
            look = Systems.GameSettings.ApplyLook(look, Systems.GameSettings.LookSensitivity, Systems.GameSettings.InvertY);

            transform.Rotate(0f, look.x, 0f, Space.Self);
            _pitch = Mathf.Clamp(_pitch - look.y, -config.maxPitch, config.maxPitch);
            if (IsHidden)
            {
                // Peek out, but no turning around inside a wardrobe.
                var yaw = _hideYaw + Mathf.Clamp(Mathf.DeltaAngle(_hideYaw, transform.eulerAngles.y), -_hideYawLimit, _hideYawLimit);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                _pitch = Mathf.Clamp(_pitch, -35f, 35f);
            }
        }

        private void UpdateMove(float dt)
        {
            if (IsHidden)
            {
                IsSprinting = false;
                _planarVelocity = Vector3.zero;
                Stamina.Tick(dt, false);
                return;
            }

            var move = InputEnabled ? Vector2.ClampMagnitude(_input.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            IsSprinting = InputEnabled && _input.Sprint.IsPressed() && move.y > 0.1f && Stamina.CanSprint;
            var wasExhausted = Stamina.Exhausted;
            Stamina.Tick(dt, IsSprinting);
            if (Stamina.Exhausted && !wasExhausted) Core.EventBus.Publish(new Core.PlayerOutOfBreath());
            var speed = (IsSprinting ? config.sprintSpeed : config.walkSpeed) * SpeedMultiplier;
            var target = (transform.forward * move.y + transform.right * move.x) * speed;

            _planarVelocity = Vector3.MoveTowards(_planarVelocity, target, config.acceleration * dt);

            _verticalSpeed = _body.isGrounded ? -1f : _verticalSpeed + config.gravity * dt;
            _body.Move((_planarVelocity + Vector3.up * _verticalSpeed) * dt);
        }

        /// <summary>Puts the camera at <paramref name="viewPoint"/>, facing out of the spot.</summary>
        public void EnterHiding(IInteractable spot, Vector3 viewPoint, float yaw, float yawLimit)
        {
            if (IsHidden) return;
            StartBlend(HideBlendTime);
            HiddenIn = spot;
            _hideYaw = yaw;
            _hideYawLimit = yawLimit;
            _body.enabled = false; // nothing can bump or raycast the body while inside
            transform.SetPositionAndRotation(viewPoint - Vector3.up * cameraPivot.localPosition.y, Quaternion.Euler(0f, yaw, 0f));
            _pitch = 0f;
            _planarVelocity = Vector3.zero;
            _verticalSpeed = 0f;
        }

        public void ExitHiding(Vector3 position, float yaw)
        {
            if (!IsHidden) return;
            HiddenIn = null;
            StartBlend(HideBlendTime);
            Teleport(position, yaw);
        }

        /// <summary>Moves the player instantly (reshuffle, debug teleport). Keeps pitch.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            HiddenIn = null;
            _body.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _body.enabled = true;
            _planarVelocity = Vector3.zero;
            _verticalSpeed = 0f;
        }
    }
}
