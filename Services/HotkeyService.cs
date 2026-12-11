using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace SoldatWatch.Services;

/// <summary>
/// Глобальный хоткей «правый Ctrl + любая стрелка».
/// RegisterHotKey не различает левый/правый Ctrl, поэтому используется
/// низкоуровневый хук WH_KEYBOARD_LL. Нажатие стрелки при зажатом правом Ctrl
/// «гасится», чтобы не двигать курсор в редакторах.
/// Хук ставится на UI-потоке, события и лог уходят из колбэка:
/// долгий колбэк (диск/анимации) может превысить лимит Windows на LL-хуки,
/// после чего события клавиш молча теряются — это причина «залипания» Ctrl.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    public event Action? ToggleRequested;

    /// <summary>Ctrl + Space — показать/скрыть окно.</summary>
    public event Action? SpaceToggleRequested;

    /// <summary>Правый Ctrl + S — показать окно.</summary>
    public event Action? SoldatToggleRequested;

    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int VK_L = 0x25, VK_U = 0x26, VK_R = 0x27, VK_D = 0x28;
    private const int VK_S = 0x53;
    private const int VK_SPACE = 0x20;
    private const int VK_RCONTROL = 0xA3;
    private const uint LLKHF_INJECTED = 0x10;

    /// <summary>Дольше этого (мс) Ctrl физически не держат — лечим «залипший» Ctrl.</summary>
    private const long StaleCtrlMs = 5000;

    /// <summary>Окно автоповтора клавиши (мс): зажатая комбинация срабатывает один раз.</summary>
    private const long AutoRepeatMs = 250;

    private IntPtr _hook;
    private readonly Native.HookProc _proc; // поле держит делегат живым для нативного хука
    private readonly Dispatcher _dispatcher; // поток хука; события поднимаем вне колбэка
    private bool _ctrlDown; // состояние Ctrl отслеживаем по событиям хука — GetAsyncKeyState
                            // внутри LL-хука для свежих нажатий ненадёжен
    private long _rctrlDownTick; // когда был keydown правого Ctrl
    private uint _lastVk; // последняя клавиша комбинации — для отсечки автоповтора
    private long _lastVkTick;
    private DateTime _lastNoCtrlLogUtc = DateTime.MinValue; // троттлинг записи в лог

    public bool Installed => _hook != IntPtr.Zero;

    public HotkeyService()
    {
        _proc = HookCallback;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _hook = Native.SetWindowsHookEx(WH_KEYBOARD_LL, _proc, Native.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
        {
            Log.Write($"hotkey: хук НЕ установлен (ошибка {Marshal.GetLastWin32Error()})");
            throw new InvalidOperationException(
                $"Не удалось установить клавиатурный хук (ошибка {Marshal.GetLastWin32Error()})");
        }
        Log.Write("hotkey: клавиатурный хук установлен");
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<Native.KbdDllHookStruct>(lParam);
            var msg = wParam.ToInt32();
            var isKeyDown = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
            var vk = info.VkCode;
            var isArrow = vk is VK_L or VK_U or VK_R or VK_D;

            // отслеживаем ПРАВЫЙ Ctrl по его собственным событиям
            if (vk == VK_RCONTROL)
            {
                _ctrlDown = isKeyDown;
                if (isKeyDown) _rctrlDownTick = Environment.TickCount64;
            }
            else if (!isKeyDown && vk == _lastVk)
            {
                _lastVk = 0; // клавишу отпустили — следующий нажим снова сработает
            }

            if (isKeyDown && (info.Flags & LLKHF_INJECTED) == 0)
            {
                // лечим «залипший» Ctrl (потерянный keyup): Ctrl по событиям хука
                // держится подозрительно долго, а физически уже отпущен — сбрасываем
                if (_ctrlDown && Environment.TickCount64 - _rctrlDownTick > StaleCtrlMs
                    && (Native.GetAsyncKeyState(VK_RCONTROL) & 0x8000) == 0)
                {
                    _ctrlDown = false;
                }

                if (isArrow)
                {
                    if (!_ctrlDown)
                    {
                        // в играх стрелки жмут постоянно — в лог не чаще раза в 10 секунд
                        if ((DateTime.UtcNow - _lastNoCtrlLogUtc).TotalSeconds >= 10)
                        {
                            _lastNoCtrlLogUtc = DateTime.UtcNow;
                            QueueLog("hook: стрелка без Ctrl (не наша комбинация)");
                        }
                    }
                    else
                    {
                        if (TryFire(vk))
                        {
                            QueueLog("hotkey: Ctrl + стрелка");
                            _dispatcher.BeginInvoke(() => ToggleRequested?.Invoke());
                        }
                        return (IntPtr)1; // комбинация наша — не пропускаем дальше
                    }
                }
                else if (vk == VK_SPACE && _ctrlDown)
                {
                    if (TryFire(vk))
                    {
                        QueueLog("hotkey: Ctrl + Space");
                        _dispatcher.BeginInvoke(() => SpaceToggleRequested?.Invoke());
                    }
                    return (IntPtr)1;
                }
                else if (vk == VK_S && _ctrlDown)
                {
                    if (TryFire(vk))
                    {
                        QueueLog("hotkey: Ctrl + S");
                        _dispatcher.BeginInvoke(() => SoldatToggleRequested?.Invoke());
                    }
                    return (IntPtr)1;
                }
            }
        }
        return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    /// <summary>Автоповтор зажатой клавиши не должен дёргать окно каждые ~30 мс.</summary>
    private bool TryFire(uint vk)
    {
        var now = Environment.TickCount64;
        if (vk == _lastVk && now - _lastVkTick < AutoRepeatMs) return false;
        _lastVk = vk;
        _lastVkTick = now;
        return true;
    }

    /// <summary>Лог — на пул потоков: из LL-хука нельзя делать дисковый ввод-вывод.</summary>
    private static void QueueLog(string message)
        => ThreadPool.QueueUserWorkItem(_ => Log.Write(message));

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            Native.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private static class Native
    {
        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct KbdDllHookStruct
        {
            public uint VkCode;
            public uint ScanCode;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetModuleHandle(string? lpModuleName);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);
    }
}
