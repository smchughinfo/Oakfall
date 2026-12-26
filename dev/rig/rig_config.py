"""Rig configuration: everything that depends on YOUR computer lives in rig.config.json.

Screen number, click points, regions, baseline images and timings. Nothing
machine-specific is hardcoded in the scripts. See README.md for how to measure
your own values. If rig.config.json doesn't exist, copy rig.config.example.json
to it and replace the numbers."""
import json
import subprocess
from pathlib import Path

HERE = Path(__file__).resolve().parent
USER_CONFIG = HERE / "rig.config.json"
EXAMPLE_CONFIG = HERE / "rig.config.example.json"


class RigConfig:
    def __init__(self):
        if not USER_CONFIG.exists():
            raise RuntimeError(
                f"No rig config found. Copy {EXAMPLE_CONFIG.name} to {USER_CONFIG.name} in {HERE} "
                "and replace every value with your own measurements (see README.md).")
        self.data = json.loads(USER_CONFIG.read_text())
        self._temp = None

    def _get(self, section, key):
        try:
            return self.data[section][key]
        except KeyError:
            raise KeyError(f"rig.config.json has no '{section}.{key}'. Compare it with {EXAMPLE_CONFIG.name}.") from None

    @property
    def screen(self) -> int: return self.data["screen_number"]
    def game(self, key): return self._get("game", key)
    def point(self, name) -> tuple: return tuple(self._get("points", name))
    def region(self, name) -> tuple: return tuple(self._get("regions", name))
    def regions(self, name) -> list: return [tuple(r) for r in self._get("regions", name)]
    def hand(self, key): return self._get("hand", key)
    def tolerance(self, name): return self._get("tolerances", name)
    def timing(self, name): return self._get("timings", name)
    def status_overlay(self, key): return self._get("status_overlay", key)

    def baseline(self, name) -> Path:
        return HERE / self.data["baselines"]["dir"] / self._get("baselines", name)

    def baselines(self, name) -> list:
        return [HERE / self.data["baselines"]["dir"] / f for f in self._get("baselines", name)]

    @property
    def temp_dir_windows(self) -> str:
        """Windows temp folder (config override, else asked from Windows)."""
        if self._temp is None:
            override = self.data.get("temp_dir_windows", "")
            self._temp = override or subprocess.run(
                ["cmd.exe", "/c", "echo %TEMP%"], capture_output=True, text=True, cwd="/mnt/c").stdout.strip()
        return self._temp.rstrip("\\")

    @property
    def temp_dir_wsl(self) -> Path:
        return Path(subprocess.run(["wslpath", "-u", self.temp_dir_windows], capture_output=True, text=True).stdout.strip())


cfg = RigConfig()
