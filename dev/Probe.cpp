#define NOMINMAX
#include "DevCommandLine.h"
#include <iostream>

int main(int argc, char** argv)
{
    using namespace MtaDev;
    if (argc == 2 && std::string(argv[1]) == "child")
    {
        if (!SetHandleInformation(Reservation(), HANDLE_FLAG_INHERIT, 0))
            return 3;
        Sleep(2500);
        return 0;
    }

    CDevInstanceManager manager;
    std::string forward;
    std::wstring id, name;
    const auto raw = GetCommandLineA();
    const auto start = *raw == '"' ? strchr(raw + 1, '"') + 1 : raw + strcspn(raw, " ");
    if (!Parse(start, forward, id, name).empty())
        return 2;
    auto error = manager.Acquire(Environment(L"MTA_TEST_ROOT"), id, name);
    if (!error.empty())
        return 1;
    std::wcout << Id() << std::endl;
    if (forward == "inherit")
    {
        wchar_t exe[MAX_PATH]{};
        GetModuleFileNameW(nullptr, exe, MAX_PATH);
        PROCESS_INFORMATION info{};
        wchar_t cmd[] = L"probe child";
        if (!StartGame(exe, cmd, nullptr, 0, &info))
            return 4;
        CloseHandle(info.hThread);
        CloseHandle(info.hProcess);
    }
    else if (forward == "hold")
        Sleep(30000);
    else if (!forward.empty() && forward != "mtasa://localhost:22003")
        return 5;
    return 0;
}
