# Files Not Yet Using Serilog Logger

The following files do not yet use `InkkSlinger.Logging.Logger` for diagnostics logging.

# Already Logged

- [UI/Logging/Logger.cs](UI/Logging/Logger.cs) — Logger class itself

## Animation

- [UI/Animation/Core/AnimationManager.cs](UI/Animation/Core/AnimationManager.cs)
- [UI/Animation/Core/AnimationPropertyPathResolver.cs](UI/Animation/Core/AnimationPropertyPathResolver.cs)
- [UI/Animation/Easing/Easing.cs](UI/Animation/Easing/Easing.cs)
- [UI/Animation/KeyFrames/KeyFrames.cs](UI/Animation/KeyFrames/KeyFrames.cs)
- [UI/Animation/KeyFrames/KeyFrameTiming.cs](UI/Animation/KeyFrames/KeyFrameTiming.cs)
- [UI/Animation/KeyFrames/KeySpline.cs](UI/Animation/KeyFrames/KeySpline.cs)
- [UI/Animation/KeyFrames/ObjectKeyFrames.cs](UI/Animation/KeyFrames/ObjectKeyFrames.cs)
- [UI/Animation/Timelines/AnimationTimeline.cs](UI/Animation/Timelines/AnimationTimeline.cs)
- [UI/Animation/Timelines/Storyboard.cs](UI/Animation/Timelines/Storyboard.cs)
- [UI/Animation/Timelines/Timeline.cs](UI/Animation/Timelines/Timeline.cs)
- [UI/Animation/Types/AnimationPrimitives.cs](UI/Animation/Types/AnimationPrimitives.cs)
- [UI/Animation/Types/Int32Animations.cs](UI/Animation/Types/Int32Animations.cs)
- [UI/Animation/Types/PointThicknessAnimations.cs](UI/Animation/Types/PointThicknessAnimations.cs)

## Binding

- [UI/Binding/Collections/CollectionView.cs](UI/Binding/Collections/CollectionView.cs)
- [UI/Binding/Collections/CollectionViewFactory.cs](UI/Binding/Collections/CollectionViewFactory.cs)
- [UI/Binding/Collections/CollectionViewGroup.cs](UI/Binding/Collections/CollectionViewGroup.cs)
- [UI/Binding/Collections/CollectionViewSource.cs](UI/Binding/Collections/CollectionViewSource.cs)
- [UI/Binding/Collections/GroupDescription.cs](UI/Binding/Collections/GroupDescription.cs)
- [UI/Binding/Collections/ICollectionView.cs](UI/Binding/Collections/ICollectionView.cs)
- [UI/Binding/Collections/ListCollectionView.cs](UI/Binding/Collections/ListCollectionView.cs)
- [UI/Binding/Collections/PropertyGroupDescription.cs](UI/Binding/Collections/PropertyGroupDescription.cs)
- [UI/Binding/Collections/SortDescription.cs](UI/Binding/Collections/SortDescription.cs)
- [UI/Binding/Commands/RelayCommand.cs](UI/Binding/Commands/RelayCommand.cs)
- [UI/Binding/Converters/DelimitedMultiValueConverter.cs](UI/Binding/Converters/DelimitedMultiValueConverter.cs)
- [UI/Binding/Converters/IdentityValueConverter.cs](UI/Binding/Converters/IdentityValueConverter.cs)
- [UI/Binding/Converters/IMultiValueConverter.cs](UI/Binding/Converters/IMultiValueConverter.cs)
- [UI/Binding/Converters/IValueConverter.cs](UI/Binding/Converters/IValueConverter.cs)
- [UI/Binding/Core/Binding.cs](UI/Binding/Core/Binding.cs)
- [UI/Binding/Core/BindingBase.cs](UI/Binding/Core/BindingBase.cs)
- [UI/Binding/Core/BindingExpression.cs](UI/Binding/Core/BindingExpression.cs)
- [UI/Binding/Core/BindingExpressionUtilities.cs](UI/Binding/Core/BindingExpressionUtilities.cs)
- [UI/Binding/Core/BindingGroup.cs](UI/Binding/Core/BindingGroup.cs)
- [UI/Binding/Core/BindingOperations.cs](UI/Binding/Core/BindingOperations.cs)
- [UI/Binding/Core/IBindingExpression.cs](UI/Binding/Core/IBindingExpression.cs)
- [UI/Binding/Core/MultiBinding.cs](UI/Binding/Core/MultiBinding.cs)
- [UI/Binding/Core/MultiBindingExpression.cs](UI/Binding/Core/MultiBindingExpression.cs)
- [UI/Binding/Core/PriorityBinding.cs](UI/Binding/Core/PriorityBinding.cs)
- [UI/Binding/Core/PriorityBindingExpression.cs](UI/Binding/Core/PriorityBindingExpression.cs)
- [UI/Binding/Types/BindingEnums.cs](UI/Binding/Types/BindingEnums.cs)
- [UI/Binding/Validation/UpdateSourceExceptionFilterCallback.cs](UI/Binding/Validation/UpdateSourceExceptionFilterCallback.cs)
- [UI/Binding/Validation/Validation.cs](UI/Binding/Validation/Validation.cs)
- [UI/Binding/Validation/ValidationError.cs](UI/Binding/Validation/ValidationError.cs)
- [UI/Binding/Validation/ValidationResult.cs](UI/Binding/Validation/ValidationResult.cs)
- [UI/Binding/Validation/ValidationRule.cs](UI/Binding/Validation/ValidationRule.cs)


