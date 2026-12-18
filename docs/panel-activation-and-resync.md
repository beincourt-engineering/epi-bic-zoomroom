# Zoom Room activation and resync from the touch panel

Status: **agreed as proposed (Chris, 2026-12-04)**. Plug-in side built on `csv-zoom-panel-activation`
(not pushed); panel side in progress.

Decisions (2026-12-04):
1. Anyone may activate while the room is not activated; Unpair and Restart sit in the technician view.
   No technician PIN for now.
2. The connection card lives in the long-press technician view.
3. Test on JSC whether a pairing made from the panel survives a processor reboot straight after
   activation, then decide how to save it.
4. Restart Zoom Room PC is included.

## Why

Alaska's activation codes arrive only when the team is on site (Chris, 2026-12-04, while building the
Nesbett 204 config). Today a room with no code, or a used or refused one, can be paired only from the
processor console (`pairZoomRoom <code>`). Chris wants:

1. a way to **activate the Zoom Room from the panel** when the room is not, or has never been,
   activated;
2. **buttons for quick attempts to get the ZRC SDK resynced** with the room's Zoom Room.

## What the code does today (read from `.54`, 2026-12-04)

- **Startup** (`ZrcSdkController.StartupPair`):
  - uses the stored pairing if the SDK has one;
  - otherwise uses the configured `activationCode`;
  - otherwise logs that `pairZoomRoom` is needed and stops. Nothing pairs the room after that.
- **Reconnect loop:** one loop that never gives up (5, 10, 20, 30 s, then every 60 s). It only ever
  calls `RetryToPairRoom`, so it can't help a room that has never been paired. **A code is never
  retried.**
- **Where the state goes:** the pairing problem text sits in the `SdkConnectionMonitor` Message, which
  goes to monitoring only. The panel's `commMonitor` payload has no Message, and `ZoomRoomMessenger`
  sends nothing until the room is connected. **The panel never learns why the Zoom Room is offline.**
- **Saved state:**
  - the SDK keeps the pairing in `/user/zrcsdk/ZRCSDK.conf`, written only on Dispose;
  - the plug-in keeps a hash of the code that last paired the room, so a code isn't reused;
  - nothing is written back to the Essentials config.
- **SDK wrapper calls available but unused:** `UnpairRoom`, `RestartZoomRoomOS`, `WakeZoomRoomUp`,
  `GetConnectionState`, `Uninitialize`.
- **Known limits:**
  - pairing needs a route to Zoom's cloud (100006000 is a timeout with no internet, not a refusal);
  - SDK calls made inside an SDK callback fail;
  - several rooms asking at once give false refusals.

## Proposal

### A. Plug-in (epi-bic-zoomroom): connection state and actions on the panel

**A new Mobile Control messenger** at `/device/<zoomRoomKey>/connection/...`. It is registered at
start-up and works **whether or not the room is connected**.

State message `zoomRoomConnection`:

| Key | Meaning |
|---|---|
| `connection` | `connected`, `connecting`, `disconnected` (from `GetConnectionState` and the controller) |
| `pairing` | `paired`, `notActivated` (no stored pairing and no usable code), `pairing` (a request is out), `refused`, `noInternet` |
| `message` | the same plain-language problem text the monitor already builds, e.g. "Activation code was refused" |
| `lastResultCode` | the last Zoom pair result code (for support) |
| `lastAttemptAt` | when the last pair or reconnect was tried, as ISO UTC (the panel shows local time) |
| `nextRetryAt` | when the loop tries again, as ISO UTC, or null when it has stopped or the room is connected |
| `codeConfigured` / `codeUsed` | whether config holds a code, and whether that code already paired this room |
| `activationCode` / `lastCodeSent` | the configured code, and the code most recently sent to Zoom (null when none) |
| `lastAction` / `lastActionResult` / `lastActionAt` | the last panel action (`activate`, `reconnectNow`, `unpair`, `restartZoomRoom`), its result (`sent`, `invalidCode`, `busy`, `notPaired`, `notConnected`, `failed`) and when, as ISO UTC |

The object rides the Zoom Room's device state as `zoomRoomConnection` (path `/device/<zoomRoomKey>`).
It is sent on `/fullStatus`, on `/connection/status`, after every panel action, and whenever the
controller's pairing facts change.

Actions:

| Action | Does |
|---|---|
| `/connection/activate {value: code}` | Calls `PairWithActivationCode`. Before sending, checks the code is 16 digits (dashes and spaces allowed). Arms the same no-answer timer startup uses, and refuses while another pair request is out |
| `/connection/reconnectNow` | Runs one `RetryToPairRoom` immediately, outside the backoff (`notPaired` when there is no stored pairing, `busy` when a request is out). While the room is marked connected it runs the health probe instead, which finds and repairs a silent drop |
| `/connection/unpair` | `UnpairRoom`. Then the room shows `notActivated` until a new code is entered |
| `/connection/restartZoomRoom` | `RestartZoomRoomOS`. Works only while the SDK can reach the room (`notConnected` otherwise) |

