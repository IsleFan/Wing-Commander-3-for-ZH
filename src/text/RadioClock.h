#pragma once

namespace wc::flight {
// VLC 3 exposes a stepped playback clock. Fill in the gap between samples,
// but never let the HUD run more than one update ahead of a stalled video.
class RadioClock {
    long long sample = -1, shown = -1;
    unsigned long long tick = 0;
public:
    long long position(long long player, unsigned long long now) {
        if (player < 0) {
            sample = shown = -1;
            return -1;
        }
        if (player != sample) {
            if (player < sample) shown = -1;  // seek or restart
            sample = player;
            tick = now;
        }
        const auto gap = now - tick;
        const long long estimate = sample + (gap > 500 ? 500 : static_cast<long long>(gap));
        if (estimate > shown) shown = estimate;
        return shown;
    }
};
}