## Commanding

- [UI/Commanding/CanExecuteRoutedEventArgs.cs](UI/Commanding/CanExecuteRoutedEventArgs.cs)
- [UI/Commanding/CommandBinding.cs](UI/Commanding/CommandBinding.cs)
- [UI/Commanding/CommandManager.cs](UI/Commanding/CommandManager.cs)
- [UI/Commanding/CommandSourceExecution.cs](UI/Commanding/CommandSourceExecution.cs)
- [UI/Commanding/CommandTargetResolver.cs](UI/Commanding/CommandTargetResolver.cs)
- [UI/Commanding/EditingCommands.cs](UI/Commanding/EditingCommands.cs)
- [UI/Commanding/ExecutedRoutedEventArgs.cs](UI/Commanding/ExecutedRoutedEventArgs.cs)
- [UI/Commanding/ICommandSource.cs](UI/Commanding/ICommandSource.cs)
- [UI/Commanding/NavigationCommands.cs](UI/Commanding/NavigationCommands.cs)
- [UI/Commanding/RoutedCommand.cs](UI/Commanding/RoutedCommand.cs)
- [UI/Commanding/RoutedUICommand.cs](UI/Commanding/RoutedUICommand.cs)

## Controls

### Adorners

- [UI/Controls/Adorners/Adorner.cs](UI/Controls/Adorners/Adorner.cs)
- [UI/Controls/Adorners/AdornerDecorator.cs](UI/Controls/Adorners/AdornerDecorator.cs)
- [UI/Controls/Adorners/AdornerLayer.cs](UI/Controls/Adorners/AdornerLayer.cs)
- [UI/Controls/Adorners/AdornerTrackingMode.cs](UI/Controls/Adorners/AdornerTrackingMode.cs)
- [UI/Controls/Adorners/AnchoredAdorner.cs](UI/Controls/Adorners/AnchoredAdorner.cs)
- [UI/Controls/Adorners/HandleKinds.cs](UI/Controls/Adorners/HandleKinds.cs)
- [UI/Controls/Adorners/HandlesAdornerBase.cs](UI/Controls/Adorners/HandlesAdornerBase.cs)

### Base

- [UI/Controls/Base/ContentControl.cs](UI/Controls/Base/ContentControl.cs)
- [UI/Controls/Base/Control.cs](UI/Controls/Base/Control.cs)
- [UI/Controls/Base/Decorator.cs](UI/Controls/Base/Decorator.cs)
- [UI/Controls/Base/FrameworkElement.cs](UI/Controls/Base/FrameworkElement.cs)
- [UI/Controls/Base/ItemsControl.cs](UI/Controls/Base/ItemsControl.cs)
- [UI/Controls/Base/MultiSelector.cs](UI/Controls/Base/MultiSelector.cs)
- [UI/Controls/Base/Panel.cs](UI/Controls/Base/Panel.cs)
- [UI/Controls/Base/Selector.cs](UI/Controls/Base/Selector.cs)
- [UI/Controls/Base/UIElement.cs](UI/Controls/Base/UIElement.cs)

### Buttons

- [UI/Controls/Buttons/Button.cs](UI/Controls/Buttons/Button.cs)
- [UI/Controls/Buttons/CheckBox.cs](UI/Controls/Buttons/CheckBox.cs)
- [UI/Controls/Buttons/RadioButton.cs](UI/Controls/Buttons/RadioButton.cs)
- [UI/Controls/Buttons/RepeatButton.cs](UI/Controls/Buttons/RepeatButton.cs)
- [UI/Controls/Buttons/Thumb.cs](UI/Controls/Buttons/Thumb.cs)
- [UI/Controls/Buttons/ToggleButton.cs](UI/Controls/Buttons/ToggleButton.cs)

### Containers