Rules:

- The code is never logged in full (last 4 digits only) and never written to the config. A code works
  once; what matters afterwards is the SDK's stored pairing.
- After a successful pair from the panel, the plug-in writes the code hash as it does today.
- The SDK saves the pairing only on Dispose, so a power cut straight after activation could lose it
  (next start fails with 5002). See open decision 3.
- `forceRepairZoom` stays a console command. The README is corrected: it re-pairs with the configured
  code and does **not** clear stored credentials.

### B. Panel (beincourt-pv2-react-app)

**1. Activation prompt, visible to anyone.** When `pairing` is `notActivated` or `refused`:
- a banner on the video-call screen reads "Zoom Room not activated" with an **Activate** button;
- the button opens a 16-digit keypad (shown as XXXX-XXXX-XXXX-XXXX) and sends
  `/connection/activate`;
- the panel shows "Activating…" until the state changes, then either "Activated" or the `message`
  text, e.g. "Code refused - get a new code from the Zoom admin portal" or "No internet route to Zoom".

**2. Zoom Room connection card** in the hidden technician view (long-press the logo, today's
VersionInfoModal). The card shows the state, the message, the last attempt and the next retry, with
these buttons:
- **Reconnect now**;
- **Enter activation code** (the same keypad);
- **Unpair**, behind a confirmation;
- **Restart Zoom Room PC**, behind a confirmation.

**3. Readiness.** The start-up overlay must not wait on a Zoom Room that has never been activated. It
should show "Zoom Room not activated" and let the room run without video conferencing. This is checked
in the room plug-in's readiness. If it already treats an offline codec that way, no room change is
needed.

### C. Delivery in pieces (each tested on JSC first, then pinned on Nesbett 204)

1. **Plug-in piece 1:** the connection messenger and state, `activate` and `reconnectNow`; the README
   fix; unit tests for code checking and the state mapping.
2. **App piece 1:** activation banner and keypad; the technician card with Reconnect now and Enter
   code.
3. **Piece 2, plug-in + app:** Unpair and Restart Zoom Room PC, behind confirmations.
4. **Piece 3, only if 1-2 are not enough on hardware:** a "Restart SDK" button (`Uninitialize` then
   `Initialize` on the same instance). Not verified that the wrapper supports this, so it is tried on
   JSC first.

## Open decisions for Chris

1. **Who can activate:** the proposal shows the activation prompt to anyone when the room isn't
   activated, and puts Unpair and Restart behind the hidden technician view. There is no real
   technician PIN today: the preset PIN modal doesn't check the PIN. Is a real tech PIN wanted now, or
   later?
2. **Where the card lives:** the long-press technician view (proposed), or a new Settings page.
3. **Saving the pairing:** after a panel activation, should the plug-in force the SDK to save at once
   (if the wrapper allows a save without a full Dispose), or rely on a clean shutdown? Proposed: test on
   JSC whether a pairing survives a processor reboot straight after activation, then decide.
4. **Restart Zoom Room PC:** include it in piece 2 (proposed), or leave it out.

## Not covered

- Getting codes from Zoom's admin portal: still done by a person.
- Teams, Webex or softCodec rooms.
- Pushing codes from Court Central or Construct. Possible later through the same `activate` action.

## As built: plug-in (2026-12-04, branch `csv-zoom-panel-activation`)

- `src/Controller/PanelPairing.cs`: pure rules (code check and masking, state names, panel words, the
  `PanelConnectionState` JSON object). Compiled into the test project.
- `src/Controller/ZrcSdkController.cs`: keeps the pairing facts without SDK calls (stored pairing,
  last result, unanswered request, last attempt, next retry, refusal text) and raises
  `PairingStatusChanged`. New `ActivateFromPanel`, `ReconnectNow`, `UnpairFromPanel`,
  `RestartZoomRoomFromPanel`; `Unpair` now clears the stored-pairing fact.
- `src/ZoomRoom.PanelPairing.cs`: the device-level calls the messenger uses.
- `src/MobileControlMessenger/ZoomRoomConnectionMessenger.cs`: the actions and the
  `zoomRoomConnection` state; registered beside `ZoomRoomMessenger`, answers whether or not the room is
  connected.
- Tests: `tests/PanelPairingTests.cs` (codes, state mapping, JSON keys), and the five new controller
  methods added to `ControllerAbstractionTests`.

