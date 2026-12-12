using LookBusy.Player;
using UnityEngine;

namespace LookBusy.Core
{
    /// <summary>
    /// The scene's overview camera, used while you're in the menu. It switches itself off once
    /// your player spawns (your player's own camera takes over) and back on when you leave.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MenuCamera : MonoBehaviour
    {
        private Camera _camera;
        private AudioListener _listener;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _listener = GetComponent<AudioListener>();
        }

        private void LateUpdate()
        {
            bool inGame = PlayerIdentity.Local != null;
            if (_camera.enabled == !inGame) return;
            _camera.enabled = !inGame;
            if (_listener != null) _listener.enabled = !inGame;
        }
    }
}
