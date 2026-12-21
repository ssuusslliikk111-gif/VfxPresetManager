using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using VfxManager.Core.Models;

namespace VfxManager.Wpf.Controls;

/// <summary>
/// Интерактивная 2D-поверхность рендеринга спецэффектов в реальном времени (60 FPS через DrawingContext).
/// </summary>
public class VfxRenderSurface : FrameworkElement
{
    private struct Particle
    {
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Life;
        public double MaxLife;
        public double Size;
        public Color Color;
    }

    private readonly List<Particle> _particles = new(512);
    private readonly Random _rng = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastTime;
    private double _simTime;
    private double _spawnAccumulator;
    private double _shockwaveRadius;
    private double _shockwaveAlpha;
    private Point _burstOrigin;
    private bool _hasCustomOrigin;
    private int _frameCount;
    private double _fpsTimer;

    /// <summary>Текущий измеренный FPS симуляции.</summary>
    public int CurrentFps { get; private set; } = 60;

    /// <summary>Текущее количество активных частиц на экране.</summary>
    public int ActiveParticles => _particles.Count;

    /// <summary>Признак паузы симуляции.</summary>
    public bool IsPaused { get; set; }

    /// <summary>Событие обновления телеметрии (FPS и число частиц).</summary>
    public event Action<int, int>? TelemetryUpdated;

    /// <summary>Зависимое свойство категории спецэффекта.</summary>
    public static readonly DependencyProperty CategoryProperty =
        DependencyProperty.Register(nameof(Category), typeof(VfxCategory), typeof(VfxRenderSurface),
            new PropertyMetadata(VfxCategory.Particles));

    /// <summary>Зависимое свойство максимального числа частиц.</summary>
    public static readonly DependencyProperty MaxParticlesProperty =
        DependencyProperty.Register(nameof(MaxParticles), typeof(int), typeof(VfxRenderSurface),
            new PropertyMetadata(250));

    /// <summary>Зависимое свойство длительности эффекта.</summary>
    public static readonly DependencyProperty DurationSecondsProperty =
        DependencyProperty.Register(nameof(DurationSeconds), typeof(double), typeof(VfxRenderSurface),
            new PropertyMetadata(2.5));

    /// <summary>Зависимое свойство количества слоёв прозрачности (Overdraw).</summary>
    public static readonly DependencyProperty OverdrawLayersProperty =
        DependencyProperty.Register(nameof(OverdrawLayers), typeof(int), typeof(VfxRenderSurface),
            new PropertyMetadata(2));

    /// <summary>Зависимое свойство сложности шейдера (1–5).</summary>
    public static readonly DependencyProperty ShaderComplexityProperty =
        DependencyProperty.Register(nameof(ShaderComplexity), typeof(int), typeof(VfxRenderSurface),
            new PropertyMetadata(2));

    /// <summary>Категория отображаемого спецэффекта.</summary>
    public VfxCategory Category
    {
        get => (VfxCategory)GetValue(CategoryProperty);
        set => SetValue(CategoryProperty, value);
    }

    /// <summary>Максимум частиц из инспектора.</summary>
    public int MaxParticles
    {
        get => (int)GetValue(MaxParticlesProperty);
        set => SetValue(MaxParticlesProperty, value);
    }

    /// <summary>Длительность цикла эффекта в секундах.</summary>
    public double DurationSeconds
    {
        get => (double)GetValue(DurationSecondsProperty);
        set => SetValue(DurationSecondsProperty, value);
    }

    /// <summary>Количество слоёв прозрачности.</summary>
    public int OverdrawLayers
    {
        get => (int)GetValue(OverdrawLayersProperty);
        set => SetValue(OverdrawLayersProperty, value);
    }

    /// <summary>Сложность шейдера (1–5).</summary>
    public int ShaderComplexity
    {
        get => (int)GetValue(ShaderComplexityProperty);
        set => SetValue(ShaderComplexityProperty, value);
    }