- [UI/Controls/Containers/DocumentViewer.cs](UI/Controls/Containers/DocumentViewer.cs)
- [UI/Controls/Containers/ExpandDirection.cs](UI/Controls/Containers/ExpandDirection.cs)
- [UI/Controls/Containers/Expander.cs](UI/Controls/Containers/Expander.cs)
- [UI/Controls/Containers/Frame.cs](UI/Controls/Containers/Frame.cs)
- [UI/Controls/Containers/GridResizeBehavior.cs](UI/Controls/Containers/GridResizeBehavior.cs)
- [UI/Controls/Containers/GridResizeDirection.cs](UI/Controls/Containers/GridResizeDirection.cs)
- [UI/Controls/Containers/GridSplitter.cs](UI/Controls/Containers/GridSplitter.cs)
- [UI/Controls/Containers/GroupBox.cs](UI/Controls/Containers/GroupBox.cs)
- [UI/Controls/Containers/NavigationService.cs](UI/Controls/Containers/NavigationService.cs)
- [UI/Controls/Containers/Page.cs](UI/Controls/Containers/Page.cs)
- [UI/Controls/Containers/Popup.cs](UI/Controls/Containers/Popup.cs)
- [UI/Controls/Containers/PopupPlacementMode.cs](UI/Controls/Containers/PopupPlacementMode.cs)
- [UI/Controls/Containers/ResizeGrip.cs](UI/Controls/Containers/ResizeGrip.cs)
- [UI/Controls/Containers/StatusBar.cs](UI/Controls/Containers/StatusBar.cs)
- [UI/Controls/Containers/StatusBarItem.cs](UI/Controls/Containers/StatusBarItem.cs)
- [UI/Controls/Containers/ToolBar.cs](UI/Controls/Containers/ToolBar.cs)
- [UI/Controls/Containers/ToolBarTray.cs](UI/Controls/Containers/ToolBarTray.cs)
- [UI/Controls/Containers/ToolTip.cs](UI/Controls/Containers/ToolTip.cs)
- [UI/Controls/Containers/ToolTipService.cs](UI/Controls/Containers/ToolTipService.cs)
- [UI/Controls/Containers/UserControl.cs](UI/Controls/Containers/UserControl.cs)
- [UI/Controls/Containers/Viewbox.cs](UI/Controls/Containers/Viewbox.cs)
- [UI/Controls/Containers/Window.cs](UI/Controls/Containers/Window.cs)
- [UI/Controls/Containers/WindowThemeBinding.cs](UI/Controls/Containers/WindowThemeBinding.cs)

### DataGrid

- [UI/Controls/DataGrid/DataGrid.cs](UI/Controls/DataGrid/DataGrid.cs)
- [UI/Controls/DataGrid/DataGridCell.cs](UI/Controls/DataGrid/DataGridCell.cs)
- [UI/Controls/DataGrid/DataGridCellInfo.cs](UI/Controls/DataGrid/DataGridCellInfo.cs)
- [UI/Controls/DataGrid/DataGridColumn.cs](UI/Controls/DataGrid/DataGridColumn.cs)
- [UI/Controls/DataGrid/DataGridColumnHeader.cs](UI/Controls/DataGrid/DataGridColumnHeader.cs)
- [UI/Controls/DataGrid/DataGridColumnHeadersPresenter.cs](UI/Controls/DataGrid/DataGridColumnHeadersPresenter.cs)
- [UI/Controls/DataGrid/DataGridDetailsPresenter.cs](UI/Controls/DataGrid/DataGridDetailsPresenter.cs)
- [UI/Controls/DataGrid/DataGridEditingEventArgs.cs](UI/Controls/DataGrid/DataGridEditingEventArgs.cs)
- [UI/Controls/DataGrid/DataGridEnums.cs](UI/Controls/DataGrid/DataGridEnums.cs)
- [UI/Controls/DataGrid/DataGridRow.cs](UI/Controls/DataGrid/DataGridRow.cs)
- [UI/Controls/DataGrid/DataGridRowHeader.cs](UI/Controls/DataGrid/DataGridRowHeader.cs)
- [UI/Controls/DataGrid/DataGridRowHeaderLaneCoordinator.cs](UI/Controls/DataGrid/DataGridRowHeaderLaneCoordinator.cs)
- [UI/Controls/DataGrid/DataGridRowsPresenter.cs](UI/Controls/DataGrid/DataGridRowsPresenter.cs)
- [UI/Controls/DataGrid/DataGridState.cs](UI/Controls/DataGrid/DataGridState.cs)

### Inputs

- [UI/Controls/Inputs/Calendar.cs](UI/Controls/Inputs/Calendar.cs)
- [UI/Controls/Inputs/CalendarDateRange.cs](UI/Controls/Inputs/CalendarDateRange.cs)
- [UI/Controls/Inputs/CalendarDayButton.cs](UI/Controls/Inputs/CalendarDayButton.cs)
- [UI/Controls/Inputs/CalendarSelectionMode.cs](UI/Controls/Inputs/CalendarSelectionMode.cs)
- [UI/Controls/Inputs/DatePicker.cs](UI/Controls/Inputs/DatePicker.cs)
- [UI/Controls/Inputs/IHyperlinkHoverHost.cs](UI/Controls/Inputs/IHyperlinkHoverHost.cs)
- [UI/Controls/Inputs/ITextInputControl.cs](UI/Controls/Inputs/ITextInputControl.cs)
- [UI/Controls/Inputs/PasswordBox.cs](UI/Controls/Inputs/PasswordBox.cs)
- [UI/Controls/Inputs/RichTextBox.cs](UI/Controls/Inputs/RichTextBox.cs)
- [UI/Controls/Inputs/RichTextBox.FormattingEngine.cs](UI/Controls/Inputs/RichTextBox.FormattingEngine.cs)
- [UI/Controls/Inputs/RichTextBox.ListOperations.cs](UI/Controls/Inputs/RichTextBox.ListOperations.cs)
- [UI/Controls/Inputs/RichTextBox.Navigation.cs](UI/Controls/Inputs/RichTextBox.Navigation.cs)
- [UI/Controls/Inputs/RichTextBox.TableOperations.cs](UI/Controls/Inputs/RichTextBox.TableOperations.cs)
- [UI/Controls/Inputs/RichTextBoxPerformanceTracker.cs](UI/Controls/Inputs/RichTextBoxPerformanceTracker.cs)
- [UI/Controls/Inputs/Slider.cs](UI/Controls/Inputs/Slider.cs)
- [UI/Controls/Inputs/SliderTypes.cs](UI/Controls/Inputs/SliderTypes.cs)
- [UI/Controls/Inputs/SpellCheck.cs](UI/Controls/Inputs/SpellCheck.cs)
- [UI/Controls/Inputs/TextBox.cs](UI/Controls/Inputs/TextBox.cs)

