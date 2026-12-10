using System;
using System.Text;

namespace GeometryDash
{

// ==================== НАСТРОЙКИ ====================
static class Cfg
{
    public const int ViewW = 70;      // ширина окна просмотра (символов)
    public const int ViewH = 20;      // высота окна просмотра
    public const double Speed = 13.0; // скорость куба, клеток/сек
    public const double Gravity = 55.0;
    public const double JumpV = 16.5;
    public const double CubeSize = 0.85; // размер куба (в клетках)
    public const double Pad = 0.06;      // допуск столкновения («честность» как в GD)
}

// ==================== УТИЛИТЫ ТЕРМИНАЛА ====================
static class Tio
{
    // Генератор уровня (детерминированный, совместим со .NET Framework)
    static readonly Random Rng = new Random();
    public static int Next(int max) { return Rng.Next(max); }
    public static int Next(int min, int max) { return Rng.Next(min, max); }

    public static readonly bool Ansi = !Console.IsOutputRedirected;

    public static void Home()
    {
        if (Ansi) { Console.SetCursorPosition(0, 0); return; }
        Console.Write("\r\n");
    }

    public static void Clear()
    {
        if (Ansi) { Console.Clear(); return; }
        Console.Write(new string('\n', Cfg.ViewH + 4));
    }

    public static void Color(string fg, string bg = "")
    {
        if (!Ansi) return;
        Console.Write($"\x1b[{fg}{(bg.Length > 0 ? ";" + bg : "")}m");
    }

    public static void Reset()
    {
        if (Ansi) Console.Write("\x1b[0m");
    }

    public static bool AnyKey()
    {
        try { return Ansi && Console.KeyAvailable; } catch { return false; }
    }

    public static ConsoleKeyInfo ReadKey() => Console.ReadKey(true);

    public static void HideCursor() { if (Ansi) Console.Write("\x1b[?25l"); }
    public static void ShowCursor() { if (Ansi) Console.Write("\x1b[?25h"); }
}

// ==================== ТИПЫ БЛОКОВ ====================
enum CellType
{
    Empty = 0,
    Ground = 1,   // блок земли — убивает при ударе сбоку
    Spike = 2,    // шип — убивает при касании
    Pad = 3,      // жёлтый прыжковый пад — автоматический высокий прыжок
    Orb = 4,      // розовое кольцо — прыжок по пробелу в воздухе
    Finish = 5,   // финишный портал
}

// ==================== ГЕНЕРАТОР УРОВНЯ ====================
static class LevelGen
{
    public static CellType[,] Build(out int finishX)
    {
        const int W = 420, H = 22;
        var m = new CellType[W, H];

        // пол: две нижние строки
        for (int x = 0; x < W; x++)
        {
            m[x, H - 2] = CellType.Ground;
            m[x, H - 1] = CellType.Ground;
        }

        int x0 = 14; // первые препятствия не слишком близко к старту
        bool first = true;

        while (x0 < W - 34)
        {
            int pick = first ? 0 : Tio.Next(6);
            first = false;
            switch (pick)
            {
                case 0: // одиночный шип
                    m[x0, H - 3] = CellType.Spike;
                    x0 += 9 + Tio.Next(3);
                    break;
                case 1: // двойной шип
                    m[x0, H - 3] = m[x0 + 1, H - 3] = CellType.Spike;
                    x0 += 12 + Tio.Next(3);
                    break;
                case 2: // тройной шип (нужен точный тайминг)
                    m[x0, H - 3] = m[x0 + 1, H - 3] = m[x0 + 2, H - 3] = CellType.Spike;
                    x0 += 16 + Tio.Next(3);
                    break;
                case 3: // ступенька-платформа
                {
                    int w = Tio.Next(3, 6);
                    for (int i = x0; i < x0 + w; i++)
                    {
                        m[i, H - 3] = CellType.Ground;
                        m[i, H - 4] = CellType.Ground;
                    }
                    if (Tio.Next(2) == 0) m[x0 + w + 5, H - 3] = CellType.Spike;
                    x0 += w + 11;
                    break;
                }
                case 4: // жёлтый пад через тройные шипы
                {
                    m[x0, H - 3] = CellType.Pad;
                    m[x0 + 4, H - 3] = m[x0 + 5, H - 3] = m[x0 + 6, H - 3] = CellType.Spike;
                    x0 += 18;
                    break;
                }
                case 5: // розовое кольцо над двойными шипами
                {
                    m[x0 + 1, H - 3] = m[x0 + 2, H - 3] = CellType.Spike;
                    m[x0 + 1, H - 7] = CellType.Orb;
                    x0 += 16;
                    break;
                }
            }
        }

        finishX = W - 12;
        // расчистить дорожку перед финишем
        for (int i = finishX - 6; i < finishX; i++) m[i, H - 3] = CellType.Empty;
        for (int y = H - 12; y < H - 2; y++) m[finishX, y] = CellType.Finish;
        return m;
    }
}

// ==================== ТОЧКА ВХОДА ====================
class Program
{
    static void Main()
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        try { Console.Title = "Geometry Dash — консоль"; } catch { }

        Console.WriteLine();
        Tio.Color("96;1");
        Console.WriteLine("   ██████╗ ███████╗██╗   ██╗████████╗███████╗██████╗ ███╗   ███╗");
        Console.WriteLine("   ██╔══██╗██╔════╝╚██╗ ██╔╝╚══██╔══╝██╔════╝██╔══██╗████╗ ████║");
        Console.WriteLine("   ██████╔╝█████╗   ╚████╔╝    ██║   █████╗  ██████╔╝██╔████╔██║");
        Console.WriteLine("   ██╔═══╝ ██╔══╝    ╚██╔╝     ██║   ██╔══╝  ██╔══██╗██║╚██╔╝██║");
        Console.WriteLine("   ██║     ███████╗   ██║      ██║   ███████╗██║  ██║██║ ╚═╝ ██║");
        Console.WriteLine("   ╚═╝     ╚══════╝   ╚═╝      ╚═╝   ╚══════╝╚═╝  ╚═╝╚═╝     ╚═╝");
        Tio.Reset();
        Console.WriteLine("          D A S H  —  консольный клон (C# / .NET)");
        Console.WriteLine();
        Console.WriteLine("   Управление:");
        Console.WriteLine("     ПРОБЕЛ / W / ↑  — прыжок");
        Console.WriteLine("     ◎ розовое кольцо — прыжок по пробелу прямо в воздухе");
        Console.WriteLine("     ▔ жёлтый пад    — сам подбрасывает вверх через шипы");
        Console.WriteLine("     R — рестарт · ESC — выход");
        Console.WriteLine();
        Console.WriteLine("   Цель: добежать до зелёного портала ║ на 100%");
        Console.WriteLine();
        Console.WriteLine("   Нажми любую клавишу, чтобы начать...");
        if (!Console.IsInputRedirected) Console.ReadKey(true);
        else Console.ReadLine();

        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            // headless-режим (тест): куб бежит сам и умирает на первом препятствии
            var g = new Game();
            g.RunHeadlessCheck();
            return;
        }

        new Game().Run();
    }
}
}
