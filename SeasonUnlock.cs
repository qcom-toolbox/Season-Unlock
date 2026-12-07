// Season Unlock: seasonal effects that fly or fall over the desktop when you unlock Windows.
// Copyright (C) 2026 酷通工具箱
//
// This program is free software: you can redistribute it and/or modify it under the terms of
// the GNU General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
// without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
// See the GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along with this program.
// If not, see <https://www.gnu.org/licenses/>.
//
//   SeasonUnlock.exe               -> settings window (also installs, when not installed yet)
//   SeasonUnlock.exe --play         -> play the overlay (what the unlock task runs)
//        [--theme halloween|christmas|spring] [--sober|--full] [--sound|--mute]
//        [--amount x] [--duration s] [--opacity x] [--nodelay]    override the saved settings
//   SeasonUnlock.exe --install [--to <folder>]  -> install with saved settings + Start Menu shortcut
//   SeasonUnlock.exe --uninstall    -> remove (used by Windows' installed apps list)
// The installer copies this exe, registers the unlock task through the Task Scheduler API, and
// adds shortcuts and an installed-apps entry. It never runs helper processes or deletes itself:
// that kind of thing looked like malware persistence to Windows Defender.
// Built by build.ps1 with the csc that ships with Windows, so this sticks to C# 5.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.IO.Path;
using WinForms = System.Windows.Forms;