### Items

- [UI/Controls/Items/ComboBox.cs](UI/Controls/Items/ComboBox.cs)
- [UI/Controls/Items/ComboBoxItem.cs](UI/Controls/Items/ComboBoxItem.cs)
- [UI/Controls/Items/ContextMenu.cs](UI/Controls/Items/ContextMenu.cs)
- [UI/Controls/Items/ListBox.cs](UI/Controls/Items/ListBox.cs)
- [UI/Controls/Items/ListBoxItem.cs](UI/Controls/Items/ListBoxItem.cs)
- [UI/Controls/Items/ListView.cs](UI/Controls/Items/ListView.cs)
- [UI/Controls/Items/ListViewItem.cs](UI/Controls/Items/ListViewItem.cs)
- [UI/Controls/Items/Menu.cs](UI/Controls/Items/Menu.cs)
- [UI/Controls/Items/MenuAccessText.cs](UI/Controls/Items/MenuAccessText.cs)
- [UI/Controls/Items/MenuItem.cs](UI/Controls/Items/MenuItem.cs)
- [UI/Controls/Items/TabControl.cs](UI/Controls/Items/TabControl.cs)
- [UI/Controls/Items/TabItem.cs](UI/Controls/Items/TabItem.cs)
- [UI/Controls/Items/TreeView.cs](UI/Controls/Items/TreeView.cs)
- [UI/Controls/Items/TreeViewItem.cs](UI/Controls/Items/TreeViewItem.cs)

### Panels

- [UI/Controls/Panels/Canvas.cs](UI/Controls/Panels/Canvas.cs)
- [UI/Controls/Panels/DockPanel.cs](UI/Controls/Panels/DockPanel.cs)
- [UI/Controls/Panels/Grid.cs](UI/Controls/Panels/Grid.cs)
- [UI/Controls/Panels/StackPanel.cs](UI/Controls/Panels/StackPanel.cs)
- [UI/Controls/Panels/ToolBarOverflowPanel.cs](UI/Controls/Panels/ToolBarOverflowPanel.cs)
- [UI/Controls/Panels/ToolBarPanel.cs](UI/Controls/Panels/ToolBarPanel.cs)
- [UI/Controls/Panels/UniformGrid.cs](UI/Controls/Panels/UniformGrid.cs)
- [UI/Controls/Panels/VirtualizingStackPanel.cs](UI/Controls/Panels/VirtualizingStackPanel.cs)
- [UI/Controls/Panels/WrapPanel.cs](UI/Controls/Panels/WrapPanel.cs)

### Presenters

- [UI/Controls/Presenters/GridViewRowPresenter.cs](UI/Controls/Presenters/GridViewRowPresenter.cs)
- [UI/Controls/Presenters/GroupItem.cs](UI/Controls/Presenters/GroupItem.cs)
- [UI/Controls/Presenters/Presenters.cs](UI/Controls/Presenters/Presenters.cs)

### Primitives

- [UI/Controls/Primitives/AccessText.cs](UI/Controls/Primitives/AccessText.cs)
- [UI/Controls/Primitives/Border.cs](UI/Controls/Primitives/Border.cs)
- [UI/Controls/Primitives/Image.cs](UI/Controls/Primitives/Image.cs)
- [UI/Controls/Primitives/ImageSource.cs](UI/Controls/Primitives/ImageSource.cs)
- [UI/Controls/Primitives/Label.cs](UI/Controls/Primitives/Label.cs)
- [UI/Controls/Primitives/ProgressBar.cs](UI/Controls/Primitives/ProgressBar.cs)
- [UI/Controls/Primitives/RangeBase.cs](UI/Controls/Primitives/RangeBase.cs)
- [UI/Controls/Primitives/RenderSurface.cs](UI/Controls/Primitives/RenderSurface.cs)
- [UI/Controls/Primitives/RenderSurface.ManagedBackend.cs](UI/Controls/Primitives/RenderSurface.ManagedBackend.cs)
- [UI/Controls/Primitives/Separator.cs](UI/Controls/Primitives/Separator.cs)
- [UI/Controls/Primitives/Shape.cs](UI/Controls/Primitives/Shape.cs)
- [UI/Controls/Primitives/SurfacePresenterBase.cs](UI/Controls/Primitives/SurfacePresenterBase.cs)
- [UI/Controls/Primitives/TextBlock.cs](UI/Controls/Primitives/TextBlock.cs)
- [UI/Controls/Primitives/TickBar.cs](UI/Controls/Primitives/TickBar.cs)

