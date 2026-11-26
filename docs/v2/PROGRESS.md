# SonaBar 2.0 progress

## Foundation checkpoint â€” 26 November 2026

Phase A is partially complete. Branch sonabar-v2 starts from public main at 1aab875. The parent workspace was an empty Git repository. Recursive clone completed at the pinned submodule revisions. No local source checkout existed in this workspace. The installed SonaBar build was found separately and supplied native DLLs for baseline measurements.

Verified Release solution build with zero warnings and errors. All 247 xUnit tests passed. Existing isolated app smoke exited 0, created its test database under artifacts/v2/app-smoke and rendered all 19 pages with no page failures. Reviewed the real WPF-rendered compact screenshot. Its narrow dropdown navigation, blue readiness panel and large green recording button differ substantially from the requested v2 direction.

Added an opt-in benchmark entry point to NativeSmoke. It refuses missing models, verifies installed weights, records three recognition runs, transcripts, input hashes, process CPU time and working set. Tested existing Whisper Small and Parakeet engines on German and English synthetic audio. Full human speech corpus and insertion measurements remain pending.

BAWA routing, build-and-verify, test-windows-app and REA instructions were read. Microsoft winui plugin 0.7.1 and Astryx plugin 0.1.0 were installed from their official marketplaces. Instructions can be discovered automatically on the next turn. Relevant Microsoft migration, design and UI testing instructions were inspected directly during this session. Astryx instructions were read and their semantic token approach informs DESIGN_SYSTEM.md. Native implementation remains governed by BAWA and Microsoft. No third-party installation scripts were executed.

REA parsed the installed Wispr shortcut. Normal launch created processes, but the computer-use runtime returned no targetable Wispr window. Visible workflow analysis remains open. See WISPR_FLOW_ANALYSIS.md.

## Next checkpoint

Complete Wispr visible workflow inspection once its main window is targetable. Extend benchmark inputs to human speech, technical vocabulary, mixed language, corrections, noise and pauses. Measure complete app idle resources, overlay response and stop-to-insertion percentiles. Rebuild native dependencies from pinned source before release qualification. Phase B starts after reviewing those findings.


## Recording capsule checkpoint — 26 November 2026

Resumed a903c93. Implemented a 76 by 29 black capsule for preparation, recording and processing. Ten white microphone-driven bars use the supplied x positions and listening contour. Processing uses the supplied gray bar contour with subtle animation. Rendering updates are limited to 30 Hz and stop on idle or dismissal. Existing expanded success/error notices and quick actions remain accessible. Existing HWND nonactivation, DPI scaling and monitor positioning are reused.

Settings now accepts an explicit unmodified Caps Lock shortcut. Select Push to talk in the existing mode selector. The keyboard hook suppresses Caps Lock only while assigned and dispatches down/up once, with repeat suppression. Escape requests cancellation during active work. Added a regression test for Caps Lock validation and rejection of unmodified letter shortcuts.

Release build passed with zero warnings/errors. Initial existing suite passed 247/247 before the new test. Final suite passes 247/248, with the existing clipboard roundtrip test failing twice because RTF is null after restoration. No clipboard implementation was changed. This checkpoint is partial and not release-qualified.

Real app isolated smoke launches and exits 0. Smoke drives real overlay states using injected test levels, saves WPF content captures, and measures CPU after dismissal. Images are under artifacts/v2/screenshots/pill-idle.png, pill-listening.png and pill-processing.png. They show actual controls, with synthetic audio levels for reproducibility. Physical microphone animation, key delivery and full desktop insertion remain unverified.

The existing natural JFK English clip produced the expected words with Parakeet at a median 804 ms recognition time. Parakeet is the provisional candidate for subsequent testing based on measured speed and transcript agreement. Existing user defaults are not migrated at this checkpoint.

Wispr's visible Home and Insights control trees became accessible. Page refresh is asynchronous. Navigation exposes the requested sections, Insights has Your usage and Your voice tabs and desktop activity. An onboarding overlay was present. Screenshot capture returned the foreground Codex image despite the Wispr target, so that capture was excluded as Wispr evidence. Full visual and behavioral review remains incomplete.
