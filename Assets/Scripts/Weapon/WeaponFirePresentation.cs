using UnityEngine;

namespace Weapon
{
    /// <summary>开火时的枪声、后坐力和抛壳。动画仍听 PlayerWeapon.Fired。</summary>
    public sealed class WeaponFirePresentation
    {
        readonly Camera _camera;
        readonly AudioClip _gunSound;
        readonly ProceduralRecoil _recoil;
        readonly ShellEjector _shellEjector;

        public WeaponFirePresentation(
            Camera camera,
            AudioClip gunSound,
            ProceduralRecoil recoil,
            ShellEjector shellEjector)
        {
            _camera = camera;
            _gunSound = gunSound;
            _recoil = recoil;
            _shellEjector = shellEjector;
        }

        /// <summary>本地开火表现。远端不在这里播枪口声。</summary>
        public void PlayLocalFire(bool spawned, bool isOwner)
        {
            if (spawned && !isOwner)
            {
                return;
            }

            PlayMuzzleSound();
            _recoil?.ApplyRecoil();
            _shellEjector?.TriggerEjectEffects();
        }

        void PlayMuzzleSound()
        {
            AudioSource muzzleSource = null;
            if (_camera != null)
            {
                muzzleSource = _camera.GetComponent<AudioSource>();
                if (muzzleSource == null)
                {
                    muzzleSource = _camera.gameObject.AddComponent<AudioSource>();
                }

                muzzleSource.enabled = true;
                muzzleSource.mute = false;
                muzzleSource.playOnAwake = false;
                muzzleSource.loop = false;
                muzzleSource.spatialBlend = 0f;
                muzzleSource.volume = 1f;
                muzzleSource.ignoreListenerPause = true;
            }

            AudioListener.pause = false;
            AudioListener.volume = 1f;
            HitEffectSpawner.EnsureInstance()?.PlayFireSound(muzzleSource, _gunSound);
        }
    }
}
