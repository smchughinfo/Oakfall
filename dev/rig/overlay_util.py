"""Start/stop the rig's on-screen overlays (status text, ruler, target outline).

Each overlay is a small hidden PowerShell window. Always launch and stop them
through here: it finds real Windows processes by name (the PID Python gets
back is not reliable) so there is never more than one of each."""
import subprocess
from pathlib import Path

from rig_config import cfg


def _ps1(name: str) -> tuple[str, Path]:
    return f"{cfg.temp_dir_windows}\\vibes_{name}.ps1", cfg.temp_dir_wsl / f"vibes_{name}.ps1"


def running_pids(name: str) -> list[str]:
    out = subprocess.run(
        ["powershell.exe", "-NoProfile", "-Command",
         "Get-CimInstance Win32_Process -Filter \"Name='powershell.exe'\" "
         f"| Where-Object {{ $_.CommandLine -like 'powershell.exe -WindowStyle Hidden -File*vibes_{name}.ps1' }} "
         "| Select-Object -ExpandProperty ProcessId"],
        capture_output=True, text=True).stdout
    return [l.strip() for l in out.splitlines() if l.strip().isdigit()]


def stop(name: str) -> int:
    pids = running_pids(name)
    if pids:
        subprocess.run(["powershell.exe", "-NoProfile", "-Command", f"Stop-Process -Id {','.join(pids)} -Force -ErrorAction SilentlyContinue"])
    return len(pids)


def start(name: str, script: str) -> None:
    stop(name)
    win, wsl = _ps1(name)
    wsl.write_text(script)
    subprocess.Popen(["powershell.exe", "-WindowStyle", "Hidden", "-File", win])
