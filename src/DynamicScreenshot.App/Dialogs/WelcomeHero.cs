using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace DynamicScreenshot.App.Dialogs;

/// <summary>
/// The welcome window's picture, the website's hero in 3D: a real capture of QRARG's page, QShot's overlay and the
/// marks drawn on it, as three sheets. They open lying together, then fan out in depth once, tilted towards you.
/// With animations turned off in Windows, they are shown fanned out straight away.
/// </summary>
internal static class WelcomeHero
{
    private const double SheetWidth = 2.0;
    private const double SheetHeight = SheetWidth * 495 / 960; // the pictures' shape
    private const double Spread = 0.55;                          // depth between sheets when fanned out

    public static FrameworkElement Build()
    {
        var sheets = new Model3DGroup();
        sheets.Children.Add(new AmbientLight(Colors.White));
        var spreads = new List<TranslateTransform3D>();
        string[] names = ["hero-page", "hero-overlay", "hero-marks"];
        for (int i = 0; i < names.Length; i++)
        {
            var move = new TranslateTransform3D();
            spreads.Add(move);
            sheets.Children.Add(Sheet(names[i], i == 0 ? 1.0 : 0.96, move));
        }

        var tiltX = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 0);
        var tiltY = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
        var tiltZ = new AxisAngleRotation3D(new Vector3D(0, 0, 1), 0);
        var tilt = new Transform3DGroup();
        tilt.Children.Add(new TranslateTransform3D(0, 0, -Spread)); // turn about the middle sheet
        tilt.Children.Add(new RotateTransform3D(tiltZ));
        tilt.Children.Add(new RotateTransform3D(tiltY));
        tilt.Children.Add(new RotateTransform3D(tiltX));
        sheets.Transform = tilt;

        var viewport = new Viewport3D
        {
            Camera = new PerspectiveCamera(new Point3D(0.2, 0.16, 3.5), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 45),
            IsHitTestVisible = false,
        };
        viewport.Children.Add(new ModelVisual3D { Content = sheets });

        // Black, as on the website, with only a faint lift behind the sheets.
        var glow = new RadialGradientBrush
        {
            Center = new Point(0.55, 0.5),
            GradientOrigin = new Point(0.55, 0.5),
            RadiusX = 0.65,
            RadiusY = 0.85,
        };
        glow.GradientStops.Add(new GradientStop(Color.FromRgb(0x17, 0x18, 0x1C), 0));
        glow.GradientStops.Add(new GradientStop(Colors.Black, 1));
        var stage = new Border { Background = glow, Child = viewport };

        void Fan(bool animate)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
            void To(Animatable target, DependencyProperty property, double value, double delay)
            {
                if (!animate)
                {
                    target.SetValue(property, value);
                    return;
                }

                target.BeginAnimation(property, new DoubleAnimation(value, TimeSpan.FromSeconds(1.5)) { BeginTime = TimeSpan.FromSeconds(delay), EasingFunction = ease });
            }

            To(tiltX, AxisAngleRotation3D.AngleProperty, 16, 0.35);
            To(tiltY, AxisAngleRotation3D.AngleProperty, -30, 0.35);
            To(tiltZ, AxisAngleRotation3D.AngleProperty, 3, 0.35);
            for (int i = 0; i < spreads.Count; i++)
            {
                To(spreads[i], TranslateTransform3D.OffsetZProperty, i * Spread, 0.45 + (i * 0.08));
            }
        }

        stage.Loaded += (_, _) => Fan(animate: SystemParameters.ClientAreaAnimation);
        return stage;
    }

    /// <summary>One picture as a flat sheet, centred, seen from both sides.</summary>
    private static GeometryModel3D Sheet(string name, double opacity, Transform3D move)
    {
        double w = SheetWidth / 2, h = SheetHeight / 2;
        var mesh = new MeshGeometry3D
        {
            Positions = [new Point3D(-w, -h, 0), new Point3D(w, -h, 0), new Point3D(w, h, 0), new Point3D(-w, h, 0)],
            TextureCoordinates = [new Point(0, 1), new Point(1, 1), new Point(1, 0), new Point(0, 0)],
            TriangleIndices = [0, 1, 2, 0, 2, 3],
        };
        var picture = new BitmapImage(new Uri($"pack://application:,,,/Assets/Welcome/{name}.png"));
        var material = new DiffuseMaterial(new ImageBrush(picture) { Opacity = opacity });
        return new GeometryModel3D(mesh, material) { BackMaterial = material, Transform = move };
    }
}