### Scrolling

- [UI/Controls/Scrolling/IScrollTransformContent.cs](UI/Controls/Scrolling/IScrollTransformContent.cs)
- [UI/Controls/Scrolling/ScrollBar.cs](UI/Controls/Scrolling/ScrollBar.cs)
- [UI/Controls/Scrolling/ScrollBarVisibility.cs](UI/Controls/Scrolling/ScrollBarVisibility.cs)
- [UI/Controls/Scrolling/ScrollViewer.cs](UI/Controls/Scrolling/ScrollViewer.cs)
- [UI/Controls/Scrolling/Track.cs](UI/Controls/Scrolling/Track.cs)
- [UI/Controls/Scrolling/VirtualizationEnums.cs](UI/Controls/Scrolling/VirtualizationEnums.cs)

### Selection

- [UI/Controls/Selection/SelectionMode.cs](UI/Controls/Selection/SelectionMode.cs)
- [UI/Controls/Selection/SelectionModel.cs](UI/Controls/Selection/SelectionModel.cs)
- [UI/Controls/Selection/SelectionModelChangedEventArgs.cs](UI/Controls/Selection/SelectionModelChangedEventArgs.cs)

## Core

- [UI/Core/DependencyProperties/DependencyObject.cs](UI/Core/DependencyProperties/DependencyObject.cs)
- [UI/Core/DependencyProperties/DependencyProperty.cs](UI/Core/DependencyProperties/DependencyProperty.cs)
- [UI/Core/DependencyProperties/DependencyPropertyChangedEventArgs.cs](UI/Core/DependencyProperties/DependencyPropertyChangedEventArgs.cs)
- [UI/Core/DependencyProperties/DependencyPropertyValueSource.cs](UI/Core/DependencyProperties/DependencyPropertyValueSource.cs)
- [UI/Core/DependencyProperties/DependencyValueCoercion.cs](UI/Core/DependencyProperties/DependencyValueCoercion.cs)
- [UI/Core/DependencyProperties/FrameworkPropertyMetadata.cs](UI/Core/DependencyProperties/FrameworkPropertyMetadata.cs)
- [UI/Core/DependencyProperties/FrameworkPropertyMetadataOptions.cs](UI/Core/DependencyProperties/FrameworkPropertyMetadataOptions.cs)
- [UI/Core/DependencyProperties/PropertyCallbacks.cs](UI/Core/DependencyProperties/PropertyCallbacks.cs)
- [UI/Core/DoubleCollection.cs](UI/Core/DoubleCollection.cs)
- [UI/Core/Freezable.cs](UI/Core/Freezable.cs)
- [UI/Core/Naming/NameScope.cs](UI/Core/Naming/NameScope.cs)
- [UI/Core/Naming/NameScopeService.cs](UI/Core/Naming/NameScopeService.cs)
- [UI/Core/Threading/Dispatcher.cs](UI/Core/Threading/Dispatcher.cs)

## Diagnostics

- [UI/Diagnostics/XamlDiagnostic.cs](UI/Diagnostics/XamlDiagnostic.cs)
- [UI/Diagnostics/XamlDiagnosticCode.cs](UI/Diagnostics/XamlDiagnosticCode.cs)

## Events

- [UI/Events/Args/FocusChangedRoutedEventArgs.cs](UI/Events/Args/FocusChangedRoutedEventArgs.cs)
- [UI/Events/Args/HyperlinkNavigateRoutedEventArgs.cs](UI/Events/Args/HyperlinkNavigateRoutedEventArgs.cs)
- [UI/Events/Args/KeyRoutedEventArgs.cs](UI/Events/Args/KeyRoutedEventArgs.cs)
- [UI/Events/Args/MouseRoutedEventArgs.cs](UI/Events/Args/MouseRoutedEventArgs.cs)
- [UI/Events/Args/MouseWheelRoutedEventArgs.cs](UI/Events/Args/MouseWheelRoutedEventArgs.cs)
- [UI/Events/Args/RoutedDragEventArgs.cs](UI/Events/Args/RoutedDragEventArgs.cs)
- [UI/Events/Args/RoutedSimpleEventArgs.cs](UI/Events/Args/RoutedSimpleEventArgs.cs)
- [UI/Events/Args/SelectionChangedEventArgs.cs](UI/Events/Args/SelectionChangedEventArgs.cs)
- [UI/Events/Args/TextInputRoutedEventArgs.cs](UI/Events/Args/TextInputRoutedEventArgs.cs)
- [UI/Events/Core/EventManager.cs](UI/Events/Core/EventManager.cs)
- [UI/Events/Core/RoutedEvent.cs](UI/Events/Core/RoutedEvent.cs)
- [UI/Events/Core/RoutedEventArgs.cs](UI/Events/Core/RoutedEventArgs.cs)
- [UI/Events/Types/RoutingStrategy.cs](UI/Events/Types/RoutingStrategy.cs)

