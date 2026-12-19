using System;
using System.Collections.Generic;

namespace Ezoic.Ads.WebGL
{
    internal sealed class WebGLRequests
    {
        private sealed class Request
        {
            public Action Started;
            public Action<GameSdkResult> Completed;
            public bool PausesAudio;
            public bool HasStarted;
        }

        private readonly Dictionary<int, Request> _pending = new Dictionary<int, Request>();
        private readonly Func<bool> _readPause;
        private readonly Action<bool> _writePause;
        private int _nextId;
        private int _audioUsers;
        private bool _previousPause;

        public WebGLRequests(Func<bool> readPause, Action<bool> writePause)
        {
            _readPause = readPause;
            _writePause = writePause;
        }

        public int Add(Action<GameSdkResult> completed, Action started = null, bool pausesAudio = false)
        {
            var id = checked(++_nextId);
            _pending.Add(id, new Request { Completed = completed, Started = started, PausesAudio = pausesAudio });
            return id;
        }

        public void Cancel(int id)
        {
            if (!_pending.TryGetValue(id, out var request)) return;
            // Retain cleanup until the SDK closes an ad that may still be on screen.
            request.Started = null;
            request.Completed = null;
        }

        public void Receive(GameSdkResult result)
        {
            if (result == null || !_pending.TryGetValue(result.id, out var request)) return;
            if (result.kind == "start")
            {
                if (request.HasStarted) return;
                request.HasStarted = true;
                if (request.PausesAudio)
                {
                    if (_audioUsers++ == 0) _previousPause = _readPause();
                    _writePause(true);
                }
                request.Started?.Invoke();
                return;
            }
            if (result.kind != "result") return;
            _pending.Remove(result.id);
            if (request.HasStarted && request.PausesAudio && --_audioUsers == 0)
                _writePause(_previousPause);
            request.Completed?.Invoke(result);
        }
    }
}
