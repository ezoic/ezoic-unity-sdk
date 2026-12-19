# WebGL tap game

Import the **WebGL Integration** sample in Unity Package Manager, or copy
`EzoicWebGLDemo.cs` into your project's Assets folder. Create an empty scene,
attach the script to an empty GameObject, set your Ezoic domain in the Inspector,
and include the scene in a WebGL build. It uses Unity IMGUI only: no UI package,
prefab, scene asset, or input package is needed.

Press **Play game**, then tap for points. The game runs in the Editor too, but
ad initialization requires a WebGL player served over HTTP(S).

## Explicit test and live modes

**Use TEST mode** defaults to checked and the page displays **TEST**. Initialize
ads after choosing the mode. The SDK's first initialization owns the page-wide
mode: reload the whole page to change it. Use this sample as the only SDK init
owner; do not initialize a different mode in another script first.

Test ads demonstrate the flow and are not live impressions or evidence of live
demand. Live use requires an approved Ezoic publisher domain, its real host-page
integration, and a deployed `gamesdk.js` that explicitly supports and echoes
`mode: "live"` or `mode: "test"`. A legacy script that ignores mode is rejected.
Do not bypass that failure or label its simulated result as live.

`WebBreakCooldownSeconds` is the minimum time between applicable ad breaks;
this sample uses 30 seconds. An early break can fail with `adCooldown`.

## Host page

Use the publisher's actual Ezoic consent setup on the **host page**, including
the CMP scripts supplied by Ezoic (commonly `https://cmp.gatekeeperconsent.com/min.js`
and `https://the.gatekeeperconsent.com/cmp.min.js`). Keep the CMP ordering and
attributes from your publisher setup; the Unity native CMP API does not install
a web CMP.

Load the approved publisher's standalone integration before the Game SDK:

```html
<script async src="https://www.ezojs.com/ezoic/sa.min.js"></script>
<script>
  window.ezstandalone = window.ezstandalone || {};
  ezstandalone.cmd = ezstandalone.cmd || [];
  ezstandalone.cmd.push(function () {
    ezstandalone.showAds();
  });
</script>
<script src="https://www.ezojs.com/ezoic/gamesdk.js"></script>
```

Use the domain's approved setup instructions if they specify a different
standalone script host or additional attributes. The Unity bridge can load
`gamesdk.js` when absent; it does not replace the host CMP, publisher approval,
or `ezstandalone.showAds()`.

For an embedded Unity player, mark the game iframe on the publisher parent:

```html
<iframe data-ez-game src="/unity-game/index.html"
        title="Tap game" allow="autoplay; fullscreen"></iframe>
```

The parent needs the CMP and standalone setup. The Unity player's bridge loads
the Game SDK inside the game iframe if needed. The `data-ez-game` marker is required
for the Game SDK parent/child handshake. Follow the publisher setup for permitted
origins and iframe restrictions. For a top-level player, put the host scripts in
your WebGL HTML template.

## Ad and reward rules

- **Take an ad break** requests an interstitial.
- **Watch an ad for +10 points** is the only reward offer. The player opts in.
  The score gains ten points only in `OnUserEarnedReward`, once per request.
  Loading, showing, dismissing, or failing an ad grants no points.
- WebGL `Load(0, ...)` prepares a single-use handle, not a prefetched ad.
  `Show()` requests the auction. The web flow does not use mobile ad unit IDs.
- One lock covers loading and showing both ad types. Repeated clicks cannot
  issue a second show while a break is pending.
- `OnShown` saves the game's play/pause state and stops gameplay. Dismissal or
  show failure restores that state. Failure before an ad starts leaves the
  original state intact. The sample never writes `AudioListener.pause`; the SDK
  restores its own saved audio state.
- Destroying the scene detaches events, destroys handles, ignores late callbacks,
  and cannot grant further rewards. A late load destroys its returned handle.

Missing fill, an ad blocker, cooldown, timeout, or another error is a valid
recovery path: the player can keep playing without a new reward. Successful init,
a loaded handle, or an error recovery does not prove any live demand served.

The existing Basic Integration sample and native APIs remain available for
Android and iOS; this sample demonstrates the WebGL host contract.

## Manual check

1. Run a WebGL build in TEST mode; initialize and check the visible mode label.
2. Start the game, tap, request a break, and confirm play resumes afterward.
3. Pause the game before a break; confirm it stays paused afterward.
4. Accept the reward offer; confirm exactly ten points arrive from the earned
   event, with no extra points on dismissal.
5. Request another break too soon, or block the ad scripts; confirm the game
   remains usable and no reward appears on failure.
6. Reload to change mode. Verify the approved host's real ad events separately;
   test mode is never proof of live delivery.

## Automated game checks

From the package repository, with .NET 8 installed:

```sh
dotnet run --project tools~/webgl-sample-tests~/SampleTests.csproj
```

This runner executes the actual sample class with small Unity and SDK event
doubles. It checks game state, exact reward points, failure recovery, duplicate
requests, and late callbacks after destruction. It does not test browser ad
delivery; run the WebGL build for that.
