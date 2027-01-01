using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace PhantomMotion;

public partial class OverlayWindow : Window
{
    public bool CaptureExclusionActive { get; private set; }
    public bool ClickThroughActive { get; private set; }
    public bool ToolWindowActive { get; private set; }

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ApplyPrivacyStyles();
        Loaded += (_, _) =>
        {
            Left = Math.Max(0, SystemParameters.PrimaryScreenWidth - Width - 24);
            Top = 24;
        };
    }

    public void UpdateStatus(bool running, string detail, int moves, int typedCharacters, TimeSpan elapsed)
    {
        OverlayStateText.Text = running ? "RUNNING" : "READY";
        OverlayDetailText.Text = detail;
        OverlayStatsText.Text = $"{moves} moves  •  {typedCharacters} chars  •  {elapsed:hh\\:mm\\:ss}";
        OverlayDot.Fill = new SolidColorBrush(running
            ? Color.FromRgb(0x25, 0xC2, 0xA0)
            : Color.FromRgb(0x64, 0x74, 0x8B));
    }

    private void ApplyPrivacyStyles()
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        IntPtr current = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle);
        long value = current.ToInt64() | NativeMethods.WsExTopmost | NativeMethods.WsExTransparent |
                     NativeMethods.WsExToolWindow | NativeMethods.WsExNoActivate;
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GwlExStyle, new IntPtr(value));

        long updated = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        ClickThroughActive = (updated & NativeMethods.WsExTransparent) != 0 &&
                             (updated & NativeMethods.WsExNoActivate) != 0;
        ToolWindowActive = (updated & NativeMethods.WsExToolWindow) != 0;
        CaptureExclusionActive = NativeMethods.SetWindowDisplayAffinity(handle, NativeMethods.WdaExcludeFromCapture);
        Topmost = true;
    }
}
