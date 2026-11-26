# SonaBar 2.0 progress

## Foundation checkpoint — 26 November 2026

Phase A is partially complete. Branch sonabar-v2 starts from public main at 1aab875. The parent workspace was an empty Git repository. Recursive clone completed at the pinned submodule revisions. No local source checkout existed in this workspace. The installed SonaBar build was found separately and supplied native DLLs for baseline measurements.

Verified Release solution build with zero warnings and errors. All 247 xUnit tests passed. Existing isolated app smoke exited 0, created its test database under artifacts/v2/app-smoke and rendered all 19 pages with no page failures. Reviewed the real WPF-rendered compact screenshot. Its narrow dropdown navigation, blue readiness panel and large green recording button differ substantially from the requested v2 direction.

Added an opt-in benchmark entry point to NativeSmoke. It refuses missing models, verifies installed weights, records three recognition runs, transcripts, input hashes, process CPU time and working set. Tested existing Whisper Small and Parakeet engines on German and English synthetic audio. Full human speech corpus and insertion measurements remain pending.

BAWA routing, build-and-verify, test-windows-app and REA instructions were read. Microsoft winui plugin 0.7.1 and Astryx plugin 0.1.0 were installed from their official marketplaces. Instructions can be discovered automatically on the next turn. Relevant Microsoft migration, design and UI testing instructions were inspected directly during this session. Astryx instructions were read and their semantic token approach informs DESIGN_SYSTEM.md. Native implementation remains governed by BAWA and Microsoft. No third-party installation scripts were executed.

REA parsed the installed Wispr shortcut. Normal launch created processes, but the computer-use runtime returned no targetable Wispr window. Visible workflow analysis remains open. See WISPR_FLOW_ANALYSIS.md.

## Next checkpoint

Complete Wispr visible workflow inspection once its main window is targetable. Extend benchmark inputs to human speech, technical vocabulary, mixed language, corrections, noise and pauses. Measure complete app idle resources, overlay response and stop-to-insertion percentiles. Rebuild native dependencies from pinned source before release qualification. Phase B starts after reviewing those findings.


## Recording capsule checkpoint � 26 November 2026

Resumed a903c93. Implemented a 76 by 29 black capsule for preparation, recording and processing. Ten white microphone-driven bars use the supplied x positions and listening contour. Processing uses the supplied gray bar contour with subtle animation. Rendering updates are limited to 30 Hz and stop on idle or dismissal. Existing expanded success/error notices and quick actions remain accessible. Existing HWND nonactivation, DPI scaling and monitor positioning are reused.

Settings now accepts an explicit unmodified Caps Lock shortcut. Select Push to talk in the existing mode selector. The keyboard hook suppresses Caps Lock only while assigned and dispatches down/up once, with repeat suppression. Escape requests cancellation during active work. Added a regression test for Caps Lock validation and rejection of unmodified letter shortcuts.

Release build passed with zero warnings/errors. Initial existing suite passed 247/247 before the new test. Final suite passes 247/248, with the existing clipboard roundtrip test failing twice because RTF is null after restoration. No clipboard implementation was changed. This checkpoint is partial and not release-qualified.

Real app isolated smoke launches and exits 0. Smoke drives real overlay states using injected test levels, saves WPF content captures, and measures CPU after dismissal. Images are under artifacts/v2/screenshots/pill-idle.png, pill-listening.png and pill-processing.png. They show actual controls, with synthetic audio levels for reproducibility. Physical microphone animation, key delivery and full desktop insertion remain unverified.

The existing natural JFK English clip produced the expected words with Parakeet at a median 804 ms recognition time. Parakeet is the provisional candidate for subsequent testing based on measured speed and transcript agreement. Existing user defaults are not migrated at this checkpoint.

Wispr's visible Home and Insights control trees became accessible. Page refresh is asynchronous. Navigation exposes the requested sections, Insights has Your usage and Your voice tabs and desktop activity. An onboarding overlay was present. Screenshot capture returned the foreground Codex image despite the Wispr target, so that capture was excluded as Wispr evidence. Full visual and behavioral review remains incomplete.

## Desktop UI checkpoint — 26 November 2026

