# Known limitations

Phase A remains partial. Wispr has no targetable main window in the current computer-use inventory. Full native source rebuild, human speech accuracy corpus, Qwen measurement, Nemotron integration feasibility and resource profiling remain open.

Benchmarks use installed native runtime DLLs with current managed source. Their native provenance has not been established against a fresh source build. Audio is synthetic Microsoft desktop TTS, with one German and one English sentence. CPU and working set measurements cover the benchmark process only. Model initialization can benefit from OS cache. Reported transcript duration differs between adapters and must not be used as input file duration.

No end-to-end insertion, P95, true streaming, idle CPU, VRAM, gaming coexistence, live microphone or offline firewall test has been completed. Full Windows target application matrix remains pending. Existing AutomaticUpdates defaults true, so network behavior needs explicit audit against v2 requirements.

Screenshots under artifacts/v2/screenshots are WPF content renders from the app's actual isolated smoke path. They omit native window chrome. They cover baseline compact Home, settings and Statistics. Dark theme, resized windows and live pill states remain pending. Release installer and portable packaging have not been rebuilt or validated in this session.

