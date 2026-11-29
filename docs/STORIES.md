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


## B1 — Measured Insights and private Highlights

User explicitly authorized B; the earlier A physical gates remain tracked.

- [x] Preserve statistics and receipt/outcome exclusions; additive future stage/language aggregates.
- [x] Period-aware Voice Profile, sample/coverage labels, personal typing comparison and explicit optional calibration.
- [x] Original native Highlights, four periods/five themes/three high-resolution formats, preview/export/copy command.
- [x] 500/500 regression; 47/47 populated and empty UI checks; native light/dark screenshots and process-restart receipt persistence.
- [ ] Physical clipboard-image paste/file-picker walkthrough and mixed-DPI/high-contrast review.

Stop after B. C–E remain deferred.


## C1 — Explicit local coding vocabulary

- [x] Opt-in app-scoped settings, one approved local Git index, exclusions/bounds and metadata reuse.
- [x] Conservative unique evidence, personal precedence and explicit technical/file correction markers.
- [x] Restricted signed VS Code snapshot handoff; actual extension host/provider and contract checks.
- [x] No automatic command submission; multiline/control editor/terminal delivery refusal.
- [x] 539 regression tests; 15 coding/49 Insights native checks; measured index/correction overhead and actual screenshots.
- [ ] Physical German/English/mixed coding insertion, full interactive IDE handoff and mixed-DPI/high-contrast walkthrough.

Stop at C checkpoint. D/E and homeserver deferred.
