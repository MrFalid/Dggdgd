using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace GeometryDash
{

// ==================== ИГРА ====================
class Game
{
    readonly CellType[,] _map;
    readonly int _mapW, _mapH, _finishX;

    double _px, _py, _vy;   // позиция НИЖНЕЙ кромки куба; y растёт ВНИЗ (как в массиве)
    bool _onGround;
    int _attempts = 1;
    int _best = 0;
    long _jumps;
    double _lastTime = 0;

    const double FloorY = 20; // уровень пола: клетки 20..21 — земля

    public Game()
    {
        _map = LevelGen.Build(out _finishX);
        _mapW = _map.GetLength(0);
        _mapH = _map.GetLength(1);
        Reset();
    }

    void Reset()
    {
        _px = 2; _py = FloorY - Cfg.CubeSize; _vy = 0; _onGround = true;
    }

    CellType At(int x, int y)
    {
        if (x < 0 || x >= _mapW || y < 0 || y >= _mapH) return CellType.Empty;
        return _map[x, y];
    }

    bool SolidAt(double x, double y) => At((int)Math.Floor(x), (int)Math.Floor(y)) == CellType.Ground;

    bool CubeHitsSpike()
    {
        double s = Cfg.CubeSize, pad = Cfg.Pad;
        int x0 = (int)Math.Floor(_px + pad), x1 = (int)Math.Floor(_px + s - pad);
        int y0 = (int)Math.Floor(_py + pad), y1 = (int)Math.Floor(_py + s - pad);
        for (int cx = x0; cx <= x1; cx++)
            for (int cy = y0; cy <= y1; cy++)
                if (At(cx, cy) == CellType.Spike) return true;
        return false;
    }

    void TriggerZones()
    {
        double s = Cfg.CubeSize;
        int x0 = (int)Math.Floor(_px), x1 = (int)Math.Floor(_px + s);
        int y0 = (int)Math.Floor(_py), y1 = (int)Math.Floor(_py + s);
        for (int cx = x0; cx <= x1; cx++)
            for (int cy = y0; cy <= y1; cy++)
                if (At(cx, cy) == CellType.Pad && _vy >= -0.1)
                {
                    _vy = -Cfg.JumpV * 1.45; // вверх = минус
                    _onGround = false;
                }
    }

    bool TryJump()
    {
        if (!_onGround) return false;
        _vy = -Cfg.JumpV;
        _onGround = false;
        _jumps++;
        return true;
    }

    // физика за один шаг; false = смерть
    bool Step(double dt)
    {
        double s = Cfg.CubeSize;

        // --- вертикаль (сначала, как в оригинальном GD: приземлился — потом бег) ---
        _vy += Cfg.Gravity * dt;
        double ny = _py + _vy * dt;

        if (_vy < 0 && (SolidAt(_px + 0.1, ny) || SolidAt(_px + s - 0.1, ny)))
        {
            // потолок
            ny = Math.Floor(ny) + 1.0;
            _vy = 0;
        }

        if (_vy >= 0)
        {
            if (SolidAt(_px + 0.1, ny + s) || SolidAt(_px + s - 0.1, ny + s))
            {
                // приземление на блок/пол
                ny = Math.Floor(ny + s) - s;
                _vy = 0;
                _onGround = true;
            }
            else _onGround = false;
        }
        _py = ny;

        // --- горизонталь (авто-бег) ---
        double nx = _px + Cfg.Speed * dt;
        if (SolidAt(nx + s + 0.001, _py + 0.1) || SolidAt(nx + s + 0.001, _py + s - 0.1))
            return false; // врезался в блок сбоку
        _px = nx;

        TriggerZones();

        if (CubeHitsSpike()) return false;
        if (_py > _mapH + 3) return false; // провалился

        if (_px >= _finishX) Win();
        return true;
    }

    void Win()
    {
        Tio.Clear();
        Tio.Home();
        Tio.Color("93", "44");
        Console.WriteLine();
        Console.WriteLine("          ***  РОВНО! УРОВЕНЬ ПРОЙДЕН!  ***");
        Console.WriteLine();
        Tio.Reset();
        Console.WriteLine($"          Попыток: {_attempts}   Прыжков: {_jumps}");
        Console.WriteLine();
        Console.WriteLine("          [Enter] — сыграть ещё раз    [Esc] — выход");
        var k = Console.ReadKey(true);
        if (k.Key == ConsoleKey.Escape) Environment.Exit(0);
        _attempts = 1; _best = 0;
        Reset();
        Tio.Clear();
    }

    void Die()
    {
        int pct = Math.Min(100, (int)Math.Floor(_px / (double)_finishX * 100));
        if (pct > _best) _best = pct;
        _attempts++;
        Render();
        Tio.Color("97", "41");
        try
        {
            Console.SetCursorPosition(Math.Max(0, Cfg.ViewW / 2 - 5), Cfg.ViewH / 2);
            Console.Write(" BOOM! ");
        }
        catch { }
        Tio.Reset();
        Thread.Sleep(450);
        Reset();
    }

    void Render()
    {
        var sb = new StringBuilder(Cfg.ViewW * Cfg.ViewH * 8);
        int camX = (int)Math.Floor(_px) - Cfg.ViewW / 3;
        if (camX < 0) camX = 0;
        if (camX > _mapW - Cfg.ViewW) camX = _mapW - Cfg.ViewW;

        // видимые строки: bottomRow .. bottomRow+ViewH-1
        int bottomRow = _mapH - 1;
        int topRow = bottomRow - Cfg.ViewH + 1;

        int cubeCol0 = (int)Math.Round(_px) - camX;
        int cubeCol1 = (int)Math.Round(_px + Cfg.CubeSize - 0.5) - camX;
        int cubeRow0 = (int)Math.Round(_py);
        int cubeRow1 = (int)Math.Round(_py + Cfg.CubeSize - 0.5);

        sb.Append("\x1b[H");
        for (int vy = 0; vy < Cfg.ViewH; vy++)
        {
            int my = topRow + vy;
            for (int vx = 0; vx < Cfg.ViewW; vx++)
            {
                int mx = camX + vx;

                bool isCube = vx >= cubeCol0 && vx <= cubeCol1 && my >= cubeRow0 && my <= cubeRow1;
                if (isCube)
                {
                    sb.Append("\x1b[96;46m█\x1b[0m");
                    continue;
                }

                switch (At(mx, my))
                {
                    case CellType.Ground:
                        sb.Append("\x1b[94;44m█\x1b[0m"); break;
                    case CellType.Spike:
                        sb.Append("\x1b[97m▲\x1b[0m"); break;
                    case CellType.Pad:
                        sb.Append("\x1b[93m▔\x1b[0m"); break;
                    case CellType.Orb:
                        sb.Append("\x1b[95m◎\x1b[0m"); break;
                    case CellType.Finish:
                        sb.Append("\x1b[92m║\x1b[0m"); break;
                    default:
                        sb.Append(my % 2 == 0 ? "\x1b[90m·\x1b[0m" : " ");
                        break;
                }
            }
            sb.Append("\x1b[K\r\n");
        }

        int pct = Math.Min(100, (int)Math.Floor(_px / (double)_finishX * 100));
        sb.Append("\x1b[1m");
        sb.Append($" Попытка: {_attempts,-4} Прогресс: {MakeBar(pct, 30)} {pct,3}%  Рекорд: {_best}% \x1b[0m\x1b[K\r\n");
        sb.Append(" [Пробел/W/↑] прыжок · ◎ кольцо — прыжок в воздухе · [R] рестарт · [Esc] выход \x1b[K\r\n");
        Console.Write(sb.ToString());
    }

    static string MakeBar(int pct, int w)
    {
        int f = pct * w / 100;
        return new string('█', f) + new string('░', w - f);
    }

    bool NearOrb()
    {
        double s = Cfg.CubeSize;
        int x0 = (int)Math.Floor(_px) - 1, x1 = (int)Math.Ceiling(_px + s) + 1;
        int y0 = (int)Math.Floor(_py) - 1, y1 = (int)Math.Ceiling(_py + s) + 1;
        for (int cx = x0; cx <= x1; cx++)
            for (int cy = y0; cy <= y1; cy++)
                if (At(cx, cy) == CellType.Orb) return true;
        return false;
    }

    void RingJump()
    {
        _vy = -Cfg.JumpV * 1.05;
        _jumps++;
    }

    public void Run()
    {
        Console.CursorVisible = false;
        Tio.HideCursor();
        Tio.Clear();

        const double DT = 1.0 / 60.0;
        var sw = Stopwatch.StartNew();
        double acc = 0;
        bool running = true;

        while (running)
        {
            // ввод (неблокирующий)
            while (Tio.AnyKey())
            {
                var k = Tio.ReadKey();
                switch (k.Key)
                {
                    case ConsoleKey.Escape:
                        running = false;
                        break;
                    case ConsoleKey.R:
                        Reset();
                        break;
                    case ConsoleKey.Spacebar:
                    case ConsoleKey.W:
                    case ConsoleKey.UpArrow:
                        if (_onGround) TryJump();
                        else if (NearOrb()) RingJump();
                        break;
                }
            }

            var now = sw.Elapsed.TotalSeconds;
            acc += Math.Min(now - _lastTime, 0.25);
            _lastTime = now;
            while (acc >= DT)
            {
                if (!Step(DT)) Die();
                acc -= DT;
            }

            Render();
            Thread.Sleep(16);
        }

        Tio.ShowCursor();
        Tio.Reset();
        Console.WriteLine("\nСпасибо за игру!");
    }

    // Тестовый прогон без терминала: куб бежит, прыгает по таймеру,
    // печатает состояние — используется для проверки физики в CI/пайпе.
    public void RunHeadlessCheck()
    {
        const double DT = 1.0 / 60.0;
        int deaths = 0, ticks = 0;
        bool jumpedRecently = false;
        for (int i = 0; i < 60 * 30 && _px < _finishX; i++) // до 30 секунд симуляции
        {
            // наивный ИИ: прыгаем, если шип близко
            if (_onGround && SpikeAheadWithin(2.2) && !jumpedRecently)
            {
                TryJump();
                jumpedRecently = true;
            }
            if (_onGround) jumpedRecently = false;

            if (!Step(DT))
            {
                deaths++;
                Console.WriteLine($"[test] DEATH #{deaths} at x={_px:F2} y={_py:F2}");
                if (deaths >= 5) break;
                Reset();
            }
            ticks++;
            if (i % 300 == 0)
                Console.WriteLine($"[test] x={_px:F1} y={_py:F1} vy={_vy:F1} onGround={_onGround} px%={_px / _finishX * 100:F1}");
        }
        Console.WriteLine($"[test] OK: ticks={ticks} deaths={deaths} reached={_px >= _finishX} progress={Math.Min(100, _px / _finishX * 100):F1}%");
    }

    bool SpikeAheadWithin(double dist)
    {
        double s = Cfg.CubeSize;
        int x0 = (int)Math.Floor(_px + s), x1 = (int)Math.Floor(_px + s + dist);
        int y0 = (int)Math.Floor(_py), y1 = (int)Math.Floor(_py + s);
        for (int cx = x0; cx <= x1; cx++)
            for (int cy = Math.Max(0, y0 - 1); cy <= Math.Min(_mapH - 1, y1); cy++)
                if (At(cx, cy) == CellType.Spike) return true;
        return false;
    }
}
}
