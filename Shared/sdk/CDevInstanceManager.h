// Development builds only. Each DLL reads the same inherited process context.
// Only Multi Theft Auto.exe reserves a slot. No process or window enumeration.
#pragma once
#include <windows.h>
#include <filesystem>
#include <algorithm>
#include <string>
#include <vector>
#include <memory>
#include <cstdio>

namespace MtaDev
{
    using Path = std::filesystem::path;

    inline std::wstring Environment(const wchar_t* key)
    {
        wchar_t value[1024]{};
        const auto count = GetEnvironmentVariableW(key, value, 1024);
        return count && count < 1024 ? std::wstring(value, count) : L"";
    }

    inline std::wstring Number(unsigned long number)
    {
        return (number < 10 ? L"0" : L"") + std::to_wstring(number);
    }

    inline bool ValidId(const std::wstring& id)
    {
        return !id.empty() && id.size() <= 9 && id.find_first_not_of(L"0123456789") == std::wstring::npos &&
               id != L"00" && id == Number(wcstoul(id.c_str(), nullptr, 10));
    }

    inline bool ValidLabel(const std::wstring& label)
    {
        return !label.empty() && label.size() <= 40 && label.find_first_of(L"\\/:*?\"<>|[]") == std::wstring::npos &&
               label != L"." && label != L".." && label.find_first_not_of(L" ") != std::wstring::npos &&
               label.find_first_of(L"\r\n\t") == std::wstring::npos &&
               std::none_of(label.begin(), label.end(), [](wchar_t c) { return c < 32; });
    }

    inline std::wstring Id() { return Environment(L"MTA_DEV_ID"); }
    inline Path Root() { return Path(Environment(L"MTA_DEV_ROOT")); }
    inline Path Logs() { return Root() / L"logs"; }
    inline Path Config() { return Root() / L"config"; }
    inline Path CefRoot() { return Root() / L"cef" / L"cache"; }
    inline std::wstring AppId() { return L"MTA.DevClient.Instance" + Id(); }

    inline std::wstring Setting(const wchar_t* key)
    {
        wchar_t value[128]{};
        GetPrivateProfileStringW(L"profile", key, L"", value, 128, (Root() / L"profile.ini").c_str());
        return value;
    }

    inline void Log(const std::wstring& message)
    {
        if (!Root().is_absolute())
            return;
        SYSTEMTIME now{};
        GetLocalTime(&now);
        HANDLE file = CreateFileW((Logs() / L"manager.log").c_str(), FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_ALWAYS, 0, nullptr);
        if (file == INVALID_HANDLE_VALUE)
            return;
        wchar_t line[2048]{};
        swprintf_s(line, L"%04u-%02u-%02u %02u:%02u:%02u [%ls] run=%ls pid=%lu %ls\r\n", now.wYear, now.wMonth, now.wDay, now.wHour, now.wMinute,
                   now.wSecond, Id().c_str(), Environment(L"MTA_DEV_RUN").c_str(), GetCurrentProcessId(), message.c_str());
        char encoded[8192]{};
        const int size = WideCharToMultiByte(CP_UTF8, 0, line, -1, encoded, sizeof(encoded), nullptr, nullptr);
        DWORD written{};
        if (size > 1)
            WriteFile(file, encoded, size - 1, &written, nullptr);
        CloseHandle(file);
    }

    inline HANDLE Reservation()
    {
        return reinterpret_cast<HANDLE>(static_cast<UINT_PTR>(wcstoul(Environment(L"MTA_DEV_HANDLE").c_str(), nullptr, 10)));
    }

    // The launcher and GTA must both retain the kernel file object. Inherit only
    // the reservation, never arbitrary open handles or a PID found by name.
    inline BOOL StartGame(LPCWSTR file, LPWSTR args, LPCWSTR cwd, DWORD flags, PROCESS_INFORMATION* info)
    {
        HANDLE lease = Reservation();
        SIZE_T bytes = 0;
        InitializeProcThreadAttributeList(nullptr, 1, 0, &bytes);
        std::vector<BYTE> storage(bytes);
        STARTUPINFOEXW startup{};
        startup.StartupInfo.cb = sizeof(startup);
        startup.lpAttributeList = reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(storage.data());
        if (!InitializeProcThreadAttributeList(startup.lpAttributeList, 1, 0, &bytes))
            return FALSE;
        BOOL result = SetHandleInformation(lease, HANDLE_FLAG_INHERIT, HANDLE_FLAG_INHERIT) && UpdateProcThreadAttribute(startup.lpAttributeList, 0, PROC_THREAD_ATTRIBUTE_HANDLE_LIST, &lease, sizeof(lease), nullptr, nullptr) &&
                      CreateProcessW(file, args, nullptr, nullptr, TRUE, flags | EXTENDED_STARTUPINFO_PRESENT, nullptr, cwd, &startup.StartupInfo, info);
        DWORD error = result ? 0 : GetLastError();
        SetHandleInformation(lease, HANDLE_FLAG_INHERIT, 0);
        DeleteProcThreadAttributeList(startup.lpAttributeList);
        Log(result ? L"GTA pid=" + std::to_wstring(info->dwProcessId) : L"CreateProcess error=" + std::to_wstring(error));
        SetLastError(error);
        return result;
    }

