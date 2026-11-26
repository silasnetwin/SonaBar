# Foundation speech measurements

Measured 26 November 2026 on this Windows machine. Each model ran three file transcriptions after explicit initialization. Whisper used CPU with four workers. Parakeet used its existing CPU defaults. All four runs completed successfully. Input WAV files use 16 kHz mono PCM16 generated locally with Microsoft Hedda Desktop and Microsoft David Desktop. This small synthetic corpus supports initial pipeline comparison only.

| Engine | Language | Initialization ms | Median recognition ms | Maximum sampled working set MiB |
|---|---|---|---|---|
| Whisper Small | German | 580 | 2446 | 749 |
| Whisper Small | English | 661 | 2141 | 747 |
| Parakeet TDT v3 | German | 47 | 534 | 796 |
| Parakeet TDT v3 | English | 29 | 451 | 787 |

All transcripts reproduced the reference words with ten represented as 10. Formal WER, proper-name accuracy and human speech accuracy have not been evaluated. Native adapter duration describes output segments differently, so compare the shared input hashes and elapsed recognition times. Recognition times exclude recording, cleanup and insertion. Initialization is a first load in a fresh process with uncontrolled OS caching. Three repetitions cannot establish a meaningful P95. Whisper exceeds the one-second recognition budget on these samples. End-to-end targets remain unmeasured.

Raw evidence resides in artifacts/v2/benchmarks, including WAVs, reference text, JSON transcripts, CPU time and working set samples. These artifacts are ignored by Git. Native DLLs came from the existing installed SonaBar build. Current source wrappers were compiled locally. Full native source provenance remains pending.

## Reproduction

Build tests/SonaBar.NativeSmoke in Release and make its corresponding native DLLs available beside the executable. Install and verify the chosen model through SonaBar first. Run from the repository root using an existing 16 kHz mono PCM16 WAV.

```powershell
dotnet build tests/SonaBar.NativeSmoke -c Release
dotnet tests/SonaBar.NativeSmoke/bin/Release/net10.0-windows/SonaBar.NativeSmoke.dll --benchmark input.wav report.json small de
```

Supported benchmark engine selection follows the existing catalog. The benchmark refuses missing models and performs no model download. Qwen needs the existing sidecar runtime configuration. CPU and memory measurements exclude child processes, so Qwen requires additional process-tree profiling.

## Candidate research and remaining evaluation

Nemotron 3.5 ASR Streaming 0.6B includes German and English in its transcription-ready locales. Its streaming model merits evaluation, with Windows native runtime compatibility still unresolved. Upstream throughput and accuracy figures are vendor measurements. [Official model card](https://huggingface.co/nvidia/nemotron-3.5-asr-streaming-0.6b)

Parakeet v3 supports 25 European languages. The current catalog uses a 713,975,456-byte GGUF under CC-BY-4.0. Its existing adapter is offline. Streaming requires a verified compatible model/runtime path. [Official model card](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3)

Qwen3-ASR provides 0.6B and 1.7B candidates. The current catalog integrates 1.7B with approximately 4.09 GB of model files and a bundled Python runtime. Investigate its streaming API and native alternatives before extending packaging. Existing SonaBar capabilities advertise offline recognition. [Official repository](https://github.com/QwenLM/Qwen3-ASR)

Whisper Small currently uses 487,601,967 bytes and direct whisper.cpp. Quantization, CPU worker limits and compatible acceleration should be compared on the expanded corpus. [Official runtime](https://github.com/ggml-org/whisper.cpp)

Default engine selection remains open. Required next measurements include human German and English, mixed languages, terminology, fast speech, corrections, pauses, noise, partial output latency, full insertion latency, idle CPU, RAM, VRAM and cold/warm starts. Evaluate sherpa-onnx INT8 exports and ONNX Runtime against the existing native path before adding dependencies.
