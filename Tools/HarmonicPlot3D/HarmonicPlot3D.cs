using Godot;
using HarmonicVector.App;
using HarmonicVector.Core;
using HarmonicVector.EraPast;

namespace HarmonicVector.Tools;

/// <summary>
/// 平台附加工具：三維樂理運算空間（3D Plot Graph）。
/// 不屬於三部曲；把 HarmonicCoordinateCalculator 的座標轉成 Godot 3D 點，
/// 提供手動／MIDI 雙輸入、單位切換、音域篩選與右鍵拖曳旋轉。
/// </summary>
public partial class HarmonicPlot3D : Node3D
{
    private sealed class PlotPoint
    {
        public required HarmonicCoordinate Coordinate { get; set; }
        public required int MidiPitch { get; set; }
        public required double FrequencyHz { get; set; }
        public required Vector3 WorldPosition { get; set; }
        public required MeshInstance3D Dot { get; init; }
        public bool SelectedForConnection { get; set; }
        public bool IsHidden { get; set; }
        public Color BaseColor { get; set; }
        public Label3D? Label { get; set; }
    }

    private sealed class ConnectionGroup
    {
        public List<PlotPoint> Points { get; } = [];
        public bool Closed { get; set; }
        public bool SelectedForClear { get; set; }
        public bool IsHidden { get; set; }
    }

    private sealed class GhostPoint
    {
        public required MeshInstance3D Dot { get; init; }
        public required double FrequencyHz { get; init; }
        public required int MidiPitch { get; init; }
    }

    private readonly record struct PointSnapshot(
        double FrequencyHz,
        int MidiPitch,
        bool SelectedForConnection,
        bool IsHidden,
        Color BaseColor);

    private readonly record struct ConnectionSnapshot(
        int[] PointIndices,
        bool Closed,
        bool SelectedForClear,
        bool IsHidden);

    private sealed class PlotSnapshot
    {
        public List<PointSnapshot> Points { get; } = [];
        public List<ConnectionSnapshot> Connections { get; } = [];
    }

    public event Action? ExitRequested;
    public event Action? HomeRequested;

    private readonly List<PlotPoint> _points = [];
    private readonly List<ConnectionGroup> _connectionGroups = [];
    private readonly Dictionary<(string InstrumentId, int MidiPitch), GhostPoint> _ghosts = new();
    private readonly Stack<PlotSnapshot> _undoStack = new();
    private readonly Stack<PlotSnapshot> _redoStack = new();

    private Node3D _pointsRoot = null!;
    private MeshInstance3D _linesNode = null!;
    private MeshInstance3D _tickMarksNode = null!;
    private MeshInstance3D _referenceGridNode = null!;
    private MeshInstance3D _dropLinesNode = null!;
    private Node3D _ghostRoot = null!;
    private MeshInstance3D? _axesNode;
    private Node3D _cameraPivot = null!;
    private Node3D _pitchPivot = null!;
    private Camera3D _camera = null!;
    private MidiInputReceiver _midi = null!;

    private ImmediateMesh _lineMesh = null!;
    private ImmediateMesh _axesMesh = null!;
    private ImmediateMesh _tickMarksMesh = null!;
    private ImmediateMesh _referenceGridMesh = null!;
    private ImmediateMesh _dropLinesMesh = null!;
    private SphereMesh _dotMesh = null!;
    private StandardMaterial3D _dotMaterial = null!;
    private StandardMaterial3D _lineMaterial = null!;
    private StandardMaterial3D _axesMaterial = null!;
    private StandardMaterial3D _referenceGridMaterial = null!;
    private StandardMaterial3D _dropLinesMaterial = null!;
    private StandardMaterial3D _ghostMaterial = null!;

    private LineEdit _input = null!;
    private Label _error = null!;
    private Button _unitButton = null!;
    private OptionButton _rangeOption = null!;
    private SpinBox _lowOctave = null!;
    private SpinBox _highOctave = null!;
    private Label3D _axisX = null!;
    private Label3D _axisY = null!;
    private Label3D _axisZ = null!;
    private Control? _panelsRoot;
    private Button? _toggleButton;
    private Button? _allOctavesButton;
    private Button? _spellingButton;
    private Button? _undoButton;
    private Button? _redoButton;
    private Button? _referenceGridButton;
    private Button? _connectSelectedButton;
    private Button? _clearConnectionsButton;
    private Button? _deleteSelectedButton;
    private Button? _hideSelectedPointsButton;
    private Button? _hideAllPointsButton;
    private Button? _hideAllLinesButton;
    private Button? _pointLabelsButton;
    private Button? _livePreviewButton;
    private Button? _applySelectedColorButton;
    private ColorPickerButton? _pointColorPicker;
    private CheckBox? _closeShapeCheck;
    private Button[] _viewButtons = new Button[4];
    private OptionButton? _xAxisOption;
    private OptionButton? _tonicOption;
    private SpinBox? _xScaleSpin;
    private SpinBox? _yScaleSpin;
    private SpinBox? _zScaleSpin;
    private readonly List<Label3D> _axisTickLabels = [];
    private VBoxContainer? _pointsList;
    private PanelContainer? _pointsDrawerPanel;
    private Button? _pointsDrawerHeader;
    private VBoxContainer? _pointsDrawerBody;
    private bool _pointsDrawerExpanded = true;
    private PlotPoint? _hoveredPoint;
    private PlotPoint? _selectedDropPoint;
    private VBoxContainer? _connectionsList;
    private Label? _connectionsCountLabel;
    private CheckBox? _selectAllConnectionsCheck;
    private Label? _calcIntervalLabel;
    private Label? _calcChordLabel;
    private Label? _calcKeyLabel;
    private Label? _calcTensionStatus;
    private ProgressBar? _calcTensionBar;
    private StyleBoxFlat? _calcTensionFill;
    private Control? _pointsDock;
    private VSplitContainer? _pointsConnectionsSplit;
    private ColorRect? _dockWidthHandle;
    private ColorRect? _dockTopHandle;
    private ColorRect? _dockHeightHandle;
    private ColorRect? _dockCornerHandle;
    private bool _isResizingLeftPanel;
    private bool _resizeFromSplitContainer;
    private bool _splitResizeViaInput;
    private bool _dockResizeHorizontal;
    private bool _dockResizeVertical;
    private bool _dockResizeInvertY;
    private float _dockResizeStartWidth;
    private float _dockResizeStartHeight;
    private Vector2 _dockResizeAccumulated;
    private int _splitResizeStartOffset;
    private VBoxContainer? _pointsPane;
    private VBoxContainer? _connectionsPane;
    private bool _hideAllPoints;
    private bool _hideAllLines;
    private bool _showPointLabels;
    private bool _livePreview;
    private Color _defaultPointColor = UiKit.Gold;
    private static readonly Color SelectedHighlightColor = new(0.72f, 1f, 1f);
    private const string SettingsPath = "user://harmonic_plot_settings.cfg";
    private const int SettingsVersion = 4;
    private const float MinDockWidth = 240f;
    private const float MinDockHeight = 180f;
    private const float DockMargin = 6f;
    private float _dockWidth = 340f;
    private float _dockHeight = 315f;
    private int _splitOffset;
    private int _observedSplitOffset = -1;
    private bool _settingsDirty;
    private float _settingsSaveDelay;

    private static readonly int[] YTickValues = [-12, -7, 0, 4, 7, 12];
    private static readonly int[] ZTickValues = [-5, -4, -3, -2, -1, 0, 1, 2, 3, 4, 5, 6];

    private enum DragMode
    {
        None,
        Orbit,
        Pan,
    }

    private enum ViewMode
    {
        Perspective,
        Xy,
        Xz,
        Yz,
    }

    private bool _showHz;
    private bool _allOctaves;
    private bool _updatingRange;
    private bool _uiVisible = true;
    private HarmonicXAxisMode _xAxisMode = HarmonicXAxisMode.FrequencyOffsetHz;
    private bool _preferFlats;
    private bool _showReferenceGrid = true;
    private int _tonicMidi = HarmonicCoordinateCalculator.ReferenceMidi;
    private DragMode _dragMode;
    private ViewMode _viewMode = ViewMode.Perspective;
    private MouseButton _dragButton;

    private const float DefaultYaw = 0.82f;
    private const float DefaultPitch = -0.38f;
    private const float ViewRotateStepDegrees = 15f;
    private const float ViewHoldDelaySeconds = 0.28f;
    private const float ViewHoldDegreesPerSecond = 90f;
    private float _savedYaw = DefaultYaw;
    private float _savedPitch = DefaultPitch;
    private float _distance = 9f;
    private float _perspectiveDistance = 9f;
    private float _orthoSize = 8f;
    private float _xScale = 1f;
    private float _yScale = 1f;
    private float _zScale = 1f;
    private float _heldViewDirection;
    private float _heldViewElapsed;

    public override void _Ready()
    {
        float viewportHeight = GetViewport().GetVisibleRect().Size.Y;
        if (viewportHeight <= 0f)
            viewportHeight = 720f;
        float maxDefaultHeight = Mathf.Max(
            MinDockHeight, Mathf.Min(330f, viewportHeight - DockMargin * 2f));
        _dockHeight = Mathf.Clamp(viewportHeight * 0.44f, MinDockHeight, maxDefaultHeight);
        _splitOffset = 0;
        LoadSettings();
        BuildMaterials();
        BuildScene();
        BuildAxesGrid();
        BuildUi();
        _xScaleSpin?.SetValueNoSignal(_xScale);
        _yScaleSpin?.SetValueNoSignal(_yScale);
        _zScaleSpin?.SetValueNoSignal(_zScale);
        RefreshAxisTicks();
        ApplyAxisScale();

        // 3D Plot 也可以成為本行程第一個開啟的場景：直接保證 MIDI 感應器已啟動。
        MidiInputReceiver.EnsureMidiOpened();
        _midi = new MidiInputReceiver { Name = "MidiInput" };
        AddChild(_midi);
        _midi.Register(new ElectricPiano());
        _midi.NoteStarted += OnNoteStarted;
        _midi.NoteReleased += OnNoteReleased;

        SetProcessInput(true);
    }

    public override void _ExitTree()
    {
        _midi.NoteStarted -= OnNoteStarted;
        _midi.NoteReleased -= OnNoteReleased;
        SaveSettings();
    }

