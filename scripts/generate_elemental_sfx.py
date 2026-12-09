"""Generate realistic 44.1 kHz 16-bit stereo elemental combat SFX for Beyond the Wall.

Uses physical-modeling broadband spectral shaping (`numpy.fft`) — electrostatic N-wave
leader snaps, stereo micro-arc plasma crackles, turbulent sub-bass thunder rolls, roaring
fire combustion envelopes, and staggered inharmonic glacier-ice fractures — with ZERO
tonal square/sine buzzers.
"""

from __future__ import annotations

import pathlib
import wave
import numpy as np

SR = 44100
REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent
SFX_DIR = REPO_ROOT / "src" / "Assets" / "Audio" / "Sfx"


def fft_bandpass(x: np.ndarray, lo_hz: float, hi_hz: float, roll_pow: float = 1.0) -> np.ndarray:
    """Zero-phase smooth spectral bandpass filter."""
    n = len(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    spec = np.fft.rfft(x)
    mag = np.ones_like(freqs)
    if lo_hz > 0.0:
        mag *= np.clip((freqs / max(1.0, lo_hz)) ** 2, 0.0, 1.0)
        mag = np.where(freqs < lo_hz * 1.5, mag / (1.0 + (lo_hz / np.maximum(freqs, 1e-3)) ** 4), mag)
    if hi_hz > 0.0:
        mag *= 1.0 / (1.0 + (freqs / max(1.0, hi_hz)) ** 4)
    if roll_pow != 0.0:
        mag *= 1.0 / np.maximum(freqs / 100.0, 0.25) ** (roll_pow * 0.25)
    return np.fft.irfft(spec * mag, n=n)


def write_stereo_wav(path: pathlib.Path, left: np.ndarray, right: np.ndarray, peak_db: float = -1.5) -> None:
    """Soft-limits, normalizes to target dBFS, and writes 44.1 kHz 16-bit stereo WAV."""
    l = np.tanh(left * 1.15)
    r = np.tanh(right * 1.15)
    peak = max(float(np.max(np.abs(l))), float(np.max(np.abs(r))), 1e-6)
    target_lin = 10.0 ** (peak_db / 20.0)
    scale = target_lin / peak
    l = np.clip(l * scale, -1.0, 1.0)
    r = np.clip(r * scale, -1.0, 1.0)

    # Clean 4ms fade-in/18ms fade-out
    fi = min(len(l), int(0.004 * SR))
    fo = min(len(l), int(0.018 * SR))
    l[:fi] *= np.linspace(0.0, 1.0, fi)
    r[:fi] *= np.linspace(0.0, 1.0, fi)
    l[-fo:] *= np.linspace(1.0, 0.0, fo)
    r[-fo:] *= np.linspace(1.0, 0.0, fo)

    interleaved = np.empty(len(l) * 2, dtype=np.int16)
    interleaved[0::2] = (l * 32767.0).astype(np.int16)
    interleaved[1::2] = (r * 32767.0).astype(np.int16)

    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(interleaved.tobytes())


def make_crackle_bursts(rng: np.random.Generator, n: int, count: int, start_s: float, end_s: float, decay_ms_range: tuple[float, float]) -> tuple[np.ndarray, np.ndarray]:
    """Generates stereo-panned electric arc crackle clusters."""
    out_l = np.zeros(n, dtype=np.float64)
    out_r = np.zeros(n, dtype=np.float64)
    for _ in range(count):
        pos = int(rng.uniform(start_s, end_s) * SR)
        if pos >= n - 64:
            continue
        dur = int(rng.uniform(decay_ms_range[0], decay_ms_range[1]) * 0.001 * SR * 4.0)
        end = min(n, pos + dur)
        seg_len = end - pos
        tau = rng.uniform(decay_ms_range[0], decay_ms_range[1]) * 0.001
        t_seg = np.arange(seg_len) / SR
        amp = rng.uniform(0.35, 1.0) * np.exp(-t_seg / tau)
        # Sharp broadband burst with subtle polarity snap
        burst = rng.standard_normal(seg_len) * amp
        burst[0] += rng.choice([-1.0, 1.0]) * 1.4
        pan = rng.uniform(0.18, 0.82)
        out_l[pos:end] += burst * (1.0 - pan * 0.6)
        out_r[pos:end] += burst * (0.4 + pan * 0.6)
    return fft_bandpass(out_l, 2200.0, 12500.0), fft_bandpass(out_r, 2200.0, 12500.0)


def generate_lightning_crack(path: pathlib.Path, seed: int, duration: float = 0.52) -> None:
    """Realistic broadband electric arc crackle + punchy atmospheric thunder thump (NO buzzer)."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR

    # 1. Steep electrostatic leader snap (sharp whip crack at t = 0..16ms)
    snap_raw_l = rng.standard_normal(n) * np.exp(-t / 0.0055)
    snap_raw_r = rng.standard_normal(n) * np.exp(-t / 0.0062)
    # Add short asymmetric atmospheric N-wave pressure click (1.2ms)
    nwave = np.where(t < 0.0035, np.sin(t / 0.0035 * np.pi) * (1.0 - t / 0.0035), 0.0)
    snap_l = fft_bandpass(snap_raw_l, 1600.0, 13000.0) * 1.45 + nwave * 0.55
    snap_r = fft_bandpass(snap_raw_r, 1600.0, 13000.0) * 1.45 + nwave * 0.52

    # 2. High-voltage plasma crackle/sizzle tail (6ms..240ms)
    crk_l, crk_r = make_crackle_bursts(rng, n, count=22, start_s=0.004, end_s=0.22, decay_ms_range=(1.8, 7.5))
    fizz_env = np.exp(-np.maximum(0.0, t - 0.006) / 0.065) * (t >= 0.004)
    fizz_l = fft_bandpass(rng.standard_normal(n) * fizz_env, 3200.0, 13500.0) * 0.36
    fizz_r = fft_bandpass(rng.standard_normal(n) * fizz_env, 3200.0, 13500.0) * 0.36

    # 3. Punchy low atmospheric thunder wave (turbulent 38-165 Hz rumble, ZERO sine tone)
    thump_env = (1.0 - np.exp(-t / 0.006)) * np.exp(-t / 0.145)
    turbulence_l = 0.72 + 0.28 * np.sin(t * 21.0 + 0.3) * np.cos(t * 13.0)
    turbulence_r = 0.72 + 0.28 * np.sin(t * 19.0 + 1.4) * np.cos(t * 15.0)
    low_l = fft_bandpass(rng.standard_normal(n) * thump_env * turbulence_l, 36.0, 175.0, roll_pow=1.2) * 3.1
    low_r = fft_bandpass(rng.standard_normal(n) * thump_env * turbulence_r, 36.0, 175.0, roll_pow=1.2) * 3.1

    mid_crk_env = np.exp(-t / 0.042)
    mid_l = fft_bandpass(rng.standard_normal(n) * mid_crk_env, 280.0, 1400.0) * 0.78
    mid_r = fft_bandpass(rng.standard_normal(n) * mid_crk_env, 280.0, 1400.0) * 0.78

    left = snap_l + crk_l * 1.15 + fizz_l + mid_l + low_l
    right = snap_r + crk_r * 1.15 + fizz_r + mid_r + low_r
    write_stereo_wav(path, left, right, peak_db=-1.4)


def generate_thunder_strike(path: pathlib.Path, seed: int = 7701, duration: float = 1.45) -> None:
    """Sky-to-ground lightning bolt slam: whip-crack shockwave + echoing rolling thunder."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR

    # Sharp initial & secondary air-tear shockwaves (0ms & 42ms)
    whip_env = np.exp(-t / 0.008) + 0.72 * np.where(t >= 0.038, np.exp(-(t - 0.038) / 0.014), 0.0)
    whip_l = fft_bandpass(rng.standard_normal(n) * whip_env, 1500.0, 13000.0) * 1.75
    whip_r = fft_bandpass(rng.standard_normal(n) * whip_env, 1500.0, 13000.0) * 1.75

    # Dense overhead arcing crackle cluster (0..360ms)
    crk_l, crk_r = make_crackle_bursts(rng, n, count=36, start_s=0.005, end_s=0.35, decay_ms_range=(2.2, 11.0))

    # Rolling Nordic fell thunder echoes (3 surging low-end swells across 1.4s)
    roll_env = (
        np.exp(-t / 0.24) * 1.10
        + np.where(t > 0.16, np.exp(-(t - 0.16) / 0.34) * (1.0 - np.exp(-(t - 0.16) / 0.04)) * 0.72, 0.0)
        + np.where(t > 0.44, np.exp(-(t - 0.44) / 0.42) * (1.0 - np.exp(-(t - 0.44) / 0.06)) * 0.46, 0.0)
    )
    mid_thunder_l = fft_bandpass(rng.standard_normal(n) * roll_env, 160.0, 820.0, roll_pow=1.0) * 1.15
    mid_thunder_r = fft_bandpass(rng.standard_normal(n) * roll_env, 160.0, 820.0, roll_pow=1.0) * 1.15
    sub_thunder_l = fft_bandpass(rng.standard_normal(n) * roll_env, 30.0, 145.0, roll_pow=1.4) * 3.8
    sub_thunder_r = fft_bandpass(rng.standard_normal(n) * roll_env, 30.0, 145.0, roll_pow=1.4) * 3.8

    left = whip_l + crk_l * 1.2 + mid_thunder_l + sub_thunder_l
    right = whip_r + crk_r * 1.2 + mid_thunder_r + sub_thunder_r
    write_stereo_wav(path, left, right, peak_db=-1.2)


def generate_fire_explosion(path: pathlib.Path, seed: int = 8801, duration: float = 0.88) -> None:
    """Visceral flame detonation: sub-bass pressure blast + roaring combustion + crackling embers."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR

    # 1. Sub-bass concussion punch
    sub_env = (1.0 - np.exp(-t / 0.012)) * np.exp(-t / 0.24)
    sub_l = fft_bandpass(rng.standard_normal(n) * sub_env, 32.0, 115.0, roll_pow=1.3) * 3.6
    sub_r = fft_bandpass(rng.standard_normal(n) * sub_env, 32.0, 115.0, roll_pow=1.3) * 3.6

    # 2. Billowing roaring flame whoosh (turbulent 120-780 Hz)
    roar_env = (1.0 - np.exp(-t / 0.035)) * np.exp(-t / 0.34)
    turb_l = 0.70 + 0.30 * np.sin(t * 28.0 + 0.4) * np.cos(t * 17.0)
    turb_r = 0.70 + 0.30 * np.sin(t * 25.0 + 1.8) * np.cos(t * 19.0)
    roar_l = fft_bandpass(rng.standard_normal(n) * roar_env * turb_l, 120.0, 760.0) * 1.85
    roar_r = fft_bandpass(rng.standard_normal(n) * roar_env * turb_r, 120.0, 760.0) * 1.85

    # 3. Initial flash-ignition air rush + sparse ember crackles in tail
    rush_env = np.exp(-t / 0.085)
    rush_l = fft_bandpass(rng.standard_normal(n) * rush_env, 750.0, 3400.0) * 0.72
    rush_r = fft_bandpass(rng.standard_normal(n) * rush_env, 750.0, 3400.0) * 0.72
    crk_l, crk_r = make_crackle_bursts(rng, n, count=18, start_s=0.06, end_s=0.72, decay_ms_range=(2.0, 6.0))

    left = sub_l + roar_l + rush_l + crk_l * 0.55
    right = sub_r + roar_r + rush_r + crk_r * 0.55
    write_stereo_wav(path, left, right, peak_db=-1.5)


def generate_frost_shatter(path: pathlib.Path, seed: int = 9901, duration: float = 0.68) -> None:
    """Glacier crystal fracture & freezing wind gust (sharp inharmonic ice shards + crisp arctic rush)."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR

    out_l = np.zeros(n, dtype=np.float64)
    out_r = np.zeros(n, dtype=np.float64)

    # 1. Sharp cold air-freeze impact & arctic gust sweep
    wind_env = (1.0 - np.exp(-t / 0.025)) * np.exp(-t / 0.28)
    out_l += fft_bandpass(rng.standard_normal(n) * wind_env, 420.0, 3600.0) * 0.95
    out_r += fft_bandpass(rng.standard_normal(n) * wind_env, 420.0, 3600.0) * 0.95
    out_l += fft_bandpass(rng.standard_normal(n) * np.exp(-t / 0.018), 1800.0, 12000.0) * 0.85
    out_r += fft_bandpass(rng.standard_normal(n) * np.exp(-t / 0.018), 1800.0, 12000.0) * 0.85

    # 2. Staggered inharmonic glacier-ice shard splinters (short damping, NO long bell ring)
    ratios = (1.0, 1.49, 2.27, 3.41)
    for idx in range(15):
        onset = 0.0 if idx < 3 else rng.uniform(0.012, 0.24)
        pos = int(onset * SR)
        if pos >= n - 64:
            continue
        seg_len = min(n - pos, int(0.095 * SR))
        ts = np.arange(seg_len) / SR
        f0 = rng.uniform(2100.0, 4400.0)
        amp = rng.uniform(0.14, 0.34)
        shard = np.zeros(seg_len, dtype=np.float64)
        for r_i, ratio in enumerate(ratios):
            tau = rng.uniform(0.010, 0.032) / (1.0 + r_i * 0.35)
            shard += np.sin(2.0 * np.pi * f0 * ratio * ts) * np.exp(-ts / tau) * (0.55 ** r_i)
        # Add noisy ice crunch attack to each splinter
        shard += fft_bandpass(rng.standard_normal(seg_len) * np.exp(-ts / 0.008), 2600.0, 11000.0) * 0.55
        pan = rng.uniform(0.15, 0.85)
        out_l[pos:pos + seg_len] += shard * amp * (1.0 - pan * 0.6)
        out_r[pos:pos + seg_len] += shard * amp * (0.4 + pan * 0.6)

    write_stereo_wav(path, out_l, out_r, peak_db=-1.6)


def fft_gauss_band(x: np.ndarray, center_hz: float, bw_hz: float) -> np.ndarray:
    """Zero-phase gaussian resonant band (breathy wind formant, no oscillator)."""
    n = len(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    spec = np.fft.rfft(x)
    mag = np.exp(-0.5 * ((freqs - center_hz) / max(1.0, bw_hz)) ** 2)
    return np.fft.irfft(spec * mag, n=n)


def swept_band_noise(rng: np.random.Generator, n: int, c0: float, c1: float, bw_frac: float, chunks: int = 14) -> np.ndarray:
    """Turbulent noise through a formant whose center drifts c0 -> c1 (overlap-added Hann chunks)."""
    out = np.zeros(n, dtype=np.float64)
    hop = n // chunks
    win_len = hop * 2
    win = np.hanning(win_len)
    for k in range(chunks + 1):
        start = k * hop - hop // 2
        frac = k / max(1, chunks)
        center = c0 * (c1 / c0) ** frac
        seg = fft_gauss_band(rng.standard_normal(win_len), center, center * bw_frac) * win
        a = max(0, start)
        b = min(n, start + win_len)
        if b > a:
            out[a:b] += seg[a - start:b - start]
    return out


def generate_frost_wind(path: pathlib.Path, seed: int, duration: float = 0.85) -> None:
    """Arctic blizzard gust: broad smooth turbulent air strata + faint powder-snow shimmer (no resonances)."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR

    def stereo_noise() -> tuple[np.ndarray, np.ndarray]:
        shared = rng.standard_normal(n)
        return (0.30 * shared + 0.70 * rng.standard_normal(n),
                0.30 * shared + 0.70 * rng.standard_normal(n))

    # Smooth asymmetric gust envelope: ~0.16 s rise, rounded crest, gentle ~0.5 s fade.
    crest = 0.16 + 0.04 * rng.random()
    rise = np.clip(t / crest, 0.0, 1.0)
    rise = rise * rise * (3.0 - 2.0 * rise)
    fall = np.exp(-np.maximum(0.0, t - crest) / 0.38)
    gust = rise * fall
    slow = 1.0 + 0.12 * np.sin(2.0 * np.pi * 2.2 * t + rng.uniform(0, 6.28)) + 0.12 * np.sin(2.0 * np.pi * 3.7 * t + rng.uniform(0, 6.28))
    gust = gust * slow

    t_shift = np.clip(t - 0.04, 0.0, None)
    rise2 = np.clip(t_shift / (crest + 0.03), 0.0, 1.0)
    rise2 = rise2 * rise2 * (3.0 - 2.0 * rise2)
    gust_mid = rise2 * np.exp(-np.maximum(0.0, t_shift - crest) / 0.36) * slow

    nl, nr = stereo_noise()
    body_l = fft_bandpass(nl * gust, 75.0, 420.0, roll_pow=1.2) * 1.45
    body_r = fft_bandpass(nr * gust, 75.0, 420.0, roll_pow=1.2) * 1.45

    nl, nr = stereo_noise()
    mid_l = fft_bandpass(nl * gust_mid, 320.0, 1650.0, roll_pow=1.1) * 1.15
    mid_r = fft_bandpass(nr * gust_mid, 320.0, 1650.0, roll_pow=1.1) * 1.15

    nl, nr = stereo_noise()
    air_l = fft_bandpass(nl * gust, 1500.0, 6200.0, roll_pow=1.5) * 0.38
    air_r = fft_bandpass(nr * gust, 1500.0, 6200.0, roll_pow=1.5) * 0.38

    flake_env = gust * (0.6 + 0.4 * rng.random(n))
    nl, nr = stereo_noise()
    flake_l = fft_bandpass(nl * flake_env, 2800.0, 7800.0) * 0.14
    flake_r = fft_bandpass(nr * flake_env, 2800.0, 7800.0) * 0.14

    write_stereo_wav(path, body_l + mid_l + air_l + flake_l, body_r + mid_r + air_r + flake_r, peak_db=-3.5)


def generate_heavy_slam(path: pathlib.Path, seed: int, duration: float = 0.72) -> None:
    """Rock/earth impact: fracture transient + seismic sub shockwave + tumbling stone debris."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR
    crack_env = np.exp(-t / 0.012)
    crack_l = fft_bandpass(rng.standard_normal(n) * crack_env, 900.0, 7500.0) * 1.35
    crack_r = fft_bandpass(rng.standard_normal(n) * crack_env, 900.0, 7500.0) * 1.35
    quake_env = (1.0 - np.exp(-t / 0.008)) * np.exp(-t / 0.20)
    turb = 0.75 + 0.25 * np.sin(t * 17.0 + seed)
    quake_l = fft_bandpass(rng.standard_normal(n) * quake_env * turb, 34.0, 135.0, roll_pow=1.3) * 4.0
    quake_r = fft_bandpass(rng.standard_normal(n) * quake_env * turb, 34.0, 135.0, roll_pow=1.3) * 4.0
    body_env = np.exp(-t / 0.065)
    body_l = fft_bandpass(rng.standard_normal(n) * body_env, 140.0, 700.0) * 1.25
    body_r = fft_bandpass(rng.standard_normal(n) * body_env, 140.0, 700.0) * 1.25
    deb_l, deb_r = make_crackle_bursts(rng, n, count=30, start_s=0.05, end_s=duration * 0.9, decay_ms_range=(3.0, 11.0))
    deb_l = fft_bandpass(deb_l, 400.0, 3800.0) * 0.55
    deb_r = fft_bandpass(deb_r, 400.0, 3800.0) * 0.55
    write_stereo_wav(path, crack_l + quake_l + body_l + deb_l, crack_r + quake_r + body_r + deb_r, peak_db=-1.6)


def generate_melee_swing(path: pathlib.Path, seed: int, duration: float = 0.31, pan_dir: float = 1.0) -> None:
    """Weighted weapon air-whoosh: staggered broadband air strata with natural Doppler taper and subtle stereo arc."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR
    x = np.clip(t / duration, 0.0, 1.0)

    def whoosh_env(apex: float, rise_pow: float, fall_pow: float) -> np.ndarray:
        u = np.clip(x / apex, 0.0, 1.0)
        v = np.clip((x - apex) / max(1e-6, 1.0 - apex), 0.0, 1.0)
        return np.where(x <= apex, np.sin(0.5 * np.pi * u) ** rise_pow, np.cos(0.5 * np.pi * v) ** fall_pow)

    def stereo_noise() -> tuple[np.ndarray, np.ndarray]:
        shared = rng.standard_normal(n)
        return (0.45 * shared + 0.55 * rng.standard_normal(n),
                0.45 * shared + 0.55 * rng.standard_normal(n))

    env_low = whoosh_env(apex=0.46, rise_pow=2.0, fall_pow=1.5)
    env_mid = whoosh_env(apex=0.43, rise_pow=2.3, fall_pow=1.8)
    env_hi = whoosh_env(apex=0.39, rise_pow=2.8, fall_pow=2.6)
    env_air = whoosh_env(apex=0.39, rise_pow=3.2, fall_pow=3.2)

    nl, nr = stereo_noise()
    low_l = fft_bandpass(nl * env_low, 75.0, 340.0, roll_pow=1.3) * 1.65
    low_r = fft_bandpass(nr * env_low, 75.0, 340.0, roll_pow=1.3) * 1.65

    nl, nr = stereo_noise()
    mid_l = fft_bandpass(nl * env_mid, 220.0, 1250.0, roll_pow=1.25) * 1.35
    mid_r = fft_bandpass(nr * env_mid, 220.0, 1250.0, roll_pow=1.25) * 1.35

    nl, nr = stereo_noise()
    hi_l = fft_bandpass(nl * env_hi, 1100.0, 4200.0, roll_pow=1.5) * 0.55
    hi_r = fft_bandpass(nr * env_hi, 1100.0, 4200.0, roll_pow=1.5) * 0.55

    nl, nr = stereo_noise()
    air_l = fft_bandpass(nl * env_air, 3600.0, 7500.0, roll_pow=1.6) * 0.14
    air_r = fft_bandpass(nr * env_air, 3600.0, 7500.0, roll_pow=1.6) * 0.14

    pan = pan_dir * (x - 0.5) * 0.70
    gain_l = np.sqrt(0.5 * (1.0 - pan))
    gain_r = np.sqrt(0.5 * (1.0 + pan))

    left = (low_l + mid_l + hi_l + air_l) * gain_l
    right = (low_r + mid_r + hi_r + air_r) * gain_r
    write_stereo_wav(path, left, right, peak_db=-2.8)


def generate_melee_hit_punch(path: pathlib.Path, seed: int, duration: float = 0.18) -> None:
    """Tactile leather/body punch impact: fast mid-low snap + deep chest thump (zero metallic ring)."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR

    def stereo_noise() -> tuple[np.ndarray, np.ndarray]:
        shared = rng.standard_normal(n)
        return (0.75 * shared + 0.25 * rng.standard_normal(n),
                0.75 * shared + 0.25 * rng.standard_normal(n))

    attack = 1.0 - np.exp(-t / 0.0025)
    thump_env = attack * np.exp(-t / 0.048)
    nl, nr = stereo_noise()
    thump_l = fft_bandpass(nl * thump_env, 52.0, 185.0, roll_pow=1.4) * 3.20
    thump_r = fft_bandpass(nr * thump_env, 52.0, 185.0, roll_pow=1.4) * 3.20

    body_env = attack * np.exp(-t / 0.028)
    nl, nr = stereo_noise()
    body_l = fft_bandpass(nl * body_env, 150.0, 520.0, roll_pow=1.3) * 1.55
    body_r = fft_bandpass(nr * body_env, 150.0, 520.0, roll_pow=1.3) * 1.55

    snap_env = attack * np.exp(-t / 0.011)
    nl, nr = stereo_noise()
    snap_l = fft_bandpass(nl * snap_env, 260.0, 1450.0, roll_pow=1.35) * 1.45
    snap_r = fft_bandpass(nr * snap_env, 260.0, 1450.0, roll_pow=1.35) * 1.45

    air_env = attack * np.exp(-t / 0.014)
    nl, nr = stereo_noise()
    air_l = fft_bandpass(nl * air_env, 900.0, 2600.0, roll_pow=1.6) * 0.22
    air_r = fft_bandpass(nr * air_env, 900.0, 2600.0, roll_pow=1.6) * 0.22

    write_stereo_wav(path, thump_l + body_l + snap_l + air_l, thump_r + body_r + snap_r + air_r, peak_db=-3.2)


def generate_frost_cast(path: pathlib.Path, seed: int, duration: float = 0.42) -> None:
    """Frost-lance launch: crystalline ice-formation snap + rising whistling air zip."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR
    snap_env = np.exp(-t / 0.014)
    snap_l = fft_bandpass(rng.standard_normal(n) * snap_env, 1800.0, 9500.0) * 1.5
    snap_r = fft_bandpass(rng.standard_normal(n) * snap_env, 1800.0, 9500.0) * 1.5
    x = np.clip(t / duration, 0, 1)
    zip_env = (1.0 - np.exp(-t / 0.02)) * np.exp(-t / 0.13)
    zip_l = swept_band_noise(rng, n, 520.0, 2900.0, 0.30, chunks=10) * zip_env
    zip_r = swept_band_noise(rng, n, 480.0, 3100.0, 0.30, chunks=10) * zip_env
    crk_l, crk_r = make_crackle_bursts(rng, n, count=16, start_s=0.004, end_s=0.22, decay_ms_range=(0.8, 2.6))
    crk_l = fft_bandpass(crk_l, 3200.0, 11000.0) * 0.42
    crk_r = fft_bandpass(crk_r, 3200.0, 11000.0) * 0.42
    low_env = (1.0 - np.exp(-t / 0.01)) * np.exp(-t / 0.09)
    low_l = fft_bandpass(rng.standard_normal(n) * low_env, 70.0, 300.0) * 0.8
    low_r = fft_bandpass(rng.standard_normal(n) * low_env, 70.0, 300.0) * 0.8
    write_stereo_wav(path, snap_l + zip_l * 2.1 + crk_l + low_l, snap_r + zip_r * 2.1 + crk_r + low_r, peak_db=-1.8)


def generate_spectral_wail(path: pathlib.Path, seed: int = 6601, duration: float = 0.95) -> None:
    """Banshee wail: breathy noise through drifting narrow wind formants (no oscillators)."""
    rng = np.random.default_rng(seed)
    n = int(SR * duration)
    t = np.arange(n) / SR
    x = np.clip(t / duration, 0, 1)
    env = np.sin(x * np.pi) ** 1.1
    vib = 0.80 + 0.20 * np.sin(t * 2.0 * np.pi * 5.2)
    out_l = np.zeros(n)
    out_r = np.zeros(n)
    for c0, c1, gain in ((880.0, 520.0, 1.0), (1760.0, 1040.0, 0.55), (2840.0, 1700.0, 0.30)):
        out_l += swept_band_noise(rng, n, c0, c1, 0.07, chunks=16) * gain
        out_r += swept_band_noise(rng, n, c0 * 1.01, c1 * 1.01, 0.07, chunks=16) * gain
    breath_l = fft_bandpass(rng.standard_normal(n), 1500.0, 6500.0) * 0.12
    breath_r = fft_bandpass(rng.standard_normal(n), 1500.0, 6500.0) * 0.12
    rumble_l = fft_bandpass(rng.standard_normal(n), 40.0, 200.0) * 0.55
    rumble_r = fft_bandpass(rng.standard_normal(n), 40.0, 200.0) * 0.55
    left = (out_l * 3.2 + breath_l) * env * vib + rumble_l * env
    right = (out_r * 3.2 + breath_r) * env * vib + rumble_r * env
    write_stereo_wav(path, left, right, peak_db=-2.4)


def main() -> None:
    SFX_DIR.mkdir(parents=True, exist_ok=True)
    generate_frost_wind(SFX_DIR / "sfx_frost_wind.wav", seed=5101, duration=0.88)
    generate_frost_wind(SFX_DIR / "sfx_frost_wind_2.wav", seed=5233, duration=0.80)
    generate_heavy_slam(SFX_DIR / "sfx_heavy_slam.wav", seed=5301)
    generate_heavy_slam(SFX_DIR / "sfx_heavy_slam_2.wav", seed=5417, duration=0.66)
    generate_melee_swing(SFX_DIR / "sfx_melee_swing.wav", seed=5501, duration=0.31, pan_dir=1.0)
    generate_melee_swing(SFX_DIR / "sfx_melee_swing_2.wav", seed=5623, duration=0.26, pan_dir=-1.0)
    generate_melee_hit_punch(SFX_DIR / "sfx_melee_hit.wav", seed=5901, duration=0.18)
    generate_melee_hit_punch(SFX_DIR / "sfx_melee_hit_2.wav", seed=5947, duration=0.15)
    generate_frost_cast(SFX_DIR / "sfx_frost_cast.wav", seed=5701)
    generate_frost_cast(SFX_DIR / "sfx_frost_cast_2.wav", seed=5839, duration=0.38)
    generate_spectral_wail(SFX_DIR / "sfx_spectral_wail.wav")
    generate_frost_shatter(SFX_DIR / "sfx_frost_shatter_2.wav", seed=9923, duration=0.62)
    generate_lightning_crack(SFX_DIR / "sfx_arcane_zap.wav", seed=4101, duration=0.50)
    generate_lightning_crack(SFX_DIR / "sfx_lightning_crack_2.wav", seed=4207, duration=0.54)
    generate_lightning_crack(SFX_DIR / "sfx_lightning_crack_3.wav", seed=4319, duration=0.48)
    generate_thunder_strike(SFX_DIR / "sfx_thunder_strike.wav", seed=7701, duration=1.45)
    generate_fire_explosion(SFX_DIR / "sfx_fire_explosion.wav", seed=8801, duration=0.88)
    generate_frost_shatter(SFX_DIR / "sfx_frost_shatter.wav", seed=9901, duration=0.68)
    print(f"Generated elemental + mob combat SFX WAVs in {SFX_DIR}")


if __name__ == "__main__":
    main()
