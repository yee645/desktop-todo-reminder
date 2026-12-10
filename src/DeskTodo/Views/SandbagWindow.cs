using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using DeskTodo.Services;

namespace DeskTodo.Views;

/// <summary>紓壓小沙包：點沙包就揍它。依點擊位置晃動、有打擊特效、音效和連擊數。</summary>
public sealed class SandbagWindow : Window
{
    private static SandbagWindow? _instance;

    private const double W = 340, H = 460, AnchorX = W / 2, AnchorY = 20, RopeLen = 70, BagW = 130, BagH = 210;

    private readonly Canvas _canvas = new() { Width = W, Height = H, ClipToBounds = true };
    private readonly Canvas _bag = new() { Width = BagW, Height = BagH };
    private readonly RotateTransform _swing = new();
    private readonly ScaleTransform _squash = new(1, 1, BagW / 2, BagH / 2);
    private readonly TranslateTransform _shake = new();
    private readonly Line _rope = new() { Stroke = Brushes.SaddleBrown, StrokeThickness = 4 };
    private readonly TextBlock _face = new() { FontSize = 30, Width = BagW, TextAlignment = TextAlignment.Center, Foreground = Brushes.White };
    private readonly TextBlock _comboText = new() { FontSize = 26, FontWeight = FontWeights.Black, Foreground = Brushes.Gold };
    private readonly TextBlock _totalText = new() { FontSize = 13, Foreground = Brushes.White };
    private readonly PunchSound _sound = PunchSound.Shared;
    private readonly Random _rnd = new();

    private double _angle, _velocity; // 角度（度）與角速度
    private TimeSpan _lastFrame;
    private DateTime _lastHit = DateTime.MinValue, _faceResetAt = DateTime.MinValue;
    private int _combo, _total, _best;

    /// <summary>
    /// 開／關小沙包。關掉時只是隱藏，下次打開沿用同一個視窗（也保留拳數），
    /// 不重新建立視窗與音效，避免第二次打開出問題。
    /// </summary>
    public static void Toggle()
    {
        try
        {
            if (_instance is { IsVisible: true }) { _instance.HideBag(); return; }
            if (_instance is null)
            {
                _instance = new SandbagWindow();
                _instance.Closed += (_, _) => _instance = null;
            }
            _instance.Show();
            _instance.Activate();
        }
        catch (Exception ex)
        {
            Log.Error("開關小沙包失敗", ex);
            try { _instance?.Close(); } catch { }
            _instance = null;
        }
    }

    private void HideBag()
    {
        StopAnimating();
        _angle = _velocity = 0;
        _swing.Angle = 0;
        _combo = 0;
        _comboText.BeginAnimation(OpacityProperty, null);
        _comboText.Opacity = 0;
        _face.Text = "•ᴗ•";
        _faceResetAt = DateTime.MinValue;
        Hide();
    }

