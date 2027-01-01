using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Rectangle = System.Drawing.Rectangle;
using Point = System.Windows.Point;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace PhantomMotion;

public partial class RegionCaptureWindow : Window
{
    private Point startPoint;
    private bool selecting;

    public Rectangle? SelectedBounds { get; private set; }

    public RegionCaptureWindow()
    {
        InitializeComponent();
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
    }

    private void CaptureGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        startPoint = e.GetPosition(CaptureGrid);
        selecting = true;
        CaptureGrid.CaptureMouse();
        SelectionRectangle.Visibility = Visibility.Visible;
        UpdateSelection(startPoint);
    }

    private void CaptureGrid_MouseMove(object sender, MouseEventArgs e)
    {
        if (selecting)
            UpdateSelection(e.GetPosition(CaptureGrid));
    }

    private void CaptureGrid_MouseLeftUp(object sender, MouseButtonEventArgs e)
    {
        if (!selecting)
            return;
        Point end = e.GetPosition(CaptureGrid);
        UpdateSelection(end);
        selecting = false;
        CaptureGrid.ReleaseMouseCapture();
        double x = Math.Min(startPoint.X, end.X);
        double y = Math.Min(startPoint.Y, end.Y);
        double width = Math.Abs(end.X - startPoint.X);
        double height = Math.Abs(end.Y - startPoint.Y);
        if (width < 4 || height < 4)
        {
            DialogResult = false;
            Close();
            return;
        }
        var dpi = VisualTreeHelper.GetDpi(this);
        SelectedBounds = new Rectangle(
            (int)((Left + x) * dpi.DpiScaleX),
            (int)((Top + y) * dpi.DpiScaleY),
            (int)(width * dpi.DpiScaleX),
            (int)(height * dpi.DpiScaleY));
        DialogResult = true;
        Close();
    }

    private void CaptureGrid_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private void UpdateSelection(Point end)
    {
        SelectionRectangle.Margin = new Thickness(Math.Min(startPoint.X, end.X), Math.Min(startPoint.Y, end.Y), 0, 0);
        SelectionRectangle.Width = Math.Abs(end.X - startPoint.X);
        SelectionRectangle.Height = Math.Abs(end.Y - startPoint.Y);
    }
}