    /// <summary>
    /// Инициализирует поверхность рендеринга и подписывается на жизненный цикл отрисовки WPF.
    /// </summary>
    public VfxRenderSurface()
    {
        ClipToBounds = true;
        Cursor = Cursors.Cross;
        Loaded += (_, _) => CompositionTarget.Rendering += OnRendering;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnRendering;
        MouseLeftButtonDown += OnMouseDownBurst;
    }

    /// <summary>
    /// Запускает мгновенную вспышку спецэффекта в указанной точке (или в центре экрана).
    /// </summary>
    /// <param name="origin">Координаты центра вспышки либо null для центра области.</param>
    public void TriggerBurst(Point? origin = null)
    {
        double w = ActualWidth > 10 ? ActualWidth : 400;
        double h = ActualHeight > 10 ? ActualHeight : 180;
        Point center = origin ?? new Point(w * 0.5, h * 0.5);

        _burstOrigin = center;
        _hasCustomOrigin = true;
        _shockwaveRadius = 4;
        _shockwaveAlpha = 1.0;

        int burstCount = Math.Clamp(MaxParticles / 4, 24, 140);
        for (int i = 0; i < burstCount; i++)
        {
            SpawnParticle(center, burst: true);
        }
    }

    /// <summary>
    /// Обрабатывает клик мышью по области рендера для запуска вспышки в точке курсора.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Параметры клика мыши.</param>
    private void OnMouseDownBurst(object sender, MouseButtonEventArgs e)
    {
        TriggerBurst(e.GetPosition(this));
    }

