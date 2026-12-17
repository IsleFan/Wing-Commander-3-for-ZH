#pragma once
#include <cstdint>
#include <cstring>

namespace wc {
enum class ChoiceStyle { Available, Selected, Unavailable };

inline ChoiceStyle movieChoiceStyle(int side, bool highlight, const unsigned char* palette) {
    // The highlight callback supplies a different palette. Never read the
    // base palette's surrounding fields from that callback.
    if (highlight) return ChoiceStyle::Selected;

    // In the WC3W build verified by check_game(), both base draws pass the
    // palette at +0x170. The input lock is at +0x60. WC3W's selection
    // at +0x64 uses 1 for y=10 (top), 0 for y=471-fontHeight (bottom).
    // Our overlay indexes the top line first, the opposite order.
    std::int32_t locked, selection;
    std::memcpy(&locked, palette - (0x170 - 0x60), sizeof locked);
    std::memcpy(&selection, palette - (0x170 - 0x64), sizeof selection);
    if (locked != 1 || (selection != 0 && selection != 1))
        return ChoiceStyle::Available;
    const int selectedSide = selection == 1 ? 0 : 1;
    return side == selectedSide ? ChoiceStyle::Selected : ChoiceStyle::Unavailable;
}
}
