// Only used by the development HWND and the external launcher's preview.
#pragma once
#include <windows.h>
#include <string>
#include <algorithm>
#ifndef min
namespace Gdiplus
{
    using std::max;
    using std::min;
}
#endif
#include <gdiplus.h>
#pragma comment(lib, "gdiplus.lib")

namespace MtaDev
{
    // Use the same artwork at both ends so that a taskbar button can be
    // matched to its row even when Windows hides the window titles.
    inline HICON ProfileIcon(unsigned int id, int size, const wchar_t* custom = nullptr)
    {
        if (custom && *custom)
        {
            if (auto icon = static_cast<HICON>(LoadImageW(nullptr, custom, IMAGE_ICON, size, size, LR_LOADFROMFILE)))
                return icon;
        }
        Gdiplus::GdiplusStartupInput input;
        ULONG_PTR                    token{};
        if (Gdiplus::GdiplusStartup(&token, &input, nullptr) != Gdiplus::Ok)
            return nullptr;
        HICON icon{};
        {
            using namespace Gdiplus;
            Bitmap bitmap(size, size, PixelFormat32bppARGB);
            {
                Graphics g(&bitmap);
                g.SetSmoothingMode(SmoothingModeAntiAlias);
                g.ScaleTransform(size / 100.f, size / 100.f);
                constexpr DWORD palette[] = {0xFF5AD8FF, 0xFFFFB65D, 0xFFC8A2FF, 0xFFFF889D, 0xFF8FE599, 0xFFFADE68, 0xFF99AEFF, 0xFFFF99E4};
                SolidBrush      tile(Color(id ? palette[(id - 1) % 8] : 0xFF59E3C1));
                SolidBrush      ink(Color(0xFF0E1926));
                GraphicsPath    shape;
                shape.AddArc(0, 0, 40, 40, 180, 90);
                shape.AddArc(60, 0, 40, 40, 270, 90);
                shape.AddArc(60, 60, 40, 40, 0, 90);
                shape.AddArc(0, 60, 40, 40, 90, 90);
                shape.CloseFigure();
                g.FillPath(&tile, &shape);
                if (!id)
                {
                    // The launcher has its own M monogram, never a player number.
                    const Point points[] = {{12, 76}, {12, 24}, {29, 24}, {50, 50}, {71, 24}, {88, 24},
                                            {88, 76}, {71, 76}, {71, 49}, {50, 75}, {29, 49}, {29, 76}};
                    g.FillPolygon(&ink, points, 12);
                }
                else
                {
                    const auto number = std::to_wstring(id);
                    const int  rows = static_cast<int>((number.size() + 2) / 3);
                    const int  cols = static_cast<int>((number.size() + rows - 1) / rows);
                    FontFamily font(L"Segoe UI");
                    for (int row = 0; row < rows; ++row)
                    {
                        auto         text = number.substr(row * cols, cols);
                        GraphicsPath glyphs;
                        glyphs.AddString(text.c_str(), -1, &font, FontStyleBold, 100.f, PointF(0, 0), StringFormat::GenericTypographic());
                        RectF box;
                        glyphs.GetBounds(&box);
                        if (box.Width <= 0 || box.Height <= 0)
                            continue;
                        float  scale = (std::min)(80.f / box.Width, 68.f / rows / box.Height);
                        Matrix center(scale, 0, 0, scale, 50.f - (box.X + box.Width / 2) * scale,
                                      50.f + (row - (rows - 1) / 2.f) * 80.f / rows - (box.Y + box.Height / 2) * scale);
                        glyphs.Transform(&center);
                        g.FillPath(&ink, &glyphs);
                    }
                }
            }
            bitmap.GetHICON(&icon);
        }
        Gdiplus::GdiplusShutdown(token);
        return icon;
    }
}
