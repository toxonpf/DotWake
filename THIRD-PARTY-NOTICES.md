# Third-party components

The offline installer includes the official CPython 3.12.10 Windows x64 embeddable distribution, dependencies from PyPI and the Vosk Russian, English and Japanese speech models. Their licenses remain separate from DotWake.

- Vosk API and vosk-model-small-ru-0.22, vosk-model-small-en-us-0.15 and vosk-model-small-ja-0.22 — Alpha Cephei, Apache License 2.0. Model and license: https://alphacephei.com/vosk/models ; API source: https://github.com/alphacephei/vosk-api
- CPython 3.12.10: Python Software Foundation License; official runtime: https://www.python.org/downloads/release/python-31210/ . The original LICENSE.txt, Python binaries and runtime libraries are included; the application sets a local module search path.
- Direct dependencies: vosk 0.3.45, sounddevice 0.5.6, pywinauto 0.6.9, Janome 0.5.0. Transitive dependencies are prepared from offline wheels (srt may be built from its published source).
- Janome 0.5.0 (https://github.com/mocobeta/janome) — Apache License 2.0; includes the MeCab-IPADIC dictionary and its separate notices. The original LICENSE.txt and NOTICE.txt are retained in the packaged distribution metadata.
- The included Apache License 2.0 text accompanies the Vosk API and speech model. The model README is preserved.

The distribution does not contain ChatGPT application assets, user data, or audio recordings.