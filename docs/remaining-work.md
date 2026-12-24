# Remaining work

Written 2026-12-25 for whoever continues, person or agent. Read [AGENTS.md](../AGENTS.md) first. Take one task at a
time, delete it here when it is done, and write new facts about Teams into `AGENTS.md`.

## Where things stand

The plugin is complete for its planned scope and not published.

| Checked | How |
| --- | --- |
| Build, 136 tests, publication validation, conformance (39 passed, 0 failed, 11 skipped) | locally, SDK and CLI 3.1.2 |
| All eight actions, states, widget, error message, calibration dialog | live, Macro Deck 3.1.2, plugin started with `macrodeck-plugin run` |
| Teams in English and, with calibration, in German | live, Teams 26334.1708.5530.6563, personal account |
| Normal and minimized meeting window, sharing a window, leaving while sharing | live |
| Raise hand pinned to the toolbar | live, before the last changes |

Every live call was a meeting with one person in it. Nothing below has been tested.

## Ground rules for agents

- Ask the user before joining or leaving a call, pressing anything in a call with other people, changing a Teams
  setting, pairing with their Macro Deck, pushing, opening a pull request, releasing or uploading.
- Use a meeting without other people unless the user arranges someone. Join with microphone and camera off.
- Note every setting before changing it, and restore it. Work in a Macro Deck folder of your own and delete it after.
- Never press the "Meet now" button of a chat: it can ring people.
- `macrodeck-plugin test` runs the real actions. Leave all calls first.
- Do not save window titles, names or chat text in files, logs or commits.
- A behaviour fix needs a test that fails without it. `FakeTeams` and `Readings` in the test project imitate the live
  client: teach them the new behaviour first.
- No AI attribution in commits or pull requests.

## Before a release

### 1. Review the latest changes independently

Everything up to `a508342` had an independent review. `git diff a508342..9e8931e` has not. Give it to a reviewer who did
not write it. Look hardest at:
- `UiaTeamsAutomation.Leave`: it answers the Teams confirmation by finding the one button that has the text of the Leave
  button. Can it press anything else? What if the texts differ in some language?
- `TeamsStateReader.ReadSharing`: "not shared" is recognized by the share button having a description.
- `TeamsStateReader.Anchor`: the Teams timer counts only when its text has changed since the last reading.
- `CallStatusWidget`: late icons, disposing a session while they load, tiles requested before registration returned.

Done when no substantive finding is open and build, tests and conformance pass.

### 2. Call with a second person

Needs the user and one more person or account. Check, in the normal and the minimized window:
- The Teams timer starts. The widget and `teams_call_duration` follow it, also after minimizing for a minute and
  restoring. One jump when the timer appears is expected.
- Microphone turned off by the organizer: the action reports that Teams has turned the button off.
- The other person ends the meeting, or removes you: `call-ended` fires once with a sensible duration, and no
  "controls cannot be read" issue appears. Look for a survey or "you left" page after the call.
- Waiting in the lobby is not a call.
- Reactions and the raised hand are visible to the other person. Teams gives no way to read a reaction back.

### 3. Direct and group calls

Only meetings were tested. Repeat every action in a one-to-one call and a group call, incoming and outgoing. The toolbar
may differ, for example no Raise hand or reactions. While it rings, `teams_status` must not be `in_call`.

### 4. Two calls at once

Hold one call and take another. The README says the plugin stays with the call it saw first. Confirm it, including Leave,
and that the second call is followed after the first ended. If users would expect the active call instead, find out how
Teams marks the held one before changing the rule in `TeamsStateReader.PickCallWindow`.

### 5. Work or school account

Tested with a personal account only. Work accounts have other toolbars and policies. Run the core actions and read the
labels. English texts that differ belong in `TeamsLabels.English`.

### 6. Install the packed plugin

So far it ran only through `macrodeck-plugin run`. Build the package, install it in Macro Deck like a user, and check
start, restart of Macro Deck, switching the integration off and on, calibration while it is switched off, and uninstall.
If possible repeat on Macro Deck 3.1.0, because the manifest promises `>=3.1.0` and only 3.1.2 was used.

### 7. Variables and events inside Macro Deck

Both are covered by tests, but were not used in the app. Show variables in a button label, and start an automation from
each event. Check that `duration` can be used there and is missing without an error when the start is unknown.

### 8. Issue "Teams controls cannot be read"

Never seen live. Sign out of Teams, wait more than 10 seconds, and check that the issue appears, that its text helps, and
that it goes away after signing in.

### 9. Look and feel on other screens

Widget and buttons in the light theme, in 2x1, 1x2 and 2x2, on the Companion app or web client, and on a hardware deck if
there is one.

### 10. Store listing

- 3 to 5 screenshots, PNG, exactly 1920x1080, real UI, no personal data: deck in a call, states side by side, variables,
  calibration. The Macro Deck plugin creator skill has a guide and a compose script.
- Take the README badge from the Creator Portal and compare it with the one in the README.
- Declare AI-generated assets in the portal: the manifest says `generatedAssets: true` because of the plugin icon.
- Read the Creator Guidelines again. Version 8 was checked on 2026-12-25.

### 11. Bring v3 to the repository and release it

Decided by the user on 2026-12-25: the first v3 release is **1.0.0**. The tag `v1.0.0` exists from the Macro Deck 2 plugin
(commit `ea8d701`) and may be overwritten, because that version was hardly used. Move the tag only as part of the release, on the
commit that is released, and only that tag. Check first that `ea8d701` is still reachable from a branch.

Still open, for the user: **how v3 replaces v2.** `main` holds the Macro Deck 2 plugin. This branch has its own history, so
GitHub cannot open a normal pull request between them. Options: keep v2 in a `v2` branch and make this branch the default,
or merge once with `--allow-unrelated-histories`. Never force-push `main`.

Then: CI has never run, because it starts only for pull requests and pushes to `main`. Let it pass, check that the pinned
action versions are current, and check the workflow inputs against the current publish workflow. Publishing a GitHub
release uploads to the Creator Portal, so it needs the user's explicit approval.

## Later, optional

- **Recording.** Left out because no licensed account was available. The contract shared with the sibling Zoom and Meet
  plugins reserves the action `recording` (`toggle`, `start`, `stop`), the states `recording`, `not-recording`,
  `unavailable` and the variable `teams_is_recording_on`. Without a license the button is `recording-button`, name
  `Record`. How it looks while recording is unknown.
- **More languages without calibration.** `TeamsLabels` can hold known texts of other languages. German, as read live:
  microphone `Mikrofon wieder aktivieren` (muted) and `Mikrofon stummschalten`, camera `Kamera aktivieren` (off) and
  `Kamera ausschalten`.
- **Translations of the plugin itself.** Only English `Strings.resx` exists.
- **Hand calibration for both layouts.** Pinning Raise hand changes the text that is read, so users of other languages
  have to calibrate again. The flow could learn both.

## When a Teams update breaks something

Dump the controls of a call first: AutomationId, name, description, Invoke, expand state, for the normal window, the
compact view, the open reaction menu, the open share picker and while sharing. Compare with `Readings.cs`, update it, then
fix the code. Ids, press methods and the description texts have all changed between versions before.
