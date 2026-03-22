using System;
using System.Collections.Generic;
using System.Globalization;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace InkkSlinger;

public class Calendar : UserControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Calendar>();

    public static readonly RoutedEvent SelectedDateChangedEvent =
        new(nameof(SelectedDateChanged), RoutingStrategy.Bubble);

    public static readonly RoutedEvent SelectedDatesChangedEvent =
        new(nameof(SelectedDatesChanged), RoutingStrategy.Bubble);

    public static readonly DependencyProperty SelectedDateProperty =
        DependencyProperty.Register(
            nameof(SelectedDate),
            typeof(DateTime?),
            typeof(Calendar),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Calendar calendar)
                    {
                        Log.Debug("[Calendar] SelectedDate changed from {OldValue} to {NewValue}", args.OldValue, args.NewValue);
                        calendar.OnSelectedDateChanged((DateTime?)args.OldValue, (DateTime?)args.NewValue);
                    }
                },
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    if (dependencyObject is not Calendar calendar)
                    {
                        return value;
                    }

                    if (calendar.SelectionMode == CalendarSelectionMode.None)
                    {
                        Log.Debug("[Calendar] CoerceSelectedDate to null due to SelectionMode=None");
                        return null;
                    }

                    if (value is null)
                    {
                        Log.Debug("[Calendar] CoerceSelectedDate to null due to value being null");
                        return null;
                    }

                    if (value is DateTime date)
                    {
                        var coerced = calendar.CoerceDateWithinRange(date.Date);
                        Log.Debug("[Calendar] CoerceSelectedDate {InputDate} to {CoercedDate}", date.Date, coerced);
                        return coerced;
                    }

                    Log.Debug("[Calendar] CoerceSelectedDate to null due to unexpected value type");
                    return null;
                }));

    public static readonly DependencyProperty SelectionModeProperty =
        DependencyProperty.Register(
            nameof(SelectionMode),
            typeof(CalendarSelectionMode),
            typeof(Calendar),
            new FrameworkPropertyMetadata(
                CalendarSelectionMode.SingleDate,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Calendar calendar && args.NewValue is CalendarSelectionMode selectionMode)
                    {
                        Log.Information("[Calendar] SelectionMode changed to {SelectionMode}", selectionMode);
                        calendar.OnSelectionModeChanged(selectionMode);
                    }
                }));

    public static readonly DependencyProperty DisplayDateProperty =
        DependencyProperty.Register(
            nameof(DisplayDate),
            typeof(DateTime),
            typeof(Calendar),
            new FrameworkPropertyMetadata(
                DateTime.Today,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Calendar calendar)
                    {
                        Log.Debug("[Calendar] DisplayDate changed, requesting calendar refresh");
                        calendar.RequestCalendarRefresh();
                    }
                },
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    if (dependencyObject is not Calendar calendar)
                    {
                        return value;
                    }

                    var date = value is DateTime typed ? typed : DateTime.Today;
                    var coerced = calendar.CoerceDisplayDateToRange(date);
                    if (coerced != date)
                    {
                        Log.Debug("[Calendar] CoerceDisplayDate {InputDate} to {CoercedDate}", date, coerced);
                    }
                    return coerced;
                }));

    public static readonly DependencyProperty DisplayDateStartProperty =
        DependencyProperty.Register(
            nameof(DisplayDateStart),
            typeof(DateTime?),
            typeof(Calendar),
            new FrameworkPropertyMetadata(
                null,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Calendar calendar)
                    {
                        Log.Debug("[Calendar] DisplayDateStart changed");
                        calendar.OnDisplayRangeChanged();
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
            typeof(Calendar),
            new FrameworkPropertyMetadata(
                null,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Calendar calendar)
                    {
                        Log.Debug("[Calendar] DisplayDateEnd changed");
                        calendar.OnDisplayRangeChanged();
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
            typeof(Calendar),
            new FrameworkPropertyMetadata(
                DayOfWeek.Sunday,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Calendar calendar)
                    {
                        Log.Debug("[Calendar] FirstDayOfWeek changed, requesting calendar refresh");
                        calendar.RequestCalendarRefresh();
                    }
                }));

    private readonly Grid _rootGrid;
    private readonly UniformGrid _weekDaysGrid;
    private readonly UniformGrid _daysGrid;
    private readonly Button _previousMonthButton;
    private readonly Button _nextMonthButton;
    private readonly TextBlock _monthLabel;
    private readonly TextBlock[] _weekDayLabels = new TextBlock[7];
    private readonly Button[] _dayButtons = new Button[42];
    private readonly DateTime[] _dayButtonDates = new DateTime[42];
    private readonly List<CalendarDateRange> _selectedRanges = new();
    private readonly List<DateTime> _selectedDates = new();
    private readonly HashSet<DateTime> _selectedDateLookup = new();

    private DateTime? _rangeAnchorDate;
    private DateTime? _lastActiveDate;
    private ModifierKeys _clickModifiers;
    private bool _isSynchronizingSelectedDate;
    private bool _hasPendingCalendarRefresh = true;
    private bool _hasCompletedInitialCalendarRefresh;
    private bool _hasDeferredInitialCalendarRefreshQueued;
    private bool _pendingManualRenderDiagnostics;
    private bool _manualRenderDiagnosticsLogged;
    private int _calendarViewRefreshCount;
    private CalendarRefreshDiagnostics _lastRefreshDiagnostics;
    private CalendarRefreshDiagnostics _totalRefreshDiagnostics;

    public Calendar()
    {
        Log.Information("[Calendar] Calendar constructor starting");
        Background = new Color(24, 24, 24);
        BorderBrush = new Color(92, 92, 92);
        BorderThickness = new Thickness(1f);
        Padding = new Thickness(6f);

        _rootGrid = new Grid
        {
            Background = Color.Transparent
        };
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1f, GridUnitType.Star) });

        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _previousMonthButton = new Button
        {
            Content = "<",
            Width = 28f,
            Margin = new Thickness(0f, 0f, 6f, 4f),
            Padding = new Thickness(0f)
        };
        _previousMonthButton.Click += (_, _) => NavigateMonth(-1);
        headerGrid.AddChild(_previousMonthButton);
        Grid.SetColumn(_previousMonthButton, 0);

        _monthLabel = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0f, 2f, 0f, 4f),
            Foreground = new Color(236, 236, 236)
        };
        headerGrid.AddChild(_monthLabel);
        Grid.SetColumn(_monthLabel, 1);

        _nextMonthButton = new Button
        {
            Content = ">",
            Width = 28f,
            Margin = new Thickness(6f, 0f, 0f, 4f),
            Padding = new Thickness(0f)
        };
        _nextMonthButton.Click += (_, _) => NavigateMonth(1);
        headerGrid.AddChild(_nextMonthButton);
        Grid.SetColumn(_nextMonthButton, 2);

        _rootGrid.AddChild(headerGrid);
        Grid.SetRow(headerGrid, 0);

        _weekDaysGrid = new UniformGrid
        {
            Columns = 7,
            Margin = new Thickness(0f, 0f, 0f, 2f)
        };
        for (var i = 0; i < 7; i++)
        {
            var label = new TextBlock
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = new Color(178, 178, 178),
                Margin = new Thickness(0f, 0f, 0f, 2f)
            };
            _weekDayLabels[i] = label;
            _weekDaysGrid.AddChild(label);
        }

        _rootGrid.AddChild(_weekDaysGrid);
        Grid.SetRow(_weekDaysGrid, 1);

        _daysGrid = new UniformGrid
        {
            Rows = 6,
            Columns = 7
        };

        for (var i = 0; i < _dayButtons.Length; i++)
        {
            var buttonIndex = i;
            var button = new CalendarDayButton
            {
                Margin = new Thickness(1f),
                Padding = new Thickness(0f),
                BorderThickness = 1f
            };
            button.AddHandler<MouseRoutedEventArgs>(UIElement.MouseDownEvent, (_, args) => _clickModifiers = args.Modifiers);
            button.Click += (_, _) => OnDayButtonClicked(buttonIndex);
            _dayButtons[i] = button;
            _daysGrid.AddChild(button);
        }

        _rootGrid.AddChild(_daysGrid);
        Grid.SetRow(_daysGrid, 2);

        Content = _rootGrid;

        AddHandler<KeyRoutedEventArgs>(UIElement.KeyDownEvent, OnKeyDown, handledEventsToo: true);
        Log.Information("[Calendar] Calendar constructor completed");
    }

    public event EventHandler<SelectionChangedEventArgs> SelectedDateChanged
    {
        add { Log.Debug("[Calendar] SelectedDateChanged event handler added"); AddHandler(SelectedDateChangedEvent, value); }
        remove { Log.Debug("[Calendar] SelectedDateChanged event handler removed"); RemoveHandler(SelectedDateChangedEvent, value); }
    }

    public event EventHandler<SelectionChangedEventArgs> SelectedDatesChanged
    {
        add { Log.Debug("[Calendar] SelectedDatesChanged event handler added"); AddHandler(SelectedDatesChangedEvent, value); }
        remove { Log.Debug("[Calendar] SelectedDatesChanged event handler removed"); RemoveHandler(SelectedDatesChangedEvent, value); }
    }

    public DateTime? SelectedDate
    {
        get
        {
            var value = GetValue<DateTime?>(SelectedDateProperty);
            Log.Debug("[Calendar] SelectedDate getter returning {SelectedDate}", value);
            return value;
        }
        set => SetValue(SelectedDateProperty, value);
    }

    public CalendarSelectionMode SelectionMode
    {
        get
        {
            var value = GetValue<CalendarSelectionMode>(SelectionModeProperty);
            Log.Debug("[Calendar] SelectionMode getter returning {SelectionMode}", value);
            return value;
        }
        set => SetValue(SelectionModeProperty, value);
    }

    public IReadOnlyList<DateTime> SelectedDates => _selectedDates;

    public DateTime DisplayDate
    {
        get
        {
            var value = GetValue<DateTime>(DisplayDateProperty);
            Log.Debug("[Calendar] DisplayDate getter returning {DisplayDate}", value);
            return value;
        }
        set => SetValue(DisplayDateProperty, value);
    }

    public DateTime? DisplayDateStart
    {
        get
        {
            var value = GetValue<DateTime?>(DisplayDateStartProperty);
            Log.Debug("[Calendar] DisplayDateStart getter returning {DisplayDateStart}", value);
            return value;
        }
        set => SetValue(DisplayDateStartProperty, value);
    }

    public DateTime? DisplayDateEnd
    {
        get
        {
            var value = GetValue<DateTime?>(DisplayDateEndProperty);
            Log.Debug("[Calendar] DisplayDateEnd getter returning {DisplayDateEnd}", value);
            return value;
        }
        set => SetValue(DisplayDateEndProperty, value);
    }

    public DayOfWeek FirstDayOfWeek
    {
        get
        {
            var value = GetValue<DayOfWeek>(FirstDayOfWeekProperty);
            Log.Debug("[Calendar] FirstDayOfWeek getter returning {FirstDayOfWeek}", value);
            return value;
        }
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    protected internal IReadOnlyList<Button> DayButtonsForTesting
    {
        get
        {
            Log.Debug("[Calendar] DayButtonsForTesting getter called");
            EnsureCalendarViewCurrent();
            return _dayButtons;
        }
    }

    protected internal string MonthLabelTextForTesting
    {
        get
        {
            Log.Debug("[Calendar] MonthLabelTextForTesting getter called");
            EnsureCalendarViewCurrent();
            return _monthLabel.Text;
        }
    }

    protected internal IReadOnlyList<TextBlock> WeekDayLabelsForTesting
    {
        get
        {
            Log.Debug("[Calendar] WeekDayLabelsForTesting getter called");
            EnsureCalendarViewCurrent();
            return _weekDayLabels;
        }
    }

    protected internal int CalendarViewRefreshCountForTesting => _calendarViewRefreshCount;
    protected internal Button PreviousMonthButtonForTesting => _previousMonthButton;
    protected internal Button NextMonthButtonForTesting => _nextMonthButton;

    protected internal bool TryGetDayButtonIndexForDateForTesting(DateTime date, out int index)
    {
        Log.Debug("[Calendar] TryGetDayButtonIndexForDateForTesting called with date={Date}", date);
        EnsureCalendarViewCurrent();
        var normalized = date.Date;
        for (var i = 0; i < _dayButtonDates.Length; i++)
        {
            if (_dayButtonDates[i].Date == normalized)
            {
                index = i;
                Log.Debug("[Calendar] TryGetDayButtonIndexForDateForTesting found index={Index} for date={Date}", index, date);
                return true;
            }
        }

        index = -1;
        Log.Debug("[Calendar] TryGetDayButtonIndexForDateForTesting found no index for date={Date}", date);
        return false;
    }

    internal void SetAllDayButtonTextForTests(string text)
    {
        Log.Debug("[Calendar] SetAllDayButtonTextForTests called with text={Text}", text);
        EnsureCalendarViewCurrent();
        for (var i = 0; i < _dayButtons.Length; i++)
        {
            SetButtonTextIfChanged(_dayButtons[i], text);
        }
    }

    public void SetSelectedDates(IEnumerable<DateTime> dates)
    {
        Log.Information("[Calendar] SetSelectedDates called with {Count} dates", dates is ICollection<DateTime> c ? c.Count : -1);
        ArgumentNullException.ThrowIfNull(dates);

        if (SelectionMode == CalendarSelectionMode.None)
        {
            Log.Debug("[Calendar] SetSelectedDates early return: SelectionMode=None, clearing selection");
            ApplySelectionChange([], null, null);
            return;
        }

        var ranges = BuildRangesFromDates(dates);
        Log.Debug("[Calendar] SetSelectedDates built {RangeCount} ranges", ranges.Count);

        if (SelectionMode == CalendarSelectionMode.SingleDate)
        {
            var projected = ProjectSingleDateFromRanges(ranges);
            if (projected.HasValue)
            {
                Log.Debug("[Calendar] SetSelectedDates SingleDate mode, projecting to {ProjectedDate}", projected.Value);
                ApplySelectionChange([new CalendarDateRange(projected.Value, projected.Value)], projected.Value, projected.Value);
            }
            else
            {
                Log.Debug("[Calendar] SetSelectedDates SingleDate mode, no projected date, clearing");
                ApplySelectionChange([], null, null);
            }

            return;
        }

        if (SelectionMode == CalendarSelectionMode.SingleRange)
        {
            if (ranges.Count == 0)
            {
                Log.Debug("[Calendar] SetSelectedDates SingleRange mode with empty ranges, clearing");
                ApplySelectionChange([], null, null);
                return;
            }

            var minDate = ranges[0].Start;
            var maxDate = ranges[0].End;
            for (var i = 1; i < ranges.Count; i++)
            {
                if (ranges[i].Start < minDate)
                {
                    minDate = ranges[i].Start;
                }

                if (ranges[i].End > maxDate)
                {
                    maxDate = ranges[i].End;
                }
            }

            Log.Debug("[Calendar] SetSelectedDates SingleRange mode, minDate={MinDate}, maxDate={MaxDate}", minDate, maxDate);
            var singleRange = new CalendarDateRange(minDate, maxDate);
            ApplySelectionChange([singleRange], singleRange.End, singleRange.End);
            return;
        }

        DateTime? active = ranges.Count > 0 ? ranges[^1].End : null;
        Log.Debug("[Calendar] SetSelectedDates MultipleRange mode, active={Active}", active);
        ApplySelectionChange(ranges, active, active);
    }

    private void OnSelectedDateChanged(DateTime? oldValue, DateTime? newValue)
    {
        Log.Debug("[Calendar] OnSelectedDateChanged called with oldValue={OldValue}, newValue={NewValue}", oldValue, newValue);
        if (_isSynchronizingSelectedDate)
        {
            Log.Debug("[Calendar] OnSelectedDateChanged early return: already synchronizing SelectedDate");
            return;
        }

        if (!newValue.HasValue)
        {
            Log.Debug("[Calendar] OnSelectedDateChanged newValue is null, clearing selection");
            ApplySelectionChange([], null, null);
            return;
        }

        var normalized = newValue.Value.Date;
        if (SelectionMode == CalendarSelectionMode.None)
        {
            Log.Debug("[Calendar] OnSelectedDateChanged SelectionMode=None, clearing selection");
            ApplySelectionChange([], null, null);
            return;
        }

        normalized = CoerceDateWithinRange(normalized);
        Log.Debug("[Calendar] OnSelectedDateChanged applying selection for date={Date}", normalized);
        ApplySelectionChange([new CalendarDateRange(normalized, normalized)], normalized, normalized);
    }

    private void OnSelectionModeChanged(CalendarSelectionMode selectionMode)
    {
        Log.Information("[Calendar] OnSelectionModeChanged called with selectionMode={SelectionMode}", selectionMode);
        if (selectionMode == CalendarSelectionMode.None)
        {
            Log.Debug("[Calendar] OnSelectionModeChanged: new mode is None, clearing selection");
            ApplySelectionChange([], null, null);
            return;
        }

        if (_selectedRanges.Count == 0)
        {
            Log.Debug("[Calendar] OnSelectionModeChanged: no existing ranges, requesting refresh");
            RequestCalendarRefresh();
            return;
        }

        if (selectionMode == CalendarSelectionMode.SingleDate)
        {
            var projected = _lastActiveDate;
            if (!projected.HasValue || !_selectedDateLookup.Contains(projected.Value.Date))
            {
                projected = _selectedRanges[0].Start;
            }

            Log.Debug("[Calendar] OnSelectionModeChanged: SingleDate mode, projecting to {Projected}", projected);
            ApplySelectionChange([new CalendarDateRange(projected.Value, projected.Value)], projected, projected);
            return;
        }

        if (selectionMode == CalendarSelectionMode.SingleRange)
        {
            var minDate = _selectedRanges[0].Start;
            var maxDate = _selectedRanges[0].End;
            for (var i = 1; i < _selectedRanges.Count; i++)
            {
                if (_selectedRanges[i].Start < minDate)
                {
                    minDate = _selectedRanges[i].Start;
                }

                if (_selectedRanges[i].End > maxDate)
                {
                    maxDate = _selectedRanges[i].End;
                }
            }

            var normalized = new CalendarDateRange(minDate, maxDate);
            var active = _lastActiveDate;
            if (!active.HasValue || !normalized.Contains(active.Value))
            {
                active = normalized.End;
            }

            Log.Debug("[Calendar] OnSelectionModeChanged: SingleRange mode, range={Range}, active={Active}", normalized, active);
            ApplySelectionChange([normalized], active, active);
            return;
        }

        Log.Debug("[Calendar] OnSelectionModeChanged: MultipleRange mode, requesting refresh");
        RequestCalendarRefresh();
    }

    private void OnDisplayRangeChanged()
    {
        Log.Debug("[Calendar] OnDisplayRangeChanged called");
        if (DisplayDateStart.HasValue && DisplayDateEnd.HasValue && DisplayDateStart.Value > DisplayDateEnd.Value)
        {
            Log.Warning("[Calendar] OnDisplayRangeChanged: DisplayDateStart > DisplayDateEnd, clamping end to start");
            DisplayDateEnd = DisplayDateStart;
            return;
        }

        var coercedDisplayDate = CoerceDisplayDateToRange(DisplayDate);
        if (coercedDisplayDate != DisplayDate)
        {
            Log.Debug("[Calendar] OnDisplayRangeChanged: coerced display date from {Old} to {New}", DisplayDate, coercedDisplayDate);
            DisplayDate = coercedDisplayDate;
        }

        var clampedRanges = ClampRangesToDisplayBounds(_selectedRanges);
        if (!AreRangesEqual(_selectedRanges, clampedRanges))
        {
            DateTime? active = _lastActiveDate.HasValue ? ClampDateInsideDisplayBounds(_lastActiveDate.Value) : null;
            DateTime? anchor = _rangeAnchorDate.HasValue ? ClampDateInsideDisplayBounds(_rangeAnchorDate.Value) : active;
            Log.Debug("[Calendar] OnDisplayRangeChanged: ranges clamped, applying change, active={Active}, anchor={Anchor}", active, anchor);
            ApplySelectionChange(clampedRanges, active, anchor);
            return;
        }

        Log.Debug("[Calendar] OnDisplayRangeChanged: ranges unchanged, requesting refresh");
        RequestCalendarRefresh();
    }

    private void NavigateMonth(int monthDelta)
    {
        Log.Debug("[Calendar] NavigateMonth called with monthDelta={MonthDelta}", monthDelta);
        var targetMonth = NormalizeToMonthStart(DisplayDate).AddMonths(monthDelta);
        if (!CanDisplayMonth(targetMonth))
        {
            Log.Debug("[Calendar] NavigateMonth early return: target month {TargetMonth} cannot be displayed", targetMonth);
            return;
        }

        Log.Information("[Calendar] NavigateMonth: navigating from {CurrentMonth} to {TargetMonth}", DisplayDate, targetMonth);
        DisplayDate = targetMonth;
    }

    private void OnDayButtonClicked(int buttonIndex)
    {
        Log.Debug("[Calendar] OnDayButtonClicked called with buttonIndex={ButtonIndex}", buttonIndex);
        if ((uint)buttonIndex >= (uint)_dayButtonDates.Length)
        {
            Log.Debug("[Calendar] OnDayButtonClicked early return: buttonIndex out of range");
            return;
        }

        var date = _dayButtonDates[buttonIndex].Date;
        Log.Debug("[Calendar] OnDayButtonClicked: date={Date}", date);
        if (!IsDateSelectable(date) || SelectionMode == CalendarSelectionMode.None)
        {
            Log.Debug("[Calendar] OnDayButtonClicked early return: date not selectable or SelectionMode=None");
            return;
        }

        var modifiers = _clickModifiers;
        _clickModifiers = ModifierKeys.None;
        var ctrl = (modifiers & ModifierKeys.Control) != 0;
        var shift = (modifiers & ModifierKeys.Shift) != 0;
        Log.Debug("[Calendar] OnDayButtonClicked: ctrl={Ctrl}, shift={Shift}, SelectionMode={SelectionMode}", ctrl, shift, SelectionMode);

        if (shift && SelectionMode is CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange)
        {
            var anchor = ResolveRangeAnchor(date);
            Log.Debug("[Calendar] OnDayButtonClicked: shift range selection, anchor={Anchor}, date={Date}", anchor, date);
            ApplyRangeSelection(anchor, date, keepExisting: SelectionMode == CalendarSelectionMode.MultipleRange);
            return;
        }

        if (ctrl && SelectionMode == CalendarSelectionMode.MultipleRange)
        {
            Log.Debug("[Calendar] OnDayButtonClicked: ctrl toggle selection for date={Date}", date);
            ToggleDateSelection(date);
            return;
        }

        Log.Debug("[Calendar] OnDayButtonClicked: single date selection for date={Date}", date);
        SelectSingleDate(date);
    }

    private void OnKeyDown(object? sender, KeyRoutedEventArgs args)
    {
        Log.Debug("[Calendar] OnKeyDown called with key={Key}, modifiers={Modifiers}", args.Key, args.Modifiers);
        _ = sender;

        if (!TryGetNavigatedDate(args.Key, out var targetDate))
        {
            Log.Debug("[Calendar] OnKeyDown early return: key {Key} not recognized for navigation", args.Key);
            return;
        }

        args.Handled = true;

        if (SelectionMode == CalendarSelectionMode.None)
        {
            Log.Debug("[Calendar] OnKeyDown: SelectionMode=None, setting DisplayDate to {TargetDate}", targetDate);
            DisplayDate = targetDate;
            return;
        }

        var ctrl = (args.Modifiers & ModifierKeys.Control) != 0;
        var shift = (args.Modifiers & ModifierKeys.Shift) != 0;
        Log.Debug("[Calendar] OnKeyDown: ctrl={Ctrl}, shift={Shift}, SelectionMode={SelectionMode}", ctrl, shift, SelectionMode);

        if (ctrl && SelectionMode == CalendarSelectionMode.MultipleRange)
        {
            Log.Debug("[Calendar] OnKeyDown: ctrl move active date without selection to {TargetDate}", targetDate);
            MoveActiveDateWithoutSelectionMutation(targetDate);
            return;
        }

        if (shift && SelectionMode is CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange)
        {
            var anchor = ResolveRangeAnchor(targetDate);
            Log.Debug("[Calendar] OnKeyDown: shift range selection, anchor={Anchor}, targetDate={TargetDate}", anchor, targetDate);
            ApplyRangeSelection(anchor, targetDate, keepExisting: SelectionMode == CalendarSelectionMode.MultipleRange);
            return;
        }

        Log.Debug("[Calendar] OnKeyDown: single date selection to {TargetDate}", targetDate);
        SelectSingleDate(targetDate);
    }

    private bool TryGetNavigatedDate(Keys key, out DateTime targetDate)
    {
        var anchor = (_lastActiveDate ?? SelectedDate ?? DisplayDate).Date;
        Log.Debug("[Calendar] TryGetNavigatedDate: key={Key}, anchor={Anchor}", key, anchor);
        switch (key)
        {
            case Keys.Left:
                targetDate = CoerceDateWithinRange(anchor.AddDays(-1));
                Log.Debug("[Calendar] TryGetNavigatedDate: Left -> {TargetDate}", targetDate);
                return true;
            case Keys.Right:
                targetDate = CoerceDateWithinRange(anchor.AddDays(1));
                Log.Debug("[Calendar] TryGetNavigatedDate: Right -> {TargetDate}", targetDate);
                return true;
            case Keys.Up:
                targetDate = CoerceDateWithinRange(anchor.AddDays(-7));
                Log.Debug("[Calendar] TryGetNavigatedDate: Up -> {TargetDate}", targetDate);
                return true;
            case Keys.Down:
                targetDate = CoerceDateWithinRange(anchor.AddDays(7));
                Log.Debug("[Calendar] TryGetNavigatedDate: Down -> {TargetDate}", targetDate);
                return true;
            case Keys.PageUp:
                targetDate = CoerceDateWithinRange(anchor.AddMonths(-1));
                Log.Debug("[Calendar] TryGetNavigatedDate: PageUp -> {TargetDate}", targetDate);
                return true;
            case Keys.PageDown:
                targetDate = CoerceDateWithinRange(anchor.AddMonths(1));
                Log.Debug("[Calendar] TryGetNavigatedDate: PageDown -> {TargetDate}", targetDate);
                return true;
            case Keys.Home:
                targetDate = CoerceDateWithinRange(new DateTime(DisplayDate.Year, DisplayDate.Month, 1));
                Log.Debug("[Calendar] TryGetNavigatedDate: Home -> {TargetDate}", targetDate);
                return true;
            case Keys.End:
                targetDate = CoerceDateWithinRange(new DateTime(DisplayDate.Year, DisplayDate.Month, DateTime.DaysInMonth(DisplayDate.Year, DisplayDate.Month)));
                Log.Debug("[Calendar] TryGetNavigatedDate: End -> {TargetDate}", targetDate);
                return true;
            default:
                targetDate = default;
                Log.Debug("[Calendar] TryGetNavigatedDate: key {Key} not handled", key);
                return false;
        }
    }

    private void MoveActiveDateWithoutSelectionMutation(DateTime date)
    {
        Log.Debug("[Calendar] MoveActiveDateWithoutSelectionMutation called with date={Date}", date);
        if (!IsDateSelectable(date))
        {
            Log.Debug("[Calendar] MoveActiveDateWithoutSelectionMutation early return: date not selectable");
            return;
        }

        _lastActiveDate = date.Date;
        if (!_rangeAnchorDate.HasValue)
        {
            _rangeAnchorDate = _lastActiveDate;
            Log.Debug("[Calendar] MoveActiveDateWithoutSelectionMutation: set range anchor to {Anchor}", _rangeAnchorDate);
        }

        if (DisplayDate.Year != date.Year || DisplayDate.Month != date.Month)
        {
            Log.Debug("[Calendar] MoveActiveDateWithoutSelectionMutation: changing DisplayDate to {Date}", date);
            DisplayDate = date;
            return;
        }

        Log.Debug("[Calendar] MoveActiveDateWithoutSelectionMutation: requesting refresh");
        RequestCalendarRefresh();
    }

    private void SelectSingleDate(DateTime date)
    {
        Log.Debug("[Calendar] SelectSingleDate called with date={Date}", date);
        var normalized = CoerceDateWithinRange(date.Date);
        if (SelectionMode == CalendarSelectionMode.None)
        {
            Log.Debug("[Calendar] SelectSingleDate: SelectionMode=None, clearing selection");
            ApplySelectionChange([], null, null);
            return;
        }

        Log.Debug("[Calendar] SelectSingleDate: applying selection for normalized date={Normalized}", normalized);
        ApplySelectionChange([new CalendarDateRange(normalized, normalized)], normalized, normalized);
    }

    private void ApplyRangeSelection(DateTime anchorDate, DateTime targetDate, bool keepExisting)
    {
        Log.Debug("[Calendar] ApplyRangeSelection called with anchor={Anchor}, target={Target}, keepExisting={KeepExisting}", anchorDate, targetDate, keepExisting);
        var normalizedAnchor = CoerceDateWithinRange(anchorDate.Date);
        var normalizedTarget = CoerceDateWithinRange(targetDate.Date);
        var range = new CalendarDateRange(normalizedAnchor, normalizedTarget);
        Log.Debug("[Calendar] ApplyRangeSelection: normalized anchor={NormalizedAnchor}, target={NormalizedTarget}, range={Range}", normalizedAnchor, normalizedTarget, range);

        List<CalendarDateRange> nextRanges;
        if (!keepExisting || SelectionMode == CalendarSelectionMode.SingleRange)
        {
            Log.Debug("[Calendar] ApplyRangeSelection: not keeping existing, using new range");
            nextRanges = [range];
        }
        else
        {
            Log.Debug("[Calendar] ApplyRangeSelection: keeping existing, adding and merging range");
            nextRanges = new List<CalendarDateRange>(_selectedRanges);
            AddRangeAndMerge(nextRanges, range);
        }

        ApplySelectionChange(nextRanges, normalizedTarget, normalizedAnchor);
    }

    private void ToggleDateSelection(DateTime date)
    {
        Log.Debug("[Calendar] ToggleDateSelection called with date={Date}", date);
        var normalized = CoerceDateWithinRange(date.Date);
        var nextRanges = new List<CalendarDateRange>(_selectedRanges);
        Log.Debug("[Calendar] ToggleDateSelection: current range count={Count}", nextRanges.Count);

        var removed = TryRemoveDateFromRanges(nextRanges, normalized);
        if (!removed)
        {
            Log.Debug("[Calendar] ToggleDateSelection: date not in ranges, adding range");
            AddRangeAndMerge(nextRanges, new CalendarDateRange(normalized, normalized));
        }
        else
        {
            Log.Debug("[Calendar] ToggleDateSelection: date was in ranges, removed");
        }

        DateTime? active = nextRanges.Count > 0 ? normalized : null;
        DateTime? anchor = nextRanges.Count > 0 ? normalized : null;
        ApplySelectionChange(nextRanges, active, anchor);
    }

    private DateTime ResolveRangeAnchor(DateTime fallback)
    {
        Log.Debug("[Calendar] ResolveRangeAnchor called with fallback={Fallback}", fallback);
        if (_rangeAnchorDate.HasValue)
        {
            Log.Debug("[Calendar] ResolveRangeAnchor: returning _rangeAnchorDate={Anchor}", _rangeAnchorDate.Value.Date);
            return _rangeAnchorDate.Value.Date;
        }

        if (_lastActiveDate.HasValue)
        {
            Log.Debug("[Calendar] ResolveRangeAnchor: returning _lastActiveDate={LastActive}", _lastActiveDate.Value.Date);
            return _lastActiveDate.Value.Date;
        }

        if (SelectedDate.HasValue)
        {
            Log.Debug("[Calendar] ResolveRangeAnchor: returning SelectedDate={SelectedDate}", SelectedDate.Value.Date);
            return SelectedDate.Value.Date;
        }

        Log.Debug("[Calendar] ResolveRangeAnchor: returning fallback={Fallback}", fallback.Date);
        return fallback.Date;
    }

    private void ApplySelectionChange(List<CalendarDateRange> nextRanges, DateTime? activeDate, DateTime? anchorDate)
    {
        Log.Debug("[Calendar] ApplySelectionChange called with {RangeCount} ranges, activeDate={ActiveDate}, anchorDate={AnchorDate}", nextRanges.Count, activeDate, anchorDate);
        NormalizeAndMergeRanges(nextRanges);

        var previousSelectedDate = SelectedDate;
        var previousSelectedDates = new List<DateTime>(_selectedDates);
        Log.Debug("[Calendar] ApplySelectionChange: previousSelectedDate={PreviousSelectedDate}, previousSelectedDates count={Count}", previousSelectedDate, previousSelectedDates.Count);

        Log.Debug("[Calendar] ApplySelectionChange: clearing _selectedRanges (count={Count}) and adding {NextCount} new ranges", _selectedRanges.Count, nextRanges.Count);
        _selectedRanges.Clear();
        _selectedRanges.AddRange(nextRanges);

        RebuildSelectedDateCaches();

        if (activeDate.HasValue)
        {
            var normalizedActive = CoerceDateWithinRange(activeDate.Value.Date);
            _lastActiveDate = _selectedDateLookup.Contains(normalizedActive)
                ? normalizedActive
                : _selectedDates.Count > 0
                    ? _selectedDates[^1]
                    : null;
            Log.Debug("[Calendar] ApplySelectionChange: set _lastActiveDate to {LastActiveDate}", _lastActiveDate);
        }
        else
        {
            _lastActiveDate = _selectedDates.Count > 0 ? _selectedDates[^1] : null;
            Log.Debug("[Calendar] ApplySelectionChange: no activeDate, set _lastActiveDate to {LastActiveDate}", _lastActiveDate);
        }

        if (anchorDate.HasValue)
        {
            var normalizedAnchor = CoerceDateWithinRange(anchorDate.Value.Date);
            _rangeAnchorDate = _selectedDateLookup.Contains(normalizedAnchor)
                ? normalizedAnchor
                : _lastActiveDate;
            Log.Debug("[Calendar] ApplySelectionChange: set _rangeAnchorDate to {RangeAnchorDate}", _rangeAnchorDate);
        }
        else
        {
            _rangeAnchorDate = _lastActiveDate;
            Log.Debug("[Calendar] ApplySelectionChange: no anchorDate, set _rangeAnchorDate to {RangeAnchorDate}", _rangeAnchorDate);
        }

        var projectedSelectedDate = ProjectSelectedDateFromSelection();
        Log.Debug("[Calendar] ApplySelectionChange: projectedSelectedDate={ProjectedSelectedDate}", projectedSelectedDate);

        if (projectedSelectedDate.HasValue &&
            (DisplayDate.Year != projectedSelectedDate.Value.Year || DisplayDate.Month != projectedSelectedDate.Value.Month))
        {
            Log.Debug("[Calendar] ApplySelectionChange: projected date differs in month/year, updating DisplayDate to {DisplayDate}", projectedSelectedDate.Value);
            DisplayDate = projectedSelectedDate.Value;
        }

        if (previousSelectedDate != projectedSelectedDate)
        {
            Log.Debug("[Calendar] ApplySelectionChange: previousSelectedDate != projectedSelectedDate, updating SelectedDate");
            _isSynchronizingSelectedDate = true;
            try
            {
                SelectedDate = projectedSelectedDate;
            }
            finally
            {
                _isSynchronizingSelectedDate = false;
            }
        }

        RequestCalendarRefresh();

        if (!AreDateListsEqual(previousSelectedDates, _selectedDates))
        {
            var removedDates = BuildSelectionDelta(previousSelectedDates, _selectedDates);
            var addedDates = BuildSelectionDelta(_selectedDates, previousSelectedDates);
            Log.Information("[Calendar] ApplySelectionChange: raising SelectedDatesChanged, removed={RemovedCount}, added={AddedCount}", removedDates.Length, addedDates.Length);
            RaiseRoutedEvent(
                SelectedDatesChangedEvent,
                new SelectionChangedEventArgs(SelectedDatesChangedEvent, removedDates, addedDates));
        }

        if (previousSelectedDate != projectedSelectedDate)
        {
            var removedItems = previousSelectedDate.HasValue
                ? new object[] { previousSelectedDate.Value }
                : Array.Empty<object>();
            var addedItems = projectedSelectedDate.HasValue
                ? new object[] { projectedSelectedDate.Value }
                : Array.Empty<object>();
            Log.Information("[Calendar] ApplySelectionChange: raising SelectedDateChanged, removed={RemovedCount}, added={AddedCount}", removedItems.Length, addedItems.Length);
            RaiseRoutedEvent(
                SelectedDateChangedEvent,
                new SelectionChangedEventArgs(SelectedDateChangedEvent, removedItems, addedItems));
        }
    }

    private DateTime? ProjectSelectedDateFromSelection()
    {
        Log.Debug("[Calendar] ProjectSelectedDateFromSelection called, SelectionMode={SelectionMode}, _selectedDates count={Count}", SelectionMode, _selectedDates.Count);
        if (SelectionMode == CalendarSelectionMode.None || _selectedDates.Count == 0)
        {
            Log.Debug("[Calendar] ProjectSelectedDateFromSelection: returning null (None mode or no selected dates)");
            return null;
        }

        if (_lastActiveDate.HasValue && _selectedDateLookup.Contains(_lastActiveDate.Value.Date))
        {
            Log.Debug("[Calendar] ProjectSelectedDateFromSelection: returning _lastActiveDate={LastActiveDate}", _lastActiveDate.Value.Date);
            return _lastActiveDate.Value.Date;
        }

        Log.Debug("[Calendar] ProjectSelectedDateFromSelection: returning last selected date={LastDate}", _selectedDates[^1]);
        return _selectedDates[^1];
    }

    private void RequestCalendarRefresh()
    {
        Log.Debug("[Calendar] RequestCalendarRefresh called, _hasPendingCalendarRefresh={HasPending}, _hasCompletedInitialCalendarRefresh={HasCompleted}", _hasPendingCalendarRefresh, _hasCompletedInitialCalendarRefresh);
        _hasPendingCalendarRefresh = true;
        if (_hasCompletedInitialCalendarRefresh)
        {
            Log.Debug("[Calendar] RequestCalendarRefresh: completed initial refresh, calling UpdateCalendarView");
            UpdateCalendarView();
            return;
        }

        Log.Debug("[Calendar] RequestCalendarRefresh: queuing initial refresh");
        QueueInitialCalendarRefreshIfNeeded();
    }

    private void EnsureCalendarViewCurrent()
    {
        Log.Debug("[Calendar] EnsureCalendarViewCurrent called, _hasPendingCalendarRefresh={HasPending}", _hasPendingCalendarRefresh);
        if (_hasPendingCalendarRefresh)
        {
            Log.Debug("[Calendar] EnsureCalendarViewCurrent: pending refresh found, calling UpdateCalendarView");
            UpdateCalendarView();
        }
    }

    private void UpdateCalendarView()
    {
        Log.Information("[Calendar] UpdateCalendarView called, refresh count will become {NextCount}", _calendarViewRefreshCount + 1);
        _hasPendingCalendarRefresh = false;
        _hasCompletedInitialCalendarRefresh = true;
        _calendarViewRefreshCount++;
        if (!_manualRenderDiagnosticsLogged && _calendarViewRefreshCount == 1)
        {
            _pendingManualRenderDiagnostics = true;
            Log.Debug("[Calendar] UpdateCalendarView: first refresh, enabling manual diagnostics");
        }

        var displayMonth = NormalizeToMonthStart(DisplayDate);
        Log.Debug("[Calendar] UpdateCalendarView: displayMonth={DisplayMonth}", displayMonth);

        var monthLabelTextChangeCount = 0;
        var weekDayLabelTextChangeCount = 0;
        var dayButtonTextChangeCount = 0;
        var dayButtonEnabledChangeCount = 0;
        var dayButtonBackgroundChangeCount = 0;
        var dayButtonForegroundChangeCount = 0;
        var dayButtonBorderBrushChangeCount = 0;
        var navigationEnabledChangeCount = 0;

        if (SetLabelTextIfChanged(_monthLabel, displayMonth.ToString("Y", CultureInfo.CurrentCulture)))
        {
            monthLabelTextChangeCount++;
        }

        var shortestDayNames = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames;
        for (var i = 0; i < _weekDayLabels.Length; i++)
        {
            var index = (((int)FirstDayOfWeek + i) % 7 + 7) % 7;
            if (SetLabelTextIfChanged(_weekDayLabels[i], shortestDayNames[index]))
            {
                weekDayLabelTextChangeCount++;
            }
        }

        var offsetFromFirstDay = ((int)displayMonth.DayOfWeek - (int)FirstDayOfWeek + 7) % 7;
        var firstVisibleDate = displayMonth.AddDays(-offsetFromFirstDay);
        var today = DateTime.Today;
        Log.Debug("[Calendar] UpdateCalendarView: firstVisibleDate={FirstVisibleDate}, today={Today}", firstVisibleDate, today);

        for (var i = 0; i < _dayButtons.Length; i++)
        {
            var date = firstVisibleDate.AddDays(i).Date;
            _dayButtonDates[i] = date;

            var button = _dayButtons[i];
            if (SetButtonTextIfChanged(button, date.Day.ToString(CultureInfo.InvariantCulture)))
            {
                dayButtonTextChangeCount++;
            }

            var inDisplayMonth = date.Month == displayMonth.Month && date.Year == displayMonth.Year;
            var isPrimarySelected = _lastActiveDate.HasValue && _lastActiveDate.Value.Date == date;
            var isSelectedInRange = _selectedDateLookup.Contains(date);
            var isToday = date == today;
            var isEnabled = IsDateSelectable(date);

            if (SetButtonEnabledIfChanged(button, isEnabled))
            {
                dayButtonEnabledChangeCount++;
            }

            if (SetButtonBackgroundIfChanged(button, ResolveDayButtonBackground(inDisplayMonth, isSelectedInRange, isPrimarySelected, isToday)))
            {
                dayButtonBackgroundChangeCount++;
            }

            if (SetButtonForegroundIfChanged(button, ResolveDayButtonForeground(inDisplayMonth, isEnabled, isSelectedInRange, isPrimarySelected)))
            {
                dayButtonForegroundChangeCount++;
            }

            if (SetButtonBorderBrushIfChanged(button, ResolveDayButtonBorderBrush(isSelectedInRange, isPrimarySelected, isToday)))
            {
                dayButtonBorderBrushChangeCount++;
            }
        }

        if (SetButtonEnabledIfChanged(_previousMonthButton, CanDisplayMonth(displayMonth.AddMonths(-1))))
        {
            navigationEnabledChangeCount++;
        }

        if (SetButtonEnabledIfChanged(_nextMonthButton, CanDisplayMonth(displayMonth.AddMonths(1))))
        {
            navigationEnabledChangeCount++;
        }

        _lastRefreshDiagnostics = new CalendarRefreshDiagnostics(
            dayButtonTextChangeCount,
            dayButtonEnabledChangeCount,
            dayButtonBackgroundChangeCount,
            dayButtonForegroundChangeCount,
            dayButtonBorderBrushChangeCount,
            weekDayLabelTextChangeCount,
            monthLabelTextChangeCount,
            navigationEnabledChangeCount);
        _totalRefreshDiagnostics = _totalRefreshDiagnostics.Add(_lastRefreshDiagnostics);
        Log.Information("[Calendar] UpdateCalendarView completed: refresh #{RefreshCount}, dayButtonTextChanges={DayText}, dayButtonEnabledChanges={DayEnabled}, dayButtonBackgroundChanges={DayBg}, dayButtonForegroundChanges={DayFg}, dayButtonBorderBrushChanges={DayBorder}, weekDayLabelChanges={WeekDay}, monthLabelChanges={Month}, navButtonChanges={Nav}", _calendarViewRefreshCount, dayButtonTextChangeCount, dayButtonEnabledChangeCount, dayButtonBackgroundChangeCount, dayButtonForegroundChangeCount, dayButtonBorderBrushChangeCount, weekDayLabelTextChangeCount, monthLabelTextChangeCount, navigationEnabledChangeCount);
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[Calendar] OnVisualParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnVisualParentChanged(oldParent, newParent);

        if (newParent != null)
        {
            Log.Debug("[Calendar] OnVisualParentChanged: newParent is not null, queuing initial refresh if needed");
            QueueInitialCalendarRefreshIfNeeded();
        }
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[Calendar] OnLogicalParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnLogicalParentChanged(oldParent, newParent);

        if (VisualParent == null && newParent != null)
        {
            Log.Debug("[Calendar] OnLogicalParentChanged: VisualParent is null and newParent is not null, queuing initial refresh if needed");
            QueueInitialCalendarRefreshIfNeeded();
        }
    }

    private void QueueInitialCalendarRefreshIfNeeded()
    {
        Log.Debug("[Calendar] QueueInitialCalendarRefreshIfNeeded called, hasCompletedInitial={HasCompleted}, hasPending={HasPending}, hasDeferred={HasDeferred}", _hasCompletedInitialCalendarRefresh, _hasPendingCalendarRefresh, _hasDeferredInitialCalendarRefreshQueued);
        if (_hasCompletedInitialCalendarRefresh ||
            !_hasPendingCalendarRefresh ||
            _hasDeferredInitialCalendarRefreshQueued)
        {
            Log.Debug("[Calendar] QueueInitialCalendarRefreshIfNeeded: early return due to state");
            return;
        }

        _hasDeferredInitialCalendarRefreshQueued = true;
        Log.Debug("[Calendar] QueueInitialCalendarRefreshIfNeeded: enqueueing deferred callback");
        Dispatcher.EnqueueDeferred(() =>
        {
            Log.Debug("[Calendar] QueueInitialCalendarRefreshIfNeeded deferred callback executing");
            _hasDeferredInitialCalendarRefreshQueued = false;
            if (_hasPendingCalendarRefresh && !_hasCompletedInitialCalendarRefresh)
            {
                Log.Debug("[Calendar] QueueInitialCalendarRefreshIfNeeded deferred callback: calling UpdateCalendarView");
                UpdateCalendarView();
            }
        });
    }

    private static bool SetLabelTextIfChanged(TextBlock label, string text)
    {
        if (string.Equals(label.Text, text, StringComparison.Ordinal))
        {
            return false;
        }

        label.Text = text;
        return true;
    }

    private static bool SetButtonTextIfChanged(Button button, string text)
    {
        if (button is CalendarDayButton calendarDayButton)
        {
            if (string.Equals(calendarDayButton.DayText, text, StringComparison.Ordinal))
            {
                return false;
            }

            calendarDayButton.DayText = text;
            return true;
        }

        if (string.Equals(Label.ExtractAutomationText(button.Content), text, StringComparison.Ordinal))
        {
            return false;
        }

        button.Content = text;
        return true;
    }

    private static bool SetButtonEnabledIfChanged(Button button, bool isEnabled)
    {
        if (button.IsEnabled == isEnabled)
        {
            return false;
        }

        button.IsEnabled = isEnabled;
        return true;
    }

    protected override bool ShouldAutoDrawVisualChildren => false;

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Calendar] OnRender called");
        base.OnRender(spriteBatch);

        if (ContentElement is not UIElement content)
        {
            Log.Debug("[Calendar] OnRender early return: ContentElement is not UIElement");
            return;
        }

        if (!_pendingManualRenderDiagnostics)
        {
            Log.Debug("[Calendar] OnRender: drawing content without diagnostics");
            content.Draw(spriteBatch);
            return;
        }

        Log.Debug("[Calendar] OnRender: drawing with manual diagnostics");
        Button.ResetTimingForTests();
        UiTextRenderer.ResetTimingForTests();
        TextLayout.ResetMetricsForTests();

        var beforeDayButtonDrawCalls = SumDrawCalls(_dayButtons);
        var beforeWeekDayLabelDrawCalls = SumDrawCalls(_weekDayLabels);
        var beforeMonthLabelDrawCalls = _monthLabel.DrawCallCount;
        var beforePreviousButtonDrawCalls = _previousMonthButton.DrawCallCount;
        var beforeNextButtonDrawCalls = _nextMonthButton.DrawCallCount;

        content.Draw(spriteBatch);

        var buttonTiming = Button.GetTimingSnapshotForTests();
        var fontTiming = UiTextRenderer.GetTimingSnapshotForTests();
        var textLayoutMetrics = TextLayout.GetMetricsSnapshot();
        var dayButtonDrawCalls = SumDrawCalls(_dayButtons) - beforeDayButtonDrawCalls;
        var weekDayLabelDrawCalls = SumDrawCalls(_weekDayLabels) - beforeWeekDayLabelDrawCalls;
        var monthLabelDrawCalls = _monthLabel.DrawCallCount - beforeMonthLabelDrawCalls;
        var previousButtonDrawCalls = _previousMonthButton.DrawCallCount - beforePreviousButtonDrawCalls;
        var nextButtonDrawCalls = _nextMonthButton.DrawCallCount - beforeNextButtonDrawCalls;
        var nonEmptyDayButtonCount = 0;
        for (var i = 0; i < _dayButtons.Length; i++)
        {
            if (_dayButtons[i] is CalendarDayButton calendarDayButton)
            {
                if (!string.IsNullOrEmpty(calendarDayButton.DayText))
                {
                    nonEmptyDayButtonCount++;
                }

                continue;
            }

            if (!string.IsNullOrEmpty(Label.ExtractAutomationText(_dayButtons[i].Content)))
            {
                nonEmptyDayButtonCount++;
            }
        }

        Log.Information("[Calendar] OnRender diagnostics: refreshCount={RefreshCount}, nonEmptyDayButtons={NonEmpty}, dayButtonDrawCalls={DayCalls}, weekDayLabelDrawCalls={WeekDayCalls}, monthLabelDrawCalls={MonthCalls}, navButtonDrawCalls={NavCalls}",
            _calendarViewRefreshCount, nonEmptyDayButtonCount, dayButtonDrawCalls, weekDayLabelDrawCalls, monthLabelDrawCalls, previousButtonDrawCalls + nextButtonDrawCalls);

        _pendingManualRenderDiagnostics = false;
        _manualRenderDiagnosticsLogged = true;
    }

    private static int SumDrawCalls<TElement>(IReadOnlyList<TElement> elements)
        where TElement : UIElement
    {
        var total = 0;
        for (var i = 0; i < elements.Count; i++)
        {
            total += elements[i].DrawCallCount;
        }

        return total;
    }

    private static bool SetButtonBackgroundIfChanged(Button button, Color background)
    {
        if (button.Background == background)
        {
            return false;
        }

        button.Background = background;
        return true;
    }

    private static bool SetButtonForegroundIfChanged(Button button, Color foreground)
    {
        if (button.Foreground == foreground)
        {
            return false;
        }

        button.Foreground = foreground;
        return true;
    }

    private static bool SetButtonBorderBrushIfChanged(Button button, Color borderBrush)
    {
        if (button.BorderBrush == borderBrush)
        {
            return false;
        }

        button.BorderBrush = borderBrush;
        return true;
    }

    internal CalendarDiagnosticsSnapshot GetDiagnosticsSnapshotForTests()
    {
        Log.Debug("[Calendar] GetDiagnosticsSnapshotForTests called");
        return new CalendarDiagnosticsSnapshot(
            _calendarViewRefreshCount,
            _lastRefreshDiagnostics,
            _totalRefreshDiagnostics);
    }

    internal void ResetDiagnosticsForTests()
    {
        Log.Debug("[Calendar] ResetDiagnosticsForTests called");
        _lastRefreshDiagnostics = default;
        _totalRefreshDiagnostics = default;
    }

    private static Color ResolveDayButtonBackground(bool inDisplayMonth, bool isSelectedInRange, bool isPrimarySelected, bool isToday)
    {
        if (isPrimarySelected)
        {
            return new Color(64, 100, 146);
        }

        if (isSelectedInRange)
        {
            return inDisplayMonth
                ? new Color(50, 72, 98)
                : new Color(42, 60, 82);
        }

        if (isToday)
        {
            return inDisplayMonth
                ? new Color(56, 56, 68)
                : new Color(44, 44, 56);
        }

        return inDisplayMonth
            ? new Color(38, 38, 38)
            : new Color(28, 28, 28);
    }

    private static Color ResolveDayButtonForeground(bool inDisplayMonth, bool isEnabled, bool isSelectedInRange, bool isPrimarySelected)
    {
        if (!isEnabled)
        {
            return new Color(96, 96, 96);
        }

        if (isPrimarySelected)
        {
            return Color.White;
        }

        if (isSelectedInRange)
        {
            return new Color(228, 238, 248);
        }

        return inDisplayMonth
            ? new Color(236, 236, 236)
            : new Color(150, 150, 150);
    }

    private static Color ResolveDayButtonBorderBrush(bool isSelectedInRange, bool isPrimarySelected, bool isToday)
    {
        if (isPrimarySelected)
        {
            return new Color(160, 205, 255);
        }

        if (isSelectedInRange)
        {
            return new Color(120, 155, 196);
        }

        if (isToday)
        {
            return new Color(122, 122, 140);
        }

        return new Color(78, 78, 78);
    }

    private bool CanDisplayMonth(DateTime monthStart)
    {
        var normalizedMonthStart = NormalizeToMonthStart(monthStart);
        var normalizedMonthEnd = normalizedMonthStart.AddMonths(1).AddDays(-1);
        Log.Debug("[Calendar] CanDisplayMonth: monthStart={MonthStart}, normalizedStart={NormalizedStart}, normalizedEnd={NormalizedEnd}, DisplayDateStart={Start}, DisplayDateEnd={End}",
            monthStart, normalizedMonthStart, normalizedMonthEnd, DisplayDateStart, DisplayDateEnd);

        if (DisplayDateStart.HasValue && normalizedMonthEnd < DisplayDateStart.Value.Date)
        {
            Log.Debug("[Calendar] CanDisplayMonth: returning false (normalizedMonthEnd < DisplayDateStart)");
            return false;
        }

        if (DisplayDateEnd.HasValue && normalizedMonthStart > DisplayDateEnd.Value.Date)
        {
            Log.Debug("[Calendar] CanDisplayMonth: returning false (normalizedMonthStart > DisplayDateEnd)");
            return false;
        }

        Log.Debug("[Calendar] CanDisplayMonth: returning true");
        return true;
    }

    private bool IsDateSelectable(DateTime date)
    {
        var normalized = date.Date;
        if (DisplayDateStart.HasValue && normalized < DisplayDateStart.Value.Date)
        {
            Log.Debug("[Calendar] IsDateSelectable: date {Date} before DisplayDateStart {Start}, returning false", date, DisplayDateStart);
            return false;
        }

        if (DisplayDateEnd.HasValue && normalized > DisplayDateEnd.Value.Date)
        {
            Log.Debug("[Calendar] IsDateSelectable: date {Date} after DisplayDateEnd {End}, returning false", date, DisplayDateEnd);
            return false;
        }

        return true;
    }

    private DateTime CoerceDateWithinRange(DateTime date)
    {
        var normalized = date.Date;
        if (DisplayDateStart.HasValue && normalized < DisplayDateStart.Value.Date)
        {
            normalized = DisplayDateStart.Value.Date;
        }

        if (DisplayDateEnd.HasValue && normalized > DisplayDateEnd.Value.Date)
        {
            normalized = DisplayDateEnd.Value.Date;
        }

        return normalized;
    }

    private DateTime ClampDateInsideDisplayBounds(DateTime date)
    {
        if (!DisplayDateStart.HasValue && !DisplayDateEnd.HasValue)
        {
            return date.Date;
        }

        return CoerceDateWithinRange(date.Date);
    }

    private List<CalendarDateRange> ClampRangesToDisplayBounds(IEnumerable<CalendarDateRange> ranges)
    {
        var minDate = DisplayDateStart?.Date;
        var maxDate = DisplayDateEnd?.Date;
        Log.Debug("[Calendar] ClampRangesToDisplayBounds called with minDate={MinDate}, maxDate={MaxDate}", minDate, maxDate);
        var clamped = new List<CalendarDateRange>();

        foreach (var range in ranges)
        {
            var nextStart = range.Start;
            var nextEnd = range.End;

            if (minDate.HasValue && nextEnd < minDate.Value)
            {
                continue;
            }

            if (maxDate.HasValue && nextStart > maxDate.Value)
            {
                continue;
            }

            if (minDate.HasValue && nextStart < minDate.Value)
            {
                nextStart = minDate.Value;
            }

            if (maxDate.HasValue && nextEnd > maxDate.Value)
            {
                nextEnd = maxDate.Value;
            }

            if (nextStart <= nextEnd)
            {
                clamped.Add(new CalendarDateRange(nextStart, nextEnd));
            }
        }

        NormalizeAndMergeRanges(clamped);
        Log.Debug("[Calendar] ClampRangesToDisplayBounds: result has {Count} ranges", clamped.Count);
        return clamped;
    }

    private List<CalendarDateRange> BuildRangesFromDates(IEnumerable<DateTime> dates)
    {
        Log.Debug("[Calendar] BuildRangesFromDates called");
        var normalizedDates = new List<DateTime>();
        foreach (var date in dates)
        {
            var coerced = CoerceDateWithinRange(date.Date);
            if (IsDateSelectable(coerced))
            {
                normalizedDates.Add(coerced);
            }
        }

        Log.Debug("[Calendar] BuildRangesFromDates: {Count} selectable dates after coercion", normalizedDates.Count);

        if (normalizedDates.Count == 0)
        {
            Log.Debug("[Calendar] BuildRangesFromDates: returning empty list");
            return [];
        }

        normalizedDates.Sort();

        var uniqueDates = new List<DateTime>(normalizedDates.Count);
        DateTime? last = null;
        foreach (var normalizedDate in normalizedDates)
        {
            if (!last.HasValue || normalizedDate != last.Value)
            {
                uniqueDates.Add(normalizedDate);
                last = normalizedDate;
            }
        }

        Log.Debug("[Calendar] BuildRangesFromDates: {Count} unique dates", uniqueDates.Count);

        var ranges = new List<CalendarDateRange>();
        var rangeStart = uniqueDates[0];
        var rangeEnd = uniqueDates[0];
        for (var i = 1; i < uniqueDates.Count; i++)
        {
            var next = uniqueDates[i];
            if (next == rangeEnd.AddDays(1))
            {
                rangeEnd = next;
                continue;
            }

            ranges.Add(new CalendarDateRange(rangeStart, rangeEnd));
            rangeStart = next;
            rangeEnd = next;
        }

        ranges.Add(new CalendarDateRange(rangeStart, rangeEnd));
        NormalizeAndMergeRanges(ranges);
        Log.Debug("[Calendar] BuildRangesFromDates: returning {Count} ranges", ranges.Count);
        return ranges;
    }

    private static DateTime? ProjectSingleDateFromRanges(IReadOnlyList<CalendarDateRange> ranges)
    {
        if (ranges.Count == 0)
        {
            return null;
        }

        return ranges[^1].End;
    }

    private void RebuildSelectedDateCaches()
    {
        Log.Debug("[Calendar] RebuildSelectedDateCaches called, clearing and rebuilding from {RangeCount} ranges", _selectedRanges.Count);
        _selectedDates.Clear();
        _selectedDateLookup.Clear();

        foreach (var range in _selectedRanges)
        {
            var cursor = range.Start;
            while (cursor <= range.End)
            {
                if (_selectedDateLookup.Add(cursor))
                {
                    _selectedDates.Add(cursor);
                }

                cursor = cursor.AddDays(1);
            }
        }

        Log.Debug("[Calendar] RebuildSelectedDateCaches: rebuilt {DateCount} dates in lookup", _selectedDates.Count);
    }

    private static void NormalizeAndMergeRanges(List<CalendarDateRange> ranges)
    {
        if (ranges.Count <= 1)
        {
            return;
        }

        ranges.Sort(static (left, right) => left.Start.CompareTo(right.Start));

        var merged = new List<CalendarDateRange>(ranges.Count)
        {
            ranges[0]
        };

        for (var i = 1; i < ranges.Count; i++)
        {
            var current = ranges[i];
            var previous = merged[^1];
            if (current.Start <= previous.End.AddDays(1))
            {
                var mergedEnd = current.End > previous.End ? current.End : previous.End;
                merged[^1] = new CalendarDateRange(previous.Start, mergedEnd);
            }
            else
            {
                merged.Add(current);
            }
        }

        ranges.Clear();
        ranges.AddRange(merged);
    }

    private static void AddRangeAndMerge(List<CalendarDateRange> ranges, CalendarDateRange range)
    {
        ranges.Add(range);
        NormalizeAndMergeRanges(ranges);
    }

    private static bool TryRemoveDateFromRanges(List<CalendarDateRange> ranges, DateTime date)
    {
        var normalized = date.Date;
        for (var i = 0; i < ranges.Count; i++)
        {
            var range = ranges[i];
            if (!range.Contains(normalized))
            {
                continue;
            }

            ranges.RemoveAt(i);
            if (range.Start < normalized)
            {
                ranges.Insert(i, new CalendarDateRange(range.Start, normalized.AddDays(-1)));
                i++;
            }

            if (range.End > normalized)
            {
                ranges.Insert(i, new CalendarDateRange(normalized.AddDays(1), range.End));
            }

            NormalizeAndMergeRanges(ranges);
            return true;
        }

        return false;
    }

    private static bool AreDateListsEqual(IReadOnlyList<DateTime> left, IReadOnlyList<DateTime> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (left[i] != right[i])
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreRangesEqual(IReadOnlyList<CalendarDateRange> left, IReadOnlyList<CalendarDateRange> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (left[i].Start != right[i].Start || left[i].End != right[i].End)
            {
                return false;
            }
        }

        return true;
    }

    private static object[] BuildSelectionDelta(IReadOnlyList<DateTime> left, IReadOnlyList<DateTime> right)
    {
        var rightLookup = new HashSet<DateTime>(right);
        var delta = new List<object>();
        foreach (var date in left)
        {
            if (!rightLookup.Contains(date))
            {
                delta.Add(date);
            }
        }

        return delta.ToArray();
    }

    private DateTime CoerceDisplayDateToRange(DateTime date)
    {
        var normalized = NormalizeToMonthStart(date);
        if (DisplayDateStart.HasValue)
        {
            var monthStart = NormalizeToMonthStart(DisplayDateStart.Value);
            if (normalized < monthStart)
            {
                normalized = monthStart;
            }
        }

        if (DisplayDateEnd.HasValue)
        {
            var monthStart = NormalizeToMonthStart(DisplayDateEnd.Value);
            if (normalized > monthStart)
            {
                normalized = monthStart;
            }
        }

        return normalized;
    }

    private static DateTime NormalizeToMonthStart(DateTime date)
    {
        var normalized = date.Date;
        return new DateTime(normalized.Year, normalized.Month, 1);
    }
}

