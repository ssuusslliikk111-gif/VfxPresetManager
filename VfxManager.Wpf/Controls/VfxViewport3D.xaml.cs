using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using VfxManager.Core.Models;

namespace VfxManager.Wpf.Controls;

/// <summary>
/// Интерактивный 3D-вьюпорт спецэффектов на базе WPF Viewport3D с вращением камеры, зумом и 60 FPS симуляцией.
/// </summary>
public partial class VfxViewport3D : UserControl
{
    private const int MaxPoolSize = 180;

    private struct Particle3D
    {
        public bool Active;
        public double X, Y, Z;
        public double Vx, Vy, Vz;
        public double Life;
        public double MaxLife;
        public double BaseScale;
        public TranslateTransform3D Translate;
        public ScaleTransform3D Scale;
        public GeometryModel3D Model;
    }

    private readonly Particle3D[] _pool = new Particle3D[MaxPoolSize];
    private readonly Random _rng = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private GeometryModel3D _primaryRingModel = null!;
    private GeometryModel3D _secondaryRingModel = null!;
    private AxisAngleRotation3D _primaryRingRot = null!;
    private AxisAngleRotation3D _secondaryRingRot = null!;
    private ScaleTransform3D _ringsScale = null!;
    private TranslateTransform3D _secondaryRingMove = null!;

    private SolidColorBrush _emissiveBrush = new(Color.FromRgb(184, 255, 0));
    private SolidColorBrush _secondaryBrush = new(Color.FromRgb(255, 46, 136));

    private double _lastTime;
    private double _simTime;
    private double _spawnAccum;
    private int _frameCount;
    private double _fpsTimer;

    private double _cameraYaw = 0.45;
    private double _cameraPitch = 0.34;
    private double _cameraDistance = 8.4;
    private bool _isDragging;
    private Point _lastMousePos;

    /// <summary>Признак паузы 3D-симуляции.</summary>
    public bool IsPaused { get; set; }

    /// <summary>Событие обновления телеметрии (FPS и количество активных 3D-частиц).</summary>
    public event Action<int, int>? TelemetryUpdated;

    /// <summary>Свойство зависимости визуального стиля спецэффекта.</summary>
    public static readonly DependencyProperty VisualStyleProperty =
        DependencyProperty.Register(nameof(VisualStyle), typeof(VfxStyle), typeof(VfxViewport3D),
            new PropertyMetadata(VfxStyle.Sparks));

    /// <summary>Свойство зависимости основного цвета в формате HEX.</summary>
    public static readonly DependencyProperty PrimaryColorHexProperty =
        DependencyProperty.Register(nameof(PrimaryColorHex), typeof(string), typeof(VfxViewport3D),
            new PropertyMetadata("#B8FF00", OnColorChanged));

    /// <summary>Свойство зависимости максимального числа частиц.</summary>
    public static readonly DependencyProperty MaxParticlesProperty =
        DependencyProperty.Register(nameof(MaxParticles), typeof(int), typeof(VfxViewport3D),
            new PropertyMetadata(250));

    /// <summary>Свойство зависимости длительности эффекта.</summary>
    public static readonly DependencyProperty DurationSecondsProperty =
        DependencyProperty.Register(nameof(DurationSeconds), typeof(double), typeof(VfxViewport3D),
            new PropertyMetadata(2.5));

    /// <summary>Свойство зависимости количества слоёв прозрачности (Overdraw).</summary>
    public static readonly DependencyProperty OverdrawLayersProperty =
        DependencyProperty.Register(nameof(OverdrawLayers), typeof(int), typeof(VfxViewport3D),
            new PropertyMetadata(2));

    /// <summary>Свойство зависимости сложности шейдера (1–5).</summary>
    public static readonly DependencyProperty ShaderComplexityProperty =
        DependencyProperty.Register(nameof(ShaderComplexity), typeof(int), typeof(VfxViewport3D),
            new PropertyMetadata(2));

    /// <summary>Визуальный стиль 3D-спецэффекта.</summary>
    public VfxStyle VisualStyle
    {
        get => (VfxStyle)GetValue(VisualStyleProperty);
        set => SetValue(VisualStyleProperty, value);
    }