    /// <summary>
    /// Обновляет физику спецэффекта на каждом кадре композиции WPF.
    /// </summary>
    /// <param name="sender">Источник события рендера.</param>
    /// <param name="e">Аргументы события.</param>
    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _lastTime, 0.001, 0.05);
        _lastTime = now;

        _frameCount++;
        _fpsTimer += dt;
        if (_fpsTimer >= 0.4)
        {
            CurrentFps = (int)Math.Round(_frameCount / _fpsTimer);
            _frameCount = 0;
            _fpsTimer = 0;
            TelemetryUpdated?.Invoke(CurrentFps, _particles.Count);
        }

        if (IsPaused || ActualWidth < 10 || ActualHeight < 10)
        {
            return;
        }

        _simTime += dt;
        UpdateSimulation(dt);
        InvalidateVisual();
    }

    /// <summary>
    /// Выполняет шаг симуляции частиц и ударных волн.
    /// </summary>
    /// <param name="dt">Шаг времени в секундах.</param>
    private void UpdateSimulation(double dt)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        Point center = _hasCustomOrigin ? _burstOrigin : new Point(w * 0.5, h * 0.5);

        int visualCap = Math.Clamp(MaxParticles, 0, 420);
        if (Category is VfxCategory.Particles or VfxCategory.Combined or VfxCategory.Lighting)
        {
            double life = Math.Clamp(DurationSeconds, 0.4, 8.0);
            double targetRate = visualCap / Math.Max(0.5, life * 0.7);
            _spawnAccumulator += targetRate * dt;

            int toSpawn = (int)_spawnAccumulator;
            _spawnAccumulator -= toSpawn;

            for (int i = 0; i < toSpawn && _particles.Count < visualCap; i++)
            {
                SpawnParticle(new Point(w * 0.5, h * 0.5), burst: false);
            }
        }
        else if (Category == VfxCategory.Shader && _particles.Count < Math.Min(visualCap, 60))
        {
            if (_rng.NextDouble() < 0.35)
            {
                SpawnParticle(new Point(w * 0.5, h * 0.5), burst: false);
            }
        }

        double gravity = Category == VfxCategory.Particles ? 160.0 : (Category == VfxCategory.Lighting ? -18.0 : 0.0);

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0)
            {
                _particles.RemoveAt(i);
                continue;
            }

            if (Category == VfxCategory.Combined)
            {
                double dx = p.X - center.X;
                double dy = p.Y - center.Y;
                double dist = Math.Max(8.0, Math.Sqrt(dx * dx + dy * dy));
                double swirl = 65.0 + ShaderComplexity * 25.0;
                p.Vx += (-dy / dist * swirl - dx * 0.6) * dt;
                p.Vy += (dx / dist * swirl - dy * 0.6) * dt;
                p.Vx *= 0.98;
                p.Vy *= 0.98;
            }
            else
            {
                p.Vy += gravity * dt;
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;

            if (Category == VfxCategory.Particles && p.Y > h - 6)
            {
                p.Y = h - 6;
                p.Vy = -Math.Abs(p.Vy) * 0.45;
                p.Vx *= 0.82;
            }

            _particles[i] = p;
        }

        if (_shockwaveAlpha > 0)
        {
            _shockwaveRadius += (220.0 + ShaderComplexity * 45.0) * dt;
            _shockwaveAlpha = Math.Max(0, _shockwaveAlpha - dt * 1.6);
        }
    }

    /// <summary>
    /// Создаёт новую частицу с параметрами, зависящими от категории и сложности шейдера.
    /// </summary>
    /// <param name="origin">Точка спавна.</param>
    /// <param name="burst">Признак импульсной вспышки.</param>
    private void SpawnParticle(Point origin, bool burst)
    {
        double angle = _rng.NextDouble() * Math.PI * 2.0;
        double speed = Category switch
        {
            VfxCategory.Particles => (burst ? 120 : 65) + _rng.NextDouble() * (130 + ShaderComplexity * 22),
            VfxCategory.Lighting => 12 + _rng.NextDouble() * 28,
            VfxCategory.Shader => 25 + _rng.NextDouble() * 45,
            _ => (burst ? 110 : 50) + _rng.NextDouble() * 95
        };

        double maxLife = Math.Clamp(DurationSeconds * 0.55, 0.35, 3.2) * (0.6 + _rng.NextDouble() * 0.6);
        double spawnX = Category == VfxCategory.Lighting
            ? _rng.NextDouble() * Math.Max(10, ActualWidth)
            : origin.X + (_rng.NextDouble() - 0.5) * (burst ? 8 : 26);
        double spawnY = Category == VfxCategory.Lighting
            ? ActualHeight * (0.25 + _rng.NextDouble() * 0.65)
            : origin.Y + (_rng.NextDouble() - 0.5) * (burst ? 8 : 26);

        _particles.Add(new Particle
        {
            X = spawnX,
            Y = spawnY,
            Vx = Math.Cos(angle) * speed,
            Vy = Category == VfxCategory.Particles ? Math.Sin(angle) * speed - 60 : Math.Sin(angle) * speed,
            Life = maxLife,
            MaxLife = maxLife,
            Size = Category == VfxCategory.Lighting ? 10 + _rng.NextDouble() * 18 : 2.2 + _rng.NextDouble() * (2.5 + OverdrawLayers * 0.5),
            Color = PickAccentColor()
        });
    }

    /// <summary>
    /// Выбирает цвет частицы в соответствии с категорией эффекта.
    /// </summary>
    /// <returns>Цвет частицы.</returns>
    private Color PickAccentColor()
    {
        return Category switch
        {
            VfxCategory.Particles => _rng.NextDouble() > 0.35
                ? Color.FromRgb(255, 196, 46)
                : Color.FromRgb(255, 92, 40),
            VfxCategory.Shader => _rng.NextDouble() > 0.3
                ? Color.FromRgb(184, 255, 0)
                : Color.FromRgb(0, 238, 255),
            VfxCategory.Lighting => Color.FromRgb(165, 225, 255),
            VfxCategory.PostProcessing => Color.FromRgb(255, 46, 136),
            _ => _rng.NextDouble() > 0.45
                ? Color.FromRgb(255, 46, 136)
                : Color.FromRgb(184, 255, 0)
        };
    }

    /// <summary>
    /// Отрисовывает сетку, спецэффект выбранной категории, частицы и ударную волну.
    /// </summary>
    /// <param name="dc">Контекст векторной отрисовки WPF.</param>
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        // Тёмный фон технического вьюпорта и сетка
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 12, 16)), null, new Rect(0, 0, w, h));
        DrawGrid(dc, w, h);

        Point center = _hasCustomOrigin ? _burstOrigin : new Point(w * 0.5, h * 0.5);

        switch (Category)
        {
            case VfxCategory.Shader:
                DrawHologramShader(dc, center, w, h);
                break;
            case VfxCategory.Lighting:
                DrawVolumetricLighting(dc, w, h);
                break;
            case VfxCategory.PostProcessing:
                DrawCyberGlitch(dc, w, h);
                break;
            case VfxCategory.Combined:
                DrawPortalCore(dc, center);
                break;
        }

        DrawParticles(dc);

        if (_shockwaveAlpha > 0.01)
        {
            byte a = (byte)(_shockwaveAlpha * 230);
            var ringPen = new Pen(new SolidColorBrush(Color.FromArgb(a, 184, 255, 0)), 2.5);
            dc.DrawEllipse(null, ringPen, center, _shockwaveRadius, _shockwaveRadius * 0.65);
        }
    }

    /// <summary>
    /// Рисует техническую координатную сетку вьюпорта.
    /// </summary>
    /// <param name="dc">Контекст отрисовки.</param>
    /// <param name="w">Ширина области.</param>
    /// <param name="h">Высота области.</param>
    private static void DrawGrid(DrawingContext dc, double w, double h)
    {
        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)), 1);
        for (double x = 24; x < w; x += 24)
        {
            dc.DrawLine(gridPen, new Point(x, 0), new Point(x, h));
        }

        for (double y = 24; y < h; y += 24)
        {
            dc.DrawLine(gridPen, new Point(0, y), new Point(w, y));
        }
    }

    /// <summary>
    /// Отрисовывает голографический шейдерный эффект (контуры, сканлайны, пульсация).
    /// </summary>
    /// <param name="dc">Контекст отрисовки.</param>
    /// <param name="center">Центр эффекта.</param>
    /// <param name="w">Ширина области.</param>
    /// <param name="h">Высота области.</param>
    private void DrawHologramShader(DrawingContext dc, Point center, double w, double h)
    {
        int rings = Math.Clamp(OverdrawLayers + 2, 2, 8);
        double speed = 1.4 + ShaderComplexity * 0.6;

        for (int i = 0; i < rings; i++)
        {
            double phase = (_simTime * speed + i * 0.45) % 2.0;
            double r = 18 + phase * Math.Min(w, h) * 0.34;
            byte alpha = (byte)Math.Clamp((1.0 - phase / 2.0) * 220, 15, 220);
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, 184, 255, 0)), 2);
            dc.DrawEllipse(null, pen, center, r, r * 0.58);
        }

        // Сканлайны
        double scanY = (_simTime * (45 + ShaderComplexity * 25)) % h;
        var scanBrush = new SolidColorBrush(Color.FromArgb(90, 0, 238, 255));
        dc.DrawRectangle(scanBrush, null, new Rect(0, scanY, w, 3));
    }

    /// <summary>
    /// Отрисовывает объёмные лучи света и слои тумана.
    /// </summary>
    /// <param name="dc">Контекст отрисовки.</param>
    /// <param name="w">Ширина области.</param>
    /// <param name="h">Высота области.</param>
    private void DrawVolumetricLighting(DrawingContext dc, double w, double h)
    {
        int beams = Math.Clamp(OverdrawLayers + 1, 2, 7);
        for (int i = 0; i < beams; i++)
        {
            double sway = Math.Sin(_simTime * 0.9 + i * 1.1) * 30;
            double x = w * (i + 1) / (beams + 1) + sway;
            var beamBrush = new LinearGradientBrush(
                Color.FromArgb(75, 140, 220, 255),
                Color.FromArgb(0, 140, 220, 255),
                90);
            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(new Point(x - 16, 0), true, true);
                ctx.LineTo(new Point(x + 16, 0), true, false);
                ctx.LineTo(new Point(x + 68, h), true, false);
                ctx.LineTo(new Point(x - 68, h), true, false);
            }

            dc.DrawGeometry(beamBrush, null, geom);
        }
    }

    /// <summary>
    /// Отрисовывает эффект постобработки (кибер-глитч с RGB-сдвигом и полосами).
    /// </summary>
    /// <param name="dc">Контекст отрисовки.</param>
    /// <param name="w">Ширина области.</param>
    /// <param name="h">Высота области.</param>
    private void DrawCyberGlitch(DrawingContext dc, double w, double h)
    {
        int bars = 4 + ShaderComplexity * 3;
        for (int i = 0; i < bars; i++)
        {
            double y = ((Math.Sin(_simTime * (5.0 + i) + i * 2.1) * 0.5 + 0.5) * h);
            double barH = 2 + (i % 4) * 3;
            double shift = Math.Sin(_simTime * 18 + i) * (8 + OverdrawLayers * 4);

            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(140, 255, 46, 136)), null, new Rect(shift, y, w * 0.65, barH));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(120, 0, 240, 255)), null, new Rect(w * 0.25 - shift, y + 2, w * 0.6, barH));
        }
    }

    /// <summary>
    /// Отрисовывает ядро комбинированного спецэффекта (портал / энергетическая воронка).
    /// </summary>
    /// <param name="dc">Контекст отрисовки.</param>
    /// <param name="center">Центр портала.</param>
    private void DrawPortalCore(DrawingContext dc, Point center)
    {
        double pulse = 1.0 + Math.Sin(_simTime * (3.0 + ShaderComplexity)) * 0.12;
        var coreBrush = new RadialGradientBrush(
            Color.FromArgb(200, 255, 46, 136),
            Color.FromArgb(0, 255, 46, 136));
        dc.DrawEllipse(coreBrush, null, center, 56 * pulse, 56 * pulse);

        var ringPen = new Pen(new SolidColorBrush(Color.FromRgb(184, 255, 0)), 2);
        dc.DrawEllipse(null, ringPen, center, 34 * pulse, 22 * pulse);
    }

    /// <summary>
    /// Отрисовывает все активные частицы со слоями свечения (Overdraw) и шлейфом скорости.
    /// </summary>
    /// <param name="dc">Контекст отрисовки.</param>
    private void DrawParticles(DrawingContext dc)
    {
        bool drawHalo = OverdrawLayers >= 2;
        foreach (var p in _particles)
        {
            double ratio = Math.Clamp(p.Life / p.MaxLife, 0, 1);
            byte alpha = (byte)(ratio * 240);

            if (drawHalo)
            {
                byte haloAlpha = (byte)(ratio * Math.Min(90, 20 + OverdrawLayers * 12));
                var haloBrush = new SolidColorBrush(Color.FromArgb(haloAlpha, p.Color.R, p.Color.G, p.Color.B));
                dc.DrawEllipse(haloBrush, null, new Point(p.X, p.Y), p.Size * 2.1, p.Size * 2.1);
            }

            var coreBrush = new SolidColorBrush(Color.FromArgb(alpha, p.Color.R, p.Color.G, p.Color.B));
            dc.DrawEllipse(coreBrush, null, new Point(p.X, p.Y), p.Size, p.Size);

            if (Category == VfxCategory.Particles)
            {
                var trailPen = new Pen(coreBrush, Math.Max(1.0, p.Size * 0.55));
                dc.DrawLine(trailPen, new Point(p.X, p.Y), new Point(p.X - p.Vx * 0.035, p.Y - p.Vy * 0.035));
            }
        }
    }
}