## Geometry

- [UI/Geometry/Core/Geometry.cs](UI/Geometry/Core/Geometry.cs)
- [UI/Geometry/Core/Transform.cs](UI/Geometry/Core/Transform.cs)
- [UI/Geometry/Parsing/PathMarkupParser.cs](UI/Geometry/Parsing/PathMarkupParser.cs)

## Input

- [UI/Input/Core/AccessKeyService.cs](UI/Input/Core/AccessKeyService.cs)
- [UI/Input/Core/FocusManager.cs](UI/Input/Core/FocusManager.cs)
- [UI/Input/Core/InputGestureService.cs](UI/Input/Core/InputGestureService.cs)
- [UI/Input/Core/InputManager.cs](UI/Input/Core/InputManager.cs)
- [UI/Input/State/InputDelta.cs](UI/Input/State/InputDelta.cs)
- [UI/Input/State/InputDispatchState.cs](UI/Input/State/InputDispatchState.cs)
- [UI/Input/State/InputSnapshot.cs](UI/Input/State/InputSnapshot.cs)
- [UI/Input/Types/InputBinding.cs](UI/Input/Types/InputBinding.cs)
- [UI/Input/Types/KeyBinding.cs](UI/Input/Types/KeyBinding.cs)
- [UI/Input/Types/KeyGesture.cs](UI/Input/Types/KeyGesture.cs)
- [UI/Input/Types/ModifierKeys.cs](UI/Input/Types/ModifierKeys.cs)
- [UI/Input/Types/MouseBinding.cs](UI/Input/Types/MouseBinding.cs)
- [UI/Input/Types/MouseButton.cs](UI/Input/Types/MouseButton.cs)
- [UI/Input/Types/MouseGesture.cs](UI/Input/Types/MouseGesture.cs)

## Layout

- [UI/Layout/Types/Alignment.cs](UI/Layout/Types/Alignment.cs)
- [UI/Layout/Types/CornerRadius.cs](UI/Layout/Types/CornerRadius.cs)
- [UI/Layout/Types/Dock.cs](UI/Layout/Types/Dock.cs)
- [UI/Layout/Types/LayoutRect.cs](UI/Layout/Types/LayoutRect.cs)
- [UI/Layout/Types/Orientation.cs](UI/Layout/Types/Orientation.cs)
- [UI/Layout/Types/Stretch.cs](UI/Layout/Types/Stretch.cs)
- [UI/Layout/Types/StretchDirection.cs](UI/Layout/Types/StretchDirection.cs)
- [UI/Layout/Types/Thickness.cs](UI/Layout/Types/Thickness.cs)
- [UI/Layout/Types/Visibility.cs](UI/Layout/Types/Visibility.cs)

## Managers

### Layout

- [UI/Managers/Layout/FrameworkElementExtensions.cs](UI/Managers/Layout/FrameworkElementExtensions.cs)
- [UI/Managers/Layout/LayoutManager.cs](UI/Managers/Layout/LayoutManager.cs)

### Root

- [UI/Managers/Root/Services/IUiRootUpdateParticipant.cs](UI/Managers/Root/Services/IUiRootUpdateParticipant.cs)
- [UI/Managers/Root/Services/UiRootDirtyRegionOps.cs](UI/Managers/Root/Services/UiRootDirtyRegionOps.cs)
- [UI/Managers/Root/Services/UiRootDraw.cs](UI/Managers/Root/Services/UiRootDraw.cs)
- [UI/Managers/Root/Services/UiRootFrameState.cs](UI/Managers/Root/Services/UiRootFrameState.cs)
- [UI/Managers/Root/Services/UiRootFrameUpdates.cs](UI/Managers/Root/Services/UiRootFrameUpdates.cs)
- [UI/Managers/Root/Services/UiRootInputPipeline.cs](UI/Managers/Root/Services/UiRootInputPipeline.cs)
- [UI/Managers/Root/Services/UiRootLayoutScheduler.cs](UI/Managers/Root/Services/UiRootLayoutScheduler.cs)
- [UI/Managers/Root/Services/UiRootRetainedTree.cs](UI/Managers/Root/Services/UiRootRetainedTree.cs)
- [UI/Managers/Root/Services/UiRootVisualIndex.cs](UI/Managers/Root/Services/UiRootVisualIndex.cs)
- [UI/Managers/Root/UiRoot.cs](UI/Managers/Root/UiRoot.cs)
- [UI/Managers/Root/UiRootTypes.cs](UI/Managers/Root/UiRootTypes.cs)
### Tree

