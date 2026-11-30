using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ClaudePet;

// Props for the bored-time tricks: wayfarer shades, a coffee mug with steam, headphones with
// floating notes, an open book with a turning page, thought bubbles and a light bulb. Real meshes
// (spheres, cylinders, bevelled prisms), built once and only added to the model while in use.
public sealed partial class Mascot3D
{
    private readonly Model3DGroup _shades = new(), _mug = new(), _headphones = new(), _book = new(), _bulb = new();
    private readonly TranslateTransform3D _shadesDrop = new();
    private readonly AxisAngleRotation3D _page = new(new Vector3D(0, 1, 0), -22);
    private readonly Model3DGroup _turningPage = new();
    private readonly ScaleTransform3D _bulbPop = new(0, 0, 0, 0, 8.9, 0), _rays = new(1, 1, 1, 0, 8.9, 0);
    private readonly (Model3DGroup Group, ScaleTransform3D Pop, double Y)[] _thoughts = new (Model3DGroup, ScaleTransform3D, double)[3];
    private readonly (SolidColorBrush Brush, ScaleTransform3D Scale, TranslateTransform3D Move)[] _steam = new (SolidColorBrush, ScaleTransform3D, TranslateTransform3D)[3];
    private readonly (SolidColorBrush Brush, Transform3DGroup Move, TranslateTransform3D At)[] _notes = new (SolidColorBrush, Transform3DGroup, TranslateTransform3D)[2];
    private double _propTime, _bulbAge, _thoughtsAge;
    private double _shadesOn;
    private int _thoughtCount;
    private double _pageTurn;

