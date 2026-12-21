using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Serilog;
using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;
using VfxManager.Core.Services;
using VfxManager.Wpf.Services;

namespace VfxManager.Wpf.ViewModels;

/// <summary>
/// Элемент списка пресетов для отображения в каталоге с предрасчитанной нагрузкой.
/// </summary>
public class PresetListItem
{
    /// <summary>Модель пресета.</summary>
    public VfxPreset Preset { get; }

    /// <summary>Отчёт производительности для отображения бейджа.</summary>
    public PerformanceReport Report { get; }

    /// <summary>Идентификатор пресета.</summary>
    public int Id => Preset.Id;

    /// <summary>Название спецэффекта.</summary>
    public string Name => Preset.Name;

    /// <summary>Краткая подпись движка.</summary>
    public string EngineLabel => MainViewModel.FormatEngine(Preset.Engine);

    /// <summary>Краткая подпись платформы.</summary>
    public string PlatformLabel => MainViewModel.FormatPlatform(Preset.Platform);

    /// <summary>Краткая подпись категории.</summary>
    public string CategoryLabel => MainViewModel.FormatCategory(Preset.Category);

    /// <summary>Текст процента нагрузки.</summary>
    public string LoadBadgeText => $"{Report.LoadPercent:0.#}%";

    /// <summary>Цвет бейджа нагрузки в необруталистской палитре.</summary>
    public Brush LoadBadgeBrush => Report.Level switch
    {
        LoadLevel.Low => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B8FF00")),
        LoadLevel.Medium => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFD000")),
        _ => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF2E88"))
    };

    /// <summary>Цвет текста на бейдже нагрузки.</summary>
    public Brush LoadBadgeForeground => Report.Level == LoadLevel.High
        ? Brushes.White
        : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#111111"));

    /// <summary>
    /// Инициализирует элемент списка каталога.
    /// </summary>
    /// <param name="preset">Пресет спецэффекта.</param>
    /// <param name="report">Расчётный отчёт о производительности.</param>
    public PresetListItem(VfxPreset preset, PerformanceReport report)
    {
        Preset = preset;
        Report = report;
    }
}

/// <summary>
/// Главная ViewModel десктоп-приложения VFX Preset Manager (паттерн MVVM).
/// </summary>
public class MainViewModel : BaseViewModel
{
    private readonly IVfxApiClient _apiClient;
    private readonly IPresetValidator _validator;
    private readonly IPerformanceEvaluator _evaluator;
    private readonly IVfxCodeGenerator _codeGenerator;
    private readonly IVfxTextureGenerator _textureGenerator;
    private readonly IAppStateService _stateService;
    private readonly LocalApiBootstrapper _apiBootstrapper;

    private PresetListItem? _selectedItem;
    private string _searchText = string.Empty;
    private VfxCategory? _filterCategory;
    private EngineType? _filterEngine;
    private TargetPlatform? _filterPlatform;

    private int _editId;
    private string _editName = string.Empty;
    private VfxCategory _editCategory = VfxCategory.Particles;
    private EngineType _editEngine = EngineType.UnityUrp;
    private TargetPlatform _editPlatform = TargetPlatform.VrHeadset;
    private string _editMaxParticlesText = "250";
    private string _editDurationText = "2.5";
    private string _editOverdrawText = "2";
    private int _editShaderComplexity = 2;
    private string _editPrimaryColorHex = "#B8FF00";
    private VfxStyle _editVisualStyle = VfxStyle.Sparks;
    private string _editPreviewMediaPath = string.Empty;
    private string _editSourceAssetPath = string.Empty;
    private BitmapSource? _previewImageSource;
    private Uri? _previewVideoUri;
    private bool _hasVideoPreview;
    private string _previewModeLabel = "ПРОЦЕДУРНАЯ PNG-МАСКА 512×512";
    private string _editTags = string.Empty;
    private string _editNotes = string.Empty;

    private double _loadPercent;
    private string _loadLevelLabel = "НИЗКАЯ";
    private string _platformBudgetSummary = string.Empty;
    private string _recommendationText = string.Empty;
    private Brush _loadMeterBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B8FF00"));

    private string _statusMessage = "Готово к работе.";
    private string _validationErrorText = string.Empty;
    private bool _hasValidationError;
    private bool _canUndo;
    private bool _isApiConnected;
    private bool _isBusy;
    private bool _isRestoringState;

