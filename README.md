# Macro Deck Teams Plugin

Control Microsoft Teams meetings from Macro Deck — mute, camera, raise hand, screen share,
recording, chat, people and leave — with **live state** on your buttons.

Your buttons show what Teams is *actually* doing, including changes you make inside Teams
itself. Nothing is assumed or optimistic. Teams is never brought to the foreground and never
takes focus, and it all works while Teams is minimised or in compact view.

No second application and no licence required.

## Why UI Automation

Teams used to expose a local WebSocket API on port 8124. **Microsoft retired it on
30 June 2026** ([MC1266901](https://mc.merill.net/message/MC1266901)) and removed the
associated privacy setting with it. There is no supported replacement — Microsoft's guidance
points at Microsoft Graph, which is cloud-side and cannot touch your microphone mid-call.

This plugin uses Windows UI Automation instead. It addresses Teams' controls by their
`AutomationId` (`microphone-button`, `video-button`, …), which does not change with your
display language, and activates them with the UIA Invoke pattern, which works without focus.

It recovers everything the retired API did, and adds recording control, which the API could
only report on but never change.

## Requirements

- Macro Deck 2.15.0 or newer
- The **new** Microsoft Teams client, running on the same machine

## Setup

1. Install the plugin and restart Macro Deck.
2. Open the plugin configuration and tick **Allow Teams accessibility activation**.
3. Join a call. Hover the Teams icon in the Macro Deck toolbar to see whether a call was
   detected.

## Turning it on and off

The plugin configuration has an **Enable Teams integration** switch. Turning it off stops the
watcher, clears the variables and leaves Teams alone — no need to uninstall.

The toolbar icon shows that state at a glance: **full colour while enabled, grey while off**.
Whether you are currently in a call is reported in the icon's tooltip instead, since being
accidentally switched off is the more important thing to be able to spot.

Click the toolbar icon to open the configuration.

### Why step 2 is needed

Teams is built on a browser engine that only builds an accessibility tree once it believes
assistive software is running — until then it exposes no controls at all, and this plugin can
see nothing. To trigger it, the plugin briefly sets the Windows "screen reader present" flag
and immediately puts it back.

That flag is system-wide for the moment it is set, which is why it is opt-in rather than
silent. It only needs doing once per Teams launch: once Teams has built the tree, it keeps it
for the lifetime of the process.

If a real screen reader is already running, the plugin detects that and does nothing.

## Actions

| Action | Bindable variable |
|---|---|
| Toggle Mute | `teams_is_muted` |
| Toggle Camera | `teams_is_video_on` |
| Toggle Raise Hand | `teams_is_hand_raised` |
| Toggle Screen Share | `teams_is_sharing` |
| Toggle Recording | `teams_is_recording_on` |
| Toggle Chat Panel | |
| Toggle People Panel | |
| Send Reaction | configurable: Like, Love, Applause, Laugh, Surprised |
| Leave Call | |

## Variables

`teams_in_meeting`, `teams_is_muted`, `teams_is_video_on`, `teams_is_hand_raised`,
`teams_is_sharing`, `teams_is_recording_on`

Polled every 750 ms during a call and every 3 seconds otherwise, so there is essentially no
cost when you are not in a meeting.

### Shared meeting variables

During a Teams call the plugin also writes a platform-neutral set, so one button layout can
serve Teams, Zoom and Google Meet:

`meeting_platform` (`teams`), `meeting_in_meeting`, `meeting_is_muted`, `meeting_camera_on`

These are only written during an active call, and are only cleared if Teams is the platform
currently holding them — leaving a Teams call will not stomp on an in-progress Zoom or Meet
call.

## Events

**Teams meeting state changed** — fires when a tracked field changes, with the field name as
the event parameter (`in_meeting`, `is_muted`, `is_video_on`, `is_hand_raised`, `is_sharing`,
`is_recording_on`), so you can bind a button to one specific transition.

## Language calibration

Finding controls is language-independent, but Teams reports mute and camera state *only*
through the button's label, which is translated. English is built in.

For any other language: join a call, make sure you are **unmuted, camera off, hand down**,
then press **Calibrate from current state** in the plugin configuration. The plugin records
what those inactive labels look like in your language, and treats any other label as the
active state. One capture covers every control — it does not need to see both labels.

## Known limitations

- **Background blur has no action.** There is no blur control in the meeting toolbar; it lives
  behind the "More" menu, which has not been mapped.
- **Requires the accessibility activation above.** Without it Teams exposes nothing.
- UI Automation is a supported Windows API, but Teams' internal control IDs are not a
  contract. They have been stable, but Microsoft could rename them in any update.

## Credits

Uses [FlaUI](https://github.com/FlaUI/FlaUI) for UI Automation.