    class CDevInstanceManager
    {
    public:
        CDevInstanceManager() = default;
        CDevInstanceManager(const CDevInstanceManager&) = delete;
        CDevInstanceManager& operator=(const CDevInstanceManager&) = delete;
        ~CDevInstanceManager()
        {
            if (m_Lease != INVALID_HANDLE_VALUE)
                CloseHandle(m_Lease);
        }

        std::wstring Acquire(const Path& profiles, const std::wstring& requested, const std::wstring& label)
        {
            if (!profiles.is_absolute() || (!requested.empty() && !ValidId(requested)) || (!label.empty() && !ValidLabel(label)))
                return L"Perfil ou caminho inválido.";
            for (unsigned long n = 1; n <= 999999999; ++n)
            {
                const auto id = requested.empty() ? Number(n) : requested;
                const Path root = profiles / id;
                std::error_code ec;
                std::filesystem::create_directories(root, ec);
                if (ec || (GetFileAttributesW(root.c_str()) & FILE_ATTRIBUTE_REPARSE_POINT))
                    return L"Diretório de perfil indisponível. " + root.wstring();

                // The file may survive a crash. Only the OS sharing check decides ownership.
                m_Lease = CreateFileW((root / L"instance.lock").c_str(), GENERIC_READ | GENERIC_WRITE, 0, nullptr, OPEN_ALWAYS, FILE_FLAG_OPEN_REPARSE_POINT, nullptr);
                if (m_Lease == INVALID_HANDLE_VALUE)
                {
                    const auto error = GetLastError();
                    if (error != ERROR_SHARING_VIOLATION)
                        return L"Não foi possível reservar o perfil " + id + L" (Win32 " + std::to_wstring(error) + L").";
                    if (!requested.empty())
                        return L"O perfil " + id + L" já está em uso.";
                    continue;
                }

                FILETIME time{};
                GetSystemTimeAsFileTime(&time);
                const auto run = std::to_wstring(time.dwHighDateTime) + L"-" + std::to_wstring(time.dwLowDateTime) + L"-" + std::to_wstring(GetCurrentProcessId());
                if (!SetEnvironmentVariableW(L"MTA_DEV_ID", id.c_str()) || !SetEnvironmentVariableW(L"MTA_DEV_ROOT", root.c_str()) ||
                    !SetEnvironmentVariableW(L"MTA_DEV_RUN", run.c_str()) || !SetEnvironmentVariableW(L"MTA_DEV_NAME", label.c_str()) ||
                    !SetEnvironmentVariableW(L"MTA_DEV_HANDLE", std::to_wstring(reinterpret_cast<UINT_PTR>(m_Lease)).c_str()) || Root() != root)
                    return L"Falha ao preparar o ambiente do perfil.";

                for (const Path& directory : {Logs(), Config(), root / L"cef", CefRoot(), root / L"data", root / L"data/GTA San Andreas",
                                              root / L"common", root / L"temp", root / L"screenshots", root / L"downloads",
                                              root / L"downloads/resources", root / L"downloads/priv", Logs() / L"dumps", Logs() / L"dumps/private"})
                {
                    std::filesystem::create_directories(directory, ec);
                    if (ec || (GetFileAttributesW(directory.c_str()) & FILE_ATTRIBUTE_REPARSE_POINT))
                        return L"Não foi possível preparar " + directory.wstring();
                    HANDLE probe = CreateFileW((directory / (run + L".tmp")).c_str(), GENERIC_WRITE | DELETE, 0, nullptr, CREATE_NEW,
                                               FILE_ATTRIBUTE_TEMPORARY | FILE_FLAG_DELETE_ON_CLOSE, nullptr);
                    if (probe == INVALID_HANDLE_VALUE)
                        return L"Sem acesso de escrita em " + directory.wstring();
                    CloseHandle(probe);
                }
                Log(L"start root=" + root.wstring() + L" cef=" + CefRoot().wstring());
                return {};
            }
            return L"Nenhum perfil disponível.";
        }

    private:
        HANDLE m_Lease = INVALID_HANDLE_VALUE;
    };
}
