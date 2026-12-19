mergeInto(LibraryManager.library, {
    $EzoicWebGLState: {
        receiver: 'EzoicWebGLReceiver',
        ready: false,
        loading: null,
        send: function (id, kind, value) {
            var r = value || {};
            SendMessage(EzoicWebGLState.receiver, 'OnEzoicWebMessage', JSON.stringify({
                id: id, kind: kind, success: r.success === true,
                rewarded: r.success === true && r.rewarded === true,
                watched: r.watched === true, error: r.error || '',
                message: r.message || '', environment: r.environment || '',
                mode: r.mode || '', adblock: r.adblock === true
            }));
        },
        fail: function (err) {
            return { success: false, error: 'internal', message: String(err && err.message || err || 'SDK call failed') };
        },
        load: function (url) {
            var state = EzoicWebGLState;
            if (window.EzGameSDK && typeof window.EzGameSDK.init === 'function') return Promise.resolve(window.EzGameSDK);
            if (state.loading) return state.loading;
            state.loading = new Promise(function (resolve, reject) {
                var settled = false, tag, timer;
                var finish = function (err) {
                    if (settled) return;
                    if (!err && (!window.EzGameSDK || typeof window.EzGameSDK.init !== 'function')) return;
                    settled = true;
                    clearTimeout(timer);
                    if (tag) {
                        tag.removeEventListener('load', onload);
                        tag.removeEventListener('error', onerror);
                    }
                    if (err) reject(err); else resolve(window.EzGameSDK);
                };
                var onload = function () { finish(); };
                var onerror = function () { finish(new Error('Game SDK script failed to load')); };
                timer = setTimeout(function () { finish(new Error('Game SDK load timed out')); }, 20000);
                try {
                    var placeholder = window.EzGameSDK = window.EzGameSDK || { cmd: [] };
                    if (placeholder.cmd && typeof placeholder.cmd.push === 'function') placeholder.cmd.push(onload);
                    var src = new URL(url, document.baseURI).href;
                    var scripts = document.getElementsByTagName('script');
                    for (var i = 0; i < scripts.length; i++) {
                        if (scripts[i].src === src) { tag = scripts[i]; break; }
                    }
                    var fresh = !tag;
                    if (fresh) { tag = document.createElement('script'); tag.src = src; tag.async = true; }
                    tag.addEventListener('load', onload);
                    tag.addEventListener('error', onerror);
                    if (fresh) document.head.appendChild(tag);
                } catch (err) { finish(err); }
            });
            return state.loading;
        },
        run: function (id, method, options, starts) {
            var state = EzoicWebGLState, ended = false, started = false;
            var finish = function (result) {
                if (ended) return;
                ended = true;
                state.send(id, 'result', result);
            };
            // Only the core knows when a visible ad has actually closed.
            try {
                if (!state.ready || !window.EzGameSDK) {
                    finish({ success: false, error: 'noParent', message: 'SDK not initialized' });
                    return;
                }
                options = options || {};
                if (starts) options.onStart = function () {
                    if (started || ended) return;
                    started = true;
                    state.send(id, 'start', { success: true });
                };
                Promise.resolve(window.EzGameSDK[method](options)).then(function (result) {
                    if (method === 'hasAdBlock') finish({ success: true, adblock: result === true });
                    else finish(result || state.fail('Empty SDK result'));
                }, function (err) { finish(state.fail(err)); });
            } catch (err) { finish(state.fail(err)); }
        }
    },
    EzoicWebGL_Init__deps: ['$EzoicWebGLState'],
    EzoicWebGL_Init: function (receiver, mode, cooldown, url) {
        var state = EzoicWebGLState, ended = false, timer;
        var requested = mode === 1 ? 'test' : 'live';
        var finish = function (result) {
            if (ended) return;
            ended = true;
            clearTimeout(timer);
            state.ready = result.success === true;
            state.send(0, 'init', result);
        };
        try {
            state.receiver = UTF8ToString(receiver);
            timer = setTimeout(function () { finish(state.fail('Game SDK initialization timed out')); }, 25000);
            var config = { mode: requested };
            if (cooldown >= 0) config.breakCooldownSec = cooldown;
            state.load(UTF8ToString(url)).then(function (sdk) {
                if (ended) return;
                return Promise.resolve(sdk.init(config)).then(function (result) {
                    var environment = typeof result === 'string' ? result : result && result.environment || sdk.environment;
                    var actualMode = result && typeof result === 'object' ? result.mode : null;
                    var success = actualMode === requested &&
                        (environment === 'ezoic' || (requested === 'test' && environment === 'local'));
                    finish({ success: success, environment: environment, mode: actualMode,
                        error: success ? '' : (result && result.error || (actualMode !== requested ? 'internal' : 'noParent')),
                        message: success ? '' : 'Game SDK environment or mode unavailable' });
                });
            }).catch(function (err) { finish(state.fail(err)); });
        } catch (err) { finish(state.fail(err)); }
    },
    EzoicWebGL_CommercialBreak__deps: ['$EzoicWebGLState'],
    EzoicWebGL_CommercialBreak: function (id, position, format) {
        try { EzoicWebGLState.run(id, 'commercialBreak', { position: UTF8ToString(position), format: UTF8ToString(format) }, true); }
        catch (err) { EzoicWebGLState.send(id, 'result', EzoicWebGLState.fail(err)); }
    },
    EzoicWebGL_RewardedBreak__deps: ['$EzoicWebGLState'],
    EzoicWebGL_RewardedBreak: function (id, rewardName) {
        try { EzoicWebGLState.run(id, 'rewardedBreak', { rewardName: UTF8ToString(rewardName) }, true); }
        catch (err) { EzoicWebGLState.send(id, 'result', EzoicWebGLState.fail(err)); }
    },
    EzoicWebGL_ShowBanner__deps: ['$EzoicWebGLState'],
    EzoicWebGL_ShowBanner: function (id, width, height, anchor) {
        try { EzoicWebGLState.run(id, 'showBanner', { width: width, height: height, anchor: UTF8ToString(anchor) }); }
        catch (err) { EzoicWebGLState.send(id, 'result', EzoicWebGLState.fail(err)); }
    },
    EzoicWebGL_HideBanner__deps: ['$EzoicWebGLState'],
    EzoicWebGL_HideBanner: function (id) { EzoicWebGLState.run(id, 'hideBanner'); },
    EzoicWebGL_GameplayStart__deps: ['$EzoicWebGLState'],
    EzoicWebGL_GameplayStart: function () { EzoicWebGLState.run(-1, 'gameplayStart'); },
    EzoicWebGL_GameplayStop__deps: ['$EzoicWebGLState'],
    EzoicWebGL_GameplayStop: function () { EzoicWebGLState.run(-1, 'gameplayStop'); },
    EzoicWebGL_HasAdBlock__deps: ['$EzoicWebGLState'],
    EzoicWebGL_HasAdBlock: function (id) { EzoicWebGLState.run(id, 'hasAdBlock'); }
});