internal readonly record struct CalendarDiagnosticsSnapshot(
    int RefreshCount,
    CalendarRefreshDiagnostics LastRefresh,
    CalendarRefreshDiagnostics Total)
{
    public static readonly CalendarDiagnosticsSnapshot Empty = new(0, default, default);
}

internal readonly record struct CalendarRefreshDiagnostics(
    int DayButtonTextChangeCount,
    int DayButtonEnabledChangeCount,
    int DayButtonBackgroundChangeCount,
    int DayButtonForegroundChangeCount,
    int DayButtonBorderBrushChangeCount,
    int WeekDayLabelTextChangeCount,
    int MonthLabelTextChangeCount,
    int NavigationEnabledChangeCount)
{
    public CalendarRefreshDiagnostics Add(CalendarRefreshDiagnostics other)
    {
        return new CalendarRefreshDiagnostics(
            DayButtonTextChangeCount + other.DayButtonTextChangeCount,
            DayButtonEnabledChangeCount + other.DayButtonEnabledChangeCount,
            DayButtonBackgroundChangeCount + other.DayButtonBackgroundChangeCount,
            DayButtonForegroundChangeCount + other.DayButtonForegroundChangeCount,
            DayButtonBorderBrushChangeCount + other.DayButtonBorderBrushChangeCount,
            WeekDayLabelTextChangeCount + other.WeekDayLabelTextChangeCount,
            MonthLabelTextChangeCount + other.MonthLabelTextChangeCount,
            NavigationEnabledChangeCount + other.NavigationEnabledChangeCount);
    }
}
