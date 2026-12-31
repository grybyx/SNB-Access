# Third-party notices

```text
Third-party notices for SNBAccess

SNBAccess (SNBAccess.dll, SNBAccessSpeech.exe, SNBAccessSpeech64.exe) is licensed under the GNU General Public
License 3.0, see SNBAccess/LICENSE.txt. Source code: https://github.com/grybyx/SNB-Access
The files src/Game/Scene.cs and src/Core/ModMenuScene.cs come from SFRLD-Access by the same author and are licensed by
him under the GPL-3.0 here.

The release ZIP also contains:

1. SNBAccessScene.exe (On Demand Scene Description helper) - from SFRLD-Access by the same author,
   https://github.com/grybyx/SFRLD-Access
   A separate program, licensed under the GNU Affero General Public License 3.0. It is started as its own process and
   not linked to the mod. License text: SNBAccess/licenses/scene/AGPL-3.0.txt. Source code: folder "scene" of the
   SNBAccess repository.
   The model catalog catalog.json is an unchanged copy from https://github.com/grybyx/SceneAI (MIT).

2. BepInEx 5.4.23.2, win x86 (BepInEx/core) - MIT - https://github.com/BepInEx/BepInEx

3. UnityDoorstop 4 (winhttp.dll, doorstop_config.ini), shipped with BepInEx - LGPL-2.1 -
   https://github.com/NeighTools/UnityDoorstop

4. HarmonyX (0Harmony.dll), shipped with BepInEx - MIT - https://github.com/BepInEx/HarmonyX

5. MonoMod and Mono.Cecil, shipped with BepInEx - MIT - https://github.com/MonoMod/MonoMod,
   https://github.com/jbevain/cecil

6. Prism by Ethin Probst 0.18.3 (SNBAccess/prism.dll, Windows x64) - MPL-2.0 - https://github.com/ethindp/prism
   Unmodified. Its source code is available there (release v0.18.3). Its license text, NOTICE and the licenses of the
   libraries it contains are in SNBAccess/licenses/prism/. SNBAccessSpeech64.exe calls it (speech/PrismOut.cs).

Components 2 to 6 are bundled unchanged. Their source code is available at the links above; you can replace them with
your own builds of the same versions. Their license texts are in SNBAccess/licenses/.

Not included, but downloaded from the original source if the player turns on On Demand Scene Description and accepts
the license:
- llama.cpp (AI program) - MIT - https://github.com/ggml-org/llama.cpp
- LFM3-VL-2B (AI model by Liquid AI) - LFM Open License v1.0 - https://huggingface.co/LiquidAI/LFM3-VL-2B-GGUF
- Qwen 3.5 4B (AI model by Alibaba Cloud, GGUF by Unsloth) - Apache License 2.0 -
  https://huggingface.co/unsloth/Qwen3.5-4B-GGUF

Bud Spencer & Terence Hill - Slaps And Beans is (c) Trinity Team / Buddy Productions. SNBAccess is an unofficial fan
mod and contains no game files.
```
