using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MultiNetScanner.Views;

/// <summary>The little robot that dances while a scan is waiting for its first devices.</summary>
public partial class DancingRobot : UserControl
{
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(DancingRobot), new PropertyMetadata(Brushes.Gray));

    public static readonly DependencyProperty RobotSizeProperty = DependencyProperty.Register(
        nameof(RobotSize), typeof(double), typeof(DancingRobot), new PropertyMetadata(120.0));

    /// <summary>The colour of the robot's lines.</summary>
    public Brush LineBrush { get => (Brush)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    /// <summary>How wide the robot is drawn.</summary>
    public double RobotSize { get => (double)GetValue(RobotSizeProperty); set => SetValue(RobotSizeProperty, value); }

    private readonly Storyboard _dance, _blink;

    public DancingRobot()
    {
        InitializeComponent();
        _dance = (Storyboard)Resources["Dance"];
        _blink = (Storyboard)Resources["Blink"];
        // Dance only while on screen, so a hidden robot costs nothing.
        IsVisibleChanged += (_, _) => { if (IsVisible) Play(); else Stop(); };
        Unloaded += (_, _) => Stop();
    }

    private void Play()
    {
        _dance.Begin(this, true);
        _blink.Begin(this, true);
    }

    private void Stop()
    {
        _dance.Stop(this);
        _blink.Stop(this);
    }
}
