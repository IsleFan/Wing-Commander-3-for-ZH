#pragma once

namespace wc::mouse {
struct Turn {
    long x = 0, y = 0;
};

// One sample per WC3 flight update. A warp to the client centre establishes
// the origin for the next sample. Never carry excess motion into later frames.
class RelativeMouse {
    bool ready = false;
    long originX = 0, originY = 0;
    unsigned last = 0;

    static long axis(long delta, unsigned ticks, int sensitivity) {
        // WC3 applies the turn rate for ticks/256 seconds. Normalize for
        // the simulation step, preserving the stock +/-256 axis limits.
        const double rate = delta * 48.0 * sensitivity / (100.0 * ticks);
        if (rate >= 256) return 256;
        if (rate <= -256) return -256;
        return static_cast<long>(rate + (rate < 0 ? -0.5 : 0.5));
    }
public:
    void reset() { ready = false; }
    Turn sample(long x, long y, long cx, long cy, unsigned now, unsigned ticks,
                int sensitivity, bool invert) {
        const bool valid = ready && cx == originX && cy == originY && now - last <= 200;
        ready = true;
        originX = cx;
        originY = cy;
        last = now;
        if (!valid || !ticks) return {};
        const long pitch = axis(y - cy, ticks, sensitivity);
        return {axis(x - cx, ticks, sensitivity), invert ? -pitch : pitch};
    }
};

bool relative();
void reset();
bool steer(long* x, long* y);
}
