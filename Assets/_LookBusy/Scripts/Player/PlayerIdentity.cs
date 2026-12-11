using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LookBusy.Steam;
using UnityEngine;

namespace LookBusy.Player
{
    /// <summary>
    /// Who this player is: display name (from Steam), a color, and a list of everyone in the game.
    /// Name and color are SyncVars: the host owns them and FishNet keeps every client in sync,
    /// including people who join late.
    /// </summary>
    public sealed class PlayerIdentity : NetworkBehaviour
    {
        /// <summary>Every spawned player on this machine (host and clients both keep this list).</summary>
        public static readonly List<PlayerIdentity> All = new List<PlayerIdentity>();
        /// <summary>The player this machine controls.</summary>
        public static PlayerIdentity Local { get; private set; }

        public static readonly Color[] Palette =
        {
            new Color(0.91f, 0.30f, 0.24f), // red
            new Color(0.20f, 0.60f, 0.86f), // blue
            new Color(0.18f, 0.80f, 0.44f), // green
            new Color(0.95f, 0.77f, 0.06f), // yellow
            new Color(0.61f, 0.35f, 0.71f), // purple
            new Color(0.90f, 0.49f, 0.13f), // orange
        };

        [SerializeField] private Renderer[] _tintedRenderers;
        [SerializeField] private TextMesh _nameplate;

        private readonly SyncVar<string> _displayName = new SyncVar<string>("Employee");
        private readonly SyncVar<int> _colorIndex = new SyncVar<int>(0);

        public string DisplayName => _displayName.Value;
        public Color Color => Palette[Mathf.Abs(_colorIndex.Value) % Palette.Length];
        public int ClientId => Owner != null ? Owner.ClientId : -1;

        private MaterialPropertyBlock _block;

        private void Awake()
        {
            _displayName.OnChange += OnNameChanged;
            _colorIndex.OnChange += OnColorChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _colorIndex.Value = PickFreeColor();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!All.Contains(this)) All.Add(this);
            if (IsOwner)
            {
                Local = this;
                string name = SteamBootstrap.Initialized ? SteamBootstrap.LocalName : "Player " + (Owner.ClientId + 1);
                ServerSetName(name);
                if (_nameplate != null) _nameplate.gameObject.SetActive(false); // don't float our own name in our face
            }
            ApplyName();
            ApplyColor();
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            All.Remove(this);
            if (Local == this) Local = null;
        }

        [ServerRpc]
        private void ServerSetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            name = name.Trim();
            if (name.Length > 24) name = name.Substring(0, 24);
            _displayName.Value = name;
        }

        private int PickFreeColor()
        {
            for (int c = 0; c < Palette.Length; c++)
            {
                bool used = false;
                foreach (PlayerIdentity p in All)
                    if (p != this && p._colorIndex.Value == c) { used = true; break; }
                if (!used) return c;
            }
            return Owner != null ? Owner.ClientId % Palette.Length : 0;
        }

        private void OnNameChanged(string prev, string next, bool asServer) => ApplyName();
        private void OnColorChanged(int prev, int next, bool asServer) => ApplyColor();

        private void ApplyName()
        {
            if (_nameplate != null) _nameplate.text = _displayName.Value;
        }

        private void ApplyColor()
        {
            if (_tintedRenderers == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            foreach (Renderer r in _tintedRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor("_BaseColor", Color); // URP Lit
                _block.SetColor("_Color", Color);     // fallback shaders
                r.SetPropertyBlock(_block);
            }
            if (_nameplate != null) _nameplate.color = Color;
        }

        private void LateUpdate()
        {
            // Billboard the nameplate toward whatever camera is rendering.
            if (_nameplate == null || !_nameplate.gameObject.activeSelf) return;
            Camera cam = Camera.main;
            if (cam == null && Local != null) cam = Local.GetComponent<PlayerMotor>().Camera;
            if (cam == null) return;
            _nameplate.transform.rotation = Quaternion.LookRotation(_nameplate.transform.position - cam.transform.position);
        }
    }
}
