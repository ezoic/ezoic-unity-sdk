const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../../Runtime/Plugins/WebGL/EzoicGameSdk.jslib'), 'utf8');
const flush = () => new Promise(resolve => setImmediate(resolve));
const sdkFixture = (overrides = {}) => ({
    init: config => Promise.resolve({ environment: 'ezoic', mode: config.mode }),
    commercialBreak: options => { options.onStart(); return Promise.resolve({ success: true, watched: true }); },
    rewardedBreak: options => { options.onStart(); return Promise.resolve({ success: true, rewarded: true }); },
    showBanner: () => ({ success: true }),
    hideBanner: () => ({ success: true }),
    gameplayStart: () => ({ success: true }),
    gameplayStop: () => ({ success: true }),
    hasAdBlock: () => true,
    ...overrides
});

function harness(sdk = sdkFixture()) {
    const messages = [], scripts = [], timers = new Map();
    let now = 0, nextTimer = 0, appended = 0;
    const makeScript = () => {
        const listeners = new Map();
        return {
            addEventListener(name, fn) { listeners.set(name, fn); },
            removeEventListener(name, fn) { if (listeners.get(name) === fn) listeners.delete(name); },
            dispatch(name) { const fn = listeners.get(name); if (fn) fn(); }
        };
    };
    const context = {
        window: sdk ? { EzGameSDK: sdk } : {},
        document: {
            baseURI: 'https://game.example/index.html',
            getElementsByTagName: () => scripts,
            createElement: makeScript,
            head: { appendChild(tag) { appended++; scripts.push(tag); } }
        },
        URL,
        LibraryManager: { library: {} },
        mergeInto: Object.assign,
        UTF8ToString: value => value,
        SendMessage(receiver, method, json) {
            assert.equal(receiver, 'EzoicWebGLReceiver');
            assert.equal(method, 'OnEzoicWebMessage');
            messages.push(JSON.parse(json));
        },
        setTimeout(fn, ms) { const id = ++nextTimer; timers.set(id, { fn, at: now + ms }); return id; },
        clearTimeout(id) { timers.delete(id); }
    };
    vm.createContext(context);
    vm.runInContext(source, context);
    const library = context.LibraryManager.library;
    context.EzoicWebGLState = library.$EzoicWebGLState;
    return {
        context, library, messages, scripts, makeScript,
        get appended() { return appended; },
        init(mode = 0, cooldown = -1) {
            library.EzoicWebGL_Init('EzoicWebGLReceiver', mode, cooldown, 'https://cdn.example/gamesdk.js');
        },
        advance(ms) {
            now += ms;
            for (const [id, timer] of [...timers]) {
                if (timer.at <= now && timers.has(id)) { timers.delete(id); timer.fn(); }
            }
        },
        install(sdk) {
            const queued = context.window.EzGameSDK.cmd;
            context.window.EzGameSDK = sdk;
            for (const fn of queued) fn();
        }
    };
}

test('pre-init adblock query reports failure through the registered receiver', async () => {
    const h = harness();
    h.library.EzoicWebGL_HasAdBlock(4);
    await flush();
    assert.equal(h.messages.length, 1);
    assert.equal(h.messages[0].id, 4);
    assert.equal(h.messages[0].success, false);
    assert.equal(h.messages[0].adblock, false);
    assert.equal(h.messages[0].error, 'noParent');
});

test('init requires confirmed requested mode and forwards cooldown', async () => {
    let config;
    const h = harness(sdkFixture({ init: options => { config = options; return { environment: 'local', mode: 'test' }; } }));
    h.init(1, 17);
    await flush();
    assert.equal(config.mode, 'test');
    assert.equal(config.breakCooldownSec, 17);
    assert.equal(h.messages[0].success, true);
    assert.equal(h.messages[0].environment, 'local');
    assert.equal(h.messages[0].mode, 'test');
});

test('live rejects local simulation and old SDK without result mode', async () => {
    for (const result of ['ezoic', { environment: 'ezoic' }, { environment: 'local', mode: 'live' },
        { environment: 'ezoic', mode: 'test' }]) {
        const h = harness(sdkFixture({ mode: 'live', init: () => result }));
        h.init();
        await flush();
        assert.equal(h.messages[0].success, false);
        h.library.EzoicWebGL_CommercialBreak(1, 'midgame', 'auto');
        assert.equal(h.messages[1].error, 'noParent');
    }
});

test('environment fallback works only with explicit matching result mode', async () => {
    const h = harness(sdkFixture({ environment: 'ezoic', init: () => ({ mode: 'live' }) }));
    h.init();
    await flush();
    assert.equal(h.messages[0].success, true);
});

test('start precedes one terminal result and ignores duplicate or late start', async () => {
    let start;
    const h = harness(sdkFixture({ commercialBreak(options) {
        start = options.onStart;
        start(); start();
        return { then(resolve) { resolve({ success: true, watched: true }); resolve({ success: false }); } };
    } }));
    h.init();
    await flush();
    h.library.EzoicWebGL_CommercialBreak(7, 'preroll', 'video');
    await flush();
    start();
    const messages = h.messages.filter(m => m.id === 7);
    assert.deepEqual(messages.map(m => m.kind), ['start', 'result']);
    assert.equal(messages[1].watched, true);
});

