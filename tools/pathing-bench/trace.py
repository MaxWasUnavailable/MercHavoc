# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy==2.4.6", "pillow==13.0.0"]
# ///
"""Measures and draws the traces of the pathing bench's follow runs (`pathing bench trace`, saved by tools/pathing-bench.ps1).

    uv run tools/pathing-bench/trace.py <trace.csv or folder>...                        # a table line per member
        # while the player walks: how often a member brakes, how much its speed swings, how far it is off the player's, how far it
        # is from its place (mean and 95th percentile), how often its place changes; from its first walk on: seconds it drives in reverse, in the
        # player's way and in its line of fire; while the player stands: how far it drives and turns a minute,
        # and for how long and how far a minute with no hit on it in the last four seconds
    uv run tools/pathing-bench/trace.py --draw out.png --title Before a.csv --title After b.csv [--from 0 --to 60]
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

FIELDS = ["x", "y", "vx", "vy", "facing", "px", "py", "kept", "number", "yield", "backing", "strikes", "input", "hits"]
COLOURS = [(214, 84, 52), (40, 120, 190), (60, 150, 80), (150, 90, 180), (190, 140, 30)]
PLAYER = (60, 60, 60)
WALKING, STOPPED = 2.0, 0.5  # speeds, in units a second
DRIVING, BRAKED = 0.9, 0.5  # parts of the player's speed: a member that drove and then falls below the lower one brakes
WAY, CONE, SETTLING = 15.0, 6.0, 4.0  # units ahead of the player, degrees either side of its aim, seconds
LEAST_REST = 0.05  # minutes the player has to stand for a member's rest to count
UNDER_FIRE = 4.0  # seconds after a hit
JUMP = 3.0  # units a place moves relative to the player from one sample to the next


class Trace:
    def __init__(self, path):
        self.path = Path(path)
        player, self.names, self.reach, self.top, rows, members = 1.0, [], [], [], [], []
        for line in self.path.read_text(encoding="utf-8").splitlines():
            if line.startswith("player,"):
                player = float(line.split(",")[1])
            elif line.startswith("vehicle,"):
                _, _, name, reach, top, _ = line.split(",")
                self.names.append(name)
                self.reach.append(float(reach))
                self.top.append(float(top))
            elif line[:1].isdigit():
                first, *rest = line.split("|")
                rows.append([float(v) for v in first.split(",")])
                members.append([[float(v) for v in part.split(",")] for part in rest])
        self.player_reach = player
        self.p = np.array(rows)
        self.m = np.array(members)
        self.t = self.p[:, 0]
        self.at = self.p[:, 1:3]
        self.v = self.p[:, 3:5]
        self.speed = np.hypot(self.v[:, 0], self.v[:, 1])
        self.dt = np.minimum(np.diff(self.t, append=self.t[-1] + 0.1), 0.5)

    def member(self, i):
        return {name: self.m[:, i, k] for k, name in enumerate(FIELDS)}


def held_for(flags, t, seconds):
    """True where the flag has been set for the time."""
    out, since = np.zeros(len(flags), bool), None
    for i, flag in enumerate(flags):
        since = (t[i] if since is None else since) if flag else None
        out[i] = flag and t[i] - since >= seconds
    return out


def for_after(flags, t, seconds):
    """True where the flag was set within the time before."""
    last = np.maximum.accumulate(np.where(flags, t, -np.inf))
    return t - last <= seconds


def measure(trace, i):
    m = trace.member(i)
    at = np.stack([m["x"], m["y"]], 1)
    speed = np.hypot(m["vx"], m["vy"])
    angle = np.radians(m["facing"])
    forward = m["vx"] * np.cos(angle) + m["vy"] * np.sin(angle)
    walking = held_for(trace.speed > WALKING, trace.t, 1.5)
    standing = held_for(trace.speed < STOPPED, trace.t, SETTLING)
    minutes = max(trace.dt[walking].sum() / 60, 1e-6)
    rest = trace.dt[standing].sum() / 60
    calm = standing & ~for_after(np.diff(m["hits"], prepend=0) > 0, trace.t, UNDER_FIRE)
    calm_rest = trace.dt[calm].sum() / 60

    brakes, moving = 0, False
    for k in range(len(speed)):
        if speed[k] > DRIVING * trace.speed[k]:
            moving = True
        elif speed[k] < BRAKED * trace.speed[k]:
            brakes += moving and walking[k]
            moving = False

    place = np.stack([m["px"], m["py"]], 1)
    offset = place - trace.at
    jumps = np.hypot(*np.diff(offset, axis=0).T) > JUMP
    changes = (np.diff(m["number"]) != 0) | (np.diff(m["kept"]) != 0) | jumps
    away = np.hypot(*(place - at).T)

    way = trace.v / np.maximum(trace.speed, 0.01)[:, None]
    off = at - trace.at
    ahead = (off * way).sum(1)
    beside = np.abs(off[:, 0] * way[:, 1] - off[:, 1] * way[:, 0])
    in_way = (trace.speed > WALKING) & (ahead > 0) & (ahead < WAY) & (beside < trace.reach[i] + trace.player_reach)

    aim = trace.p[:, 6:8] - trace.at
    length = np.maximum(np.hypot(*aim.T), 0.01)
    line = aim / length[:, None]
    along = (off * line).sum(1)
    across = np.abs(off[:, 0] * line[:, 1] - off[:, 1] * line[:, 0])
    in_line = (along > trace.player_reach) & (along < length) & (across < trace.reach[i] + 1 + along * np.tan(np.radians(CONE)))

    begun = np.maximum.accumulate(walking)
    turn = np.abs((np.diff(m["facing"]) + 180) % 360 - 180)
    return {
        "brakes/min": brakes / minutes,
        "swing": speed[walking].std() if walking.any() else 0,
        "off speed": np.abs(speed - trace.speed)[walking].mean() if walking.any() else 0,
        "from place": away[walking].mean() if walking.any() else 0,
        "worst": np.percentile(away[walking], 95) if walking.any() else 0,
        "changes/min": changes[walking[1:]].sum() / minutes,
        "back s": trace.dt[(forward < -STOPPED) & begun].sum(),
        "way s": trace.dt[in_way & begun].sum(),
        "line s": trace.dt[in_line & begun].sum(),
        "rest drive/min": (speed * trace.dt)[standing].sum() / rest if rest > LEAST_REST else float("nan"),
        "calm s": calm_rest * 60,
        "calm drive/min": (speed * trace.dt)[calm].sum() / calm_rest if calm_rest > LEAST_REST else float("nan"),
        "rest turn/min":turn[standing[1:]].sum() / rest if rest > LEAST_REST else float("nan"),
    }


def table(paths):
    files = [f for p in paths for f in (sorted(Path(p).glob("*.csv")) if Path(p).is_dir() else [Path(p)])]
    head = None
    for f in files:
        trace = Trace(f)
        for i, name in enumerate(trace.names):
            values = measure(trace, i)
            if head is None:
                head = list(values)
                print(f"{'run':34} {'member':10}" + "".join(f"{h:>15}" for h in head))
            print(f"{f.stem[:34]:34} {name:10}" + "".join(f"{values[h]:15.1f}" for h in head))


def draw(out, titles, paths, start, end):
    scale, width, map_width, height, chart = 2, 1500, 640, 460, 110
    traces = [Trace(p) for p in paths]
    count = max(len(t.names) for t in traces)
    height = max(height, 50 + count * (chart + 22))
    image = Image.new("RGB", (width * scale, height * len(traces) * scale), "white")
    d = ImageDraw.Draw(image)
    font, bold = ImageFont.load_default(12 * scale), ImageFont.load_default(17 * scale)
    window = [(t.t >= start) & (t.t <= end) for t in traces]
    points = np.concatenate([np.concatenate([t.at[w], t.m[w][:, :, :2].reshape(-1, 2)]) for t, w in zip(traces, window)])
    low, high = points.min(0) - 4, points.max(0) + 4
    unit = min((map_width - 30) / (high[0] - low[0]), (height - 70) / (high[1] - low[1]))
    fastest = max(max(np.hypot(t.m[w][:, :, 2], t.m[w][:, :, 3]).max() for t, w in zip(traces, window)), 1)
    for row, (trace, w) in enumerate(zip(traces, window)):
        top = row * height

        def spot(p):
            return ((15 + (p[0] - low[0]) * unit) * scale, (top + height - 20 - (p[1] - low[1]) * unit) * scale)

        def path(at, colour, line, dots):
            pts = [spot(p) for p in at]
            d.line(pts, fill=colour, width=line * scale, joint="curve")
            for x, y in dots:
                d.ellipse([x - 2.5 * scale, y - 2.5 * scale, x + 2.5 * scale, y + 2.5 * scale], fill=colour)

        d.text((15 * scale, (top + 8) * scale), titles[row], fill="black", font=bold)
        t = trace.t[w]
        seconds = [int(np.searchsorted(t, s)) for s in np.arange(np.ceil(t[0]), t[-1], 1.0)]
        path(trace.at[w], PLAYER, 3, [])
        for i, name in enumerate(trace.names):
            at = trace.m[w][:, i, :2]
            path(at, COLOURS[i], 1, [spot(at[k]) for k in seconds])
        left, right = map_width + 40, width - 15
        walk = trace.speed[w]
        for i, name in enumerate(trace.names):
            y0 = top + 50 + i * (chart + 22)
            speed = np.hypot(trace.m[w][:, i, 2], trace.m[w][:, i, 3])

            def at_time(k, v):
                return ((left + (t[k] - t[0]) / max(t[-1] - t[0], 1) * (right - left)) * scale, (y0 + chart - v / fastest * chart) * scale)

            d.text((left * scale, (y0 - 16) * scale), f"{name.replace('_', ' ')}: speed (grey: the player)", fill=COLOURS[i], font=font)
            d.line([(left * scale, (y0 + chart) * scale), (right * scale, (y0 + chart) * scale)], fill=(200, 200, 200), width=scale)
            d.polygon([at_time(0, 0)] + [at_time(k, walk[k]) for k in range(len(t))] + [at_time(len(t) - 1, 0)], fill=(225, 225, 225))
            d.line([at_time(k, speed[k]) for k in range(len(t))], fill=COLOURS[i], width=2 * scale)
    image.resize((width, height * len(traces)), Image.LANCZOS).save(out)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("paths", nargs="+")
    parser.add_argument("--draw")
    parser.add_argument("--title", action="append", default=[])
    parser.add_argument("--from", dest="start", type=float, default=0)
    parser.add_argument("--to", dest="end", type=float, default=1e9)
    options = parser.parse_args()
    if options.draw:
        titles = options.title + [Path(p).stem for p in options.paths[len(options.title):]]
        draw(options.draw, titles, options.paths, options.start, options.end)
    else:
        table(options.paths)
