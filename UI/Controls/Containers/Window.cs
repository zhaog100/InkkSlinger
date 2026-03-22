using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal interface IWindowNativeAdapter
{
    event EventHandler<EventArgs> ClientSizeChanged;

    string Title { get; set; }

    bool AllowUserResizing { get; set; }

    bool IsBorderless { get; set; }

    Point Position { get; set; }

    Rectangle ClientBounds { get; }

    IntPtr Handle { get; }
}

internal interface IWindowGraphicsAdapter
{
    int PreferredBackBufferWidth { get; set; }

    int PreferredBackBufferHeight { get; set; }

    bool IsFullScreen { get; set; }

    void ApplyChanges();
}

internal sealed class GameWindowNativeAdapter : IWindowNativeAdapter
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GameWindowNativeAdapter>();
    private readonly GameWindow _window;

    public GameWindowNativeAdapter(GameWindow window)
    {
        Log.Debug("[GameWindowNativeAdapter] Constructor called with window={Window}", window);
        _window = window ?? throw new ArgumentNullException(nameof(window));
        Log.Debug("[GameWindowNativeAdapter] Constructor completed, window stored");
    }

    public event EventHandler<EventArgs> ClientSizeChanged
    {
        add
        {
            Log.Debug("[GameWindowNativeAdapter] ClientSizeChanged event handler added");
            _window.ClientSizeChanged += value;
        }
        remove
        {
            Log.Debug("[GameWindowNativeAdapter] ClientSizeChanged event handler removed");
            _window.ClientSizeChanged -= value;
        }
    }

    public string Title
    {
        get
        {
            var title = _window.Title;
            Log.Debug("[GameWindowNativeAdapter] Title getter returned title={Title}", title);
            return title;
        }
        set
        {
            Log.Debug("[GameWindowNativeAdapter] Title setter called with value={Title}", value ?? string.Empty);
            _window.Title = value ?? string.Empty;
        }
    }

    public bool AllowUserResizing
    {
        get
        {
            var allowResizing = _window.AllowUserResizing;
            Log.Debug("[GameWindowNativeAdapter] AllowUserResizing getter returned {AllowResizing}", allowResizing);
            return allowResizing;
        }
        set
        {
            Log.Debug("[GameWindowNativeAdapter] AllowUserResizing setter called with value={AllowResizing}", value);
            _window.AllowUserResizing = value;
        }
    }

    public bool IsBorderless
    {
        get
        {
            var isBorderless = _window.IsBorderless;
            Log.Debug("[GameWindowNativeAdapter] IsBorderless getter returned {IsBorderless}", isBorderless);
            return isBorderless;
        }
        set
        {
            Log.Debug("[GameWindowNativeAdapter] IsBorderless setter called with value={IsBorderless}", value);
            _window.IsBorderless = value;
        }
    }

    public Point Position
    {
        get
        {
            var position = _window.Position;
            Log.Debug("[GameWindowNativeAdapter] Position getter returned position={Position}", position);
            return position;
        }
        set
        {
            Log.Debug("[GameWindowNativeAdapter] Position setter called with value={Position}", value);
            _window.Position = value;
        }
    }

    public Rectangle ClientBounds => _window.ClientBounds;

    public IntPtr Handle => _window.Handle;
}