    /// <summary>
    /// Инициализирует главную ViewModel со всеми необходимыми зависимостями через DI.
    /// </summary>
    /// <param name="apiClient">Клиент локального REST API.</param>
    /// <param name="validator">Валидатор параметров пресета.</param>
    /// <param name="evaluator">Калькулятор нагрузки на платформу.</param>
    /// <param name="codeGenerator">Генератор кода для Unity и Unreal Engine 5.</param>
    /// <param name="textureGenerator">Генератор процедурных 512x512 PNG-масок VFX.</param>
    /// <param name="stateService">Сервис сохранения состояния UI.</param>
    /// <param name="apiBootstrapper">Загрузчик локального API.</param>
    public MainViewModel(
        IVfxApiClient apiClient,
        IPresetValidator validator,
        IPerformanceEvaluator evaluator,
        IVfxCodeGenerator codeGenerator,
        IVfxTextureGenerator textureGenerator,
        IAppStateService stateService,
        LocalApiBootstrapper apiBootstrapper)
    {
        _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _codeGenerator = codeGenerator ?? throw new ArgumentNullException(nameof(codeGenerator));
        _textureGenerator = textureGenerator ?? throw new ArgumentNullException(nameof(textureGenerator));
        _stateService = stateService ?? throw new ArgumentNullException(nameof(stateService));
        _apiBootstrapper = apiBootstrapper ?? throw new ArgumentNullException(nameof(apiBootstrapper));

        Presets = new ObservableCollection<PresetListItem>();

        CategoryOptions =
        [
            new DisplayOption<VfxCategory>(VfxCategory.Particles, "Частицы"),
            new DisplayOption<VfxCategory>(VfxCategory.Shader, "Шейдер"),
            new DisplayOption<VfxCategory>(VfxCategory.Lighting, "Освещение"),
            new DisplayOption<VfxCategory>(VfxCategory.PostProcessing, "Постобработка"),
            new DisplayOption<VfxCategory>(VfxCategory.Combined, "Комбинированный")
        ];

        EngineOptions =
        [
            new DisplayOption<EngineType>(EngineType.UnityUrp, "Unity (URP)"),
            new DisplayOption<EngineType>(EngineType.UnityHdrp, "Unity (HDRP)"),
            new DisplayOption<EngineType>(EngineType.UnrealEngine5, "Unreal Engine 5 (Niagara)")
        ];

        PlatformOptions =
        [
            new DisplayOption<TargetPlatform>(TargetPlatform.MobileAr, "Телефон (Mobile / AR)"),
            new DisplayOption<TargetPlatform>(TargetPlatform.PcConsoleGames, "Игры (PC / Консоли)"),
            new DisplayOption<TargetPlatform>(TargetPlatform.VrHeadset, "Шлем (VR)")
        ];

        StyleOptions =
        [
            new DisplayOption<VfxStyle>(VfxStyle.Sparks, "Искры / Всплеск"),
            new DisplayOption<VfxStyle>(VfxStyle.Hologram, "Голограмма"),
            new DisplayOption<VfxStyle>(VfxStyle.Portal, "Портал / Воронка"),
            new DisplayOption<VfxStyle>(VfxStyle.Volumetric, "Объёмный / Туман"),
            new DisplayOption<VfxStyle>(VfxStyle.Glitch, "Кибер-глитч")
        ];

        CategoryFilterOptions = [new DisplayOption<VfxCategory?>(null, "Все категории"), .. CategoryOptions.Select(o => new DisplayOption<VfxCategory?>(o.Value, o.Label))];
        EngineFilterOptions = [new DisplayOption<EngineType?>(null, "Все движки"), .. EngineOptions.Select(o => new DisplayOption<EngineType?>(o.Value, o.Label))];
        PlatformFilterOptions = [new DisplayOption<TargetPlatform?>(null, "Все платформы"), .. PlatformOptions.Select(o => new DisplayOption<TargetPlatform?>(o.Value, o.Label))];

        RefreshCommand = new AsyncRelayCommand(() => LoadPresetsAsync());
        NewPresetCommand = new RelayCommand(StartNewPreset);
        SavePresetCommand = new AsyncRelayCommand(SavePresetAsync);
        DeletePresetCommand = new AsyncRelayCommand(DeleteSelectedPresetAsync, () => SelectedItem is not null);
        UndoCommand = new AsyncRelayCommand(UndoAsync, () => CanUndo);
        ResetFiltersCommand = new AsyncRelayCommand(ResetFiltersAsync);
        ExportJsonCommand = new RelayCommand(ExportPresetsToJson);
        ImportJsonCommand = new AsyncRelayCommand(ImportPresetsFromJsonAsync);
        ImportEngineCodeCommand = new AsyncRelayCommand(ImportFromEngineCodeAsync);
        ScanFolderCommand = new AsyncRelayCommand(ScanProjectFolderAsync);
        ExportPngMaskCommand = new RelayCommand(ExportProceduralPngMask);
        ExportEngineBundleCommand = new RelayCommand(ExportEngineBundleOneClick);
        AttachPreviewMediaCommand = new RelayCommand(AttachPreviewMedia);
        ClearPreviewMediaCommand = new RelayCommand(ClearPreviewMedia);
        OpenSwaggerCommand = new RelayCommand(OpenSwaggerInBrowser);

        RecalculatePreviewEvaluation();
        RefreshPreviewAsset();
    }

    /// <summary>Коллекция отображаемых пресетов каталога.</summary>
    public ObservableCollection<PresetListItem> Presets { get; }

    /// <summary>Варианты категорий для редактора.</summary>
    public List<DisplayOption<VfxCategory>> CategoryOptions { get; }

    /// <summary>Варианты движков для редактора.</summary>
    public List<DisplayOption<EngineType>> EngineOptions { get; }

    /// <summary>Варианты платформ для редактора.</summary>
    public List<DisplayOption<TargetPlatform>> PlatformOptions { get; }

    /// <summary>Варианты 3D-стилей для редактора.</summary>
    public List<DisplayOption<VfxStyle>> StyleOptions { get; }

    /// <summary>Команда импорта пресета из кода Unity (.cs) или Unreal Engine 5 (.hlsl).</summary>
    public AsyncRelayCommand ImportEngineCodeCommand { get; }

    /// <summary>Команда автоматического сканирования папки с проектами Unity/UE5.</summary>
    public AsyncRelayCommand ScanFolderCommand { get; }

    /// <summary>Команда экспорта процедурной 512x512 PNG-маски с прозрачностью.</summary>
    public RelayCommand ExportPngMaskCommand { get; }

    /// <summary>Команда экспорта готового пакета (PNG-маска + скрипт/HLSL) в Unity или UE5 за 1 клик.</summary>
    public RelayCommand ExportEngineBundleCommand { get; }

    /// <summary>Команда прикрепления видео (.mp4) или изображения (.png/.jpg) к эффекту.</summary>
    public RelayCommand AttachPreviewMediaCommand { get; }

    /// <summary>Команда сброса прикреплённого медиа обратно на процедурную PNG-маску.</summary>
    public RelayCommand ClearPreviewMediaCommand { get; }

    /// <summary>Текущее растровое изображение превью (процедурная PNG-маска или прикреплённая картинка).</summary>
    public BitmapSource? PreviewImageSource
    {
        get => _previewImageSource;
        private set => SetProperty(ref _previewImageSource, value);
    }

    /// <summary>URI прикреплённого видеофайла (.mp4 / .wmv).</summary>
    public Uri? PreviewVideoUri
    {
        get => _previewVideoUri;
        private set => SetProperty(ref _previewVideoUri, value);
    }

    /// <summary>Признак отображения видеоплеера вместо растрового изображения.</summary>
    public bool HasVideoPreview
    {
        get => _hasVideoPreview;
        private set
        {
            if (SetProperty(ref _hasVideoPreview, value))
            {
                OnPropertyChanged(nameof(HasImagePreview));
            }
        }
    }

    /// <summary>Признак отображения растрового превью (PNG-маска или картинка).</summary>
    public bool HasImagePreview => !HasVideoPreview;

