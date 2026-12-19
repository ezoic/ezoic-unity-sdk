using System;

namespace Ezoic.Ads.WebGL
{
    internal sealed class WebGLBannerSlot
    {
        public WebGLBannerState Owner;
    }

    internal sealed class WebGLBannerState
    {
        private readonly WebGLBannerSlot _slot;
        private readonly Action<Action<GameSdkResult>> _show;
        private readonly Action<Action<GameSdkResult>> _hide;
        private readonly Action _loaded;
        private readonly Action<string> _failed;
        private readonly Action<string> _cleanupFailed;
        private bool _loading;
        private bool _visible;
        private bool _hidden;
        private bool _destroyed;
        private bool _showAfterHide;
        private int _hiding;

        public WebGLBannerState(WebGLBannerSlot slot, Action<Action<GameSdkResult>> show,
            Action<Action<GameSdkResult>> hide, Action loaded, Action<string> failed, Action<string> cleanupFailed)
        {
            _slot = slot;
            _show = show;
            _hide = hide;
            _loaded = loaded;
            _failed = failed;
            _cleanupFailed = cleanupFailed;
        }

        public void Load()
        {
            if (_destroyed) return;
            if (_loading || (_slot.Owner != null && _slot.Owner != this))
            {
                _failed("busy");
                return;
            }
            if (_hiding != 0) { _showAfterHide = true; return; }
            _slot.Owner = this;
            _showAfterHide = false;
            _visible = false;
            _loading = true;
            _show(result =>
            {
                _loading = false;
                _visible = result.success && !_hidden && !_destroyed;
                // A late fill must never undo a Hide or Destroy.
                if (_hidden || _destroyed) HideOwned();
                else if (_showAfterHide) { _showAfterHide = false; Load(); }
                if (_destroyed) return;
                if (result.success) _loaded(); else _failed(result.FailureCode);
            });
        }

        public void Show()
        {
            if (_destroyed || _visible) return;
            var wasHidden = _hidden;
            _hidden = false;
            if (_loading || _hiding != 0)
            {
                if (wasHidden) _showAfterHide = true;
                return;
            }
            Load();
        }

        public void Hide()
        {
            if (_destroyed) return;
            _hidden = true;
            _visible = false;
            _showAfterHide = false;
            HideOwned();
        }

        private void HideOwned()
        {
            if (_slot.Owner != this) return;
            _hiding++;
            _hide(result =>
            {
                _hiding--;
                if (_destroyed && !_loading && _hiding == 0)
                    _slot.Owner = null;
                else if (!_destroyed && !_loading && _hiding == 0 && _showAfterHide)
                {
                    _showAfterHide = false;
                    Load();
                }
                if (!result.success) _cleanupFailed(result.FailureCode);
            });
        }

        public void Destroy()
        {
            if (_destroyed) return;
            _destroyed = true;
            _hidden = true;
            _visible = false;
            _showAfterHide = false;
            HideOwned();
        }
    }
}
