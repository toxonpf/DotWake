"""Experimental, non-activating UI Automation default action."""
import argparse
import sys

def run():
    parser = argparse.ArgumentParser()
    parser.add_argument("hwnd", type=int)
    parser.add_argument("pid", type=int)
    parser.add_argument("window")
    parser.add_argument("name")
    parser.add_argument("--automation-id", default="")
    parser.add_argument("--probe", action="store_true")
    args = parser.parse_args()
    from pywinauto import Desktop
    from pywinauto.uia_defines import NoPatternInterfaceError, get_elem_interface
    window = Desktop(backend="uia").window(handle=args.hwnd).wrapper_object()
    if window.element_info.process_id != args.pid or window.window_text() != args.window:
        raise RuntimeError("Окно изменилось. Ничего не нажато.")
    buttons = [b for b in window.descendants(control_type="Button")
               if b.element_info.name == args.name and b.is_enabled()
               and (not args.automation_id or b.element_info.automation_id == args.automation_id)]
    if len(buttons) != 1:
        raise RuntimeError(f"Кнопка не найдена однозначно ({len(buttons)}).")
    b = buttons[0]
    try:
        toggle = get_elem_interface(b.element_info.element, "Toggle")
    except NoPatternInterfaceError:
        toggle = None
    if toggle is not None:
        state = toggle.CurrentToggleState
        print(f"TogglePattern: state={state} (0 = выключено)")
        if state != 0:
            raise RuntimeError("Переключатель уже включён или неопределён. Ничего не нажато.")
        if args.probe:
            print("Ничего не нажато.")
            return 0
        toggle.Toggle()
        print("Переключение отправлено. Проверь, начался ли звонок.")
        return 0
    try:
        iface = get_elem_interface(b.element_info.element, "Invoke")
        method = iface.Invoke
        label = "Invoke"
    except NoPatternInterfaceError:
        try:
            iface = get_elem_interface(b.element_info.element, "LegacyIAccessible")
        except NoPatternInterfaceError:
            print("Нет Invoke и LegacyIAccessible. Фоновое действие не поддерживается.")
            return 3
        label = "LegacyIAccessible"
        print("Действие:", iface.CurrentDefaultAction or "(не указано)")
        method = iface.DoDefaultAction
    print(f"Найдено стандартное фоновое действие: {label}.")
    if args.probe:
        print("Ничего не нажато.")
        return 0
    method()
    print("Действие отправлено; проверь, начался ли звонок.")
    return 0

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        sys.exit(run())
    except Exception as e:
        print("Ошибка:", e)
        sys.exit(1)