Resumed 492d739. Reused the WPF shell and all backend modules. Main window now has standard native caption controls and resizing, a 64-pixel navigation rail, and an All pages menu preserving all existing destinations and the on-top toggle. Light surfaces use warm off-white with teal actions. Dark surfaces use warm graphite and muted teal. This is an initial Phase C implementation.

Home uses the configured shortcut, engine status and actual locally retained history, grouped by local date, with search, copy and confirmed deletion. Empty private stores show an honest empty state. Insights uses persisted words, dictations, WPM and per-application word totals. The heatmap persists new daily counts independently of transcript retention. Historical daily activity cannot be reconstructed from old lifetime aggregates, so the UI explains when daily counting begins. Added SQLite table creation is additive. Reset statistics clears both aggregate tables.

Clipboard investigation reproduced intermittent missing HTML/RTF data. The final change removes redundant static clipboard image lookups while a captured OLE data object is being enumerated. All formats, including bitmap, are copied from the single captured source. Earlier experimental retries and native publishing were removed. The original roundtrip assertions remain, with an extra assertion that captured RTF is present before replacement. Two latest full regression runs pass 249/249. Because this failure was intermittent, further desktop stress verification is appropriate.

Added regression coverage for daily counts surviving restart with transcript history disabled and being cleared by Reset statistics. Updated theme tests to assert the requested native resizable shell and navigation. Build has zero warnings/errors. Existing isolated app smoke exits 0 and renders all 19 pages.

Reviewed Home and Insights content captures in light and dark and fixed clipped heatmap month labels. Pill processing color now uses exact #A0A0A0. Actual app control captures are under artifacts/v2/screenshots. They are WPF content renders from a launched app, with no native window chrome. Pill inputs remain synthetic test levels.

BAWA routing, native Windows chrome and layout guidance inform implementation. Existing Microsoft WinUI guidance informs semantics and migration boundaries. Astryx semantic surface/type consistency is applied through the existing palette. UI remains native WPF as documented in the architecture decision, preserving backend compatibility.

Phase B physical-key tests, Escape cancellation, live microphone level behavior, focus retention and actual Notepad/browser insertion remain unverified. These requirements prevent claiming Phase B complete. Phase C remains an initial milestone. No new model benchmark was run, and Parakeet remains the provisional engine candidate.

## Premium correction checkpoint — 26 November 2026

Implemented the supplied target's structure in native WPF. Rail buttons have no individual borders, use original vector paths, hover/focus feedback and subtle selected backgrounds. Native title-bar resizing and system caption buttons remain. The content now sits in a rounded surface over the warm window background. Light tokens use the requested #F1F0EB, #FAFAF8, #F0EFE9, #202020, #666666, #E5E3DB and #287B76. Dark cards retain warm graphite and muted teal.

Insights has Your usage and Your voice selectors with visible active underlining, three statistic cards and two side-by-side panels. WPM, changed-output count and total words are real stored values. Your voice shows speed, average duration, dictation count and language distribution. Activity has month labels, daily tooltips, current/longest streak, square calendar cells and a teal legend. Desktop chart tracks are custom borderless shapes. Empty usage category rows show zero. Existing nonempty usage uses actual application identifiers, with classification still pending.

A new additive improvement_totals table counts nonempty output that differs from original, including deterministic formatting. Existing retained history contributes to initial migration. Counts persist when transcript storage is disabled. Reset statistics resets this count. A regression test checks changed versus identical output and reset.

The global footer now shows a small status dot, actual engine readiness and the configured model name. Recording remains available through the global shortcut, tray and accessible Home recording action. Existing secondary pages remain in All pages. WPF backend and functional services were preserved.

Used BAWA design-from-app guidance for proportion, spacing, native icons and iterative screenshot review. The bundled measurement script failed in its PowerShell Add-Type dependency setup, so direct visual reference comparison and the supplied explicit tokens guided the correction. Microsoft design guidance informed keyboard access, native chrome and automation names. Astryx's actual instructions were reviewed and semantic token consistency applied within the existing native stack.

