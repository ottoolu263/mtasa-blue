// Real CEF integration probe. This executable is its own subprocess, never a game.
#define NOMINMAX
#include "CDevInstanceManager.h"
#include "include/cef_app.h"
#include "include/cef_client.h"
#include <fstream>
#include <iostream>

class Probe final : public CefClient, public CefLifeSpanHandler, public CefRenderHandler
{
public:
    HANDLE closed = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    bool painted = false;
    ~Probe() override { CloseHandle(closed); }
    CefRefPtr<CefLifeSpanHandler> GetLifeSpanHandler() override { return this; }
    CefRefPtr<CefRenderHandler> GetRenderHandler() override { return this; }
    void GetViewRect(CefRefPtr<CefBrowser>, CefRect& rect) override { rect = CefRect(0, 0, 120, 100); }
    void OnPaint(CefRefPtr<CefBrowser> browser, PaintElementType, const RectList&, const void* data, int width, int height) override
    {
        // The page only paints green after JS has checked the persistent marker.
        const auto* pixel = static_cast<const unsigned char*>(data);
        if (width > 0 && height > 0 && pixel[0] < 10 && pixel[1] > 240 && pixel[2] < 10)
        {
            if (!painted)
            {
                painted = true;
                std::ofstream(MtaDev::Root() / L"painted") << "OK";
            }
            if (std::filesystem::exists(MtaDev::Root().parent_path() / L"finish"))
                browser->GetHost()->CloseBrowser(true);
        }
    }
    void OnBeforeClose(CefRefPtr<CefBrowser>) override { SetEvent(closed); }
    IMPLEMENT_REFCOUNTING(Probe);
};

int main(int argc, char** argv)
{
    CefMainArgs args(GetModuleHandleW(nullptr));
    const int status = CefExecuteProcess(args, nullptr, nullptr);
    if (status >= 0)
        return status;
    if (argc != 3)
        return 10;
    MtaDev::CDevInstanceManager manager;
    const auto error = manager.Acquire(MtaDev::Environment(L"MTA_TEST_ROOT"), MtaDev::Number(atoi(argv[1])), {});
    if (!error.empty())
        return 11;
    CefSettings settings;
    settings.no_sandbox = true;
    settings.multi_threaded_message_loop = true;
    settings.windowless_rendering_enabled = true;
    CefString(&settings.cache_path).FromWString(MtaDev::CefRoot().wstring());
    CefString(&settings.root_cache_path).FromWString(MtaDev::CefRoot().wstring());
    CefString(&settings.log_file).FromWString((MtaDev::Logs() / L"cefdebug.txt").wstring());
    if (!CefInitialize(args, settings, nullptr, nullptr))
    {
        MtaDev::Log(L"failure " + std::to_wstring(CefGetExitCode()));
        return 12;
    }
    CefRefPtr<Probe> client(new Probe);
    CefWindowInfo window;
    window.SetAsWindowless(nullptr);
    const auto url = L"file:///" + (std::filesystem::current_path() / L"test.html").generic_wstring() + L"?" + MtaDev::Id() + L"#" + std::to_wstring(atoi(argv[2]));
    if (!CefBrowserHost::CreateBrowser(window, client, url, {}, nullptr, nullptr))
        return 13;
    if (WaitForSingleObject(client->closed, 90000) != WAIT_OBJECT_0)
        return 14;
    client = nullptr;
    CefShutdown();
    return 0;
}
