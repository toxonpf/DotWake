import argparse
import json
import pathlib
import queue
import re
import subprocess
import sys
import time
import unicodedata

ROOT = pathlib.Path(__file__).resolve().parent
PHRASE = 'hey dot'
MODELS = {'en': 'vosk-model-small-en-us-0.15', 'ru': 'vosk-model-small-ru-0.22', 'ja': 'vosk-model-small-ja-0.22'}
JAPANESE = r'[ぁ-ゖ゙-ゟァ-ヺー-ヿ㐀-䶿一-鿿々〆]'


def normalize_phrase(phrase):
    return ' '.join(unicodedata.normalize('NFKC', phrase).casefold().replace(',', ' ').replace('、', ' ').split())


def phrase_language(phrase):
    value = normalize_phrase(phrase)
    if len(phrase) > 100 or len(value) > 100:
        return None
    if re.fullmatch(r'[a-z]+(?: [a-z]+){0,9}', value):
        return 'en'
    if re.fullmatch(r'[а-яё]+(?: [а-яё]+){0,9}', value):
        return 'ru'
    if re.fullmatch(JAPANESE + r'+(?: ' + JAPANESE + r'+){0,9}', value):
        return 'ja'
    return None


def valid_phrase(phrase):
    return phrase_language(phrase) is not None


def model_path(phrase):
    return ROOT / MODELS[phrase_language(phrase) or 'en']


def japanese_tokens(model, phrase):
    # Japanese does not delimit its words with spaces. Use the model's own vocabulary
    # to segment the full phrase rather than feed it an unknown compound token.
    value = ''.join(normalize_phrase(phrase).split())
    suffix = {len(value): []}
    for start in range(len(value) - 1, -1, -1):
        for end in range(len(value), start, -1):
            if end in suffix and model.vosk_model_find_word(value[start:end]) >= 0:
                suffix[start] = [value[start:end]] + suffix[end]
                break
    return suffix.get(0)


def make_recognizer(model, rate, phrase):
    import vosk
    if phrase_language(phrase) == 'ja':
        tokens = japanese_tokens(model, phrase)
        if not tokens:
            # A custom word outside the grammar vocabulary cannot be added by Vosk.
            # Use the model's full recognizer, still requiring an exact phrase match.
            return vosk.KaldiRecognizer(model, rate)
        phrase = ' '.join(tokens)
    return vosk.KaldiRecognizer(model, rate, json.dumps([phrase, '[unk]'], ensure_ascii=False))
def get_phrase():
    try:
        lines = (ROOT / 'settings.txt').read_text(encoding='utf-8-sig').splitlines()
        if len(lines) == 3:
            phrase = normalize_phrase(lines[2])
            if valid_phrase(phrase):
                return phrase
    except (OSError, UnicodeError):
        pass
    return PHRASE

def matches(text, phrase=None):
    phrase = get_phrase() if phrase is None else normalize_phrase(phrase)
    heard = normalize_phrase(text)
    if phrase_language(phrase) == 'ja':
        return ''.join(heard.split()) == ''.join(phrase.split())
    return heard == phrase

def main():
    ap = argparse.ArgumentParser(description='DotWake: локальный голосовой триггер')
    ap.add_argument('--test', action='store_true', help='Только распознавание, без звонка')
    ap.add_argument('--self-test', action='store_true', help='Проверка модели без микрофона')
    ap.add_argument('--device', type=int)
    ap.add_argument('--panel', action='store_true', help='Открыть компактную панель после успешного запуска')
    ap.add_argument('--background', action='store_true', help='Проверка фонового звонка без клика')
    args = ap.parse_args()
    import vosk
    import sounddevice as sd
    assert matches('  HEY dot  ', PHRASE)
    assert not matches('hey', PHRASE)
    assert not matches('hey dot [unk]', PHRASE)
    phrase = get_phrase()
    model = vosk.Model(str(model_path(phrase)))
    if args.self_test:
        recognizer = make_recognizer(model, 16000, phrase)
        print('OK: модель загружена, грамматика и проверки прошли. Микрофон не использован.')
        return 0
    if not args.test and not (ROOT / 'call-button.json').exists():
        print('Сначала запусти Calibrate.cmd и укажи настоящую кнопку звонка Dot.')
        return 2
    info = sd.query_devices(args.device, 'input')
    rate = int(info['default_samplerate'])
    recognizer = make_recognizer(model, rate, phrase)
    chunks = queue.Queue(maxsize=16)
    def callback(indata, frames, time, status):
        if not status:
            try:
                chunks.put_nowait(bytes(indata))
            except queue.Full:
                pass
    print(f'Слушаю фразу «{phrase}». Ctrl+C — остановить.')
    print('Микрофон:', info['name'], '| аудио не записывается и не отправляется.')
    with sd.RawInputStream(samplerate=rate, blocksize=max(4000, rate//5), device=args.device,
                           channels=1, dtype='int16', callback=callback):
        while True:
            if recognizer.AcceptWaveform(chunks.get()):
                result = json.loads(recognizer.Result()).get('text', '')
                if matches(result, phrase):
                    print('Фраза распознана!')
                    break
    # Освобождаем микрофон до возможного начала звонка; один запуск — одна попытка.
    if args.test:
        print('Тест закончен, звонок не запущен.')
        return 0
    code = subprocess.run(['powershell.exe','-NoLogo','-NoProfile','-STA','-ExecutionPolicy','Bypass','-File',str(ROOT/'CallButton.ps1'),'-Mode','BackgroundInvoke' if args.background else 'Invoke'], cwd=ROOT).returncode
    if code == 0 and args.panel:
        subprocess.Popen([str(ROOT / 'CallPanelV39.exe'), '--initiated', '--started-ms', str(time.time_ns()//1000000)], cwd=ROOT)
        if args.background:
            subprocess.Popen([str(ROOT / "WakeRefreshTransparentV2.exe")], cwd=ROOT, creationflags=0x08000000)
    return code

if __name__ == '__main__':
    try:
        sys.exit(main())
    except KeyboardInterrupt:
        print('\nОстановлено.')
    except Exception as e:
        print('Ошибка:', e)
        sys.exit(1)