    private void BuildProps()
    {
        // ---- wayfarers: glossy smoked lenses in a thick black frame, heavy brow, a glint on each lens
        var frame = Mat(Color.FromRgb(0x14, 0x14, 0x16), 90, 30);
        var lens = Mat(Color.FromRgb(0x0B, 0x10, 0x0F), 230, 90);
        var glint = Mat(Colors.White, 0, 0, Color.FromRgb(0x90, 0x90, 0x90));
        foreach (var cx in new[] { -3.0, 3.0 })
        {
            var o = Math.Sign(cx);   // outward
            _shades.Children.Add(Prism([new(cx - 1.5, 4.45), new(cx + 1.5, 4.45), new(cx + 1.2, 2.7), new(cx - 1.2, 2.7)], 2.18, 2.42, frame));
            _shades.Children.Add(Prism([new(cx - 1.3, 4.3), new(cx + 1.3, 4.3), new(cx + 1.02, 2.88), new(cx - 1.02, 2.88)], 2.42, 2.47, lens));
            _shades.Children.Add(Prism([new(cx - 1.62, 4.65), new(cx + 1.62, 4.65), new(cx + 1.55, 4.15), new(cx - 1.55, 4.15)], 2.18, 2.52, frame));   // brow
            var g = Block(-0.42, -0.05, 2.47, 0.42, 0.05, 2.49, glint, 0.0);
            g.Transform = new Transform3DGroup { Children = { new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 35)), new TranslateTransform3D(cx - 0.5, 3.75, 0) } };
            _shades.Children.Add(g);
            _shades.Children.Add(Block(Math.Min(4.42 * o, 4.62 * o), 4.05, -1.4, Math.Max(4.42 * o, 4.62 * o), 4.35, 2.4, frame, 0.05));   // temple
        }
        _shades.Children.Add(Block(-1.6, 3.95, 2.22, 1.6, 4.3, 2.42, frame, 0.05));   // bridge
        _shades.Transform = _shadesDrop;

        // ---- mug in the right hand: warm white ceramic, a clay band, coffee, a handle, rising steam
        var ceramic = Mat(Color.FromRgb(0xF4, 0xEF, 0xE8), 120, 40);
        var band = Mat(Clay, 60, 20);
        _mug.Children.Add(Cylinder(new Point3D(6.4, 1.2, 0), 0.95, 2.3, ceramic));
        _mug.Children.Add(Cylinder(new Point3D(6.4, 1.85, 0), 0.965, 0.42, band));
        _mug.Children.Add(Cylinder(new Point3D(6.4, 3.4, 0), 0.82, 0.06, Mat(Color.FromRgb(0x3B, 0x24, 0x16), 160, 60)));
        _mug.Children.Add(Block(7.6, 1.7, -0.16, 7.95, 3.05, 0.16, ceramic, 0.07));   // handle
        _mug.Children.Add(Block(7.25, 2.75, -0.16, 7.95, 3.05, 0.16, ceramic, 0.07));
        _mug.Children.Add(Block(7.25, 1.7, -0.16, 7.95, 2.0, 0.16, ceramic, 0.07));
        for (var i = 0; i < _steam.Length; i++)
        {
            var brush = new SolidColorBrush(Colors.White) { Opacity = 0 };
            var puff = Sphere(new Point3D(0, 0, 0), 0.3, new DiffuseMaterial(brush));
            var (scale, move) = (new ScaleTransform3D(), new TranslateTransform3D());
            puff.Transform = new Transform3DGroup { Children = { scale, move } };
            _mug.Children.Add(puff);
            _steam[i] = (brush, scale, move);
        }

        // ---- headphones: black band over the head, cushioned cups with a clay disc and a silver ring
        var black = Mat(Color.FromRgb(0x1A, 0x1A, 0x1D), 70, 25);
        var silver = Mat(Color.FromRgb(0xB8, 0xB9, 0xC0), 200, 60);
        _headphones.Children.Add(Block(-5.0, 6.12, -0.4, 5.0, 6.62, 0.4, black, 0.15));
        _headphones.Children.Add(Block(-3.4, 6.6, -0.16, 3.4, 6.7, 0.16, silver, 0.03));
        foreach (var o in new[] { -1, 1 })
        {
            _headphones.Children.Add(Block(o > 0 ? 4.5 : -5.0, 5.4, -0.38, o > 0 ? 5.0 : -4.5, 6.5, 0.38, black, 0.12));
            _headphones.Children.Add(SideCylinder(o * 5.05, 5.0, 1.05, 0.9, black));
            _headphones.Children.Add(SideCylinder(o * 5.52, 5.0, 0.8, 0.1, silver));
            _headphones.Children.Add(SideCylinder(o * 5.58, 5.0, 0.6, 0.08, band));
        }
        var gold = Color.FromRgb(0xFF, 0xC8, 0x3D);
        for (var i = 0; i < _notes.Length; i++)
        {
            var brush = new SolidColorBrush(gold) { Opacity = 0 };
            var m = new MaterialGroup { Children = { new DiffuseMaterial(brush), new SpecularMaterial(new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), 40) } };
            var note = new Model3DGroup
            {
                Children =
                {
                    Sphere(new Point3D(0, 0, 0), 0.3, m, squashY: 0.72),
                    Block(0.2, 0, -0.06, 0.32, 1.05, 0.06, m, 0.02),   // stem
                    Block(0.2, 0.78, -0.06, 0.66, 1.05, 0.06, m, 0.02), // flag
                },
            };
            var at = new TranslateTransform3D();
            var move = new Transform3DGroup { Children = { new ScaleTransform3D(), new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 0)), at } };
            note.Transform = move;
            _headphones.Children.Add(note);
            _notes[i] = (brush, move, at);
        }

        // ---- open book held in front: navy covers, cream pages with lines of text, a page to turn
        var cover = Mat(Color.FromRgb(0x2B, 0x3A, 0x67), 90, 30);
        var paper = Mat(Color.FromRgb(0xFB, 0xF7, 0xEE), 30, 10);
        var text = Mat(Color.FromRgb(0x9A, 0x93, 0x88));
        Model3DGroup Half(double side, bool withCover)
        {
            var half = new Model3DGroup();
            double X(double x) => side * x;
            if (withCover)
                half.Children.Add(Block(Math.Min(0, X(2.5)), 0.6, 2.35, Math.Max(0, X(2.5)), 3.1, 2.47, cover, 0.05));
            half.Children.Add(Block(Math.Min(X(0.06), X(2.38)), 0.72, 2.47, Math.Max(X(0.06), X(2.38)), 2.98, 2.64, paper, 0.03));
            foreach (var y in new[] { 1.05, 1.4, 1.75, 2.1, 2.45 })
                half.Children.Add(Block(Math.Min(X(0.35), X(2.1)), y, 2.64, Math.Max(X(0.35), X(2.1)), y + 0.07, 2.66, text, 0));
            return half;
        }
        var right = Half(1, true);
        right.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -22), 0, 0, 2.4);
        var left = Half(-1, true);
        left.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 22), 0, 0, 2.4);
        _book.Children.Add(right);
        _book.Children.Add(left);
        _book.Children.Add(Block(-0.14, 0.6, 2.28, 0.14, 3.1, 2.45, cover, 0.05));   // spine
        _turningPage.Children.Add(Half(1, false));
        _turningPage.Transform = new Transform3DGroup { Children = { new TranslateTransform3D(0, 0, 0.02), new RotateTransform3D(_page, 0, 0, 2.4) } };

        // ---- thought bubbles rising to the upper right, and the idea: a glowing bulb with rays
        var cloud = Mat(Colors.White, 150, 40);
        (double X, double Y, double R)[] dots = [(3.3, 7.0, 0.28), (4.2, 8.0, 0.42), (5.4, 9.35, 0.72)];
        for (var i = 0; i < 3; i++)
        {
            var pop = new ScaleTransform3D(0, 0, 0, dots[i].X, dots[i].Y, 0);
            var g = new Model3DGroup { Children = { Sphere(new Point3D(dots[i].X, dots[i].Y, 0), dots[i].R, cloud) } };
            g.Transform = new Transform3DGroup { Children = { pop, new TranslateTransform3D() } };
            _thoughts[i] = (g, pop, dots[i].Y);
        }
        var glass = new MaterialGroup
        {
            Children =
            {
                new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0xFF, 0xE2, 0x7A))),
                new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(0x80, 0x5A, 0x00))),
                new SpecularMaterial(new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), 70),
            },
        };
        _bulb.Children.Add(Sphere(new Point3D(0, 8.9, 0), 1.0, glass, seg: 18));
        _bulb.Children.Add(Cylinder(new Point3D(0, 7.45, 0), 0.46, 0.75, silver));
        _bulb.Children.Add(Cylinder(new Point3D(0, 7.62, 0), 0.52, 0.1, silver));
        _bulb.Children.Add(Cylinder(new Point3D(0, 7.86, 0), 0.52, 0.1, silver));
        var ray = Mat(Color.FromRgb(0xFF, 0xD8, 0x5A), 0, 0, Color.FromRgb(0x70, 0x50, 0x00));
        var rays = new Model3DGroup { Transform = _rays };
        foreach (var deg in new[] { -20, 20, 55, 90, 125, 160, 200 })
        {
            var r = Block(1.45, -0.07, -0.07, 2.0, 0.07, 0.07, ray, 0.02);
            r.Transform = new Transform3DGroup { Children = { new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), deg)), new TranslateTransform3D(0, 8.9, 0) } };
            rays.Children.Add(r);
        }
        _bulb.Children.Add(rays);
        _bulb.Transform = _bulbPop;
    }

    // 0 = off; 1 = on the face; in between, sliding down onto it from above.
    public double Shades
    {
        get => _shadesOn;
        set
        {
            _shadesOn = value;
            Toggle(_upper, _shades, value > 0);
            _shadesDrop.OffsetY = (1 - value) * 4;
        }
    }

    public bool Mug { get => _rightArm.Children.Contains(_mug); set => Toggle(_rightArm, _mug, value); }
    public bool Headphones { get => _upper.Children.Contains(_headphones); set => Toggle(_upper, _headphones, value); }
    public bool Book { get => _upper.Children.Contains(_book); set => Toggle(_upper, _book, value); }

    // 0 .. 1: the right page swings over to the left. Shown only while it moves (at rest it would
    // sit exactly on one of the halves anyway).
    public double PageTurn
    {
        get => _pageTurn;
        set
        {
            _pageTurn = value;
            _page.Angle = -22 - 136 * value;
            Toggle(_upper, _turningPage, Book && value > 0 && value < 1);
        }
    }

    public int Thoughts
    {
        get => _thoughtCount;
        set
        {
            if (value > _thoughtCount)
                _thoughtsAge = 0;   // the new one pops
            _thoughtCount = value;
            for (var i = 0; i < 3; i++)
                Toggle(_upper, _thoughts[i].Group, i < value);
        }
    }

    public bool Bulb
    {
        get => _upper.Children.Contains(_bulb);
        set
        {
            if (value && !Bulb)
                _bulbAge = 0;
            Toggle(_upper, _bulb, value);
        }
    }

    public void DropProps()
    {
        Shades = 0;
        Mug = Headphones = Book = Bulb = false;
        Thoughts = 0;
        PageTurn = 0;
    }

    private void StepProps(double dt)
    {
        _propTime += dt;
        var t = _propTime;
        if (Mug)
            for (var i = 0; i < _steam.Length; i++)
            {
                var p = Frac(t / 1.8 + i / 3.0);
                var (brush, scale, move) = _steam[i];
                brush.Opacity = 0.55 * Math.Sin(Math.PI * p);
                scale.ScaleX = scale.ScaleY = scale.ScaleZ = 0.6 + 0.9 * p;
                (move.OffsetX, move.OffsetY) = (6.4 + 0.3 * Math.Sin(p * 6 + i * 2), 3.7 + 2.0 * p);
            }
        if (Headphones)
            for (var i = 0; i < _notes.Length; i++)
            {
                var p = Frac(t / 2.2 + i / 2.0);
                var side = i % 2 == 0 ? 1 : -1;
                var (brush, move, at) = _notes[i];
                brush.Opacity = Math.Sin(Math.PI * p);
                var s = 0.8 + 0.4 * p;
                var scale = (ScaleTransform3D)move.Children[0];
                scale.ScaleX = scale.ScaleY = scale.ScaleZ = s;
                ((AxisAngleRotation3D)((RotateTransform3D)move.Children[1]).Rotation).Angle = 15 * Math.Sin(p * 7 + i);
                (at.OffsetX, at.OffsetY) = (side * (5.9 + 1.2 * p), 6.0 + 3.4 * p);
            }
        if (_thoughtCount > 0)
        {
            _thoughtsAge += dt;
            for (var i = 0; i < _thoughtCount; i++)
            {
                var (_, pop, _) = _thoughts[i];
                var s = i == _thoughtCount - 1 ? Pop(_thoughtsAge / 0.3) : 1;
                pop.ScaleX = pop.ScaleY = pop.ScaleZ = s;
                ((TranslateTransform3D)((Transform3DGroup)_thoughts[i].Group.Transform).Children[1]).OffsetY = 0.12 * Math.Sin(t * 2.4 + i);
            }
        }
        if (Bulb)
        {
            _bulbAge += dt;
            _bulbPop.ScaleX = _bulbPop.ScaleY = _bulbPop.ScaleZ = Pop(_bulbAge / 0.35);
            _rays.ScaleX = _rays.ScaleY = 1 + 0.12 * Math.Sin(t * 9);
        }
    }

    private static double Frac(double x) => x - Math.Floor(x);

    // 0 -> 1 with a springy overshoot (ease-out-back), for things that pop into view.
    private static double Pop(double k)
    {
        k = Math.Clamp(k, 0, 1);
        const double c = 1.9;
        return 1 + (c + 1) * Math.Pow(k - 1, 3) + c * Math.Pow(k - 1, 2);
    }

    private static void Toggle(Model3DGroup parent, Model3D part, bool on)
    {
        if (on == parent.Children.Contains(part))
            return;
        if (on) parent.Children.Add(part);
        else parent.Children.Remove(part);
    }

    private static MaterialGroup Mat(Color diffuse, byte shine = 0, double power = 0, Color? glow = null)
    {
        var m = new MaterialGroup { Children = { new DiffuseMaterial(new SolidColorBrush(diffuse)) } };
        if (glow is { } g)
            m.Children.Add(new EmissiveMaterial(new SolidColorBrush(g)));
        if (shine > 0)
            m.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(shine, 255, 255, 255)), power));
        return m;
    }

    private static GeometryModel3D Sphere(Point3D c, double r, Material m, int seg = 14, double squashY = 1)
    {
        var mesh = new MeshGeometry3D();
        for (var i = 0; i <= seg; i++)
        {
            var th = Math.PI * i / seg;
            for (var j = 0; j <= 2 * seg; j++)
            {
                var ph = Math.PI * j / seg;
                var n = new Vector3D(Math.Sin(th) * Math.Cos(ph), Math.Cos(th), Math.Sin(th) * Math.Sin(ph));
                mesh.Positions.Add(new Point3D(c.X + r * n.X, c.Y + r * n.Y * squashY, c.Z + r * n.Z));
                mesh.Normals.Add(n);
            }
        }
        var row = 2 * seg + 1;
        for (var i = 0; i < seg; i++)
            for (var j = 0; j < 2 * seg; j++)
            {
                int a = i * row + j, b = a + row;
                foreach (var k in new[] { a, a + 1, b, a + 1, b + 1, b })
                    mesh.TriangleIndices.Add(k);
            }
        return new GeometryModel3D(mesh, m) { BackMaterial = m };
    }

    // Upright cylinder from its base centre, smooth sides and flat caps.
    private static GeometryModel3D Cylinder(Point3D b, double r, double h, Material m, int seg = 24)
    {
        var mesh = new MeshGeometry3D();
        for (var j = 0; j <= seg; j++)
        {
            var a = 2 * Math.PI * j / seg;
            var n = new Vector3D(Math.Cos(a), 0, Math.Sin(a));
            mesh.Positions.Add(new Point3D(b.X + r * n.X, b.Y, b.Z + r * n.Z));
            mesh.Positions.Add(new Point3D(b.X + r * n.X, b.Y + h, b.Z + r * n.Z));
            mesh.Normals.Add(n);
            mesh.Normals.Add(n);
        }
        for (var j = 0; j < seg; j++)
            foreach (var k in new[] { 2 * j, 2 * j + 1, 2 * j + 2, 2 * j + 1, 2 * j + 3, 2 * j + 2 })
                mesh.TriangleIndices.Add(k);
        foreach (var (y, ny) in new[] { (b.Y, -1.0), (b.Y + h, 1.0) })   // caps
        {
            var centre = mesh.Positions.Count;
            mesh.Positions.Add(new Point3D(b.X, y, b.Z));
            mesh.Normals.Add(new Vector3D(0, ny, 0));
            for (var j = 0; j <= seg; j++)
            {
                var a = 2 * Math.PI * j / seg;
                mesh.Positions.Add(new Point3D(b.X + r * Math.Cos(a), y, b.Z + r * Math.Sin(a)));
                mesh.Normals.Add(new Vector3D(0, ny, 0));
            }
            for (var j = 0; j < seg; j++)
                foreach (var k in new[] { centre, centre + 1 + j, centre + 2 + j })
                    mesh.TriangleIndices.Add(k);
        }
        return new GeometryModel3D(mesh, m) { BackMaterial = m };
    }

    // A cylinder lying along X (a headphone cup), centred at (x, y, 0).
    private static GeometryModel3D SideCylinder(double x, double y, double r, double length, Material m)
    {
        var c = Cylinder(new Point3D(0, -length / 2, 0), r, length, m);
        c.Transform = new Transform3DGroup
        {
            Children = { new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 90)), new TranslateTransform3D(x, y, 0) },
        };
        return c;
    }

    // A convex outline in the XY plane, extruded from z0 to z1: flat faces, crisp edges.
    private static GeometryModel3D Prism(System.Windows.Point[] outline, double z0, double z1, Material m)
    {
        var mesh = new MeshGeometry3D();
        void Face(Point3D[] pts, Vector3D n)
        {
            var start = mesh.Positions.Count;
            foreach (var p in pts)
            {
                mesh.Positions.Add(p);
                mesh.Normals.Add(n);
            }
            for (var i = 1; i < pts.Length - 1; i++)
                foreach (var k in new[] { start, start + i, start + i + 1 })
                    mesh.TriangleIndices.Add(k);
        }
        Face(outline.Select(p => new Point3D(p.X, p.Y, z1)).ToArray(), new Vector3D(0, 0, 1));
        Face(outline.Select(p => new Point3D(p.X, p.Y, z0)).ToArray(), new Vector3D(0, 0, -1));
        for (var i = 0; i < outline.Length; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Length]);
            var n = new Vector3D(b.Y - a.Y, a.X - b.X, 0);
            n.Normalize();
            Face([new(a.X, a.Y, z0), new(b.X, b.Y, z0), new(b.X, b.Y, z1), new(a.X, a.Y, z1)], n);
        }
        return new GeometryModel3D(mesh, m) { BackMaterial = m };
    }
}
