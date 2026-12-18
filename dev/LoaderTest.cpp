// Exercise the loader file operations, without starting GTA.
#define NOMINMAX
#include "StdInc.h"
#include <barrier>
#include <chrono>
#include <future>
#include <iostream>
#include "../Client/loader/FileSystem.cpp"
#include "sha2.hpp"

// Temp file generation belongs to Utils.cpp and is outside the DLL copy path.
std::string GenerateRandomString(size_t)
{
    std::abort();
}

int main()
{
    const fs::path source = L"Build/DevBin/MTA/loader.dll";
    const fs::path root = fs::path(L"Build") / (L"Cópias simultâneas " + std::to_wstring(GetCurrentProcessId()) + L"-" +
                                                std::to_wstring(std::chrono::steady_clock::now().time_since_epoch().count()));
    if (!fs::create_directory(root))
        return 1;

    // Holding a reader makes the old ERROR_SHARING_VIOLATION deterministic.
    HANDLE reader = CreateFileW(source.c_str(), GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (reader == INVALID_HANDLE_VALUE)
        return 2;

    std::barrier                   gate(4);
    std::vector<std::future<bool>> jobs;
    for (unsigned int i = 0; i < 4; ++i)
    {
        jobs.push_back(std::async(std::launch::async,
                                  [&, i]
                                  {
                                      const auto                 target = root / std::to_wstring(i) / source.filename();
                                      std::error_code            ec;
                                      FileHash                   reference{}, hash{};
                                      std::vector<unsigned char> data;
                                      gate.arrive_and_wait();
                                      if (!GetFileContent(source, data, ec) || !GetFileHash(source, reference, ec) || reference != GetFileBufferHash(data))
                                          return false;
                                      // The first pass copies the DLL. Later launches compare it in place.
                                      for (unsigned int pass = 0; pass < 10; ++pass)
                                          if (!SafeCopyFile(source, target, ec) || !GetFileHash(target, hash, ec) || hash != reference)
                                              return false;

                                      // A reader must continue to reject a writer. Test only the temporary copy.
                                      HANDLE writer =
                                          CreateFileW(target.c_str(), GENERIC_WRITE, FILE_SHARE_READ, nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
                                      if (writer == INVALID_HANDLE_VALUE)
                                          return false;
                                      const bool refused = !GetFileContent(target, data, ec) && ec.value() == ERROR_SHARING_VIOLATION;
                                      CloseHandle(writer);
                                      return refused;
                                  }));
    }
    int passed = 0;
    for (auto& job : jobs)
        passed += job.get();
    CloseHandle(reader);
    std::cout << "Loader: " << passed << "/4 workers, 10 passes per worker, SHA-256 and writer exclusion\n";
    return passed == 4 ? 0 : 3;
}
