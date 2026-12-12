using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskTodo.Controls;

/// <summary>
/// 可拖拉的時鐘：先拖時針選小時（外圈 1–12、內圈 13–24），放開後自動切到分鐘，再拖分針選分鐘。
/// 上方的「時」「分」數字也可以點，切回去重選。
/// </summary>
public sealed class ClockPicker : UserControl
{
    private const double Size = 240, C = Size / 2, OuterR = 96, InnerR = 64, FaceR = 116;
    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0x2E, 0x8B, 0x57));
    private static readonly Brush Face = new SolidColorBrush(Color.FromRgb(0xF0, 0xF2, 0xF4));

    private readonly Canvas _canvas = new() { Width = Size, Height = Size, Background = Brushes.Transparent };
    private readonly TextBlock _hourText = MakeHeader();
    private readonly TextBlock _minuteText = MakeHeader();
    private bool _minuteMode;
    private bool _dragging;
    private int _hour = 10, _minute;

    /// <summary>按「確定」時觸發。</summary>
    public event Action<TimeSpan>? Confirmed;
    public event Action? Cancelled;

    public ClockPicker()
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 0, 0, 8) };
        header.Children.Add(_hourText);
        header.Children.Add(new TextBlock { Text = ":", FontSize = 34, Margin = new(2, 0, 2, 0) });
        header.Children.Add(_minuteText);
        _hourText.MouseLeftButtonDown += (_, _) => SetMode(false);
        _minuteText.MouseLeftButtonDown += (_, _) => SetMode(true);

        var ok = new Button { Content = "確定", Width = 70, Margin = new(8, 0, 0, 0), IsDefault = true };
        var cancel = new Button { Content = "取消", Width = 70 };
        ok.Click += (_, _) => Confirmed?.Invoke(Value);
        cancel.Click += (_, _) => Cancelled?.Invoke();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 10, 0, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);

        var root = new StackPanel { Margin = new(14) };
        root.Children.Add(header);
        root.Children.Add(_canvas);
        root.Children.Add(buttons);
        Content = new Border
        {
            Child = root, Background = Brushes.White, CornerRadius = new(10),
            BorderBrush = Brushes.LightGray, BorderThickness = new(1),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, Opacity = 0.25, ShadowDepth = 2 },
        };

        _canvas.MouseLeftButtonDown += (_, e) => { _dragging = true; _canvas.CaptureMouse(); Pick(e.GetPosition(_canvas)); };
        _canvas.MouseMove += (_, e) => { if (_dragging) Pick(e.GetPosition(_canvas)); };
        _canvas.MouseLeftButtonUp += (_, _) =>
        {
            if (!_dragging) return;
            _dragging = false;
            _canvas.ReleaseMouseCapture();
            if (!_minuteMode) SetMode(true); // 選完小時自動換分鐘
        };

        Redraw();
    }

    public TimeSpan Value
    {
        get => new(_hour, _minute, 0);
        set
        {
            _hour = value.Hours;
            _minute = value.Minutes;
            SetMode(false);
        }
    }

    private static TextBlock MakeHeader() => new() { FontSize = 34, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand };

    private void SetMode(bool minute)
    {
        _minuteMode = minute;
        Redraw();
    }

    private void Pick(Point p)
    {
        double dx = p.X - C, dy = p.Y - C;
        var angle = Math.Atan2(dx, -dy) * 180 / Math.PI; // 0 = 12 點方向，順時針
        if (angle < 0) angle += 360;

        if (_minuteMode)
        {
            _minute = (int)Math.Round(angle / 6) % 60;
        }
        else
        {
            var idx = (int)Math.Round(angle / 30) % 12;
            var inner = Math.Sqrt(dx * dx + dy * dy) < (OuterR + InnerR) / 2;
            _hour = inner ? (idx == 0 ? 0 : idx + 12) : (idx == 0 ? 12 : idx);
        }
        Redraw();
    }

    private static Point At(double angleDeg, double r)
    {
        var rad = angleDeg * Math.PI / 180;
        return new(C + r * Math.Sin(rad), C - r * Math.Cos(rad));
    }

    private void Redraw()
    {
        _hourText.Text = _hour.ToString("00");
        _minuteText.Text = _minute.ToString("00");
        _hourText.Foreground = _minuteMode ? Brushes.Gray : Accent;
        _minuteText.Foreground = _minuteMode ? Accent : Brushes.Gray;

        _canvas.Children.Clear();
        var face = new Ellipse { Width = FaceR * 2, Height = FaceR * 2, Fill = Face };
        Canvas.SetLeft(face, C - FaceR);
        Canvas.SetTop(face, C - FaceR);
        _canvas.Children.Add(face);

        // 指針
        double handAngle, handR;
        if (_minuteMode) { handAngle = _minute * 6; handR = OuterR; }
        else { handAngle = (_hour % 12) * 30; handR = _hour is 0 or > 12 ? InnerR : OuterR; }
        var end = At(handAngle, handR);
        _canvas.Children.Add(new Line { X1 = C, Y1 = C, X2 = end.X, Y2 = end.Y, Stroke = Accent, StrokeThickness = 2 });
        AddDot(new Point(C, C), 4, Accent);
        AddDot(end, 17, Accent);
        if (_minuteMode && _minute % 5 != 0) AddDot(end, 3, Brushes.White);

        // 刻度數字
        if (_minuteMode)
        {
            for (var m = 0; m < 60; m += 5) AddLabel(m.ToString("00"), At(m * 6, OuterR), m == _minute, 14);
        }
        else
        {
            for (var h = 1; h <= 12; h++) AddLabel(h.ToString(), At(h * 30, OuterR), h == _hour, 15);
            for (var h = 13; h <= 24; h++)
            {
                var value = h == 24 ? 0 : h;
                AddLabel(h == 24 ? "00" : h.ToString(), At(h * 30, InnerR), value == _hour, 12);
            }
        }
    }

    private void AddDot(Point center, double r, Brush fill)
    {
        var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = fill, IsHitTestVisible = false };
        Canvas.SetLeft(e, center.X - r);
        Canvas.SetTop(e, center.Y - r);
        _canvas.Children.Add(e);
    }

    private void AddLabel(string text, Point center, bool selected, double fontSize)
    {
        var tb = new TextBlock
        {
            Text = text, FontSize = fontSize, IsHitTestVisible = false,
            Foreground = selected ? Brushes.White : Brushes.Black,
            Width = 30, TextAlignment = TextAlignment.Center,
        };
        Canvas.SetLeft(tb, center.X - 15);
        Canvas.SetTop(tb, center.Y - fontSize * 0.68);
        _canvas.Children.Add(tb);
    }
}
