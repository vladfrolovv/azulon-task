"""Music loop tool (vault skill music; first used in Piece of Peace). Needs ffmpeg on PATH and numpy.

analyze <file>...            silence, usable end (before any fade-out), loudness, tempo, best raw repeat
bake <src> <dst.ogg> [opts]  trim the silent head, cut before the fade-out, pick a loop end that matches the
                             head in rhythm and timbre, bake a crossfade so the file loops on its own,
                             normalise to a loudness target and encode Vorbis
"""
import argparse
import subprocess
import sys

import numpy as np

SR = 44100
HOP = 512
FRAME = 2048
BANDS = 24


def load(path, channels=2):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", str(channels), "-ar", str(SR), "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, channels).astype(np.float64)


def lufs(stereo):
    err = subprocess.run(["ffmpeg", "-hide_banner", "-f", "f64le", "-ac", "2", "-ar", str(SR), "-i", "-", "-af", "ebur128", "-f", "null", "-"],
                         input=np.ascontiguousarray(stereo).tobytes(), capture_output=True).stderr.decode()
    return float(err.rsplit("I:", 1)[1].split("LUFS")[0])


def onset(mono, floor_db=-45.0):
    loud = np.where(np.abs(mono) > 10 ** (floor_db / 20))[0]
    return max(0, int(loud[0]) - int(0.01 * SR)), int(loud[-1])


def usable_end(mono, start, last, drop_db=8.0):
    win = int(0.5 * SR)
    edges = np.arange(start, last - win, win)
    db = np.array([20 * np.log10(np.sqrt(np.mean(mono[e:e + win] ** 2)) + 1e-9) for e in edges])
    keep = np.where(db >= np.median(db) - drop_db)[0]
    return int(edges[keep[-1]] + win)


def features(mono):
    frames = (len(mono) - FRAME) // HOP
    window = np.hanning(FRAME)
    idx = np.arange(FRAME)[None, :] + HOP * np.arange(frames)[:, None]
    spec = np.abs(np.fft.rfft(mono[idx] * window, axis=1)) ** 2
    freqs = np.fft.rfftfreq(FRAME, 1 / SR)
    edges = np.geomspace(60, 12000, BANDS + 1)
    bands = np.stack([spec[:, (freqs >= lo) & (freqs < hi)].sum(1) for lo, hi in zip(edges[:-1], edges[1:])], 1)
    logb = np.log(bands + 1e-10)
    flux = np.maximum(0, np.diff(logb, axis=0, prepend=logb[:1])).sum(1)
    logb -= logb.mean(1, keepdims=True)
    logb /= np.linalg.norm(logb, axis=1, keepdims=True) + 1e-9
    return logb, flux


