using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ClaudePet;

// A transparent, click-through layer over the pet's screen, just under the pet: its magic sparkles
// and the friends it summons. Hidden again whenever there's nothing on it.
// Coordinates in and out are screen DIPs, like the pet's own.
public sealed class Overlay : Window
{
    private readonly Canvas _canvas = new();
    private readonly List<Spark> _sparks = [];
    private readonly List<Friend> _friends = [];
    private readonly Random _rng = new();
    private Rect _area;

    private sealed class Spark
    {
        public required TextBlock View;
        public double X, Y, Vx, Vy, Age, Life;
    }

    private sealed class Friend
    {
        public required Mascot3D Pet;
        public required FrameworkElement View;
        public required ScaleTransform Pop;
        public double X, Y, Vx, Vy, Age, Life, Phase, GoalX, Pause;
        public bool OnFloor;
    }

    public Overlay()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        IsHitTestVisible = false;
        Content = _canvas;
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            var ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
            Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE,
                new IntPtr(ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT));
        };
    }

    // Spread over this area and show; the caller then puts the pet back on top.
    public void Cover(Rect area)
    {
        _area = area;
        (Left, Top, Width, Height) = (area.Left, area.Top, area.Width, area.Height);
        if (!IsVisible)
            Show();
    }

    private Point Local(Point p) => new(p.X - _area.Left, p.Y - _area.Top);

    // ---------------------------------------------------------------- magic

    private static readonly Color[] SparkColors =
    [
        Color.FromRgb(0xFF, 0xD7, 0x4A), Color.FromRgb(0xFF, 0x8A, 0xD8), Color.FromRgb(0x7C, 0xE7, 0xFF),
        Color.FromRgb(0xB8, 0x8C, 0xFF), Colors.White,
    ];

    public void Sparkle(Point at, int count, double speed = 160)
    {
        for (var i = 0; i < count; i++)
        {
            var a = _rng.NextDouble() * Math.PI * 2;
            var v = speed * (0.3 + _rng.NextDouble());
            var view = new TextBlock
            {
                Text = "✦",
                FontSize = 10 + _rng.Next(14),
                Foreground = new SolidColorBrush(SparkColors[_rng.Next(SparkColors.Length)]),
            };
            _canvas.Children.Add(view);
            var p = Local(at);
            _sparks.Add(new Spark { View = view, X = p.X, Y = p.Y, Vx = Math.Cos(a) * v, Vy = Math.Sin(a) * v - 40, Life = 0.6 + _rng.NextDouble() * 0.6 });
        }
    }

    // A friend pops out of thin air at `at`, drops to the floor and plays for a while, then poofs.
    // size: its window-equivalent side in DIPs; feet sit at feetRatio of that from its top.
    public void Summon(Point at, int pixelSize, double size, double feetRatio)
    {
        var pet = new Mascot3D();
        var pop = new ScaleTransform(0, 0, size / 2, size * feetRatio);
        var view = Mascot3D.CreateViewport(pet, 4, 16);   // the pet's own camera: centre y 4, 16 wide
        view.Width = view.Height = size;
        view.IsHitTestVisible = false;
        view.RenderTransform = pop;
        _canvas.Children.Add(view);
        var p = Local(at);
        _friends.Add(new Friend
        {
            Pet = pet, View = view, Pop = pop,
            X = p.X - size / 2, Y = p.Y - size * feetRatio,
            Life = 9 + _rng.NextDouble() * 5, Phase = _rng.NextDouble() * 6, Pause = 0.3,
            GoalX = p.X - size / 2,
        });
        Sparkle(at, 8, 120);
    }

    // ---------------------------------------------------------------- helper agents

    private readonly List<(Mascot3D Pet, FrameworkElement View)> _orbiters = [];
    private double _orbitAngle;

    // One tiny clone per running helper agent, circling over `head` (screen DIPs); they pop in and
    // out with sparkles as agents start and finish.
    public void Orbit(int count, Point head, double size, int pixelSize, double dt)
    {
        while (_orbiters.Count < count)
        {
            var pet = new Mascot3D();
            var view = Mascot3D.CreateViewport(pet, 4, 16);   // the pet's own camera: centre y 4, 16 wide
            view.Width = view.Height = size;
            view.IsHitTestVisible = false;
            _canvas.Children.Add(view);
            _orbiters.Add((pet, view));
            Sparkle(head, 8, 140);
        }
        while (_orbiters.Count > count)
        {
            _canvas.Children.Remove(_orbiters[^1].View);
            _orbiters.RemoveAt(_orbiters.Count - 1);
            Sparkle(head, 8, 140);
        }

        _orbitAngle += dt * 1.8;
        var radius = size * 1.3;
        for (var i = 0; i < _orbiters.Count; i++)
        {
            var (pet, view) = _orbiters[i];
            var a = _orbitAngle + i * 2 * Math.PI / _orbiters.Count;
            var p = Local(new Point(head.X + radius * Math.Cos(a) - size / 2, head.Y - 0.35 * radius * Math.Sin(a) - size));
            Canvas.SetLeft(view, p.X);
            Canvas.SetTop(view, p.Y);
            pet.Target.Yaw = -60 * Math.Sin(a);   // facing the way it goes round
            for (var l = 0; l < 4; l++)
                pet.Target.LegLift[l] = Math.Max(0, Math.Sin(_orbitAngle * 6 + i + (l % 2) * Math.PI)) * 0.6;
            pet.Step(dt);
        }
    }

    public bool Orbiting => _orbiters.Count > 0;

    // ---------------------------------------------------------------- per frame

    public void Step(double dt)
    {
        if (!IsVisible)
            return;

        for (var i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.Age += dt;
            s.Vy += 220 * dt;
            s.X += s.Vx * dt;
            s.Y += s.Vy * dt;
            s.View.Opacity = Math.Max(0, 1 - s.Age / s.Life);
            Canvas.SetLeft(s.View, s.X);
            Canvas.SetTop(s.View, s.Y);
            if (s.Age >= s.Life)
            {
                _canvas.Children.Remove(s.View);
                _sparks.RemoveAt(i);
            }
        }

        for (var i = _friends.Count - 1; i >= 0; i--)
        {
            var f = _friends[i];
            StepFriend(f, dt);
            if (f.Age >= f.Life + 0.3)
            {
                _canvas.Children.Remove(f.View);
                _friends.RemoveAt(i);
            }
        }

        if (_canvas.Children.Count == 0)
            Hide();   // nothing left: no full-screen layer to redraw
    }

    private void StepFriend(Friend f, double dt)
    {
        var size = f.View.Width;
        var floor = _area.Height - f.Pop.CenterY;   // CenterY is its feet
        var t = f.Pet.Target;
        f.Age += dt;

        // Pop in, and poof out at the end of its life.
        var s = f.Age < 0.25 ? f.Age / 0.25 : f.Age > f.Life ? Math.Max(0, 1 - (f.Age - f.Life) / 0.3) : 1;
        f.Pop.ScaleX = f.Pop.ScaleY = s;
        if (f.Age > f.Life && f.Age - dt <= f.Life)
            Sparkle(new Point(_area.Left + f.X + size / 2, _area.Top + f.Y + size / 2), 10, 140);

        if (!f.OnFloor)
        {
            f.Vy += 2200 * dt;   // gravity
            f.Y += f.Vy * dt;
            f.X += f.Vx * dt;
            t.ArmLeft = t.ArmRight = 150;
            if (f.Y >= floor)
            {
                (f.Y, f.Vy, f.Vx) = (floor, 0, 0);
                f.OnFloor = true;
                t.Squash = 0.25;
                t.ArmLeft = t.ArmRight = 0;
                f.Pet.Expression = EyeShape.Happy;
            }
        }
        else if (f.Pause > 0)
        {
            // Between runs: a hop, a wave or a cheer.
            f.Pause -= dt;
            t.Squash = 0;
            for (var l = 0; l < 4; l++)
                t.LegLift[l] = 0;
            t.Yaw = 0;
            if (f.Pause <= 0)
            {
                f.GoalX = Math.Clamp(f.X + (_rng.NextDouble() - 0.5) * 700, -size * 0.2, _area.Width - size * 0.8);
                f.Vx = Math.Sign(f.GoalX - f.X) * (140 + _rng.NextDouble() * 220);
                t.ArmLeft = t.ArmRight = 0;
                f.Pet.Expression = EyeShape.Normal;
            }
        }
        else
        {
            f.X += f.Vx * dt;
            f.Phase += dt * (Math.Abs(f.Vx) > 250 ? 22 : 12);
            for (var l = 0; l < 4; l++)
                t.LegLift[l] = Math.Max(0, Math.Sin(f.Phase + (l % 2) * Math.PI)) * 0.7;
            t.Yaw = 35 * Math.Sign(f.Vx);
            t.Bob = Math.Abs(Math.Sin(f.Phase)) * 0.35;
            if (Math.Sign(f.GoalX - f.X) != Math.Sign(f.Vx))
            {
                f.Pause = 0.5 + _rng.NextDouble() * 1.2;
                t.Bob = 0;
                switch (_rng.Next(3))
                {
                    case 0:
                        (f.Vy, f.OnFloor) = (-500 - _rng.NextDouble() * 300, false);   // hop
                        break;
                    case 1:
                        t.ArmRight = 140;
                        f.Pet.Expression = EyeShape.Happy;
                        break;
                    default:
                        t.ArmLeft = t.ArmRight = 160;
                        f.Pet.Expression = EyeShape.Squint;
                        break;
                }
            }
        }

        f.Pet.Step(dt);
        Canvas.SetLeft(f.View, f.X);
        Canvas.SetTop(f.View, f.Y);
    }
}
