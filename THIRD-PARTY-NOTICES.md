# Third-party components

The offline installer may include unmodified packages from PyPI and the Vosk Russian and English speech models. Their licenses remain separate from DotWake.

- Vosk API and vosk-model-small-ru-0.22 and vosk-model-small-en-us-0.15 — Alpha Cephei, Apache License 2.0. Model and license: https://alphacephei.com/vosk/models ; API source: https://github.com/alphacephei/vosk-api
- Python dependency wheels are published at https://pypi.org/ and retain their original metadata and included license files. The installed environment preserves their license files.
- Direct dependencies: vosk 0.3.45, sounddevice 0.5.6, pywinauto 0.6.9. Transitive dependencies are packaged as unmodified wheels (srt may be built from its published source).
- The included Apache License 2.0 text accompanies the Vosk API and speech model. The model README is preserved.

The distribution does not contain ChatGPT application assets, user data, or audio recordings.