- [UI/Managers/Tree/VisualTreeHelper.cs](UI/Managers/Tree/VisualTreeHelper.cs)

## Rendering

- [UI/Rendering/Core/UiDrawing.cs](UI/Rendering/Core/UiDrawing.cs)
- [UI/Rendering/DirtyRegions/DirtyRegionTracker.cs](UI/Rendering/DirtyRegions/DirtyRegionTracker.cs)
- [UI/Rendering/DirtyRegions/IRenderDirtyBoundsHintProvider.cs](UI/Rendering/DirtyRegions/IRenderDirtyBoundsHintProvider.cs)
- [UI/Rendering/Text/UiRuntimeFontBackend.cs](UI/Rendering/Text/UiRuntimeFontBackend.cs)
- [UI/Rendering/Text/UiTextRenderer.cs](UI/Rendering/Text/UiTextRenderer.cs)
- [UI/Rendering/Text/UiTextTypes.cs](UI/Rendering/Text/UiTextTypes.cs)

## Resources

- [UI/Resources/Core/ResourceDictionary.cs](UI/Resources/Core/ResourceDictionary.cs)
- [UI/Resources/Core/ResourceReferenceExpressions.cs](UI/Resources/Core/ResourceReferenceExpressions.cs)
- [UI/Resources/Core/ResourceResolver.cs](UI/Resources/Core/ResourceResolver.cs)
- [UI/Resources/Core/UiApplication.cs](UI/Resources/Core/UiApplication.cs)
- [UI/Resources/Types/Brush.cs](UI/Resources/Types/Brush.cs)
- [UI/Resources/Types/ResourceDictionaryChangedEventArgs.cs](UI/Resources/Types/ResourceDictionaryChangedEventArgs.cs)
- [UI/Resources/Types/SolidColorBrush.cs](UI/Resources/Types/SolidColorBrush.cs)

## Styling

- [UI/Styling/Actions/SetValueAction.cs](UI/Styling/Actions/SetValueAction.cs)
- [UI/Styling/Actions/StoryboardActions.cs](UI/Styling/Actions/StoryboardActions.cs)
- [UI/Styling/Actions/TriggerAction.cs](UI/Styling/Actions/TriggerAction.cs)
- [UI/Styling/Core/EventSetter.cs](UI/Styling/Core/EventSetter.cs)
- [UI/Styling/Core/ImplicitStylePolicy.cs](UI/Styling/Core/ImplicitStylePolicy.cs)
- [UI/Styling/Core/Setter.cs](UI/Styling/Core/Setter.cs)
- [UI/Styling/Core/SetterBase.cs](UI/Styling/Core/SetterBase.cs)
- [UI/Styling/Core/Style.cs](UI/Styling/Core/Style.cs)
- [UI/Styling/Core/StyleSelector.cs](UI/Styling/Core/StyleSelector.cs)
- [UI/Styling/Core/StyleValueCloneUtility.cs](UI/Styling/Core/StyleValueCloneUtility.cs)
- [UI/Styling/Core/VisualStateManager.cs](UI/Styling/Core/VisualStateManager.cs)
- [UI/Styling/Core/VisualStates.cs](UI/Styling/Core/VisualStates.cs)
- [UI/Styling/Effects/Effects.cs](UI/Styling/Effects/Effects.cs)
- [UI/Styling/GroupStyle.cs](UI/Styling/GroupStyle.cs)
- [UI/Styling/Triggers/Condition.cs](UI/Styling/Triggers/Condition.cs)
- [UI/Styling/Triggers/DataTrigger.cs](UI/Styling/Triggers/DataTrigger.cs)
- [UI/Styling/Triggers/EventTrigger.cs](UI/Styling/Triggers/EventTrigger.cs)
- [UI/Styling/Triggers/MultiDataTrigger.cs](UI/Styling/Triggers/MultiDataTrigger.cs)
- [UI/Styling/Triggers/MultiTrigger.cs](UI/Styling/Triggers/MultiTrigger.cs)
- [UI/Styling/Triggers/Trigger.cs](UI/Styling/Triggers/Trigger.cs)
- [UI/Styling/Triggers/TriggerBase.cs](UI/Styling/Triggers/TriggerBase.cs)

## Templating

- [UI/Templating/Core/ControlTemplate.cs](UI/Templating/Core/ControlTemplate.cs)
- [UI/Templating/Core/ItemsPanelTemplate.cs](UI/Templating/Core/ItemsPanelTemplate.cs)
- [UI/Templating/Core/TemplateBinding.cs](UI/Templating/Core/TemplateBinding.cs)
- [UI/Templating/Core/TemplateTriggerEngine.cs](UI/Templating/Core/TemplateTriggerEngine.cs)
- [UI/Templating/Data/DataTemplate.cs](UI/Templating/Data/DataTemplate.cs)
- [UI/Templating/Data/DataTemplateResolver.cs](UI/Templating/Data/DataTemplateResolver.cs)
- [UI/Templating/Data/DataTemplateSelector.cs](UI/Templating/Data/DataTemplateSelector.cs)
- [UI/Templating/Types/TemplatePartAttribute.cs](UI/Templating/Types/TemplatePartAttribute.cs)

