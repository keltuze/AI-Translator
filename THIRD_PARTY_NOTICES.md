# Third-party notices

AI Translator is licensed under the Apache License 2.0 (see `LICENSE`).
The components below are distributed under their own licenses. Their licenses
apply to those components, not to the whole AI Translator application.

## Vencord

- Project: Vencord — a Discord client modification
- License: GNU General Public License v3.0 (GPL-3.0)
- Source: https://github.com/Vendicated/Vencord
- Copyright: Vendicated and Vencord contributors

AI Translator ships a preconfigured Vencord build as a separate component.
Vencord's source code is available at the link above. If you redistribute a
modified Vencord build, you must also make your modifications available under
GPL-3.0.

## llama.cpp

- Project: llama.cpp
- License: MIT
- Source: https://github.com/ggml-org/llama.cpp
- Copyright: The ggml authors and llama.cpp contributors

AI Translator bundles llama.cpp binaries to run GGUF models locally.

## Qwen 2.5 7B Instruct

- Model: Qwen/Qwen2.5-7B-Instruct
- License: Apache License 2.0
- Model card: https://huggingface.co/Qwen/Qwen2.5-7B-Instruct
- Copyright: Alibaba Cloud

The default model is downloaded separately by the user and is not part of the
AI Translator source tree.

## Index-Translate-2B

- Model: IndexTeam/Index-Translate-2B-GGUF
- License: Apache License 2.0
- Model card: https://huggingface.co/IndexTeam/Index-Translate-2B-GGUF

The light model is downloaded separately by the user and is not part of the
AI Translator source tree.

## .NET runtime

- Project: .NET
- License: MIT
- Source: https://github.com/dotnet/runtime
- Copyright: .NET Foundation and contributors

The self-contained build includes the .NET runtime.
