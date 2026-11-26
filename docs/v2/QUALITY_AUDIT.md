# Quality checkpoint — 26 November 2026

This is a bounded quality checkpoint after 0e9f081. The complete ultimate-quality milestone remains open.

## Scope and method

Preserved WPF and all inference modules. Applied BAWA's existing-app build/verify and distribution workflow, Microsoft Windows design guidance for native frame behavior and keyboard access, and Astryx's semantic surfaces, type hierarchy and repeated spacing. REA's source-analysis boundary was followed. Existing permitted Wispr observations in WISPR_FLOW_ANALYSIS.md and the supplied concept informed proportions and navigation. No renewed proprietary-code inspection or model research was needed.

## Fixed

- Removed the oversized duplicate All pages popup. Technical pages now share a compact Settings navigation column. Existing file transcription and saved history remain reachable.
- Rebuilt Home into history and metric columns. History-disabled mode explains local aggregate statistics and asks before enabling retention. Its unused search field is hidden.
- Applied neutral graphite surfaces, restrained teal, consistent card tokens and matching native frame borders. Preserved native caption buttons and resizing.
- Excluded Meeting activity from dictation words, speed, application charts and streaks. Added a persistence regression test. Legacy text-improvement totals explicitly disclose their broader scope in a tooltip.
- Made statistics reset transactional across aggregate tables.
- Bounded pending UI Automation work to one item. Failed probes now return unavailable rather than raising an AggregateException. Added recovery coverage. This does not terminate an unresponsive external COM provider.
- Assumed clipboard deliveries no longer enter successful dictation statistics or retained history. Confirmed ChatGPT delivery code remains unchanged.
- Removed editable-field names from newly emitted insertion diagnostics. Existing local logs were preserved.

## Evidence and observations

Release regression suite passes 268/268 with no skipped tests. Existing clipboard preservation, cancellation, storage migration and insertion tests remain enabled.

Actual WPF full-window captures are in artifacts/v2/quality-final-qa. Nineteen destinations were captured in each theme. All twenty existing destinations render in the smoke test. Home, Insights and General also have 760 × 640 window captures. Home's columns fit at this size. Settings uses the existing outer scroll viewer so lower destinations remain reachable by scrolling. Models is a long scrolling catalog, not a static fit-to-window page.

These isolated screenshots use an empty test store and its default Whisper configuration. No model was downloaded or silently changed. The personal development configuration remains Parakeet, CPU, automatic language and transcript history off. No synthetic statistics or private transcripts were included in these captures.

The separately approved two-second microphone run produced 39 level callbacks, peak 0.42523196, stopped capture and deleted its WAV files. Its full-pill-microphone.png is a real microphone-driven waveform. Other listening smoke frames use synthetic levels solely for geometry checks. One focus sample changed during the test and is inconclusive. A subsequent non-microphone overlay run retained its foreground window. These observations are not a replacement for physical hotkey and cross-application insertion tests.

## Prioritized remaining work

| Priority | Issue | Next verification |
| --- | --- | --- |
| P1 | Sustained active CPU/RAM/VRAM and new natural German/English latency measurements remain incomplete | Controlled manual dictation with process sampling and confirmed insertion timing |
| P1 | Physical Caps Lock, Escape, rich clipboard and cursor tests need repeating on this build | Notepad, Chrome, ChatGPT and VS Code matrix, including changed target and password fields |
| P1 | Full Settings reorganization is partial | Split model categories only after preserving current selection/save behavior, check every lower section and persistence interactively |
| P1 | Stuck UIA providers may leave background STA threads alive | Reproduce multiple permanently blocked providers and implement a bounded worker lifecycle without breaking timeout recovery |
| P1 | Scratchpad and separate Transforms workspace are absent | Implement real persistence and functional actions before adding navigation buttons |
| P2 | Dictionary/snippets search and complete edit/import/export UX are incomplete | Finish one feature at a time with real round-trip checks |
| P2 | App chart uses known executable display-name mappings, not installed icons | Resolve icons locally without reading browser content |
| P2 | Text improvements retain legacy combined scope | Introduce additive scoped counters without inventing historical breakdowns |
| P2 | Theme coverage for native message boxes, tray menus and expanded dropdown states is not fully verified | Inspect real menus/dialogs in both themes |
| P2 | Large lists still use existing nonvirtualized UI construction | Measure retained-history navigation before replacing list presentation |
| P2 | Multi-monitor mixed DPI, fullscreen placement and Snap Layout interaction remain unverified | Physical display test matrix |
| P2 | WinUI template grid tooling has not been ported to WPF | Add WPF bounds probes before declaring full visual completion |
| P2 | Installer signing and clean-machine install/uninstall not verified | Separate release gate, no automatic installation on the user's machine |

No new engine, model download, public service, MCP server or deployment was introduced.