## Text

- [UI/Text/Core/AccessTextParser.cs](UI/Text/Core/AccessTextParser.cs)
- [UI/Text/Core/TextLayout.cs](UI/Text/Core/TextLayout.cs)
- [UI/Text/Documents/DocumentEditing.cs](UI/Text/Documents/DocumentEditing.cs)
- [UI/Text/Documents/DocumentModel.cs](UI/Text/Documents/DocumentModel.cs)
- [UI/Text/Documents/DocumentPointers.cs](UI/Text/Documents/DocumentPointers.cs)
- [UI/Text/Documents/FlowDocumentSerialization.cs](UI/Text/Documents/FlowDocumentSerialization.cs)
- [UI/Text/Documents/LogicalDirection.cs](UI/Text/Documents/LogicalDirection.cs)
- [UI/Text/Documents/Operations/DocumentOperations.cs](UI/Text/Documents/Operations/DocumentOperations.cs)
- [UI/Text/Documents/SpellingError.cs](UI/Text/Documents/SpellingError.cs)
- [UI/Text/Editing/TextClipboard.cs](UI/Text/Editing/TextClipboard.cs)
- [UI/Text/Editing/TextEditingBuffer.cs](UI/Text/Editing/TextEditingBuffer.cs)
- [UI/Text/Editing/TextSelection.cs](UI/Text/Editing/TextSelection.cs)
- [UI/Text/Layout/DocumentLayoutEngine.cs](UI/Text/Layout/DocumentLayoutEngine.cs)
- [UI/Text/Types/TextWrapping.cs](UI/Text/Types/TextWrapping.cs)
- [UI/Text/Viewing/DocumentPageMap.cs](UI/Text/Viewing/DocumentPageMap.cs)
- [UI/Text/Viewing/DocumentViewerInteractionState.cs](UI/Text/Viewing/DocumentViewerInteractionState.cs)
- [UI/Text/Viewing/DocumentViewportController.cs](UI/Text/Viewing/DocumentViewportController.cs)

## Xaml

- [UI/Xaml/Core/XamlLoader.Attributes.cs](UI/Xaml/Core/XamlLoader.Attributes.cs)
- [UI/Xaml/Core/XamlLoader.Bindings.cs](UI/Xaml/Core/XamlLoader.Bindings.cs)
- [UI/Xaml/Core/XamlLoader.cs](UI/Xaml/Core/XamlLoader.cs)
- [UI/Xaml/Core/XamlLoader.Diagnostics.cs](UI/Xaml/Core/XamlLoader.Diagnostics.cs)
- [UI/Xaml/Core/XamlLoader.Document.cs](UI/Xaml/Core/XamlLoader.Document.cs)
- [UI/Xaml/Core/XamlLoader.Elements.cs](UI/Xaml/Core/XamlLoader.Elements.cs)
- [UI/Xaml/Core/XamlLoader.MarkupExtensions.cs](UI/Xaml/Core/XamlLoader.MarkupExtensions.cs)
- [UI/Xaml/Core/XamlLoader.Resources.cs](UI/Xaml/Core/XamlLoader.Resources.cs)
- [UI/Xaml/Core/XamlLoader.RichText.cs](UI/Xaml/Core/XamlLoader.RichText.cs)
- [UI/Xaml/Core/XamlLoader.Session.cs](UI/Xaml/Core/XamlLoader.Session.cs)
- [UI/Xaml/Core/XamlLoader.StylesTemplates.cs](UI/Xaml/Core/XamlLoader.StylesTemplates.cs)
- [UI/Xaml/Core/XamlLoader.Types.cs](UI/Xaml/Core/XamlLoader.Types.cs)
- [UI/Xaml/Core/XamlLoader.Values.cs](UI/Xaml/Core/XamlLoader.Values.cs)
- [UI/Xaml/Core/XamlLoadSession.cs](UI/Xaml/Core/XamlLoadSession.cs)
- [UI/Xaml/Core/XamlObjectFactory.cs](UI/Xaml/Core/XamlObjectFactory.cs)
- [UI/Xaml/Core/XamlTypeResolver.cs](UI/Xaml/Core/XamlTypeResolver.cs)

==================================

# Not Logged

## Automation

- [UI/Automation/AutomationManager.cs](UI/Automation/AutomationManager.cs)
- [UI/Automation/AutomationPeer.cs](UI/Automation/AutomationPeer.cs)
- [UI/Automation/AutomationPeerFactory.cs](UI/Automation/AutomationPeerFactory.cs)
- [UI/Automation/AutomationProperties.cs](UI/Automation/AutomationProperties.cs)
- [UI/Automation/AutomationTypes.cs](UI/Automation/AutomationTypes.cs)



## Controls













---


















---

**Total: 329 files not yet using Logger**
