# Current desktop expansion stories

The complete roadmap remains in v2/ROADMAP.md and the audited feature matrix in v2/FEATURE_PARITY.md. This list records only the current bounded desktop checkpoint; it does not restart earlier work.

## A1 — A quiet native desktop companion

UX: Global shortcut, Home, tray or Mini → intentional dictation/real Notetaker workspace. Idle Mini is opt-in and static. Hover opens non-activating controls; More opens an explicitly interactive panel above the capsule. Escape/deactivation closes that panel. Unsupported calendars show useful connection information with no fake Connect button. Errors stay accessible; successful insertion stays silent.

- [x] Preserve local speech/model settings and fast ordinary dictation.
- [x] Implement Mini controls/panel, idle settings, native placement and cleanup.
- [x] Implement themed tray/device/profile controls and safe explicit replay policy.
- [x] Provide real Home metrics and opt-in retained-history actions without rewriting statistics.
- [x] Fix settings scroll ownership and reactive pause state.
- [x] Full regression 483/483; final non-typing UI checks 12/12; actual full-window light/dark captures.
- [x] One approved ~2-second real microphone check, stopped/deleted without recognition or insertion.
- [ ] Final physical foreground replay/clipboard/browser checks after Windows automation refused activation.
- [ ] Physical tray keyboard/hover/fullscreen/mixed-DPI checks and history dialogs/export walkthrough.

Do not start B–E before finishing the remaining A gates. See v2/DESKTOP_MILESTONE_A.md for measured scopes and manual steps.