    /// <summary>Основной цвет эффекта в формате HEX.</summary>
    public string PrimaryColorHex
    {
        get => (string)GetValue(PrimaryColorHexProperty);
        set => SetValue(PrimaryColorHexProperty, value);
    }

    /// <summary>Максимум частиц пресета.</summary>
    public int MaxParticles
    {
        get => (int)GetValue(MaxParticlesProperty);
        set => SetValue(MaxParticlesProperty, value);
    }

    /// <summary>Длительность цикла эффекта.</summary>
    public double DurationSeconds
    {
        get => (double)GetValue(DurationSecondsProperty);
        set => SetValue(DurationSecondsProperty, value);
    }

    /// <summary>Слои прозрачности (Overdraw).</summary>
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
    /// Инициализирует 3D-сцену: пол-сетку, кольца спецэффекта и пул 3D-частиц.
    /// </summary>
    public VfxViewport3D()
    {
        InitializeComponent();
        BuildFloorGrid();
        BuildCenterRings();
        BuildParticlePool();
        UpdateCameraTransform();

        Loaded += (_, _) => CompositionTarget.Rendering += OnRendering;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnRendering;
    }

    /// <summary>
    /// Запускает 3D-вспышку частиц из центра сцены.
    /// </summary>
    public void TriggerBurst()
    {
        int burstCount = Math.Clamp(MaxParticles / 4, 24, 90);
        int spawned = 0;
        for (int i = 0; i < MaxPoolSize && spawned < burstCount; i++)
        {
            if (!_pool[i].Active)
            {
                ActivateParticle(i, burst: true);
                spawned++;
            }
        }
    }

