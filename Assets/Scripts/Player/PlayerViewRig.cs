using UI.Runtime;
using UnityEngine;

/// <summary>本地摄像机、AudioListener 和光标。远端玩家不会打开这些组件。</summary>
public sealed class PlayerViewRig
{
    Camera _camera;
    AudioListener _listener;
    readonly Transform _root;

    public PlayerViewRig(Transform root, Camera camera, AudioListener listener)
    {
        _root = root;
        _camera = camera;
        _listener = listener;
    }

    public Camera Camera => _camera;

    /// <summary>补齐摄像机引用，并写入近裁面、视野和站立高度。</summary>
    public void CacheAndConfigure(float standingHeight, float standingCameraHeight, float nearClip, float fieldOfView)
    {
        if (_camera == null && _root != null)
        {
            _camera = _root.GetComponentInChildren<Camera>(true);
        }

        if (_listener == null && _camera != null)
        {
            _listener = _camera.GetComponent<AudioListener>();
        }

        if (_camera == null)
        {
            return;
        }

        _camera.nearClipPlane = nearClip;
        _camera.fieldOfView = fieldOfView;
        Vector3 localPos = _camera.transform.localPosition;
        localPos.y = standingCameraHeight - standingHeight * 0.5f;
        _camera.transform.localPosition = localPos;
    }

    /// <summary>按本地视角开关摄像机和监听器，并保证场景里只有一个 AudioListener。</summary>
    public void SetViewEnabled(bool isLocalView)
    {
        if (_camera != null)
        {
            _camera.enabled = isLocalView;
            if (isLocalView)
            {
                AudioSource muzzleSource = _camera.GetComponent<AudioSource>();
                if (muzzleSource == null)
                {
                    muzzleSource = _camera.gameObject.AddComponent<AudioSource>();
                }

                muzzleSource.playOnAwake = false;
                muzzleSource.mute = false;
                muzzleSource.loop = false;
                muzzleSource.spatialBlend = 0f;
                muzzleSource.volume = 1f;
                muzzleSource.dopplerLevel = 0f;
                muzzleSource.ignoreListenerPause = true;
            }
        }

        if (_listener == null && _camera != null)
        {
            _listener = _camera.GetComponent<AudioListener>();
        }

        AudioListener[] childListeners = _root != null
            ? _root.GetComponentsInChildren<AudioListener>(true)
            : System.Array.Empty<AudioListener>();
        if (!isLocalView)
        {
            if (_listener != null)
            {
                _listener.enabled = false;
            }

            for (int i = 0; i < childListeners.Length; i++)
            {
                if (childListeners[i] != null)
                {
                    childListeners[i].enabled = false;
                }
            }

            return;
        }

        if (_listener == null)
        {
            return;
        }

        RuntimeUiFactory.SetExclusiveAudioListener(_listener);
    }

    /// <summary>点击画面后重新锁定光标。暂停时不改光标。</summary>
    public static void HandleCursor(in GameplayInputState input)
    {
        if (PauseGate.IsPaused)
        {
            return;
        }

        if (input.RelockCursor && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
