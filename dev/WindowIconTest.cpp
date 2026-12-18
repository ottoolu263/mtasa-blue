// Verify the same window identification path without launching the game.
#define NOMINMAX
#include <windows.h>
#include "DevWindow.h"
#include <iostream>

int main()
{
    SetEnvironmentVariableW(L"MTA_DEV_ID", L"02");
    SetEnvironmentVariableW(L"MTA_DEV_ROOT", std::filesystem::absolute(L"Build").c_str());
    HICON first{};
    for (int attempt = 0; attempt < 2; ++attempt)
    {
        HWND window = CreateWindowExW(0, L"STATIC", L"", WS_OVERLAPPEDWINDOW, 0, 0, 100, 100, nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
        if (!window)
            return 1;
        MtaDev::IdentifyWindow(window);
        for (auto size : {ICON_SMALL, ICON_BIG})
        {
            auto     icon = reinterpret_cast<HICON>(SendMessageW(window, WM_GETICON, size, 0));
            ICONINFO info{};
            if (!icon || !GetIconInfo(icon, &info))
                return 2;
            DeleteObject(info.hbmMask);
            DeleteObject(info.hbmColor);
            if (size == ICON_BIG)
            {
                if (attempt && first != icon)
                    return 3;
                first = icon;
            }
        }
        if (!DestroyWindow(window))
            return 4;
    }
    std::cout << "WM_GETICON OK: small and large, two hidden windows.\n";
    return 0;
}