    /// <summary>Текстовая метка текущего режима превью.</summary>
    public string PreviewModeLabel
    {
        get => _previewModeLabel;
        private set => SetProperty(ref _previewModeLabel, value);
    }

    /// <summary>Варианты фильтра категорий.</summary>
    public List<DisplayOption<VfxCategory?>> CategoryFilterOptions { get; }

    /// <summary>Варианты фильтра движков.</summary>
    public List<DisplayOption<EngineType?>> EngineFilterOptions { get; }

    /// <summary>Варианты фильтра платформ.</summary>
    public List<DisplayOption<TargetPlatform?>> PlatformFilterOptions { get; }

    /// <summary>Команда обновления списка пресетов.</summary>
    public AsyncRelayCommand RefreshCommand { get; }

    /// <summary>Команда подготовки формы для нового пресета.</summary>
    public RelayCommand NewPresetCommand { get; }

    /// <summary>Команда сохранения нового или изменённого пресета.</summary>
    public AsyncRelayCommand SavePresetCommand { get; }

    /// <summary>Команда удаления выбранного пресета.</summary>
    public AsyncRelayCommand DeletePresetCommand { get; }

    /// <summary>Команда отмены последнего изменения (паттерн «Хранитель»).</summary>
    public AsyncRelayCommand UndoCommand { get; }

    /// <summary>Команда сброса всех фильтров поиска.</summary>
    public AsyncRelayCommand ResetFiltersCommand { get; }

    /// <summary>Команда экспорта текущего каталога в JSON.</summary>
    public RelayCommand ExportJsonCommand { get; }

    /// <summary>Команда импорта пресетов из JSON-файла.</summary>
    public AsyncRelayCommand ImportJsonCommand { get; }

    /// <summary>Команда открытия Swagger UI в браузере.</summary>
    public RelayCommand OpenSwaggerCommand { get; }

