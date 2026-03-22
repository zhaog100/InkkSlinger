using System;
using System.Globalization;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace InkkSlinger;

public class DatePicker : UserControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DatePicker>();

    public static readonly RoutedEvent SelectedDateChangedEvent =
        new(nameof(SelectedDateChanged), RoutingStrategy.Bubble);

    public static readonly DependencyProperty SelectedDateProperty =
        DependencyProperty.Register(
            nameof(SelectedDate),
            typeof(DateTime?),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is DatePicker datePicker)
                    {
                        datePicker.OnSelectedDateChanged((DateTime?)args.OldValue, (DateTime?)args.NewValue);
                    }
                },
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    if (dependencyObject is not DatePicker datePicker)
                    {
                        return value;
                    }

                    if (value is null)
                    {
                        return null;
                    }

                    if (value is DateTime date)
                    {
                        return datePicker.CoerceDateWithinRange(date.Date);
                    }

                    return null;
                }));

    public static readonly DependencyProperty DisplayDateProperty =
        DependencyProperty.Register(
            nameof(DisplayDate),
            typeof(DateTime),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                DateTime.Today,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is DatePicker datePicker && args.NewValue is DateTime displayDate)
                    {
                        datePicker.OnDisplayDateChanged(displayDate);
                    }
                },
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    if (dependencyObject is not DatePicker datePicker)
                    {
                        return value;
                    }

                    var typed = value is DateTime date ? date : DateTime.Today;
                    return datePicker.CoerceDisplayDateMonthStart(typed);
                }));

    public static readonly DependencyProperty DisplayDateStartProperty =
        DependencyProperty.Register(
            nameof(DisplayDateStart),
            typeof(DateTime?),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                null,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is DatePicker datePicker)
                    {
                        datePicker.OnDisplayRangeChanged();
                    }
                },
                coerceValueCallback: static (_, value) =>
                {
                    if (value is null)
                    {
                        return null;
                    }

                    return value is DateTime date ? date.Date : null;
                }));

    public static readonly DependencyProperty DisplayDateEndProperty =
        DependencyProperty.Register(
            nameof(DisplayDateEnd),
            typeof(DateTime?),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                null,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is DatePicker datePicker)
                    {
                        datePicker.OnDisplayRangeChanged();
                    }
                },
                coerceValueCallback: static (_, value) =>
                {
                    if (value is null)
                    {
                        return null;
                    }

                    return value is DateTime date ? date.Date : null;
                }));

    public static readonly DependencyProperty FirstDayOfWeekProperty =
        DependencyProperty.Register(
            nameof(FirstDayOfWeek),
            typeof(DayOfWeek),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                DayOfWeek.Sunday,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is DatePicker datePicker && args.NewValue is DayOfWeek firstDayOfWeek)
                    {
                        datePicker.OnFirstDayOfWeekChanged(firstDayOfWeek);
                    }
                }));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                string.Empty,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is DatePicker datePicker)
                    {
                        datePicker.OnTextPropertyChanged(args.NewValue as string ?? string.Empty);
                    }
                }));

    public static readonly DependencyProperty IsReadOnlyProperty =
        DependencyProperty.Register(
            nameof(IsReadOnly),
            typeof(bool),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                false,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is DatePicker datePicker && args.NewValue is bool isReadOnly)
                    {
                        datePicker.OnIsReadOnlyChanged(isReadOnly);
                    }
                }));

    public static readonly DependencyProperty IsDropDownOpenProperty =
        DependencyProperty.Register(
            nameof(IsDropDownOpen),
            typeof(bool),
            typeof(DatePicker),
            new FrameworkPropertyMetadata(
                false,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is DatePicker datePicker && args.NewValue is bool isOpen)
                    {
                        datePicker.OnIsDropDownOpenChanged(isOpen);
                    }
                }));

    private readonly Grid _rootGrid;
    private readonly TextBox _textBox;
    private readonly Button _dropDownButton;
    private readonly Calendar _calendar;
    private Popup? _popup;
    private bool _isSynchronizingDropDown;
    private bool _isSynchronizingSelection;
    private bool _isSynchronizingText;

    public DatePicker()
    {
        Log.Debug("[DatePicker] DatePicker constructor starting");

        BorderBrush = new Color(102, 102, 102);
        BorderThickness = new Thickness(0f);
        Padding = new Thickness(0f);

        _rootGrid = new Grid();
        _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
        _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _textBox = new TextBox
        {
            Margin = new Thickness(0f),
            Padding = new Thickness(8f, 2f, 8f, 2f),
            TextWrapping = TextWrapping.NoWrap,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        _textBox.TextChanged += OnTextBoxTextChanged;
        _textBox.AddHandler<KeyRoutedEventArgs>(UIElement.KeyDownEvent, OnTextBoxKeyDown, handledEventsToo: true);
        _rootGrid.AddChild(_textBox);
        Grid.SetColumn(_textBox, 0);

        _dropDownButton = new Button
        {
            Content = "v",
            Width = 28f,
            Padding = new Thickness(0f),
            Margin = new Thickness(2f, 0f, 0f, 0f)
        };
        _dropDownButton.Click += OnDropDownButtonClick;
        _rootGrid.AddChild(_dropDownButton);
        Grid.SetColumn(_dropDownButton, 1);

        _calendar = new Calendar
        {
            Width = 244f,
            Height = 232f,
            SelectionMode = CalendarSelectionMode.SingleDate
        };
        Log.Debug("[DatePicker] Calendar created with SelectionMode=SingleDate, Width=244, Height=232");

        _calendar.SelectedDateChanged += OnCalendarSelectedDateChanged;

        Content = _rootGrid;

        AddHandler<KeyRoutedEventArgs>(UIElement.KeyDownEvent, OnDatePickerKeyDown, handledEventsToo: true);

        Height = 32f;
        FirstDayOfWeek = DayOfWeek.Sunday;
        Log.Debug("[DatePicker] FirstDayOfWeek set to {FirstDayOfWeek}", FirstDayOfWeek);

        DisplayDate = DateTime.Today;
        Log.Debug("[DatePicker] DisplayDate initialized to {DisplayDate}", DisplayDate);

        SynchronizeTextWithSelection();
        Log.Information("[DatePicker] DatePicker constructor completed");
    }

    public event EventHandler<SelectionChangedEventArgs> SelectedDateChanged
    {
        add => AddHandler(SelectedDateChangedEvent, value);
        remove => RemoveHandler(SelectedDateChangedEvent, value);
    }

    public DateTime? SelectedDate
    {
        get => GetValue<DateTime?>(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    public DateTime DisplayDate
    {
        get => GetValue<DateTime>(DisplayDateProperty);
        set => SetValue(DisplayDateProperty, value);
    }

    public DateTime? DisplayDateStart
    {
        get => GetValue<DateTime?>(DisplayDateStartProperty);
        set => SetValue(DisplayDateStartProperty, value);
    }

    public DateTime? DisplayDateEnd
    {
        get => GetValue<DateTime?>(DisplayDateEndProperty);
        set => SetValue(DisplayDateEndProperty, value);
    }

    public DayOfWeek FirstDayOfWeek
    {
        get => GetValue<DayOfWeek>(FirstDayOfWeekProperty);
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    public string Text
    {
        get => GetValue<string>(TextProperty) ?? string.Empty;
        set => SetValue(TextProperty, value);
    }

    public bool IsReadOnly
    {
        get => GetValue<bool>(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    public bool IsDropDownOpen
    {
        get => GetValue<bool>(IsDropDownOpenProperty);
        set => SetValue(IsDropDownOpenProperty, value);
    }

    protected internal TextBox TextBoxForTesting => _textBox;
    protected internal Button DropDownButtonForTesting => _dropDownButton;
    protected internal Calendar DropDownCalendarForTesting => _calendar;
    protected internal bool IsDropDownPopupOpenForTesting => _popup?.IsOpen ?? false;

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[DatePicker] OnVisualParentChanged called with oldParent={OldParent}, newParent={NewParent}",
            oldParent?.GetType().Name ?? "null", newParent?.GetType().Name ?? "null");

        base.OnVisualParentChanged(oldParent, newParent);

        if (newParent != null)
        {
            Log.Debug("[DatePicker] OnVisualParentChanged early return - newParent is not null");
            return;
        }

        Log.Debug("[DatePicker] newParent is null, closing popup if open");
        _popup?.Close();

        if (IsDropDownOpen)
        {
            Log.Debug("[DatePicker] IsDropDownOpen=true, synchronously closing dropdown");
            _isSynchronizingDropDown = true;
            try
            {
                IsDropDownOpen = false;
            }
            finally
            {
                _isSynchronizingDropDown = false;
            }
        }

        Log.Debug("[DatePicker] OnVisualParentChanged completed");
    }

    private void OnSelectedDateChanged(DateTime? oldValue, DateTime? newValue)
    {
        Log.Debug("[DatePicker] OnSelectedDateChanged called with oldValue={OldValue}, newValue={NewValue}",
            oldValue, newValue);

        if (newValue.HasValue)
        {
            var normalized = newValue.Value.Date;
            Log.Debug("[DatePicker] newValue has value, normalized to {NormalizedDate}", normalized);

            if (DisplayDate != normalized)
            {
                Log.Debug("[DatePicker] DisplayDate updated from {OldDisplayDate} to {NewDisplayDate}", DisplayDate, normalized);
                DisplayDate = normalized;
            }
        }

        Log.Debug("[DatePicker] Syncing calendar selection");
        SyncCalendarSelection();
        SynchronizeTextWithSelection();

        var removedItems = oldValue.HasValue
            ? new object[] { oldValue.Value }
            : Array.Empty<object>();
        var addedItems = newValue.HasValue
            ? new object[] { newValue.Value }
            : Array.Empty<object>();

        Log.Information("[DatePicker] Raising SelectedDateChanged event with {RemovedCount} removed, {AddedCount} added items",
            removedItems.Length, addedItems.Length);

        RaiseRoutedEvent(
            SelectedDateChangedEvent,
            new SelectionChangedEventArgs(SelectedDateChangedEvent, removedItems, addedItems));
    }

    private void OnDisplayDateChanged(DateTime displayDate)
    {
        Log.Debug("[DatePicker] OnDisplayDateChanged called with displayDate={DisplayDate}", displayDate);

        var normalized = displayDate.Date;
        Log.Debug("[DatePicker] Normalized displayDate to {NormalizedDate}", normalized);

        SyncCalendarSelection();

        if (_calendar.DisplayDate != normalized)
        {
            Log.Debug("[DatePicker] Updating calendar DisplayDate from {OldDisplayDate} to {NewDisplayDate}",
                _calendar.DisplayDate, normalized);
            _calendar.DisplayDate = normalized;
        }

        Log.Debug("[DatePicker] OnDisplayDateChanged completed");
    }

    private void OnDisplayRangeChanged()
    {
        Log.Debug("[DatePicker] OnDisplayRangeChanged called with DisplayDateStart={DisplayDateStart}, DisplayDateEnd={DisplayDateEnd}",
            DisplayDateStart, DisplayDateEnd);

        if (DisplayDateStart.HasValue && DisplayDateEnd.HasValue && DisplayDateStart.Value > DisplayDateEnd.Value)
        {
            Log.Warning("[DatePicker] DisplayDateStart > DisplayDateEnd, clamping end to start");
            DisplayDateEnd = DisplayDateStart;
            return;
        }

        var normalizedDisplayDate = CoerceDisplayDateMonthStart(DisplayDate);
        if (normalizedDisplayDate != DisplayDate)
        {
            Log.Debug("[DatePicker] DisplayDate coerced from {OldDisplayDate} to {NewDisplayDate}", DisplayDate, normalizedDisplayDate);
            DisplayDate = normalizedDisplayDate;
        }

        if (SelectedDate.HasValue)
        {
            var selected = SelectedDate.Value.Date;
            var coerced = CoerceDateWithinRange(selected);
            if (coerced != selected)
            {
                Log.Warning("[DatePicker] SelectedDate coerced from {OldSelectedDate} to {NewSelectedDate}", selected, coerced);
                SelectedDate = coerced;
            }
        }

        Log.Debug("[DatePicker] Syncing calendar selection");
        SyncCalendarSelection();

        Log.Debug("[DatePicker] OnDisplayRangeChanged completed");
    }

    private void OnFirstDayOfWeekChanged(DayOfWeek firstDayOfWeek)
    {
        Log.Debug("[DatePicker] OnFirstDayOfWeekChanged called with firstDayOfWeek={FirstDayOfWeek}", firstDayOfWeek);
        _calendar.FirstDayOfWeek = firstDayOfWeek;
        Log.Debug("[DatePicker] Calendar FirstDayOfWeek updated to {FirstDayOfWeek}", firstDayOfWeek);
    }

    private void OnTextPropertyChanged(string text)
    {
        Log.Debug("[DatePicker] OnTextPropertyChanged called with text={Text}", text);

        if (_isSynchronizingText)
        {
            Log.Debug("[DatePicker] OnTextPropertyChanged early return - currently synchronizing text");
            return;
        }

        Log.Debug("[DatePicker] Not currently synchronizing text, checking if TextBox.Text differs");

        if (!string.Equals(_textBox.Text, text, StringComparison.Ordinal))
        {
            Log.Debug("[DatePicker] TextBox.Text differs from text, synchronizing");
            _isSynchronizingText = true;
            try
            {
                _textBox.Text = text;
            }
            finally
            {
                _isSynchronizingText = false;
            }
        }

        Log.Debug("[DatePicker] Attempting to apply text to selection with commitInvalidText=false");
        TryApplyTextToSelection(text, commitInvalidText: false);

        Log.Debug("[DatePicker] OnTextPropertyChanged completed");
    }

    private void OnIsReadOnlyChanged(bool isReadOnly)
    {
        Log.Debug("[DatePicker] OnIsReadOnlyChanged called with isReadOnly={IsReadOnly}", isReadOnly);
        _textBox.IsReadOnly = isReadOnly;
        _dropDownButton.IsEnabled = !isReadOnly;
        Log.Information("[DatePicker] IsReadOnly changed to {IsReadOnly}, textBox.IsReadOnly={TextBoxIsReadOnly}, dropDownButton.IsEnabled={DropDownEnabled}",
            isReadOnly, isReadOnly, !isReadOnly);
    }

    private void OnIsDropDownOpenChanged(bool isOpen)
    {
        Log.Debug("[DatePicker] OnIsDropDownOpenChanged called with isOpen={IsOpen}", isOpen);

        if (_isSynchronizingDropDown)
        {
            Log.Debug("[DatePicker] OnIsDropDownOpenChanged early return - currently synchronizing dropdown");
            return;
        }

        if (isOpen)
        {
            Log.Information("[DatePicker] Dropdown opening");
            OpenDropDown();
            return;
        }

        Log.Information("[DatePicker] Dropdown closing");
        CloseDropDown();
    }

    private void OnDropDownButtonClick(object? sender, RoutedSimpleEventArgs args)
    {
        _ = sender;
        _ = args;
        Log.Debug("[DatePicker] OnDropDownButtonClick called");

        if (IsReadOnly)
        {
            Log.Debug("[DatePicker] OnDropDownButtonClick early return - IsReadOnly=true");
            return;
        }

        Log.Information("[DatePicker] Toggling dropdown open state from {CurrentState} to {NewState}", IsDropDownOpen, !IsDropDownOpen);
        IsDropDownOpen = !IsDropDownOpen;
    }

    private void OnTextBoxTextChanged(object? sender, RoutedSimpleEventArgs args)
    {
        _ = sender;
        _ = args;
        Log.Debug("[DatePicker] OnTextBoxTextChanged called");

        if (_isSynchronizingText)
        {
            Log.Debug("[DatePicker] OnTextBoxTextChanged early return - currently synchronizing text");
            return;
        }

        Log.Debug("[DatePicker] Updating Text property from TextBox.Text={Text}", _textBox.Text);
        Text = _textBox.Text;

        Log.Debug("[DatePicker] OnTextBoxTextChanged completed");
    }

    private void OnTextBoxKeyDown(object? sender, KeyRoutedEventArgs args)
    {
        _ = sender;
        Log.Debug("[DatePicker] OnTextBoxKeyDown called with key={Key}, modifiers={Modifiers}", args.Key, args.Modifiers);

        if (args.Key == Keys.F4 || ((args.Modifiers & ModifierKeys.Alt) != 0 && args.Key == Keys.Down))
        {
            Log.Debug("[DatePicker] F4 or Alt+Down detected");

            if (!IsReadOnly)
            {
                Log.Information("[DatePicker] Toggling dropdown via keyboard (F4/Alt+Down)");
                IsDropDownOpen = !IsDropDownOpen;
            }
            else
            {
                Log.Debug("[DatePicker] Dropdown toggle ignored - IsReadOnly=true");
            }

            args.Handled = true;
            Log.Debug("[DatePicker] OnTextBoxKeyDown early return - F4/Alt+Down handled");
            return;
        }

        if (args.Key == Keys.Escape && IsDropDownOpen)
        {
            Log.Information("[DatePicker] Escape key pressed while dropdown open, closing dropdown");
            IsDropDownOpen = false;
            args.Handled = true;
            Log.Debug("[DatePicker] OnTextBoxKeyDown early return - Escape handled");
            return;
        }

        if (args.Key == Keys.Enter)
        {
            Log.Information("[DatePicker] Enter key pressed, committing text selection");
            TryApplyTextToSelection(_textBox.Text, commitInvalidText: true);
            args.Handled = true;
        }

        Log.Debug("[DatePicker] OnTextBoxKeyDown completed");
    }

    private void OnCalendarSelectedDateChanged(object? sender, SelectionChangedEventArgs args)
    {
        _ = sender;
        _ = args;
        Log.Debug("[DatePicker] OnCalendarSelectedDateChanged called with selectedDate={SelectedDate}", _calendar.SelectedDate);

        if (_isSynchronizingSelection)
        {
            Log.Debug("[DatePicker] OnCalendarSelectedDateChanged early return - currently synchronizing selection");
            return;
        }

        _isSynchronizingSelection = true;
        try
        {
            Log.Debug("[DatePicker] Updating SelectedDate to calendar selection: {SelectedDate}", _calendar.SelectedDate);
            SelectedDate = _calendar.SelectedDate;
        }
        finally
        {
            _isSynchronizingSelection = false;
        }

        Log.Information("[DatePicker] Calendar date selected, closing dropdown");
        IsDropDownOpen = false;

        Log.Debug("[DatePicker] OnCalendarSelectedDateChanged completed");
    }

    private void OnDatePickerKeyDown(object? sender, KeyRoutedEventArgs args)
    {
        _ = sender;
        Log.Debug("[DatePicker] OnDatePickerKeyDown called with key={Key}", args.Key);

        if (args.Key == Keys.Escape && IsDropDownOpen)
        {
            Log.Information("[DatePicker] Escape key pressed while dropdown open, closing dropdown");
            IsDropDownOpen = false;
            args.Handled = true;
        }

        Log.Debug("[DatePicker] OnDatePickerKeyDown completed");
    }

    private void OpenDropDown()
    {
        Log.Debug("[DatePicker] OpenDropDown called");

        var host = FindHostPanel();
        if (host == null)
        {
            Log.Warning("[DatePicker] FindHostPanel returned null, unable to open dropdown");
            _isSynchronizingDropDown = true;
            try
            {
                IsDropDownOpen = false;
            }
            finally
            {
                _isSynchronizingDropDown = false;
            }

            Log.Debug("[DatePicker] OpenDropDown early return - no host panel found");
            return;
        }

        Log.Debug("[DatePicker] Host panel found, ensuring popup exists");
        EnsurePopup();
        SyncCalendarSelection();

        if (_popup == null)
        {
            Log.Debug("[DatePicker] OpenDropDown early return - popup creation failed");
            return;
        }

        _popup.PlacementTarget = this;
        _popup.PlacementMode = PopupPlacementMode.Bottom;
        _popup.HorizontalOffset = 0f;
        _popup.VerticalOffset = 2f;
        _popup.Width = float.NaN;
        _popup.Height = float.NaN;

        Log.Information("[DatePicker] Showing popup with PlacementMode=Bottom, VerticalOffset=2");
        _popup.Show(host);

        Log.Debug("[DatePicker] OpenDropDown completed");
    }

    private void CloseDropDown()
    {
        Log.Debug("[DatePicker] CloseDropDown called");
        _popup?.Close();
        Log.Information("[DatePicker] Dropdown closed");
    }

    private void EnsurePopup()
    {
        Log.Debug("[DatePicker] EnsurePopup called");

        if (_popup != null)
        {
            Log.Debug("[DatePicker] Popup already exists, no action needed");
            return;
        }

        Log.Information("[DatePicker] Creating new Popup with Calendar content");
        _popup = new Popup
        {
            Title = string.Empty,
            TitleBarHeight = 0f,
            CanClose = false,
            CanDragMove = false,
            DismissOnOutsideClick = true,
            Content = _calendar,
            BorderThickness = 1f,
            Padding = new Thickness(0f)
        };

        Log.Debug("[DatePicker] Popup created, attaching Closed handler");

        _popup.Closed += (_, _) =>
        {
            Log.Debug("[DatePicker] Popup Closed event fired");

            if (!IsDropDownOpen)
            {
                Log.Debug("[DatePicker] Popup closed and IsDropDownOpen is false, no action needed");
                return;
            }

            Log.Debug("[DatePicker] Popup closed but IsDropDownOpen is true, synchronizing state");
            _isSynchronizingDropDown = true;
            try
            {
                IsDropDownOpen = false;
            }
            finally
            {
                _isSynchronizingDropDown = false;
            }
        };

        Log.Debug("[DatePicker] EnsurePopup completed - popup created and handler attached");
    }

    private void SyncCalendarSelection()
    {
        Log.Debug("[DatePicker] SyncCalendarSelection called");

        _isSynchronizingSelection = true;
        try
        {
            Log.Debug("[DatePicker] Syncing calendar with DatePicker state: SelectionMode=SingleDate, DisplayDateStart={DisplayDateStart}, DisplayDateEnd={DisplayDateEnd}, FirstDayOfWeek={FirstDayOfWeek}, DisplayDate={DisplayDate}, SelectedDate={SelectedDate}",
                DisplayDateStart, DisplayDateEnd, FirstDayOfWeek, DisplayDate, SelectedDate);

            // DatePicker remains single-date by design (WPF parity).
            _calendar.SelectionMode = CalendarSelectionMode.SingleDate;
            _calendar.DisplayDateStart = DisplayDateStart;
            _calendar.DisplayDateEnd = DisplayDateEnd;
            _calendar.FirstDayOfWeek = FirstDayOfWeek;
            _calendar.DisplayDate = DisplayDate;
            _calendar.SelectedDate = SelectedDate;
        }
        finally
        {
            _isSynchronizingSelection = false;
        }

        Log.Debug("[DatePicker] SyncCalendarSelection completed");
    }

    private void SynchronizeTextWithSelection()
    {
        Log.Debug("[DatePicker] SynchronizeTextWithSelection called with SelectedDate={SelectedDate}", SelectedDate);

        var nextText = SelectedDate.HasValue
            ? SelectedDate.Value.ToString("d", CultureInfo.CurrentCulture)
            : string.Empty;

        Log.Debug("[DatePicker] Computed nextText=\"{NextText}\"", nextText);

        if (string.Equals(Text, nextText, StringComparison.Ordinal) &&
            string.Equals(_textBox.Text, nextText, StringComparison.Ordinal))
        {
            Log.Debug("[DatePicker] SynchronizeTextWithSelection early return - text already in sync");
            return;
        }

        Log.Debug("[DatePicker] Text differs, synchronizing Text and TextBox.Text to \"{NextText}\"", nextText);

        _isSynchronizingText = true;
        try
        {
            Text = nextText;
            _textBox.Text = nextText;
        }
        finally
        {
            _isSynchronizingText = false;
        }

        Log.Debug("[DatePicker] SynchronizeTextWithSelection completed");
    }

    private void TryApplyTextToSelection(string text, bool commitInvalidText)
    {
        Log.Debug("[DatePicker] TryApplyTextToSelection called with text=\"{Text}\", commitInvalidText={CommitInvalidText}", text, commitInvalidText);

        if (string.IsNullOrWhiteSpace(text))
        {
            Log.Debug("[DatePicker] Text is null or whitespace");

            if (SelectedDate != null)
            {
                Log.Information("[DatePicker] Clearing SelectedDate (was {OldSelectedDate})", SelectedDate);
                SelectedDate = null;
            }

            Log.Debug("[DatePicker] TryApplyTextToSelection early return - empty text");
            return;
        }

        Log.Debug("[DatePicker] Attempting to parse date from text");
        if (TryParseDateText(text, out var parsedDate))
        {
            Log.Debug("[DatePicker] Successfully parsed date: {ParsedDate}", parsedDate);

            if (SelectedDate != parsedDate)
            {
                Log.Information("[DatePicker] SelectedDate updated to {SelectedDate}", parsedDate);
                SelectedDate = parsedDate;
            }

            if (commitInvalidText)
            {
                Log.Debug("[DatePicker] commitInvalidText=true, synchronizing text with selection");
                SynchronizeTextWithSelection();
            }

            Log.Debug("[DatePicker] TryApplyTextToSelection completed - parsed successfully");
            return;
        }

        Log.Warning("[DatePicker] Failed to parse date from text \"{Text}\"", text);

        if (commitInvalidText)
        {
            Log.Debug("[DatePicker] commitInvalidText=true, synchronizing text with current selection");
            SynchronizeTextWithSelection();
        }

        Log.Debug("[DatePicker] TryApplyTextToSelection completed - parse failed");
    }

    private DateTime CoerceDateWithinRange(DateTime date)
    {
        Log.Debug("[DatePicker] CoerceDateWithinRange called with date={Date}", date);

        var normalized = date.Date;
        if (DisplayDateStart.HasValue && normalized < DisplayDateStart.Value.Date)
        {
            Log.Warning("[DatePicker] Date {Date} below DisplayDateStart {DisplayDateStart}, clamping to start",
                normalized, DisplayDateStart.Value.Date);
            normalized = DisplayDateStart.Value.Date;
        }

        if (DisplayDateEnd.HasValue && normalized > DisplayDateEnd.Value.Date)
        {
            Log.Warning("[DatePicker] Date {Date} above DisplayDateEnd {DisplayDateEnd}, clamping to end",
                normalized, DisplayDateEnd.Value.Date);
            normalized = DisplayDateEnd.Value.Date;
        }

        Log.Debug("[DatePicker] CoerceDateWithinRange returning {Result}", normalized);
        return normalized;
    }

    private DateTime CoerceDisplayDateMonthStart(DateTime date)
    {
        Log.Debug("[DatePicker] CoerceDisplayDateMonthStart called with date={Date}", date);

        var normalized = NormalizeToMonthStart(date);
        if (DisplayDateStart.HasValue)
        {
            var monthStart = NormalizeToMonthStart(DisplayDateStart.Value);
            if (normalized < monthStart)
            {
                Log.Warning("[DatePicker] Coerced display date from {OldDate} to month start {MonthStart} (below DisplayDateStart)",
                    normalized, monthStart);
                normalized = monthStart;
            }
        }

        if (DisplayDateEnd.HasValue)
        {
            var monthStart = NormalizeToMonthStart(DisplayDateEnd.Value);
            if (normalized > monthStart)
            {
                Log.Warning("[DatePicker] Coerced display date from {OldDate} to month start {MonthStart} (above DisplayDateEnd)",
                    normalized, monthStart);
                normalized = monthStart;
            }
        }

        Log.Debug("[DatePicker] CoerceDisplayDateMonthStart returning {Result}", normalized);
        return normalized;
    }

    private static DateTime NormalizeToMonthStart(DateTime date)
    {
        var normalized = date.Date;
        return new DateTime(normalized.Year, normalized.Month, 1);
    }

    private static bool TryParseDateText(string text, out DateTime date)
    {
        Log.Debug("[DatePicker] TryParseDateText called with text=\"{Text}\"", text);

        var trimmed = text.Trim();
        if (DateTime.TryParse(
                trimmed,
                CultureInfo.CurrentCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var currentCultureDate))
        {
            date = currentCultureDate.Date;
            Log.Debug("[DatePicker] TryParseDateText succeeded with CurrentCulture, parsed {Date}", date);
            return true;
        }

        if (DateTime.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind,
                out var invariantDate))
        {
            date = invariantDate.Date;
            Log.Debug("[DatePicker] TryParseDateText succeeded with InvariantCulture, parsed {Date}", date);
            return true;
        }

        date = default;
        Log.Warning("[DatePicker] TryParseDateText failed to parse \"{Text}\"", text);
        return false;
    }

    private Panel? FindHostPanel()
    {
        Log.Debug("[DatePicker] FindHostPanel called");
        var result = Popup.ResolveOverlayHost(this);
        Log.Debug("[DatePicker] FindHostPanel returning {Result}", result?.GetType().Name ?? "null");
        return result;
    }
}
