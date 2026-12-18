// Keep MTA's original argument spelling (including quotes in connect URIs).
#pragma once
#include "CDevInstanceManager.h"
#include <shellapi.h>

namespace MtaDev
{
    inline std::wstring Parse(const char* raw, std::string& forwarded, std::wstring& id, std::wstring& name)
    {
        int count = 0;
        auto args = CommandLineToArgvW(GetCommandLineW(), &count);
        if (!args)
            return L"Linha de comando inválida.";
        std::unique_ptr<void, decltype(&LocalFree)> cleanup(args, LocalFree);
        bool separate = false;
        for (int index = 1; index < count; ++index)
        {
            raw += strspn(raw, " \t");
            if (!*raw)
                return L"Argumentos inconsistentes.";
            const char* begin = raw;
            bool quoted = false;
            unsigned int slashes = 0;
            while (*raw && (quoted || (*raw != ' ' && *raw != '\t')))
            {
                if (*raw == '"' && slashes % 2 == 0)
                    quoted = !quoted;
                slashes = *raw == '\\' ? slashes + 1 : 0;
                ++raw;
            }

            const std::wstring arg(args[index]);
            if (arg.starts_with(L"--dev-profile=") && id.empty() && ValidId(arg.substr(14)))
                id = arg.substr(14);
            else if (arg.starts_with(L"--dev-profile-name=") && name.empty() && ValidLabel(arg.substr(19)))
                name = arg.substr(19);
            else if (arg == L"--dev-separate-taskbar" && !separate)
                separate = true;
            else
            {
                if (arg.starts_with(L"--dev-"))
                    return L"Opção de desenvolvimento inválida ou repetida. Use --dev-profile=01.";
                // Never let Chromium reinterpret a GTA argument as another profile.
                const auto key = arg.substr(0, arg.find(L'='));
                for (const wchar_t* option : {L"user-data-dir", L"profile-directory", L"cache-path", L"root-cache-path", L"disk-cache-dir", L"log-file"})
                    for (const wchar_t* prefix : {L"--", L"-", L"/"})
                        if (!_wcsicmp(key.c_str(), (std::wstring(prefix) + option).c_str()))
                            return L"O perfil controla os caminhos do Chromium.";
                if (!forwarded.empty())
                    forwarded += ' ';
                forwarded.append(begin, raw);
            }
        }
        return {};
    }
}