internal sealed class GraphicsDeviceManagerAdapter : IWindowGraphicsAdapter
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GraphicsDeviceManagerAdapter>();
    private readonly GraphicsDeviceManager _graphics;

    public GraphicsDeviceManagerAdapter(GraphicsDeviceManager graphics)
    {
        Log.Debug("[GraphicsDeviceManagerAdapter] Constructor called with graphics={Graphics}", graphics);
        _graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));
        Log.Debug("[GraphicsDeviceManagerAdapter] Constructor completed, graphics manager stored");
    }

    public int PreferredBackBufferWidth
    {
        get
        {
            var width = _graphics.PreferredBackBufferWidth;
            Log.Debug("[GraphicsDeviceManagerAdapter] PreferredBackBufferWidth getter returned {Width}", width);
            return width;
        }
        set
        {
            Log.Debug("[GraphicsDeviceManagerAdapter] PreferredBackBufferWidth setter called with value={Width}", value);
            _graphics.PreferredBackBufferWidth = value;
        }
    }

    public int PreferredBackBufferHeight
    {
        get
        {
            var height = _graphics.PreferredBackBufferHeight;
            Log.Debug("[GraphicsDeviceManagerAdapter] PreferredBackBufferHeight getter returned {Height}", height);
            return height;
        }
        set
        {
            Log.Debug("[GraphicsDeviceManagerAdapter] PreferredBackBufferHeight setter called with value={Height}", value);
            _graphics.PreferredBackBufferHeight = value;
        }
    }

    public bool IsFullScreen
    {
        get
        {
            var isFullScreen = _graphics.IsFullScreen;
            Log.Debug("[GraphicsDeviceManagerAdapter] IsFullScreen getter returned {IsFullScreen}", isFullScreen);
            return isFullScreen;
        }
        set
        {
            Log.Debug("[GraphicsDeviceManagerAdapter] IsFullScreen setter called with value={IsFullScreen}", value);
            _graphics.IsFullScreen = value;
        }
    }

    public void ApplyChanges()
    {
        Log.Debug("[GraphicsDeviceManagerAdapter] ApplyChanges called");
        _graphics.ApplyChanges();
        Log.Debug("[GraphicsDeviceManagerAdapter] ApplyChanges completed");
    }
}

