using UnityEngine;

namespace Config
{
    /// <summary>玩家移动、姿态、视角、生命、复活和相机参数。每个玩家的网络状态仍各自保存。</summary>
    [CreateAssetMenu(fileName = "PlayerConfig", menuName = "FPS/Config/Player Config", order = 13)]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("移动")]
        [SerializeField] float walkSpeed = 4f;
        [SerializeField] float sprintSpeed = 7f;
        [SerializeField] float crouchSpeed = 2f;
        [SerializeField] [Range(0.5f, 1f)] float lightArmsSpeedMultiplier = 0.8f;
        [SerializeField] float jumpHeight = 1.2f;
        [SerializeField] float gravity = -20f;

        [Header("姿态")]
        [SerializeField] float standingHeight = 1.6f;
        [SerializeField] float crouchingHeight = 1f;
        [SerializeField] float standingCameraHeight = 1.6f;
        [SerializeField] float crouchingCameraHeight = 0.8f;
        [SerializeField] float proneHeight = 0.4f;
        [SerializeField] float proneCameraHeight = 0.2f;
        [SerializeField] float stanceChangeSpeed = 10f;

        [Header("视角")]
        [SerializeField] float mouseSensitivity = 2f;
        [SerializeField] [Range(0.1f, 1f)] float adsLookSensitivityMultiplier = 0.6f;
        [SerializeField] float minPitch = -80f;
        [SerializeField] float maxPitch = 80f;
        [SerializeField] float cameraNearClip = 0.1f;
        [SerializeField] float cameraFieldOfView = 70f;

        [Header("生命与复活")]
        [SerializeField] int maxHealth = 100;
        [SerializeField] float bleedOutSeconds = 15f;
        [SerializeField] float deadRespawnDelay = 5f;

        public float WalkSpeed => walkSpeed;
        public float SprintSpeed => sprintSpeed;
        public float CrouchSpeed => crouchSpeed;
        public float LightArmsSpeedMultiplier => lightArmsSpeedMultiplier;
        public float JumpHeight => jumpHeight;
        public float Gravity => gravity;
        public float StandingHeight => standingHeight;
        public float CrouchingHeight => crouchingHeight;
        public float StandingCameraHeight => standingCameraHeight;
        public float CrouchingCameraHeight => crouchingCameraHeight;
        public float ProneHeight => proneHeight;
        public float ProneCameraHeight => proneCameraHeight;
        public float StanceChangeSpeed => stanceChangeSpeed;
        public float MouseSensitivity => mouseSensitivity;
        public float AdsLookSensitivityMultiplier => adsLookSensitivityMultiplier;
        public float MinPitch => minPitch;
        public float MaxPitch => maxPitch;
        public float CameraNearClip => cameraNearClip;
        public float CameraFieldOfView => cameraFieldOfView;
        public int MaxHealth => Mathf.Max(1, maxHealth);
        public float BleedOutSeconds => Mathf.Max(0.1f, bleedOutSeconds);
        public float DeadRespawnDelay => Mathf.Max(0.1f, deadRespawnDelay);
    }
}