    private SandbagWindow()
    {
        Title = "紓壓小沙包";
        Width = W; Height = H;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) HideBag(); };
        // Alt+F4 之類的關閉也改成隱藏；程式結束時 WPF 會忽略取消，照常關閉。
        Closing += (_, e) => { e.Cancel = true; HideBag(); };

        BuildScene();
        Content = new Border
        {
            CornerRadius = new(16),
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x2F, 0x3A), Color.FromRgb(0x16, 0x18, 0x1F), 90),
            Child = _canvas,
            RenderTransform = _shake,
        };

        Closed += (_, _) => StopAnimating();
        StartAnimating();
    }

    private void BuildScene()
    {
        // 標題列（拖曳）＋ 關閉
        var drag = new Border { Width = W, Height = 36, Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
        drag.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        _canvas.Children.Add(drag);

        var close = new TextBlock { Text = "✕", FontSize = 16, Foreground = Brushes.White, Cursor = Cursors.Hand, Padding = new(8, 4, 8, 4) };
        close.MouseLeftButtonDown += (_, e) => { e.Handled = true; HideBag(); };
        Canvas.SetRight(close, 6); Canvas.SetTop(close, 4);
        _canvas.Children.Add(close);

        Canvas.SetLeft(_totalText, 14); Canvas.SetTop(_totalText, 10);
        _canvas.Children.Add(_totalText);
        _comboText.Opacity = 0;
        Canvas.SetLeft(_comboText, 14); Canvas.SetTop(_comboText, 34);
        _canvas.Children.Add(_comboText);

        // 掛勾
        var hook = new Ellipse { Width = 14, Height = 14, Fill = Brushes.Gray };
        Canvas.SetLeft(hook, AnchorX - 7); Canvas.SetTop(hook, AnchorY - 7);

        // 沙包本體
        var body = new Rectangle
        {
            Width = BagW, Height = BagH, RadiusX = 40, RadiusY = 40,
            Fill = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromRgb(0xE0, 0x3E, 0x3E), 0),
                    new(Color.FromRgb(0xB0, 0x1E, 0x1E), 0.6),
                    new(Color.FromRgb(0x7A, 0x10, 0x10), 1),
                }, 0),
            Stroke = new SolidColorBrush(Color.FromRgb(0x5A, 0x0A, 0x0A)), StrokeThickness = 3,
        };
        var band1 = new Rectangle { Width = BagW, Height = 10, Fill = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)) };
        var band2 = new Rectangle { Width = BagW, Height = 10, Fill = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)) };
        Canvas.SetTop(band1, 30); Canvas.SetTop(band2, BagH - 40);
        var shine = new Ellipse { Width = 22, Height = 90, Fill = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)) };
        Canvas.SetLeft(shine, 18); Canvas.SetTop(shine, 50);
        _face.Text = "•ᴗ•";
        Canvas.SetTop(_face, 80);
        _bag.Children.Add(body);
        _bag.Children.Add(band1);
        _bag.Children.Add(band2);
        _bag.Children.Add(shine);
        _bag.Children.Add(_face);
        _bag.Cursor = Cursors.Hand;
        _bag.RenderTransform = _squash;
        _bag.MouseLeftButtonDown += OnHit;
        _bag.MouseRightButtonDown += OnHit;

        // 沙包跟繩子一起繞掛勾擺動
        var swingGroup = new Canvas { Width = W, Height = H, RenderTransform = _swing };
        _swing.CenterX = AnchorX; _swing.CenterY = AnchorY;
        _rope.X1 = AnchorX; _rope.Y1 = AnchorY; _rope.X2 = AnchorX; _rope.Y2 = AnchorY + RopeLen;
        Canvas.SetLeft(_bag, AnchorX - BagW / 2); Canvas.SetTop(_bag, AnchorY + RopeLen);
        swingGroup.Children.Add(_rope);
        swingGroup.Children.Add(_bag);
        _canvas.Children.Add(swingGroup);
        _canvas.Children.Add(hook);

        var hint = new TextBlock { Text = "點沙包揍它！ Esc 關閉", Foreground = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)), FontSize = 12 };
        Canvas.SetLeft(hint, 14); Canvas.SetBottom(hint, 10);
        _canvas.Children.Add(hint);
        UpdateTotals();
    }

    private void OnHit(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var now = DateTime.Now;
        _combo = (now - _lastHit).TotalSeconds < ComboWindow ? _combo + 1 : 1;
        _lastHit = now;
        _total++;
        _best = Math.Max(_best, _combo);

        // 打左邊往右擺、打右邊往左擺，越靠邊越大力；連擊加成。
        // WPF 的旋轉角度正值是順時針，掛在下方的沙包會往左擺，所以「往右擺」要用負的角速度。
        var local = e.GetPosition(_bag);
        var side = Math.Clamp((local.X - BagW / 2) / (BagW / 2), -1, 1); // -1 ~ 1
        // 打正中間也要有感：至少給一點力道，方向隨機。
        if (Math.Abs(side) < 0.25) side = (side == 0 ? (_rnd.Next(2) == 0 ? -1 : 1) : Math.Sign(side)) * 0.25;
        var power = 1 + Math.Min(_combo, 20) * 0.05;
        _velocity += side * 260 * power + (_rnd.NextDouble() - 0.5) * 60;
        StartAnimating();

        Squash();
        _face.Text = _combo >= 10 ? "@_@" : _combo >= 5 ? "×_×" : ">_<";
        _faceResetAt = now.AddSeconds(0.6);

        var p = e.GetPosition(_canvas);
        SpawnBurst(p, _combo);
        _sound.Play(1 + Math.Min(_combo, 15) * 0.04);
        if (_combo >= 5) Shake(Math.Min(2 + _combo * 0.3, 8));
        UpdateTotals();
    }

    private void UpdateTotals()
    {
        _totalText.Text = $"總共 {_total} 拳　最高連擊 {_best}";
        if (_combo >= 2)
        {
            _comboText.Text = $"{_combo} COMBO!";
            _comboText.Foreground = _combo >= 20 ? Brushes.OrangeRed : _combo >= 10 ? Brushes.Orange : Brushes.Gold;
            _comboText.BeginAnimation(OpacityProperty, null);
            _comboText.Opacity = 1;
            var st = new ScaleTransform(1.3, 1.3);
            _comboText.RenderTransform = st;
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.3, 1, TimeSpan.FromMilliseconds(150)));
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.3, 1, TimeSpan.FromMilliseconds(150)));
        }
    }

    private void Squash()
    {
        var x = new DoubleAnimation(0.85, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 4 } };
        var y = new DoubleAnimation(1.1, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 4 } };
        _squash.BeginAnimation(ScaleTransform.ScaleXProperty, x);
        _squash.BeginAnimation(ScaleTransform.ScaleYProperty, y);
    }

    private void Shake(double amount)
    {
        var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(160) };
        foreach (var (t, v) in new[] { (0, amount), (40, -amount), (80, amount * 0.6), (120, -amount * 0.3), (160, 0.0) })
            a.KeyFrames.Add(new LinearDoubleKeyFrame(v, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(t))));
        _shake.BeginAnimation(TranslateTransform.XProperty, a);
    }

    private static readonly string[] Words = { "POW!", "BAM!", "砰!", "咚!", "WHAM!", "啪!" };
    private static readonly Brush[] SparkColors = { Brushes.Gold, Brushes.Orange, Brushes.White, Brushes.OrangeRed };

    private void SpawnBurst(Point p, int combo)
    {
        // 大字
        var word = new TextBlock
        {
            Text = Words[_rnd.Next(Words.Length)],
            FontSize = 22 + Math.Min(combo, 20),
            FontWeight = FontWeights.Black,
            Foreground = SparkColors[_rnd.Next(SparkColors.Length)],
            IsHitTestVisible = false,
            RenderTransform = new RotateTransform(_rnd.Next(-20, 20)),
        };
        AddFloating(word, p.X - 20, p.Y - 30, 0, -50, 600);

        // 火花
        var sparks = 6 + Math.Min(combo, 14);
        for (var i = 0; i < sparks; i++)
        {
            var angle = _rnd.NextDouble() * Math.PI * 2;
            var dist = 40 + _rnd.NextDouble() * 50;
            var size = 4 + _rnd.NextDouble() * 6;
            var dot = new Ellipse { Width = size, Height = size, Fill = SparkColors[_rnd.Next(SparkColors.Length)], IsHitTestVisible = false };
            AddFloating(dot, p.X - size / 2, p.Y - size / 2, Math.Cos(angle) * dist, Math.Sin(angle) * dist, 380);
        }
    }

    private void AddFloating(FrameworkElement el, double x, double y, double dx, double dy, int ms)
    {
        Canvas.SetLeft(el, x);
        Canvas.SetTop(el, y);
        _canvas.Children.Add(el);
        var d = TimeSpan.FromMilliseconds(ms);
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        el.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(x, x + dx, d) { EasingFunction = ease });
        el.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(y, y + dy, d) { EasingFunction = ease });
        var fade = new DoubleAnimation(1, 0, d);
        fade.Completed += (_, _) => _canvas.Children.Remove(el);
        el.BeginAnimation(OpacityProperty, fade);
    }

    private const double ComboWindow = 0.7; // 連擊間隔（秒），連擊字樣也在這時間後淡出
    private bool _animating;

    private void StartAnimating()
    {
        if (_animating) return;
        _animating = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    private void StopAnimating()
    {
        if (!_animating) return;
        _animating = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    /// <summary>簡單的阻尼彈簧擺動。靜止後就停止逐格計算，不再耗 CPU。</summary>
    private void OnFrame(object? sender, EventArgs e)
    {
        var t = ((RenderingEventArgs)e).RenderingTime;
        var dt = _lastFrame == TimeSpan.Zero ? 1 / 60.0 : Math.Min((t - _lastFrame).TotalSeconds, 0.05);
        _lastFrame = t;
        if (dt <= 0) return;

        const double stiffness = 28, damping = 2.2;
        _velocity += (-stiffness * _angle - damping * _velocity) * dt;
        _angle = Math.Clamp(_angle + _velocity * dt, -70, 70);
        if (Math.Abs(_angle) >= 70) _velocity *= -0.4;
        _swing.Angle = _angle;

        if (_faceResetAt != DateTime.MinValue && DateTime.Now >= _faceResetAt)
        {
            _face.Text = "•ᴗ•";
            _faceResetAt = DateTime.MinValue;
        }
        var comboOver = (DateTime.Now - _lastHit).TotalSeconds > ComboWindow;
        if (_combo >= 2 && comboOver && _comboText.Opacity >= 1)
        {
            _comboText.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400)));
        }

        var resting = Math.Abs(_angle) < 0.05 && Math.Abs(_velocity) < 0.5;
        if (resting && comboOver && _faceResetAt == DateTime.MinValue)
        {
            _angle = _velocity = 0;
            _swing.Angle = 0;
            StopAnimating();
        }
    }
}