public sealed class Window : DependencyObject, IDisposable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Window>();

    public static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Window),
            new FrameworkPropertyMetadata(Color.Transparent));

    public static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(Window),
            new FrameworkPropertyMetadata(Color.White));

    public static readonly DependencyProperty FontFamilyProperty =
        DependencyProperty.Register(
            nameof(FontFamily),
            typeof(string),
            typeof(Window),
            new FrameworkPropertyMetadata(string.Empty));

    public static readonly DependencyProperty FontSizeProperty =
        DependencyProperty.Register(
            nameof(FontSize),
            typeof(float),
            typeof(Window),
            new FrameworkPropertyMetadata(12f));

    public static readonly DependencyProperty FontWeightProperty =
        DependencyProperty.Register(
            nameof(FontWeight),
            typeof(string),
            typeof(Window),
            new FrameworkPropertyMetadata("Normal"));

    public static readonly DependencyProperty FontStyleProperty =
        DependencyProperty.Register(
            nameof(FontStyle),
            typeof(string),
            typeof(Window),
            new FrameworkPropertyMetadata("Normal"));

    public static readonly DependencyProperty StyleProperty =
        DependencyProperty.Register(
            nameof(Style),
            typeof(Style),
            typeof(Window),
            new FrameworkPropertyMetadata(
                null,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Window window)
                    {
                        window.OnStyleChanged(args.OldValue as Style, args.NewValue as Style);
                    }
                }));

    private readonly Game? _game;
    private readonly IWindowNativeAdapter _nativeWindow;
    private readonly IWindowGraphicsAdapter _graphics;
    private Style? _activeImplicitStyle;
    private bool _isApplyingImplicitStyle;
    private bool _disposed;

    public Window(Game game, GraphicsDeviceManager graphics)
        : this(
            game ?? throw new ArgumentNullException(nameof(game)),
            new GameWindowNativeAdapter(game.Window),
            new GraphicsDeviceManagerAdapter(graphics ?? throw new ArgumentNullException(nameof(graphics))))
    {
        Log.Information("[Window] Public constructor called with game={Game}, graphics={Graphics}", game, graphics);
    }

    internal Window(IWindowNativeAdapter nativeWindow, IWindowGraphicsAdapter graphics)
        : this(
            game: null,
            nativeWindow ?? throw new ArgumentNullException(nameof(nativeWindow)),
            graphics ?? throw new ArgumentNullException(nameof(graphics)))
    {
        Log.Information("[Window] Internal constructor called with nativeWindow={NativeWindow}, graphics={Graphics}", nativeWindow, graphics);
    }

    private Window(Game? game, IWindowNativeAdapter nativeWindow, IWindowGraphicsAdapter graphics)
    {
        Log.Debug("[Window] Private constructor called with game={Game}, nativeWindow={NativeWindow}, graphics={Graphics}", game, nativeWindow, graphics);
        _game = game;
        _nativeWindow = nativeWindow;
        _graphics = graphics;
        _nativeWindow.ClientSizeChanged += OnClientSizeChanged;
        UiApplication.Current.Resources.Changed += OnApplicationResourcesChanged;
        UpdateImplicitStyle();
        Log.Information("[Window] Window initialized with ClientBounds={ClientBounds}", ClientBounds);
    }

    public event EventHandler? ClientSizeChanged;

    public GameWindow NativeWindow
    {
        get
        {
            Log.Debug("[Window] NativeWindow getter accessed");
            if (_game == null)
            {
                Log.Warning("[Window] NativeWindow access denied - test-backed window instance");
                throw new InvalidOperationException("NativeWindow is unavailable for test-backed window instances.");
            }

            var nativeWindow = _game.Window;
            Log.Debug("[Window] NativeWindow getter returned {NativeWindow}", nativeWindow);
            return nativeWindow;
        }
    }

    public string Title
    {
        get
        {
            var title = _nativeWindow.Title;
            Log.Debug("[Window] Title getter returned title={Title}", title);
            return title;
        }
        set
        {
            Log.Debug("[Window] Title setter called with value={Title}", value ?? string.Empty);
            _nativeWindow.Title = value ?? string.Empty;
        }
    }

    public bool AllowUserResizing
    {
        get
        {
            var allowResizing = _nativeWindow.AllowUserResizing;
            Log.Debug("[Window] AllowUserResizing getter returned {AllowResizing}", allowResizing);
            return allowResizing;
        }
        set
        {
            Log.Debug("[Window] AllowUserResizing setter called with value={AllowResizing}", value);
            _nativeWindow.AllowUserResizing = value;
        }
    }

    public bool IsBorderless
    {
        get
        {
            var isBorderless = _nativeWindow.IsBorderless;
            Log.Debug("[Window] IsBorderless getter returned {IsBorderless}", isBorderless);
            return isBorderless;
        }
        set
        {
            Log.Debug("[Window] IsBorderless setter called with value={IsBorderless}", value);
            _nativeWindow.IsBorderless = value;
        }
    }

    public Point Position
    {
        get
        {
            var position = _nativeWindow.Position;
            Log.Debug("[Window] Position getter returned position={Position}", position);
            return position;
        }
        set
        {
            Log.Debug("[Window] Position setter called with value={Position}", value);
            _nativeWindow.Position = value;
        }
    }

    public int Left
    {
        get
        {
            var left = Position.X;
            Log.Debug("[Window] Left getter returned {Left}", left);
            return left;
        }
        set
        {
            Log.Debug("[Window] Left setter called with value={Left}", value);
            Position = new Point(value, Position.Y);
        }
    }

    public int Top
    {
        get
        {
            var top = Position.Y;
            Log.Debug("[Window] Top getter returned {Top}", top);
            return top;
        }
        set
        {
            Log.Debug("[Window] Top setter called with value={Top}", value);
            Position = new Point(Position.X, value);
        }
    }

    public Rectangle ClientBounds => _nativeWindow.ClientBounds;

    public Point ClientSize => new(ClientBounds.Width, ClientBounds.Height);

    public Point BackBufferSize => new(_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight);

    public bool IsFullScreen => _graphics.IsFullScreen;

    public bool IsMouseVisible
    {
        get
        {
            var isMouseVisible = _game?.IsMouseVisible ?? false;
            Log.Debug("[Window] IsMouseVisible getter returned {IsMouseVisible}", isMouseVisible);
            return isMouseVisible;
        }
        set
        {
            Log.Debug("[Window] IsMouseVisible setter called with value={IsMouseVisible}", value);
            if (_game != null)
            {
                _game.IsMouseVisible = value;
            }
            else
            {
                Log.Warning("[Window] IsMouseVisible setter ignored - no game instance available");
            }
        }
    }

    public IntPtr Handle => _nativeWindow.Handle;

    public Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public string FontFamily
    {
        get => GetValue<string>(FontFamilyProperty) ?? string.Empty;
        set => SetValue(FontFamilyProperty, value);
    }

    public float FontSize
    {
        get => GetValue<float>(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public string FontWeight
    {
        get => GetValue<string>(FontWeightProperty) ?? "Normal";
        set => SetValue(FontWeightProperty, value);
    }

    public string FontStyle
    {
        get => GetValue<string>(FontStyleProperty) ?? "Normal";
        set => SetValue(FontStyleProperty, value);
    }

    public Style? Style
    {
        get => GetValue<Style>(StyleProperty);
        set => SetValue(StyleProperty, value);
    }

    public void SetClientSize(int width, int height, bool applyChanges = true)
    {
        Log.Debug("[Window] SetClientSize called with width={Width}, height={Height}, applyChanges={ApplyChanges}", width, height, applyChanges);

        if (width <= 0)
        {
            Log.Warning("[Window] SetClientSize rejected - width {Width} is out of range", width);
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            Log.Warning("[Window] SetClientSize rejected - height {Height} is out of range", height);
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        Log.Debug("[Window] SetClientSize - back buffer dimensions set to {Width}x{Height}", width, height);

        if (applyChanges)
        {
            Log.Debug("[Window] SetClientSize - applying graphics changes");
            _graphics.ApplyChanges();
        }

        Log.Information("[Window] SetClientSize completed with {Width}x{Height}, applyChanges={ApplyChanges}", width, height, applyChanges);
    }

    public void SetFullScreen(bool isFullScreen, bool applyChanges = true)
    {
        Log.Debug("[Window] SetFullScreen called with isFullScreen={IsFullScreen}, applyChanges={ApplyChanges}", isFullScreen, applyChanges);

        _graphics.IsFullScreen = isFullScreen;
        Log.Debug("[Window] SetFullScreen - IsFullScreen set to {IsFullScreen}", isFullScreen);

        if (applyChanges)
        {
            Log.Debug("[Window] SetFullScreen - applying graphics changes");
            _graphics.ApplyChanges();
        }

        Log.Information("[Window] SetFullScreen completed, isFullScreen={IsFullScreen}", isFullScreen);
    }

    public void ToggleFullScreen(bool applyChanges = true)
    {
        Log.Debug("[Window] ToggleFullScreen called with applyChanges={ApplyChanges}", applyChanges);

        _graphics.IsFullScreen = !_graphics.IsFullScreen;
        var newState = _graphics.IsFullScreen;
        Log.Debug("[Window] ToggleFullScreen - IsFullScreen toggled to {NewState}", newState);

        if (applyChanges)
        {
            Log.Debug("[Window] ToggleFullScreen - applying graphics changes");
            _graphics.ApplyChanges();
        }

        Log.Information("[Window] ToggleFullScreen completed, now in fullscreen={IsFullScreen}", newState);
    }

    public void CenterOnPrimaryDisplay()
    {
        Log.Debug("[Window] CenterOnPrimaryDisplay called");

        var display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        var size = ClientSize;
        var x = Math.Max(0, (display.Width - size.X) / 2);
        var y = Math.Max(0, (display.Height - size.Y) / 2);

        Log.Debug("[Window] CenterOnPrimaryDisplay - calculated center position ({X}, {Y}) from display {DisplayWidth}x{DisplayHeight} and client size {ClientWidth}x{ClientHeight}",
            x, y, display.Width, display.Height, size.X, size.Y);

        Position = new Point(x, y);

        Log.Information("[Window] CenterOnPrimaryDisplay completed, window centered at ({X}, {Y})", x, y);
    }

    public void ApplyChanges()
    {
        Log.Debug("[Window] ApplyChanges called");
        _graphics.ApplyChanges();
        Log.Information("[Window] ApplyChanges completed");
    }

    public void Dispose()
    {
        Log.Debug("[Window] Dispose called, _disposed={IsDisposed}", _disposed);

        if (_disposed)
        {
            Log.Debug("[Window] Dispose - already disposed, returning early");
            return;
        }

        _disposed = true;
        Log.Debug("[Window] Dispose - marking as disposed");

        _nativeWindow.ClientSizeChanged -= OnClientSizeChanged;
        Log.Debug("[Window] Dispose - unsubscribed from ClientSizeChanged");

        UiApplication.Current.Resources.Changed -= OnApplicationResourcesChanged;
        Log.Debug("[Window] Dispose - unsubscribed from ApplicationResourcesChanged");

        if (Style is Style style)
        {
            Log.Debug("[Window] Dispose - detaching style");
            style.Detach(this);
        }

        Log.Information("[Window] Dispose completed");
    }

    public void SetPosition(int x, int y)
    {
        Log.Debug("[Window] SetPosition called with x={X}, y={Y}", x, y);
        Position = new Point(x, y);
        Log.Information("[Window] SetPosition completed, position set to ({X}, {Y})", x, y);
    }

    private void OnClientSizeChanged(object? sender, EventArgs e)
    {
        Log.Debug("[Window] OnClientSizeChanged called with sender={Sender}", sender);
        ClientSizeChanged?.Invoke(this, EventArgs.Empty);
        Log.Debug("[Window] OnClientSizeChanged - event invoked");
    }

    private void OnApplicationResourcesChanged(object? sender, ResourceDictionaryChangedEventArgs e)
    {
        Log.Debug("[Window] OnApplicationResourcesChanged called with sender={Sender}", sender);
        _ = sender;
        _ = e;
        UpdateImplicitStyle();
        Log.Debug("[Window] OnApplicationResourcesChanged completed");
    }

    private void OnStyleChanged(Style? oldStyle, Style? newStyle)
    {
        Log.Debug("[Window] OnStyleChanged called with oldStyle={OldStyle}, newStyle={NewStyle}", oldStyle, newStyle);

        if (!_isApplyingImplicitStyle)
        {
            Log.Debug("[Window] OnStyleChanged - not applying implicit style, clearing _activeImplicitStyle");
            _activeImplicitStyle = null;
        }
        else
        {
            Log.Debug("[Window] OnStyleChanged - currently applying implicit style");
        }

        if (oldStyle != null)
        {
            Log.Debug("[Window] OnStyleChanged - detaching old style");
            oldStyle.Detach(this);
        }

        if (newStyle != null)
        {
            Log.Debug("[Window] OnStyleChanged - applying new style");
            newStyle.Apply(this);
        }

        if (_isApplyingImplicitStyle)
        {
            Log.Debug("[Window] OnStyleChanged - storing new style as _activeImplicitStyle");
            _activeImplicitStyle = newStyle;
        }

        Log.Debug("[Window] OnStyleChanged completed");
    }

    private void UpdateImplicitStyle()
    {
        Log.Debug("[Window] UpdateImplicitStyle called");

        if (!ShouldApplyImplicitStyle())
        {
            Log.Debug("[Window] UpdateImplicitStyle - ShouldApplyImplicitStyle returned false, returning early");
            return;
        }

        Log.Debug("[Window] UpdateImplicitStyle - ShouldApplyImplicitStyle returned true, checking resources");

        if (UiApplication.Current.Resources.TryGetValue(typeof(Window), out var resource) &&
            resource is Style style)
        {
            Log.Debug("[Window] UpdateImplicitStyle - found style in resources: {Style}", style);

            if (!ReferenceEquals(Style, style))
            {
                Log.Debug("[Window] UpdateImplicitStyle - style differs from current, applying");
                _isApplyingImplicitStyle = true;
                try
                {
                    Style = style;
                }
                finally
                {
                    _isApplyingImplicitStyle = false;
                }
            }
            else
            {
                Log.Debug("[Window] UpdateImplicitStyle - style same as current, no change needed");
            }

            _activeImplicitStyle = style;
            Log.Debug("[Window] UpdateImplicitStyle - stored style as _activeImplicitStyle, returning");
            return;
        }

        Log.Debug("[Window] UpdateImplicitStyle - no style found in resources, checking if implicit style can be cleared");

        if (ImplicitStylePolicy.CanClearImplicit(Style, _activeImplicitStyle))
        {
            Log.Debug("[Window] UpdateImplicitStyle - implicit style can be cleared, clearing style");
            _isApplyingImplicitStyle = true;
            try
            {
                Style = null;
            }
            finally
            {
                _isApplyingImplicitStyle = false;
            }
        }
        else
        {
            Log.Debug("[Window] UpdateImplicitStyle - implicit style cannot be cleared");
        }

        _activeImplicitStyle = null;
        Log.Debug("[Window] UpdateImplicitStyle completed, _activeImplicitStyle cleared");
    }

    private bool ShouldApplyImplicitStyle()
    {
        var result = ImplicitStylePolicy.ShouldApply(Style, _activeImplicitStyle);
        Log.Debug("[Window] ShouldApplyImplicitStyle returned {Result} for Style={Style}, _activeImplicitStyle={ActiveImplicitStyle}",
            result, Style, _activeImplicitStyle);
        return result;
    }
}
