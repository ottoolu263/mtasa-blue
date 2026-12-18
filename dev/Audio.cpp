// Only touch audio sessions owned exclusively by the requested game process.
// AUDCLNT_S_NO_SINGLE_PROCESS is a success HRESULT but cannot prove ownership.
#include <windows.h>
#include "../Shared/sdk/DevProfileIcon.h"
#include <mmdeviceapi.h>
#include <audiopolicy.h>
#include <wrl/client.h>

using Microsoft::WRL::ComPtr;

// The WPF panel copies the preview pixels and releases this HICON.
extern "C" __declspec(dllexport) HICON __cdecl CreateProfileIcon(unsigned int id, int size, const wchar_t* custom)
{
    return MtaDev::ProfileIcon(id, size, custom);
}

extern "C" __declspec(dllexport) int __cdecl SetGameAudio(DWORD pid, int volume, int mute)
{
    if (!pid || volume < -1 || volume > 100 || mute < -1 || mute > 1)
        return -1;

    ComPtr<IMMDeviceEnumerator> enumerator;
    ComPtr<IMMDeviceCollection> devices;
    UINT                        count = 0;
    if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator))) ||
        FAILED(enumerator->EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, &devices)) || FAILED(devices->GetCount(&count)))
        return -1;

    int changed = 0;
    for (UINT i = 0; i < count; ++i)
    {
        ComPtr<IMMDevice>               device;
        ComPtr<IAudioSessionManager2>   manager;
        ComPtr<IAudioSessionEnumerator> sessions;
        int                             size = 0;
        if (FAILED(devices->Item(i, &device)) ||
            FAILED(device->Activate(__uuidof(IAudioSessionManager2), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(manager.GetAddressOf()))) ||
            FAILED(manager->GetSessionEnumerator(&sessions)) || FAILED(sessions->GetCount(&size)))
            continue;
        for (int index = 0; index < size; ++index)
        {
            ComPtr<IAudioSessionControl>  control;
            ComPtr<IAudioSessionControl2> details;
            ComPtr<ISimpleAudioVolume>    level;
            DWORD                         owner = 0;
            AudioSessionState             state{};
            if (FAILED(sessions->GetSession(index, &control)) || FAILED(control.As(&details)) || FAILED(control->GetState(&state)) ||
                state == AudioSessionStateExpired || details->GetProcessId(&owner) != S_OK || owner != pid || FAILED(control.As(&level)))
                continue;
            if (volume >= 0 && FAILED(level->SetMasterVolume(volume / 100.0f, nullptr)))
                continue;
            if (mute >= 0 && FAILED(level->SetMute(mute, nullptr)))
                continue;
            ++changed;
        }
    }
    return changed;
}
