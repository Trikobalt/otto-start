using System.Runtime.InteropServices;
using System.Windows.Interop;
using OttoStart.Host;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Tests.Host;

/// <summary>Messages are sent to our own windows only; nothing is broadcast and no session ends.</summary>
public class HostWindowTests
{
    private static IntPtr SendString(IntPtr hwnd, int msg, string text)
    {
        var p = Marshal.StringToHGlobalUni(text);
        try
        {
            return SendMessage(hwnd, msg, IntPtr.Zero, p);
        }
        finally
        {
            Marshal.FreeHGlobal(p);
        }
    }

    [Fact]
    public void Messages_RaiseEvents_QueryEndSessionAlwaysTrue()
    {
        UiThread.Run(() =>
        {
            using var window = new HostWindow();
            var environment = 0;
            var ending = 0;
            var ended = new List<bool>();
            window.EnvironmentChanged += () => environment++;
            window.SessionEnding += () => ending++;
            window.SessionEnded += ended.Add;
            var timeChanged = 0;
            window.TimeChanged += () => timeChanged++;

            SendMessage(window.Handle, WmTimeChange, IntPtr.Zero, IntPtr.Zero);
            Assert.Equal(1, timeChanged);

            SendString(window.Handle, WmSettingChange, "Environment");
            SendString(window.Handle, WmSettingChange, "Policy");
            SendMessage(window.Handle, WmSettingChange, IntPtr.Zero, IntPtr.Zero);
            Assert.Equal(1, environment);

            var trayLook = 0;
            window.TrayLookChanged += () => trayLook++;
            SendString(window.Handle, WmSettingChange, "ImmersiveColorSet");
            SendMessage(window.Handle, 0x0015 /* WM_SYSCOLORCHANGE */, IntPtr.Zero, IntPtr.Zero);
            SendMessage(window.Handle, WmDisplayChange, IntPtr.Zero, IntPtr.Zero);
            SendString(window.Handle, WmSettingChange, "Environment");
            Assert.Equal(3, trayLook);
            Assert.Equal(2, environment);

            Assert.Equal(1, SendMessage(window.Handle, WmQueryEndSession, IntPtr.Zero, IntPtr.Zero));
            Assert.Equal(1, ending);
            SendMessage(window.Handle, WmEndSession, IntPtr.Zero, IntPtr.Zero);
            SendMessage(window.Handle, WmEndSession, 1, IntPtr.Zero);
            Assert.Equal([false, true], ended);
        });
    }

    [Fact]
    public void Guard_AnswersQueryEndSession_PassesEverythingElse_AndRestores()
    {
        UiThread.Run(() =>
        {
            // Stands in for WPF's hidden window: an HwndWrapper whose own handler would quit.
            using var wpfLike = new HwndSource(new HwndSourceParameters("wpf-like") { WindowStyle = 0 });
            var seen = new List<int>();
            wpfLike.AddHook((IntPtr _, int msg, IntPtr _, IntPtr _, ref bool handled) =>
            {
                if (msg is WmQueryEndSession or WmSettingChange)
                {
                    seen.Add(msg);
                    handled = true;
                    return msg == WmQueryEndSession ? 0 : 7; // 0 would refuse the session end
                }

                return IntPtr.Zero;
            });

            using var host = new HostWindow();
            var guard = new WpfSessionEndGuard(host.Handle);
            Assert.Contains(wpfLike.Handle, guard.Windows);
            Assert.DoesNotContain(host.Handle, guard.Windows);

            Assert.Equal(1, SendMessage(wpfLike.Handle, WmQueryEndSession, IntPtr.Zero, IntPtr.Zero));
            Assert.Equal(7, SendString(wpfLike.Handle, WmSettingChange, "x"));
            Assert.Equal([WmSettingChange], seen);

            guard.Dispose();
            Assert.Equal(0, SendMessage(wpfLike.Handle, WmQueryEndSession, IntPtr.Zero, IntPtr.Zero));
            Assert.Equal([WmSettingChange, WmQueryEndSession], seen);
        });
    }
}