    /// <summary>Выбранный элемент каталога.</summary>
    public PresetListItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (SetProperty(ref _selectedItem, value))
            {
                if (value is not null)
                {
                    LoadIntoEditor(value.Preset);
                }

                DeletePresetCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(EditorHeaderText));
            }
        }
    }

    /// <summary>Заголовок правой панели редактора.</summary>
    public string EditorHeaderText => _editId == 0 ? "INSPECTOR.VFX // НОВЫЙ ПРЕСЕТ" : $"INSPECTOR.VFX // ID #{_editId:000}";

    /// <summary>Строка поиска по каталогу.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value) && !_isRestoringState)
            {
                _ = LoadPresetsAsync();
            }
        }
    }

    /// <summary>Активный фильтр категории.</summary>
    public VfxCategory? FilterCategory
    {
        get => _filterCategory;
        set
        {
            if (SetProperty(ref _filterCategory, value) && !_isRestoringState)
            {
                _ = LoadPresetsAsync();
            }
        }
    }

    /// <summary>Активный фильтр движка.</summary>
    public EngineType? FilterEngine
    {
        get => _filterEngine;
        set
        {
            if (SetProperty(ref _filterEngine, value) && !_isRestoringState)
            {
                _ = LoadPresetsAsync();
            }
        }
    }

    /// <summary>Активный фильтр целевой платформы.</summary>
    public TargetPlatform? FilterPlatform
    {
        get => _filterPlatform;
        set
        {
            if (SetProperty(ref _filterPlatform, value) && !_isRestoringState)
            {
                _ = LoadPresetsAsync();
            }
        }
    }

    /// <summary>Редактируемое название эффекта.</summary>
    public string EditName
    {
        get => _editName;
        set { if (SetProperty(ref _editName, value)) ClearValidationError(); }
    }

    /// <summary>Редактируемая категория.</summary>
    public VfxCategory EditCategory
    {
        get => _editCategory;
        set { if (SetProperty(ref _editCategory, value)) RecalculatePreviewEvaluation(); }
    }

    /// <summary>Редактируемый движок.</summary>
    public EngineType EditEngine
    {
        get => _editEngine;
        set { if (SetProperty(ref _editEngine, value)) RecalculatePreviewEvaluation(); }
    }

    /// <summary>Редактируемая целевая платформа.</summary>
    public TargetPlatform EditPlatform
    {
        get => _editPlatform;
        set { if (SetProperty(ref _editPlatform, value)) RecalculatePreviewEvaluation(); }
    }

    /// <summary>Текстовое поле максимального числа частиц.</summary>
    public string EditMaxParticlesText
    {
        get => _editMaxParticlesText;
        set
        {
            if (SetProperty(ref _editMaxParticlesText, value))
            {
                OnPropertyChanged(nameof(PreviewMaxParticles));
                RecalculatePreviewEvaluation();
            }
        }
    }

    /// <summary>Текстовое поле длительности эффекта.</summary>
    public string EditDurationText
    {
        get => _editDurationText;
        set
        {
            if (SetProperty(ref _editDurationText, value))
            {
                OnPropertyChanged(nameof(PreviewDurationSeconds));
                RecalculatePreviewEvaluation();
            }
        }
    }

    /// <summary>Текстовое поле количества слоёв прозрачности.</summary>
    public string EditOverdrawText
    {
        get => _editOverdrawText;
        set
        {
            if (SetProperty(ref _editOverdrawText, value))
            {
                OnPropertyChanged(nameof(PreviewOverdrawLayers));
                RecalculatePreviewEvaluation();
                RefreshPreviewAsset();
            }
        }
    }

    /// <summary>Числовое значение частиц для живого рендера вьюпорта.</summary>
    public int PreviewMaxParticles =>
        int.TryParse(EditMaxParticlesText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? Math.Clamp(v, 0, 500_000)
            : 120;

    /// <summary>Числовое значение длительности для живого рендера вьюпорта.</summary>
    public double PreviewDurationSeconds =>
        double.TryParse(EditDurationText.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0
            ? Math.Clamp(v, 0.2, 300)
            : 2.0;

    /// <summary>Числовое значение слоёв прозрачности для живого рендера вьюпорта.</summary>
    public int PreviewOverdrawLayers =>
        int.TryParse(EditOverdrawText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? Math.Clamp(v, 0, 32)
            : 2;

    /// <summary>Сложность шейдера от 1 до 5.</summary>
    public int EditShaderComplexity
    {
        get => _editShaderComplexity;
        set
        {
            if (SetProperty(ref _editShaderComplexity, value))
            {
                RecalculatePreviewEvaluation();
                RefreshPreviewAsset();
            }
        }
    }

    /// <summary>Основной HEX-цвет спецэффекта для генерации PNG-маски и экспорта.</summary>
    public string EditPrimaryColorHex
    {
        get => _editPrimaryColorHex;
        set
        {
            if (SetProperty(ref _editPrimaryColorHex, value))
            {
                ClearValidationError();
                RefreshPreviewAsset();
            }
        }
    }

    /// <summary>Визуальный стиль спецэффекта.</summary>
    public VfxStyle EditVisualStyle
    {
        get => _editVisualStyle;
        set
        {
            if (SetProperty(ref _editVisualStyle, value))
            {
                RefreshPreviewAsset();
            }
        }
    }

    /// <summary>Теги пресета.</summary>
    public string EditTags
    {
        get => _editTags;
        set => SetProperty(ref _editTags, value);
    }

    /// <summary>Технические заметки.</summary>
    public string EditNotes
    {
        get => _editNotes;
        set => SetProperty(ref _editNotes, value);
    }

    /// <summary>Текущий расчётный процент нагрузки.</summary>
    public double LoadPercent
    {
        get => _loadPercent;
        private set
        {
            if (SetProperty(ref _loadPercent, value))
            {
                OnPropertyChanged(nameof(LoadPercentClamped));
                OnPropertyChanged(nameof(LoadPercentText));
            }
        }
    }

    /// <summary>Значение процента нагрузки, ограниченное диапазоном [0..100] для шкалы.</summary>
    public double LoadPercentClamped => Math.Clamp(LoadPercent, 0, 100);

    /// <summary>Текстовое отображение процента нагрузки.</summary>
    public string LoadPercentText => $"{LoadPercent:0.#}%";

    /// <summary>Текстовая метка уровня нагрузки.</summary>
    public string LoadLevelLabel
    {
        get => _loadLevelLabel;
        private set => SetProperty(ref _loadLevelLabel, value);
    }

    /// <summary>Описание лимитов выбранной платформы.</summary>
    public string PlatformBudgetSummary
    {
        get => _platformBudgetSummary;
        private set => SetProperty(ref _platformBudgetSummary, value);
    }

    /// <summary>Текст рекомендации по оптимизации.</summary>
    public string RecommendationText
    {
        get => _recommendationText;
        private set => SetProperty(ref _recommendationText, value);
    }

    /// <summary>Цвет шкалы нагрузки.</summary>
    public Brush LoadMeterBrush
    {
        get => _loadMeterBrush;
        private set => SetProperty(ref _loadMeterBrush, value);
    }

    /// <summary>Сообщение в строке состояния.</summary>
    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    /// <summary>Текст ошибки валидации в редакторе.</summary>
    public string ValidationErrorText
    {
        get => _validationErrorText;
        private set => SetProperty(ref _validationErrorText, value);
    }

    /// <summary>Признак отображения блока ошибки валидации.</summary>
    public bool HasValidationError
    {
        get => _hasValidationError;
        private set => SetProperty(ref _hasValidationError, value);
    }

    /// <summary>Признак доступности отмены последнего изменения.</summary>
    public bool CanUndo
    {
        get => _canUndo;
        private set
        {
            if (SetProperty(ref _canUndo, value))
            {
                UndoCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Признак активного подключения к локальному API.</summary>
    public bool IsApiConnected
    {
        get => _isApiConnected;
        private set
        {
            if (SetProperty(ref _isApiConnected, value))
            {
                OnPropertyChanged(nameof(ApiStatusLabel));
            }
        }
    }

    /// <summary>Текстовый бейдж подключения к API.</summary>
    public string ApiStatusLabel => IsApiConnected ? "API: ONLINE (5178)" : "API: OFFLINE";

    /// <summary>Признак выполнения асинхронной операции.</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    /// <summary>Счётчик отображаемых пресетов.</summary>
    public string PresetsCountLabel => $"ВСЕГО: {Presets.Count}";

    /// <summary>
    /// Выполняет стартовую инициализацию: поднимает API, восстанавливает фильтры и загружает каталог.
    /// </summary>
    /// <returns>Восстановленный снимок состояния окна.</returns>
    public async Task<UiStateSnapshot> InitializeAsync()
    {
        IsBusy = true;
        StatusMessage = "Подключение к локальному API...";

        var savedState = _stateService.Load();
        _isRestoringState = true;
        SearchText = savedState.SearchText;
        FilterCategory = savedState.SelectedCategoryFilter;
        FilterEngine = savedState.SelectedEngineFilter;
        FilterPlatform = savedState.SelectedPlatformFilter;
        _isRestoringState = false;

        try
        {
            IsApiConnected = await _apiBootstrapper.EnsureApiRunningAsync(_apiClient);
            if (!IsApiConnected)
            {
                StatusMessage = "Не удалось подключиться к VfxManager.Api (http://localhost:5178). Запустите проект API.";
                return savedState;
            }

            await LoadPresetsAsync(savedState.LastSelectedPresetId);
            StatusMessage = "Каталог синхронизирован с SQLite через API.";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка инициализации MainViewModel");
            StatusMessage = $"Ошибка запуска: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }

        return savedState;
    }

    /// <summary>
    /// Сохраняет текущее состояние фильтров, выбранного пресета и размеров окна.
    /// </summary>
    /// <param name="windowWidth">Текущая ширина окна.</param>
    /// <param name="windowHeight">Текущая высота окна.</param>
    public void SaveUiState(double windowWidth, double windowHeight)
    {
        try
        {
            _stateService.Save(new UiStateSnapshot
            {
                SearchText = SearchText,
                SelectedCategoryFilter = FilterCategory,
                SelectedEngineFilter = FilterEngine,
                SelectedPlatformFilter = FilterPlatform,
                LastSelectedPresetId = SelectedItem?.Id,
                WindowWidth = windowWidth,
                WindowHeight = windowHeight
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Не удалось сохранить app_state.json");
        }
    }

    /// <summary>
    /// Загружает список пресетов с сервера API с учётом текущих фильтров.
    /// </summary>
    /// <param name="selectId">Необязательный ID пресета для повторного выделения.</param>
    public async Task LoadPresetsAsync(int? selectId = null)
    {
        try
        {
            IsBusy = true;
            var status = await _apiClient.GetStatusAsync();
            IsApiConnected = status is not null;
            if (!IsApiConnected)
            {
                StatusMessage = "Нет связи с API. Нажмите «Обновить» после запуска сервера.";
                return;
            }

            CanUndo = status!.CanUndo;
            int? targetId = selectId ?? SelectedItem?.Id;

            var filter = new PresetFilter
            {
                SearchText = SearchText,
                Category = FilterCategory,
                Engine = FilterEngine,
                Platform = FilterPlatform
            };

            var items = await _apiClient.GetPresetsAsync(filter);
            Presets.Clear();
            foreach (var preset in items)
            {
                Presets.Add(new PresetListItem(preset, _evaluator.Evaluate(preset)));
            }

            OnPropertyChanged(nameof(PresetsCountLabel));

            if (targetId.HasValue)
            {
                SelectedItem = Presets.FirstOrDefault(p => p.Id == targetId.Value) ?? Presets.FirstOrDefault();
            }
            else if (SelectedItem is null && Presets.Count > 0)
            {
                SelectedItem = Presets[0];
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка загрузки пресетов из API");
            StatusMessage = $"Ошибка загрузки: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Подготавливает форму редактора к созданию нового пресета.
    /// </summary>
    public void StartNewPreset()
    {
        SelectedItem = null;
        _editId = 0;
        EditName = string.Empty;
        EditCategory = VfxCategory.Particles;
        EditEngine = EngineType.UnityUrp;
        EditPlatform = TargetPlatform.VrHeadset;
        EditMaxParticlesText = "250";
        EditDurationText = "2.5";
        EditOverdrawText = "2";
        EditShaderComplexity = 2;
        EditPrimaryColorHex = "#B8FF00";
        EditVisualStyle = VfxStyle.Sparks;
        _editPreviewMediaPath = string.Empty;
        _editSourceAssetPath = string.Empty;
        EditTags = string.Empty;
        EditNotes = string.Empty;
        ClearValidationError();
        OnPropertyChanged(nameof(EditorHeaderText));
        RecalculatePreviewEvaluation();
        RefreshPreviewAsset();
        StatusMessage = "Режим создания нового пресета.";
    }

    /// <summary>
    /// Валидирует поля редактора и сохраняет пресет через REST API.
    /// </summary>
    public async Task SavePresetAsync()
    {
        if (!TryBuildPresetFromEditor(out var preset, out string parseError))
        {
            ShowValidationError(parseError);
            return;
        }

        var validation = _validator.Validate(preset);
        if (!validation.IsValid)
        {
            ShowValidationError(string.Join("\n", validation.Errors));
            return;
        }

        try
        {
            IsBusy = true;
            ClearValidationError();

            OperationResult<VfxPreset> result = _editId == 0
                ? await _apiClient.CreatePresetAsync(preset)
                : await _apiClient.UpdatePresetAsync(preset);

            if (!result.IsSuccess)
            {
                string errorText = result.ValidationErrors.Count > 0
                    ? string.Join("\n", result.ValidationErrors)
                    : result.ErrorMessage ?? "Ошибка сохранения.";
                ShowValidationError(errorText);
                return;
            }

            Log.Information("Пресет «{Name}» (ID={Id}) сохранён", result.Data!.Name, result.Data.Id);
            await LoadPresetsAsync(result.Data.Id);
            StatusMessage = $"Пресет «{result.Data.Name}» сохранён в SQLite.";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка сохранения пресета");
            ShowValidationError($"Ошибка соединения с API: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Удаляет выбранный пресет через REST API.
    /// </summary>
    public async Task DeleteSelectedPresetAsync()
    {
        if (SelectedItem is null)
        {
            return;
        }

        string removedName = SelectedItem.Name;
        int removedId = SelectedItem.Id;

        try
        {
            IsBusy = true;
            var result = await _apiClient.DeletePresetAsync(removedId);
            if (!result.IsSuccess)
            {
                ShowValidationError(result.ErrorMessage ?? "Не удалось удалить пресет.");
                return;
            }

            Log.Information("Пресет «{Name}» (ID={Id}) удалён", removedName, removedId);
            SelectedItem = null;
            await LoadPresetsAsync();
            if (Presets.Count == 0)
            {
                StartNewPreset();
            }

            StatusMessage = $"Удалён пресет «{removedName}». Доступна отмена (Undo).";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка удаления пресета ID={Id}", removedId);
            StatusMessage = $"Ошибка удаления: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Выполняет отмену последнего изменения каталога (паттерн «Хранитель»).
    /// </summary>
    public async Task UndoAsync()
    {
        try
        {
            IsBusy = true;
            var result = await _apiClient.UndoAsync();
            if (!result.IsSuccess)
            {
                StatusMessage = result.ErrorMessage ?? "Нет действий для отмены.";
                return;
            }

            await LoadPresetsAsync();
            StatusMessage = result.Data!.Message;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка операции Undo");
            StatusMessage = $"Ошибка отмены: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Сбрасывает все фильтры и обновляет список пресетов.
    /// </summary>
    public async Task ResetFiltersAsync()
    {
        _isRestoringState = true;
        SearchText = string.Empty;
        FilterCategory = null;
        FilterEngine = null;
        FilterPlatform = null;
        _isRestoringState = false;

        await LoadPresetsAsync();
        StatusMessage = "Фильтры сброшены.";
    }

    /// <summary>
    /// Экспортирует текущий список пресетов в выбранный JSON-файл.
    /// </summary>
    public void ExportPresetsToJson()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON файлы (*.json)|*.json",
            FileName = "vfx_presets_export.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var data = Presets.Select(p => p.Preset).ToList();
            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dialog.FileName, json);
            StatusMessage = $"Экспортировано пресетов: {data.Count} → {Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка экспорта JSON");
            StatusMessage = $"Ошибка экспорта: {ex.Message}";
        }
    }

    /// <summary>
    /// Импортирует пресеты из выбранного JSON-файла в базу через API.
    /// </summary>
    public async Task ImportPresetsFromJsonAsync()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON файлы (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            IsBusy = true;
            string json = await File.ReadAllTextAsync(dialog.FileName);
            var imported = JsonSerializer.Deserialize<List<VfxPreset>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (imported is null || imported.Count == 0)
            {
                StatusMessage = "В выбранном файле не найдено пресетов.";
                return;
            }

            int added = 0;
            foreach (var preset in imported)
            {
                preset.Id = 0;
                var res = await _apiClient.CreatePresetAsync(preset);
                if (res.IsSuccess)
                {
                    added++;
                }
            }

            await LoadPresetsAsync();
            StatusMessage = $"Импортировано пресетов: {added} из {imported.Count}.";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка импорта JSON");
            StatusMessage = $"Ошибка импорта: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Импортирует параметры спецэффекта из файла Unity (.prefab, .cs) или Unreal Engine 5 (.hlsl).
    /// </summary>
    public async Task ImportFromEngineCodeAsync()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Ассеты Unity / UE5 (*.prefab;*.cs;*.hlsl)|*.prefab;*.cs;*.hlsl|Все файлы (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        await ImportSingleFileAsync(dialog.FileName);
    }

    /// <summary>
    /// Обрабатывает перетаскивание (Drag &amp; Drop) файлов превью (.mp4/.png/.jpg) или ассетов (.prefab/.cs/.hlsl).
    /// </summary>
    /// <param name="filePaths">Массив путей перетащенных файлов.</param>
    public async Task HandleDroppedFilesAsync(string[] filePaths)
    {
        foreach (string path in filePaths)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is ".mp4" or ".wmv" or ".mov" or ".png" or ".jpg" or ".jpeg" or ".gif")
            {
                _editPreviewMediaPath = path;
                RefreshPreviewAsset();
                StatusMessage = $"Прикреплено превью: {Path.GetFileName(path)}. Нажмите «СОХРАНИТЬ», чтобы запомнить в БД.";
            }
            else if (ext is ".prefab" or ".cs" or ".hlsl")
            {
                await ImportSingleFileAsync(path);
            }
        }
    }

    /// <summary>
    /// Рекурсивно сканирует выбранную папку проекта Unity/UE5, парсит .prefab/.cs/.hlsl и привязывает найденные превью.
    /// </summary>
    public async Task ScanProjectFolderAsync()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Выберите папку с проектами или ассетами Unity / Unreal Engine 5"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            IsBusy = true;
            string root = dialog.FolderName;
            var allFiles = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).ToList();

            var mediaLookup = allFiles
                .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".mp4" or ".wmv" or ".png" or ".jpg" or ".jpeg" or ".gif")
                .GroupBy(f => Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var assetFiles = allFiles
                .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".prefab" or ".cs" or ".hlsl")
                .Take(40)
                .ToList();

            int importedCount = 0;
            foreach (string file in assetFiles)
            {
                string content = await File.ReadAllTextAsync(file);
                if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !content.Contains("ParticleSystem", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (file.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && !content.Contains("ParticleSystem:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var parsed = _codeGenerator.TryImportFromCode(Path.GetFileName(file), content);
                if (parsed is null)
                {
                    continue;
                }

                parsed.SourceAssetPath = file;
                string key = Path.GetFileNameWithoutExtension(file);
                if (mediaLookup.TryGetValue(key, out string? previewPath))
                {
                    parsed.PreviewMediaPath = previewPath;
                }

                var res = await _apiClient.CreatePresetAsync(parsed);
                if (res.IsSuccess)
                {
                    importedCount++;
                }
            }

            await LoadPresetsAsync();
            StatusMessage = importedCount > 0
                ? $"Автосканирование завершено: найдено и добавлено VFX-ассетов — {importedCount}."
                : "В выбранной папке не найдено VFX-файлов (.prefab с ParticleSystem, .cs, .hlsl).";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка сканирования папки");
            StatusMessage = $"Ошибка сканирования: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Экспортирует готовый пакет эффекта (512x512 PNG-маска + автоподключаемый C#/HLSL) в выбранную папку проекта за 1 клик.
    /// </summary>
    public void ExportEngineBundleOneClick()
    {
        var generated = GenerateCurrentEngineCode();
        if (generated is null)
        {
            return;
        }

        bool isUnreal = EditEngine == EngineType.UnrealEngine5;
        var dialog = new OpenFolderDialog
        {
            Title = isUnreal
                ? "Выберите папку для экспорта пакета Unreal Engine 5 (PNG + HLSL)"
                : "Выберите папку Assets вашего проекта Unity (маска и скрипт установятся автоматически)"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            string root = dialog.FolderName;
            string scriptFileName = generated.Value.FileName;
            string stem = Path.GetFileNameWithoutExtension(scriptFileName)
                .Replace("Vfx", string.Empty, StringComparison.Ordinal)
                .Replace("_Niagara", string.Empty, StringComparison.Ordinal);

            var texture512 = _textureGenerator.GenerateTexture(
                EditVisualStyle,
                EditPrimaryColorHex,
                EditShaderComplexity,
                PreviewOverdrawLayers,
                size: 512);

            if (!isUnreal)
            {
                string resourcesDir = Path.Combine(root, "Resources", "VfxPresets");
                string scriptsDir = Path.Combine(root, "Scripts");
                Directory.CreateDirectory(resourcesDir);
                Directory.CreateDirectory(scriptsDir);

                string pngPath = Path.Combine(resourcesDir, $"{stem}_Mask.png");
                string csPath = Path.Combine(scriptsDir, scriptFileName);

                _textureGenerator.SaveAsPng(texture512, pngPath);
                File.WriteAllText(csPath, generated.Value.SourceCode);

                StatusMessage = $"Пакет Unity экспортирован: Scripts/{scriptFileName} + Resources/VfxPresets/{stem}_Mask.png. Повесьте скрипт на объект и нажмите Play!";
            }
            else
            {
                string bundleDir = Path.Combine(root, $"VFX_{stem}_UE5");
                Directory.CreateDirectory(bundleDir);

                string pngPath = Path.Combine(bundleDir, $"T_{stem}_Mask_512.png");
                string hlslPath = Path.Combine(bundleDir, scriptFileName);

                _textureGenerator.SaveAsPng(texture512, pngPath);
                File.WriteAllText(hlslPath, generated.Value.SourceCode);

                StatusMessage = $"Пакет UE5 создан в папке VFX_{stem}_UE5 (PNG 512×512 + HLSL). Перетащите папку в Content Browser.";
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка 1-клик экспорта пакета в движок");
            StatusMessage = $"Ошибка экспорта пакета: {ex.Message}";
        }
    }

    /// <summary>
    /// Генерирует и сохраняет чистую 512x512 PNG-маску спецэффекта с альфа-каналом для Unity / Unreal Engine 5.
    /// </summary>
    public void ExportProceduralPngMask()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "PNG текстура с прозрачностью (*.png)|*.png",
            FileName = $"VFX_{EditVisualStyle}_{EditPrimaryColorHex.TrimStart('#')}_512.png"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var texture512 = _textureGenerator.GenerateTexture(
                EditVisualStyle,
                EditPrimaryColorHex,
                EditShaderComplexity,
                PreviewOverdrawLayers,
                size: 512);
            _textureGenerator.SaveAsPng(texture512, dialog.FileName);
            StatusMessage = $"Текстура 512×512 PNG сохранена: {Path.GetFileName(dialog.FileName)} (готова для Unity/UE5).";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка сохранения PNG-маски");
            StatusMessage = $"Ошибка экспорта PNG: {ex.Message}";
        }
    }

    /// <summary>
    /// Открывает диалог выбора видео (.mp4) или картинки (.png/.jpg) для превью текущего спецэффекта.
    /// </summary>
    public void AttachPreviewMedia()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Видео и изображения (*.mp4;*.wmv;*.png;*.jpg;*.jpeg;*.gif)|*.mp4;*.wmv;*.png;*.jpg;*.jpeg;*.gif"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _editPreviewMediaPath = dialog.FileName;
        RefreshPreviewAsset();
        StatusMessage = $"Прикреплено превью: {Path.GetFileName(dialog.FileName)}. Нажмите «СОХРАНИТЬ» для записи в БД.";
    }

    /// <summary>
    /// Открепляет пользовательское медиа-превью и возвращает отображение процедурной PNG-маски.
    /// </summary>
    public void ClearPreviewMedia()
    {
        _editPreviewMediaPath = string.Empty;
        RefreshPreviewAsset();
        StatusMessage = "Включена процедурная 512×512 PNG-маска.";
    }

    /// <summary>
    /// Импортирует один файл ассета (.prefab, .cs, .hlsl) в каталог и подцепляет превью с тем же именем.
    /// </summary>
    /// <param name="filePath">Полный путь к файлу.</param>
    private async Task ImportSingleFileAsync(string filePath)
    {
        try
        {
            IsBusy = true;
            string code = await File.ReadAllTextAsync(filePath);
            var parsed = _codeGenerator.TryImportFromCode(Path.GetFileName(filePath), code);
            if (parsed is null)
            {
                StatusMessage = "Не удалось распознать параметры спецэффекта в файле.";
                return;
            }

            parsed.SourceAssetPath = filePath;
            string dir = Path.GetDirectoryName(filePath) ?? string.Empty;
            string stem = Path.GetFileNameWithoutExtension(filePath);
            foreach (string ext in new[] { ".mp4", ".png", ".jpg", ".gif" })
            {
                string candidate = Path.Combine(dir, stem + ext);
                if (File.Exists(candidate))
                {
                    parsed.PreviewMediaPath = candidate;
                    break;
                }
            }

            var created = await _apiClient.CreatePresetAsync(parsed);
            if (!created.IsSuccess)
            {
                ShowValidationError(created.ErrorMessage ?? "Ошибка сохранения импортированного пресета.");
                return;
            }

            await LoadPresetsAsync(created.Data!.Id);
            StatusMessage = $"Импортирован ассет «{created.Data.Name}» из {Path.GetFileName(filePath)}.";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка импорта файла движка");
            StatusMessage = $"Ошибка импорта: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Обновляет превью спецэффекта: загружает прикреплённое видео/картинку либо генерирует процедурную PNG-маску.
    /// </summary>
    private void RefreshPreviewAsset()
    {
        if (!string.IsNullOrWhiteSpace(_editPreviewMediaPath) && File.Exists(_editPreviewMediaPath))
        {
            string ext = Path.GetExtension(_editPreviewMediaPath).ToLowerInvariant();
            if (ext is ".mp4" or ".wmv" or ".mov")
            {
                PreviewVideoUri = new Uri(_editPreviewMediaPath, UriKind.Absolute);
                HasVideoPreview = true;
                PreviewModeLabel = $"ВИДЕО-ПРЕВЬЮ: {Path.GetFileName(_editPreviewMediaPath)}";
                return;
            }

            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(_editPreviewMediaPath, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();

                PreviewVideoUri = null;
                HasVideoPreview = false;
                PreviewImageSource = bmp;
                PreviewModeLabel = $"ИЗОБРАЖЕНИЕ: {Path.GetFileName(_editPreviewMediaPath)}";
                return;
            }
            catch
            {
                // Переходим на процедурную маску при повреждённом файле
            }
        }

        PreviewVideoUri = null;
        HasVideoPreview = false;
        PreviewImageSource = _textureGenerator.GenerateTexture(
            EditVisualStyle,
            EditPrimaryColorHex,
            EditShaderComplexity,
            PreviewOverdrawLayers,
            size: 256);
        PreviewModeLabel = "ПРОЦЕДУРНАЯ PNG-МАСКА 512×512 (UNITY / UE5)";
    }

    /// <summary>
    /// Генерирует готовый исходный код текущего пресета для Unity (C#) или Unreal Engine 5 (HLSL).
    /// </summary>
    /// <returns>Кортеж с именем файла и кодом либо null при ошибке валидации.</returns>
    public (string FileName, string SourceCode)? GenerateCurrentEngineCode()
    {
        if (!TryBuildPresetFromEditor(out var draft, out string parseError))
        {
            ShowValidationError(parseError);
            return null;
        }

        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            draft.Name = "CustomVfxEffect";
        }

        return _codeGenerator.Generate(draft);
    }

    /// <summary>
    /// Открывает документацию Swagger UI локального API в браузере по умолчанию.
    /// </summary>
    public void OpenSwaggerInBrowser()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = AppMetadata.SwaggerUrl,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Не удалось открыть браузер: {ex.Message}";
        }
    }

    /// <summary>
    /// Заполняет поля формы редактора данными выбранного пресета.
    /// </summary>
    /// <param name="preset">Выбранный пресет.</param>
    private void LoadIntoEditor(VfxPreset preset)
    {
        _editId = preset.Id;
        EditName = preset.Name;
        EditCategory = preset.Category;
        EditEngine = preset.Engine;
        EditPlatform = preset.Platform;
        EditMaxParticlesText = preset.MaxParticles.ToString(CultureInfo.InvariantCulture);
        EditDurationText = preset.DurationSeconds.ToString("0.##", CultureInfo.InvariantCulture);
        EditOverdrawText = preset.OverdrawLayers.ToString(CultureInfo.InvariantCulture);
        EditShaderComplexity = preset.ShaderComplexity;
        EditPrimaryColorHex = string.IsNullOrWhiteSpace(preset.PrimaryColorHex) ? "#B8FF00" : preset.PrimaryColorHex;
        EditVisualStyle = preset.VisualStyle;
        _editPreviewMediaPath = preset.PreviewMediaPath ?? string.Empty;
        _editSourceAssetPath = preset.SourceAssetPath ?? string.Empty;
        EditTags = preset.Tags;
        EditNotes = preset.Notes;
        ClearValidationError();
        RecalculatePreviewEvaluation();
        RefreshPreviewAsset();
    }

    /// <summary>
    /// Пересчитывает оценку производительности в реальном времени при редактировании параметров.
    /// </summary>
    private void RecalculatePreviewEvaluation()
    {
        if (!TryBuildPresetFromEditor(out var draft, out _))
        {
            return;
        }

        var report = _evaluator.Evaluate(draft);
        LoadPercent = report.LoadPercent;
        PlatformBudgetSummary = report.PlatformBudgetSummary;
        RecommendationText = report.Recommendation;

        LoadLevelLabel = report.Level switch
        {
            LoadLevel.Low => "ОПТИМАЛЬНО",
            LoadLevel.Medium => "СРЕДНЯЯ",
            _ => "ПЕРЕГРУЗКА"
        };

        LoadMeterBrush = report.Level switch
        {
            LoadLevel.Low => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B8FF00")),
            LoadLevel.Medium => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFD000")),
            _ => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF2E88"))
        };
    }

    /// <summary>
    /// Пытается собрать объект <see cref="VfxPreset"/> из текстовых полей формы.
    /// </summary>
    /// <param name="preset">Собранный пресет.</param>
    /// <param name="error">Сообщение об ошибке парсинга чисел.</param>
    /// <returns>True, если числовые поля распознаны корректно.</returns>
    private bool TryBuildPresetFromEditor(out VfxPreset preset, out string error)
    {
        preset = new VfxPreset();
        error = string.Empty;

        if (!int.TryParse(EditMaxParticlesText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxParticles))
        {
            error = "Поле «Макс. частиц» должно содержать целое число.";
            return false;
        }

        string normalizedDuration = EditDurationText.Trim().Replace(',', '.');
        if (!double.TryParse(normalizedDuration, NumberStyles.Float, CultureInfo.InvariantCulture, out double duration))
        {
            error = "Поле «Длительность (сек)» должно содержать число (например, 2.5).";
            return false;
        }

        if (!int.TryParse(EditOverdrawText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int overdraw))
        {
            error = "Поле «Слои прозрачности (Overdraw)» должно содержать целое число.";
            return false;
        }

        preset = new VfxPreset
        {
            Id = _editId,
            Name = EditName,
            Category = EditCategory,
            Engine = EditEngine,
            Platform = EditPlatform,
            MaxParticles = maxParticles,
            DurationSeconds = duration,
            OverdrawLayers = overdraw,
            ShaderComplexity = EditShaderComplexity,
            PrimaryColorHex = EditPrimaryColorHex.Trim(),
            VisualStyle = EditVisualStyle,
            PreviewMediaPath = _editPreviewMediaPath,
            SourceAssetPath = _editSourceAssetPath,
            Tags = EditTags,
            Notes = EditNotes
        };

        return true;
    }

    /// <summary>
    /// Показывает сообщение об ошибке валидации в интерфейсе.
    /// </summary>
    /// <param name="message">Текст ошибки.</param>
    private void ShowValidationError(string message)
    {
        ValidationErrorText = message;
        HasValidationError = true;
    }

    /// <summary>
    /// Скрывает баннер ошибки валидации.
    /// </summary>
    private void ClearValidationError()
    {
        ValidationErrorText = string.Empty;
        HasValidationError = false;
    }

    /// <summary>
    /// Возвращает читаемую русскую подпись для движка.
    /// </summary>
    /// <param name="engine">Тип движка.</param>
    /// <returns>Локализованное название движка.</returns>
    public static string FormatEngine(EngineType engine) => engine switch
    {
        EngineType.UnityUrp => "Unity URP",
        EngineType.UnityHdrp => "Unity HDRP",
        EngineType.UnrealEngine5 => "UE5 Niagara",
        _ => engine.ToString()
    };

    /// <summary>
    /// Возвращает читаемую русскую подпись для платформы.
    /// </summary>
    /// <param name="platform">Целевая платформа.</param>
    /// <returns>Локализованное название платформы.</returns>
    public static string FormatPlatform(TargetPlatform platform) => platform switch
    {
        TargetPlatform.MobileAr => "Телефон / AR",
        TargetPlatform.PcConsoleGames => "Игры (PC)",
        TargetPlatform.VrHeadset => "Шлем VR",
        _ => platform.ToString()
    };

    /// <summary>
    /// Возвращает читаемую русскую подпись для категории эффекта.
    /// </summary>
    /// <param name="category">Категория спецэффекта.</param>
    /// <returns>Локализованное название категории.</returns>
    public static string FormatCategory(VfxCategory category) => category switch
    {
        VfxCategory.Particles => "Частицы",
        VfxCategory.Shader => "Шейдер",
        VfxCategory.Lighting => "Освещение",
        VfxCategory.PostProcessing => "Постобработка",
        VfxCategory.Combined => "Комбо",
        _ => category.ToString()
    };
}
