"""Read the actual NSIS controls on a clean Windows CI desktop before installation."""
import ctypes as c
from ctypes import wintypes as w
import os
import subprocess
import sys
import time

if os.environ.get("VELORA_PACKAGE_RUNNER") != "github-hosted":
    raise RuntimeError("Only for disposable GitHub runners")
ui = c.WinDLL("user32")
callback = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
send = ui.SendMessageTimeoutW
send.argtypes = [w.HWND, w.UINT, w.WPARAM, w.LPARAM, w.UINT, w.UINT, c.POINTER(c.c_size_t)]


def wizard(pid):
    roots = []

    @callback
    def visit(hwnd, _):
        owner = w.DWORD()
        ui.GetWindowThreadProcessId(hwnd, c.byref(owner))
        if owner.value == pid and ui.IsWindowVisible(hwnd):
            roots.append(hwnd)
        return True

    ui.EnumWindows(visit, 0)
    return roots


def controls(root):
    labels = []

    @callback
    def visit(hwnd, _):
        if ui.IsWindowVisible(hwnd):
            text = c.create_unicode_buffer(2048)
            send(hwnd, 13, len(text), c.addressof(text), 2, 500, None)
            if text.value:
                labels.append(text.value)
        return True

    ui.EnumChildWindows(root, visit, 0)
    return "\n".join(labels)


process = subprocess.Popen([sys.argv[1]])
try:
    expected = "Найдена установленная VeloraBar" if len(sys.argv) > 3 else "Выбери пустую папку"
    advanced = False
    last = ""
    for _ in range(120):
        time.sleep(0.1)
        for root in wizard(process.pid):
            last = controls(root)
            if not advanced and "Установка VeloraBar" in last and "Панель задач для Windows 11" in last:
                ui.PostMessageW(root, 0x111, 1, 0)
                advanced = True
            elif advanced and expected in last and sys.argv[2] in last:
                print("PASS: Russian welcome page and directory picker in the built installer")
                sys.exit(0)
    raise RuntimeError("Unexpected NSIS pages " + ascii(last))
finally:
    if process.poll() is None:
        process.terminate()
    process.wait()
