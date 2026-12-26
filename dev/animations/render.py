#!/usr/bin/env python3
"""render.py N [card ...]   re-render cards from their recipe.json at N frames.

Output goes to _build/r<N>/<card>/ (git-ignored). Add --install to copy the
finished frames into cards/<card>/frames<N>/. Overlay scripts keep their timing
in "32-frame units" (t = k*32/N), so hand-timed flashes keep the same moments."""
import json, os, sys, shutil, subprocess
from concurrent.futures import ThreadPoolExecutor
HERE = os.path.dirname(os.path.abspath(__file__)); SCRIPTS = HERE + "/scripts"; CARDS = HERE + "/cards"
args = [a for a in sys.argv[1:] if a != "--install"]; INSTALL = "--install" in sys.argv
N = int(args[0]); cards = args[1:] or sorted(os.listdir(CARDS))
R = f"{HERE}/_build/r{N}"; os.makedirs(R, exist_ok=True)

def sub(s, old, new):
    assert s.count(old) >= 1, (old,); return s.replace(old, new, 1)

def port(name):
    s = open(f"{SCRIPTS}/{name}").read()
    if name == "fx2.py":   # FX_LEGACY_RNG=1: cards approved before --sporadic existed drew no flicker randoms
        return sub(s, "    for sb in subs:\n        tt = 2 * np.pi", "    for sb in ([] if os.environ.get('FX_LEGACY_RNG') else subs):\n        tt = 2 * np.pi")
    if name == "fx.py": return sub(s, "W, H, N, FPS = 1024, 512, 32, 24", "W, H, N, FPS = 1024, 512, int(os.environ.get('FX_N', 32)), 24")
    s = sub(s, "W, H, N = 1024, 512, 32", "W, H, N = 1024, 512, 32; NOUT = int(os.environ.get('FX_N', 32))")
    s = s.replace('.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(N)]', '.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(NOUT)]')
    s = sub(s, "for t in range(N):\n", "for _k in range(NOUT):\n    t = _k * N / NOUT\n")
    if name in ("flash.py", "wind.py", "sparkle.py", "flame.py", "storm.py"): s = s.replace("fr[t]", "fr[_k]")
    s = s.replace('f"{fdir}/{t:03d}.png"', 'f"{fdir}/{_k:03d}.png"')
    if name == "flash.py":
        s = sub(s, "e = env[t];", "e = float(np.interp(t, np.arange(N + 1), np.append(env, env[0])));")
    if name == "sparkle.py":
        s = sub(s, "if i < dd: lay += sp * prof(dd)[i] * k", "if i < dd: lay += sp * float(np.interp(i, np.arange(dd + 1), np.append(prof(dd), 0))) * k")
    if name == "storm.py":
        s = sub(s, "LF = [flash_at(t) for t in range(N)]", "LF = [flash_at(int(k_ * N / NOUT)) for k_ in range(NOUT)]")
        s = sub(s, "LF = [fmask * FE[t] for t in range(N)]", "LF = [fmask * float(np.interp(k_ * N / NOUT, np.arange(N + 1), np.append(FE, FE[0]))) for k_ in range(NOUT)]")
        s = sub(s, "L = LF[t]", "L = LF[_k]")
    return s

for n in ["fx2.py", "fx.py", "flash.py", "sparkle.py", "wind.py", "lightpass.py", "flame.py", "storm.py", "orbit.py"]:
    open(f"{R}/{n}", "w").write(port(n) if n != "orbit.py" else open(f"{SCRIPTS}/{n}").read())

def render(card):
    rec = json.load(open(f"{CARDS}/{card}/recipe.json"))
    d = f"{R}/{card}"; shutil.rmtree(d, ignore_errors=True); os.makedirs(d + "/work")
    shutil.copy(f"{CARDS}/{card}/original.jpg", d + "/00_original.jpg")   # the scripts expect this name
    if os.path.exists(f"{CARDS}/{card}/original_no_antler.jpg"): shutil.copy(f"{CARDS}/{card}/original_no_antler.jpg", d + "/00_original_no_antler.jpg")
    for st in rec["steps"]:
        env = dict(os.environ, FX_N=str(N), FX_FPS="20" if N == 24 else "24", OMP_NUM_THREADS="2", **rec.get("env", {}))
        if st.get("original"): env["FX_ORIG"] = st["original"]
        r = subprocess.run([sys.executable, f"{R}/{st['script']}", card] + st["args"], cwd=R, env=env, capture_output=True, text=True)
        if r.returncode: return card, st["script"] + ": " + r.stderr.strip()[-300:]
    if INSTALL:
        dst = f"{CARDS}/{card}/frames{N}"; shutil.rmtree(dst, ignore_errors=True)
        shutil.copytree(f"{d}/work/frames_final", dst)
    return card, None

with ThreadPoolExecutor(6) as ex:
    errs = [(c, e) for c, e in ex.map(render, cards) if e]
print(N, "frames:", len(cards) - len(errs), "ok;", len(errs), "failed")
for e in errs: print(" ", e)
