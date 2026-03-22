using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class DataGridRowHeaderLaneCoordinator
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(DataGridRowHeaderLaneCoordinator));

    public void ConfigureHeader(DataGridRowHeader header, DataGrid owner, DataGridRowState rowState, bool isVisible)
    {
        Log.Debug("[DataGridRowHeaderLaneCoordinator] ConfigureHeader called: header={Header}, owner={Owner}, rowIndex={RowIndex}, isVisible={IsVisible}", header, owner, rowState.RowIndex, isVisible);

        try
        {
            header.Text = (rowState.RowIndex + 1).ToString();
            Log.Debug("[DataGridRowHeaderLaneCoordinator] ConfigureHeader set header.Text={Text} for rowIndex={RowIndex}", header.Text, rowState.RowIndex);

            header.IsVisible = isVisible;
            Log.Debug("[DataGridRowHeaderLaneCoordinator] ConfigureHeader set header.IsVisible={IsVisible}", isVisible);

            Log.Information("[DataGridRowHeaderLaneCoordinator] ConfigureHeader completed: header={Header}, rowIndex={RowIndex}, isVisible={IsVisible}", header, rowState.RowIndex, isVisible);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DataGridRowHeaderLaneCoordinator] ConfigureHeader failed: header={Header}, rowIndex={RowIndex}", header, rowState.RowIndex);
            throw;
        }
    }

    public float ResolveWidth(DataGrid? owner)
    {
        Log.Debug("[DataGridRowHeaderLaneCoordinator] ResolveWidth called: owner={Owner}", owner);

        float result;
        if (owner?.RowHeadersVisibleForLayout == true)
        {
            result = owner.RowHeaderWidth;
            Log.Debug("[DataGridRowHeaderLaneCoordinator] ResolveWidth using owner.RowHeaderWidth={RowHeaderWidth}", result);
        }
        else
        {
            result = 0f;
            Log.Debug("[DataGridRowHeaderLaneCoordinator] ResolveWidth owner is null or RowHeadersVisibleForLayout=false, returning 0f");
        }

        Log.Information("[DataGridRowHeaderLaneCoordinator] ResolveWidth returning {Width}", result);
        return result;
    }

    public void MeasureHeader(DataGridRowHeader header, float rowHeaderWidth, float rowHeight)
    {
        Log.Debug("[DataGridRowHeaderLaneCoordinator] MeasureHeader called: header={Header}, rowHeaderWidth={RowHeaderWidth}, rowHeight={RowHeight}", header, rowHeaderWidth, rowHeight);

        try
        {
            var measureVector = new Vector2(rowHeaderWidth, rowHeight);
            Log.Debug("[DataGridRowHeaderLaneCoordinator] MeasureHeader calling header.Measure with {MeasureVector}", measureVector);

            header.Measure(measureVector);

            Log.Information("[DataGridRowHeaderLaneCoordinator] MeasureHeader completed: header={Header}, desiredWidth={DesiredWidth}, desiredHeight={DesiredHeight}", header, header.DesiredSize.X, header.DesiredSize.Y);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DataGridRowHeaderLaneCoordinator] MeasureHeader failed: header={Header}, rowHeaderWidth={RowHeaderWidth}, rowHeight={RowHeight}", header, rowHeaderWidth, rowHeight);
            throw;
        }
    }

    public void ArrangeHeader(DataGridRowHeader header, float x, float y, float rowHeaderWidth, float rowHeight)
    {
        Log.Debug("[DataGridRowHeaderLaneCoordinator] ArrangeHeader called: header={Header}, x={X}, y={Y}, rowHeaderWidth={RowHeaderWidth}, rowHeight={RowHeight}", header, x, y, rowHeaderWidth, rowHeight);

        try
        {
            var arrangeRect = new LayoutRect(x, y, rowHeaderWidth, rowHeight);
            Log.Debug("[DataGridRowHeaderLaneCoordinator] ArrangeHeader calling header.Arrange with {ArrangeRect}", arrangeRect);

            header.Arrange(arrangeRect);

            Log.Information("[DataGridRowHeaderLaneCoordinator] ArrangeHeader completed: header={Header}, x={X}, y={Y}, rowHeaderWidth={RowHeaderWidth}, rowHeight={RowHeight}", header, x, y, rowHeaderWidth, rowHeight);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DataGridRowHeaderLaneCoordinator] ArrangeHeader failed: header={Header}, x={X}, y={Y}, rowHeaderWidth={RowHeaderWidth}, rowHeight={RowHeight}", header, x, y, rowHeaderWidth, rowHeight);
            throw;
        }
    }
}
