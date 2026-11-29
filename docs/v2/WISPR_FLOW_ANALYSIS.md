# Wispr Flow analysis

## Evidence and scope

REA evidence ev_78c47c591298ca68a30196fe39754084047d00fd8c17826dcef72d45e372c2e2 parsed the installed Start menu shortcut. Its target is LocalAppData/WisprFlow/Wispr Flow.exe, with working directory app-1.6.1631. This establishes installed launch metadata only.

Normal launch through the existing installed executable created Wispr Flow and helper processes. The Windows computer-use runtime returned an empty filtered window list, then a full window inventory also omitted Wispr. PowerShell reported a Status window handle, which the computer-use runtime did not expose. Main window interaction could not proceed through that runtime.

## Observations from supplied references

The supplied attachment shows black capsules with white idle dots, white listening bars and gray processing bars. The three SVGs establish exact bar geometry, recorded in DESIGN_SYSTEM.md. They are design references. No live recording transition or timing was observed.

## Unresolved checklist

Main shell, Home, History, Insights, heatmap, Dictionary, Snippets, writing styles, transforms, scratchpad, notetaker, settings, themes, hotkeys, overlay positioning, recording transitions, errors and insertion latency all require visible runtime inspection. No conclusions about those workflows are asserted at this checkpoint. No credentials, cloud APIs, proprietary source or model weights were inspected.


## Resumed visible inspection

Windows UI Automation returned a Wispr Flow main window for app-1.6.1631. Observed Home controls include toggle sidebar, theme, Home, Notetaker, Insights, Dictionary, Snippets, Style, Transforms, Scratchpad, Settings and Help. Home has contextual greeting, total words, WPM, streak, date-grouped history, transcript search, per-row copy, audio playback and dismissed-transcript recovery. Historical transcript text is user data and was excluded from saved documentation.

Insights navigation completed after an asynchronous refresh. It exposes Your usage and Your voice tabs, desktop usage, streak and earlier/later navigation. An onboarding overlay remained visible in the accessibility tree. Dictionary navigation was requested but its finished state was not established. Screenshots from the inspection runtime returned Codex content, so they do not establish Wispr's visual layout.

REA shortcut identity evidence from the foundation checkpoint remains applicable. Observations here come from permitted Windows UI Automation. Dimensions, themes, animation, recording transitions and insertion timing still require valid target screenshots and runtime tests.