    /// <summary>
    /// Реагирует на изменение HEX-цвета и мгновенно перекрашивает 3D-материалы и источник света.
    /// </summary>
    /// <param name="d">Экземпляр контрола.</param>
    /// <param name="e">Параметры изменения свойства.</param>
    private static void OnColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is VfxViewport3D viewport && e.NewValue is string hex)
        {
            viewport.ApplyColorHex(hex);
        }
    }

    /// <summary>
    /// Применяет новый цвет к материалам 3D-частиц, кольцам и точечному свету.
    /// </summary>
    /// <param name="hex">Цвет в формате #RRGGBB.</param>
    private void ApplyColorHex(string hex)
    {
        try
        {
            if (ColorConverter.ConvertFromString(hex) is Color color)
            {
                _emissiveBrush.Color = color;
                _secondaryBrush.Color = Color.FromRgb(
                    (byte)Math.Min(255, color.R + 40),
                    (byte)Math.Max(0, 255 - color.G / 2),
                    (byte)Math.Min(255, color.B + 60));
                CorePointLight.Color = color;
            }
        }
        catch
        {
            // Игнорируем промежуточный ввод HEX во время набора текста пользователем
        }
    }

    /// <summary>
    /// Создаёт 3D-сетку пола (Y = 0), как в редакторах Unity и Unreal Engine.
    /// </summary>
    private void BuildFloorGrid()
    {
        var mesh = new MeshGeometry3D();
        const double halfSize = 5.0;
        const double lineHalfWidth = 0.015;

        for (int i = -5; i <= 5; i++)
        {
            AddQuad(mesh, new Point3D(i - lineHalfWidth, 0, -halfSize), new Point3D(i + lineHalfWidth, 0, -halfSize),
                new Point3D(i + lineHalfWidth, 0, halfSize), new Point3D(i - lineHalfWidth, 0, halfSize));

            AddQuad(mesh, new Point3D(-halfSize, 0, i - lineHalfWidth), new Point3D(halfSize, 0, i - lineHalfWidth),
                new Point3D(halfSize, 0, i + lineHalfWidth), new Point3D(-halfSize, 0, i + lineHalfWidth));
        }

        var gridMaterial = new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(42, 44, 52)));
        SceneRootGroup.Children.Add(new GeometryModel3D(mesh, gridMaterial));
    }

    /// <summary>
    /// Создаёт два 3D-кольца в центре сцены (для стилей Голограмма, Портал, Глитч).
    /// </summary>
    private void BuildCenterRings()
    {
        var ringMesh = CreateRingMesh(1.45, 0.08, 36);
        var matGroup = new MaterialGroup();
        matGroup.Children.Add(new DiffuseMaterial(_emissiveBrush));
        matGroup.Children.Add(new EmissiveMaterial(_emissiveBrush));

        _primaryRingRot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
        _ringsScale = new ScaleTransform3D(1, 1, 1);

        var t1 = new Transform3DGroup();
        t1.Children.Add(_ringsScale);
        t1.Children.Add(new RotateTransform3D(_primaryRingRot));
        t1.Children.Add(new TranslateTransform3D(0, 1.35, 0));

        _primaryRingModel = new GeometryModel3D(ringMesh, matGroup)
        {
            BackMaterial = matGroup,
            Transform = t1
        };

        var ringMesh2 = CreateRingMesh(1.05, 0.06, 32);
        var matGroup2 = new MaterialGroup();
        matGroup2.Children.Add(new EmissiveMaterial(_secondaryBrush));

        _secondaryRingRot = new AxisAngleRotation3D(new Vector3D(1, 0.3, 0), 45);
        _secondaryRingMove = new TranslateTransform3D(0, 1.35, 0);

        var t2 = new Transform3DGroup();
        t2.Children.Add(_ringsScale);
        t2.Children.Add(new RotateTransform3D(_secondaryRingRot));
        t2.Children.Add(_secondaryRingMove);

        _secondaryRingModel = new GeometryModel3D(ringMesh2, matGroup2)
        {
            BackMaterial = matGroup2,
            Transform = t2
        };

        SceneRootGroup.Children.Add(_primaryRingModel);
        SceneRootGroup.Children.Add(_secondaryRingModel);
    }

    /// <summary>
    /// Предварительно создаёт пул 3D-октаэдров (частиц) для работы без аллокаций и лагов.
    /// </summary>
    private void BuildParticlePool()
    {
        var sharedMesh = CreateOctahedronMesh();
        var particleMat = new MaterialGroup();
        particleMat.Children.Add(new DiffuseMaterial(_emissiveBrush));
        particleMat.Children.Add(new EmissiveMaterial(_emissiveBrush));

        for (int i = 0; i < MaxPoolSize; i++)
        {
            var scale = new ScaleTransform3D(0, 0, 0);
            var translate = new TranslateTransform3D(0, -100, 0);
            var transformGroup = new Transform3DGroup();
            transformGroup.Children.Add(scale);
            transformGroup.Children.Add(translate);

            var model = new GeometryModel3D(sharedMesh, particleMat)
            {
                Transform = transformGroup
            };

            SceneRootGroup.Children.Add(model);

            _pool[i] = new Particle3D
            {
                Active = false,
                Scale = scale,
                Translate = translate,
                Model = model
            };
        }
    }

    /// <summary>
    /// Обновляет 3D-физику, трансформации колец, частиц и камеру на каждом кадре.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы рендеринга.</param>
    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _lastTime, 0.001, 0.05);
        _lastTime = now;

        _frameCount++;
        _fpsTimer += dt;
        if (_fpsTimer >= 0.4)
        {
            int fps = (int)Math.Round(_frameCount / _fpsTimer);
            int activeCount = 0;
            for (int i = 0; i < MaxPoolSize; i++)
            {
                if (_pool[i].Active) activeCount++;
            }

            _frameCount = 0;
            _fpsTimer = 0;
            TelemetryUpdated?.Invoke(fps, activeCount);
        }

        if (IsPaused)
        {
            return;
        }

        _simTime += dt;

        if (!_isDragging)
        {
            _cameraYaw += dt * 0.22;
            UpdateCameraTransform();
        }

        UpdateCenterRings(dt);
        UpdateParticles(dt);
    }

    /// <summary>
    /// Анимирует 3D-кольца в зависимости от выбранного стиля спецэффекта.
    /// </summary>
    /// <param name="dt">Шаг времени в секундах.</param>
    private void UpdateCenterRings(double dt)
    {
        double speed = 55.0 + ShaderComplexity * 35.0;
        switch (VisualStyle)
        {
            case VfxStyle.Hologram:
                _ringsScale.ScaleX = _ringsScale.ScaleY = _ringsScale.ScaleZ = 1.0 + Math.Sin(_simTime * 3.0) * 0.08;
                _primaryRingRot.Angle = (_primaryRingRot.Angle + speed * dt) % 360;
                _secondaryRingRot.Angle = (_secondaryRingRot.Angle - speed * 0.7 * dt) % 360;
                _secondaryRingMove.OffsetY = 0.5 + (Math.Sin(_simTime * (2.0 + ShaderComplexity * 0.5)) * 0.5 + 0.5) * 1.9;
                break;

            case VfxStyle.Portal:
                double pulse = 1.15 + Math.Sin(_simTime * (4.0 + ShaderComplexity)) * 0.14;
                _ringsScale.ScaleX = _ringsScale.ScaleY = _ringsScale.ScaleZ = pulse;
                _primaryRingRot.Angle = (_primaryRingRot.Angle + speed * 1.8 * dt) % 360;
                _secondaryRingRot.Angle = (_secondaryRingRot.Angle + speed * 2.4 * dt) % 360;
                _secondaryRingMove.OffsetY = 1.35;
                break;

            case VfxStyle.Glitch:
                double jitter = Math.Sin(_simTime * 32.0) > 0.4 ? 1.25 : 0.85;
                _ringsScale.ScaleX = jitter;
                _ringsScale.ScaleY = 0.5 + OverdrawLayers * 0.12;
                _ringsScale.ScaleZ = 1.0;
                _primaryRingRot.Angle = Math.Floor(_simTime * 8) * 37 % 360;
                _secondaryRingRot.Angle = Math.Floor(_simTime * 12) * 53 % 360;
                _secondaryRingMove.OffsetY = 1.2 + Math.Sin(_simTime * 27) * 0.45;
                break;

            case VfxStyle.Volumetric:
                _ringsScale.ScaleX = _ringsScale.ScaleZ = 1.3;
                _ringsScale.ScaleY = 0.25;
                _primaryRingRot.Angle = (_primaryRingRot.Angle + 18 * dt) % 360;
                _secondaryRingRot.Angle = 0;
                _secondaryRingMove.OffsetY = 0.25;
                break;

            default: // Sparks
                _ringsScale.ScaleX = _ringsScale.ScaleY = _ringsScale.ScaleZ = 0.35;
                _primaryRingRot.Angle = (_primaryRingRot.Angle + 40 * dt) % 360;
                _secondaryRingRot.Angle = (_secondaryRingRot.Angle - 35 * dt) % 360;
                _secondaryRingMove.OffsetY = 0.25;
                break;
        }
    }

    /// <summary>
    /// Обновляет 3D-частицы (спавн, движение в пространстве XYZ, отскок от пола).
    /// </summary>
    /// <param name="dt">Шаг времени в секундах.</param>
    private void UpdateParticles(double dt)
    {
        int targetActive = Math.Clamp(MaxParticles / 4, VisualStyle == VfxStyle.Glitch ? 20 : 12, MaxPoolSize);
        if (MaxParticles == 0 && VisualStyle != VfxStyle.Glitch)
        {
            targetActive = 0;
        }

        double rate = targetActive / Math.Max(0.4, Math.Clamp(DurationSeconds * 0.5, 0.4, 3.0));
        _spawnAccum += rate * dt;
        int toSpawn = (int)_spawnAccum;
        _spawnAccum -= toSpawn;

        for (int i = 0; i < MaxPoolSize && toSpawn > 0; i++)
        {
            if (!_pool[i].Active)
            {
                ActivateParticle(i, burst: false);
                toSpawn--;
            }
        }

        for (int i = 0; i < MaxPoolSize; i++)
        {
            if (!_pool[i].Active)
            {
                continue;
            }

            ref var p = ref _pool[i];
            p.Life -= dt;
            if (p.Life <= 0)
            {
                p.Active = false;
                p.Scale.ScaleX = p.Scale.ScaleY = p.Scale.ScaleZ = 0;
                continue;
            }

            switch (VisualStyle)
            {
                case VfxStyle.Sparks:
                    p.Vy -= 6.8 * dt;
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    p.Z += p.Vz * dt;
                    if (p.Y < 0.06)
                    {
                        p.Y = 0.06;
                        p.Vy = Math.Abs(p.Vy) * 0.48;
                        p.Vx *= 0.82;
                        p.Vz *= 0.82;
                    }
                    break;

                case VfxStyle.Portal:
                    double swirl = 2.6 + ShaderComplexity * 0.7;
                    double nx = -p.Z * swirl - p.X * 0.7;
                    double nz = p.X * swirl - p.Z * 0.7;
                    p.X += nx * dt;
                    p.Z += nz * dt;
                    p.Y += (1.35 - p.Y) * 0.8 * dt + Math.Sin(_simTime * 4 + i) * 0.3 * dt;
                    break;

                case VfxStyle.Hologram:
                    p.Y += (0.8 + ShaderComplexity * 0.25) * dt;
                    double angle = dt * 1.4;
                    double rx = p.X * Math.Cos(angle) - p.Z * Math.Sin(angle);
                    double rz = p.X * Math.Sin(angle) + p.Z * Math.Cos(angle);
                    p.X = rx;
                    p.Z = rz;
                    break;

                case VfxStyle.Volumetric:
                    p.Y += (0.55 + _rng.NextDouble() * 0.25) * dt;
                    p.X += Math.Sin(_simTime + i) * 0.35 * dt;
                    p.Z += Math.Cos(_simTime + i) * 0.35 * dt;
                    break;

                case VfxStyle.Glitch:
                    if (_rng.NextDouble() < 0.2)
                    {
                        p.X += (_rng.NextDouble() - 0.5) * 0.8;
                    }
                    p.Y += p.Vy * dt;
                    break;
            }

            double lifeRatio = Math.Clamp(p.Life / p.MaxLife, 0, 1);
            double s = p.BaseScale * Math.Sin(lifeRatio * Math.PI);
            p.Scale.ScaleX = VisualStyle == VfxStyle.Glitch ? s * 3.2 : s;
            p.Scale.ScaleY = VisualStyle == VfxStyle.Volumetric ? s * 1.6 : s;
            p.Scale.ScaleZ = s;

            p.Translate.OffsetX = p.X;
            p.Translate.OffsetY = p.Y;
            p.Translate.OffsetZ = p.Z;
        }
    }

    /// <summary>
    /// Активирует свободную 3D-частицу из пула с начальной позицией и скоростью под стиль.
    /// </summary>
    /// <param name="index">Индекс частицы в пуле.</param>
    /// <param name="burst">Признак взрывного импульса.</param>
    private void ActivateParticle(int index, bool burst)
    {
        ref var p = ref _pool[index];
        p.Active = true;
        p.MaxLife = Math.Clamp(DurationSeconds * 0.55, 0.45, 3.0) * (0.65 + _rng.NextDouble() * 0.55);
        p.Life = p.MaxLife;

        double theta = _rng.NextDouble() * Math.PI * 2.0;
        double radius = VisualStyle switch
        {
            VfxStyle.Portal => 1.2 + _rng.NextDouble() * 1.4,
            VfxStyle.Hologram => 1.1 + _rng.NextDouble() * 0.5,
            VfxStyle.Volumetric => _rng.NextDouble() * 2.4,
            VfxStyle.Glitch => (_rng.NextDouble() - 0.5) * 3.0,
            _ => burst ? 0.15 : 0.25
        };

        p.X = Math.Cos(theta) * radius;
        p.Z = Math.Sin(theta) * radius;
        p.Y = VisualStyle == VfxStyle.Sparks ? 0.25 : (0.3 + _rng.NextDouble() * 2.0);

        double speed = (burst ? 4.4 : 2.5) + _rng.NextDouble() * (1.8 + ShaderComplexity * 0.45);
        p.Vx = Math.Cos(theta) * speed;
        p.Vz = Math.Sin(theta) * speed;
        p.Vy = VisualStyle == VfxStyle.Sparks ? (burst ? 4.8 : 3.2) + _rng.NextDouble() * 2.8 : (_rng.NextDouble() - 0.5) * 0.8;

        p.BaseScale = VisualStyle == VfxStyle.Volumetric
            ? 0.18 + OverdrawLayers * 0.04
            : 0.07 + OverdrawLayers * 0.018;
    }

    /// <summary>
    /// Пересчитывает положение и направление 3D-камеры по сферическим координатам.
    /// </summary>
    private void UpdateCameraTransform()
    {
        double targetY = 1.15;
        double x = _cameraDistance * Math.Cos(_cameraPitch) * Math.Sin(_cameraYaw);
        double y = targetY + _cameraDistance * Math.Sin(_cameraPitch);
        double z = _cameraDistance * Math.Cos(_cameraPitch) * Math.Cos(_cameraYaw);

        OrbitCamera.Position = new Point3D(x, y, z);
        OrbitCamera.LookDirection = new Vector3D(-x, targetY - y, -z);
    }

    /// <summary>Начинает вращение 3D-камеры при нажатии ЛКМ.</summary>
    private void RootGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _lastMousePos = e.GetPosition(RootGrid);
        RootGrid.CaptureMouse();
    }

    /// <summary>Завершает вращение 3D-камеры.</summary>
    private void RootGrid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        RootGrid.ReleaseMouseCapture();
    }

    /// <summary>Вращает 3D-камеру вслед за движением мыши.</summary>
    private void RootGrid_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging)
        {
            return;
        }

        Point current = e.GetPosition(RootGrid);
        Vector delta = current - _lastMousePos;
        _lastMousePos = current;

        _cameraYaw -= delta.X * 0.01;
        _cameraPitch = Math.Clamp(_cameraPitch + delta.Y * 0.01, 0.05, 1.35);
        UpdateCameraTransform();
    }

    /// <summary>Приближает или отдаляет 3D-камеру колесом мыши.</summary>
    private void RootGrid_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        _cameraDistance = Math.Clamp(_cameraDistance - e.Delta * 0.004, 3.8, 16.0);
        UpdateCameraTransform();
    }

    /// <summary>Создаёт 3D-меш октаэдра (алмазной частицы).</summary>
    private static MeshGeometry3D CreateOctahedronMesh()
    {
        var mesh = new MeshGeometry3D();
        Point3D top = new(0, 1, 0), bottom = new(0, -1, 0);
        Point3D left = new(-1, 0, 0), right = new(1, 0, 0);
        Point3D front = new(0, 0, 1), back = new(0, 0, -1);

        mesh.Positions = new Point3DCollection { top, bottom, left, right, front, back };
        mesh.TriangleIndices = new Int32Collection
        {
            0,4,3, 0,3,5, 0,5,2, 0,2,4,
            1,3,4, 1,5,3, 1,2,5, 1,4,2
        };
        return mesh;
    }

    /// <summary>Создаёт 3D-меш плоского кольца заданного радиуса и толщины.</summary>
    private static MeshGeometry3D CreateRingMesh(double radius, double thickness, int segments)
    {
        var mesh = new MeshGeometry3D();
        double inner = Math.Max(0.1, radius - thickness);
        double outer = radius + thickness;

        for (int i = 0; i < segments; i++)
        {
            double a0 = (i / (double)segments) * Math.PI * 2.0;
            double a1 = ((i + 1) / (double)segments) * Math.PI * 2.0;

            Point3D p0 = new(Math.Cos(a0) * inner, 0, Math.Sin(a0) * inner);
            Point3D p1 = new(Math.Cos(a0) * outer, 0, Math.Sin(a0) * outer);
            Point3D p2 = new(Math.Cos(a1) * outer, 0, Math.Sin(a1) * outer);
            Point3D p3 = new(Math.Cos(a1) * inner, 0, Math.Sin(a1) * inner);
            AddQuad(mesh, p0, p1, p2, p3);
        }

        return mesh;
    }

    /// <summary>Добавляет четырёхугольник (два треугольника) в 3D-меш.</summary>
    private static void AddQuad(MeshGeometry3D mesh, Point3D p0, Point3D p1, Point3D p2, Point3D p3)
    {
        int start = mesh.Positions.Count;
        mesh.Positions.Add(p0);
        mesh.Positions.Add(p1);
        mesh.Positions.Add(p2);
        mesh.Positions.Add(p3);
        mesh.TriangleIndices.Add(start);
        mesh.TriangleIndices.Add(start + 1);
        mesh.TriangleIndices.Add(start + 2);
        mesh.TriangleIndices.Add(start);
        mesh.TriangleIndices.Add(start + 2);
        mesh.TriangleIndices.Add(start + 3);
    }
}