Added full-window PrintWindow captures including the native title bar, cropped to DWM visible frame bounds. Actual captured windows were visually inspected and refined. Evidence under artifacts/v2/screenshots includes full-Overview-Light.png, full-Overview-Dark.png, full-Statistics-Light.png, full-Statistics-Dark.png, full-pill-idle.png, full-pill-processing.png and full-pill-microphone.png. These replace earlier content-only screenshot limitations for this checkpoint.

The user explicitly approved a brief microphone test. The real AudioCaptureService captured locally for two seconds. 39 level callbacks arrived, peak RMS 0.40578014. The pill used these actual levels and a full-window capture was saved. Capture stopped and test WAV files were deleted. Report artifacts/v2/premium-review/microphone-check.json records capturingAfterStop=false. A separate overlay transition test recorded foreground retention=true in artifacts/v2/premium-layout/pill-focus.json.

Build passes with zero warnings/errors. All 19 existing destinations render with smoke exit 0. One complete regression run passed 250/250, including the new improvement count test. The subsequent run passed 249/250 with the existing intermittent clipboard RTF test failing again. The original test was preserved. This remains a release blocker. No benchmark or new speech engine was added.

Physical Caps Lock hold/release, Escape cancellation and actual Notepad/browser insertion remain unverified. The microphone verification directly started/stopped the real audio service, bypassing transcription and insertion. Resized and populated state visual review, broader DPI checks and application classification remain open. This is a visual correction milestone with outstanding core verification.

## Insertion reliability correction — 26 November 2026

Investigated actual development diagnostics following the reported red notification. Latest failed attempt at 15:33:42 UTC reached T1 and start_failed before T2, microphone start, transcription or paste. This localizes that failure to target capture/validation. Logs from earlier attempts show verified Chrome ProseMirror clipboard delivery. The failed attempt did not log the rejected provider identity, so its exact provider state cannot be reconstructed retrospectively.

Code inspection found that FocusedElementForWindow used a combined Document/Edit query and returned the first focused provider without checking editability. An outer browser Document could be selected ahead of its focused descendant editor and rejected as read-only. Capture now prioritizes the actual focused editable provider, queries Edit before Document, checks editability, and performs bounded retries in the same foreground window. Broad unfocused-first-field fallback was narrowed. Capture attempts now log provider/control identity and validation stage without transcript text.

Chrome, Edge, Firefox and ChatGPT use clipboard preference. Existing read-back verification and partial insertion checks are retained. Automatic browser delivery no longer accepts incomplete-prefix or opaque results as success. Switching to an unrelated foreground app blocks restoration rather than moving focus back. Failed target delivery retains text in the app without replacing the user's clipboard. Existing preserve/sequence protection wraps clipboard paste. Default profiles never press Enter.

The red notice now exposes its full text via automation name, tooltip and a wrapped details menu opened with the ellipsis. The menu supports explicitly copying the error. The visual design and speech engine were preserved.

The corrected independently launchable build is dist/SonaBar-2-Development/SonaBar.App.exe. It was published self-contained, launched as SonaBar 2.0 Development and startup reached ready. Latest suite passes 252/252, including strengthened opaque-result expectations and browser clipboard preference checks. Actual corrected Chrome/ChatGPT insertion awaits the requested manual retest. This checkpoint does not claim successful real-world delivery.

The earlier personal build preparation is included in this checkpoint. It isolates settings/models under LocalAppData/SilasNet/SonaBar2Development and uses an independent instance identity, without touching the installed launch-at-login entry. The installed profile already selected Parakeet. Earlier Whisper screenshots used isolated default smoke settings. Parakeet remains unchanged in the development profile.

Clipboard investigation reproduced correct native RTF/HTML bytes while .NET 10 GetData returned empty or zero-filled strings. Native reader evidence was captured in artifacts/v2/clipboard-native.trx. Native common-format publication, raw rich-format capture, snapshot sequence guards and exact native assertions avoid the affected managed read path. File-drop paths and bitmap pixels are also checked. Tests retain exact text/format expectations and add 20 repeated roundtrips plus separate-service preservation. Unknown clipboard formats retain the existing OLE path. A runtime-specific issue remains the observed boundary, without a claim that a particular upstream patch causes it.

The existing ZIP was created before this insertion correction and is superseded by the executable. It must be refreshed after manual acceptance. No additional speech benchmarks or models were introduced during this correction.