test('visible ad has no wrapper deadline that resumes audio early', async () => {
    let end;
    const h = harness(sdkFixture({ commercialBreak(options) {
        options.onStart();
        return new Promise(resolve => { end = resolve; });
    } }));
    h.init();
    await flush();
    h.library.EzoicWebGL_CommercialBreak(9, 'midgame', 'auto');
    h.advance(120000);
    await flush();
    assert.deepEqual(h.messages.filter(m => m.id === 9).map(m => m.kind), ['start']);
    end({ success: true });
    await flush();
    assert.deepEqual(h.messages.filter(m => m.id === 9).map(m => m.kind), ['start', 'result']);
});

test('thrown and rejected calls settle once with internal and escaped message intact', async () => {
    const message = 'bad "quote" \\ slash\nnew line';
    for (const method of [() => { throw new Error(message); }, () => Promise.reject(new Error(message))]) {
        const h = harness(sdkFixture({ rewardedBreak: method }));
        h.init();
        await flush();
        h.library.EzoicWebGL_RewardedBreak(2, 'gold');
        await flush();
        const results = h.messages.filter(m => m.id === 2);
        assert.equal(results.length, 1);
        assert.equal(results[0].error, 'internal');
        assert.equal(results[0].message, message);
        assert.equal(results[0].rewarded, false);
    }
});

test('reward requires success and rewarded to both be boolean true', async () => {
    for (const result of [{ success: false, rewarded: true }, { success: true, rewarded: false },
        { success: true, rewarded: true }, { success: true, rewarded: 'true' }, {}]) {
        const h = harness(sdkFixture({ rewardedBreak: () => result }));
        h.init();
        await flush();
        h.library.EzoicWebGL_RewardedBreak(3, 'reward');
        await flush();
        const actual = h.messages.find(m => m.id === 3);
        assert.equal(actual.rewarded, result.success === true && result.rewarded === true);
    }
});

test('all non-break APIs forward values and settle with correlated results', async () => {
    let banner;
    const h = harness(sdkFixture({ showBanner: value => { banner = value; return { success: true }; },
        hasAdBlock: () => Promise.resolve(true) }));
    h.init();
    await flush();
    h.library.EzoicWebGL_ShowBanner(10, 728, 90, 'top');
    h.library.EzoicWebGL_HideBanner(11);
    h.library.EzoicWebGL_HasAdBlock(12);
    h.library.EzoicWebGL_GameplayStart();
    h.library.EzoicWebGL_GameplayStop();
    await flush();
    assert.deepEqual(JSON.parse(JSON.stringify(banner)), { width: 728, height: 90, anchor: 'top' });
    for (const id of [10, 11, 12]) assert.equal(h.messages.filter(m => m.id === id).length, 1);
    assert.equal(h.messages.find(m => m.id === 12).adblock, true);
    assert.equal(h.messages.filter(m => m.id === -1).length, 2);
});

test('script injects once, cmd queue resolves late SDK and no duplicate init result follows load', async () => {
    const h = harness(null);
    h.init();
    const loading = h.context.EzoicWebGLState.load('https://cdn.example/gamesdk.js');
    assert.equal(h.scripts.length, 1);
    assert.equal(h.appended, 1);
    h.install(sdkFixture());
    h.scripts[0].dispatch('load');
    await loading;
    await flush();
    h.advance(30000);
    assert.equal(h.messages.length, 1);
    assert.equal(h.messages[0].success, true);
});

test('existing script tag is reused', async () => {
    const h = harness(null);
    const tag = h.makeScript();
    tag.src = 'https://cdn.example/gamesdk.js';
    h.scripts.push(tag);
    h.init();
    assert.equal(h.appended, 0);
    h.context.window.EzGameSDK = sdkFixture();
    tag.dispatch('load');
    await flush();
    assert.equal(h.messages[0].success, true);
});

test('script onerror settles init once even if load and timeout arrive later', async () => {
    const h = harness(null);
    h.init();
    h.scripts[0].dispatch('error');
    await flush();
    h.context.window.EzGameSDK = sdkFixture();
    h.scripts[0].dispatch('load');
    h.advance(30000);
    await flush();
    assert.equal(h.messages.length, 1);
    assert.equal(h.messages[0].success, false);
    assert.equal(h.messages[0].error, 'internal');
});

test('missing script load is bounded at twenty seconds', async () => {
    const h = harness(null);
    h.init();
    h.advance(20000);
    await flush();
    assert.equal(h.messages.length, 1);
    assert.equal(h.messages[0].error, 'internal');
    assert.match(h.messages[0].message, /load timed out/);
});

test('SDK loading after initialization deadline never starts init work', async () => {
    const h = harness(null);
    let loaded, calls = 0;
    h.context.EzoicWebGLState.load = () => new Promise(resolve => { loaded = resolve; });
    h.init();
    h.advance(25000);
    loaded(sdkFixture({ init: () => { calls++; return { environment: 'ezoic', mode: 'live' }; } }));
    await flush();
    assert.equal(calls, 0);
    assert.equal(h.messages.length, 1);
    assert.equal(h.messages[0].success, false);
});

test('rejected initialization settles once', async () => {
    const h = harness(sdkFixture({ init: () => Promise.reject(new Error('init failed')) }));
    h.init();
    await flush();
    h.advance(30000);
    assert.equal(h.messages.length, 1);
    assert.equal(h.messages[0].error, 'internal');
});