    private void BuildMaterials()
    {
        _dotMesh = new SphereMesh
        {
            Radius = 0.07f,
            Height = 0.14f,
            RadialSegments = 16,
            Rings = 8,
        };
        _dotMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = _defaultPointColor,
        };
        _lineMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = UiKit.Cyan,
        };
        _axesMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = Colors.White,
        };
        _referenceGridMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = Colors.White,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        _dropLinesMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = Colors.White,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        _ghostMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(_defaultPointColor, 0.46f),
            EmissionEnabled = true,
            Emission = _defaultPointColor,
            EmissionEnergyMultiplier = 1.35f,
        };

        _lineMesh = new ImmediateMesh();
        _axesMesh = new ImmediateMesh();
        _tickMarksMesh = new ImmediateMesh();
        _referenceGridMesh = new ImmediateMesh();
        _dropLinesMesh = new ImmediateMesh();
    }

    private void BuildScene()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = UiKit.Background,
        };
        AddChild(new WorldEnvironment { Environment = environment });

        _axesNode = new MeshInstance3D { Name = "Axes", Mesh = _axesMesh };
        AddChild(_axesNode);
        _linesNode = new MeshInstance3D { Name = "Lines", Mesh = _lineMesh };
        AddChild(_linesNode);
        _referenceGridNode = new MeshInstance3D { Name = "ReferenceGrid", Mesh = _referenceGridMesh };
        AddChild(_referenceGridNode);
        _tickMarksNode = new MeshInstance3D { Name = "AxisTicks", Mesh = _tickMarksMesh };
        AddChild(_tickMarksNode);
        _dropLinesNode = new MeshInstance3D { Name = "DropLines", Mesh = _dropLinesMesh };
        AddChild(_dropLinesNode);
        _pointsRoot = new Node3D { Name = "Points" };
        AddChild(_pointsRoot);
        _ghostRoot = new Node3D { Name = "GhostPreview" };
        AddChild(_ghostRoot);

        // 雙層 Pivot：CameraPivot = 平移 + 水平 Y 旋轉；PitchPivot = 垂直 X 旋轉；
        // Camera3D 只沿自身 +Z 後退，原生 Transform3D 矩陣負責整個 Orbit。
        _cameraPivot = new Node3D { Name = "CameraPivot", Position = Vector3.Zero };
        AddChild(_cameraPivot);
        _pitchPivot = new Node3D { Name = "PitchPivot" };
        _cameraPivot.AddChild(_pitchPivot);
        _camera = new Camera3D { Name = "OrbitCamera", Current = true };
        _pitchPivot.AddChild(_camera);
        _cameraPivot.Rotation = new Vector3(0f, DefaultYaw, 0f);
        _pitchPivot.Rotation = new Vector3(DefaultPitch, 0f, 0f);
        _camera.Position = new Vector3(0f, 0f, _distance);
        UpdateCamera();

        _axisX = MakeAxisLabel("X · Hz", new Vector3(4f, 0.3f, 0f));
        _axisY = MakeAxisLabel("Y · ±半音", new Vector3(0f, 1.5f, 0f));
        _axisZ = MakeAxisLabel("Z · ±五度", new Vector3(0f, 0.3f, 4f));
        AddChild(_axisX);
        AddChild(_axisY);
        AddChild(_axisZ);
    }

    private static Label3D MakeAxisLabel(string text, Vector3 position)
    {
        return new Label3D
        {
            Text = text,
            FontSize = 36,
            PixelSize = 0.004f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = new Color(UiKit.Muted, 0.95f),
            Position = position,
        };
    }

    private void BuildAxesGrid()
    {
        _axesMesh.ClearSurfaces();
        _axesMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _axesMaterial);

        _axesMesh.SurfaceSetColor(new Color(1.0f, 0.42f, 0.42f));
        _axesMesh.SurfaceAddVertex(new Vector3(-9f, 0f, 0f));
        _axesMesh.SurfaceAddVertex(new Vector3(9f, 0f, 0f));

        _axesMesh.SurfaceSetColor(new Color(0.42f, 1.0f, 0.55f));
        _axesMesh.SurfaceAddVertex(new Vector3(0f, -9f, 0f));
        _axesMesh.SurfaceAddVertex(new Vector3(0f, 9f, 0f));

        _axesMesh.SurfaceSetColor(new Color(0.45f, 0.62f, 1.0f));
        _axesMesh.SurfaceAddVertex(new Vector3(0f, 0f, -9f));
        _axesMesh.SurfaceAddVertex(new Vector3(0f, 0f, 9f));

        var gridColor = new Color(0.11f, 0.14f, 0.20f);
        for (float i = -8f; i <= 8f; i += 2f)
        {
            if (Mathf.IsZeroApprox(i))
                continue;
            _axesMesh.SurfaceSetColor(gridColor);
            _axesMesh.SurfaceAddVertex(new Vector3(i, 0f, -8f));
            _axesMesh.SurfaceAddVertex(new Vector3(i, 0f, 8f));
            _axesMesh.SurfaceAddVertex(new Vector3(-8f, 0f, i));
            _axesMesh.SurfaceAddVertex(new Vector3(8f, 0f, i));
        }

        _axesMesh.SurfaceEnd();
    }

    private void BuildUi()
    {
        var layer = new CanvasLayer { Name = "PlotUi", Layer = 20 };
        AddChild(layer);

        var root = new Control { Name = "Hud", MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var panels = new Control { Name = "Panels", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(panels);
        panels.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panelsRoot = panels;

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panels.AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 6);
        margin.AddThemeConstantOverride("margin_top", 6);
        margin.AddThemeConstantOverride("margin_right", 6);
        margin.AddThemeConstantOverride("margin_bottom", 6);

        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);
        column.AddChild(UiKit.MakeLabel("HARMONICVECTOR  /  3D PLOT GRAPH  ·  ADD-ON LAB", 13, UiKit.Cyan));

        VBoxContainer inputBody = AddDrawer(column, "輸入與視角控制");
        var inputRow = new HBoxContainer();
        inputRow.AddThemeConstantOverride("separation", 8);
        inputBody.AddChild(inputRow);

        inputRow.AddChild(UiKit.MakeLabel("手動輸入", 14, UiKit.Muted));
        _input = new LineEdit
        {
            PlaceholderText = "C4 / F#4 / C / 440",
            CustomMinimumSize = new Vector2(190f, 22f),
        };
        UiKit.StyleLineEdit(_input, 15);
        inputRow.AddChild(_input);
        _input.TextSubmitted += _ => PlotFromText();

        Button plot = UiKit.MakeButton("加入點  Plot Point", PlotFromText, primary: true, fontSize: 14, compact: true);
        inputRow.AddChild(plot);
        Button clear = UiKit.MakeButton("清除圖形", ClearGraph, fontSize: 14, compact: true, accent: UiKit.Cyan);
        inputRow.AddChild(clear);
        _allOctavesButton = UiKit.MakeButton(
            "全八度：關", ToggleAllOctaves, fontSize: 14, compact: true, accent: UiKit.Cyan);
        inputRow.AddChild(_allOctavesButton);
        Button back = UiKit.MakeButton("← 返回選單", () => ExitRequested?.Invoke(), fontSize: 14, compact: true, accent: UiKit.Cyan);
        inputRow.AddChild(back);
        Button home = UiKit.MakeButton("回首頁", () => HomeRequested?.Invoke(), fontSize: 14, compact: true, accent: UiKit.Cyan);
        inputRow.AddChild(home);

        _error = UiKit.MakeLabel("", 13, UiKit.Error);
        inputBody.AddChild(_error);

        var viewRow = new HBoxContainer();
        viewRow.AddThemeConstantOverride("separation", 8);
        inputBody.AddChild(viewRow);
        viewRow.AddChild(UiKit.MakeLabel("視角", 14, UiKit.Muted));
        string[] viewLabels = ["3D 透視", "2D XY", "2D XZ", "2D YZ"];
        for (int i = 0; i < viewLabels.Length; i++)
        {
            int captured = i;
            Button view = UiKit.MakeButton(
                viewLabels[i],
                () => SetViewMode((ViewMode)captured),
                fontSize: 13,
                compact: true,
                accent: UiKit.Cyan);
            view.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _viewButtons[i] = view;
            viewRow.AddChild(view);
        }
        Button resetView = UiKit.MakeButton(
            "重置視角", ResetView, fontSize: 13, compact: true, accent: UiKit.Gold);
        viewRow.AddChild(resetView);
        Button flipView = UiKit.MakeButton(
            "水平翻轉 180°", FlipViewHorizontal, fontSize: 12, compact: true, accent: UiKit.Cyan);
        flipView.TooltipText = "Flip 180° around CameraPivot Y";
        viewRow.AddChild(flipView);
        Button ccwView = UiKit.MakeButton(
            "↺ CCW", null, fontSize: 12, compact: true, accent: UiKit.Cyan);
        ccwView.TooltipText = "按住連續逆時針旋轉";
        ccwView.ButtonDown += () => BeginViewHold(1f);
        ccwView.ButtonUp += StopViewHold;
        viewRow.AddChild(ccwView);
        Button cwView = UiKit.MakeButton(
            "↻ CW", null, fontSize: 12, compact: true, accent: UiKit.Cyan);
        cwView.TooltipText = "按住連續順時針旋轉";
        cwView.ButtonDown += () => BeginViewHold(-1f);
        cwView.ButtonUp += StopViewHold;
        viewRow.AddChild(cwView);

        var displayRow = new HBoxContainer();
        displayRow.AddThemeConstantOverride("separation", 3);
        inputBody.AddChild(displayRow);
        displayRow.AddChild(UiKit.MakeLabel("視覺", 11, UiKit.Muted));
        _hideAllPointsButton = UiKit.MakeButton(
            "隱藏所有點", ToggleHideAllPoints, fontSize: 11, compact: true, accent: UiKit.Cyan);
        displayRow.AddChild(_hideAllPointsButton);
        _hideAllLinesButton = UiKit.MakeButton(
            "隱藏所有連線", ToggleHideAllLines, fontSize: 11, compact: true, accent: UiKit.Cyan);
        displayRow.AddChild(_hideAllLinesButton);
        _pointLabelsButton = UiKit.MakeButton(
            "點標籤：關", TogglePointLabels, fontSize: 11, compact: true, accent: UiKit.Cyan);
        displayRow.AddChild(_pointLabelsButton);
        _livePreviewButton = UiKit.MakeButton(
            "即時預覽：關", ToggleLivePreview, fontSize: 11, compact: true, accent: UiKit.Gold);
        _livePreviewButton.TooltipText = "電鋼琴即時預覽（Live Preview）：按住出現暫存 Ghost，放開消失";
        displayRow.AddChild(_livePreviewButton);
        displayRow.AddChild(UiKit.MakeLabel("新點顏色", 11, UiKit.Muted));
        _pointColorPicker = new ColorPickerButton
        {
            Color = _defaultPointColor,
            CustomMinimumSize = new Vector2(42f, 22f),
            TooltipText = "自訂新建立點的顏色",
        };
        _pointColorPicker.ColorChanged += OnDefaultColorChanged;
        displayRow.AddChild(_pointColorPicker);
        _applySelectedColorButton = UiKit.MakeButton(
            "套色至所選", ApplyColorToSelectedPoints, fontSize: 11, compact: true, accent: UiKit.Cyan);
        _applySelectedColorButton.Disabled = true;
        displayRow.AddChild(_applySelectedColorButton);

        var transposeRow = new HBoxContainer();
        transposeRow.AddThemeConstantOverride("separation", 8);
        inputBody.AddChild(transposeRow);
        transposeRow.AddChild(UiKit.MakeLabel("移調", 14, UiKit.Muted));
        transposeRow.AddChild(UiKit.MakeButton(
            "−1 半音", () => TransposePoints(-1), fontSize: 13, compact: true, accent: UiKit.Cyan));
        transposeRow.AddChild(UiKit.MakeButton(
            "+1 半音", () => TransposePoints(1), fontSize: 13, compact: true, accent: UiKit.Cyan));
        _undoButton = UiKit.MakeButton(
            "撤回 [Ctrl+Z]", Undo, fontSize: 13, compact: true, accent: UiKit.Gold);
        _undoButton.Disabled = true;
        transposeRow.AddChild(_undoButton);
        _redoButton = UiKit.MakeButton(
            "重做 [Ctrl+Y]", Redo, fontSize: 13, compact: true, accent: UiKit.Gold);
        _redoButton.Disabled = true;
        transposeRow.AddChild(_redoButton);
        transposeRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        transposeRow.AddChild(UiKit.MakeLabel("Ctrl+Z 撤回 · Ctrl+Y 重做 · 移調同步更新座標與連線", 12, UiKit.Muted));

        VBoxContainer axisBody = AddDrawer(column, "座標軸與比例設定");

        var rangeRow = new HBoxContainer();
        rangeRow.AddThemeConstantOverride("separation", 8);
        axisBody.AddChild(rangeRow);

        rangeRow.AddChild(UiKit.MakeLabel("音域顯示", 14, UiKit.Muted));
        _rangeOption = new OptionButton { CustomMinimumSize = new Vector2(190f, 22f) };
        _rangeOption.AddItem("全部音域");
        _rangeOption.AddItem("C3–B3");
        _rangeOption.AddItem("C4–B4 中央八度");
        _rangeOption.AddItem("C5–B5");
        _rangeOption.AddItem("自訂八度");
        _rangeOption.Selected = 0;
        UiKit.StyleOptionButton(_rangeOption, 14);
        rangeRow.AddChild(_rangeOption);
        _rangeOption.ItemSelected += OnRangeSelected;

        rangeRow.AddChild(UiKit.MakeLabel("自訂低／高八度", 14, UiKit.Muted));
        _lowOctave = new SpinBox
        {
            MinValue = 0,
            MaxValue = 9,
            Value = 4,
            Step = 1,
            CustomMinimumSize = new Vector2(54f, 22f),
        };
        UiKit.StyleSpinBox(_lowOctave, 14);
        rangeRow.AddChild(_lowOctave);
        rangeRow.AddChild(UiKit.MakeLabel("–", 14, UiKit.Muted));
        _highOctave = new SpinBox
        {
            MinValue = 0,
            MaxValue = 9,
            Value = 4,
            Step = 1,
            CustomMinimumSize = new Vector2(54f, 22f),
        };
        UiKit.StyleSpinBox(_highOctave, 14);
        rangeRow.AddChild(_highOctave);
        _lowOctave.ValueChanged += _ => OnRangeChanged();
        _highOctave.ValueChanged += _ => OnRangeChanged();

        var axisModeRow = new HBoxContainer();
        axisModeRow.AddThemeConstantOverride("separation", 8);
        axisBody.AddChild(axisModeRow);
        axisModeRow.AddChild(UiKit.MakeLabel("X 軸模式", 14, UiKit.Muted));
        _xAxisOption = new OptionButton { CustomMinimumSize = new Vector2(300f, 22f) };
        _xAxisOption.AddItem("線性頻率差（Hz）");
        _xAxisOption.AddItem("平均半音距");
        _xAxisOption.AddItem("大調（Major · 全全半全全全半）");
        _xAxisOption.AddItem("小調（Minor · 全半全全半全全）");
        _xAxisOption.Selected = 0;
        UiKit.StyleOptionButton(_xAxisOption, 14);
        axisModeRow.AddChild(_xAxisOption);
        _xAxisOption.ItemSelected += OnXAxisModeSelected;

        axisModeRow.AddChild(UiKit.MakeLabel("主音", 14, UiKit.Muted));
        _tonicOption = new OptionButton { CustomMinimumSize = new Vector2(100f, 22f) };
        string[] tonicNames = ["C", "G", "D", "A", "E", "B", "F", "B♭", "E♭", "A♭", "D♭", "G♭"];
        foreach (string tonicName in tonicNames)
            _tonicOption.AddItem(tonicName);
        _tonicOption.Selected = 0;
        UiKit.StyleOptionButton(_tonicOption, 14);
        axisModeRow.AddChild(_tonicOption);
        _tonicOption.ItemSelected += OnTonicSelected;

        _spellingButton = UiKit.MakeButton(
            "拼寫：♯", ToggleSpelling, fontSize: 13, compact: true, accent: UiKit.Cyan);
        axisModeRow.AddChild(_spellingButton);
        _unitButton = UiKit.MakeButton("單位：音名", ToggleUnit, fontSize: 13, compact: true, accent: UiKit.Cyan);
        axisModeRow.AddChild(_unitButton);

        var scaleRow = new HBoxContainer();
        scaleRow.AddThemeConstantOverride("separation", 8);
        axisBody.AddChild(scaleRow);
        _xScaleSpin = AddScaleSpin(scaleRow, "X 寬度比例", 0.0001, 100000.0, value => { _xScale = (float)value; ApplyAxisScale(); MarkSettingsDirty(); });
        _yScaleSpin = AddScaleSpin(scaleRow, "Y 高度比例", 0.0001, 100000.0, value => { _yScale = (float)value; ApplyAxisScale(); MarkSettingsDirty(); });
        _zScaleSpin = AddScaleSpin(scaleRow, "Z 深度比例", 0.0001, 100000.0, value => { _zScale = (float)value; ApplyAxisScale(); MarkSettingsDirty(); });

        var gridRow = new HBoxContainer();
        gridRow.AddThemeConstantOverride("separation", 8);
        axisBody.AddChild(gridRow);
        _referenceGridButton = UiKit.MakeButton(
            "參考網格：開", ToggleReferenceGrid, fontSize: 13, compact: true, accent: UiKit.Cyan);
        gridRow.AddChild(_referenceGridButton);
        gridRow.AddChild(UiKit.MakeLabel(
            "X／Y／Z 刻度延伸成 XY、XZ、YZ 三個低透明度參考平面", 12, UiKit.Muted));

        VBoxContainer calculatorBody = AddDrawer(column, "樂理計算機 · 選取分析");
        calculatorBody.AddChild(UiKit.MakeLabel(
            "勾選至少 2 個點即時分析：音程結構 / 和弦 / 調性歸屬 / 和聲張力", 11, UiKit.Muted, wrap: true));
        _calcIntervalLabel = UiKit.MakeLabel("音程：請選取至少 2 點", 11, UiKit.Ink, wrap: true);
        calculatorBody.AddChild(_calcIntervalLabel);
        _calcChordLabel = UiKit.MakeLabel("和弦：—", 11, UiKit.Cyan);
        calculatorBody.AddChild(_calcChordLabel);
        _calcKeyLabel = UiKit.MakeLabel("調性歸屬：—", 11, UiKit.Ink, wrap: true);
        calculatorBody.AddChild(_calcKeyLabel);
        var tensionRow = new HBoxContainer();
        tensionRow.AddThemeConstantOverride("separation", 6);
        calculatorBody.AddChild(tensionRow);
        _calcTensionStatus = UiKit.MakeLabel("等待選取", 11, UiKit.Gold);
        tensionRow.AddChild(_calcTensionStatus);
        _calcTensionBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = 0,
            ShowPercentage = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(140f, 12f),
        };
        _calcTensionBar.AddThemeStyleboxOverride(
            "background", MakeCompactStyle(new Color(UiKit.InputSurface, 0.95f), UiKit.Line, 0, 0, 2));
        _calcTensionFill = MakeCompactStyle(UiKit.Cyan, UiKit.Cyan, 0, 0, 2, 0);
        _calcTensionBar.AddThemeStyleboxOverride("fill", _calcTensionFill);
        tensionRow.AddChild(_calcTensionBar);

        column.AddChild(UiKit.MakeLabel(
            "INTERACTION  ·  左鍵空白／右鍵 旋轉  ·  中鍵／Shift+右鍵 平移  ·  滾輪縮放  ·  H 切換 UI  ·  A W S E D F O G Y U J K 打點",
            13,
            UiKit.Muted));

        BuildPointsDrawer(panels);

        _toggleButton = UiKit.MakeButton("隱藏 UI [H]", ToggleUi, fontSize: 13, compact: true, accent: UiKit.Cyan);
        _toggleButton.AnchorLeft = 1f;
        _toggleButton.AnchorRight = 1f;
        _toggleButton.AnchorTop = 0f;
        _toggleButton.AnchorBottom = 0f;
        _toggleButton.OffsetLeft = -122f;
        _toggleButton.OffsetRight = -6f;
        _toggleButton.OffsetTop = 6f;
        _toggleButton.OffsetBottom = 28f;
        root.AddChild(_toggleButton);
        RefreshViewModeButtons();
        RefreshPointList();
        ApplyCompactStyle(root);
        SetNonInteractiveUiIgnore(root);
    }

    private static VBoxContainer AddDrawer(VBoxContainer column, string title)
    {
        PanelContainer panel = UiKit.MakePanel(
            new Color(UiKit.Surface, 0.93f), UiKit.Line, radius: 12, padding: 16);
        column.AddChild(panel);
        var stack = new VBoxContainer();
        stack.AddThemeConstantOverride("separation", 8);
        panel.AddChild(stack);
        Button header = UiKit.MakeButton("▼ " + title, null, fontSize: 15, compact: true, accent: UiKit.Cyan);
        header.Alignment = HorizontalAlignment.Left;
        header.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        stack.AddChild(header);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 8);
        stack.AddChild(body);
        header.Pressed += () =>
        {
            body.Visible = !body.Visible;
            header.Text = (body.Visible ? "▼ " : "▶ ") + title;
        };
        return body;
    }

    private static StyleBoxFlat MakeCompactStyle(
        Color background,
        Color border,
        int padX = 6,
        int padY = 2,
        int radius = 2,
        int borderWidth = 1)
    {
        return new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            AntiAliasing = false,
        };
    }

    private static void CompactStyleState(Control control, string state, int padX, int padY, int radius)
    {
        if (control.GetThemeStylebox(state) is not StyleBoxFlat source)
            return;
        var compact = (StyleBoxFlat)source.Duplicate();
        compact.CornerRadiusTopLeft = radius;
        compact.CornerRadiusTopRight = radius;
        compact.CornerRadiusBottomLeft = radius;
        compact.CornerRadiusBottomRight = radius;
        compact.ContentMarginLeft = padX;
        compact.ContentMarginRight = padX;
        compact.ContentMarginTop = padY;
        compact.ContentMarginBottom = padY;
        compact.AntiAliasing = false;
        control.AddThemeStyleboxOverride(state, compact);
    }

    private static void CompactButtonChrome(Button button)
    {
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            CompactStyleState(button, state, 6, 2, 2);
    }

    private static void CompactCheckBoxStyle(CheckBox check)
    {
        check.AddThemeFontSizeOverride("font_size", 11);
        check.AddThemeConstantOverride("icon_max_width", 14);
        check.AddThemeConstantOverride("h_separation", 4);
        Color bright = new(0.72f, 0.84f, 1f, 0.95f);
        check.AddThemeStyleboxOverride("normal", MakeCompactStyle(
            new Color(UiKit.InputSurface, 0.92f), bright, 6, 2, 2));
        check.AddThemeStyleboxOverride("hover", MakeCompactStyle(
            new Color(UiKit.Cyan, 0.16f), UiKit.Cyan, 6, 2, 2));
        check.AddThemeStyleboxOverride("pressed", MakeCompactStyle(
            new Color(UiKit.Cyan, 0.24f), UiKit.Cyan, 6, 2, 2));
        check.AddThemeStyleboxOverride("hover_pressed", MakeCompactStyle(
            new Color(UiKit.Cyan, 0.28f), UiKit.Cyan, 6, 2, 2));
        check.AddThemeStyleboxOverride("disabled", MakeCompactStyle(
            new Color(0.10f, 0.12f, 0.16f, 0.75f), new Color(0.5f, 0.6f, 0.75f, 0.6f), 6, 2, 2));
        check.AddThemeStyleboxOverride("focus", MakeCompactStyle(
            Colors.Transparent, UiKit.Cyan, 6, 2, 2, 2));
    }

    private static void CompactLineEditStyle(LineEdit edit)
    {
        edit.AddThemeFontSizeOverride("font_size", 12);
        foreach (string state in new[] { "normal", "focus", "read_only" })
            CompactStyleState(edit, state, 6, 2, 2);
        edit.CustomMinimumSize = new Vector2(edit.CustomMinimumSize.X, 22f);
    }

    private static void CompactOptionPopup(PopupMenu popup)
    {
        popup.AddThemeFontSizeOverride("font_size", 11);
        popup.AddThemeConstantOverride("v_separation", 3);
        popup.AddThemeStyleboxOverride(
            "panel", MakeCompactStyle(new Color(UiKit.Surface, 0.995f), UiKit.Line, 6, 2, 2));
        popup.AddThemeStyleboxOverride(
            "hover", MakeCompactStyle(new Color(UiKit.Cyan, 0.14f), new Color(UiKit.Cyan, 0.52f), 6, 2, 2));
        foreach (Node child in popup.GetChildren(true))
        {
            if (child is Control popupControl)
                ApplyCompactStyle(popupControl);
        }
    }

    /// <summary>Plot 專屬 WinForms-like 緊湊主題：不改全平台 UiKit，只在這個工具遞迴覆寫。</summary>
    private static void ApplyCompactStyle(Control control)
    {
        if (control is Label label)
            label.AddThemeFontSizeOverride("font_size", 11);
        else if (control is CheckBox check)
        {
            CompactCheckBoxStyle(check);
            check.CustomMinimumSize = new Vector2(Mathf.Min(check.CustomMinimumSize.X, 24f), 20f);
        }
        else if (control is OptionButton option)
        {
            option.AddThemeFontSizeOverride("font_size", 11);
            CompactButtonChrome(option);
            option.CustomMinimumSize = new Vector2(option.CustomMinimumSize.X, 22f);
            CompactOptionPopup(option.GetPopup());
        }
        else if (control is Button button)
        {
            button.AddThemeFontSizeOverride("font_size", 11);
            CompactButtonChrome(button);
            button.CustomMinimumSize = new Vector2(button.CustomMinimumSize.X, 22f);
        }
        else if (control is LineEdit edit)
            CompactLineEditStyle(edit);
        else if (control is SpinBox spin)
        {
            spin.AddThemeFontSizeOverride("font_size", 12);
            LineEdit? spinEdit = spin.GetLineEdit();
            if (spinEdit != null)
                CompactLineEditStyle(spinEdit);
            spin.CustomMinimumSize = new Vector2(spin.CustomMinimumSize.X, 22f);
        }
        else if (control is PanelContainer panel)
            CompactStyleState(panel, "panel", 6, 2, 2);
        else if (control is VScrollBar bar)
            bar.CustomMinimumSize = new Vector2(6f, 0f);

        if (control is BoxContainer box)
            box.AddThemeConstantOverride("separation", 3);

        foreach (Node child in control.GetChildren(true))
        {
            if (child is Control childControl)
                ApplyCompactStyle(childControl);
        }
    }

    private void BuildPointsDrawer(Control panels)
    {
        var dock = new Control
        {
            Name = "PointsDock",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _pointsDock = dock;
        panels.AddChild(dock);
        dock.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _pointsDrawerPanel = UiKit.MakePanel(
            new Color(UiKit.Surface, 0.94f), new Color(UiKit.Line, 0.95f), radius: 12, padding: 12);
        _pointsDrawerPanel.Name = "PointsDrawer";
        _pointsDrawerPanel.AnchorLeft = 0f;
        _pointsDrawerPanel.AnchorRight = 0f;
        _pointsDrawerPanel.AnchorTop = 1f;
        _pointsDrawerPanel.AnchorBottom = 1f;
        dock.AddChild(_pointsDrawerPanel);

        var stack = new VBoxContainer();
        stack.AddThemeConstantOverride("separation", 6);
        _pointsDrawerPanel.AddChild(stack);
        _pointsDrawerHeader = UiKit.MakeButton(
            "▼ 已建立點列表 (00)", TogglePointsDrawer, fontSize: 14, compact: true, accent: UiKit.Cyan);
        _pointsDrawerHeader.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _pointsDrawerHeader.Alignment = HorizontalAlignment.Left;
        stack.AddChild(_pointsDrawerHeader);

        _pointsDrawerBody = new VBoxContainer();
        _pointsDrawerBody.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _pointsDrawerBody.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        stack.AddChild(_pointsDrawerBody);
        _pointsConnectionsSplit = new VSplitContainer
        {
            Name = "PointsConnectionsSplit",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 130f),
        };
        _pointsDrawerBody.AddChild(_pointsConnectionsSplit);
        var pointsPane = new VBoxContainer
        {
            Name = "PointsPane",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        _pointsPane = pointsPane;
        pointsPane.SizeFlagsStretchRatio = 0.63f;
        pointsPane.AddThemeConstantOverride("separation", 3);
        _pointsConnectionsSplit.AddChild(pointsPane);
        var connectionsPane = new VBoxContainer
        {
            Name = "ConnectionsPane",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        _connectionsPane = connectionsPane;
        connectionsPane.SizeFlagsStretchRatio = 0.37f;
        connectionsPane.AddThemeConstantOverride("separation", 3);
        _pointsConnectionsSplit.AddChild(connectionsPane);

        var selectionRow = new HBoxContainer();
        selectionRow.AddThemeConstantOverride("separation", 8);
        pointsPane.AddChild(selectionRow);
        _closeShapeCheck = new CheckBox
        {
            Text = "閉合圖形",
            ButtonPressed = false,
            CustomMinimumSize = new Vector2(0f, 32f),
        };
        _closeShapeCheck.AddThemeColorOverride("font_color", UiKit.Ink);
        _closeShapeCheck.AddThemeColorOverride("font_pressed_color", UiKit.Cyan);
        _closeShapeCheck.AddThemeColorOverride("font_hover_color", UiKit.Cyan);
        _closeShapeCheck.AddThemeFontSizeOverride("font_size", 13);
        selectionRow.AddChild(_closeShapeCheck);
        selectionRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        selectionRow.AddChild(UiKit.MakeButton(
            "全選", SelectAllPoints, fontSize: 13, compact: true, accent: UiKit.Cyan));
        selectionRow.AddChild(UiKit.MakeButton(
            "取消全選", ClearPointSelection, fontSize: 13, compact: true, accent: UiKit.Cyan));

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 8);
        pointsPane.AddChild(actionRow);
        _connectSelectedButton = UiKit.MakeButton(
            "連接所選點", ConnectSelectedPoints, fontSize: 13, compact: true, accent: UiKit.Gold);
        _connectSelectedButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _connectSelectedButton.Disabled = true;
        actionRow.AddChild(_connectSelectedButton);
        _clearConnectionsButton = UiKit.MakeButton(
            "清除所選連線", ClearSelectedConnections, fontSize: 13, compact: true, accent: UiKit.Error);
        _clearConnectionsButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _clearConnectionsButton.Disabled = true;
        actionRow.AddChild(_clearConnectionsButton);

        var selectionActions = new HBoxContainer();
        selectionActions.AddThemeConstantOverride("separation", 3);
        pointsPane.AddChild(selectionActions);
        _hideSelectedPointsButton = UiKit.MakeButton(
            "隱藏/顯示所選點", ToggleHideSelectedPoints, fontSize: 11, compact: true, accent: UiKit.Cyan);
        _hideSelectedPointsButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _hideSelectedPointsButton.Disabled = true;
        selectionActions.AddChild(_hideSelectedPointsButton);
        _deleteSelectedButton = UiKit.MakeButton(
            "刪除所選 [Del]", DeleteSelectedPoints, fontSize: 11, compact: true, accent: UiKit.Error);
        _deleteSelectedButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _deleteSelectedButton.Disabled = true;
        selectionActions.AddChild(_deleteSelectedButton);

        var scroll = new ScrollContainer
        {
            Name = "PointsScroll",
            CustomMinimumSize = new Vector2(0f, 48f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        pointsPane.AddChild(scroll);
        UiKit.StyleScrollBar(scroll.GetVScrollBar());
        _pointsList = new VBoxContainer
        {
            Name = "PointsList",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _pointsList.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_pointsList);

        var connectionHeader = new HBoxContainer();
        connectionHeader.AddThemeConstantOverride("separation", 3);
        connectionsPane.AddChild(connectionHeader);
        _connectionsCountLabel = UiKit.MakeLabel("連線群組 (00)", 11, UiKit.Muted);
        connectionHeader.AddChild(_connectionsCountLabel);
        connectionHeader.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _selectAllConnectionsCheck = new CheckBox
        {
            Text = "全選連線",
            ButtonPressed = false,
            CustomMinimumSize = new Vector2(0f, 20f),
        };
        CompactCheckBoxStyle(_selectAllConnectionsCheck);
        _selectAllConnectionsCheck.Toggled += pressed => SetAllConnectionsSelected(pressed);
        connectionHeader.AddChild(_selectAllConnectionsCheck);

        var connectionScroll = new ScrollContainer
        {
            Name = "ConnectionsScroll",
            CustomMinimumSize = new Vector2(0f, 40f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        connectionsPane.AddChild(connectionScroll);
        UiKit.StyleScrollBar(connectionScroll.GetVScrollBar());
        _connectionsList = new VBoxContainer
        {
            Name = "ConnectionsList",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _connectionsList.AddThemeConstantOverride("separation", 3);
        connectionScroll.AddChild(_connectionsList);
        BuildDockResizeHandles(dock);
        ApplyDockLayout();
    }

    private void BuildDockResizeHandles(Control dock)
    {
        _dockWidthHandle = MakeDockResizeHandle(
            dock, "DockResizeWidth", Control.CursorShape.Hsize, true, false, false,
            new Color(UiKit.Cyan, 0.30f));
        _dockTopHandle = MakeDockResizeHandle(
            dock, "DockResizeTop", Control.CursorShape.Vsize, false, true, true,
            new Color(0.55f, 0.68f, 0.85f, 0.35f));
        ColorRect topHandle = _dockTopHandle;
        Color topHandleIdle = new(0.55f, 0.68f, 0.85f, 0.35f);
        topHandle.MouseEntered += () => topHandle.Color = new Color(UiKit.Cyan, 0.92f);
        topHandle.MouseExited += () => topHandle.Color = topHandleIdle;
        _dockHeightHandle = MakeDockResizeHandle(
            dock, "DockResizeHeight", Control.CursorShape.Vsize, false, true, false,
            new Color(UiKit.Cyan, 0.30f));
        _dockCornerHandle = MakeDockResizeHandle(
            dock, "DockResizeWidthHeight", Control.CursorShape.Fdiagsize, true, true, false,
            new Color(UiKit.Gold, 0.55f));
    }

    private ColorRect MakeDockResizeHandle(
        Control dock,
        string name,
        Control.CursorShape cursor,
        bool horizontal,
        bool vertical,
        bool invertVertical,
        Color color)
    {
        var handle = new ColorRect
        {
            Name = name,
            Color = color,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = cursor,
        };
        handle.AddToGroup("plot_resize_handle");
        handle.AnchorLeft = 0f;
        handle.AnchorRight = 0f;
        handle.AnchorTop = 1f;
        handle.AnchorBottom = 1f;
        handle.GuiInput += @event =>
            OnDockResizeHandleGuiInput(@event, horizontal, vertical, invertVertical);
        dock.AddChild(handle);
        return handle;
    }

    private bool TryBeginLeftPanelResize(Vector2 position)
    {
        if (!_pointsDrawerExpanded)
            return false;
        if (_dockCornerHandle != null && _dockCornerHandle.GetGlobalRect().HasPoint(position))
        {
            BeginDockHandleResize(true, true, false);
            return true;
        }
        if (_dockTopHandle != null && _dockTopHandle.GetGlobalRect().HasPoint(position))
        {
            BeginDockHandleResize(false, true, true);
            return true;
        }
        if (_dockWidthHandle != null && _dockWidthHandle.GetGlobalRect().HasPoint(position))
        {
            BeginDockHandleResize(true, false, false);
            return true;
        }
        if (_dockHeightHandle != null && _dockHeightHandle.GetGlobalRect().HasPoint(position))
        {
            BeginDockHandleResize(false, true, false);
            return true;
        }
        if (_pointsPane != null && _connectionsPane != null &&
            GodotObject.IsInstanceValid(_pointsPane) && GodotObject.IsInstanceValid(_connectionsPane))
        {
            Rect2 upper = _pointsPane.GetGlobalRect();
            Rect2 lower = _connectionsPane.GetGlobalRect();
            float left = Mathf.Min(upper.Position.X, lower.Position.X);
            float right = Mathf.Max(upper.End.X, lower.End.X);
            if (position.X >= left && position.X <= right &&
                position.Y >= upper.End.Y - 3f && position.Y <= lower.Position.Y + 3f)
            {
                _isResizingLeftPanel = true;
                _resizeFromSplitContainer = true;
                _splitResizeViaInput = true;
                _splitResizeStartOffset = GetPointsConnectionSplitOffset();
                _dockResizeAccumulated = Vector2.Zero;
                _dragMode = DragMode.None;
                _dragButton = MouseButton.Left;
                return true;
            }
        }
        return false;
    }

    private void BeginDockHandleResize(bool horizontal, bool vertical, bool invertVertical)
    {
        _isResizingLeftPanel = true;
        _resizeFromSplitContainer = false;
        _splitResizeViaInput = false;
        _dockResizeHorizontal = horizontal;
        _dockResizeVertical = vertical;
        _dockResizeInvertY = invertVertical;
        _dockResizeStartWidth = _dockWidth;
        _dockResizeStartHeight = _dockHeight;
        _dockResizeAccumulated = Vector2.Zero;
        _dragMode = DragMode.None;
        _dragButton = MouseButton.Left;
    }

    private void UpdateSplitFromResize()
    {
        int newOffset = Math.Clamp(
            _splitResizeStartOffset + (int)_dockResizeAccumulated.Y, -4096, 4096);
        _splitOffset = newOffset;
        SetPointsConnectionSplitOffset(newOffset);
        _observedSplitOffset = GetPointsConnectionSplitOffset();
        MarkSettingsDirty();
    }

    private void OnDockResizeHandleGuiInput(
        InputEvent @event,
        bool horizontal,
        bool vertical,
        bool invertVertical)
    {
        if (@event is InputEventMouseButton mouse &&
            mouse.ButtonIndex == MouseButton.Left && mouse.Pressed)
        {
            BeginDockHandleResize(horizontal, vertical, invertVertical);
            GetViewport().SetInputAsHandled();
        }
    }

    private void UpdateDockSizeFromResize()
    {
        float availableWidth = (_pointsDock?.Size.X ?? 1280f) - DockMargin * 2f;
        float availableHeight = (_pointsDock?.Size.Y ?? 720f) - DockMargin * 2f;
        if (_dockResizeHorizontal)
            _dockWidth = Mathf.Clamp(
                _dockResizeStartWidth + _dockResizeAccumulated.X,
                MinDockWidth, Mathf.Max(MinDockWidth, availableWidth));
        if (_dockResizeVertical)
        {
            float deltaY = _dockResizeInvertY
                ? -_dockResizeAccumulated.Y
                : _dockResizeAccumulated.Y;
            _dockHeight = Mathf.Clamp(
                _dockResizeStartHeight + deltaY,
                MinDockHeight, Mathf.Max(MinDockHeight, availableHeight));
        }
        ApplyDockLayout();
        MarkSettingsDirty();
    }

    private bool IsHoveringResizeControl()
    {
        Control? hovered = GetViewport().GuiGetHoveredControl();
        if (hovered == null)
            return false;
        if (hovered.IsInGroup("plot_resize_handle"))
            return true;
        for (Node? node = hovered; node != null; node = node.GetParent())
        {
            if (node == _pointsConnectionsSplit)
                return true;
        }
        return false;
    }

    private void ApplyDockLayout()
    {
        if (_pointsDrawerPanel == null)
            return;
        float visibleHeight = _pointsDrawerExpanded ? _dockHeight : 28f;
        float left = DockMargin;
        float right = DockMargin + _dockWidth;
        float top = -DockMargin - visibleHeight;
        float bottom = -DockMargin;
        _pointsDrawerPanel.OffsetLeft = left;
        _pointsDrawerPanel.OffsetRight = right;
        _pointsDrawerPanel.OffsetTop = top;
        _pointsDrawerPanel.OffsetBottom = bottom;

        if (_dockWidthHandle != null)
        {
            _dockWidthHandle.OffsetLeft = right - 2f;
            _dockWidthHandle.OffsetRight = right + 3f;
            _dockWidthHandle.OffsetTop = top + 8f;
            _dockWidthHandle.OffsetBottom = bottom;
            _dockWidthHandle.Visible = _pointsDrawerExpanded;
        }
        if (_dockHeightHandle != null)
        {
            _dockHeightHandle.OffsetLeft = left;
            _dockHeightHandle.OffsetRight = right;
            _dockHeightHandle.OffsetTop = bottom - 2f;
            _dockHeightHandle.OffsetBottom = bottom + 3f;
            _dockHeightHandle.Visible = _pointsDrawerExpanded;
        }
        if (_dockTopHandle != null)
        {
            _dockTopHandle.OffsetLeft = left;
            _dockTopHandle.OffsetRight = right;
            _dockTopHandle.OffsetTop = top - 3f;
            _dockTopHandle.OffsetBottom = top + 3f;
            _dockTopHandle.Visible = _pointsDrawerExpanded;
        }
        if (_dockCornerHandle != null)
        {
            _dockCornerHandle.OffsetLeft = right - 5f;
            _dockCornerHandle.OffsetRight = right + 4f;
            _dockCornerHandle.OffsetTop = bottom - 4f;
            _dockCornerHandle.OffsetBottom = bottom + 5f;
            _dockCornerHandle.Visible = _pointsDrawerExpanded;
        }
        if (_pointsConnectionsSplit != null && _pointsDrawerExpanded)
        {
            SetPointsConnectionSplitOffset(Math.Clamp(_splitOffset, -4096, 4096));
            _observedSplitOffset = GetPointsConnectionSplitOffset();
        }
    }

    private int GetPointsConnectionSplitOffset()
    {
        if (_pointsConnectionsSplit == null || !GodotObject.IsInstanceValid(_pointsConnectionsSplit))
            return _splitOffset;
        int[] offsets = _pointsConnectionsSplit.SplitOffsets;
        return offsets.Length > 0 ? offsets[0] : _splitOffset;
    }

    private void SetPointsConnectionSplitOffset(int offset)
    {
        if (_pointsConnectionsSplit == null || !GodotObject.IsInstanceValid(_pointsConnectionsSplit))
            return;
        int[] offsets = _pointsConnectionsSplit.SplitOffsets;
        if (offsets.Length == 0)
            offsets = [offset];
        else
            offsets[0] = offset;
        _pointsConnectionsSplit.SplitOffsets = offsets;
    }

    private void TogglePointsDrawer()
    {
        _pointsDrawerExpanded = !_pointsDrawerExpanded;
        if (_pointsDrawerBody != null)
            _pointsDrawerBody.Visible = _pointsDrawerExpanded;
        ApplyDockLayout();
        RefreshPointList();
    }

    private void RefreshPointList()
    {
        if (_pointsList == null || _pointsDrawerHeader == null)
            return;

        foreach (Node child in _pointsList.GetChildren())
        {
            _pointsList.RemoveChild(child);
            child.QueueFree();
        }
        _hoveredPoint = null;
        if (_selectedDropPoint != null && !_points.Contains(_selectedDropPoint))
            _selectedDropPoint = null;
        _pointsDrawerHeader.Text =
            (_pointsDrawerExpanded ? "▼ " : "▶ ") + $"已建立點列表 ({_points.Count:00})";
        if (_points.Count == 0)
        {
            _pointsList.AddChild(UiKit.MakeLabel("尚無點。手動輸入或彈 MIDI 開始。", 13, UiKit.Muted, wrap: true));
            UpdateConnectionButtons();
            RefreshConnectionList();
            RefreshCalculator();
            RefreshAllPointHighlights();
            RefreshPointLabels();
            RebuildDropLines();
            return;
        }

        for (int i = 0; i < _points.Count; i++)
        {
            PlotPoint point = _points[i];
            MeshInstance3D dot = point.Dot;
            Color accent = i % 2 == 0 ? UiKit.Gold : UiKit.Cyan;
            var row = new PanelContainer();
            row.AddThemeStyleboxOverride("panel", MakeCompactStyle(
                new Color(UiKit.InputSurface, 0.86f), new Color(UiKit.Line, 0.9f), 4, 0, 2));
            row.Name = $"PointRow{i + 1:00}";
            row.MouseFilter = Control.MouseFilterEnum.Pass;
            row.MouseEntered += () => SetHoveredPoint(point, true);
            row.MouseExited += () => SetHoveredPoint(point, false);
            _pointsList.AddChild(row);

            var content = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            content.AddThemeConstantOverride("separation", 3);
            row.AddChild(content);
            var check = new CheckBox
            {
                ButtonPressed = point.SelectedForConnection,
                CustomMinimumSize = new Vector2(20f, 20f),
                TooltipText = "勾選此點以手動連線",
            };
            CompactCheckBoxStyle(check);
            check.Toggled += pressed =>
            {
                point.SelectedForConnection = pressed;
                if (pressed)
                    _selectedDropPoint = point;
                else if (_selectedDropPoint == point)
                    _selectedDropPoint = FirstSelectedPoint();
                UpdateConnectionButtons();
                RebuildDropLines();
                RefreshCalculator();
                RefreshAllPointHighlights();
            };
            content.AddChild(check);
            Label number = UiKit.MakeLabel($"{i + 1:00}", 11, accent);
            number.CustomMinimumSize = new Vector2(20f, 0f);
            content.AddChild(number);
            string noteName = HarmonicCoordinateCalculator.MidiToNoteName(point.MidiPitch, _preferFlats);
            string frequency = point.FrequencyHz.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            Label info = UiKit.MakeLabel($"{noteName} · {frequency}Hz", 11, UiKit.Ink);
            info.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            info.ClipText = true;
            content.AddChild(info);
            Button eye = UiKit.MakeButton(
                point.IsHidden ? "顯" : "隱", () => TogglePointHidden(point),
                fontSize: 11, compact: true, accent: UiKit.Cyan);
            eye.TooltipText = "顯示／隱藏此點";
            ApplyCompactStyle(eye);
            foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
                CompactStyleState(eye, state, 6, 1, 2);
            eye.CustomMinimumSize = new Vector2(20f, 20f);
            content.AddChild(eye);
            Button remove = UiKit.MakeButton("×", () => DeletePoint(point), fontSize: 11, compact: true, accent: UiKit.Error);
            ApplyCompactStyle(remove);
            foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
                CompactStyleState(remove, state, 6, 1, 2);
            remove.CustomMinimumSize = new Vector2(20f, 20f);
            content.AddChild(remove);
        }
        UpdateConnectionButtons();
        RefreshConnectionList();
        RefreshCalculator();
        RefreshAllPointHighlights();
        RefreshPointLabels();
        RebuildDropLines();
    }

    private PlotPoint? FirstSelectedPoint()
    {
        foreach (PlotPoint point in _points)
        {
            if (point.SelectedForConnection)
                return point;
        }
        return null;
    }

    private void SetHoveredPoint(PlotPoint point, bool hovered)
    {
        if (hovered)
            _hoveredPoint = point;
        else if (_hoveredPoint == point)
            _hoveredPoint = null;
        UpdatePointHighlight(point);
        RefreshPointLabels();
        RebuildDropLines();
    }

    private void UpdatePointHighlight(PlotPoint point)
    {
        if (!GodotObject.IsInstanceValid(point.Dot))
            return;
        if (point.Dot.MaterialOverride is StandardMaterial3D material)
            material.AlbedoColor = point.SelectedForConnection ? SelectedHighlightColor : point.BaseColor;
        float scale = _hoveredPoint == point ? 1.6f : point.SelectedForConnection ? 1.2f : 1f;
        point.Dot.Scale = new Vector3(scale, scale, scale);
    }

    private void RefreshAllPointHighlights()
    {
        foreach (PlotPoint point in _points)
            UpdatePointHighlight(point);
    }

    private static (long X, long Y, long Z) PositionKey(Vector3 worldPosition)
    {
        return (
            (long)Math.Round(worldPosition.X * 1000.0),
            (long)Math.Round(worldPosition.Y * 1000.0),
            (long)Math.Round(worldPosition.Z * 1000.0));
    }

    private void RefreshPointLabels()
    {
        var labeledPositions = new HashSet<(long X, long Y, long Z)>();
        foreach (PlotPoint point in _points)
        {
            if (point.Label == null)
                continue;
            bool firstAtPosition = point.Dot.Visible && labeledPositions.Add(PositionKey(point.WorldPosition));
            point.Label.Visible = _showPointLabels && !_hideAllPoints && !point.IsHidden && firstAtPosition;
            point.Label.Position = new Vector3(0f, 0.24f, 0f);
            if (_showHz)
            {
                point.Label.Text =
                    $"{point.FrequencyHz.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}Hz";
            }
            else
            {
                point.Label.Text = HarmonicCoordinateCalculator.MidiToNoteName(point.MidiPitch, _preferFlats);
            }
        }
    }

    private void TogglePointLabels()
    {
        _showPointLabels = !_showPointLabels;
        if (_pointLabelsButton != null)
            _pointLabelsButton.Text = _showPointLabels ? "點標籤：開" : "點標籤：關";
        RefreshPointLabels();
    }

    private void ToggleHideAllPoints()
    {
        _hideAllPoints = !_hideAllPoints;
        if (_hideAllPointsButton != null)
            _hideAllPointsButton.Text = _hideAllPoints ? "顯示所有點" : "隱藏所有點";
        ApplyRange();
    }

    private void ToggleHideAllLines()
    {
        _hideAllLines = !_hideAllLines;
        if (_hideAllLinesButton != null)
            _hideAllLinesButton.Text = _hideAllLines ? "顯示所有連線" : "隱藏所有連線";
        RebuildLines();
    }

    private void TogglePointHidden(PlotPoint point)
    {
        point.IsHidden = !point.IsHidden;
        ApplyRange();
        RefreshPointList();
    }

    private void ToggleHideSelectedPoints()
    {
        var selected = new List<PlotPoint>();
        foreach (PlotPoint point in _points)
        {
            if (point.SelectedForConnection)
                selected.Add(point);
        }
        if (selected.Count == 0)
            return;
        bool shouldHide = false;
        foreach (PlotPoint point in selected)
        {
            if (!point.IsHidden)
            {
                shouldHide = true;
                break;
            }
        }
        PushUndoSnapshot();
        foreach (PlotPoint point in selected)
            point.IsHidden = shouldHide;
        ApplyRange();
        RefreshPointList();
    }

    private void OnDefaultColorChanged(Color color)
    {
        _defaultPointColor = color;
        RefreshGhostMaterial();
        MarkSettingsDirty();
    }

    private void ApplyColorToSelectedPoints()
    {
        if (_pointColorPicker == null)
            return;
        var selected = new List<PlotPoint>();
        foreach (PlotPoint point in _points)
        {
            if (point.SelectedForConnection)
                selected.Add(point);
        }
        if (selected.Count == 0)
            return;
        PushUndoSnapshot();
        foreach (PlotPoint point in selected)
            point.BaseColor = _pointColorPicker.Color;
        RefreshAllPointHighlights();
        MarkSettingsDirty();
    }

    private void ToggleLivePreview()
    {
        _livePreview = !_livePreview;
        if (_livePreviewButton != null)
            _livePreviewButton.Text = _livePreview ? "即時預覽：開" : "即時預覽：關";
        if (!_livePreview)
            ClearGhosts();
    }

    private void ShowGhost(HeldNote held)
    {
        var key = (held.InstrumentId, held.MidiPitch);
        if (_ghosts.Remove(key, out GhostPoint? previous))
        {
            if (GodotObject.IsInstanceValid(previous.Dot))
                previous.Dot.QueueFree();
        }
        double frequency = HarmonicCoordinateCalculator.MidiToFrequency(held.MidiPitch);
        HarmonicCoordinate coordinate = HarmonicCoordinateCalculator.FromFrequency(
            frequency, _xAxisMode, _tonicMidi);
        var dot = new MeshInstance3D
        {
            Mesh = _dotMesh,
            MaterialOverride = _ghostMaterial,
            Position = ToWorld(coordinate),
            Scale = new Vector3(1.12f, 1.12f, 1.12f),
        };
        _ghostRoot.AddChild(dot);
        _ghosts[key] = new GhostPoint { Dot = dot, FrequencyHz = frequency, MidiPitch = held.MidiPitch };
        RefreshCalculator();
        RebuildDropLines();
    }

    private void OnNoteReleased(string instrumentId, int midiPitch)
    {
        if (!_ghosts.Remove((instrumentId, midiPitch), out GhostPoint? ghost))
            return;
        if (GodotObject.IsInstanceValid(ghost.Dot))
            ghost.Dot.QueueFree();
        RefreshCalculator();
        RebuildDropLines();
    }

    private void ClearGhosts()
    {
        foreach (GhostPoint ghost in _ghosts.Values)
        {
            if (GodotObject.IsInstanceValid(ghost.Dot))
                ghost.Dot.QueueFree();
        }
        _ghosts.Clear();
        RefreshCalculator();
        RebuildDropLines();
    }

    private void RefreshGhostPositions()
    {
        foreach (GhostPoint ghost in _ghosts.Values)
        {
            if (!GodotObject.IsInstanceValid(ghost.Dot))
                continue;
            HarmonicCoordinate coordinate = HarmonicCoordinateCalculator.FromFrequency(
                ghost.FrequencyHz, _xAxisMode, _tonicMidi);
            ghost.Dot.Position = ToWorld(coordinate);
        }
    }

    private void RefreshGhostMaterial()
    {
        _ghostMaterial.AlbedoColor = new Color(_defaultPointColor, 0.46f);
        _ghostMaterial.Emission = _defaultPointColor;
    }

    private void MarkSettingsDirty()
    {
        _settingsDirty = true;
        _settingsSaveDelay = 0.35f;
    }

    private void LoadSettings()
    {
        if (!Godot.FileAccess.FileExists(SettingsPath))
            return;
        var config = new ConfigFile();
        if (config.Load(SettingsPath) != Error.Ok)
            return;
        int version = (int)config.GetValue("meta", "version", 0);
        _dockWidth = Mathf.Clamp(
            (float)(double)config.GetValue("layout", "dock_width", _dockWidth),
            MinDockWidth, 2000f);
        if (version >= SettingsVersion)
        {
            _dockHeight = Mathf.Clamp(
                (float)(double)config.GetValue("layout", "dock_height", _dockHeight),
                MinDockHeight, 2000f);
            _splitOffset = Math.Clamp(
                (int)config.GetValue("layout", "split_offset", _splitOffset), -4096, 4096);
        }
        _xScale = Mathf.Clamp(
            (float)(double)config.GetValue("view", "x_scale", _xScale), 0.0001f, 100000f);
        _yScale = Mathf.Clamp(
            (float)(double)config.GetValue("view", "y_scale", _yScale), 0.0001f, 100000f);
        _zScale = Mathf.Clamp(
            (float)(double)config.GetValue("view", "z_scale", _zScale), 0.0001f, 100000f);
        _defaultPointColor = (Color)config.GetValue(
            "visual", "default_point_color", _defaultPointColor);
    }

    private void SaveSettings()
    {
        _settingsDirty = false;
        _settingsSaveDelay = 0f;
        if (_pointsConnectionsSplit != null && _pointsDrawerExpanded)
            _splitOffset = GetPointsConnectionSplitOffset();
        var config = new ConfigFile();
        config.SetValue("meta", "version", SettingsVersion);
        config.SetValue("layout", "dock_width", _dockWidth);
        config.SetValue("layout", "dock_height", _dockHeight);
        config.SetValue("layout", "split_offset", _splitOffset);
        config.SetValue("view", "x_scale", _xScale);
        config.SetValue("view", "y_scale", _yScale);
        config.SetValue("view", "z_scale", _zScale);
        config.SetValue("visual", "default_point_color", _defaultPointColor);
        config.Save(SettingsPath);
    }

    private void UpdateConnectionButtons()
    {
        int selectedCount = 0;
        foreach (PlotPoint point in _points)
        {
            if (point.SelectedForConnection)
                selectedCount++;
        }
        if (_connectSelectedButton != null)
            _connectSelectedButton.Disabled = selectedCount < 2;
        if (_clearConnectionsButton != null)
            _clearConnectionsButton.Disabled = !AnySelectedConnection();
        if (_deleteSelectedButton != null)
            _deleteSelectedButton.Disabled = selectedCount == 0;
        if (_hideSelectedPointsButton != null)
            _hideSelectedPointsButton.Disabled = selectedCount == 0;
        if (_applySelectedColorButton != null)
            _applySelectedColorButton.Disabled = selectedCount == 0;
    }

    private void SelectAllPoints()
    {
        foreach (PlotPoint point in _points)
            point.SelectedForConnection = true;
        if (_selectedDropPoint == null)
            _selectedDropPoint = FirstSelectedPoint();
        RefreshPointList();
    }

    private void ClearPointSelection()
    {
        foreach (PlotPoint point in _points)
            point.SelectedForConnection = false;
        _selectedDropPoint = null;
        RefreshPointList();
    }

    private void ConnectSelectedPoints()
    {
        var selected = new List<PlotPoint>();
        foreach (PlotPoint point in _points)
        {
            if (point.SelectedForConnection)
                selected.Add(point);
        }
        if (selected.Count < 2)
            return;

        PushUndoSnapshot();
        var group = new ConnectionGroup { Closed = _closeShapeCheck?.ButtonPressed ?? false };
        group.Points.AddRange(selected);
        _connectionGroups.Add(group);
        foreach (PlotPoint point in selected)
            point.SelectedForConnection = false;
        _selectedDropPoint = null;
        RebuildLines();
        RefreshPointList();
    }

    private bool AnySelectedConnection()
    {
        foreach (ConnectionGroup group in _connectionGroups)
        {
            if (group.SelectedForClear)
                return true;
        }
        return false;
    }

    private void ClearSelectedConnections()
    {
        if (!AnySelectedConnection())
            return;
        PushUndoSnapshot();
        _connectionGroups.RemoveAll(group => group.SelectedForClear);
        RebuildLines();
        RefreshConnectionList();
        UpdateConnectionButtons();
    }

    private void SetAllConnectionsSelected(bool selected)
    {
        foreach (ConnectionGroup group in _connectionGroups)
            group.SelectedForClear = selected;
        RefreshConnectionList();
        UpdateConnectionButtons();
    }

    private void RefreshConnectionList()
    {
        if (_connectionsList == null || _connectionsCountLabel == null || _selectAllConnectionsCheck == null)
            return;

        foreach (Node child in _connectionsList.GetChildren())
        {
            _connectionsList.RemoveChild(child);
            child.QueueFree();
        }
        _connectionsCountLabel.Text = $"連線群組 ({_connectionGroups.Count:00})";
        bool allSelected = _connectionGroups.Count > 0;
        foreach (ConnectionGroup group in _connectionGroups)
            allSelected &= group.SelectedForClear;
        _selectAllConnectionsCheck.SetPressedNoSignal(allSelected);

        if (_connectionGroups.Count == 0)
        {
            _connectionsList.AddChild(UiKit.MakeLabel("尚無連線群組", 11, UiKit.Muted));
            return;
        }

        for (int i = 0; i < _connectionGroups.Count; i++)
        {
            ConnectionGroup group = _connectionGroups[i];
            var parts = new List<string>();
            foreach (PlotPoint point in group.Points)
                parts.Add(HarmonicCoordinateCalculator.MidiToNoteName(point.MidiPitch, _preferFlats));
            string suffix = group.Closed ? "  [閉合]" : "";
            string label = $"連線 #{i + 1:00}: {string.Join(" - ", parts)}{suffix}";

            var row = new PanelContainer();
            row.AddThemeStyleboxOverride("panel", MakeCompactStyle(
                new Color(UiKit.InputSurface, 0.90f), new Color(0.55f, 0.72f, 0.90f), 4, 0, 2));
            _connectionsList.AddChild(row);
            var rowContent = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            rowContent.AddThemeConstantOverride("separation", 3);
            row.AddChild(rowContent);
            var check = new CheckBox
            {
                Text = label,
                ButtonPressed = group.SelectedForClear,
                ClipText = true,
                CustomMinimumSize = new Vector2(0f, 22f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = label,
            };
            CompactCheckBoxStyle(check);
            check.AddThemeColorOverride("font_color", UiKit.Ink);
            check.AddThemeColorOverride("font_hover_color", UiKit.Cyan);
            check.AddThemeColorOverride("font_pressed_color", UiKit.Cyan);
            Color borderBright = new(0.68f, 0.84f, 1f, 0.95f);
            check.AddThemeStyleboxOverride("normal", MakeCompactStyle(
                new Color(UiKit.InputSurface, 0.92f), borderBright, 2, 2, 2));
            check.AddThemeStyleboxOverride("hover", MakeCompactStyle(
                new Color(UiKit.Cyan, 0.18f), UiKit.Cyan, 2, 2, 2));
            check.AddThemeStyleboxOverride("pressed", MakeCompactStyle(
                new Color(UiKit.Cyan, 0.25f), UiKit.Cyan, 2, 2, 2));
            check.AddThemeStyleboxOverride("hover_pressed", MakeCompactStyle(
                new Color(UiKit.Cyan, 0.28f), UiKit.Cyan, 2, 2, 2));
            check.AddThemeStyleboxOverride("focus", MakeCompactStyle(
                Colors.Transparent, UiKit.Cyan, 2, 2, 2, 2));
            check.Toggled += pressed =>
            {
                group.SelectedForClear = pressed;
                UpdateConnectionButtons();
            };
            rowContent.AddChild(check);
            rowContent.AddChild(MakeCompactRowButton(
                group.IsHidden ? "顯" : "隱",
                () => ToggleGroupHidden(group),
                UiKit.Cyan,
                "顯示／隱藏此連線群組"));
            rowContent.AddChild(MakeCompactRowButton(
                "×", () => DeleteConnectionGroup(group), UiKit.Error, "刪除此連線群組"));
        }
    }

    private static Button MakeCompactRowButton(
        string text,
        Action onPressed,
        Color accent,
        string tooltip)
    {
        Button button = UiKit.MakeButton(text, onPressed, fontSize: 11, compact: true, accent: accent);
        ApplyCompactStyle(button);
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            CompactStyleState(button, state, 6, 1, 2);
        button.CustomMinimumSize = new Vector2(20f, 20f);
        button.TooltipText = tooltip;
        return button;
    }

    private void ToggleGroupHidden(ConnectionGroup group)
    {
        group.IsHidden = !group.IsHidden;
        RebuildLines();
        RefreshConnectionList();
    }

    private void DeleteConnectionGroup(ConnectionGroup group)
    {
        if (!_connectionGroups.Contains(group))
            return;
        PushUndoSnapshot();
        _connectionGroups.Remove(group);
        RebuildLines();
        RefreshConnectionList();
        UpdateConnectionButtons();
    }

    private void ToggleReferenceGrid()
    {
        _showReferenceGrid = !_showReferenceGrid;
        if (_referenceGridButton != null)
            _referenceGridButton.Text = _showReferenceGrid ? "參考網格：開" : "參考網格：關";
        RefreshAxisTicks();
    }

    private void RefreshCalculator()
    {
        if (_calcIntervalLabel == null || _calcChordLabel == null ||
            _calcKeyLabel == null || _calcTensionStatus == null || _calcTensionBar == null)
            return;

        var selected = new List<HarmonicAnalysisPoint>();
        if (_livePreview && _ghosts.Count >= 2)
        {
            foreach (GhostPoint ghost in _ghosts.Values)
            {
                if (!GodotObject.IsInstanceValid(ghost.Dot))
                    continue;
                Vector3 position = ghost.Dot.Position;
                selected.Add(new HarmonicAnalysisPoint(
                    ghost.MidiPitch, position.X, position.Y, position.Z));
            }
        }
        else
        {
            foreach (PlotPoint point in _points)
            {
                if (!point.SelectedForConnection)
                    continue;
                selected.Add(new HarmonicAnalysisPoint(
                    point.MidiPitch, point.WorldPosition.X, point.WorldPosition.Y, point.WorldPosition.Z));
            }
        }

        if (selected.Count < 2)
        {
            _calcIntervalLabel.Text = "音程：請選取至少 2 點";
            _calcChordLabel.Text = "和弦：—";
            _calcKeyLabel.Text = "調性歸屬：—";
            _calcTensionStatus.Text = "等待選取";
            _calcTensionStatus.AddThemeColorOverride("font_color", UiKit.Muted);
            _calcTensionBar.Value = 0;
            _calcTensionBar.TooltipText = "";
            if (_calcTensionFill != null)
            {
                _calcTensionFill.BgColor = UiKit.Muted;
                _calcTensionFill.BorderColor = UiKit.Muted;
            }
            return;
        }

        HarmonicAnalysisResult analysis = HarmonicAnalyzer.Analyze(selected, _preferFlats);
        if (selected.Count == 2 && analysis.Intervals.Count == 1)
        {
            HarmonicIntervalInfo interval = analysis.Intervals[0];
            string distance = interval.Distance3D.ToString(
                "0.000", System.Globalization.CultureInfo.InvariantCulture);
            _calcIntervalLabel.Text =
                $"音程：{interval.Semitones} 半音 · {interval.Name} · 頻率比 {interval.Ratio} · 3D 距離 {distance}";
        }
        else
        {
            _calcIntervalLabel.Text = $"音程結構：{analysis.IntervalSummary}";
        }
        _calcChordLabel.Text = $"和弦：{analysis.ChordName}";
        var keyParts = new List<string>(analysis.KeyFits.Count);
        foreach (HarmonicKeyFit fit in analysis.KeyFits)
            keyParts.Add($"{fit.Name} ({fit.Percentage}% 吻合)");
        _calcKeyLabel.Text = $"調性歸屬：{string.Join("  /  ", keyParts)}";
        _calcTensionStatus.Text = $"{analysis.TensionStatus} ({analysis.TensionScore}%)";
        Color tensionColor = analysis.TensionScore < 30
            ? new Color(0.45f, 0.90f, 0.55f)
            : analysis.TensionScore < 65 ? UiKit.Gold : UiKit.Error;
        _calcTensionStatus.AddThemeColorOverride("font_color", tensionColor);
        _calcTensionBar.Value = analysis.TensionScore;
        _calcTensionBar.TooltipText =
            $"五度圈跨度 {analysis.FifthSpreadPercent}% · 不協和音程權重 {analysis.DissonancePercent}%";
        if (_calcTensionFill != null)
        {
            _calcTensionFill.BgColor = tensionColor;
            _calcTensionFill.BorderColor = tensionColor;
        }
    }

    private void DeletePoint(PlotPoint point)
    {
        if (!_points.Contains(point))
            return;
        PushUndoSnapshot();
        RemovePointFromModel(point);
        _selectedDropPoint = FirstSelectedPoint();
        RebuildLines();
        RefreshPointList();
    }

    private void DeleteSelectedPoints()
    {
        var selected = new List<PlotPoint>();
        foreach (PlotPoint point in _points)
        {
            if (point.SelectedForConnection)
                selected.Add(point);
        }
        if (selected.Count == 0)
            return;
        PushUndoSnapshot();
        foreach (PlotPoint point in selected)
            RemovePointFromModel(point);
        _selectedDropPoint = FirstSelectedPoint();
        RebuildLines();
        RefreshPointList();
    }

    private void RemovePointFromModel(PlotPoint point)
    {
        _points.Remove(point);
        point.SelectedForConnection = false;
        foreach (ConnectionGroup group in _connectionGroups)
        {
            group.Points.Remove(point);
            if (group.Points.Count < 3)
                group.Closed = false;
        }
        _connectionGroups.RemoveAll(group => group.Points.Count < 2);
        if (_hoveredPoint == point)
            _hoveredPoint = null;
        if (_selectedDropPoint == point)
            _selectedDropPoint = null;
        if (GodotObject.IsInstanceValid(point.Dot))
            point.Dot.QueueFree();
    }

    private void TransposePoints(int semitones)
    {
        if (_points.Count == 0)
            return;
        PushUndoSnapshot();
        double ratio = Math.Pow(2.0, semitones / 12.0);
        foreach (PlotPoint point in _points)
        {
            point.FrequencyHz *= ratio;
            point.MidiPitch = HarmonicCoordinateCalculator.FrequencyToNearestMidi(point.FrequencyHz);
            point.Coordinate = HarmonicCoordinateCalculator.FromFrequency(
                point.FrequencyHz, _xAxisMode, _tonicMidi);
            point.WorldPosition = ToWorld(point.Coordinate);
            point.Dot.Position = point.WorldPosition;
        }
        ApplyRange();
        RefreshPointList();
    }

    private void ToggleSpelling()
    {
        _preferFlats = !_preferFlats;
        UpdateSpellingButton();
        RefreshAxisTicks();
        RefreshPointList();
    }

    private void UpdateSpellingButton()
    {
        if (_spellingButton != null)
            _spellingButton.Text = _preferFlats ? "拼寫：♭" : "拼寫：♯";
    }

    private PlotSnapshot CaptureSnapshot()
    {
        var snapshot = new PlotSnapshot();
        var indexByPoint = new Dictionary<PlotPoint, int>(_points.Count);
        for (int i = 0; i < _points.Count; i++)
        {
            PlotPoint point = _points[i];
            indexByPoint[point] = i;
            snapshot.Points.Add(new PointSnapshot(
                point.FrequencyHz, point.MidiPitch, point.SelectedForConnection,
                point.IsHidden, point.BaseColor));
        }
        foreach (ConnectionGroup group in _connectionGroups)
        {
            var indices = new List<int>();
            foreach (PlotPoint point in group.Points)
            {
                if (indexByPoint.TryGetValue(point, out int index))
                    indices.Add(index);
            }
            if (indices.Count >= 2)
                snapshot.Connections.Add(new ConnectionSnapshot(
                    indices.ToArray(), group.Closed, group.SelectedForClear, group.IsHidden));
        }
        return snapshot;
    }

    private void PushUndoSnapshot()
    {
        _undoStack.Push(CaptureSnapshot());
        _redoStack.Clear();
        UpdateHistoryButtons();
    }

    private void Undo()
    {
        if (_undoStack.Count == 0)
            return;
        _redoStack.Push(CaptureSnapshot());
        RestoreSnapshot(_undoStack.Pop());
    }

    private void Redo()
    {
        if (_redoStack.Count == 0)
            return;
        _undoStack.Push(CaptureSnapshot());
        RestoreSnapshot(_redoStack.Pop());
    }

    private void RestoreSnapshot(PlotSnapshot snapshot)
    {
        foreach (PlotPoint point in _points)
        {
            if (GodotObject.IsInstanceValid(point.Dot))
                point.Dot.QueueFree();
        }
        _points.Clear();
        _connectionGroups.Clear();
        _hoveredPoint = null;
        _selectedDropPoint = null;

        var restored = new List<PlotPoint>(snapshot.Points.Count);
        foreach (PointSnapshot point in snapshot.Points)
        {
            restored.Add(CreatePoint(
                point.FrequencyHz, point.MidiPitch, point.SelectedForConnection,
                point.IsHidden, point.BaseColor));
        }
        foreach (ConnectionSnapshot connection in snapshot.Connections)
        {
            var group = new ConnectionGroup
            {
                Closed = connection.Closed,
                SelectedForClear = connection.SelectedForClear,
                IsHidden = connection.IsHidden,
            };
            foreach (int index in connection.PointIndices)
            {
                if (index >= 0 && index < restored.Count)
                    group.Points.Add(restored[index]);
            }
            if (group.Points.Count >= 2)
                _connectionGroups.Add(group);
        }
        _selectedDropPoint = FirstSelectedPoint();
        ApplyRange();
        RefreshPointList();
        UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
        if (_undoButton != null)
            _undoButton.Disabled = _undoStack.Count == 0;
        if (_redoButton != null)
            _redoButton.Disabled = _redoStack.Count == 0;
    }

    /// <summary>
    /// 把所有純顯示／排版用 Control 設為 MouseFilter.Ignore，只留下真正需要點擊、
    /// 打字、拖曳或捲動的 Control（BaseButton / LineEdit / SpinBox / Slider / ScrollContainer）。
    /// </summary>
    private static void SetNonInteractiveUiIgnore(Node root)
    {
        if (root is Control control &&
            control is not BaseButton &&
            control is not LineEdit &&
            control is not SpinBox &&
            control is not Slider &&
            control is not ScrollContainer &&
            control is not SplitContainer &&
            !control.IsInGroup("plot_resize_handle"))
        {
            control.MouseFilter = Control.MouseFilterEnum.Ignore;
        }

        foreach (Node child in root.GetChildren())
            SetNonInteractiveUiIgnore(child);
    }

    private static bool IsInteractiveUi(Control? control)
    {
        if (control is BaseButton or LineEdit or SpinBox or Slider or ScrollContainer or SplitContainer ||
            control?.IsInGroup("plot_resize_handle") == true)
            return true;
        for (Node? parent = control?.GetParent(); parent != null; parent = parent.GetParent())
        {
            if (parent is ScrollContainer)
                return true;
        }
        return false;
    }

    private static SpinBox AddScaleSpin(
        HBoxContainer row,
        string caption,
        double minValue,
        double maxValue,
        Action<double> onChanged)
    {
        row.AddChild(UiKit.MakeLabel(caption, 12, UiKit.Muted));
        var spin = new SpinBox
        {
            MinValue = minValue,
            MaxValue = maxValue,
            Value = 1.0,
            Step = 0.0001,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 40f),
        };
        UiKit.StyleSpinBox(spin, 13);
        spin.ValueChanged += value => onChanged(value);
        row.AddChild(spin);
        return spin;
    }

    private void PlotFromText()
    {
        string input = _input.Text;
        if (TryParsePitchClass(input, out int inputPitchClass))
        {
            if (!_allOctaves)
                SetAllOctaves(true);
            _error.Text = "";
            PushUndoSnapshot();
            ExpandPitchClassOctaves(inputPitchClass);
            _input.Clear();
            _input.ReleaseFocus();
            return;
        }

        if (!HarmonicCoordinateCalculator.TryParsePitch(input, out double frequencyHz))
        {
            _error.Text = $"無法解析「{input}」";
            return;
        }

        _error.Text = "";
        PushUndoSnapshot();
        if (_allOctaves)
        {
            int nearestMidi = HarmonicCoordinateCalculator.FrequencyToNearestMidi(frequencyHz);
            ExpandPitchClassOctaves(((nearestMidi % 12) + 12) % 12);
        }
        else
        {
            AddPoint(frequencyHz);
        }
        _input.Clear();
        _input.ReleaseFocus();
    }

    /// <summary>接受不帶八度的音級輸入，例如 C、F#、Bb；轉為 0..11 pitch class。</summary>
    private static bool TryParsePitchClass(string? text, out int pitchClass)
    {
        pitchClass = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        string token = text.Trim();
        foreach (char c in token)
        {
            if (char.IsDigit(c))
                return false;
        }
        if (!HarmonicCoordinateCalculator.TryParseNoteName(token + "4", out int midiPitch))
            return false;
        pitchClass = ((midiPitch % 12) + 12) % 12;
        return true;
    }

    private void ToggleAllOctaves()
    {
        SetAllOctaves(!_allOctaves);
    }

    private void SetAllOctaves(bool enabled)
    {
        _allOctaves = enabled;
        if (_allOctavesButton != null)
            _allOctavesButton.Text = enabled ? "全八度：開" : "全八度：關";
    }

    /// <summary>把同一 pitch class 在目前音域範圍的所有 MIDI 八度依序加入，維持輸入順序與連線。</summary>
    private void ExpandPitchClassOctaves(int pitchClass, bool selectGenerated = false)
    {
        (int low, int high) = CurrentRange();
        if (low > high)
            (low, high) = (high, low);
        int first = low + (((pitchClass - low) % 12 + 12) % 12);
        for (int midiPitch = first; midiPitch <= high; midiPitch += 12)
            AddPoint(HarmonicCoordinateCalculator.MidiToFrequency(midiPitch), selectGenerated);
        RefreshAxisTicks();
    }

    private void OnNoteStarted(HeldNote held)
    {
        if (held.Role != InstrumentRole.Melody)
            return;
        if (_livePreview)
        {
            ShowGhost(held);
            return;
        }
        PushUndoSnapshot();
        if (_allOctaves)
            ExpandPitchClassOctaves(((held.MidiPitch % 12) + 12) % 12, true);
        else
            AddPoint(HarmonicCoordinateCalculator.MidiToFrequency(held.MidiPitch), true);
    }

    private void AddPoint(double frequencyHz, bool selectForConnection = false)
    {
        int midiPitch = HarmonicCoordinateCalculator.FrequencyToNearestMidi(frequencyHz);
        PlotPoint point = CreatePoint(frequencyHz, midiPitch, selectForConnection);
        if (selectForConnection)
            _selectedDropPoint = point;
        ApplyRange(refreshTicks: false);
        RefreshPointList();
    }

    private PlotPoint CreatePoint(
        double frequencyHz,
        int midiPitch,
        bool selectedForConnection,
        bool isHidden = false,
        Color? baseColor = null)
    {
        HarmonicCoordinate coordinate = HarmonicCoordinateCalculator.FromFrequency(
            frequencyHz, _xAxisMode, _tonicMidi);
        Vector3 world = ToWorld(coordinate);
        Color pointColor = baseColor ?? _defaultPointColor;
        var pointMaterial = (StandardMaterial3D)_dotMaterial.Duplicate();
        pointMaterial.AlbedoColor = pointColor;
        var dot = new MeshInstance3D
        {
            Mesh = _dotMesh,
            MaterialOverride = pointMaterial,
            Position = world,
        };
        _pointsRoot.AddChild(dot);
        var label = new Label3D
        {
            Text = HarmonicCoordinateCalculator.MidiToNoteName(midiPitch, _preferFlats),
            FontSize = 28,
            PixelSize = 0.0034f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = new Color(0.95f, 0.98f, 1f),
            Position = new Vector3(0f, 0.24f, 0f),
            NoDepthTest = true,
            Visible = false,
        };
        dot.AddChild(label);

        var point = new PlotPoint
        {
            Coordinate = coordinate,
            MidiPitch = midiPitch,
            FrequencyHz = frequencyHz,
            WorldPosition = world,
            Dot = dot,
            SelectedForConnection = selectedForConnection,
            IsHidden = isHidden,
            BaseColor = pointColor,
            Label = label,
        };
        _points.Add(point);
        return point;
    }

    private void ClearGraph()
    {
        if (_points.Count == 0 && _connectionGroups.Count == 0)
            return;
        PushUndoSnapshot();
        foreach (PlotPoint point in _points)
            point.Dot.QueueFree();
        _points.Clear();
        _connectionGroups.Clear();
        _hoveredPoint = null;
        _selectedDropPoint = null;
        _error.Text = "";
        RebuildLines();
        RebuildDropLines();
        RefreshPointList();
    }

    private void ToggleUi()
    {
        _uiVisible = !_uiVisible;
        if (_panelsRoot != null)
            _panelsRoot.Visible = _uiVisible;
        if (_toggleButton != null)
            _toggleButton.Text = _uiVisible ? "隱藏 UI [H]" : "顯示 UI [H]";
    }

    private void SetViewMode(ViewMode mode)
    {
        StopViewHold();
        _camera.Rotation = Vector3.Zero;
        if (_viewMode == ViewMode.Perspective && mode != ViewMode.Perspective)
        {
            _savedYaw = _cameraPivot.Rotation.Y;
            _savedPitch = _pitchPivot.Rotation.X;
            _perspectiveDistance = _distance;
        }

        _viewMode = mode;
        _dragMode = DragMode.None;
        if (mode == ViewMode.Perspective)
        {
            _camera.Projection = Camera3D.ProjectionType.Perspective;
            _cameraPivot.Rotation = new Vector3(0f, _savedYaw, 0f);
            _pitchPivot.Rotation = new Vector3(_savedPitch, 0f, 0f);
            _distance = _perspectiveDistance;
        }
        else
        {
            _camera.Projection = Camera3D.ProjectionType.Orthogonal;
            _distance = Mathf.Max(1000f, _perspectiveDistance);
            _cameraPivot.Rotation = mode == ViewMode.Yz
                ? new Vector3(0f, Mathf.Pi * 0.5f, 0f)
                : Vector3.Zero;
            _pitchPivot.Rotation = mode == ViewMode.Xz
                ? new Vector3(-Mathf.Pi * 0.5f, 0f, 0f)
                : Vector3.Zero;
        }
        UpdateCamera();
        RefreshViewModeButtons();
        RefreshAxisTicks();
    }

    private void ResetView()
    {
        _dragMode = DragMode.None;
        StopViewHold();
        _camera.Rotation = Vector3.Zero;
        _viewMode = ViewMode.Perspective;
        _savedYaw = DefaultYaw;
        _savedPitch = DefaultPitch;
        _perspectiveDistance = 9f;
        _distance = 9f;
        _orthoSize = 8f;
        if (_cameraPivot != null)
        {
            _cameraPivot.Position = Vector3.Zero;
            _cameraPivot.Rotation = new Vector3(0f, DefaultYaw, 0f);
            _pitchPivot.Rotation = new Vector3(DefaultPitch, 0f, 0f);
        }
        _camera.Projection = Camera3D.ProjectionType.Perspective;
        UpdateCamera();
        RefreshViewModeButtons();
        RefreshAxisTicks();
    }

    private void RefreshViewModeButtons()
    {
        string[] labels = ["3D 透視", "2D XY", "2D XZ", "2D YZ"];
        for (int i = 0; i < _viewButtons.Length; i++)
        {
            if (_viewButtons[i] == null)
                continue;
            bool active = i == (int)_viewMode;
            _viewButtons[i].Text = (active ? "● " : "○ ") + labels[i];
            _viewButtons[i].Modulate = active ? Colors.White : new Color(1f, 1f, 1f, 0.58f);
        }
    }

    private void FlipViewHorizontal()
    {
        StopViewHold();
        _cameraPivot.RotateY(Mathf.Pi);
    }

    private void BeginViewHold(float direction)
    {
        _heldViewDirection = direction;
        _heldViewElapsed = 0f;
        RotateViewStep(direction * ViewRotateStepDegrees);
    }

    private void StopViewHold()
    {
        _heldViewDirection = 0f;
        _heldViewElapsed = 0f;
    }

    private void RotateViewStep(float degrees)
    {
        float radians = Mathf.DegToRad(degrees);
        if (_viewMode == ViewMode.Perspective)
            _cameraPivot.RotateY(radians);
        else
            _camera.RotateZ(radians);
    }

    public override void _Process(double delta)
    {
        if (_pointsConnectionsSplit != null && _pointsDrawerExpanded)
        {
            int actualOffset = GetPointsConnectionSplitOffset();
            if (actualOffset != _observedSplitOffset)
            {
                if (_observedSplitOffset >= 0)
                {
                    _splitOffset = actualOffset;
                    MarkSettingsDirty();
                }
                _observedSplitOffset = actualOffset;
            }
        }
        if (_settingsDirty)
        {
            _settingsSaveDelay -= (float)delta;
            if (_settingsSaveDelay <= 0f)
                SaveSettings();
        }
        if (_heldViewDirection == 0f)
            return;
        _heldViewElapsed += (float)delta;
        if (_heldViewElapsed < ViewHoldDelaySeconds)
            return;
        RotateViewStep(_heldViewDirection * ViewHoldDegreesPerSecond * (float)delta);
    }

    private void ZoomByWheel(bool zoomIn)
    {
        if (_viewMode == ViewMode.Perspective)
        {
            _distance = NextUnboundedZoom(_distance, zoomIn);
            _perspectiveDistance = _distance;
        }
        else
            _orthoSize = NextUnboundedZoom(_orthoSize, zoomIn);
        UpdateCamera();
    }

    private static float NextUnboundedZoom(float current, bool zoomIn)
    {
        const float minimum = 0.0011f;
        double candidate = (double)current * (zoomIn ? 0.9 : 1.1);
        if (!double.IsFinite(candidate) || candidate > float.MaxValue)
            return current;
        return Mathf.Max(minimum, (float)candidate);
    }

    private void OnXAxisModeSelected(long index)
    {
        _xAxisMode = (HarmonicXAxisMode)index;
        double presetScale = IsScaleMode(_xAxisMode) ? 30.0 : 1.0;
        _xScale = (float)presetScale;
        if (_xScaleSpin != null)
            _xScaleSpin.SetValueNoSignal(presetScale);
        UpdateAxisLabel();
        RecomputePointsFromModel();
        ApplyAxisScale();
    }

    private void OnTonicSelected(long index)
    {
        int[] tonics = [60, 67, 62, 69, 64, 71, 65, 70, 63, 68, 61, 66];
        bool[] flatKeys = [false, false, false, false, false, false, true, true, true, true, true, true];
        int clamped = Math.Clamp((int)index, 0, tonics.Length - 1);
        _tonicMidi = tonics[clamped];
        _preferFlats = flatKeys[clamped];
        UpdateSpellingButton();
        RefreshAxisTicks();
        RefreshPointList();
        if (IsScaleMode(_xAxisMode))
            RecomputePointsFromModel();
    }

    private void UpdateAxisLabel()
    {
        _axisX.Text = _xAxisMode switch
        {
            HarmonicXAxisMode.MajorScale => "X · 大調級數",
            HarmonicXAxisMode.MinorScale => "X · 小調級數",
            HarmonicXAxisMode.LinearPitchPosition => "X · 半音",
            _ => _showHz ? "X · Hz" : "X · 音名",
        };
    }

    private static bool IsScaleMode(HarmonicXAxisMode mode)
    {
        return mode is HarmonicXAxisMode.MajorScale or HarmonicXAxisMode.MinorScale;
    }

    private void RecomputePointsFromModel()
    {
        foreach (PlotPoint point in _points)
        {
            point.Coordinate = HarmonicCoordinateCalculator.FromFrequency(
                point.FrequencyHz, _xAxisMode, _tonicMidi);
            point.WorldPosition = ToWorld(point.Coordinate);
            point.Dot.Position = point.WorldPosition;
        }
        RefreshGhostPositions();
        RebuildLines();
        RebuildDropLines();
        RefreshCalculator();
    }

    private void ApplyAxisScale()
    {
        if (_axesNode != null)
            _axesNode.Scale = new Vector3(_xScale, _yScale, _zScale);

        foreach (PlotPoint point in _points)
        {
            point.WorldPosition = ToWorld(point.Coordinate);
            point.Dot.Position = point.WorldPosition;
        }
        _axisX.Position = new Vector3(4f * _xScale, 0.3f * _yScale, 0f);
        _axisY.Position = new Vector3(0f, 1.5f * _yScale, 0f);
        _axisZ.Position = new Vector3(0f, 0.3f * _yScale, 4f * _zScale);
        RefreshGhostPositions();
        RebuildLines();
        RebuildDropLines();
        RefreshAxisTicks();
        RefreshCalculator();
    }

    private void RefreshAxisTicks()
    {
        foreach (Label3D tick in _axisTickLabels)
        {
            if (GodotObject.IsInstanceValid(tick))
                tick.QueueFree();
        }
        _axisTickLabels.Clear();
        _tickMarksMesh.ClearSurfaces();

        (int low, int high) = CurrentRange();
        if (low > high)
            (low, high) = (high, low);

        _tickMarksMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _axesMaterial);

        var xTicks = new List<(int Midi, double X)>();
        if (IsScaleMode(_xAxisMode))
        {
            var candidates = new List<(int Midi, double X)>();
            for (int midi = low; midi <= high; midi++)
            {
                double x = XForMidi(midi);
                if (Math.Abs(x - Math.Round(x)) < 1e-7)
                    candidates.Add((midi, x));
            }
            int stride = Math.Max(1, (int)Math.Ceiling(candidates.Count / 12.0));
            for (int i = 0; i < candidates.Count; i += stride)
                xTicks.Add(candidates[i]);
        }
        else
        {
            int count = high - low + 1;
            int[] steps = [1, 2, 3, 4, 6, 12, 24, 48];
            int step = 48;
            foreach (int candidate in steps)
            {
                if ((count + candidate - 1) / candidate <= 12)
                {
                    step = candidate;
                    break;
                }
            }
            for (int midi = low; midi <= high; midi += step)
            {
                double x = XForMidi(midi);
                xTicks.Add((midi, x));
            }
        }

        bool hideX = _viewMode == ViewMode.Yz;
        bool hideY = _viewMode == ViewMode.Xz;
        bool hideZ = _viewMode == ViewMode.Xy;
        if (hideX && xTicks.Count > 0)
        {
            var originOnly = new List<(int Midi, double X)>();
            foreach ((int midi, double x) in xTicks)
            {
                if (Math.Abs(x) < 1e-7)
                    originOnly.Add((midi, x));
            }
            if (originOnly.Count == 0)
            {
                int originMidi = IsScaleMode(_xAxisMode)
                    ? _tonicMidi
                    : HarmonicCoordinateCalculator.ReferenceMidi;
                originOnly.Add((originMidi, 0.0));
            }
            xTicks = originOnly;
        }
        foreach ((int midi, double x) in xTicks)
            AddXTick(midi, x, IsScaleMode(_xAxisMode), hideX);

        var yColor = new Color(0.38f, 0.72f, 0.47f);
        foreach (int value in YTickValues)
        {
            if (hideY && value != 0)
                continue;
            float y = value * 0.22f * _yScale;
            AddTickSegment(new Vector3(-0.11f, y, 0f), new Vector3(0.11f, y, 0f), yColor);
            AddTickSegment(new Vector3(0f, y, -0.045f), new Vector3(0f, y, 0.045f), yColor);
            string label = hideY ? "0" : value > 0 ? $"+{value}" : value.ToString();
            AddAxisTickLabel(label, new Vector3(0.19f, y, 0f), new Color(yColor, 0.95f), 24);
        }

        var zColor = new Color(0.42f, 0.56f, 0.86f);
        foreach (int step in ZTickValues)
        {
            if (hideZ && step != 0)
                continue;
            float z = step * 0.60f * _zScale;
            AddTickSegment(new Vector3(-0.11f, 0f, z), new Vector3(0.11f, 0f, z), zColor);
            AddTickSegment(new Vector3(0f, -0.045f, z), new Vector3(0f, 0.045f, z), zColor);
            string sign = step > 0 ? "+" : "";
            string label = hideZ ? "0" : $"{sign}{step} · {FifthStepNoteName(step)}";
            AddAxisTickLabel(label, new Vector3(0.19f, 0.05f, z), new Color(zColor, 0.95f), 24);
        }

        _tickMarksMesh.SurfaceEnd();
        RebuildReferenceGrid(xTicks);
    }

    private void RebuildReferenceGrid(List<(int Midi, double X)> xTicks)
    {
        _referenceGridMesh.ClearSurfaces();
        if (!_showReferenceGrid || xTicks.Count == 0)
            return;

        float xMin = float.MaxValue;
        float xMax = float.MinValue;
        foreach ((int _, double x) in xTicks)
        {
            float worldX = (float)(x * 0.012 * _xScale);
            xMin = Mathf.Min(xMin, worldX);
            xMax = Mathf.Max(xMax, worldX);
        }
        float yMin = YTickValues[0] * 0.22f * _yScale;
        float yMax = YTickValues[^1] * 0.22f * _yScale;
        float zMin = ZTickValues[0] * 0.60f * _zScale;
        float zMax = ZTickValues[^1] * 0.60f * _zScale;

        var xColor = new Color(0.42f, 0.72f, 0.95f, 0.11f);
        var yColor = new Color(0.45f, 0.75f, 0.52f, 0.09f);
        var zColor = new Color(0.52f, 0.60f, 0.95f, 0.10f);
        bool hideY = _viewMode == ViewMode.Xz;
        bool hideZ = _viewMode == ViewMode.Xy;
        _referenceGridMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _referenceGridMaterial);
        foreach ((int _, double x) in xTicks)
        {
            float worldX = (float)(x * 0.012 * _xScale);
            AddReferenceLine(new Vector3(worldX, yMin, 0f), new Vector3(worldX, yMax, 0f), xColor);
            AddReferenceLine(new Vector3(worldX, 0f, zMin), new Vector3(worldX, 0f, zMax), xColor);
        }
        foreach (int value in YTickValues)
        {
            if (hideY && value != 0)
                continue;
            float y = value * 0.22f * _yScale;
            AddReferenceLine(new Vector3(xMin, y, 0f), new Vector3(xMax, y, 0f), yColor);
            AddReferenceLine(new Vector3(0f, y, zMin), new Vector3(0f, y, zMax), yColor);
        }
        foreach (int step in ZTickValues)
        {
            if (hideZ && step != 0)
                continue;
            float z = step * 0.60f * _zScale;
            AddReferenceLine(new Vector3(xMin, 0f, z), new Vector3(xMax, 0f, z), zColor);
            AddReferenceLine(new Vector3(0f, yMin, z), new Vector3(0f, yMax, z), zColor);
        }
        _referenceGridMesh.SurfaceEnd();
    }

    private void AddReferenceLine(Vector3 from, Vector3 to, Color color)
    {
        _referenceGridMesh.SurfaceSetColor(color);
        _referenceGridMesh.SurfaceAddVertex(from);
        _referenceGridMesh.SurfaceAddVertex(to);
    }

    private double XForMidi(int midiPitch)
    {
        return _xAxisMode switch
        {
            HarmonicXAxisMode.FrequencyOffsetHz =>
                HarmonicCoordinateCalculator.MidiToFrequency(midiPitch) - HarmonicCoordinateCalculator.ReferenceFrequencyHz,
            HarmonicXAxisMode.LinearPitchPosition => midiPitch - HarmonicCoordinateCalculator.ReferenceMidi,
            HarmonicXAxisMode.MajorScale =>
                HarmonicCoordinateCalculator.MajorScalePosition(midiPitch, _tonicMidi),
            HarmonicXAxisMode.MinorScale =>
                HarmonicCoordinateCalculator.MinorScalePosition(midiPitch, _tonicMidi),
            _ => midiPitch - HarmonicCoordinateCalculator.ReferenceMidi,
        };
    }

    private void AddXTick(int midiPitch, double x, bool diatonic, bool compactOriginOnly = false)
    {
        float worldX = (float)(x * 0.012 * _xScale);
        var color = new Color(1f, 0.55f, 0.55f);
        AddTickSegment(new Vector3(worldX, 0f, 0f), new Vector3(worldX, -0.11f, 0f), color);
        AddTickSegment(new Vector3(worldX, 0f, -0.04f), new Vector3(worldX, 0f, 0.04f), color);
        string text;
        if (compactOriginOnly)
            text = "0";
        else if (_showHz)
            text = $"{HarmonicCoordinateCalculator.MidiToFrequency(midiPitch).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}Hz";
        else
        {
            string note = HarmonicCoordinateCalculator.MidiToNoteName(midiPitch, _preferFlats);
            text = diatonic
                ? $"{RomanDegree(x)} · {note}"
                : note;
        }
        AddAxisTickLabel(text, new Vector3(worldX, -0.255f, 0f), new Color(UiKit.Ink, 0.95f), 26);
    }

    private static string RomanDegree(double x)
    {
        string[] roman = ["I", "II", "III", "IV", "V", "VI", "VII"];
        int degree = (int)Math.Round(x);
        return roman[((degree % 7) + 7) % 7];
    }

    private static string FifthStepNoteName(int step)
    {
        return step switch
        {
            -5 => "D♭",
            -4 => "A♭",
            -3 => "E♭",
            -2 => "B♭",
            -1 => "F",
            0 => "C",
            1 => "G",
            2 => "D",
            3 => "A",
            4 => "E",
            5 => "B",
            6 => "F♯",
            _ => "?",
        };
    }

    private void AddTickSegment(Vector3 from, Vector3 to, Color color)
    {
        _tickMarksMesh.SurfaceSetColor(color);
        _tickMarksMesh.SurfaceAddVertex(from);
        _tickMarksMesh.SurfaceAddVertex(to);
    }

    private void AddAxisTickLabel(string text, Vector3 position, Color color, int fontSize)
    {
        var label = new Label3D
        {
            Text = text,
            FontSize = fontSize,
            PixelSize = 0.0036f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = color,
            Position = position,
            NoDepthTest = true,
        };
        AddChild(label);
        _axisTickLabels.Add(label);
    }

    private void ToggleUnit()
    {
        _showHz = !_showHz;
        _unitButton.Text = _showHz ? "單位：Hz" : "單位：音名";
        UpdateAxisLabel();
        RefreshAxisTicks();
        RefreshPointLabels();
    }

    private void OnRangeSelected(long index)
    {
        if (index >= 1 && index <= 3)
        {
            int low = (int)((index + 3) * 12);
            _updatingRange = true;
            _lowOctave.Value = low / 12 - 1;
            _highOctave.Value = (low + 11) / 12 - 1;
            _updatingRange = false;
        }
        ApplyRange();
    }

    private void OnRangeChanged()
    {
        if (_updatingRange)
            return;
        _rangeOption.Selected = 4;
        ApplyRange();
    }

    private (int Low, int High) CurrentRange()
    {
        return _rangeOption.Selected switch
        {
            0 => (0, 127),
            1 => (48, 59),
            2 => (60, 71),
            3 => (72, 83),
            _ => (((int)_lowOctave.Value + 1) * 12, ((int)_highOctave.Value + 2) * 12 - 1),
        };
    }

    private void ApplyRange(bool refreshTicks = true)
    {
        (int low, int high) = CurrentRange();
        if (low > high)
            (low, high) = (high, low);
        foreach (PlotPoint point in _points)
        {
            point.Dot.Visible = !_hideAllPoints && !point.IsHidden &&
                                point.MidiPitch >= low && point.MidiPitch <= high;
        }
        RebuildLines();
        RebuildDropLines();
        RefreshPointLabels();
        if (refreshTicks)
            RefreshAxisTicks();
    }

    private void RebuildLines()
    {
        _lineMesh.ClearSurfaces();
        var edges = new List<(Vector3 From, Vector3 To)>();
        foreach (ConnectionGroup group in _connectionGroups)
        {
            if (_hideAllLines || group.IsHidden)
                continue;
            int count = group.Points.Count;
            for (int i = 0; i + 1 < count; i++)
            {
                PlotPoint from = group.Points[i];
                PlotPoint to = group.Points[i + 1];
                edges.Add((from.WorldPosition, to.WorldPosition));
            }
            if (group.Closed && count >= 3)
                edges.Add((group.Points[^1].WorldPosition, group.Points[0].WorldPosition));
        }

        if (edges.Count == 0)
            return;

        _lineMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _lineMaterial);
        foreach ((Vector3 from, Vector3 to) in edges)
        {
            _lineMesh.SurfaceAddVertex(from);
            _lineMesh.SurfaceAddVertex(to);
        }
        _lineMesh.SurfaceEnd();
    }

    private void RebuildDropLines()
    {
        _dropLinesMesh.ClearSurfaces();
        PlotPoint? point = _hoveredPoint ?? _selectedDropPoint;
        var segments = new List<(Vector3 From, Vector3 To, Color Color)>();
        if (point != null && _points.Contains(point) && GodotObject.IsInstanceValid(point.Dot) && point.Dot.Visible)
        {
            AddAxisDropSegments(point.WorldPosition, segments, 0.95f);
        }
        foreach (GhostPoint ghost in _ghosts.Values)
        {
            if (GodotObject.IsInstanceValid(ghost.Dot))
                AddAxisDropSegments(ghost.Dot.Position, segments, 0.72f);
        }
        if (segments.Count == 0)
            return;

        _dropLinesMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _dropLinesMaterial);
        foreach ((Vector3 from, Vector3 to, Color color) in segments)
            AddDropSegment(from, to, color);
        _dropLinesMesh.SurfaceEnd();
    }

    private static void AddAxisDropSegments(
        Vector3 p,
        List<(Vector3 From, Vector3 To, Color Color)> segments,
        float alpha)
    {
        segments.Add((p, new Vector3(p.X, 0f, 0f), new Color(1f, 0.45f, 0.45f, alpha)));
        segments.Add((p, new Vector3(0f, p.Y, 0f), new Color(0.45f, 1f, 0.58f, alpha)));
        segments.Add((p, new Vector3(0f, 0f, p.Z), new Color(0.48f, 0.65f, 1f, alpha)));
    }

    private void AddDropSegment(Vector3 from, Vector3 to, Color color)
    {
        _dropLinesMesh.SurfaceSetColor(color);
        _dropLinesMesh.SurfaceAddVertex(from);
        _dropLinesMesh.SurfaceAddVertex(to);
    }

    private Vector3 ToWorld(HarmonicCoordinate coordinate)
    {
        return new Vector3(
            (float)(coordinate.X * 0.012 * _xScale),
            (float)(coordinate.Y * 0.22 * _yScale),
            (float)(coordinate.Z * 0.60 * _zScale));
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton diagnostic && diagnostic.Pressed)
        {
            GD.Print($"收到滑鼠點擊: {diagnostic.ButtonIndex} @ {diagnostic.Position}, 當前懸停UI: {GetViewport().GuiGetHoveredControl()?.Name ?? "無(3D空白處)"}");
        }

        if (!_isResizingLeftPanel && @event is InputEventMouseButton beginResize &&
            beginResize.Pressed && beginResize.ButtonIndex == MouseButton.Left &&
            TryBeginLeftPanelResize(beginResize.Position))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_isResizingLeftPanel)
        {
            if (@event is InputEventMouseMotion resizeMotion)
            {
                _dockResizeAccumulated += resizeMotion.Relative;
                if (_resizeFromSplitContainer && _splitResizeViaInput)
                    UpdateSplitFromResize();
                else
                    UpdateDockSizeFromResize();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (@event is InputEventMouseButton resizeButton &&
                resizeButton.ButtonIndex == MouseButton.Left && !resizeButton.Pressed)
            {
                _isResizingLeftPanel = false;
                _resizeFromSplitContainer = false;
                _splitResizeViaInput = false;
                _dockResizeHorizontal = false;
                _dockResizeVertical = false;
                _dragMode = DragMode.None;
                if (_pointsConnectionsSplit != null && _pointsDrawerExpanded)
                    _splitOffset = GetPointsConnectionSplitOffset();
                MarkSettingsDirty();
                GetViewport().SetInputAsHandled();
                return;
            }
            return;
        }
        if ((@event is InputEventMouseButton || @event is InputEventMouseMotion) &&
            IsHoveringResizeControl())
            return;

        if (@event is InputEventKey historyKey &&
            historyKey.Pressed && !historyKey.Echo && historyKey.CtrlPressed &&
            GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            if (historyKey.Keycode == Key.Z)
            {
                Undo();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (historyKey.Keycode == Key.Y)
            {
                Redo();
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (@event is InputEventKey deleteKey &&
            deleteKey.Pressed && !deleteKey.Echo && deleteKey.Keycode == Key.Delete &&
            GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            DeleteSelectedPoints();
            GetViewport().SetInputAsHandled();
            return;
        }

        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo && key.Keycode == Key.H:
                if (!_input.HasFocus())
                {
                    ToggleUi();
                    GetViewport().SetInputAsHandled();
                }
                break;

            case InputEventMouseButton mouse:
                if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                {
                    // 只有在真正需要滾動的 GUI（下拉清單／捲動容器）上方才讓給 GUI；
                    // 3D 畫布一律強制縮放，且正交模式改縮 Camera.Size。
                    Control? hovered = GetViewport().GuiGetHoveredControl();
                    if (!IsInteractiveUi(hovered))
                    {
                        ZoomByWheel(mouse.ButtonIndex == MouseButton.WheelUp);
                        GetViewport().SetInputAsHandled();
                    }
                    break;
                }

                if (!mouse.Pressed)
                {
                    if (_dragMode != DragMode.None && mouse.ButtonIndex == _dragButton)
                        _dragMode = DragMode.None;
                    break;
                }

                // 只有真正的互動 Control 才交給 GUI；全螢幕容器或排版 Control 一律穿透。
                if (IsInteractiveUi(GetViewport().GuiGetHoveredControl()))
                    break;

                if (mouse.ButtonIndex == MouseButton.Middle)
                {
                    _dragMode = DragMode.Pan;
                    _dragButton = MouseButton.Middle;
                    GetViewport().SetInputAsHandled();
                }
                else if (mouse.ButtonIndex == MouseButton.Right)
                {
                    _dragMode = mouse.ShiftPressed ? DragMode.Pan : DragMode.Orbit;
                    _dragButton = MouseButton.Right;
                    GetViewport().SetInputAsHandled();
                }
                else if (mouse.ButtonIndex == MouseButton.Left)
                {
                    // 左鍵只在沒有點到 UI 的 3D 空白處才開始 Orbit。
                    _dragMode = mouse.ShiftPressed ? DragMode.Pan : DragMode.Orbit;
                    _dragButton = MouseButton.Left;
                    GetViewport().SetInputAsHandled();
                }
                break;

            case InputEventMouseMotion motion when _dragMode != DragMode.None:
                if (_dragMode == DragMode.Orbit)
                {
                    if (_viewMode != ViewMode.Perspective)
                    {
                        SetViewMode(ViewMode.Perspective);
                        _dragMode = DragMode.Orbit;
                    }
                    _cameraPivot.RotateY(-motion.Relative.X * 0.008f);
                    _pitchPivot.RotateX(-motion.Relative.Y * 0.008f);
                }
                else
                {
                    // 平移 CameraPivot（世界座標）：相機 global basis 的 X/Y 是螢幕右/上。
                    float panScale = (_viewMode == ViewMode.Perspective ? _distance : _orthoSize) * 0.0015f;
                    _cameraPivot.GlobalPosition -= _camera.GlobalTransform.Basis.X * (motion.Relative.X * panScale);
                    _cameraPivot.GlobalPosition += _camera.GlobalTransform.Basis.Y * (motion.Relative.Y * panScale);
                }
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void UpdateCamera()
    {
        // Camera3D 恆在 PitchPivot 的本地 +Z 軸上；Orbit 由父節點原生矩陣負責。
        _camera.Position = new Vector3(0f, 0f, _distance);
        _camera.Near = Mathf.Min(0.05f, Mathf.Max(0.00001f, _distance * 0.001f));
        double farWanted = _distance * 4.0 + 200.0;
        _camera.Far = farWanted >= float.MaxValue ? float.MaxValue : (float)Math.Max(4000.0, farWanted);
        if (_viewMode == ViewMode.Perspective)
            _camera.Projection = Camera3D.ProjectionType.Perspective;
        else
        {
            _camera.Projection = Camera3D.ProjectionType.Orthogonal;
            _camera.Size = _orthoSize;
        }
    }
}
