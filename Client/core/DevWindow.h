#pragma once
#include "CDevInstanceManager.h"
#include "DevProfileIcon.h"
#include <shobjidl.h>
#include <propkey.h>
#include <propvarutil.h>
#pragma comment(lib, "propsys.lib")

namespace MtaDev
{
    // WM_SETICON borrows both handles. Keep them alive across device recreation
    // and never destroy a class icon or a handle owned by the original game.
    struct WindowIcons
    {
        unsigned int id = wcstoul(Id().c_str(), nullptr, 10);
        Path         file = Root() / L"icon.ico";
        HICON        smallIcon = ProfileIcon(id, GetSystemMetrics(SM_CXSMICON), file.c_str());
        HICON        largeIcon = ProfileIcon(id, GetSystemMetrics(SM_CXICON), file.c_str());

        ~WindowIcons()
        {
            if (smallIcon)
                DestroyIcon(smallIcon);
            if (largeIcon)
                DestroyIcon(largeIcon);
        }
    };

    // Called from both original title-setting sites, including recreated devices.
    inline void IdentifyWindow(HWND window)
    {
        static const WindowIcons icons;
        if (icons.smallIcon)
            SendMessageW(window, WM_SETICON, ICON_SMALL, reinterpret_cast<LPARAM>(icons.smallIcon));
        if (icons.largeIcon)
            SendMessageW(window, WM_SETICON, ICON_BIG, reinterpret_cast<LPARAM>(icons.largeIcon));
        auto name = Environment(L"MTA_DEV_NAME");
        if (name.empty())
            name = Setting(L"name");
        std::wstring title = L"MTA: San Andreas";
#ifdef MTA_DEBUG
        title += L" [DEBUG]";
#endif
        title += L" [" + Id() + L"]";
        if (ValidLabel(name))
            title += L" - " + name;
        if (!SetWindowTextW(window, title.c_str()))
            Log(L"title error=" + std::to_wstring(GetLastError()));

        // A marker lets the external manager distinguish this HWND from crash
        // dialogs and CEF children even if Windows later reuses the process ID.
        SetPropW(window, L"MTA.Dev.Profile", reinterpret_cast<HANDLE>(static_cast<UINT_PTR>(wcstoul(Id().c_str(), nullptr, 10))));
        HRESULT         init = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
        IPropertyStore* store = nullptr;
        HRESULT         result = SHGetPropertyStoreForWindow(window, IID_PPV_ARGS(&store));
        if (SUCCEEDED(result))
        {
            PROPVARIANT value{};
            result = InitPropVariantFromString(AppId().c_str(), &value);
            if (SUCCEEDED(result))
            {
                result = store->SetValue(PKEY_AppUserModel_ID, value);
                if (SUCCEEDED(result))
                    result = store->Commit();
                PropVariantClear(&value);
            }
            store->Release();
        }
        if (SUCCEEDED(init))
            CoUninitialize();
        Log(L"HWND=" + std::to_wstring(reinterpret_cast<UINT_PTR>(window)) + L" AppID hr=" + std::to_wstring(result));
    }
}