[assembly: AssemblyTitle("Season Unlock")]
[assembly: AssemblyProduct("Season Unlock")]
[assembly: AssemblyDescription("Seasonal effects that play over the desktop when you unlock Windows")]
[assembly: AssemblyCopyright("Copyright (C) 2026 酷通工具箱. Licensed under the GNU GPL v3 or later.")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace SeasonUnlock
{
    enum Theme { Halloween, Christmas, Spring, Summer }
    enum FallStyle { Snow, Petals, Bubbles, Fireflies }
    enum Kind { Arc, Swirl, Swoop }
    enum Look { Full, Sober, Header }

    // ---------------- themes ----------------

    class Palette
    {
        public Color Bg, Surface, Line, LineHover, Accent, AccentHover, AccentPressed, OnAccent,
                     Text, Muted, Label, Focus, Checked, Status, HeaderTop, TitleGlow;
    }

    class ThemeInfo
    {
        public string Id, Name, Word, CalmWord, Subtitle, IntenseName, IntenseDesc, CalmName, CalmDesc;
        public Palette P;

        public string WordFor(bool calm) { return calm && CalmWord != null ? CalmWord : Word; }

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

        public static readonly ThemeInfo[] All =
        {
            new ThemeInfo
            {
                Id = "halloween", Name = "Halloween", Word = "Bats",
                Subtitle = "Bats fly over your screen when you unlock Windows.",
                IntenseName = "Full swarm", IntenseDesc = "Hundreds of bats, a dark vignette, red eyes and sound.",
                CalmName = "Sober", CalmDesc = "Soft bat shadows drifting past. Silent.",
                P = new Palette
                {
                    Bg = C("#0E0817"), Surface = C("#1A1027"), Line = C("#2E2140"), LineHover = C("#5A3D7A"),
                    Accent = C("#FF7A00"), AccentHover = C("#FF9124"), AccentPressed = C("#E06800"), OnAccent = C("#1A0A00"),
                    Text = C("#EDE6F5"), Muted = C("#A99BC0"), Label = C("#8C7BA6"), Focus = C("#FFC27A"),
                    Checked = C("#26150F"), Status = C("#CFC3E0"), HeaderTop = C("#24103A"), TitleGlow = C("#FF3D00")
                }
            },
            new ThemeInfo
            {
                Id = "christmas", Name = "Christmas", Word = "Flakes",
                Subtitle = "Snow falls over your screen when you unlock Windows.",
                IntenseName = "Blizzard", IntenseDesc = "Heavy snow on the wind, big crystal flakes, frosty edges and sleigh bells.",
                CalmName = "Gentle snow", CalmDesc = "Light flakes drifting down. Silent.",
                P = new Palette
                {
                    Bg = C("#07111F"), Surface = C("#0F1D31"), Line = C("#1F3350"), LineHover = C("#36557E"),
                    Accent = C("#E5383B"), AccentHover = C("#F25558"), AccentPressed = C("#C42B2E"), OnAccent = C("#FFFFFF"),
                    Text = C("#EAF2FB"), Muted = C("#9DB3CC"), Label = C("#7F98B5"), Focus = C("#9AD7FF"),
                    Checked = C("#241626"), Status = C("#C9D8EA"), HeaderTop = C("#12305A"), TitleGlow = C("#FFFFFF")
                }
            },
            new ThemeInfo
            {
                Id = "spring", Name = "Spring", Word = "Petals",
                Subtitle = "Cherry blossoms drift over your screen when you unlock Windows.",
                IntenseName = "Petal storm", IntenseDesc = "Swirls of cherry blossom petals on the wind, with soft chimes.",
                CalmName = "Gentle petals", CalmDesc = "A few petals floating down. Silent.",
                P = new Palette
                {
                    Bg = C("#140A12"), Surface = C("#22121D"), Line = C("#3A2133"), LineHover = C("#6A3A5C"),
                    Accent = C("#FF7EB3"), AccentHover = C("#FF99C4"), AccentPressed = C("#E9649C"), OnAccent = C("#2A0716"),
                    Text = C("#FBEAF2"), Muted = C("#C9A3B8"), Label = C("#A9849A"), Focus = C("#FFC7DD"),
                    Checked = C("#2E1424"), Status = C("#E6CBD9"), HeaderTop = C("#4A1A3A"), TitleGlow = C("#FF4F9A")
                }
            },
            new ThemeInfo
            {
                Id = "summer", Name = "Summer", Word = "Bubbles", CalmWord = "Fireflies",
                Subtitle = "Bubbles and fireflies float over your screen when you unlock Windows.",
                IntenseName = "Bubbles", IntenseDesc = "Shimmering bubbles rising on a warm breeze and popping, with sunshine and soft pops.",
                CalmName = "Fireflies", CalmDesc = "Glowing fireflies wandering and blinking. Silent.",
                P = new Palette
                {
                    Bg = C("#0A1418"), Surface = C("#12232A"), Line = C("#1E3A44"), LineHover = C("#2F5C6B"),
                    Accent = C("#FFB703"), AccentHover = C("#FFC633"), AccentPressed = C("#E6A200"), OnAccent = C("#1F1400"),
                    Text = C("#EAF7F7"), Muted = C("#9DC3C6"), Label = C("#7FA7AB"), Focus = C("#8EE3EF"),
                    Checked = C("#2A2410"), Status = C("#CBE3E5"), HeaderTop = C("#0F4C5C"), TitleGlow = C("#FF8C00")
                }
            }
        };

        public static FallStyle StyleFor(Theme t, bool intense)
        {
            return t == Theme.Christmas ? FallStyle.Snow : t == Theme.Spring ? FallStyle.Petals
                 : intense ? FallStyle.Bubbles : FallStyle.Fireflies;
        }

        public static ThemeInfo Of(Theme t) { return All[(int)t]; }

        public static Theme Parse(string id, Theme fallback)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return (Theme)i;
            return fallback;
        }
    }

    // ---------------- effect layers ----------------

    abstract class EffectLayer : FrameworkElement
    {
        public double T;
        public double End = 5;             // when the effect is over
        public abstract void SetOpacity(double opacity);

        protected static Brush Frozen(Brush b) { b.Freeze(); return b; }
        protected static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        protected static double Mod(double a, double b) { return ((a % b) + b) % b; }
    }

    class Bat
    {
        public Kind Kind;
        public double Born, Life;
        public Point P0, P1, P2;           // arc path (quadratic bezier)
        public double Size;                // half wingspan in DIPs
        public double FlapRate, FlapPhase;
        public double WobAmp, WobFreq, WobPhase;
        public double A0, Dir, RMax;       // swirl
        public Vector Out;                 // swoop direction
    }

    class BatLayer : EffectLayer
    {
        const int Frames = 16;
        public readonly List<Bat> Bats = new List<Bat>();
        readonly double W, H;
        readonly Look look;
        readonly StreamGeometry[] wings = new StreamGeometry[Frames];
        Brush body = Frozen(new SolidColorBrush(Color.FromRgb(6, 3, 10)));
        double boost = 1;                  // > 1 when opacity is set above 100 %
        readonly Brush eyeGlow = Frozen(new SolidColorBrush(Color.FromArgb(110, 255, 40, 20)));
        readonly Brush eye = Frozen(new SolidColorBrush(Color.FromRgb(255, 70, 40)));

        public BatLayer(double w, double h, Look look)
        {
            W = w; H = h; this.look = look;
            for (int i = 0; i < Frames; i++) wings[i] = BuildBat(Math.Sin(i * 2 * Math.PI / Frames));
            IsHitTestVisible = false;
            if (look == Look.Sober)
            {
                // soft see-through shadows, as if bats were flying past a lamp
                body = Frozen(new SolidColorBrush(Color.FromArgb(85, 0, 0, 0)));
                Effect = new BlurEffect { Radius = 7 };
            }
        }

        // Opacity up to 100 % fades the whole layer; above that, shadows get darker and sharper
        // and the full swarm's vignette gets deeper.
        public override void SetOpacity(double opacity)
        {
            if (opacity <= 1) { Opacity = opacity; return; }
            boost = opacity;
            if (look == Look.Sober)
            {
                // solid black by 300 %, blur gone by 400 %
                body = Frozen(new SolidColorBrush(Color.FromArgb((byte)Math.Min(255, 85 * opacity), 0, 0, 0)));
                Effect = new BlurEffect { Radius = 7 * (4 - opacity) / 3 };
            }
        }

        // Bat silhouette in unit space (wingspan -1..1). flap in [-1, 1].
        static StreamGeometry BuildBat(double flap)
        {
            var g = new StreamGeometry();
            double f = flap * 0.55;
            double sx = 1 - 0.22 * Math.Max(0, flap);   // wings fold in a bit on the upstroke
            using (var c = g.Open())
            {
                foreach (int k in new[] { 1, -1 })
                {
                    c.BeginFigure(new Point(0, -0.12), true, true);
                    Q(c, 0.35 * k * sx, -0.42 + f * 0.5, 1.0 * k * sx, -0.32 + f);
                    Q(c, 0.9 * k * sx, -0.02 + f * 0.6, 0.78 * k * sx, 0.12 + f * 0.6);
                    Q(c, 0.66 * k * sx, 0.0 + f * 0.4, 0.55 * k * sx, 0.16 + f * 0.4);
                    Q(c, 0.44 * k * sx, 0.04 + f * 0.25, 0.32 * k * sx, 0.2 + f * 0.2);
                    Q(c, 0.2 * k, 0.08, 0, 0.22);
                }
                // ears
                c.BeginFigure(new Point(-0.08, -0.12), true, true);
                c.LineTo(new Point(-0.075, -0.32), true, false);
                c.LineTo(new Point(-0.02, -0.18), true, false);
                c.LineTo(new Point(0.02, -0.18), true, false);
                c.LineTo(new Point(0.075, -0.32), true, false);
                c.LineTo(new Point(0.08, -0.12), true, false);
            }
            g.Freeze();
            return g;
        }

        static void Q(StreamGeometryContext c, double x1, double y1, double x2, double y2)
        {
            c.QuadraticBezierTo(new Point(x1, y1), new Point(x2, y2), true, false);
        }

        protected override void OnRender(DrawingContext dc)
        {
            // spooky dim with a dark vignette while the swarm is out
            double dim = Clamp01(T / 0.35) * (1 - Clamp01((T - (End - 1.0)) / 0.9));
            if (dim > 0.01 && look == Look.Full)
            {
                var vg = new RadialGradientBrush();
                // capped so the middle of the screen never goes fully black
                vg.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Min(170, 70 * dim * boost), 12, 0, 20), 0.0));
                vg.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Min(245, 200 * dim * boost), 5, 0, 10), 1.0));
                dc.DrawRectangle(vg, null, new Rect(0, 0, W, H));
            }

            foreach (var b in Bats)
            {
                double age = T - b.Born;
                if (age < 0 || age > b.Life) continue;
                double u = age / b.Life;

                Point p; double scale = b.Size, rot = 0;
                if (b.Kind == Kind.Arc)
                {
                    double v = 1 - u;
                    p = new Point(v * v * b.P0.X + 2 * v * u * b.P1.X + u * u * b.P2.X,
                                  v * v * b.P0.Y + 2 * v * u * b.P1.Y + u * u * b.P2.Y);
                    var d = 2 * v * (b.P1 - b.P0) + 2 * u * (b.P2 - b.P1);
                    if (d.Length > 0.001)
                    {
                        d.Normalize();
                        var n = new Vector(-d.Y, d.X);
                        p += n * (b.WobAmp * Math.Sin(b.WobFreq * age + b.WobPhase));
                        rot = d.X * 28;
                    }
                }
                else if (b.Kind == Kind.Swirl)
                {
                    double a = b.A0 + b.Dir * u * Math.PI * 3.2;
                    double r = b.RMax * (0.04 + Math.Pow(u, 1.4));
                    p = new Point(W / 2 + r * Math.Cos(a), H / 2 + r * Math.Sin(a) * 0.58);
                    scale = b.Size * (0.5 + 1.1 * u);
                    rot = -Math.Sin(a) * b.Dir * 25;
                }
                else
                {
                    double e = Math.Pow(u, 2.2);
                    p = b.P0 + b.Out * (e * Math.Max(W, H) * 0.9);
                    scale = b.Size * (1 + 22 * e);
                    rot = b.Out.X * 20;
                }

                double ph = b.FlapPhase + age * b.FlapRate;
                int fi = (int)(((ph / (2 * Math.PI)) % 1 + 1) % 1 * Frames) % Frames;

                var m = Matrix.Identity;
                m.Scale(scale, scale);
                m.Rotate(rot);
                m.Translate(p.X, p.Y);
                dc.PushTransform(new MatrixTransform(m));
                dc.DrawGeometry(body, null, wings[fi]);
                dc.DrawEllipse(body, null, new Point(0, 0.02), 0.1, 0.2);
                if (scale > 22 && look == Look.Full)
                {
                    dc.DrawEllipse(eyeGlow, null, new Point(-0.035, -0.08), 0.045, 0.045);
                    dc.DrawEllipse(eyeGlow, null, new Point(0.035, -0.08), 0.045, 0.045);
                    dc.DrawEllipse(eye, null, new Point(-0.035, -0.08), 0.018, 0.018);
                    dc.DrawEllipse(eye, null, new Point(0.035, -0.08), 0.018, 0.018);
                }
                dc.Pop();
            }
        }
    }

    // A snowflake, cherry blossom petal, bubble or firefly.
    class Flake
    {
        public double X0, Y0, Vy, Size, Alpha, Drift;
        public double SwayAmp, SwayFreq, Phase;
        public double WobY, WobYFreq;      // vertical wandering (fireflies)
        public double Spin, SpinRate, Flip, FlipRate;
        public double BlinkRate;           // fireflies
        public double PopAt = double.MaxValue;   // bubbles
        public bool Crystal;
    }

    // Snow (Christmas) or petals (Spring) falling down the screen, pushed around by gusts of wind,
    // or bubbles rising and fireflies wandering (Summer).
    class FallLayer : EffectLayer
    {
        const int Levels = 11;             // pre-made brushes for 0..100 % alpha
        public readonly List<Flake> Flakes = new List<Flake>();
        readonly double W, H;
        readonly FallStyle style;
        readonly bool intense, loop;
        readonly Brush[] dots = new Brush[Levels], petalFill = new Brush[Levels];
        readonly Pen[] crystalPens = new Pen[Levels], crystalShades = new Pen[Levels];
        readonly Brush[] bubbleFill = new Brush[Levels], highlight = new Brush[Levels], glow = new Brush[Levels], core = new Brush[Levels];
        readonly Pen[] bubbleRim = new Pen[Levels], popPens = new Pen[Levels];
        static readonly StreamGeometry crystal = BuildCrystal(), petal = BuildPetal();

        static Pen FrozenPen(Color c, double thickness)
        {
            var p = new Pen(new SolidColorBrush(c), thickness);
            p.Freeze();
            return p;
        }

        static Brush Radial(double opacity, params object[] stops)   // offset, color, offset, color ...
        {
            var b = new RadialGradientBrush();
            for (int i = 0; i < stops.Length; i += 2) b.GradientStops.Add(new GradientStop((Color)stops[i + 1], (double)stops[i]));
            b.Opacity = opacity;
            return Frozen(b);
        }

        public FallLayer(double w, double h, FallStyle style, bool intense, bool loop)
        {
            W = w; H = h; this.style = style; this.intense = intense; this.loop = loop;
            IsHitTestVisible = false;
            for (int i = 0; i < Levels; i++)
            {
                double a = i / (double)(Levels - 1);
                // soap film: clear middle, rainbow sheen and a faint dark edge so bubbles show on white
                bubbleFill[i] = Radial(a, 0.0, Color.FromArgb(0, 255, 255, 255), 0.7, Color.FromArgb(25, 180, 230, 255),
                                       0.86, Color.FromArgb(90, 255, 170, 230), 0.94, Color.FromArgb(120, 150, 240, 255),
                                       1.0, Color.FromArgb(160, 255, 240, 180));
                bubbleRim[i] = FrozenPen(Color.FromArgb((byte)(110 * a), 70, 110, 150), 1);
                highlight[i] = Frozen(new SolidColorBrush(Color.FromArgb((byte)(210 * a), 255, 255, 255)));
                popPens[i] = FrozenPen(Color.FromArgb((byte)(220 * a), 190, 230, 255), 1.5);
                glow[i] = Radial(a, 0.0, Color.FromArgb(150, 215, 255, 90), 1.0, Color.FromArgb(0, 215, 255, 90));
                core[i] = Radial(a, 0.0, Color.FromArgb(255, 255, 255, 235), 0.65, Color.FromArgb(255, 232, 255, 74), 1.0, Color.FromArgb(0, 220, 255, 60));
                // white core with a faint blue-grey rim, so flakes still show over white windows
                var dot = new RadialGradientBrush();
                dot.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0.0));
                dot.GradientStops.Add(new GradientStop(Color.FromArgb(255, 245, 250, 255), 0.45));
                dot.GradientStops.Add(new GradientStop(Color.FromArgb(150, 120, 150, 185), 0.7));
                dot.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 150, 185), 1.0));
                dot.Opacity = a;
                dots[i] = Frozen(dot);
                var pf = new LinearGradientBrush(Color.FromRgb(255, 226, 236), Color.FromRgb(255, 138, 182), 90);
                pf.Opacity = a;
                petalFill[i] = Frozen(pf);
                var pen = new Pen(Frozen(new SolidColorBrush(Color.FromArgb((byte)(255 * a), 245, 250, 255))), 0.09)
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                crystalPens[i] = pen;
                var shade = new Pen(Frozen(new SolidColorBrush(Color.FromArgb((byte)(110 * a), 90, 120, 160))), 0.18)
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                shade.Freeze();
                crystalShades[i] = shade;
            }
        }

        // The calm modes start see-through; above 100 % they get closer to fully white or pink.
        public override void SetOpacity(double opacity)
        {
            Opacity = Math.Min(1, opacity * (intense ? 1 : 0.65));
        }

        // six-armed snow crystal, radius 1
        static StreamGeometry BuildCrystal()
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                for (int k = 0; k < 6; k++)
                {
                    double a = k * Math.PI / 3;
                    var tip = new Point(Math.Cos(a), Math.Sin(a));
                    c.BeginFigure(new Point(0, 0), false, false);
                    c.LineTo(tip, true, false);
                    foreach (double r in new[] { 0.5, 0.75 })
                    {
                        var p = new Point(r * Math.Cos(a), r * Math.Sin(a));
                        double len = r < 0.6 ? 0.32 : 0.2;
                        foreach (int s in new[] { 1, -1 })
                        {
                            double b = a + s * 0.7;
                            c.BeginFigure(p, false, false);
                            c.LineTo(new Point(p.X + len * Math.Cos(b), p.Y + len * Math.Sin(b)), true, false);
                        }
                    }
                }
            }
            g.Freeze();
            return g;
        }

        // cherry blossom petal with the little notch at its tip, length 2
        static StreamGeometry BuildPetal()
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(-0.18, -1), true, true);
                c.LineTo(new Point(0, -0.78), true, false);
                c.LineTo(new Point(0.18, -1), true, false);
                c.BezierTo(new Point(0.75, -0.6), new Point(0.6, 0.5), new Point(0, 1), true, false);
                c.BezierTo(new Point(-0.6, 0.5), new Point(-0.75, -0.6), new Point(-0.18, -1), true, false);
            }
            g.Freeze();
            return g;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double env = loop ? 1 : Clamp01(T / 0.5) * Clamp01((End - T) / 0.8);
            if (env < 0.01) return;

            if (!loop && intense && style == FallStyle.Snow)
            {
                // frost creeping in from the edges
                var frost = new RadialGradientBrush();
                frost.GradientStops.Add(new GradientStop(Color.FromArgb(0, 215, 235, 255), 0.55));
                frost.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(120 * env), 215, 235, 255), 1.0));
                dc.DrawRectangle(frost, null, new Rect(0, 0, W, H));
            }
            if (!loop && intense && style == FallStyle.Bubbles)
            {
                // warm sunshine from the top right corner
                var sun = new RadialGradientBrush { Center = new Point(1, 0), GradientOrigin = new Point(1, 0), RadiusX = 0.9, RadiusY = 1.3 };
                sun.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(110 * env), 255, 214, 120), 0.0));
                sun.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 214, 120), 1.0));
                dc.DrawRectangle(sun, null, new Rect(0, 0, W, H));
            }

            double windBase = style == FallStyle.Petals ? (intense ? 95 : 45)
                            : style == FallStyle.Snow ? (intense ? 75 : 18)
                            : style == FallStyle.Bubbles ? 35 : 0;
            double wind = windBase * (T + (1 - Math.Cos(0.6 * T)));   // gusts: integral of 1 + 0.6 sin(0.6 t)

            foreach (var f in Flakes)
            {
                double y = f.Y0 + f.Vy * T + f.WobY * Math.Sin(f.WobYFreq * T + f.Phase * 1.7);
                if (loop) y = Mod(y + 40, H + 80) - 40;
                else if (y < -60 || y > H + 60) continue;
                double x = f.X0 + wind * f.Drift + f.SwayAmp * Math.Sin(f.SwayFreq * T + f.Phase);
                x = Mod(x + 40, W + 80) - 40;

                double a = f.Alpha * env;
                if (style == FallStyle.Fireflies)
                    a *= 0.15 + 0.85 * Math.Pow(Math.Max(0, Math.Sin(f.BlinkRate * T + f.Phase)), 2);
                if (T > f.PopAt)
                {
                    // a bubble that popped: a quick ring, then gone
                    double age = T - f.PopAt;
                    if (age > 0.2) continue;
                    int pi = (int)(a * (1 - age / 0.2) * (Levels - 1) + 0.5);
                    double r = f.Size * (1 + age * 3);
                    if (pi > 0) dc.DrawEllipse(null, popPens[pi], new Point(x, y), r, r);
                    continue;
                }
                int ai = (int)(a * (Levels - 1) + 0.5);
                if (ai <= 0) continue;

                if (style == FallStyle.Bubbles)
                {
                    double wob = 0.05 * Math.Sin(f.SwayFreq * 3 * T + f.Phase);
                    dc.DrawEllipse(bubbleFill[ai], bubbleRim[ai], new Point(x, y), f.Size * (1 + wob), f.Size * (1 - wob));
                    dc.DrawEllipse(highlight[ai], null, new Point(x - f.Size * 0.35, y - f.Size * 0.4), f.Size * 0.22, f.Size * 0.14);
                }
                else if (style == FallStyle.Fireflies)
                {
                    dc.DrawEllipse(glow[ai], null, new Point(x, y), f.Size * 4, f.Size * 4);
                    dc.DrawEllipse(core[ai], null, new Point(x, y), f.Size, f.Size);
                }
                else if (style == FallStyle.Petals)
                {
                    var m = Matrix.Identity;
                    m.Scale(f.Size * Math.Max(0.15, Math.Abs(Math.Cos(f.Flip + f.FlipRate * T))), f.Size);
                    m.Rotate((f.Spin + f.SpinRate * T) * 180 / Math.PI);
                    m.Translate(x, y);
                    dc.PushTransform(new MatrixTransform(m));
                    dc.DrawGeometry(petalFill[ai], null, petal);
                    dc.Pop();
                }
                else if (f.Crystal)
                {
                    var m = Matrix.Identity;
                    m.Scale(f.Size, f.Size);
                    m.Rotate((f.Spin + f.SpinRate * T) * 180 / Math.PI);
                    m.Translate(x, y);
                    dc.PushTransform(new MatrixTransform(m));
                    dc.DrawGeometry(null, crystalShades[ai], crystal);
                    dc.DrawGeometry(null, crystalPens[ai], crystal);
                    dc.Pop();
                    dc.DrawEllipse(dots[ai], null, new Point(x, y), f.Size * 0.3, f.Size * 0.3);
                }
                else
                {
                    dc.DrawEllipse(dots[ai], null, new Point(x, y), f.Size, f.Size);
                }
            }
        }
    }

    // ---------------- settings ----------------

    class Settings
    {
        public Theme Theme = Theme.Halloween;
        public bool Sober, Sound = true, OnLogon;
        public double Amount = 1, Duration = 5, Delay = 0;   // amount is a multiplier, the others are seconds
        public double Opacity = 1;                           // 0.1 .. 4

        public const double MinDuration = 3, MaxDuration = 15, MinAmount = 0.25, MaxAmount = 3, MaxDelay = 10, MinOpacity = 0.1, MaxOpacity = 4;

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SeasonUnlock"); }
        }
        static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var kv = line.Split('=');
                    if (kv.Length != 2) continue;
                    string val = kv[1].Trim();
                    bool v = val == "1";
                    double d;
                    bool isNum = double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
                    switch (kv[0].Trim())
                    {
                        case "theme": s.Theme = ThemeInfo.Parse(val, Theme.Halloween); break;
                        case "sober": s.Sober = v; break;
                        case "sound": s.Sound = v; break;
                        case "onlogon": s.OnLogon = v; break;
                        case "amount": if (isNum) s.Amount = Clamp(d, MinAmount, MaxAmount); break;
                        case "duration": if (isNum) s.Duration = Clamp(d, MinDuration, MaxDuration); break;
                        case "delay": if (isNum) s.Delay = Clamp(d, 0, MaxDelay); break;
                        case "opacity": if (isNum) s.Opacity = Clamp(d, MinOpacity, MaxOpacity); break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(FilePath, new[] {
                "theme=" + ThemeInfo.Of(Theme).Id,
                "sober=" + (Sober ? 1 : 0), "sound=" + (Sound ? 1 : 0), "onlogon=" + (OnLogon ? 1 : 0),
                "amount=" + Num(Amount), "duration=" + Num(Duration), "delay=" + Num(Delay), "opacity=" + Num(Opacity) });
        }

        public static string Num(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }
    }

    // ---------------- installer ----------------

    static class Installer
    {
        const string TaskName = "SeasonUnlock";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SeasonUnlock";
        const int TASK_CREATE_OR_UPDATE = 6, TASK_LOGON_INTERACTIVE_TOKEN = 3;

        public static string Self { get { return Process.GetCurrentProcess().MainModule.FileName; } }
        public static string DefaultDir
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "SeasonUnlock"); }
        }
        static string StartMenuLink
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Season Unlock.lnk"); }
        }
        static string DesktopLink
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Season Unlock.lnk"); }
        }

        public static bool Same(string a, string b)
        {
            return a != null && b != null &&
                   string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }

        static object Call(object o, string method, params object[] args)
        {
            try { return o.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, o, args); }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
        }

        static object Get(object o, string prop, params object[] args)
        {
            try { return o.GetType().InvokeMember(prop, BindingFlags.GetProperty, null, o, args); }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
        }

        static object RootFolder()
        {
            object service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            Call(service, "Connect");
            return Call(service, "GetFolder", "\\");
        }

        // The exe the unlock task runs, or null when there is no task.
        public static string TaskTarget()
        {
            try
            {
                object task = Call(RootFolder(), "GetTask", TaskName);
                object actions = Get(Get(task, "Definition"), "Actions");
                return (string)Get(Get(actions, "Item", 1), "Path");
            }
            catch { return null; }
        }

        public static string InstalledExe()
        {
            string t = TaskTarget();
            return t != null && File.Exists(t) ? t : null;
        }

        // True when this exe is a newer build than the installed one.
        public static bool CanUpdate(string installed)
        {
            return installed != null && !Same(Self, installed) &&
                   File.GetLastWriteTimeUtc(Self) > File.GetLastWriteTimeUtc(installed);
        }

        static void RegisterTask(string exe, bool onLogon)
        {
            Call(RootFolder(), "RegisterTask", TaskName, TaskXml(exe, onLogon), TASK_CREATE_OR_UPDATE,
                 null, null, TASK_LOGON_INTERACTIVE_TOKEN, null);
        }

        // Returns null on success, otherwise a message to show.
        public static string Install(Settings s, string dir, bool startMenu, bool desktop)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dir)) return "Choose a folder to install Season Unlock in.";
                Directory.CreateDirectory(dir);
                string exe = System.IO.Path.Combine(dir, "SeasonUnlock.exe");
                if (!Same(Self, exe))
                {
                    try { File.Copy(Self, exe, true); }
                    catch (IOException) { return "Season Unlock is busy in that folder right now. Close it there and try again."; }
                }
                s.Save();
                RegisterTask(exe, s.OnLogon);
                if (startMenu) Shortcut(StartMenuLink, exe);
                if (desktop) Shortcut(DesktopLink, exe);
                using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                {
                    k.SetValue("DisplayName", "Season Unlock");
                    k.SetValue("DisplayIcon", exe);
                    k.SetValue("DisplayVersion", "1.2");
                    k.SetValue("InstallLocation", dir);
                    k.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024) + 1, RegistryValueKind.DWord);
                }
                return null;
            }
            catch (Exception ex) { return "Install failed: " + ex.Message; }
        }

        // Saves settings for an existing install, updating the installed exe when this one is newer.
        public static string Save(Settings s)
        {
            try
            {
                string exe = InstalledExe();
                if (exe == null) return "Season Unlock isn't installed anymore. Install it again.";
                if (CanUpdate(exe))
                {
                    try { File.Copy(Self, exe, true); }
                    catch (IOException) { return "The installed Season Unlock is busy right now. Wait a few seconds and try again."; }
                }
                s.Save();
                RegisterTask(exe, s.OnLogon);
                return null;
            }
            catch (Exception ex) { return "Couldn't save: " + ex.Message; }
        }

        // Removes the task, shortcuts, installed-apps entry and settings. Returns the folder that
        // still holds the program file, which the user can delete.
        public static string Uninstall()
        {
            string exe = TaskTarget();
            try { Call(RootFolder(), "DeleteTask", TaskName, 0); } catch { }
            try { File.Delete(StartMenuLink); } catch { }
            try { File.Delete(DesktopLink); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            try { Directory.Delete(Settings.Dir, true); } catch { }
            return exe == null ? null : System.IO.Path.GetDirectoryName(exe);
        }

        static void Shortcut(string path, string exe)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            object lnk = Call(shell, "CreateShortcut", path);
            var lt = lnk.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { exe });
            lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { System.IO.Path.GetDirectoryName(exe) });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "Season Unlock settings" });
            Call(lnk, "Save");
        }

        static string TaskXml(string exePath, bool onLogon)
        {
            string user = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
            string exe = SecurityElement.Escape(exePath);
            var sb = new StringBuilder();
            sb.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\n");
            sb.Append("<RegistrationInfo><Description>Seasonal effects when you unlock Windows</Description></RegistrationInfo>\n");
            sb.Append("<Triggers>\n");
            sb.Append("<SessionStateChangeTrigger><Enabled>true</Enabled><StateChange>SessionUnlock</StateChange><UserId>" + user + "</UserId></SessionStateChangeTrigger>\n");
            if (onLogon) sb.Append("<LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId></LogonTrigger>\n");
            sb.Append("</Triggers>\n");
            sb.Append("<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\n");
            sb.Append("<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>");
            sb.Append("<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT1M</ExecutionTimeLimit><Priority>4</Priority></Settings>\n");
            sb.Append("<Actions Context=\"Author\"><Exec><Command>" + exe + "</Command><Arguments>--play</Arguments></Exec></Actions>\n");
            sb.Append("</Task>\n");
            return sb.ToString();
        }
    }

    // ---------------- program ----------------

    static class Program
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

        static readonly Random R = new Random();
        static double Rand(double a, double b) { return a + R.NextDouble() * (b - a); }
        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

        static string ArgText(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static double ArgNum(string[] args, string name, double fallback)
        {
            double v;
            string t = ArgText(args, name);
            if (t != null && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return fallback;
        }

        [STAThread]
        static int Main(string[] args)
        {
            Func<string, bool> has = a => Array.IndexOf(args, a) >= 0;
            if (has("--play")) { Play(args, has); return 0; }
            if (has("--install"))
            {
                string err = Installer.Install(Settings.Load(), ArgText(args, "--to") ?? Installer.DefaultDir, true, false);
                return err == null ? 0 : 1;
            }
            if (has("--uninstall"))
            {
                if (MessageBox.Show("Uninstall Season Unlock? The effects will stop playing when you unlock.", "Season Unlock",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 1;
                string dir = Installer.Uninstall();
                MessageBox.Show(UninstalledMessage(dir), "Season Unlock", MessageBoxButton.OK, MessageBoxImage.Information);
                if (dir != null && Directory.Exists(dir)) try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
                return 0;
            }
            RunGui();
            return 0;
        }

        static string UninstalledMessage(string dir)
        {
            return "Season Unlock is uninstalled." + (dir == null ? "" :
                " Its program file is still in " + dir + ". Delete that folder if you don't want to keep it.");
        }

        // ---------------- overlay ----------------

        static void Play(string[] args, Func<string, bool> has)
        {
            bool created;
            var mutex = new Mutex(true, "SeasonUnlockOverlay", out created);
            if (!created) return;

            var s = Settings.Load();
            Theme theme = ThemeInfo.Parse(ArgText(args, "--theme"), s.Theme);
            bool sober = has("--sober") || (!has("--full") && s.Sober);
            bool mute = sober || has("--mute") || (!has("--sound") && !s.Sound);
            double amount = Settings.Clamp(ArgNum(args, "--amount", s.Amount), Settings.MinAmount, Settings.MaxAmount);
            double duration = Settings.Clamp(ArgNum(args, "--duration", s.Duration), Settings.MinDuration, Settings.MaxDuration);
            double opacity = Settings.Clamp(ArgNum(args, "--opacity", s.Opacity), Settings.MinOpacity, Settings.MaxOpacity);
            if (!has("--nodelay") && s.Delay > 0) Thread.Sleep(TimeSpan.FromSeconds(s.Delay));

            double L = SystemParameters.VirtualScreenLeft, Tp = SystemParameters.VirtualScreenTop;
            double W = SystemParameters.VirtualScreenWidth, H = SystemParameters.VirtualScreenHeight;

            EffectLayer layer;
            if (theme == Theme.Halloween)
            {
                var bats = new BatLayer(W, H, sober ? Look.Sober : Look.Full);
                if (sober) BuildShadows(bats.Bats, W, H, amount, duration); else BuildSwarm(bats.Bats, W, H, amount, duration);
                bats.End = 0;
                foreach (var b in bats.Bats) bats.End = Math.Max(bats.End, b.Born + b.Life);
                layer = bats;
            }
            else
            {
                var style = ThemeInfo.StyleFor(theme, !sober);
                var fall = new FallLayer(W, H, style, !sober, false) { End = duration };
                BuildFall(fall.Flakes, W, H, style, !sober, amount, duration, false);
                layer = fall;
            }
            layer.SetOpacity(opacity);

            var win = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                Topmost = true, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
                Left = L, Top = Tp, Width = W, Height = H, Content = layer, Focusable = false
            };
            win.SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(win).Handle;
                SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            };

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var clock = Stopwatch.StartNew();
            SoundPlayer player = null;
            win.ContentRendered += delegate
            {
                if (mute) return;
                try
                {
                    double[] wave = theme == Theme.Halloween ? MakeFlutter(layer.End)
                                  : theme == Theme.Christmas ? MakeBells(layer.End)
                                  : theme == Theme.Spring ? MakeChimes(layer.End) : MakePops(layer.End);
                    player = new SoundPlayer(new MemoryStream(ToWav(wave)));
                    player.Play();
                }
                catch { }
            };
            CompositionTarget.Rendering += delegate
            {
                layer.T = clock.Elapsed.TotalSeconds;
                layer.InvalidateVisual();
                if (layer.T > layer.End + 0.1) app.Shutdown();
            };
            app.Run(win);
            GC.KeepAlive(mutex);
            GC.KeepAlive(player);
        }

        // Spawn times are stretched to fill the chosen duration; flight speed stays the same.
        static double SpawnScale(bool sober, double duration)
        {
            return Math.Max(0.25, sober ? (duration - 2.7) / 2.2 : (duration - 2.2) / 2.6);
        }

        static int Count(int baseCount, double amount, double k) { return (int)Math.Round(baseCount * amount * k); }

        // Falling and rising things stream for the whole duration, so longer runs need more of them.
        // Fireflies just hang around, so their number doesn't depend on the duration.
        static int FallCount(FallStyle style, bool intense, double amount, double duration)
        {
            int b = style == FallStyle.Snow ? (intense ? 420 : 110)
                  : style == FallStyle.Petals ? (intense ? 320 : 55)
                  : style == FallStyle.Bubbles ? 90 : 45;
            return Math.Max(1, Count(b, amount, style == FallStyle.Fireflies ? 1 : (duration + 2) / 7));
        }

        public static int EffectCount(Theme theme, bool sober, double amount, double duration)
        {
            if (theme != Theme.Halloween)
                return FallCount(ThemeInfo.StyleFor(theme, !sober), !sober, amount, duration);
            double k = SpawnScale(sober, duration);
            if (sober) return Math.Max(1, Count(28, amount, k));
            return Math.Max(1, Count(110, amount, k)) + Count(80, amount, k) + Count(60, amount, k) + Count(9, amount, k);
        }

        static void BuildSwarm(List<Bat> bats, double W, double H, double amount, double duration)
        {
            double k = SpawnScale(false, duration);
            // Wave 1: eruption from the taskbar, sweeping up and out
            for (int i = 0, n = Math.Max(1, Count(110, amount, k)); i < n; i++)
            {
                double x0 = Rand(-0.1, 1.1) * W;
                double side = R.NextDouble();
                Point end = side < 0.6 ? new Point(Rand(-0.2, 1.2) * W, -120)
                          : side < 0.8 ? new Point(-150, Rand(0, 0.6) * H)
                                       : new Point(W + 150, Rand(0, 0.6) * H);
                bats.Add(new Bat
                {
                    Kind = Kind.Arc, Born = Math.Pow(R.NextDouble(), 1.5) * 1.6 * k, Life = Rand(1.1, 2.0),
                    P0 = new Point(x0, H + 80), P1 = new Point(Rand(0, 1) * W, Rand(0.2, 0.8) * H), P2 = end,
                    Size = Rand(10, 34), FlapRate = Rand(24, 36), FlapPhase = Rand(0, 6.3),
                    WobAmp = Rand(5, 30), WobFreq = Rand(4, 9), WobPhase = Rand(0, 6.3)
                });
            }
            // Wave 2: streams crossing the screen side to side
            for (int i = 0, n = Count(80, amount, k); i < n; i++)
            {
                bool ltr = R.NextDouble() < 0.5;
                double y = Rand(0.05, 0.9) * H;
                bats.Add(new Bat
                {
                    Kind = Kind.Arc, Born = Rand(0.5, 2.6) * k, Life = Rand(1.0, 1.8),
                    P0 = new Point(ltr ? -120 : W + 120, y),
                    P1 = new Point(W / 2, y + Rand(-0.35, 0.35) * H),
                    P2 = new Point(ltr ? W + 120 : -120, y + Rand(-0.3, 0.3) * H),
                    Size = Rand(8, 30), FlapRate = Rand(24, 38), FlapPhase = Rand(0, 6.3),
                    WobAmp = Rand(8, 40), WobFreq = Rand(3, 8), WobPhase = Rand(0, 6.3)
                });
            }
            // Wave 3: a vortex that spins out of the middle of the screen
            for (int i = 0, n = Count(60, amount, k); i < n; i++)
            {
                bats.Add(new Bat
                {
                    Kind = Kind.Swirl, Born = Rand(1.0, 2.2) * k, Life = Rand(1.4, 2.0),
                    A0 = Rand(0, 6.3), Dir = 1, RMax = Rand(0.55, 0.9) * Math.Max(W, H),
                    Size = Rand(12, 28), FlapRate = Rand(26, 36), FlapPhase = Rand(0, 6.3)
                });
            }
            bats.Sort((a, b) => a.Size.CompareTo(b.Size));
            // Big ones that dive straight at you, drawn on top
            for (int i = 0, n = Count(9, amount, k); i < n; i++)
            {
                var start = new Point(Rand(0.25, 0.75) * W, Rand(0.25, 0.7) * H);
                var dir = start - new Point(W / 2, H / 2) + new Vector(Rand(-80, 80), Rand(-80, 80));
                if (dir.Length < 1) dir = new Vector(1, 0);
                dir.Normalize();
                bats.Add(new Bat
                {
                    Kind = Kind.Swoop, Born = Rand(0.9, 3.2) * k, Life = Rand(1.0, 1.3),
                    P0 = start, Out = dir, Size = Rand(14, 20), FlapRate = Rand(18, 24), FlapPhase = Rand(0, 6.3)
                });
            }
        }

        // Sober mode: a calm flight of soft bat shadows drifting across, no swarm, eyes or sound
        static void BuildShadows(List<Bat> bats, double W, double H, double amount, double duration)
        {
            double k = SpawnScale(true, duration);
            for (int i = 0, n = Math.Max(1, Count(28, amount, k)); i < n; i++)
            {
                bool ltr = R.NextDouble() < 0.65;
                double y = Rand(0.1, 0.85) * H;
                bats.Add(new Bat
                {
                    Kind = Kind.Arc, Born = Rand(0, 2.2) * k, Life = Rand(2.0, 2.6),
                    P0 = new Point(ltr ? -200 : W + 200, y),
                    P1 = new Point(W / 2, y + Rand(-0.25, 0.25) * H),
                    P2 = new Point(ltr ? W + 200 : -200, y + Rand(-0.3, 0.1) * H),
                    Size = Rand(25, 70), FlapRate = Rand(14, 20), FlapPhase = Rand(0, 6.3),
                    WobAmp = Rand(10, 30), WobFreq = Rand(2, 4), WobPhase = Rand(0, 6.3)
                });
            }
            bats.Sort((a, b) => a.Size.CompareTo(b.Size));
        }

        // Snow or petals: each one starts somewhere above (or on) the screen so the fall is a steady
        // stream for the whole duration. Nearer ones are bigger, faster and brighter.
        static void BuildFall(List<Flake> flakes, double W, double H, FallStyle style, bool intense,
                              double amount, double duration, bool loop, int fixedCount = 0)
        {
            int n = fixedCount > 0 ? fixedCount : FallCount(style, intense, amount, duration);
            for (int i = 0; i < n; i++)
            {
                double depth = R.NextDouble();
                var f = new Flake
                {
                    X0 = Rand(-0.1, 1.1) * W, Drift = 0.5 + depth,
                    SwayFreq = Rand(0.6, 1.6), Phase = Rand(0, 6.3),
                    Spin = Rand(0, 6.3), Flip = Rand(0, 6.3)
                };
                if (style == FallStyle.Bubbles)
                {
                    // rise from below the screen; nearly half of them pop on the way up
                    f.Size = Lerp(10, 38, Math.Pow(depth, 1.3)) * (loop ? 0.4 : 1);
                    f.Vy = -Lerp(40, 120, depth) * Rand(0.85, 1.15) * (loop ? 0.35 : 1);
                    f.SwayAmp = Rand(10, 40);
                    f.SwayFreq = Rand(0.4, 1.0);
                    f.Alpha = 0.7 + 0.3 * depth;
                    if (!loop && R.NextDouble() < 0.45) f.PopAt = Rand(0.8, Math.Max(1, duration - 0.3));
                    f.Y0 = loop ? Rand(0, H) : Rand(H * 0.6, H - f.Vy * duration * 0.95 + 40);
                    flakes.Add(f);
                    continue;
                }
                if (style == FallStyle.Fireflies)
                {
                    // hover in place, wandering in slow loops and blinking
                    f.X0 = Rand(0, 1) * W;
                    f.Y0 = Rand(0.1, 0.95) * H;
                    f.Size = Lerp(2.4, 4.5, depth);
                    f.Vy = Rand(-12, 6);
                    f.SwayAmp = Rand(20, 70) * (loop ? 0.4 : 1);
                    f.SwayFreq = Rand(0.2, 0.6);
                    f.WobY = Rand(15, 50) * (loop ? 0.3 : 1);
                    f.WobYFreq = Rand(0.2, 0.6);
                    f.BlinkRate = Rand(1.2, 3);
                    f.Alpha = 0.8 + 0.2 * depth;
                    flakes.Add(f);
                    continue;
                }
                if (style == FallStyle.Petals)
                {
                    f.Size = Lerp(5, 12, depth) * (loop ? 0.6 : 1);
                    f.Vy = Lerp(55, 150, depth) * (intense ? 1.2 : 0.8) * Rand(0.85, 1.15);
                    f.SwayAmp = Rand(20, 60);
                    f.SpinRate = Rand(1, 3) * (R.NextDouble() < 0.5 ? -1 : 1);
                    f.FlipRate = Rand(1.5, 4);
                    f.Alpha = 0.75 + 0.25 * depth;
                }
                else
                {
                    f.Crystal = intense && !loop && R.NextDouble() < 0.1;
                    if (f.Crystal)
                    {
                        f.Size = Rand(9, 18);
                        f.Vy = Rand(110, 200);
                        f.Alpha = 0.9;
                    }
                    else
                    {
                        double d15 = Math.Pow(depth, 1.5);
                        f.Size = (intense ? Lerp(1.5, 7, d15) : Lerp(1.2, 4.5, d15)) * (loop ? 0.6 : 1);
                        f.Vy = (intense ? Lerp(90, 320, depth) : Lerp(45, 130, depth)) * Rand(0.85, 1.15);
                        f.Alpha = 0.35 + 0.6 * depth;
                    }
                    f.SwayAmp = Rand(8, 30);
                    f.SpinRate = Rand(0.3, 1.2) * (R.NextDouble() < 0.5 ? -1 : 1);
                }
                if (loop) f.Vy *= 0.35;
                f.Y0 = loop ? Rand(0, H) : Rand(-f.Vy * duration * 0.95 - 40, H * 0.3);
                flakes.Add(f);
            }
            flakes.Sort((a, b) => a.Size.CompareTo(b.Size));
        }

        // ---------------- sound (synthesized, so there are no sound files to ship) ----------------

        static double[] MakeFlutter(double length)
        {
            const int rate = 22050;
            int n = (int)(rate * length);
            var s = new double[n];
            double lp1 = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double env = Math.Min(1, t / 0.4) * Math.Max(0, Math.Min(1, (length - 0.2 - t) / 1.2));
                double nz = R.NextDouble() * 2 - 1;
                lp1 += (nz - lp1) * 0.45; lp2 += (lp1 - lp2) * 0.08;
                double band = lp1 - lp2;
                double fl = Math.Pow(0.5 + 0.5 * Math.Sin(2 * Math.PI * 15 * t + 2 * Math.Sin(2 * Math.PI * 1.3 * t)), 3)
                          + Math.Pow(0.5 + 0.5 * Math.Sin(2 * Math.PI * 21 * t + 1.7), 3);
                s[i] = band * fl * env * 0.9;
            }
            for (int c = 0, chirps = (int)(12 * length); c < chirps; c++)
            {
                int start = (int)(Rand(0.1, Math.Max(0.2, length - 0.8)) * rate), len = (int)(0.04 * rate);
                double f0 = Rand(6000, 9000), f1 = Rand(2500, 3500), ph = 0, amp = Rand(0.05, 0.14);
                for (int j = 0; j < len && start + j < n; j++)
                {
                    double k = (double)j / len;
                    ph += 2 * Math.PI * (f0 + (f1 - f0) * k) / rate;
                    s[start + j] += Math.Sin(ph) * amp * Math.Sin(Math.PI * k);
                }
            }
            return s;
        }

        // soft wind underneath, used by the snow and petal sounds
        static double[] Wind(double length, double level)
        {
            const int rate = 22050;
            int n = (int)(rate * length);
            var s = new double[n];
            double lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double env = Math.Min(1, t / 0.8) * Math.Max(0, Math.Min(1, (length - 0.2 - t) / 1.2));
                lp += ((R.NextDouble() * 2 - 1) - lp) * 0.03;
                s[i] = lp * level * env * (0.6 + 0.4 * Math.Sin(2 * Math.PI * 0.35 * t));
            }
            return s;
        }

        static double[] MakeBells(double length)
        {
            const int rate = 22050;
            var s = Wind(length, 2.2);
            int n = s.Length;
            // sleigh bells: shakes of small metallic jingles, a couple of times a second
            for (double shake = 0.2; shake < length - 0.8; shake += Rand(0.35, 0.55))
            {
                for (int j = 0, jingles = R.Next(4, 8); j < jingles; j++)
                {
                    int start = (int)((shake + Rand(0, 0.12)) * rate);
                    double f0 = Rand(2300, 3100), amp = Rand(0.08, 0.16);
                    for (int i = 0; i < (int)(0.25 * rate) && start + i < n; i++)
                    {
                        double t = (double)i / rate, d = Math.Exp(-t / 0.06);
                        s[start + i] += amp * d * (Math.Sin(2 * Math.PI * f0 * t) + 0.6 * Math.Sin(2 * Math.PI * f0 * 1.47 * t)
                                                 + 0.4 * Math.Sin(2 * Math.PI * f0 * 2.09 * t) + 0.25 * Math.Sin(2 * Math.PI * f0 * 2.76 * t));
                    }
                }
            }
            return s;
        }

        static double[] MakeChimes(double length)
        {
            const int rate = 22050;
            var s = Wind(length, 1.8);
            int n = s.Length;
            double[] notes = { 523.3, 587.3, 659.3, 784.0, 880.0, 1046.5, 1174.7 };
            for (double at = 0.15; at < length - 1.0; at += Rand(0.3, 0.8))
            {
                double f = notes[R.Next(notes.Length)], amp = Rand(0.12, 0.22);
                int start = (int)(at * rate);
                for (int i = 0; i < (int)(1.8 * rate) && start + i < n; i++)
                {
                    double t = (double)i / rate, d = Math.Exp(-t / 0.6);
                    s[start + i] += amp * d * (Math.Sin(2 * Math.PI * f * t) + 0.3 * Math.Sin(2 * Math.PI * f * 2.76 * t));
                }
            }
            return s;
        }

        static double[] MakePops(double length)
        {
            const int rate = 22050;
            var s = Wind(length, 1.2);
            int n = s.Length;
            // soft bubble pops: quick blips that drop in pitch
            for (double at = 0.3; at < length - 0.5; at += Rand(0.08, 0.35))
            {
                double f0 = Rand(700, 1300), amp = Rand(0.1, 0.25), ph = 0;
                int start = (int)(at * rate), len = (int)(0.045 * rate);
                for (int i = 0; i < len && start + i < n; i++)
                {
                    double k = (double)i / len;
                    ph += 2 * Math.PI * f0 * (1 - 0.6 * k) / rate;
                    s[start + i] += amp * Math.Sin(ph) * Math.Sin(Math.PI * k) * (1 - k);
                }
            }
            return s;
        }

        static byte[] ToWav(double[] s)
        {
            const int rate = 22050;
            int n = s.Length;
            double peak = 0.0001;
            foreach (var v in s) peak = Math.Max(peak, Math.Abs(v));

            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' }); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
            foreach (var v in s) w.Write((short)(v / peak * 0.6 * short.MaxValue));
            w.Flush();
            return ms.ToArray();
        }

        // ---------------- settings / installer window ----------------

        const string Xaml = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Title='Season Unlock' Width='480' SizeToContent='Height' ResizeMode='CanMinimize'
        WindowStartupLocation='CenterScreen' Background='{DynamicResource Bg}' Foreground='{DynamicResource Text}'
        FontFamily='Segoe UI' FontSize='13' UseLayoutRounding='True'>
  <Window.Resources>
    <Style x:Key='Label' TargetType='TextBlock'>
      <Setter Property='FontSize' Value='11'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Foreground' Value='{DynamicResource LabelText}'/>
      <Setter Property='Margin' Value='0,0,0,8'/>
    </Style>
    <Style x:Key='Card' TargetType='RadioButton'>
      <Setter Property='Foreground' Value='{DynamicResource Text}'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='RadioButton'>
          <Border x:Name='b' Background='{DynamicResource Surface}' BorderBrush='{DynamicResource Line}' BorderThickness='1.5' CornerRadius='10' Padding='{TemplateBinding Padding}'>
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource LineHover}'/></Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Accent}'/>
              <Setter TargetName='b' Property='Background' Value='{DynamicResource Checked}'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Focus}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='Toggle' TargetType='CheckBox'>
      <Setter Property='Foreground' Value='{DynamicResource Text}'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition/></Grid.ColumnDefinitions>
            <Border x:Name='track' Width='38' Height='22' CornerRadius='11' Background='{DynamicResource Line}' BorderBrush='{DynamicResource Focus}' BorderThickness='0'>
              <Ellipse x:Name='thumb' Width='16' Height='16' Fill='{DynamicResource Muted}' HorizontalAlignment='Left' Margin='3,0,0,0'/>
            </Border>
            <ContentPresenter Grid.Column='1' Margin='12,0,0,0' VerticalAlignment='Center'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='track' Property='Background' Value='{DynamicResource Accent}'/>
              <Setter TargetName='thumb' Property='HorizontalAlignment' Value='Right'/>
              <Setter TargetName='thumb' Property='Margin' Value='0,0,3,0'/>
              <Setter TargetName='thumb' Property='Fill' Value='{DynamicResource OnAccent}'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='track' Property='BorderThickness' Value='1.5'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='RailFill' TargetType='RepeatButton'>
      <Setter Property='Focusable' Value='False'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='RepeatButton'>
          <Border Background='Transparent'><Border Height='4' CornerRadius='2' Background='{DynamicResource Accent}'/></Border>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='RailEmpty' TargetType='RepeatButton'>
      <Setter Property='Focusable' Value='False'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='Range' TargetType='Slider'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
      <Setter Property='IsMoveToPointEnabled' Value='True'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='Slider'>
          <Grid Height='22' Background='Transparent'>
            <Border x:Name='rail' Height='4' CornerRadius='2' Background='{DynamicResource Line}' VerticalAlignment='Center'/>
            <Track x:Name='PART_Track'>
              <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Style='{StaticResource RailFill}'/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Style='{StaticResource RailEmpty}'/></Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Ellipse x:Name='knob' Width='16' Height='16' Fill='{DynamicResource Focus}' Stroke='{DynamicResource Bg}' StrokeThickness='2'/>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='knob' Property='Fill' Value='{DynamicResource Text}'/></Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='rail' Property='Background' Value='{DynamicResource LineHover}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='Value' TargetType='TextBlock'>
      <Setter Property='Foreground' Value='{DynamicResource Focus}'/>
      <Setter Property='TextAlignment' Value='Right'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
    </Style>
    <Style x:Key='Field' TargetType='TextBox'>
      <Setter Property='Background' Value='{DynamicResource Surface}'/>
      <Setter Property='Foreground' Value='{DynamicResource Text}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Line}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='Padding' Value='8,7'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8'>
            <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/>
          </Border>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='Primary' TargetType='Button'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{DynamicResource Accent}' CornerRadius='8' Padding='22,9' MinWidth='110' BorderBrush='{DynamicResource Text}' BorderThickness='0'>
            <ContentPresenter HorizontalAlignment='Center' TextElement.Foreground='{DynamicResource OnAccent}' TextElement.FontWeight='SemiBold'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource AccentHover}'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource AccentPressed}'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderThickness' Value='2'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='Ghost' TargetType='Button'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='Transparent' CornerRadius='8' Padding='18,8' BorderBrush='{DynamicResource Line}' BorderThickness='1'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' TextElement.Foreground='{DynamicResource Text}'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Surface}'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Focus}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='Link' TargetType='Button'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
      <Setter Property='Foreground' Value='{DynamicResource LabelText}'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border Background='Transparent' Padding='0,9'>
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='{DynamicResource Accent}'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='Foreground' Value='{DynamicResource Focus}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
  </Window.Resources>

  <StackPanel>
    <Grid Height='128' ClipToBounds='True'>
      <Grid x:Name='Scene'/>
      <StackPanel VerticalAlignment='Bottom' Margin='24,0,24,16'>
        <TextBlock x:Name='TitleText' Text='Season Unlock' FontFamily='Segoe UI Black' FontSize='28' Foreground='{DynamicResource Accent}'/>
        <TextBlock x:Name='Subtitle' Foreground='{DynamicResource Muted}' Margin='0,2,0,0'/>
      </StackPanel>
    </Grid>

    <StackPanel Margin='24,18,24,20'>
      <TextBlock Text='THEME' Style='{StaticResource Label}'/>
      <UniformGrid Columns='4'>
        <RadioButton x:Name='ThemeHalloween' GroupName='theme' Style='{StaticResource Card}' Padding='4,9' Margin='0,0,3,0'>
          <StackPanel Orientation='Horizontal' HorizontalAlignment='Center'>
            <Ellipse Width='9' Height='9' Fill='#FF7A00' Margin='0,0,6,0' VerticalAlignment='Center'/>
            <TextBlock Text='Halloween' FontWeight='SemiBold'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='ThemeChristmas' GroupName='theme' Style='{StaticResource Card}' Padding='4,9' Margin='3,0,3,0'>
          <StackPanel Orientation='Horizontal' HorizontalAlignment='Center'>
            <Ellipse Width='9' Height='9' Fill='#E5383B' Margin='0,0,6,0' VerticalAlignment='Center'/>
            <TextBlock Text='Christmas' FontWeight='SemiBold'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='ThemeSpring' GroupName='theme' Style='{StaticResource Card}' Padding='4,9' Margin='3,0,3,0'>
          <StackPanel Orientation='Horizontal' HorizontalAlignment='Center'>
            <Ellipse Width='9' Height='9' Fill='#FF7EB3' Margin='0,0,6,0' VerticalAlignment='Center'/>
            <TextBlock Text='Spring' FontWeight='SemiBold'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='ThemeSummer' GroupName='theme' Style='{StaticResource Card}' Padding='4,9' Margin='3,0,0,0'>
          <StackPanel Orientation='Horizontal' HorizontalAlignment='Center'>
            <Ellipse Width='9' Height='9' Fill='#FFB703' Margin='0,0,6,0' VerticalAlignment='Center'/>
            <TextBlock Text='Summer' FontWeight='SemiBold'/>
          </StackPanel>
        </RadioButton>
      </UniformGrid>

      <TextBlock Text='ANIMATION' Style='{StaticResource Label}' Margin='0,20,0,8'/>
      <UniformGrid Columns='2'>
        <RadioButton x:Name='ModeFull' GroupName='mode' Style='{StaticResource Card}' Padding='14,12' Margin='0,0,6,0'>
          <StackPanel>
            <TextBlock x:Name='FullTitle' FontWeight='SemiBold' FontSize='14'/>
            <TextBlock x:Name='FullDesc' TextWrapping='Wrap' Foreground='{DynamicResource Muted}' Margin='0,4,0,0'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='ModeSober' GroupName='mode' Style='{StaticResource Card}' Padding='14,12' Margin='6,0,0,0'>
          <StackPanel>
            <TextBlock x:Name='SoberTitle' FontWeight='SemiBold' FontSize='14'/>
            <TextBlock x:Name='SoberDesc' TextWrapping='Wrap' Foreground='{DynamicResource Muted}' Margin='0,4,0,0'/>
          </StackPanel>
        </RadioButton>
      </UniformGrid>

      <TextBlock Text='AMOUNT AND TIMING' Style='{StaticResource Label}' Margin='0,20,0,4'/>
      <Grid>
        <Grid.ColumnDefinitions><ColumnDefinition Width='96'/><ColumnDefinition/><ColumnDefinition Width='78'/></Grid.ColumnDefinitions>
        <Grid.RowDefinitions><RowDefinition Height='32'/><RowDefinition Height='32'/><RowDefinition Height='32'/><RowDefinition Height='32'/></Grid.RowDefinitions>
        <TextBlock x:Name='AmountLabel' VerticalAlignment='Center'/>
        <Slider x:Name='Amount' Grid.Column='1' Style='{StaticResource Range}' Minimum='0.25' Maximum='3' SmallChange='0.05' LargeChange='0.25'/>
        <TextBlock x:Name='AmountVal' Grid.Column='2' Style='{StaticResource Value}'/>
        <TextBlock Grid.Row='1' Text='Duration' VerticalAlignment='Center'/>
        <Slider x:Name='Duration' Grid.Row='1' Grid.Column='1' Style='{StaticResource Range}' Minimum='3' Maximum='15'
                SmallChange='0.5' LargeChange='1' TickFrequency='0.5' IsSnapToTickEnabled='True'/>
        <TextBlock x:Name='DurationVal' Grid.Row='1' Grid.Column='2' Style='{StaticResource Value}'/>
        <TextBlock Grid.Row='2' Text='Start delay' VerticalAlignment='Center'/>
        <Slider x:Name='Delay' Grid.Row='2' Grid.Column='1' Style='{StaticResource Range}' Minimum='0' Maximum='10'
                SmallChange='0.5' LargeChange='1' TickFrequency='0.5' IsSnapToTickEnabled='True'/>
        <TextBlock x:Name='DelayVal' Grid.Row='2' Grid.Column='2' Style='{StaticResource Value}'/>
        <TextBlock Grid.Row='3' Text='Opacity' VerticalAlignment='Center'/>
        <Slider x:Name='Opacity' Grid.Row='3' Grid.Column='1' Style='{StaticResource Range}' Minimum='0.1' Maximum='4'
                SmallChange='0.05' LargeChange='0.25' TickFrequency='0.05' IsSnapToTickEnabled='True'/>
        <TextBlock x:Name='OpacityVal' Grid.Row='3' Grid.Column='2' Style='{StaticResource Value}'/>
      </Grid>

      <TextBlock Text='OPTIONS' Style='{StaticResource Label}' Margin='0,20,0,10'/>
      <CheckBox x:Name='Sound' Style='{StaticResource Toggle}'/>
      <CheckBox x:Name='OnLogon' Style='{StaticResource Toggle}' Content='Also play at first sign-in after boot' Margin='0,12,0,0'/>

      <StackPanel x:Name='SetupPanel' Margin='0,20,0,0'>
        <TextBlock Text='INSTALL' Style='{StaticResource Label}'/>
        <Grid>
          <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
          <TextBox x:Name='Location' Style='{StaticResource Field}' IsReadOnly='True'/>
          <Button x:Name='Browse' Grid.Column='1' Style='{StaticResource Ghost}' Content='Change' Margin='8,0,0,0'/>
        </Grid>
        <CheckBox x:Name='StartMenu' Style='{StaticResource Toggle}' Content='Add to the Start Menu' IsChecked='True' Margin='0,12,0,0'/>
        <CheckBox x:Name='DesktopIcon' Style='{StaticResource Toggle}' Content='Add a desktop shortcut' Margin='0,10,0,0'/>
      </StackPanel>

      <Border Background='{DynamicResource Surface}' CornerRadius='8' Padding='12,10' Margin='0,20,0,0'>
        <Grid>
          <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition/></Grid.ColumnDefinitions>
          <Ellipse x:Name='Dot' Width='8' Height='8' Margin='0,0,10,0' VerticalAlignment='Center'/>
          <TextBlock x:Name='Status' Grid.Column='1' TextWrapping='Wrap' Foreground='{DynamicResource Status}'/>
        </Grid>
      </Border>

      <Grid Margin='0,16,0,0'>
        <Button x:Name='Uninstall' Style='{StaticResource Link}' Content='Uninstall' HorizontalAlignment='Left'/>
        <StackPanel Orientation='Horizontal' HorizontalAlignment='Right'>
          <Button x:Name='Preview' Style='{StaticResource Ghost}' Content='Preview' Margin='0,0,10,0'/>
          <Button x:Name='Apply' Style='{StaticResource Primary}' Content='Install'/>
        </StackPanel>
      </Grid>

      <TextBlock Margin='0,14,0,0' FontSize='11' Foreground='{DynamicResource LabelText}' TextWrapping='Wrap'
                 Text='Season Unlock 1.2. Copyright (C) 2026 酷通工具箱. Free software under the GNU GPL v3 or later, with ABSOLUTELY NO WARRANTY. Not affiliated with Microsoft.'/>
    </StackPanel>
  </StackPanel>