def beat_seconds(flux, start, end):
    seg = flux[start // HOP:end // HOP]
    seg = seg - seg.mean()
    ac = np.correlate(seg, seg, "full")[len(seg) - 1:]
    lo, hi = int(60 / 180 * SR / HOP), int(60 / 70 * SR / HOP)
    lag = lo + int(np.argmax(ac[lo:hi]))
    return lag * HOP / SR


def raw_corr(a, b):
    return float(np.dot(a, b) / (np.linalg.norm(a) * np.linalg.norm(b) + 1e-9))


def best_repeat(mono, start, end, window=2.0):
    d = mono[::4]
    sr = SR // 4
    w = int(window * sr)
    best = (-1.0, 0.0, 0.0)
    for length in np.arange(6.0, (end - start) / SR - window, 0.02):
        n = int(length * sr)
        for s in range(start // 4, end // 4 - n - w, sr // 2):
            c = raw_corr(d[s:s + w], d[s + n:s + n + w])
            if c > best[0]:
                best = (c, length, s * 4 / SR)
    return best


def analyze(paths):
    for path in paths:
        stereo = load(path)
        mono = stereo.mean(1)
        start, last = onset(mono)
        end = usable_end(mono, start, last)
        _, flux = features(mono)
        beat = beat_seconds(flux, start, end)
        corr, length, at = best_repeat(mono, start, end)
        print(f"{path}\n  length {len(mono) / SR:.2f}s, sound {start / SR:.2f}-{last / SR:.2f}s, usable end {end / SR:.2f}s, "
              f"{lufs(stereo):.1f} LUFS, beat {beat:.3f}s ({60 / beat:.1f} BPM), best repeat corr {corr:.2f} over {length:.2f}s at {at:.2f}s")


def bake(args):
    stereo = load(args.src)
    mono = stereo.mean(1)
    start, last = onset(mono)
    start = int(args.start * SR) if args.start is not None else start
    end = int(args.end * SR) if args.end is not None else usable_end(mono, start, last)
    feats, flux = features(mono)
    beat = 60 / args.bpm if args.bpm else beat_seconds(flux, start, end)
    fade = args.fade if args.fade else float(np.clip(2 * beat, 0.75, 2.0))
    n = int(fade * SR)
    k = max(1, n // HOP)
    windows = np.lib.stride_tricks.sliding_window_view(feats, (k, BANDS))[:, 0]
    f_lo = max(start + int(args.min_length * SR), end - int(args.search * SR)) // HOP - k
    f_hi = end // HOP - k
    candidates = []
    for s0 in range(start, start + int(args.start_search * SR) + 1, 4 * HOP):
        head = feats[s0 // HOP:s0 // HOP + k]
        timbre = np.einsum("tkb,kb->t", windows[f_lo:f_hi], head) / k
        timbre[np.arange(f_lo, f_hi) * HOP + k * HOP - s0 < int(args.min_length * SR)] = -9.0
        for i in np.argsort(timbre)[-4:]:
            candidates.append((float(timbre[i]), s0, (f_lo + int(i) + k) * HOP))
    candidates.sort(reverse=True)
    reach = int(beat / 4 * SR)
    best = None
    for timbre, s0, e0 in candidates[:24]:
        a = mono[s0:s0 + n]
        corr, shift = max((raw_corr(a, mono[e0 + d - n:e0 + d]), d) for d in range(-reach, reach + 1, 8) if e0 + d <= end)
        score = timbre + 0.5 * corr
        if best is None or score > best[0]:
            best = (score, timbre, corr, s0, e0 + shift)
    _, timbre, corr, start, e = best
    x = stereo[start:e]
    t = np.linspace(0, 1, n)[:, None]
    fade_out, fade_in = (1 - t, t) if corr > 0.7 else (np.cos(t * np.pi / 2), np.sin(t * np.pi / 2))
    loop = x[n:].copy()
    loop[-n:] = x[-n:] * fade_out + x[:n] * fade_in
    gain = args.lufs - lufs(loop)
    peak = 20 * np.log10(np.abs(loop).max() + 1e-12)
    gain = min(gain, args.ceiling - peak)
    loop *= 10 ** (gain / 20)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f64le", "-ac", "2", "-ar", str(SR), "-i", "-", "-c:a", "libvorbis", "-q:a", str(args.quality), args.dst],
                   input=np.ascontiguousarray(loop).tobytes(), check=True)
    print(f"{args.dst}: source {start / SR:.3f}-{e / SR:.3f}s, loop {len(loop) / SR:.2f}s (~{len(loop) / SR / beat:.1f} beats of {beat:.3f}s), "
          f"fade {fade:.2f}s {'linear' if corr > 0.7 else 'equal-power'}, timbre match {timbre:.2f}, phase corr {corr:.2f}, "
          f"gain {gain:+.1f} dB, peak {peak + gain:.1f} dBFS, {lufs(loop):.1f} LUFS")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    a = sub.add_parser("analyze")
    a.add_argument("files", nargs="+")
    b = sub.add_parser("bake")
    b.add_argument("src")
    b.add_argument("dst")
    b.add_argument("--start", type=float, help="loop source start in seconds (default: first sound)")
    b.add_argument("--end", type=float, help="latest loop end in seconds (default: before the fade-out)")
    b.add_argument("--bpm", type=float, help="tempo override")
    b.add_argument("--fade", type=float, help="crossfade seconds (default: two beats, 0.75-2 s)")
    b.add_argument("--start-search", type=float, default=6.0, help="how far after the first sound the loop source may start")
    b.add_argument("--search", type=float, default=25.0, help="how far back from the end to search for the loop end")
    b.add_argument("--min-length", type=float, default=20.0, help="shortest loop in seconds")
    b.add_argument("--lufs", type=float, default=-18.0, help="integrated loudness target")
    b.add_argument("--ceiling", type=float, default=-1.0, help="sample peak ceiling in dBFS")
    b.add_argument("--quality", type=int, default=6, help="Vorbis quality 0-10")
    args = parser.parse_args()
    if args.command == "analyze":
        analyze(args.files)
    else:
        bake(args)


if __name__ == "__main__":
    sys.exit(main())
