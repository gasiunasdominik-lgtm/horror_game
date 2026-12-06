using UnityEngine;

namespace Vchod.Player
{
    [CreateAssetMenu(menuName = "Vchod/Player Config", fileName = "PlayerConfig")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("Movement (m/s)")]
        public float walkSpeed = 2.0f;
        public float sprintSpeed = 3.6f;

        [Header("Breath (T-053)")]
        [Tooltip("Seconds of sprint from rested to out of breath.")]
        public float staminaSeconds = 6f;
        [Tooltip("Seconds from empty to full once recovering.")]
        public float staminaRecoverSeconds = 9f;
        [Tooltip("Pause after sprinting before breath comes back.")]
        public float staminaRecoverDelay = 1.2f;
        [Tooltip("Out of breath: no sprint until breath is back to this share.")]
        [Range(0f, 1f)] public float staminaResumeAt = 0.4f;
        [Tooltip("How fast speed changes toward the target; higher = snappier.")]
        public float acceleration = 10f;
        public float gravity = -20f;

        [Header("Look")]
        [Tooltip("Degrees per mouse pixel.")]
        public float mouseSensitivity = 0.08f;
        [Tooltip("Degrees per second at full stick deflection.")]
        public float gamepadLookSpeed = 140f;
        public float maxPitch = 85f;

        [Header("Noise (who can hear footsteps, m)")]
        public float stepLength = 0.75f;
        public float walkNoiseRadius = 4f;
        public float sprintNoiseRadius = 12f;

        [Header("Interaction")]
        public float interactDistance = 2.6f;
        public LayerMask interactMask = ~0;
    }
}