</Window>";

        static void ApplyPalette(ResourceDictionary r, Palette p)
        {
            Action<string, Color> set = (key, c) => r[key] = new SolidColorBrush(c);
            set("Bg", p.Bg); set("Surface", p.Surface); set("Line", p.Line); set("LineHover", p.LineHover);
            set("Accent", p.Accent); set("AccentHover", p.AccentHover); set("AccentPressed", p.AccentPressed);
            set("OnAccent", p.OnAccent); set("Text", p.Text); set("Muted", p.Muted); set("LabelText", p.Label);
            set("Focus", p.Focus); set("Checked", p.Checked); set("Status", p.Status);
        }

        static Ellipse Orb(double size, Thickness margin, string inner, string outer, string glow)
        {
            var e = new Ellipse
            {
                Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top, Margin = margin,
                Fill = new RadialGradientBrush((Color)ColorConverter.ConvertFromString(inner), (Color)ColorConverter.ConvertFromString(outer))
                { GradientOrigin = new Point(0.35, 0.35) },
                Effect = new DropShadowEffect { Color = (Color)ColorConverter.ConvertFromString(glow), BlurRadius = 45, ShadowDepth = 0, Opacity = 0.85 }
            };
            return e;
        }

        // pine trees standing in snow, for the Christmas header
        static FrameworkElement Forest(double w, double h)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double[][] trees = { new[] { 330.0, 46 }, new[] { 362.0, 70 }, new[] { 398.0, 52 }, new[] { 428.0, 80 }, new[] { 462.0, 40 } };
                foreach (var t in trees)
                {
                    double x = t[0], th = t[1], baseY = h - 10;
                    for (int i = 0; i < 3; i++)
                    {
                        double top = baseY - th + i * th * 0.26, bottom = top + th * 0.46, half = th * (0.2 + 0.08 * i);
                        c.BeginFigure(new Point(x, top), true, true);
                        c.LineTo(new Point(x + half, bottom), true, false);
                        c.LineTo(new Point(x - half, bottom), true, false);
                    }
                }
            }
            g.Freeze();
            var canvas = new Grid();
            canvas.Children.Add(new System.Windows.Shapes.Path { Data = g, Fill = new SolidColorBrush(Color.FromRgb(4, 10, 22)) });
            canvas.Children.Add(new Ellipse
            {
                Width = w * 1.4, Height = 40, Margin = new Thickness(-w * 0.2, h - 16, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Fill = new SolidColorBrush(Color.FromArgb(40, 220, 235, 255))
            });
            return canvas;
        }

        // a cherry branch reaching in from the top right, for the Spring header
        static FrameworkElement Branch()
        {
            var canvas = new Grid();
            var stem = Geometry.Parse("M490,8 C440,20 410,34 360,40 M430,24 C415,8 400,4 388,6 M402,34 C395,52 380,60 366,62");
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = stem, Stroke = new SolidColorBrush(Color.FromRgb(42, 15, 31)), StrokeThickness = 4,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
            double[][] blossoms = { new[] { 362.0, 40 }, new[] { 388.0, 7 }, new[] { 366.0, 62 }, new[] { 412.0, 30 }, new[] { 445.0, 18 }, new[] { 398.0, 48 } };
            foreach (var b in blossoms)
            {
                canvas.Children.Add(new Ellipse
                {
                    Width = 12, Height = 12, Margin = new Thickness(b[0] - 6, b[1] - 6, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                    Fill = new RadialGradientBrush(Color.FromRgb(255, 240, 246), Color.FromRgb(255, 126, 179))
                });
            }
            return canvas;
        }

        // calm sea at sunset along the bottom, for the Summer header
        static FrameworkElement Sea()
        {
            var canvas = new Grid();
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M0,104 C40,98 80,110 120,104 C160,98 200,110 240,104 C280,98 320,110 360,104 C400,98 440,110 480,104 L480,128 L0,128 Z"),
                Fill = new LinearGradientBrush(Color.FromRgb(16, 74, 88), Color.FromRgb(8, 32, 40), 90)
            });
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M300,112 L420,112 M330,118 L400,118 M350,124 L385,124"),
                Stroke = new SolidColorBrush(Color.FromArgb(150, 255, 200, 90)), StrokeThickness = 2,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
            return canvas;
        }

        // Fills the header with the theme's sky, decorations and looping particles.
        static EffectLayer BuildHeader(Grid scene, Theme theme)
        {
            const double W = 480, H = 128;
            var p = ThemeInfo.Of(theme).P;
            scene.Children.Clear();
            scene.Background = new LinearGradientBrush(p.HeaderTop, p.Bg, 90);
            EffectLayer layer;
            if (theme == Theme.Halloween)
            {
                scene.Children.Add(Orb(70, new Thickness(0, 16, 34, 0), "#FFF2D6", "#F2A54A", "#FF8A20"));
                var bats = new BatLayer(W, H, Look.Header);
                for (int i = 0; i < 9; i++)
                {
                    double life = Rand(2.6, 4.0), y = Rand(18, 95);
                    bool ltr = R.NextDouble() < 0.6;
                    bats.Bats.Add(new Bat
                    {
                        Kind = Kind.Arc, Born = Rand(0, 6 - life), Life = life,
                        P0 = new Point(ltr ? -30 : 510, y), P1 = new Point(240, y + Rand(-40, 40)), P2 = new Point(ltr ? 510 : -30, y + Rand(-30, 20)),
                        Size = Rand(6, 13), FlapRate = Rand(20, 30), FlapPhase = Rand(0, 6.3),
                        WobAmp = Rand(3, 8), WobFreq = Rand(3, 6), WobPhase = Rand(0, 6.3)
                    });
                }
                layer = bats;
            }
            else if (theme == Theme.Christmas)
            {
                scene.Children.Add(Orb(54, new Thickness(0, 14, 150, 0), "#FFFFFF", "#CFE6FF", "#9AD7FF"));
                scene.Children.Add(Forest(W, H));
                var snow = new FallLayer(W, H, FallStyle.Snow, false, true);
                BuildFall(snow.Flakes, W, H, FallStyle.Snow, false, 1, 5, true, 80);
                layer = snow;
            }
            else if (theme == Theme.Spring)
            {
                scene.Children.Add(Orb(80, new Thickness(0, 20, 120, 0), "#FFF1F5", "#FF9EBB", "#FF6FA5"));
                scene.Children.Add(Branch());
                var petals = new FallLayer(W, H, FallStyle.Petals, false, true);
                BuildFall(petals.Flakes, W, H, FallStyle.Petals, false, 1, 5, true, 26);
                layer = petals;
            }
            else
            {
                scene.Children.Add(Orb(74, new Thickness(0, 34, 70, 0), "#FFF6C8", "#FFB703", "#FF9500"));
                scene.Children.Add(Sea());
                var bubbles = new FallLayer(W, H, FallStyle.Bubbles, false, true);
                BuildFall(bubbles.Flakes, W, H, FallStyle.Bubbles, false, 1, 5, true, 16);
                layer = bubbles;
            }
            scene.Children.Add(layer);
            return layer;
        }

        static void RunGui()
        {
            var app = new Application();
            var win = (Window)XamlReader.Parse(Xaml);
            Func<string, object> find = win.FindName;
            var scene = (Grid)find("Scene");
            var titleText = (TextBlock)find("TitleText");
            var subtitle = (TextBlock)find("Subtitle");
            var themeButtons = new[] { (RadioButton)find("ThemeHalloween"), (RadioButton)find("ThemeChristmas"),
                                       (RadioButton)find("ThemeSpring"), (RadioButton)find("ThemeSummer") };
            var full = (RadioButton)find("ModeFull");
            var sober = (RadioButton)find("ModeSober");
            var fullTitle = (TextBlock)find("FullTitle");
            var fullDesc = (TextBlock)find("FullDesc");
            var soberTitle = (TextBlock)find("SoberTitle");
            var soberDesc = (TextBlock)find("SoberDesc");
            var sound = (CheckBox)find("Sound");
            var logon = (CheckBox)find("OnLogon");
            var amountLabel = (TextBlock)find("AmountLabel");
            var amount = (Slider)find("Amount");
            var duration = (Slider)find("Duration");
            var delay = (Slider)find("Delay");
            var opacity = (Slider)find("Opacity");
            var amountVal = (TextBlock)find("AmountVal");
            var durationVal = (TextBlock)find("DurationVal");
            var delayVal = (TextBlock)find("DelayVal");
            var opacityVal = (TextBlock)find("OpacityVal");
            var setupPanel = (StackPanel)find("SetupPanel");
            var location = (TextBox)find("Location");
            var browse = (Button)find("Browse");
            var startMenu = (CheckBox)find("StartMenu");
            var desktopIcon = (CheckBox)find("DesktopIcon");
            var dot = (Ellipse)find("Dot");
            var status = (TextBlock)find("Status");
            var uninstall = (Button)find("Uninstall");
            var preview = (Button)find("Preview");
            var apply = (Button)find("Apply");

            try
            {
                var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("SeasonUnlock.ico");
                if (icon != null) win.Icon = BitmapFrame.Create(icon);
            }
            catch { }
            win.SourceInitialized += delegate
            {
                int on = 1;
                try { DwmSetWindowAttribute(new WindowInteropHelper(win).Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, 4); } catch { }
            };

            var s = Settings.Load();
            Theme theme = s.Theme;
            EffectLayer header = null;
            full.IsChecked = !s.Sober;
            sober.IsChecked = s.Sober;
            sound.IsChecked = s.Sound;
            logon.IsChecked = s.OnLogon;
            amount.Value = s.Amount;
            duration.Value = s.Duration;
            delay.Value = s.Delay;
            opacity.Value = s.Opacity;
            location.Text = Installer.DefaultDir;

            Action labels = delegate
            {
                amountLabel.Text = ThemeInfo.Of(theme).WordFor(sober.IsChecked == true);
                amountVal.Text = "≈ " + EffectCount(theme, sober.IsChecked == true, amount.Value, duration.Value);
                durationVal.Text = duration.Value.ToString("0.0") + " s";
                delayVal.Text = delay.Value < 0.05 ? "none" : delay.Value.ToString("0.0") + " s";
                opacityVal.Text = Math.Round(opacity.Value * 100) + " %";
            };
            amount.ValueChanged += delegate { labels(); };
            duration.ValueChanged += delegate { labels(); };
            delay.ValueChanged += delegate { labels(); };
            opacity.ValueChanged += delegate { labels(); };

            var good = new SolidColorBrush(Color.FromRgb(123, 216, 143));
            var revert = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };

            Action sync = delegate
            {
                var ti = ThemeInfo.Of(theme);
                sound.IsEnabled = full.IsChecked == true;
                sound.Content = "Sound (" + ti.IntenseName.ToLowerInvariant() + " only)";
                string installed = Installer.InstalledExe();
                bool update = Installer.CanUpdate(installed);
                var saved = Settings.Load();
                var savedTi = ThemeInfo.Of(saved.Theme);
                setupPanel.Visibility = installed == null ? Visibility.Visible : Visibility.Collapsed;
                dot.Fill = installed != null ? good : (Brush)win.Resources["LabelText"];
                status.Text = installed == null ? "Not installed yet. Choose a folder, then press Install."
                    : "Installed in " + System.IO.Path.GetDirectoryName(installed) + ". " + savedTi.Name + ": "
                      + (saved.Sober ? savedTi.CalmName : savedTi.IntenseName) + " plays when you unlock"
                      + (saved.OnLogon ? " and at first sign-in." : ".")
                      + (update ? " This copy is newer, so Update will replace the installed one." : "");
                apply.Content = installed == null ? "Install" : update ? "Update" : "Save";
                uninstall.Visibility = installed != null ? Visibility.Visible : Visibility.Collapsed;
            };
            revert.Tick += delegate { revert.Stop(); sync(); };

            Action<Theme> applyTheme = delegate(Theme t)
            {
                theme = t;
                var ti = ThemeInfo.Of(t);
                ApplyPalette(win.Resources, ti.P);
                header = BuildHeader(scene, t);
                titleText.Effect = new DropShadowEffect { Color = ti.P.TitleGlow, BlurRadius = 18, ShadowDepth = 0, Opacity = t == Theme.Christmas ? 0.45 : 0.6 };
                subtitle.Text = ti.Subtitle;
                fullTitle.Text = ti.IntenseName; fullDesc.Text = ti.IntenseDesc;
                soberTitle.Text = ti.CalmName; soberDesc.Text = ti.CalmDesc;
                labels();
                sync();
            };

            themeButtons[(int)theme].IsChecked = true;
            for (int i = 0; i < themeButtons.Length; i++)
            {
                var t = (Theme)i;
                themeButtons[i].Checked += delegate { applyTheme(t); };
            }
            full.Checked += delegate { sync(); labels(); };
            sober.Checked += delegate { sync(); labels(); };

            browse.Click += delegate
            {
                using (var d = new WinForms.FolderBrowserDialog { Description = "Choose where to install Season Unlock", ShowNewFolderButton = true })
                {
                    string parent = System.IO.Path.GetDirectoryName(location.Text);
                    if (parent != null && Directory.Exists(parent)) d.SelectedPath = parent;
                    if (d.ShowDialog() != WinForms.DialogResult.OK) return;
                    string chosen = d.SelectedPath;
                    if (!string.Equals(System.IO.Path.GetFileName(chosen), "SeasonUnlock", StringComparison.OrdinalIgnoreCase))
                        chosen = System.IO.Path.Combine(chosen, "SeasonUnlock");
                    location.Text = chosen;
                }
            };

            preview.Click += delegate
            {
                bool isSober = sober.IsChecked == true;
                string a = "--play --nodelay --theme " + ThemeInfo.Of(theme).Id + " " + (isSober ? "--sober" : "--full")
                         + (sound.IsChecked == true && !isSober ? " --sound" : " --mute")
                         + " --amount " + Settings.Num(amount.Value) + " --duration " + Settings.Num(duration.Value)
                         + " --opacity " + Settings.Num(opacity.Value);
                try { Process.Start(Installer.Self, a); } catch { }
            };

            apply.Click += delegate
            {
                s.Theme = theme;
                s.Sober = sober.IsChecked == true;
                s.Sound = sound.IsChecked == true;
                s.OnLogon = logon.IsChecked == true;
                s.Amount = Math.Round(amount.Value, 2);
                s.Duration = duration.Value;
                s.Delay = delay.Value;
                s.Opacity = Math.Round(opacity.Value, 2);
                bool installing = Installer.InstalledExe() == null;
                win.Cursor = System.Windows.Input.Cursors.Wait;
                string err = installing ? Installer.Install(s, location.Text, startMenu.IsChecked == true, desktopIcon.IsChecked == true)
                                        : Installer.Save(s);
                win.Cursor = null;
                if (err != null)
                {
                    MessageBox.Show(win, err, "Season Unlock", MessageBoxButton.OK, MessageBoxImage.Warning);
                    sync();
                    return;
                }
                sync();
                apply.Content = installing ? "Installed" : "Saved";
                revert.Start();
            };

            uninstall.Click += delegate
            {
                if (MessageBox.Show(win, "Uninstall Season Unlock? The effects will stop playing when you unlock.", "Season Unlock",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                string dir = Installer.Uninstall();
                MessageBox.Show(win, UninstalledMessage(dir), "Season Unlock", MessageBoxButton.OK, MessageBoxImage.Information);
                sync();
            };

            var clock = Stopwatch.StartNew();
            CompositionTarget.Rendering += delegate
            {
                if (header == null) return;
                double t = clock.Elapsed.TotalSeconds;
                header.T = header is BatLayer ? t % 6 : t;
                header.InvalidateVisual();
            };

            applyTheme(theme);
            app.Run(win);
        }
    }
}
