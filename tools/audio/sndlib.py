"""Audio helpers for tools/audio: decode with ffmpeg, K-weighted momentary loudness (ITU-R BS.1770-4), trim, write wav."""
import subprocess
import wave

import numpy as np

SR = 48000


def decode(path):
    """Mono float64 at 48 kHz (the channels averaged)."""
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


def _biquad(x, b, a):
    y = np.empty_like(x)
    x1 = x2 = y1 = y2 = 0.0
    b0, b1, b2 = b
    _, a1, a2 = a
    for i, xi in enumerate(x):
        yi = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, xi, y1, yi
        y[i] = yi
    return y


# BS.1770-4 K-weighting coefficients at 48 kHz (pre-filter shelf, then RLB high-pass)
_SHELF = ((1.53512485958697, -2.69169618940638, 1.19839281085285), (1.0, -1.69065929318241, 0.73248077421585))
_HPF = ((1.0, -2.0, 1.0), (1.0, -1.99004745483398, 0.99007225036621))


def momentary_max(x):
    """Loudest 400 ms window (100 ms hop) in LUFS. A clip shorter than 400 ms counts as one silence-padded block,
    which is what a meter shows when the clip plays once."""
    k = _biquad(_biquad(x, *_SHELF), *_HPF) ** 2
    n = int(0.4 * SR)
    if len(k) < n:
        k = np.concatenate([k, np.zeros(n - len(k))])
    c = np.concatenate([[0.0], np.cumsum(k)])
    best = max((c[i + n] - c[i]) / n for i in range(0, len(k) - n + 1, int(0.1 * SR)))
    return -0.691 + 10 * np.log10(best + 1e-12)


def true_peak_db(x):
    """4x FFT-oversampled peak, close to dBTP."""
    up = np.fft.irfft(np.fft.rfft(x), len(x) * 4) * 4
    return 20 * np.log10(max(np.max(np.abs(up)), np.max(np.abs(x))) + 1e-12)


def trim(x, max_len=None, head_db=-50.0, tail_db=-60.0, fade=0.03):
    """Drop leading silence (keeps 3 ms), trailing silence, and cap the length with a fade-out."""
    a = np.abs(x)
    on = np.where(a > 10 ** (head_db / 20))[0]
    if len(on) == 0:
        return x
    start = max(0, on[0] - int(0.003 * SR))
    end = np.where(a > 10 ** (tail_db / 20))[0][-1] + 1
    y = x[start:end].copy()
    if max_len and len(y) > int(max_len * SR):
        y = y[:int(max_len * SR)]
        fade = max(fade, 0.25 * max_len)  # a cut tail fades over its last quarter, not a click
    f = min(int(fade * SR), len(y))
    y[-f:] *= np.linspace(1.0, 0.0, f)
    return y


def write_wav(path, x):
    pcm = np.clip(np.round(x * 32767), -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
